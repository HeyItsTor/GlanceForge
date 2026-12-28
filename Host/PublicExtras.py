#!/usr/bin/env python3
"""K-Touch bounded public read-only adapters; no LAN push, tokens or GPS."""
import argparse
import csv
import datetime as dt
import email.utils
import gzip
import hashlib
import html
import io
import json
import math
import os
from pathlib import Path
import re
import ssl
import sys
import time
import unicodedata
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET

UTC = dt.timezone.utc
CITY = None  # supplied by explicit public city selector, never GPS
NEWS_URL = None
ISS_URL = "https://api.wheretheiss.at/v1/satellites/25544?units=kilometers"
GP_URL = "https://celestrak.org/NORAD/elements/gp.php?GROUP=stations&FORMAT=csv"
GITHUB_STATUS = "https://www.githubstatus.com/api/v2/status.json"
USNO = "https://aa.usno.navy.mil/api/celnav"
USER_AGENT = "KTouch-SimLab/0.8 (private desktop dashboard; bounded requests)"
MAX_BODY = 512 * 1024
TIMEOUT = 7
HOSTS = {"modestogov.com", "www.modestogov.com", "api.wheretheiss.at",
         "celestrak.org", "www.githubstatus.com", "api.github.com", "aa.usno.navy.mil"}
TTL = {"iss":120, "gp":14400, "sky":900, "news":900, "github_status":900, "github_repo":900,
       "github_actions":900}

class DataError(Exception):
    pass

class RedirectPolicy(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        original=urllib.parse.urlsplit(req.full_url)
        nxt=urllib.parse.urlsplit(newurl)
        # Only same official Modesto publisher redirects. CelesTrak must STOP on non-200.
        if (original.hostname in {"modestogov.com","www.modestogov.com"}
            and nxt.scheme=="https" and nxt.hostname in {"modestogov.com","www.modestogov.com"}
            and not nxt.username and not nxt.password and nxt.port in (None,443)
            and nxt.path.lower()=="/rssfeed.aspx"):
            return super().redirect_request(req,fp,code,msg,headers,newurl)
        raise urllib.error.HTTPError(req.full_url,code,"redirect refused",headers,fp)

def fetch(url, accept="application/json"):
    u=urllib.parse.urlsplit(url)
    if u.scheme!="https" or u.hostname not in HOSTS or u.username or u.password or u.port not in (None,443):
        raise DataError("Blocked unsupported endpoint")
    headers={"User-Agent":USER_AGENT,"Accept":accept,"Accept-Encoding":"gzip"}
    if u.hostname=="api.github.com":
        headers["X-GitHub-Api-Version"]="2022-11-28"
    opener=urllib.request.build_opener(RedirectPolicy(),urllib.request.HTTPSHandler(context=ssl.create_default_context()))
    deadline=time.monotonic()+12
    with opener.open(urllib.request.Request(url,headers=headers,method="GET"),timeout=TIMEOUT) as response:
        if response.status!=200:
            raise DataError("Unexpected HTTP status")
        expected=response.headers.get("Content-Length")
        if expected and (not expected.isdigit() or int(expected)>MAX_BODY):
            raise DataError("Response exceeds size limit")
        chunks=[]; size=0
        while True:
            if time.monotonic()>deadline:
                raise DataError("Response deadline exceeded")
            part=response.read(min(8192,MAX_BODY+1-size))
            if not part:
                break
            size+=len(part)
            if size>MAX_BODY:
                raise DataError("Response exceeds size limit")
            chunks.append(part)
        body=b"".join(chunks)
        encoding=response.headers.get("Content-Encoding","").lower()
        if encoding=="gzip":
            with gzip.GzipFile(fileobj=io.BytesIO(body)) as z:
                body=z.read(MAX_BODY+1)
            if len(body)>MAX_BODY:
                raise DataError("Decompressed response exceeds limit")
        elif encoding not in ("","identity"):
            raise DataError("Unsupported encoding")
        return body

def read_json(data):
    value=json.loads(data.decode("utf-8-sig"))
    if not isinstance(value,dict):
        raise DataError("Expected mapping")
    return value

def ascii_text(value, limit):
    if value is None:
        return ""
    s=html.unescape(str(value))
    s=s.replace("\u2013","-").replace("\u2014","-").replace("\u2019","'").replace("\u201c",'"').replace("\u201d",'"')
    s=unicodedata.normalize("NFKD",s).encode("ascii","ignore").decode("ascii")
    s=" ".join(s.split())
    s="".join(c for c in s if 32<=ord(c)<=126)
    return s if len(s)<=limit else s[:max(0,limit-3)].rstrip()+"..."

def finite(value,lo,hi):
    if isinstance(value,bool):
        raise DataError("Invalid numeric field")
    try:
        num=float(value)
    except (TypeError,ValueError):
        raise DataError("Invalid numeric field")
    if not math.isfinite(num) or num<lo or num>hi:
        raise DataError("Numeric field outside range")
    return num

def parse_utc(value):
    try:
        date=dt.datetime.fromisoformat(str(value).replace("Z","+00:00"))
        if date.tzinfo is None:
            date=date.replace(tzinfo=UTC)
        return int(date.timestamp())
    except (ValueError,OverflowError,TypeError):
        raise DataError("Invalid timestamp")

def utc_label(epoch,fmt="%m/%d %H:%M UTC"):
    return dt.datetime.fromtimestamp(epoch,UTC).strftime(fmt)

def page(number,status,observed,rows,points=None):
    if number not in (16,17,18,19) or status not in ("OK","UNAVAILABLE","CONFIG REQUIRED"):
        raise DataError("Invalid page/state")
    safe=[]
    for key,val in rows[:6]:
        safe.append([ascii_text(key,24),ascii_text(val,60)])
    out={"version":1,"page":number,"observed":max(0,int(observed)),"status":status,"rows":safe}
    if points is not None:
        out["points"]=[[max(0,min(1000,round(float(x)))),max(0,min(1000,round(float(y)))),ascii_text(label,10)] for x,y,label in points[:32]]
    return out

def parse_news(data,now):
    # RSS, not article scraping. No external DTD/entities.
    if b"<!DOCTYPE" in data.upper() or b"<!ENTITY" in data.upper():
        raise DataError("Unsafe RSS")
    root=ET.fromstring(data)
    if root.tag!="rss":
        raise DataError("Expected RSS feed")
    channel=root.find("channel")
    if channel is None:
        raise DataError("RSS channel missing")
    results=[]
    seen=set()
    for item in channel.findall("item")[:100]:
        title=ascii_text(item.findtext("title"),160)
        published=item.findtext("pubDate")
        if not title or not published:
            continue
        try:
            date=email.utils.parsedate_to_datetime(published)
            if date.tzinfo is None:
                continue
            timestamp=int(date.timestamp())
        except (TypeError,ValueError,OverflowError):
            continue
        if timestamp<0 or timestamp>now+86400 or title.lower() in seen:
            continue
        seen.add(title.lower())
        results.append({"title":title,"published":timestamp})
    results.sort(key=lambda row:row["published"],reverse=True)
    return results[:5]

def parse_iss(data,now):
    d=read_json(data)
    if str(d.get("id"))!="25544" or str(d.get("units","")).lower()!="kilometers":
        raise DataError("Unexpected spacecraft/units")
    stamp=int(finite(d.get("timestamp"),0,now+120))
    if now-stamp>600:
        raise DataError("ISS data older than ten minutes")
    return {"timestamp":stamp,"lat":finite(d.get("latitude"),-90,90),
            "lon":finite(d.get("longitude"),-180,180),"alt":finite(d.get("altitude"),0,2000),
            "vel":finite(d.get("velocity"),0,60000)}

def parse_gp(data,now):
    # GP is a set of orbital elements, not a position observation.
    rdr=csv.DictReader(io.StringIO(data.decode("utf-8-sig")))
    required={"OBJECT_NAME","NORAD_CAT_ID","EPOCH","MEAN_MOTION"}
    if not required.issubset(set(rdr.fieldnames or [])):
        raise DataError("Unexpected GP CSV schema")
    rows=[]
    seen=set()
    for i,d in enumerate(rdr):
        if i>=1000:
            break
        try:
            name=ascii_text(d["OBJECT_NAME"],40)
            ident=int(d["NORAD_CAT_ID"])
            epoch=parse_utc(d["EPOCH"])
            motion=finite(d["MEAN_MOTION"],0.1,20)
            if not name or not 1<=ident<=9999999 or ident in seen or epoch>now+86400 or epoch<now-14*86400:
                continue
            seen.add(ident)
            rows.append({"name":name,"id":ident,"epoch":epoch,"period_min":1440/motion})
        except (DataError,ValueError,KeyError):
            continue
    if not rows:
        raise DataError("No recent station orbital elements")
    return rows

def parse_sky(data,stamp):
    d=read_json(data)
    if d.get("error"):
        raise DataError("USNO returned an error")
    p=d.get("properties")
    g=d.get("geometry")
    coords=g.get("coordinates") if isinstance(g,dict) else None
    if not isinstance(coords,list) or len(coords)!=2 or not isinstance(p,dict) or not isinstance(p.get("data"),list):
        raise DataError("Unexpected sky schema")
    if abs(finite(coords[0],-180,180)-CITY[1])>0.01 or abs(finite(coords[1],-90,90)-CITY[0])>0.01:
        raise DataError("Unexpected sky location")
    expected=dt.datetime.fromtimestamp(stamp,UTC)
    # The exact query time/date are bound by the API response when present.
    try:
        local=dt.datetime(int(p["year"]),int(p["month"]),int(p["day"]),*map(int,str(p["time"]).split(":")[:2]),tzinfo=UTC)
        if abs(local.timestamp()-expected.timestamp())>60:
            raise DataError("Unexpected sky response date/time")
    except (KeyError,ValueError,TypeError,OverflowError):
        raise DataError("USNO time metadata invalid")
    bodies=[]
    seen=set()
    sun_alt=None
    for r in p["data"][:150]:
        if not isinstance(r,dict):
            continue
        name=ascii_text(r.get("object"),30)
        a=r.get("almanac_data")
        if not name or name.lower() in {"aries","first point of aries"} or not isinstance(a,dict):
            continue
        try:
            alt=finite(a.get("hc"),-90,90)
            az=finite(a.get("zn"),0,360)
        except DataError:
            continue
        if name.lower()=="sun":
            sun_alt=alt
        if alt<0 or name.lower() in seen:
            continue
        seen.add(name.lower())
        bodies.append({"name":name,"alt":alt,"az":az%360})
    if not bodies:
        raise DataError("No valid above-horizon objects")
    bodies.sort(key=lambda b:(b["name"].lower() not in {"sun","moon","venus","mars","jupiter","saturn"},-b["alt"],b["name"]))
    return {"timestamp":stamp,"objects":bodies[:32],"sun_alt":sun_alt}

def parse_github_status(data,now):
    d=read_json(data)
    s=d.get("status")
    if not isinstance(s,dict) or str(s.get("indicator","")) not in {"none","minor","major","critical","maintenance"}:
        raise DataError("Unexpected GitHub status response")
    desc=ascii_text(s.get("description"),100)
    if not desc:
        raise DataError("GitHub status missing")
    return {"indicator":s["indicator"],"description":desc}

def parse_repo(data,now,repo):
    d=read_json(data)
    if d.get("private") is not False or str(d.get("full_name","")).lower()!=repo.lower():
        raise DataError("Unexpected/nonpublic repository")
    return {"name":ascii_text(d["full_name"],60),"stars":int(finite(d.get("stargazers_count"),0,100000000)),
            "open":int(finite(d.get("open_issues_count"),0,100000000)),
            "updated":parse_utc(d.get("updated_at"))}

def parse_actions(data,now):
    d=read_json(data)
    runs=d.get("workflow_runs")
    if not isinstance(runs,list):
        raise DataError("GitHub workflow list missing")
    items=[]
    for r in runs[:3]:
        if not isinstance(r,dict):
            continue
        name=ascii_text(r.get("name"),35)
        status=ascii_text(r.get("conclusion") or r.get("status"),20)
        if name and status:
            items.append({"name":name,"status":status})
    return items

class Cache:
    def __init__(self,root,now=None,fetcher=fetch):
        self.root=Path(root)
        self.root.mkdir(parents=True,exist_ok=True)
        self.now=int(time.time() if now is None else now)
        self.fetcher=fetcher
    def _file(self,key):
        if not re.fullmatch(r"[A-Za-z0-9_.-]{1,220}",key):
            raise DataError("Invalid cache key")
        return self.root/(key+".json")
    def _read(self,path):
        try:
            if path.stat().st_size>MAX_BODY:
                return {}
            value=json.loads(path.read_text(encoding="utf-8"))
            return value if isinstance(value,dict) else {}
        except (OSError,ValueError):
            return {}
    def _write(self,path,doc):
        temp=path.with_suffix(".tmp-"+str(os.getpid()))
        try:
            temp.write_text(json.dumps(doc,ensure_ascii=True,separators=(",",":")),encoding="utf-8")
            os.replace(temp,path)
        finally:
            if temp.exists():
                temp.unlink()
    def get(self,key,ttl,url,parser,accept="application/json",block_http=False):
        path=self._file(key)
        lock=path.with_suffix(".lock")
        try:
            fd=os.open(lock,os.O_CREAT|os.O_EXCL|os.O_WRONLY)
        except FileExistsError:
            return self._cached(self._read(path),ttl,"Refresh busy")
        try:
            state=self._read(path)
            if state.get("blocked"):
                return self._cached(state,ttl,"Provider paused: "+ascii_text(state.get("error"),30),force_stale=True)
            fresh=self._cached(state,ttl,"")
            if fresh[2]:
                return fresh
            last=state.get("attempt",0)
            if isinstance(last,int) and 0<=self.now-last<ttl:
                return self._cached(state,ttl,state.get("error","Waiting for next refresh"),force_stale=True)
            state["attempt"]=self.now
            self._write(path,state)
            try:
                raw=self.fetcher(url,accept)
                payload=parser(raw,self.now)
                state={"attempt":self.now,"fetched":self.now,"payload":payload,"error":""}
                self._write(path,state)
                return payload,self.now,True,""
            except urllib.error.HTTPError as exc:
                reason="HTTP "+str(exc.code)
                state["error"]=reason
                if block_http:
                    state["blocked"]=True
                self._write(path,state)
                return self._cached(state,ttl,reason,force_stale=True)
            except (OSError,ValueError,DataError,ET.ParseError,UnicodeError) as exc:
                # Never surface HTTP bodies, URLs, tokens, or arbitrary exception strings.
                reason="Network/data unavailable"
                if isinstance(exc,DataError):
                    reason=ascii_text(str(exc),45)
                state["error"]=reason
                self._write(path,state)
                return self._cached(state,ttl,reason,force_stale=True)
        finally:
            os.close(fd)
            lock.unlink(missing_ok=True)
    def _cached(self,state,ttl,reason,force_stale=False):
        fetched=state.get("fetched",0)
        if not isinstance(fetched,int) or fetched<0 or fetched>self.now+30:
            return None,self.now,False,reason or "No data"
        data=state.get("payload")
        if data is not None and self.now-fetched>=86400:
            return None,self.now,False,"Cached observation expired"
        good=data is not None and 0<=self.now-fetched<ttl and not force_stale
        return data,fetched if data is not None else self.now,good,reason or ("" if good else "Cached data stale")

def orbital_page(cache):
    iss,iss_f,iss_ok,iss_error=cache.get("iss",TTL["iss"],ISS_URL,parse_iss)
    gp,gp_f,gp_ok,gp_error=cache.get("gp",TTL["gp"],GP_URL,parse_gp,"text/csv",block_http=True)
    rows=[]; points=[]
    observed=cache.now
    if isinstance(iss,dict):
        observed=int(iss["timestamp"])
        iss_ok=iss_ok and -120<=cache.now-observed<=600
        rows.append(["ISS position" if iss_ok else "ISS STALE",f"{iss['lat']:.2f} lat  {iss['lon']:.2f} lon"])
        rows.append(["Altitude / speed",f"{iss['alt']:.0f} km / {iss['vel']:.0f} km/h"])
        rows.append(["Position epoch",utc_label(observed)])
        if iss_ok:
            points.append(((iss["lon"]+180)/360*1000,(90-iss["lat"])/180*1000,"ISS"))
    else:
        rows.append(["ISS position",iss_error])
    if isinstance(gp,list) and gp:
        rows.append(["CelesTrak elements" if gp_ok else "CelesTrak STALE",f"{len(gp)} recent station records; not positions"])
        named=sorted((r for r in gp if r["id"]!=25544),key=lambda r:(-r["epoch"],r["name"]))
        for r in named[:2]:
            rows.append([r["name"],f"{r['period_min']:.1f} min orbit; epoch {utc_label(r['epoch'],'%m/%d %H:%M')}Z"])
    else:
        rows.append(["CelesTrak elements",gp_error])
    return page(16,"OK" if iss_ok and gp_ok else "UNAVAILABLE",observed,rows,points)

def sky_page(cache):
    if CITY is None: return page(17,"UNAVAILABLE",cache.now,[["SOURCE","SELECT REGION FIRST"]])
    minute=cache.now-cache.now%60
    stamp=dt.datetime.fromtimestamp(minute,UTC)
    url=USNO+"?"+urllib.parse.urlencode({"date":stamp.strftime("%Y-%m-%d"),"time":stamp.strftime("%H:%M"),"coords":f"{CITY[0]:.2f},{CITY[1]:.2f}"})
    value,fetched,ok,err=cache.get("sky",TTL["sky"],url,lambda d,n:parse_sky(d,minute))
    if not isinstance(value,dict):
        return page(17,"UNAVAILABLE",cache.now,[["Sky model",err],["Location","Selected city center, not GPS"]],[])
    observed=int(value["timestamp"]); objects=value["objects"]
    rows=[["Sky model","USNO, selected city center; north up" if ok else "STALE USNO sky calculation"],
          ["Sky epoch",utc_label(observed)]]
    sun=value.get("sun_alt")
    rows.append(["Viewing","Sun above horizon; stars not visible" if sun is not None and sun>=0 else "Geometric positions; weather not checked"])
    points=[]
    for r in objects:
        rad=math.radians(r["az"]); radius=(90-r["alt"])/90*470
        points.append((500+radius*math.sin(rad),500-radius*math.cos(rad),r["name"]))
    for r in objects[:3]:
        rows.append([r["name"],f"Alt {r['alt']:.0f} deg  Az {r['az']:.0f} deg"])
    return page(17,"OK" if ok else "UNAVAILABLE",observed,rows,points if ok else [])

def news_page(cache):
    if NEWS_URL is None: return page(18,"UNAVAILABLE",cache.now,[["SOURCE","SELECT REGION FIRST"]])
    items,fetched,ok,err=cache.get("news",TTL["news"],NEWS_URL,parse_news,"application/rss+xml, application/xml, text/xml")
    rows=[["Source","Selected public city updates"]]
    if not isinstance(items,list):
        rows.append(["Feed",err])
        return page(18,"UNAVAILABLE",fetched,rows)
    if not items:
        rows.append(["Feed","No dated announcements in feed"])
    else:
        for item in items[:5]:
            rows.append([utc_label(item["published"],"%Y-%m-%d UTC"),item["title"]])
    if not ok:
        rows[0]=["STALE city feed",err]
    return page(18,"OK" if ok else "UNAVAILABLE",fetched,rows)

def valid_repo(value):
    if not isinstance(value,str) or len(value)>200:
        return False
    return bool(re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,99}/[A-Za-z0-9][A-Za-z0-9_.-]{0,99}",value)) and all(x not in {".",".."} for x in value.split("/"))

def github_page(cache,repo):
    s,fetched,ok,err=cache.get("github_status",TTL["github_status"],GITHUB_STATUS,parse_github_status)
    rows=[["GitHub service" if ok else "GitHub service STALE",s["description"] if isinstance(s,dict) else err]]
    if not valid_repo(repo):
        rows.append(["Repository","Set a public owner/repo in desktop bridge"])
        return page(19,"CONFIG REQUIRED",fetched,rows)
    # Fixed GitHub public REST endpoints only, never transmit credentials.
    key=hashlib.sha256(repo.lower().encode("ascii")).hexdigest()[:32]
    url="https://api.github.com/repos/"+"/".join(urllib.parse.quote(x,safe="") for x in repo.split("/"))
    info,inf_f,inf_ok,inf_err=cache.get("repo."+key,TTL["github_repo"],url,lambda d,n:parse_repo(d,n,repo))
    if not isinstance(info,dict):
        rows.append(["Repository",inf_err])
        return page(19,"UNAVAILABLE",fetched,rows)
    rows.append(["Repo" if inf_ok else "Repo STALE",info["name"]])
    rows.append(["Stars / issues+PRs",f"{info['stars']} / {info['open']}"])
    actions,act_f,act_ok,act_err=cache.get("actions."+key,TTL["github_actions"],url+"/actions/runs?per_page=3",parse_actions)
    if isinstance(actions,list):
        if not actions:
            rows.append(["Actions","No visible workflow runs"])
        else:
            for r in actions:
                rows.append([r["name"],r["status"] if act_ok else "STALE: "+r["status"]])
    else:
        rows.append(["Actions",act_err])
    return page(19,"OK" if ok and inf_ok and act_ok else "UNAVAILABLE",min(fetched,inf_f,act_f),rows)

def main(argv=None):
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--page",type=int,choices=(16,17,18,19),action="append")
    ap.add_argument("--repo",default="",help="Optional public owner/repo; no credentials")
    ap.add_argument("--cache-dir",type=Path,default=Path(os.environ.get("LOCALAPPDATA",str(Path.home())))/"KTouchManager"/"PublicExtrasCache")
    args=ap.parse_args(argv)
    selected=sorted(set(args.page or [16,17,18,19]))
    result=[]
    cache=Cache(args.cache_dir)
    for p in selected:
        try:
            out={16:lambda:orbital_page(cache),17:lambda:sky_page(cache),18:lambda:news_page(cache),19:lambda:github_page(cache,args.repo)}[p]()
        except (DataError,OSError,KeyError,ValueError,TypeError) as exc:
            out=page(p,"UNAVAILABLE",cache.now,[["Feed","Adapter data unavailable; check desktop cache"]])
        result.append(out)
    print(json.dumps(result,ensure_ascii=True,separators=(",",":")))
    return 0

if __name__=="__main__":
    raise SystemExit(main())

