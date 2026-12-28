using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;

namespace KTouchLocal {
 static class Config { static Config(){}
  public static readonly string Base=ProfileRuntime.Base;
  public static readonly string Token=Path.Combine(Base,"paired-usage.dpapi");
  public static readonly string OldBridge=Path.Combine(Base,"DashboardBridge.ps1");
  public static readonly string Work=Base;
  public static readonly string Python=ReadLocalOption("python-path.txt");
  public static readonly string Exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
  public static readonly string StopEvent="Local\\KTouchLocalBridge_Stop_v1"+ProfileRuntime.Suffix,RefreshEvent="Local\\KTouchLocalBridge_Refresh_v1"+ProfileRuntime.Suffix,WorkerMutex="Local\\KTouchLocalBridge_Worker_v1"+ProfileRuntime.Suffix;
  public static string ReadLocalOption(string name){try{string p=Path.Combine(Base,name);if(File.Exists(p)&&new FileInfo(p).Length<=4096)return File.ReadAllText(p).Trim();}catch{}return "";}
  public static readonly string EndpointIp=ValidateEndpoint(ReadLocalOption("device-ip.txt"));
  public static string ValidateEndpoint(string text){try{return StockCustomTransport.LocalIp(text);}catch{return "";}}
  public static readonly string Endpoint="http://"+(EndpointIp.Length==0?"127.0.0.1":EndpointIp);
  public static string EndpointLabel{get{return EndpointIp.Length==0?"Not configured":EndpointIp;}}
  public static string RequireEndpoint(){if(EndpointIp.Length==0)throw new InvalidOperationException("Configure the device IP before connecting. See README.");return Endpoint;}
  public static bool RegionalFeeds{get{return ReadLocalOption("regional-feeds.txt")=="enabled";}}
  public static string HostFolder{get{return Path.Combine(Path.GetDirectoryName(Exe),"Host");}}
  public static readonly JavaScriptSerializer J=new JavaScriptSerializer{MaxJsonLength=1000000};
  public static long Now(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;}
  public static long Epoch(DateTime d){return (long)(d.ToUniversalTime()-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;}
  public static string Clean(object o,int n=60){string s=Regex.Replace(Convert.ToString(o)??"","[^ -~]"," ").Trim();return s.Length>n?s.Substring(0,n):s;}
  public static Dictionary<string,object> Dict(object x){return x as Dictionary<string,object>;}
  public static string Text(Dictionary<string,object>d,string key,string fallback=""){object x;return d!=null&&d.TryGetValue(key,out x)?Convert.ToString(x):fallback;}
  public static bool Bool(Dictionary<string,object>d,string key){return string.Equals(Text(d,key),"True",StringComparison.OrdinalIgnoreCase);}
  public static long Num(Dictionary<string,object>d,string key,long fallback=-1){long n;return long.TryParse(Text(d,key),out n)?n:fallback;}
  public static string FormatEpoch(long t){return t>0?new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(t).ToLocalTime().ToString("MMM d, h:mm tt"):"Not available";}
  public static string[] Row(string l,object v){return new[]{Clean(l,24),Clean(v)};}
  public static Dictionary<string,object> Page(int page,IEnumerable<string[]> rows,string status="OK"){return new Dictionary<string,object>{{"version",1},{"page",page},{"observed",Now()},{"status",status},{"rows",rows.ToArray()}};}
  public static string FileHash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 }
 sealed class Device {
  // The only credential is the random device-scoped token previously paired with consent.
  // Windows DPAPI CurrentUser format used by ConvertFrom-SecureString. No ChatGPT credentials.
  static string Auth(){
   if(!File.Exists(Config.Token))throw new InvalidOperationException("Pair the K-Touch local bridge first.");
   string hex=File.ReadAllText(Config.Token).Trim();
   if(!Regex.IsMatch(hex,@"\A[0-9a-fA-F]{100,4096}\z")||hex.Length%2!=0)throw new InvalidOperationException("Local pairing file is invalid.");
   byte[] enc=new byte[hex.Length/2],raw=null;
   try{for(int i=0;i<enc.Length;i++)enc[i]=Convert.ToByte(hex.Substring(i*2,2),16);
    raw=ProtectedData.Unprotect(enc,null,DataProtectionScope.CurrentUser);
    string key=Encoding.Unicode.GetString(raw);if(!Regex.IsMatch(key,@"\A[a-f0-9]{32}\z"))throw new InvalidOperationException("Local pairing token is invalid.");
    return "Basic "+Convert.ToBase64String(Encoding.ASCII.GetBytes("usage:"+key));
   }finally{Array.Clear(enc,0,enc.Length);if(raw!=null)Array.Clear(raw,0,raw.Length);}
  }
  static string Req(string path,string payload,bool auth){
   if(path!="/health"&&path!="/dashboard/poll"&&path!="/dashboard"&&path!="/usage")throw new InvalidOperationException("Unapproved route.");
   var req=(HttpWebRequest)WebRequest.Create(Config.RequireEndpoint()+path);req.Proxy=null;req.AllowAutoRedirect=false;req.Timeout=6000;req.ReadWriteTimeout=6000;req.KeepAlive=false;
   req.Method=payload==null?"GET":"POST";if(auth)req.Headers[HttpRequestHeader.Authorization]=Auth();
   if(payload!=null){var b=Encoding.UTF8.GetBytes(payload);req.ContentType="application/json";req.ContentLength=b.Length;using(var s=req.GetRequestStream())s.Write(b,0,b.Length);}
   try{using(var r=(HttpWebResponse)req.GetResponse())using(var st=r.GetResponseStream())using(var sr=new StreamReader(st,Encoding.UTF8)){var text=sr.ReadToEnd();if(text.Length>100000)throw new InvalidOperationException("Oversized device response.");return text;}}
   catch(WebException e){var resp=e.Response as HttpWebResponse;if(resp!=null){int status=(int)resp.StatusCode;resp.Close();throw new InvalidOperationException("K-Touch returned HTTP "+status+".");}throw new InvalidOperationException("K-Touch unreachable on local network.");}
  }
  public static Dictionary<string,object> Health(){return Config.Dict(Config.J.DeserializeObject(Req("/health",null,false)));}
  public static Dictionary<string,object> Poll(){return Config.Dict(Config.J.DeserializeObject(Req("/dashboard/poll","",true)));}
  public static bool PushPage(Dictionary<string,object> page){string body=Config.J.Serialize(page);if(body.Length>15000)throw new InvalidOperationException("Oversized page.");string r=Req("/dashboard",body,true);return r=="Dashboard snapshot accepted"||r=="Dashboard snapshot already current";}
  public static bool Usage(Dictionary<string,object> data){string r=Req("/usage",Config.J.Serialize(data),true);return r=="Usage snapshot accepted";}
 }
 sealed class WorkerRef {public int Pid;public bool Old;public string Name;}
 static class Processes {
  public static List<WorkerRef> Find(){
   var o=new List<WorkerRef>();using(var s=new ManagementObjectSearcher("SELECT ProcessId,Name,CommandLine FROM Win32_Process WHERE Name='pwsh.exe' OR Name='powershell.exe' OR Name='"+Path.GetFileName(Config.Exe).Replace("'","''")+"'"))using(var rows=s.Get()){
    foreach(ManagementObject r in rows){try{int pid=Convert.ToInt32(r["ProcessId"]);if(pid==Process.GetCurrentProcess().Id)continue;string line=Convert.ToString(r["CommandLine"]);if(String.IsNullOrEmpty(line))continue;bool old=line.IndexOf(Config.OldBridge,StringComparison.OrdinalIgnoreCase)>=0&&Regex.IsMatch(line,@"(?:^|\s)-Loop(?:\s|$)",RegexOptions.IgnoreCase);bool native=ProfileRuntime.MatchesBridge(line,Config.Exe,ProfileRuntime.Id);if(old||native)o.Add(new WorkerRef{Pid=pid,Old=old,Name=old?"Existing PowerShell bridge":"Local native bridge"});}finally{r.Dispose();}}
   }return o;
  }
  public static string Start(){
   var a=Find();if(a.Count>0)return a.Count==1?"Bridge already running (PID "+a[0].Pid+").":"Duplicate bridge detected; no new process started.";
   var p=Process.Start(new ProcessStartInfo(Config.Exe,ProfileRuntime.BridgeArguments){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Config.Work});
   if(p==null)throw new InvalidOperationException("Could not start local bridge.");int pid=p.Id;p.Dispose();return "Started local bridge (PID "+pid+").";
  }
  public static string Stop(){
   var a=Find();if(a.Count==0)return "No bridge is running.";if(a.Count>1)return "Multiple bridge processes detected; stop them individually rather than guessing.";
   var w=a[0];
   if(!w.Old){using(var evt=EventWaitHandle.OpenExisting(Config.StopEvent)){evt.Set();}return "Local bridge stop requested; current read may finish first.";}
   // Only the exact prior script path and -Loop process identified twice; never an unrelated PowerShell.
   if(!Find().Any(x=>x.Pid==w.Pid&&x.Old))return "Existing bridge already stopped.";
   using(var proc=Process.GetProcessById(w.Pid)){proc.Kill();proc.WaitForExit(3000);}return "Existing local PowerShell bridge stopped.";
  }
  public static bool SignalRefresh(){var a=Find();if(a.Count!=1||a[0].Old)return false;try{using(var e=EventWaitHandle.OpenExisting(Config.RefreshEvent)){e.Set();return true;}}catch(WaitHandleCannotBeOpenedException){return false;}}
 }
 static class StartupShortcut {
  static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"K-Touch Local Bridge"+ProfileRuntime.Suffix+".lnk");
  static object Call(object o,string method,System.Reflection.BindingFlags flags,params object[] args){return o.GetType().InvokeMember(method,flags,null,o,args);}
  static void Release(object o){if(o!=null&&System.Runtime.InteropServices.Marshal.IsComObject(o))System.Runtime.InteropServices.Marshal.FinalReleaseComObject(o);}
  static bool Matches(object link){var get=System.Reflection.BindingFlags.GetProperty;return String.Equals(Convert.ToString(Call(link,"TargetPath",get)),Config.Exe,StringComparison.OrdinalIgnoreCase)&&Convert.ToString(Call(link,"Arguments",get))==ProfileRuntime.BridgeArguments;}
  public static bool Enabled(){if(!File.Exists(PathName))return false;object shell=null,link=null;try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));link=Call(shell,"CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,PathName);return Matches(link);}finally{Release(link);Release(shell);}}
  public static string Set(bool on){object shell=null,link=null;try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));link=Call(shell,"CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,PathName);
   if(File.Exists(PathName)&&!Matches(link))throw new InvalidOperationException("An unrelated startup shortcut already exists; nothing changed.");
   if(!on){if(File.Exists(PathName))File.Delete(PathName);return "Start at Windows sign-in disabled.";}
   var set=System.Reflection.BindingFlags.SetProperty;Call(link,"TargetPath",set,Config.Exe);Call(link,"Arguments",set,ProfileRuntime.BridgeArguments);Call(link,"WorkingDirectory",set,Config.Work);Call(link,"Description",set,"GlanceForge local dashboard updater");Call(link,"IconLocation",set,Config.Exe+",0");Call(link,"Save",System.Reflection.BindingFlags.InvokeMethod);return "Start at Windows sign-in enabled.";
  }finally{Release(link);Release(shell);}}
 }
 static class LocalData {
  static string Try(Func<string> f){try{return f();}catch{return "NOT AVAILABLE";}}
  static object Wmi(string query,string prop){using(var s=new ManagementObjectSearcher(query))using(var rows=s.Get()){foreach(ManagementObject r in rows){using(r){return r[prop];}}}throw new Exception("Counter unavailable");}
  static Dictionary<string,object> Pc(){
   string cpu=Try(()=>String.Format("{0:0} %",Convert.ToDouble(Wmi("SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'","PercentProcessorTime"))));
   string ram=Try(()=>{using(var s=new ManagementObjectSearcher("SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem"))using(var rows=s.Get()){foreach(ManagementObject r in rows)using(r){double a=Convert.ToDouble(r["TotalVisibleMemorySize"]),b=Convert.ToDouble(r["FreePhysicalMemory"]);if(a<=0)throw new Exception();return String.Format("{0:0.0} / {1:0.0} GB ({2:0} %)",(a-b)/1048576,a/1048576,100*(a-b)/a);}}throw new Exception();});
   string disk=Try(()=>{var d=new DriveInfo(Environment.GetEnvironmentVariable("SystemDrive"));return String.Format("{0:0.0} GB FREE / {1:0} GB",d.AvailableFreeSpace/1073741824.0,d.TotalSize/1073741824.0);});
   string gpu=Try(()=>{double peak=-1;using(var s=new ManagementObjectSearcher("SELECT UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"))using(var rows=s.Get()){foreach(ManagementObject r in rows)using(r){peak=Math.Max(peak,Convert.ToDouble(r["UtilizationPercentage"]));}}if(peak<0)throw new Exception();return String.Format("{0:0} % PEAK ENGINE",Math.Min(100,peak));});
   return Config.Page(10,new[]{Config.Row("HOST",Environment.MachineName),Config.Row("CPU UTILIZATION",cpu),Config.Row("RAM IN USE",ram),Config.Row("SYSTEM DRIVE",disk),Config.Row("GPU ENGINE LOAD",gpu),Config.Row("TEMPERATURES","NO VERIFIED SENSOR API")});
  }
  static NetworkInterface Adapter(out IPAddress gw,out IPAddress ip){gw=null;ip=null;foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;var p=n.GetIPProperties();var g=p.GatewayAddresses.FirstOrDefault(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&!a.Address.Equals(IPAddress.Any));if(g==null)continue;var a1=p.UnicastAddresses.FirstOrDefault(a=>a.Address.AddressFamily==AddressFamily.InterNetwork);gw=g.Address;ip=a1==null?null:a1.Address;return n;}return null;}
  static Dictionary<string,object> Network(int p){
   IPAddress gw,ip;var n=Adapter(out gw,out ip);if(n==null)return Config.Page(p,new[]{Config.Row("HOST",Environment.MachineName),Config.Row("ADAPTER","NO ACTIVE DEFAULT IPV4 GATEWAY")},"UNAVAILABLE");
   string rate=n.Speed>0?String.Format("{0:0} MBPS",n.Speed/1e6):"NOT AVAILABLE";var s=n.GetIPStatistics();
   if(p==11)return Config.Page(11,new[]{Config.Row("HOST",Environment.MachineName),Config.Row("ADAPTER",n.Name),Config.Row("LOCAL IPV4",ip),Config.Row("GATEWAY",gw),Config.Row("NEGOTIATED LINK",rate),Config.Row("TOTAL RECEIVED/SENT",String.Format("{0:0.00} / {1:0.00} GB",s.BytesReceived/1073741824.0,s.BytesSent/1073741824.0))});
   var vals=new List<long>();var sw=Stopwatch.StartNew();using(var ping=new Ping()){for(int i=0;i<3;i++){try{var r=ping.Send(gw,700);if(r.Status==IPStatus.Success)vals.Add(r.RoundtripTime);}catch{}Thread.Sleep(300);}}
   var e=n.GetIPStatistics();sw.Stop();double t=sw.Elapsed.TotalSeconds;string traffic=(t>0&&e.BytesReceived>=s.BytesReceived&&e.BytesSent>=s.BytesSent)?String.Format("{0:0.00} / {1:0.00} MBPS",8*(e.BytesReceived-s.BytesReceived)/t/1e6,8*(e.BytesSent-s.BytesSent)/t/1e6):"NOT AVAILABLE";
   string latency=vals.Count>0?String.Format("{0:0.0} MS AVG ({1}/3 REPLIES)",vals.Average(),vals.Count):"NO GATEWAY REPLY";
   return Config.Page(12,new[]{Config.Row("HOST",Environment.MachineName),Config.Row("GATEWAY LATENCY",latency),Config.Row("LINK RATE",rate),Config.Row("LIVE DOWN / UP",traffic),Config.Row("MEASUREMENT","ACTUAL LOCAL TRAFFIC SAMPLE"),Config.Row("INTERNET SPEED TEST","NOT RUN - LINK RATE IS NOT WAN SPEED")});
  }
  static Dictionary<string,object> Public(int p,string deviceRepo=null,int city=-1){
   if(!File.Exists(Config.Python))return Config.Page(p,new[]{Config.Row("SOURCE","LOCAL PYTHON RUNTIME UNAVAILABLE")},"UNAVAILABLE");
   string script=Path.Combine(Config.HostFolder,p<=15?"PublicWeather.py":"PublicExtras.py");
   string args="-B \""+script+"\" --page "+p;
   if((p==13||p==14||p==15||p==17||p==18)&&(!Config.RegionalFeeds||city<0||city>=6)){var disabled=Config.Page(p,new[]{Config.Row("SOURCE","SELECT REGION / ENABLE LOCAL FEEDS")},"UNAVAILABLE");if(city>=0&&city<6)disabled["city"]=city;return disabled;}if(city>=0 && city<6 && (p==13||p==14||p==15||p==17||p==18)){script=Path.Combine(Path.GetDirectoryName(Config.Exe),"Host","PublicLocation012.py");if(!File.Exists(script)){var unavailable=Config.Page(p,new[]{Config.Row("SOURCE","UPDATED LOCATION BRIDGE REQUIRED")},"UNAVAILABLE");unavailable["city"]=city;return unavailable;}args="-B \""+script+"\" --page "+p+" --city "+city+" --cache-dir \""+Path.Combine(Config.Work,"LocationCache012")+"\"";}
   if(p>=16&&!(city>=0&&city<6&&(p==17||p==18))){args+=" --cache-dir \""+Path.Combine(Config.Base,"PublicExtrasCache")+"\"";string repoFile=Path.Combine(Config.Base,"public-repo.txt");string repo=deviceRepo;if(repo==null&&File.Exists(repoFile))repo=File.ReadAllText(repoFile).Trim();if(repo!=null&&repo.Length<=95&&Regex.IsMatch(repo,@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z")&&!repo.Split('/').Any(x=>x=="."||x==".."))args+=" --repo "+repo;}
   using(var proc=Process.Start(new ProcessStartInfo(Config.Python,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Config.Base})){
    var read=proc.StandardOutput.ReadToEndAsync();var err=proc.StandardError.ReadToEndAsync();if(!proc.WaitForExit(45000)){try{proc.Kill();}catch{}throw new InvalidOperationException("Public source timed out.");}
    if(proc.ExitCode!=0)throw new InvalidOperationException("Public source unavailable.");string text=read.Result;if(text.Length>200000)throw new InvalidOperationException("Public source result oversized.");
    var obj=Config.J.DeserializeObject(text) as object[];if(obj==null||obj.Length==0)throw new InvalidOperationException("Invalid public source.");
    foreach(var item in obj){var d=Config.Dict(item);if(Config.Num(d,"page")==p)return d;}throw new InvalidOperationException("Requested public page unavailable.");
   }
  }
  public static Dictionary<string,object> Get(int p,string deviceRepo=null,int city=-1){try{if(p==10)return Pc();if(p==11||p==12)return Network(p);if(p>=13&&p<=19)return Public(p,deviceRepo,city);if(p==23&&!Config.RegionalFeeds){var disabled=Config.Page(p,new[]{Config.Row("SOURCE","ENABLE LOCAL REGION FEEDS")},"UNAVAILABLE");if(city>=0&&city<6)disabled["city"]=city;return disabled;}if(p>=21&&p<=23)return MonitorSources.Get(p,city,p==23?new MonitorConfig():MonitorConfig.Load());if(p>=24&&p<=26)return WidgetSnapshots.Get(p,city);throw new InvalidOperationException("Invalid page.");}catch{var unavailable=Config.Page(p,new[]{Config.Row("SOURCE","UNAVAILABLE - RETRY LATER")},"UNAVAILABLE");if(city>=0&&city<6&&(p==13||p==14||p==18))unavailable["city"]=city;return unavailable;}}
 }
 static class Worker {
  static long boot=-1;static int lastCity=-1;static readonly Dictionary<int,long> attempts=new Dictionary<int,long>(),seen=new Dictionary<int,long>();
  static string LogPath{get{return Path.Combine(Config.Work,"bridge-status.log");}}
  static void Log(string s){try{Directory.CreateDirectory(Config.Work);if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>131072)File.WriteAllText(LogPath,"");File.AppendAllText(LogPath,DateTime.Now.ToString("HH:mm:ss")+" "+s+Environment.NewLine);}catch{}}
  internal static int ReviewedPollMax(Dictionary<string,object> poll,Func<Dictionary<string,object>> health){int api=(int)Config.Num(poll,"catalog_api");if(api==3)return 23;object raw,trial;if(poll==null||!poll.TryGetValue("catalog_api",out raw)||!((raw is int&&(int)raw==4)||(raw is long&&(long)raw==4))||!poll.TryGetValue("trial",out trial)||!(trial is bool)||(bool)trial)return 19;try{var h=health();if(!ManagerDevice.Schema4Available(h))return 19;object x,y;if(poll.TryGetValue("widgets_api",out x)&&h.TryGetValue("widgets_api",out y)&&((x is int&&(int)x==1)||(x is long&&(long)x==1))&&((y is int&&(int)y==1)||(y is long&&(long)y==1)))return 26;return 23;}catch{return 19;}}
  public static string Cycle(bool ignoreOther=false){
   if(!ignoreOther&&Processes.Find().Count>0)return "Another local bridge is already running.";
   var poll=Device.Poll();if(Config.Bool(poll,"trial"))return "Firmware trial must be kept before updates.";
   long b=Config.Num(poll,"boot");if(b!=boot){boot=b;attempts.Clear();seen.Clear();}
   int selectedCity=Config.Num(poll,"device_prefs_api")==1?(int)Config.Num(poll,"city",-1):-1;if(selectedCity!=lastCity){lastCity=selectedCity;foreach(int id in new[]{13,14,18,23,24,25,26}){attempts.Remove(id);seen.Remove(id);}}var pages=new SortedSet<int>();int a=(int)Config.Num(poll,"active"),mask=(int)Config.Num(poll,"requests",0);
   int max=ReviewedPollMax(poll,Device.Health);if((a>=10&&a<=19)||(a>=21&&a<=max))pages.Add(a);for(int p=10;p<=max;p++)if(p!=20&&(mask&(1<<(p-10)))!=0)pages.Add(p);
   foreach(int id in MonitorNotificationStore.Background(poll,MonitorNotificationStore.LoadMask(),attempts,Config.Now(),max))pages.Add(id);if(pages.Count==0)return "No local data page requested.";
   var messages=new List<string>();
   foreach(int p in pages){long now=Config.Now(),last;bool request=(mask&(1<<(p-10)))!=0;if(attempts.TryGetValue(p,out last)&&now-last<15)continue;attempts[p]=now;
    try{var data=LocalData.Get(p,poll.ContainsKey("github_repo")?Config.Text(poll,"github_repo"):null,selectedCity);long observed=Config.Num(data,"observed");if(!request&&seen.TryGetValue(p,out last)&&last==observed)continue;
     if(Device.PushPage(data)){MonitorNotificationStore.Observe(data);seen[p]=observed;string m="PAGE "+p+" acknowledged";messages.Add(m);Log(m);}else{messages.Add("PAGE "+p+" not acknowledged");}}
    catch(Exception){messages.Add("PAGE "+p+" unavailable; retry later");Log("PAGE "+p+" unavailable");}
   }
   return messages.Count>0?String.Join("; ",messages):"Rate limits apply; current sample unchanged.";
  }
  public static void Run(){
   Directory.CreateDirectory(Config.Work);bool created;
   using(var m=new Mutex(true,Config.WorkerMutex,out created)){
    if(!created)return;
    try{
     if(Processes.Find().Count>0){Log("Another bridge is already running; no duplicate.");return;}
     using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Config.StopEvent))
     using(var refresh=new EventWaitHandle(false,EventResetMode.AutoReset,Config.RefreshEvent)){
      stop.Reset();Log("Native local bridge started.");
      do{try{if(Processes.Find().Count>0){Log("Another bridge became active; stopping native worker.");break;}Cycle(true);}catch{Log("Device offline / not paired; retry later.");}int w=WaitHandle.WaitAny(new WaitHandle[]{stop,refresh},15000);if(w==0)break;}while(true);
     }Log("Native local bridge stopped.");
    }finally{m.ReleaseMutex();}
   }
  }
 }
 static class Manual {
  public static Dictionary<string,object> Create(int p5,long r5,int p7,long r7,string plan,long now){
   if(!new[]{"Free","Plus","Pro","Team","Business","Enterprise","Edu","Unknown"}.Contains(plan))throw new InvalidOperationException("Choose a valid plan.");
   if(!Pair(p5,r5,now,18000)||!Pair(p7,r7,now,604800))throw new InvalidOperationException("Enter actual reset times within their window or mark unknown.");
   return new Dictionary<string,object>{{"version",1},{"observed",now},{"p5",p5},{"r5",r5},{"p7",p7},{"r7",r7},{"plan",plan}};
  }
  static bool Pair(int p,long reset,long now,long span){return p==-1?reset==0:p>=0&&p<=100&&reset>=now&&reset<=now+span+60;}
  public static string Send(Dictionary<string,object>d){if(!Device.Usage(d))throw new InvalidOperationException("Usage update was not acknowledged.");Directory.CreateDirectory(Config.Work);string path=Path.Combine(Config.Work,"manual-usage-latest.json");File.WriteAllText(path,Config.J.Serialize(d));return "Manual usage acknowledged by K-Touch.";}
  public static Tuple<Dictionary<string,object>,string> Last(){
   var options=new[]{Tuple.Create(Path.Combine(Config.Work,"manual-usage-latest.json"),"Manual local entry"),Tuple.Create(Path.Combine(Config.Base,"verified-usage-latest.json"),"Dot-provided verified entry")};
   Dictionary<string,object> best=null;string src="No local sample";
   foreach(var p in options)try{var d=Config.Dict(Config.J.DeserializeObject(File.ReadAllText(p.Item1)));if(Config.Num(d,"observed")>Config.Num(best,"observed")){best=d;src=p.Item2;}}catch{}
   return Tuple.Create(best,src);
  }
 }
}
