using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Text;using System.Security.Cryptography;using KTouchLocal;
class ReleaseNamingQA {
 static int n;static void C(bool b,string s){if(!b)throw new Exception("FAIL "+s);n++;Console.WriteLine("PASS "+s);}
 static Dictionary<string,object> Asset(string tag,string name,string digest,long len,string slug){return new Dictionary<string,object>{{"name",name},{"state","uploaded"},{"size",len},{"digest","sha256:"+digest},{"browser_download_url",ReleaseChecker.AssetRoute(slug,tag,name)}};}
 static string Listing(string tag,params object[] assets){return Config.J.Serialize(new object[]{new Dictionary<string,object>{{"draft",false},{"prerelease",false},{"tag_name",tag},{"assets",assets}}});}
 static ReleaseRecord Select(string tag,params object[] assets){return ReleaseChecker.Select(Listing(tag,assets),"Stable",new Version(0,18,0));}
 static void Main(){string tag="v0.19.0",d=new string('a',64),e=new string('b',64),slug=ReleaseChecker.NewSlug;
 var canonical=Asset(tag,ReleaseChecker.SetupName,d,1234,slug);var legacy=Asset(tag,ReleaseChecker.LegacySetupName,d,1234,slug);
 C(ReleaseChecker.Current==new Version(0,19,0),"current desktop version 0.19.0");
 C(Select(tag,canonical).AssetName=="GlanceForgeManagerSetup.exe","canonical release recognized");C(Select(tag,legacy).AssetName=="KTouchManagerSetup.exe","legacy exact release recognized");C(Select(tag,legacy,canonical).AssetName==ReleaseChecker.SetupName,"canonical preferred with identical dual assets");C(Select(tag,canonical,legacy).AssetName==ReleaseChecker.SetupName,"asset order independent");
 C(Select(tag,canonical,Asset(tag,ReleaseChecker.LegacySetupName,e,1234,slug))==null,"dual digest mismatch rejected");C(Select(tag,canonical,Asset(tag,ReleaseChecker.LegacySetupName,d,1235,slug))==null,"dual length mismatch rejected");C(Select(tag,canonical,canonical)==null&&Select(tag,legacy,legacy)==null,"duplicate same-name rows rejected");
 C(Select(tag,canonical,Asset(tag,ReleaseChecker.LegacySetupName,d,1234,ReleaseChecker.LegacySlug))==null,"cross repository alias refused");
 var malformed=Asset(tag,ReleaseChecker.LegacySetupName,d,1234,slug);malformed["state"]="new";C(Select(tag,canonical,malformed)==null,"incomplete alias refuses ambiguity");
 var arbitrary=new Dictionary<string,object>(legacy);arbitrary["name"]="GlanceForgeManagerSetup-v0.19.0.exe";C(Select(tag,arbitrary)==null,"unreviewed filename refused");
 C(ReleaseChecker.Select(Listing(tag,canonical),"Stable",ReleaseChecker.Current)==null,"current version does not prompt update");
 try{ReleaseChecker.AssetRoute(slug,tag,"../GlanceForgeManagerSetup.exe");throw new Exception("FAIL traversal");}catch(InvalidOperationException){C(true,"asset path traversal refused");}
 var record=Select(tag,legacy);record.AssetName=ReleaseChecker.SetupName;int calls=0;try{ReleaseChecker.DownloadCore(record,"unused",u=>{calls++;return new byte[0];},(u,len)=>{calls++;return new byte[0];});throw new Exception("FAIL tamper");}catch(InvalidOperationException){C(calls==0,"changed asset name refuses before network/disk");}
 C(!KTouchShared.PublisherTrust.Available,"unsigned release automatic install remains blocked");
 Console.WriteLine(n+"/"+n+" actual naming metadata tests PASS; synthetic responses only");}
}