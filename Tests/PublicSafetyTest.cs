using System;
using System.IO;
namespace KTouchLocal {
 static class PublicSafetyTest {
  static int n=0;
  static void Check(bool yes,string name){n++;if(!yes)throw new Exception("FAIL "+name);}
  static void Refuses(Action a,string name){bool blocked=false;try{a();}catch(InvalidOperationException){blocked=true;}Check(blocked,name);}
  static void Main(){
   Check(Config.EndpointIp=="","empty setup");
   Check(Config.EndpointLabel=="Not configured","unset label");
   Refuses(()=>Config.RequireEndpoint(),"require endpoint");
   Refuses(()=>Device.Health(),"no HTTP before explicit config");
   Check(!Config.RegionalFeeds,"regional feeds default disabled");
   Check(Config.ValidateEndpoint("192.168.100.25")=="192.168.100.25","synthetic private address accepted");
   Check(Config.ValidateEndpoint("203.0.113.10")==""&&Config.ValidateEndpoint("127.0.0.1")==""&&Config.ValidateEndpoint("https://192.168.100.25")==""&&Config.ValidateEndpoint("192.168.100.255")==""&&Config.ValidateEndpoint("192.168.100.0")=="","reject public loopback URL broadcast network");
   Check(LocalManagerTools.Candidates(null,null).Length==0,"no implicit discovery");
   Check(LocalManagerTools.Candidates("192.168.100.25",null).Length==1,"exact discovery candidate only, no probe");
   Refuses(()=>{using(var p=BuiltInCustom.Load("011")){}},"no local reviewed package, refuse");
   Check(!Directory.Exists(Config.Base),"fixture did not create runtime config");
   Console.WriteLine("PUBLIC SOURCE GUARDS "+n+"/"+n+" PASS");
  }
 }
}