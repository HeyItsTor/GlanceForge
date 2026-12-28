using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace KTouchLocal {
 sealed class CatalogConfig {
  public static readonly string[] Names={"Air Traffic","ChatGPT Usage","PC Telemetry","Network","Speed / Latency","Weather Station","Weather Radar","Earthquakes","ISS / Satellites","Sky Map","Local News","GitHub Status","Working Now","Home Assistant","Printer Monitor","Weather Alerts","Custom Widget A","Custom Widget B","Custom Widget C"};
  public static readonly int[] Min={180,0,15,15,30,300,300,300,60,300,900,300,60,30,15,300,15,15,15}, Max={1800,0,120,120,300,3600,1200,3600,120,900,3600,900,1800,3600,600,1800,3600,3600,3600};
  public int Schema=2,Rotation=0;public long Revision=1; public int Mask=8191; public int[] Order=Enumerable.Range(8,13).ToArray(),Refresh=Min.Take(13).Select((x,i)=>i==12?300:x).ToArray();public int Range=100;public bool Auto=true;public string Repo="";
  public bool Has(int id){return id>=8&&id<8+Order.Length&&(Mask&(1<<(id-8)))!=0;}
  static bool RepoValid(string s){return s!=null&&s.Length<=95&&(s.Length==0||(Regex.IsMatch(s,@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z")&&!s.Split('/').Any(x=>x=="."||x=="..")));}
  public bool Valid(){int n=Schema==1?12:Schema==2?13:Schema==3?16:Schema==4?19:0;return n>0&&(Schema>=3?(Rotation==0||(Rotation>=15&&Rotation<=300)):Rotation==0)&&Revision>=1&&Revision<=uint.MaxValue&&Mask>0&&Mask<=(1<<n)-1&&Order!=null&&Order.Length==n&&Order.Distinct().Count()==n&&Order.All(x=>x>=8&&x<8+n)&&Refresh!=null&&Refresh.Length==n&&Enumerable.Range(0,n).All(i=>Refresh[i]>=Min[i]&&Refresh[i]<=Max[i])&&(Range==25||Range==50||Range==100)&&RepoValid(Repo);}
  static int[] Arr(Dictionary<string,object>d,string k){var a=d[k] as IEnumerable;if(a==null||a is string)throw new InvalidOperationException("Invalid catalog.");return a.Cast<object>().Select(x=>Convert.ToInt32(x)).ToArray();}
  public static CatalogConfig Parse(Dictionary<string,object>d){if(d==null||(d.Count!=(Config.Num(d,"version")>=3?9:8))||(Config.Num(d,"version")!=1&&Config.Num(d,"version")!=2&&Config.Num(d,"version")!=3&&Config.Num(d,"version")!=4))throw new InvalidOperationException("Unsupported app catalog.");var c=new CatalogConfig{Schema=(int)Config.Num(d,"version"),Rotation=(int)Config.Num(d,"rotation_seconds",0),Revision=Config.Num(d,"revision"),Mask=(int)Config.Num(d,"enabled_mask"),Order=Arr(d,"order"),Refresh=Arr(d,"refresh"),Range=(int)Config.Num(d,"radar_range"),Auto=Config.Bool(d,"radar_auto"),Repo=Config.Text(d,"github_repo")};if(!c.Valid())throw new InvalidOperationException("Invalid app catalog.");return c;}
  public string Json(){if(!Valid())throw new InvalidOperationException("Keep at least one app and valid settings.");var d=new Dictionary<string,object>{{"version",Schema},{"revision",Revision},{"enabled_mask",Mask},{"order",Order},{"refresh",Refresh},{"radar_range",Range},{"radar_auto",Auto},{"github_repo",Repo}};if(Schema>=3)d["rotation_seconds"]=Rotation;return Config.J.Serialize(d);}
 }
 sealed class FirmwarePackage {
  public const long MaxBytes=4718592;public string Image,Release,Sha;public long Bytes;
  public static FirmwarePackage Load(string manifest){
   var f=new FileInfo(manifest);if(!f.Exists||f.Length>16384)throw new InvalidOperationException("Invalid release manifest.");
   var d=Config.Dict(Config.J.DeserializeObject(File.ReadAllText(manifest)));string name=Config.Text(d,"image");
   var p=new FirmwarePackage{Release=Config.Text(d,"release"),Sha=Config.Text(d,"sha256"),Bytes=Config.Num(d,"bytes"),Image=Path.Combine(f.DirectoryName,name)};
   if(Config.Text(d,"schema")!="ktouch-ota-v1"||Config.Text(d,"board")!="BTT-K-TOUCH-ESP32S3"||!Regex.IsMatch(p.Release,@"\AANTARIUM_KT_[0-9]{3}\z")||!Regex.IsMatch(p.Sha,@"\A[a-fA-F0-9]{64}\z")||p.Bytes<64||p.Bytes>MaxBytes||string.IsNullOrWhiteSpace(name)||Path.GetFileName(name)!=name||!name.EndsWith(".bin",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Not a compatible K-Touch release manifest.");
   using(var s=new FileStream(p.Image,FileMode.Open,FileAccess.Read,FileShare.Read))p.Verify(s);return p;
  }
  public void Verify(FileStream s){
   if(s.Length!=Bytes)throw new InvalidOperationException("Image byte count differs from manifest.");s.Position=0;byte[] head=new byte[24];if(s.Read(head,0,24)!=24||head[0]!=0xe9||head[12]!=9||head[13]!=0)throw new InvalidOperationException("Not an ESP32-S3 application image.");
   s.Position=0;using(var sha=SHA256.Create())if(!string.Equals(BitConverter.ToString(sha.ComputeHash(s)).Replace("-",""),Sha,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Image SHA-256 does not match manifest.");
   s.Position=0;byte[] needle=Encoding.ASCII.GetBytes(Release),buffer=new byte[8192];int at=0,n;bool found=false;while((n=s.Read(buffer,0,buffer.Length))>0&&!found){for(int i=0;i<n;i++){at=buffer[i]==needle[at]?at+1:buffer[i]==needle[0]?1:0;if(at==needle.Length){found=true;break;}}}
   if(!found)throw new InvalidOperationException("Release marker missing.");s.Position=0;
  }
  public bool Fits(Dictionary<string,object>d){return d!=null&&Config.Num(d,"next_slot_size")>=Bytes&&!Config.Bool(d,"trial")&&(Config.Text(d,"release")=="ANTARIUM_KT_008"||Config.Num(d,"manager_api")==1);}
 }
 static class ManagerToken {
  public static readonly string PathName=Path.Combine(Config.Work,"paired-manager.dpapi");
  public static bool Exists{get{return File.Exists(PathName);}}
  public static void Store(string path,string key){
   if(!Regex.IsMatch(key??"",@"\A[a-f0-9]{32}\z"))throw new InvalidOperationException("Invalid pairing response.");
   byte[] raw=Encoding.Unicode.GetBytes(key),enc=null;try{enc=ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser);string dir=Path.GetDirectoryName(path);Directory.CreateDirectory(dir);string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");var sec=new FileSecurity();sec.SetAccessRuleProtection(true,false);sec.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User,FileSystemRights.FullControl,AccessControlType.Allow));using(var f=new FileStream(tmp,FileMode.CreateNew,FileSystemRights.Write,FileShare.None,4096,FileOptions.None,sec)){byte[] text=Encoding.ASCII.GetBytes(BitConverter.ToString(enc).Replace("-",""));f.Write(text,0,text.Length);}
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }finally{Array.Clear(raw,0,raw.Length);if(enc!=null)Array.Clear(enc,0,enc.Length);}
  }
  public static string Read(string path){string h=File.ReadAllText(path).Trim();if(!Regex.IsMatch(h,@"\A[0-9a-fA-F]{100,4096}\z")||h.Length%2!=0)throw new InvalidOperationException("Invalid local pairing file.");byte[] enc=new byte[h.Length/2],raw=null;try{for(int i=0;i<enc.Length;i++)enc[i]=Convert.ToByte(h.Substring(i*2,2),16);raw=ProtectedData.Unprotect(enc,null,DataProtectionScope.CurrentUser);string k=Encoding.Unicode.GetString(raw);if(!Regex.IsMatch(k,@"\A[a-f0-9]{32}\z"))throw new InvalidOperationException("Invalid local pairing token.");return k;}finally{Array.Clear(enc,0,enc.Length);if(raw!=null)Array.Clear(raw,0,raw.Length);}}
 }
 static class ManagerDevice {
  static HttpWebRequest Request(string path,string user,string key,string method,int timeout=7000){
   if(new[]{"/manager/config","/manager/pair","/usage/pair","/update","/manager/device-preferences"}.All(x=>x!=path))throw new InvalidOperationException("Unsupported local route.");
   var r=(HttpWebRequest)WebRequest.Create(Config.RequireEndpoint()+path);r.Proxy=null;r.AllowAutoRedirect=false;r.KeepAlive=false;r.Timeout=timeout;r.ReadWriteTimeout=timeout;r.Method=method;
   r.Headers[HttpRequestHeader.Authorization]="Basic "+Convert.ToBase64String(Encoding.ASCII.GetBytes(user+":"+key));return r;
  }
  static string Response(HttpWebRequest req){try{using(var r=(HttpWebResponse)req.GetResponse())using(var s=r.GetResponseStream())using(var sr=new StreamReader(s)){char[] b=new char[4096];int n=sr.ReadBlock(b,0,b.Length);if(n==b.Length)throw new InvalidOperationException("Oversized K-Touch response.");return new string(b,0,n);}}catch(WebException e){var h=e.Response as HttpWebResponse;if(h!=null){int c=(int)h.StatusCode;h.Close();throw new InvalidOperationException("K-Touch rejected the operation (HTTP "+c+"). Check physical authorization and current configuration.");}throw new InvalidOperationException("K-Touch connection interrupted; result not confirmed.");}}
  static string JsonRequest(string path,string user,string key,string payload){var r=Request(path,user,key,payload==null?"GET":"POST");if(payload!=null){byte[] b=Encoding.UTF8.GetBytes(payload);r.ContentType="application/json";r.ContentLength=b.Length;if(b.Length>0)using(var s=r.GetRequestStream())s.Write(b,0,b.Length);}return Response(r);}
  public static bool CompatiblePreferences(Dictionary<string,object> h){return Config.Num(h,"device_prefs_api")==1&&!Config.Bool(h,"trial")&&(Config.Text(h,"release")=="ANTARIUM_KT_012"||(Config.Text(h,"release")=="ANTARIUM_KT_013"||(Config.Text(h,"release")=="ANTARIUM_KT_014"||Config.Text(h,"release")=="ANTARIUM_KT_015")));} public static DevicePreferences GetPreferences(){var h=Device.Health();if(!CompatiblePreferences(h))throw new InvalidOperationException("Compatible accepted firmware required.");return TransferPreferences(null,ManagerToken.Read(ManagerToken.PathName),Request);}
  public static DevicePreferences SavePreferences(DevicePreferences p){var h=Device.Health();if(!CompatiblePreferences(h)||!p.Valid((Config.Text(h,"release")=="ANTARIUM_KT_013"||(Config.Text(h,"release")=="ANTARIUM_KT_014"||Config.Text(h,"release")=="ANTARIUM_KT_015"))))throw new InvalidOperationException("Compatible accepted firmware required.");return TransferPreferences(p,ManagerToken.Read(ManagerToken.PathName),Request);}
  internal static DevicePreferences TransferPreferences(DevicePreferences p,string key,Func<string,string,string,string,int,HttpWebRequest> factory){if(!Regex.IsMatch(key??"",@"\A[a-f0-9]{32}\z"))throw new InvalidOperationException("Manager pairing required.");var r=factory("/manager/device-preferences","manager",key,p==null?"GET":"POST",7000);if(p!=null){byte[] b=Encoding.UTF8.GetBytes(p.Json());r.ContentType="application/json";r.ContentLength=b.Length;using(var w=r.GetRequestStream())w.Write(b,0,b.Length);}var result=DevicePreferences.Parse(Config.Dict(Config.J.DeserializeObject(Response(r))));if(p!=null&&(result.City!=p.City||result.Day!=p.Day||result.Night!=p.Night||result.Start!=p.Start||result.End!=p.End||result.Schedule!=p.Schedule||result.Revision!=(p.Revision==uint.MaxValue?1:p.Revision+1)))throw new InvalidOperationException("Device preferences acknowledgement differs from requested revision.");return result;}
  public static CatalogConfig Get(){return CatalogConfig.Parse(Config.Dict(Config.J.DeserializeObject(JsonRequest("/manager/config","manager",ManagerToken.Read(ManagerToken.PathName),null))));}
  public static CatalogConfig Save(CatalogConfig c){return CatalogConfig.Parse(Config.Dict(Config.J.DeserializeObject(JsonRequest("/manager/config","manager",ManagerToken.Read(ManagerToken.PathName),c.Json()))));}
  public static void PairManager(string admin){var h=Device.Health();if(Config.Num(h,"manager_api")!=1||Config.Bool(h,"trial"))throw new InvalidOperationException("Upgrade and keep the firmware first.");if(!Regex.IsMatch(admin??"",@"\A[A-Z2-9]{12}\z"))throw new InvalidOperationException("Enter the separate 12-character access key.");string s=JsonRequest("/manager/pair","antarium",admin,"");ManagerToken.Store(ManagerToken.PathName,s.Trim());}
  public static bool BridgeCanPair(Dictionary<string,object>h){return h!=null&&!Config.Bool(h,"trial")&&(Config.Num(h,"manager_api")==1?Config.Num(h,"bridge_pair_slots")>=0&&Config.Num(h,"bridge_pair_slots")<2:Config.Text(h,"release")=="ANTARIUM_KT_008"&&!Config.Bool(h,"usage_paired"));}
  public static void PairBridge(string admin){var h=Device.Health();if(!BridgeCanPair(h))throw new InvalidOperationException("Existing bridge is protected. Upgrade or use an available bridge slot; no token will be replaced.");if(!Regex.IsMatch(admin??"",@"\A[A-Z2-9]{12}\z"))throw new InvalidOperationException("Enter the separate access key.");if(File.Exists(Config.Token))throw new InvalidOperationException("A local usage pairing already exists; not replacing it.");string s=JsonRequest("/usage/pair","antarium",admin,"");ManagerToken.Store(Config.Token,s.Trim());}
  public static string Update(FirmwarePackage p,string key,Action<long,long> progress){
   Transfer(p,key,Device.Health(),progress,Request);
   for(int i=0;i<20;i++){Thread.Sleep(1500);try{var d=Device.Health();if(Config.Text(d,"release")==p.Release)return Config.Bool(d,"trial")?"New firmware booted in trial. Tap KEEP on K-Touch within 120 seconds.":"New firmware reported accepted; check its screen.";}catch{}}
   return "Transfer acknowledged, but reboot into candidate not confirmed. Inspect K-Touch; do not retry blindly.";
  }
  internal static void Transfer(FirmwarePackage p,string key,Dictionary<string,object> h,Action<long,long> progress,Func<string,string,string,string,int,HttpWebRequest> factory){bool legacy=Config.Text(h,"release")=="ANTARIUM_KT_008";if(!p.Fits(h)||!Config.Bool(h,"ota_armed"))throw new InvalidOperationException("Candidate does not fit or physical OTA window is closed.");
   if(legacy?!Regex.IsMatch(key??"",@"\A[A-Z2-9]{12}\z"):!Regex.IsMatch(key??"",@"\A[0-9]{5}\z"))throw new InvalidOperationException(legacy?"Enter the current legacy access key.":"Enter the five-digit OTA PIN including leading zeroes.");
   using(var s=new FileStream(p.Image,FileMode.Open,FileAccess.Read,FileShare.Read)){p.Verify(s);string boundary="ktouch-"+Guid.NewGuid().ToString("N");byte[] a=Encoding.ASCII.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\"firmware\"; filename=\"ktouch.bin\"\r\nContent-Type: application/octet-stream\r\n\r\n"),z=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");var r=factory("/update",legacy?"antarium":"ota",key,"POST",120000);r.AllowWriteStreamBuffering=false;r.SendChunked=false;r.ContentType="multipart/form-data; boundary="+boundary;r.ContentLength=a.Length+s.Length+z.Length;if(!legacy){r.Headers["X-KTouch-Size"]=p.Bytes.ToString();r.Headers["X-KTouch-SHA256"]=p.Sha;r.Headers["X-KTouch-Release"]=p.Release;}
    using(var stream=r.GetRequestStream()){stream.Write(a,0,a.Length);byte[] b=new byte[8192];int n;long sent=0;while((n=s.Read(b,0,b.Length))>0){stream.Write(b,0,n);sent+=n;if(progress!=null)progress(sent,p.Bytes);}stream.Write(z,0,z.Length);}Response(r);
   }

  }
  public static string Storage(Dictionary<string,object> h){if(h==null)return "Storage unavailable.";long physical=Config.Num(h,"flash_bytes"),slot=Config.Num(h,"running_slot_size"),next=Config.Num(h,"next_slot_size"),image=Config.Num(h,"running_image_bytes");bool known=image<=0&&Config.Text(h,"release")=="ANTARIUM_KT_008";if(known)image=1018000;return "Physical flash: "+(physical>0?physical.ToString("N0")+" bytes":"not measured")+"\r\nRunning image: "+(image>0?image.ToString("N0")+" bytes"+(known?" (known v008 release file)":" (verified image)"):"unknown")+"\r\nRunning app slot: "+(slot>0?slot.ToString("N0")+" bytes":"unknown")+"\r\nSlot headroom: "+(slot>=image&&image>0?(slot-image).ToString("N0")+" bytes":"unknown")+"\r\nInactive OTA slot: "+(next>0?next.ToString("N0")+" bytes":"unknown");}
 }
}
