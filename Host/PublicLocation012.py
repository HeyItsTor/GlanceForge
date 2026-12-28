"""Selected public city-level feeds. No GPS, credentials or arbitrary URLs."""
import argparse,json,pathlib,time
import PublicWeather as weather
import PublicExtras as extras
CITIES=[("Modesto",37.64,-121.00,"KMOD","https://modestogov.com/RSSFeed.aspx?CID=All-newsflash.xml&ModID=1"),("Manteca",37.80,-121.22,"KSCK","https://www.manteca.gov/RSSFeed.aspx?CID=All-newsflash.xml&ModID=1"),("Riverbank",37.74,-120.94,"KMOD","https://www.riverbank.org/RSSFeed.aspx?CID=All-newsflash.xml&ModID=1"),("Lodi",38.13,-121.27,"KSCK","https://www.lodi.gov/RSSFeed.aspx?CID=All-newsflash.xml&ModID=1"),("Sacramento",38.58,-121.49,"KSAC","https://sacramentocityexpress.com/feed/"),("San Mateo",37.56,-122.32,"KSFO","https://www.cityofsanmateo.org/RSSFeed.aspx?CID=All-newsflash.xml&ModID=1")]
def selected(page,city,cache):
    if page not in (13,14,15,17,18) or type(city) is not int or not 0<=city<len(CITIES): raise ValueError('unsupported city or page')
    name,lat,lon,station,news=CITIES[city];root=pathlib.Path(cache)/str(city);root.mkdir(parents=True,exist_ok=True)
    if page==17:
        extras.CITY=(lat,lon)
        out=extras.sky_page(extras.Cache(root/'sky'))
    elif page==18:
        extras.NEWS_URL=news;extras.HOSTS.add(extras.urllib.parse.urlparse(news).hostname)
        out=extras.news_page(extras.Cache(root/'news'))
        out['rows'][0]=['Source','City of '+name+' official updates']
    else:
        weather.CACHE=root/'weather';weather.CACHE.mkdir(exist_ok=True)
        weather.LAT,weather.LON=lat,lon
        weather.URL[13]='https://api.weather.gov/stations/'+station+'/observations/latest'
        weather.URL[14]=weather.WMS.split('&bbox=')[0]+f'&bbox={lon-2.7:.2f},{lat-1.8:.2f},{lon+2.7:.2f},{lat+1.8:.2f}&width=320&height=200&format=image/png&transparent=true'
        out=weather.page(page)
        if page==13 and out['status']=='OK':out['rows'][0][0]=station+' NEAR '+name.upper()
        if page==14 and out['status']=='OK':out['rows'][0][1]='SELECTED REGION';out['rows'][2][1]=name.upper()+' CITY CENTER'
    out['city']=city
    return out
def main():
    ap=argparse.ArgumentParser();ap.add_argument('--page',type=int,required=True,choices=(13,14,15,17,18));ap.add_argument('--city',type=int,required=True,choices=range(len(CITIES)));ap.add_argument('--cache-dir',required=True,type=pathlib.Path);a=ap.parse_args()
    try:out=selected(a.page,a.city,a.cache_dir)
    except Exception:out={'version':1,'page':a.page,'city':a.city,'observed':int(time.time()),'status':'UNAVAILABLE','rows':[['SOURCE','City of '+CITIES[a.city][0]+' source unavailable']]}
    print(json.dumps([out],ensure_ascii=True,separators=(',',':')))
if __name__=='__main__':main()