using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace KTouchLocal {
 sealed class StockAsset {
  public string Name,Url,Digest;public int Size;public bool Git;
  public void Verify(byte[] bytes){if(bytes==null||bytes.Length!=Size)throw new InvalidOperationException("Official file length mismatch.");string actual;if(Git){using(var h=SHA1.Create()){byte[] head=Encoding.ASCII.GetBytes("blob "+Size+"\0");h.TransformBlock(head,0,head.Length,head,0);h.TransformFinalBlock(bytes,0,bytes.Length);actual=BitConverter.ToString(h.Hash).Replace("-","");}}else actual=StockFormat.Sha(bytes);if(!string.Equals(actual,Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Official GitHub digest mismatch.");}
 }
 sealed class StockRelease {
  public string Model,Version,Pin;public StockAsset Bin,Partition;public List<StockAsset> Graphics=new List<StockAsset>();
  public StockAsset Find(string name){return Graphics.Single(x=>x.Name==name);}
 }
 static class StockFormat {
  public const int AppCap=4718592,ImgCap=7208960;
  public static string Sha(byte[] bytes){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  public static uint U32(byte[] b,int i){if(i<0||i>b.Length-4)throw new InvalidOperationException("Container length invalid.");return BitConverter.ToUInt32(b,i);}
  static string Text(byte[] b,int i,int n){int end=Array.IndexOf(b,(byte)0,i,n);if(end<0)throw new InvalidOperationException("Invalid application descriptor.");return Encoding.ASCII.GetString(b,i,end-i);}
  static bool Has(byte[] b,string text){var n=Encoding.ASCII.GetBytes(text);for(int i=0;i<=b.Length-n.Length;i++){if(b[i]!=n[0])continue;int j=1;while(j<n.Length&&b[i+j]==n[j])j++;if(j==n.Length)return true;}return false;}
  public static string App(byte[] b,string model){
   if(b==null||b.Length<144||b.Length>AppCap||b[0]!=0xe9||b[1]<1||b[1]>16||b[12]!=9||b[13]!=0||b[23]!=1||U32(b,32)!=0xabcd5432)throw new InvalidOperationException("Invalid ESP32-S3 application image.");
   string name=Text(b,80,32);if(model=="ktouch"?!name.StartsWith("K-Touch_",StringComparison.Ordinal):model!="panda"||name!="pandatouch")throw new InvalidOperationException("Stock application model mismatch.");
   int offset=24;byte chk=0xef;for(int i=0;i<b[1];i++){uint n=U32(b,offset+4);offset+=8;if(n>int.MaxValue||n>b.Length-offset)throw new InvalidOperationException("Invalid ESP32 segment.");for(int j=0;j<(int)n;j++)chk^=b[offset+j];offset+=(int)n;}
   int pad=(offset+16)&~15;if(pad+32!=b.Length||b[pad-1]!=chk)throw new InvalidOperationException("ESP image checksum or padding mismatch.");using(var h=SHA256.Create())if(!h.ComputeHash(b,0,pad).SequenceEqual(b.Skip(pad)))throw new InvalidOperationException("ESP appended image hash invalid.");
   if(model=="ktouch"?!Has(b,"window.location.hostname+`:8080`"):!Has(b,"href=\"/update-file\""))throw new InvalidOperationException("New stock WebUI route is not recognized; review required.");
   // The exact official application includes a gzip HTML graphics updater. Derive its fingerprint from that same verified BIN.
   for(int i=0;i<b.Length-3;i++){if(b[i]!=0x1f||b[i+1]!=0x8b||b[i+2]!=8)continue;try{using(var ms=new MemoryStream(b,i,b.Length-i,false))using(var gs=new GZipStream(ms,CompressionMode.Decompress))using(var dst=new MemoryStream()){byte[] tmp=new byte[8192];int n;while((n=gs.Read(tmp,0,tmp.Length))>0){if(dst.Length+n>300000)throw new InvalidDataException("Bounded updater extraction.");dst.Write(tmp,0,n);}byte[] html=dst.ToArray();if(Has(html,"BTT UPDATE")&&Has(html,"/update_filesystem")&&Has(html,"application/octet-stream;charset=UTF-8")&&Has(html,"CONFIG_FILE_MAX_SIZE=0x6e0000")){string hash=Sha(html);Array.Clear(html,0,html.Length);return hash;}}}catch(InvalidDataException){}catch(IOException){}}
   throw new InvalidOperationException("Official stock graphics updater protocol is not recognized; review required.");
  }
  static uint[] CrcTable(){var t=new uint[256];for(int i=0;i<256;i++){uint c=(uint)i<<24;for(int j=0;j<8;j++)c=(c&0x80000000)!=0?(c<<1)^0x04c11db7:c<<1;t[i]=c;}return t;}
  static readonly uint[] CrcT=CrcTable();
  public static uint Crc(byte[] b,int start,int count){uint c=0xffffffff;for(int i=start;i<start+count;i++)c=(c<<8)^CrcT[(c>>24)^b[i]];return c;}
  public static void Graphics(byte[] b,bool language){
   if(b==null||b.Length<4096||b.Length>ImgCap)throw new InvalidOperationException("Invalid graphics package size.");uint baseSize=U32(b,0);if(baseSize<4096||baseSize>int.MaxValue||baseSize%4096!=0||baseSize>b.Length-8)throw new InvalidOperationException("Vendor graphics base container invalid.");int n=(int)baseSize;if(U32(b,n+4)!=0x5aa5||Crc(b,0,n)!=U32(b,n))throw new InvalidOperationException("Vendor graphics base CRC or marker invalid.");
   if(!language){if(b.Length!=n+8)throw new InvalidOperationException("Unexpected graphics extension.");return;}
   int at=(n+8+4095)&~4095;if(at>b.Length-12||U32(b,at)!=0xaddf5aa5)throw new InvalidOperationException("Language graphics extension marker missing.");for(int i=n+8;i<at;i++)if(b[i]!=0)throw new InvalidOperationException("Language graphics padding invalid.");if(Crc(b,at,b.Length-at-4)!=U32(b,b.Length-4))throw new InvalidOperationException("Language graphics CRC invalid.");
  }
  public static void Partition(byte[] b){if(b.Length!=3072)throw new InvalidOperationException("Vendor partition metadata length.");string[] names={"nvs","otadata","app0","app1","spiffs","coredump"};uint[] off={36864,57344,65536,4784128,9502720,16711680},sizes={20480,8192,4718592,4718592,7208960,65536};byte[] types={1,1,0,0,1,1},subs={2,0,16,17,130,3};for(int i=0;i<names.Length;i++){int j=i*32;if(b[j]!=0xaa||b[j+1]!=0x50||b[j+2]!=types[i]||b[j+3]!=subs[i]||U32(b,j+4)!=off[i]||U32(b,j+8)!=sizes[i]||Text(b,j+12,16)!=names[i]||U32(b,j+28)!=0)throw new InvalidOperationException("Unknown vendor partition layout; restore blocked.");}}
 }
 static class StockGitHub {
  static readonly string[] Hosts={"api.github.com","github.com","raw.githubusercontent.com","release-assets.githubusercontent.com","objects.githubusercontent.com"};
  static HttpWebRequest Request(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"||!Hosts.Contains(u.Host)||!u.IsDefaultPort||u.UserInfo.Length!=0)throw new InvalidOperationException("Unapproved GitHub origin.");ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;var r=(HttpWebRequest)WebRequest.Create(u);r.UserAgent="KTouchManager-StockRestore";r.AllowAutoRedirect=false;r.Proxy=null;r.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);r.Timeout=30000;r.ReadWriteTimeout=30000;r.KeepAlive=false;r.Accept="application/vnd.github+json, application/octet-stream";return r;}
  static byte[] Fetch(string url,int max,int exact=0){for(int i=0;i<5;i++){var q=Request(url);using(var r=(HttpWebResponse)q.GetResponse()){int code=(int)r.StatusCode;if(code>=300&&code<400){url=new Uri(q.RequestUri,r.Headers["Location"]).AbsoluteUri;continue;}if(code!=200)throw new InvalidOperationException("Official GitHub source unavailable.");if(r.ContentLength>max||(exact>0&&r.ContentLength>=0&&r.ContentLength!=exact))throw new InvalidOperationException("Official asset size mismatch.");using(var s=r.GetResponseStream())using(var m=new MemoryStream()){byte[] buf=new byte[8192];int n;while((n=s.Read(buf,0,buf.Length))>0){if(m.Length+n>max)throw new InvalidOperationException("Official asset exceeds bounded memory.");m.Write(buf,0,n);}if(exact>0&&m.Length!=exact)throw new InvalidOperationException("Official asset incomplete.");return m.ToArray();}}}throw new InvalidOperationException("Too many GitHub redirects.");}
  static object Json(string url){return Config.J.DeserializeObject(Encoding.UTF8.GetString(Fetch(url,2000000)));}
  static Dictionary<string,object> D(object x){var d=Config.Dict(x);if(d==null)throw new InvalidOperationException("Unexpected official metadata.");return d;}
  static IEnumerable<Dictionary<string,object>> Rows(object x){var a=x as System.Collections.IEnumerable;if(a==null||a is string)throw new InvalidOperationException("Unexpected official asset list.");return a.Cast<object>().Select(D);}
  static Version V(string n){Version v;if(!Regex.IsMatch(n??"",@"\Av[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\z")||!Version.TryParse(n.Substring(1),out v))return null;return v;}
  static StockAsset KAsset(Dictionary<string,object>d,string commit,string version,string name,int cap){if(Config.Text(d,"name")!=name||Config.Text(d,"type")!="file")throw new InvalidOperationException("Stock file mismatch.");string sha=Config.Text(d,"sha");long size=Config.Num(d,"size");if(!Regex.IsMatch(sha,@"\A[a-f0-9]{40}\z")||size<=0||size>cap)throw new InvalidOperationException("Stock Git blob metadata invalid.");return new StockAsset{Name=name,Size=(int)size,Digest=sha,Git=true,Url="https://raw.githubusercontent.com/bigtreetech/K-Touch/"+commit+"/"+version+"/"+name};}
  public static StockRelease Discover(string model){
   if(model=="ktouch"){const string root="https://api.github.com/repos/bigtreetech/K-Touch";string commit=Config.Text(D(Json(root+"/commits/master")),"sha");if(!Regex.IsMatch(commit,@"\A[a-f0-9]{40}\z"))throw new InvalidOperationException("Invalid official commit pin.");var dirs=Rows(Json(root+"/contents?ref="+commit)).Where(x=>Config.Text(x,"type")=="dir"&&V(Config.Text(x,"name"))!=null).OrderByDescending(x=>V(Config.Text(x,"name"))).ToList();if(dirs.Count==0)throw new InvalidOperationException("No stable K-Touch firmware directory.");string v=Config.Text(dirs[0],"name");var files=Rows(Json(root+"/contents/"+v+"?ref="+commit)).ToList();string prefix="K-Touch_"+v+"_";Func<string,Dictionary<string,object>> find=n=>files.Single(x=>Config.Text(x,"name")==n);var r=new StockRelease{Model=model,Version=v,Pin=commit,Bin=KAsset(find(prefix+"firmware.bin"),commit,v,prefix+"firmware.bin",StockFormat.AppCap),Partition=KAsset(find(prefix+"partition.bin"),commit,v,prefix+"partition.bin",3072)};r.Graphics.Add(KAsset(find(prefix+"product.img"),commit,v,prefix+"product.img",StockFormat.ImgCap));return r;
   }if(model!="panda")throw new InvalidOperationException("Select an official stock model.");var release=D(Json("https://api.github.com/repos/bigtreetech/PandaTouch/releases/latest"));string tag=Config.Text(release,"tag_name");if(Config.Bool(release,"draft")||Config.Bool(release,"prerelease")||!tag.StartsWith("release/v")||V(tag.Substring(8))==null)throw new InvalidOperationException("Unsupported official stable Panda release scheme.");string v2=tag.Substring(8);string prefix2="panda_touch-"+v2;var p=new StockRelease{Model=model,Version=v2,Pin=tag};foreach(var a in Rows(release["assets"])){string name=Config.Text(a,"name");bool bin=name==prefix2+".bin",img=name==prefix2+".img"||Regex.IsMatch(name,@"\A[a-z]{2}-[A-Z]{2}\.img\z");if(!bin&&!img)continue;string digest=Config.Text(a,"digest");long size=Config.Num(a,"size");string url="https://github.com/bigtreetech/PandaTouch/releases/download/"+tag+"/"+name;if(Config.Text(a,"browser_download_url")!=url||!Regex.IsMatch(digest,@"\Asha256:[a-f0-9]{64}\z")||size<=0||size>(bin?StockFormat.AppCap:StockFormat.ImgCap))throw new InvalidOperationException("Invalid or unmatched official release asset.");var asset=new StockAsset{Name=name,Size=(int)size,Digest=digest.Substring(7),Url=url};if(bin){if(p.Bin!=null)throw new InvalidOperationException("Ambiguous stock BIN.");p.Bin=asset;}else{if(p.Graphics.Any(x=>x.Name==name))throw new InvalidOperationException("Duplicate language graphics.");p.Graphics.Add(asset);}}if(p.Bin==null||p.Graphics.Count==0)throw new InvalidOperationException("Matching BIN/IMG missing.");return p;
  }
  public static byte[] Load(StockAsset a){var b=Fetch(a.Url,a.Size,a.Size);try{a.Verify(b);return b;}catch{Array.Clear(b,0,b.Length);throw;}}
 }
 sealed class StockSession:IDisposable {
  public StockRelease Release;public StockAsset Gfx;public byte[] Bin,Img;public string WebHash;public bool FirstSent,GraphicsSent;public string DeviceId;public string Ip;
  public static StockSession Prepare(StockRelease r,string graphics){var s=new StockSession{Release=r,Gfx=r.Find(graphics)};try{if(r.Partition!=null){var p=StockGitHub.Load(r.Partition);try{StockFormat.Partition(p);}finally{Array.Clear(p,0,p.Length);}}s.Bin=StockGitHub.Load(r.Bin);s.WebHash=StockFormat.App(s.Bin,r.Model);s.Img=StockGitHub.Load(s.Gfx);StockFormat.Graphics(s.Img,Regex.IsMatch(s.Gfx.Name,@"\A[a-z]{2}-[A-Z]{2}\.img\z"));return s;}catch{s.Dispose();throw;}}
  public bool Fits(Dictionary<string,object>h){return h!=null&&Config.Num(h,"stock_api")==1&&Config.Bool(h,"stock_layout")&&!Config.Bool(h,"trial")&&Config.Num(h,"next_slot_size")>=Bin.Length&&Config.Num(h,"stock_img_capacity")>=Img.Length;}
  public void Dispose(){if(Bin!=null){Array.Clear(Bin,0,Bin.Length);Bin=null;}if(Img!=null){Array.Clear(Img,0,Img.Length);Img=null;}}
 }
}
