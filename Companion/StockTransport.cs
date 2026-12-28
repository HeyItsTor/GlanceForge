using System;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace KTouchLocal {
 static class StockTransport {
  static HttpWebRequest Req(string url,string method){var r=(HttpWebRequest)WebRequest.Create(url);r.Method=method;r.Proxy=null;r.AllowAutoRedirect=false;r.KeepAlive=false;r.Timeout=120000;r.ReadWriteTimeout=120000;r.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);r.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;return r;}
  static byte[] Read(HttpWebRequest r,int max){try{using(var resp=(HttpWebResponse)r.GetResponse()){if((int)resp.StatusCode!=200)throw new InvalidOperationException("Unexpected stock response.");using(var s=resp.GetResponseStream())using(var m=new MemoryStream()){byte[] b=new byte[4096];int n;while((n=s.Read(b,0,b.Length))>0){if(m.Length+n>max)throw new InvalidOperationException("Oversized device response.");m.Write(b,0,n);}return m.ToArray();}}}catch(WebException e){var h=e.Response as HttpWebResponse;if(h!=null){int c=(int)h.StatusCode;h.Close();throw new InvalidOperationException("Device rejected transfer or probe (HTTP "+c+").");}throw new InvalidOperationException("Device response not confirmed; do not repeat blindly.");}}
  static string LocalIp(string ip){IPAddress a;byte[] b;if(!IPAddress.TryParse(ip??"",out a)||a.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||(b=a.GetAddressBytes())[0]==127||!(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31)||a.ToString()!=ip)throw new InvalidOperationException("Enter the exact private IPv4 address shown on stock screen.");return ip;}
  static string StockOrigin(StockSession s,string ip){return "http://"+LocalIp(ip)+(s.Release.Model=="ktouch"?":8080":"");}
  public static bool CanStart(StockSession s,Dictionary<string,object>h){return s!=null&&s.Bin!=null&&s.Img!=null&&!s.FirstSent&&s.Fits(h)&&Config.Bool(h,"stock_armed")&&Config.Num(h,"stock_target")==(s.Release.Model=="ktouch"?1:2);}
  public static void First(StockSession s,string pin,Action<long,long>progress){TransferFirst(s,pin,Device.Health(),progress,(url,method)=>Req(url,method));}
  internal static void TransferFirst(StockSession s,string pin,Dictionary<string,object>h,Action<long,long>progress,Func<string,string,HttpWebRequest> request){
   if(!CanStart(s,h)||!Regex.IsMatch(pin??"",@"\A[0-9]{5}\z"))throw new InvalidOperationException("Verified stock layout, matching physical Stock Restore window and current five-digit PIN required.");
   s.Release.Bin.Verify(s.Bin);s.Gfx.Verify(s.Img);string boundary="stock-"+Guid.NewGuid().ToString("N");byte[] a=Encoding.ASCII.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\"firmware\"; filename=\"stock.bin\"\r\nContent-Type: application/octet-stream\r\n\r\n"),z=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");var r=request(Config.RequireEndpoint()+"/stock/restore","POST");r.AllowWriteStreamBuffering=false;r.SendChunked=false;r.ContentType="multipart/form-data; boundary="+boundary;r.ContentLength=a.Length+s.Bin.Length+z.Length;r.Headers[HttpRequestHeader.Authorization]="Basic "+Convert.ToBase64String(Encoding.ASCII.GetBytes("stock:"+pin));r.Headers["X-KTouch-Size"]=s.Bin.Length.ToString();r.Headers["X-KTouch-SHA256"]=StockFormat.Sha(s.Bin);r.Headers["X-KTouch-Stock-Target"]=s.Release.Model;r.Headers["X-KTouch-Graphics-Size"]=s.Img.Length.ToString();r.Headers["X-KTouch-Graphics-SHA256"]=StockFormat.Sha(s.Img);
   s.FirstSent=true;using(var stream=r.GetRequestStream()){stream.Write(a,0,a.Length);Write(stream,s.Bin,progress);stream.Write(z,0,z.Length);}string reply=Encoding.UTF8.GetString(Read(r,4096));if(!reply.StartsWith("Verified stock application written.",StringComparison.Ordinal))throw new InvalidOperationException("Stock application acknowledgement not verified; inspect screen.");
  }
  static void Write(Stream stream,byte[] b,Action<long,long>p){int sent=0;while(sent<b.Length){int n=Math.Min(8192,b.Length-sent);stream.Write(b,sent,n);sent+=n;if(p!=null)p(sent,b.Length);}}
  public static string Probe(StockSession s,string ip){return ProbeCore(s,ip,(url,method)=>Req(url,method));}
  internal static string ProbeCore(StockSession s,string ip,Func<string,string,HttpWebRequest> request){
   if(s==null||!s.FirstSent)throw new InvalidOperationException("No stock restore session awaiting reconnect.");string exact=LocalIp(ip);var d=Config.Dict(Config.J.DeserializeObject(Encoding.UTF8.GetString(Read(request("http://"+exact+"/update/identity","GET"),4096))));if(Config.Text(d,"hardware")!="ESP32"||!Regex.IsMatch(Config.Text(d,"id"),@"\A[ -~]{1,100}\z"))throw new InvalidOperationException("Official stock identity not verified.");
   string id=Config.Text(d,"id");if(s.DeviceId!=null&&s.DeviceId!=id)throw new InvalidOperationException("Stock device identity changed; no graphics transfer.");
   byte[] page=Read(request(StockOrigin(s,exact)+(s.Release.Model=="ktouch"?"/":"/update-file"),"GET"),300000);string hash=StockFormat.Sha(page);if(hash!=s.WebHash)throw new InvalidOperationException("Stock graphics updater does not match the exact selected official BIN. No graphics transfer.");s.DeviceId=id;s.Ip=exact;return "Matching official stock updater and device identity confirmed. Verify model and firmware version on the physical display before graphics upload.";
  }
  public static void Graphics(StockSession s,string ip,Action<long,long>progress){GraphicsCore(s,ip,progress,(url,method)=>Req(url,method));}
  internal static void GraphicsCore(StockSession s,string ip,Action<long,long>progress,Func<string,string,HttpWebRequest> request){
   if(s==null||s.Img==null||!s.FirstSent||s.GraphicsSent||s.DeviceId==null||s.Ip!=ip)throw new InvalidOperationException("Verify the same physically confirmed stock screen first.");ProbeCore(s,ip,request);s.Gfx.Verify(s.Img);StockFormat.Graphics(s.Img,Regex.IsMatch(s.Gfx.Name,@"\A[a-z]{2}-[A-Z]{2}\.img\z"));
   var r=request(StockOrigin(s,ip)+"/update_filesystem","POST");r.AllowWriteStreamBuffering=false;r.SendChunked=false;r.ContentType="application/octet-stream;charset=UTF-8";r.ContentLength=s.Img.Length;s.GraphicsSent=true;using(var stream=r.GetRequestStream())Write(stream,s.Img,progress);string reply=Encoding.UTF8.GetString(Read(r,4096));if(Regex.IsMatch(reply,@"fail|error|invalid|reject|busy",RegexOptions.IgnoreCase))throw new InvalidOperationException("Vendor updater reported a failure; inspect display.");}
  public static void VerifyAfter(StockSession s,string ip){if(s==null||!s.GraphicsSent)throw new InvalidOperationException("Graphics transfer not yet attempted.");Probe(s,ip);}
 }
}
