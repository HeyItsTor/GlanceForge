"""Read-only NOAA/NWS and USGS data adapter. No account credentials, only city-level coordinates."""
import argparse, datetime as dt, json, math, pathlib, struct, time, urllib.request, zlib, re, os
ROOT=pathlib.Path(__file__).resolve().parent
CACHE=pathlib.Path(os.environ.get("LOCALAPPDATA",str(pathlib.Path.home())))/"KTouchManager"/"PublicWeatherCache"
LAT,LON=None,None
WMS=("https://opengeo.ncep.noaa.gov/geoserver/conus/conus_bref_qcd/ows?"
     "service=WMS&version=1.1.1&request=GetMap&layers=conus:conus_bref_qcd&styles=&srs=EPSG:4326"
     "&bbox=")
URL={13:None,14:None,15:"https://earthquake.usgs.gov/earthquakes/feed/v1.0/summary/2.5_day.geojson"}
PERIOD={13:900,14:600,15:300}
def clean(v,n=60):
    s=re.sub(r"[^ -~]"," ",str(v)).strip()
    return s[:n]
def row(a,b):return [clean(a,24),clean(b)]
def epoch(s):return int(dt.datetime.fromisoformat(s.replace("Z","+00:00")).timestamp())
def stamp(t):return dt.datetime.fromtimestamp(t,dt.timezone.utc).strftime("%m/%d %H:%M UTC")
def emit(p,t,rows,status="OK",**kwargs):return dict(version=1,page=p,observed=int(t),status=status,rows=rows,**kwargs)
def get(p):
    req=urllib.request.Request(URL[p],headers={"User-Agent":"KTouchDashboard/0.8 personal informational display","Accept":"image/png" if p==14 else "application/geo+json, application/json"})
    with urllib.request.urlopen(req,timeout=12) as r:
        if r.status!=200:raise ValueError("HTTP source failure")
        z=r.read(2_000_001)
        if len(z)>2_000_000:raise ValueError("oversized response")
        return z
def weather(z):
    p=json.loads(z)["properties"];t=epoch(p["timestamp"])
    def number(k,convert,fmt):
        v=p.get(k,{}).get("value")
        return fmt.format(convert(v)) if isinstance(v,(int,float)) and math.isfinite(v) else "NOT AVAILABLE"
    rows=[row("SELECTED STATION",p.get("textDescription") or "NOT AVAILABLE"),row("TEMPERATURE",number("temperature",lambda v:v*1.8+32,"{:.1f} F")),
          row("HUMIDITY",number("relativeHumidity",float,"{:.0f} %")),row("WIND",number("windSpeed",lambda v:v*0.621371,"{:.1f} MPH")+" / "+number("windDirection",float,"{:.0f} DEG")),
          row("PRESSURE",number("barometricPressure",lambda v:v/100,"{:.1f} HPA")),row("OBSERVED",stamp(t))]
    return emit(13,t,rows)
def paeth(a,b,c):
    p=a+b-c;pa,pb,pc=abs(p-a),abs(p-b),abs(p-c)
    return a if pa<=pb and pa<=pc else b if pb<=pc else c
def png_rgba(z):
    if z[:8]!=b"\x89PNG\r\n\x1a\n":raise ValueError("not PNG")
    pos,blocks=8,[]
    w=h=0
    while pos+12<=len(z):
        ln,typ=struct.unpack(">I4s",z[pos:pos+8]);v=z[pos+8:pos+8+ln]
        if pos+ln+12>len(z) or zlib.crc32(typ+v)&0xffffffff!=struct.unpack(">I",z[pos+8+ln:pos+12+ln])[0]:raise ValueError("bad chunk")
        pos+=ln+12
        if typ==b"IHDR":
            w,h,depth,kind,comp,flt,inter=struct.unpack(">IIBBBBB",v)
            if (w,h,depth,kind,comp,flt,inter)!=(320,200,8,6,0,0,0):raise ValueError("unexpected source PNG layout")
        elif typ==b"IDAT":blocks.append(v)
        elif typ==b"IEND":break
    if (w,h)!=(320,200):raise ValueError("invalid size")
    stride=w*4;dec=zlib.decompressobj();raw=dec.decompress(b"".join(blocks),h*(stride+1)+1)
    if len(raw)!=h*(stride+1) or not dec.eof:raise ValueError("bad bounded image")
    out=[];prev=bytearray(stride)
    for y in range(h):
        f=raw[y*(stride+1)];cur=bytearray(raw[y*(stride+1)+1:(y+1)*(stride+1)])
        if f>4:raise ValueError("bad filter")
        for x in range(stride):
            a=cur[x-4] if x>=4 else 0;b=prev[x];c=prev[x-4] if x>=4 else 0
            v=(0,a,b,(a+b)//2,paeth(a,b,c))[f];cur[x]=(cur[x]+v)&255
        out.append(cur);prev=cur
    return out
def radar(z,t):
    im=png_rgba(z);g=[];covered=0
    for y in range(40):
      for x in range(64):
        # Pixel nearest cell center, or nearest opaque sample when center absent; preserve colors.
        choices=[]
        for yy in range(5):
          for xx in range(5):
            v=im[5*y+yy][(5*x+xx)*4:(5*x+xx+1)*4]
            if v[3]>=128:choices.append(((yy-2)**2+(xx-2)**2,v))
        if choices:
            r,g1,b,a=min(choices,key=lambda v:v[0])[1];q=((r>>3)<<11)|((g1>>2)<<5)|(b>>3);q=q or 1;covered+=1
        else:q=0
        g.append(f"{q:04x}")
    return emit(14,t,[row("REGION","SELECTED REGION"),row("PRODUCT","NOAA CONUS REFLECTIVITY"),row("MAP","SELECTED CITY CENTER"),row("FETCHED",stamp(t)),row("SOURCE TIME","OBSERVATION TIME NOT EXPOSED"),row("DISPLAY","INFORMATION ONLY")],grid="".join(g))
def distance(a,b):
    p1,p2=map(math.radians,(LAT,a));dp=p2-p1;dl=math.radians(b-LON)
    return 6371*2*math.asin(math.sqrt(min(1,math.sin(dp/2)**2+math.cos(p1)*math.cos(p2)*math.sin(dl/2)**2)))
def quakes(z):
    d=json.loads(z);t=int(d["metadata"]["generated"]/1000);near=[]
    for e in d.get("features",[]):
        g=e.get("geometry") or {};p=e.get("properties") or {}
        if g.get("type")!="Point":continue
        a=g.get("coordinates",[])
        if len(a)<3 or not all(isinstance(v,(int,float)) and math.isfinite(v) for v in a[:3]):continue
        lon,lat,depth=a[:3];dist=distance(lat,lon);mag=p.get("mag");tt=p.get("time")
        if dist<=500 and isinstance(mag,(float,int)) and isinstance(tt,(int,float)):near.append((dist,lat,lon,depth,mag,p.get("place","UNKNOWN"),int(tt/1000)))
    near.sort(key=lambda x:x[-1],reverse=True)
    rows=[row("WITHIN 500 KM",f"{len(near)} M2.5+ IN PAST DAY")]
    points=[]
    for i,(dist,lat,lon,depth,mag,place,tt) in enumerate(near[:5]):
        rows.append(row(f"M{mag:.1f} / {dist:.0f} KM",f"{clean(place,37)} / {stamp(tt)}"))
    for dist,lat,lon,depth,mag,place,tt in near[:32]:
        xx=round(500+(lon-LON)*math.cos(math.radians(LAT))*111*1000/1000);yy=round(500-(lat-LAT)*111)
        if 0<=xx<=1000 and 0<=yy<=1000:points.append([xx,yy,f"M{mag:.1f}"])
    return emit(15,t,rows,points=points)
def page(p,force=False):
    if LAT is None or LON is None or not URL.get(p):
        return emit(p,time.time(),[row("SOURCE","SELECT REGION FIRST")],"UNAVAILABLE")
    CACHE.mkdir(exist_ok=True);f=CACHE/f"{p}.json";now=int(time.time());old=None
    try:old=json.loads(f.read_text())
    except (OSError,ValueError):pass
    # Rate limit is independent of screen refresh. Age is the original source/ retrieval time.
    if old and now-old["attempt"]<PERIOD[p]:return old["snapshot"]
    try:
        z=get(p);now=int(time.time());v=weather(z) if p==13 else radar(z,now) if p==14 else quakes(z)
        if v["observed"]>now+30 or now-v["observed"]>86400:raise ValueError("invalid source timestamp")
        record={"attempt":now,"snapshot":v}
    except Exception:
        if old:record={"attempt":now,"snapshot":old["snapshot"]}
        else:record={"attempt":now,"snapshot":emit(p,now,[row("SOURCE","UNAVAILABLE / RETRY LATER")],"UNAVAILABLE")}
    tmp=f.with_suffix(".tmp");tmp.write_text(json.dumps(record,separators=(",",":")));tmp.replace(f)
    return record["snapshot"]
if __name__=="__main__":
    a=argparse.ArgumentParser();a.add_argument("--page",type=int,choices=[13,14,15],action="append");args=a.parse_args()
    print(json.dumps([page(p) for p in args.page or (13,14,15)],separators=(",",":")))
