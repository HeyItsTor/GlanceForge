using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;using KTouchShared;

[assembly:AssemblyTitle("GlanceForge Manager Setup")]
[assembly:AssemblyProduct("GlanceForge Manager")]
[assembly:AssemblyVersion("0.19.0.0")]
[assembly:AssemblyFileVersion("0.19.0.0")]
namespace KTouchSetup {
 internal sealed class Entry {
  internal string Path, Hash; internal long Bytes;
  internal Entry(string p,long b,string h){Path=p;Bytes=b;Hash=h;}
 }
 internal static class Core {
  internal const string Mark=".ktouch-manager-install-v1", SetupName="GlanceForgeManagerSetup.exe", LegacySetupName="KTouchManagerSetup.exe", ManagerName="GlanceForgeManager.exe", LegacyManagerName="KTouchManager.exe";
  internal const string Product="KTouchManager.Public.Windows";
  internal const string RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\KTouchManagerPublic";
  internal static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  internal static readonly string DefaultPath=System.IO.Path.Combine(Home,"Programs","KTouch Manager");
  internal static readonly string DataPath=System.IO.Path.Combine(Home,"KTouchManager");
  internal static readonly string[] PayloadNames={ManagerName,"Configure-Device.ps1","README.md","THIRD_PARTY.md","sample-config.example.txt","Host/PublicExtras.py","Host/PublicLocation012.py","Host/PublicWeather.py"};
  static readonly Assembly Self=Assembly.GetExecutingAssembly();
  internal static string SelfPath {get{return Self.Location;}}
  internal static string HashStream(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
  internal static string HashFile(string path){using(var st=File.OpenRead(path))return HashStream(st);}
  internal static bool Hex(string s){return s!=null&&s.Length==64&&s.All(c=>(c>='0'&&c<='9')||(c>='a'&&c<='f'));}
  static string Full(string p){return System.IO.Path.GetFullPath(p).TrimEnd(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar);}
  static bool Same(string a,string b){return string.Equals(Full(a),Full(b),StringComparison.OrdinalIgnoreCase);}
  static bool Under(string a,string b){return Same(a,b)||Full(a).StartsWith(Full(b)+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
  internal static string Target(string raw){
   if(string.IsNullOrWhiteSpace(raw)||!System.IO.Path.IsPathRooted(raw)||raw.StartsWith(@"\\")||raw.Contains("\0"))throw new InvalidOperationException("Choose an absolute folder on a local drive.");
   if(raw.Length<3||raw[1]!=':'||(raw[2]!=System.IO.Path.DirectorySeparatorChar&&raw[2]!=System.IO.Path.AltDirectorySeparatorChar)||raw.IndexOf(':',2)>=0)throw new InvalidOperationException("Choose an absolute local drive path.");
   string path=Full(raw);string root=System.IO.Path.GetPathRoot(path);
   if(string.IsNullOrEmpty(root)||Same(path,root)||root.Length!=3||root[1]!=':'||Under(path,DataPath)||Under(DataPath,path))throw new InvalidOperationException("The app folder must be separate from local settings and cannot be a drive root.");
   foreach(string protectedRoot in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})if(!string.IsNullOrWhiteSpace(protectedRoot)&&(Under(path,protectedRoot)||Under(protectedRoot,path)))throw new InvalidOperationException("Choose a per-user writable directory, not a Windows or program-files folder.");
   var dir=new DirectoryInfo(path);for(var p=dir;p!=null;p=p.Parent){if(p.Exists&&(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Symbolic links/junctions are not valid install folders.");}
   return path;
  }
  static string At(string root,string relative){
   if(!PayloadNames.Contains(relative)&&relative!=SetupName&&relative!=LegacySetupName&&relative!=LegacyManagerName&&relative!=Mark)throw new InvalidOperationException("Unrecognized package path.");
   string p=Full(System.IO.Path.Combine(root,relative.Replace('/',System.IO.Path.DirectorySeparatorChar)));if(!Under(p,root)||Same(p,root))throw new InvalidOperationException("Package path escaped target.");return p;
  }
  static Entry[] Parse(string raw,bool installed){
   string[] lines=raw.Replace("\r","").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
   if(lines.Length<PayloadNames.Length+1||lines.Length>PayloadNames.Length+3||lines[0]!=Product)throw new InvalidDataException("Invalid install/package ownership manifest.");
   var entries=new List<Entry>();var names=new HashSet<string>(StringComparer.Ordinal);foreach(string line in lines.Skip(1)){var v=line.Split('|');long len;if(v.Length!=3||!long.TryParse(v[1],out len)||len<1||len>100000000||!Hex(v[2])||!names.Add(v[0])||(!PayloadNames.Contains(v[0])&&!(installed&&(v[0]==SetupName||v[0]==LegacySetupName||v[0]==LegacyManagerName))))throw new InvalidDataException("Invalid package entry.");entries.Add(new Entry(v[0],len,v[2]));}
   bool common=PayloadNames.Where(x=>x!=ManagerName).All(names.Contains);
   bool modern=common&&names.Contains(ManagerName)&&(!installed?names.Count==PayloadNames.Length:names.Contains(SetupName)&&!names.Contains(LegacySetupName)&&names.Count==PayloadNames.Length+1+(names.Contains(LegacyManagerName)?1:0));
   bool old=installed&&common&&!names.Contains(ManagerName)&&names.Contains(LegacyManagerName)&&names.Contains(LegacySetupName)&&!names.Contains(SetupName)&&names.Count==PayloadNames.Length+1;
   if(!modern&&!old)throw new InvalidDataException("Incomplete or mixed package entries.");
   if(modern&&names.Contains(LegacyManagerName)){var direct=entries.Single(e=>e.Path==ManagerName);var alias=entries.Single(e=>e.Path==LegacyManagerName);if(direct.Hash!=alias.Hash||direct.Bytes!=alias.Bytes)throw new InvalidDataException("Legacy executable alias must match canonical Manager.");}
   return entries.ToArray();
  }
  internal static Entry[] Embedded(){
   using(var s=Self.GetManifestResourceStream("ktouch.setup.manifest")){if(s==null||s.Length>16384)throw new InvalidDataException("Setup package manifest missing.");using(var r=new StreamReader(s,Encoding.UTF8))return Parse(r.ReadToEnd(),false);}
  }
  internal static string Marker(Entry[] entries){return Product+"\n"+string.Join("\n",entries.Select(x=>x.Path+"|"+x.Bytes+"|"+x.Hash))+"\n";}
  internal static Entry[] ReadMarker(string target){string mark=At(target,Mark);if(!File.Exists(mark)||new FileInfo(mark).Length>16384||(File.GetAttributes(mark)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("This folder is not a verified GlanceForge Manager installer-owned folder.");return Parse(File.ReadAllText(mark,Encoding.UTF8),true);}
  static bool FileMatches(string target,Entry e){string p=At(target,e.Path);var info=new FileInfo(p);return info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)==0&&info.Length==e.Bytes&&HashFile(p)==e.Hash;}
  internal static Entry[] VerifyExisting(string raw){
   string target=Target(raw);if(!Directory.Exists(target))throw new InvalidOperationException("No verified installation at that folder.");
   Entry[] entries=ReadMarker(target);var allowed=new HashSet<string>(entries.Select(x=>x.Path),StringComparer.Ordinal);allowed.Add(Mark);
   // Never traverse or rename unexpected directories/files; refuse instead, preserving them.
   foreach(string p in Directory.GetFileSystemEntries(target)){string name=System.IO.Path.GetFileName(p);if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Installation contains a link; no files changed.");if(Directory.Exists(p)){if(name!="Host")throw new InvalidOperationException("Installation contains an unrelated directory; no files changed.");foreach(string child in Directory.GetFileSystemEntries(p)){if(Directory.Exists(child)||(File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0||!allowed.Contains("Host/"+System.IO.Path.GetFileName(child)))throw new InvalidOperationException("Installation contains an unrelated file or link; no files changed.");}}else if(!allowed.Contains(name))throw new InvalidOperationException("Installation contains an unrelated file; no files changed.");}
   foreach(var e in entries)if(!FileMatches(target,e))throw new InvalidOperationException("Installation file missing or modified: "+e.Path+". No files changed.");
   return entries;
  }
  static void DeleteKnown(string dir,Entry[] entries,bool marker){
   // Path scoped by verified manifest; no recursive delete.
   foreach(var e in entries){string p=At(dir,e.Path);if(File.Exists(p))File.Delete(p);}
   if(marker&&File.Exists(At(dir,Mark)))File.Delete(At(dir,Mark));
   string host=System.IO.Path.Combine(dir,"Host");if(Directory.Exists(host)&&!Directory.EnumerateFileSystemEntries(host).Any())Directory.Delete(host);
   if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
  }
  static string UniqueSibling(string target,string kind){return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(target),System.IO.Path.GetFileName(target)+"."+kind+"-"+Guid.NewGuid().ToString("N"));}
  static Entry[] BuildStage(string stage,bool keepLegacy){
   var entries=Embedded();foreach(var e in entries){using(var st=Self.GetManifestResourceStream("ktouch.setup."+e.Path.Replace('/','.'))){if(st==null||st.Length!=e.Bytes||HashStream(st)!=e.Hash)throw new InvalidDataException("Bundled payload failed integrity verification: "+e.Path);}}
   Directory.CreateDirectory(stage);Directory.CreateDirectory(System.IO.Path.Combine(stage,"Host"));
   foreach(var e in entries){using(var st=Self.GetManifestResourceStream("ktouch.setup."+e.Path.Replace('/','.')))using(var writer=new FileStream(At(stage,e.Path),FileMode.CreateNew,FileAccess.Write,FileShare.None))st.CopyTo(writer);}
   string cached=At(stage,SetupName);File.Copy(SelfPath,cached,false);var setup=new Entry(SetupName,new FileInfo(cached).Length,HashFile(SelfPath));var all=entries.Concat(new[]{setup}).ToArray();if(keepLegacy){string alias=At(stage,LegacyManagerName);File.Copy(At(stage,ManagerName),alias,false);var e=entries.Single(x=>x.Path==ManagerName);all=all.Concat(new[]{new Entry(LegacyManagerName,e.Bytes,e.Hash)}).ToArray();}File.WriteAllText(At(stage,Mark),Marker(all),new UTF8Encoding(false));foreach(var e in all)if(!FileMatches(stage,e))throw new InvalidDataException("Staged bytes mismatch.");return all;
  }
  internal static void RefuseRunningManager(string target){foreach(string name in new[]{ManagerName,LegacyManagerName})foreach(var p in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(name))){using(p){string exe=null;try{exe=p.MainModule.FileName;}catch{}if(exe!=null&&Same(exe,At(target,name)))throw new InvalidOperationException("Close the exact installed Manager and its local bridge before continuing. Nothing was stopped.");}}}
  internal static string Install(string raw){
   string target=Target(raw);RefuseRunningManager(target);if(File.Exists(target))throw new InvalidOperationException("Choose a folder, not a file.");bool existing=Directory.Exists(target);bool keepLegacy=false;if(existing&&Directory.EnumerateFileSystemEntries(target).Any())keepLegacy=VerifyExisting(target).Any(x=>x.Path==LegacyManagerName);
   string parent=System.IO.Path.GetDirectoryName(target);Directory.CreateDirectory(parent);Target(target);string stage=UniqueSibling(target,"stage"),backup=null;Entry[] all=null;
   try{all=BuildStage(stage,keepLegacy);VerifyExisting(stage);if(Directory.Exists(target)){if(Directory.EnumerateFileSystemEntries(target).Any()){VerifyExisting(target);backup=UniqueSibling(target,"backup");Directory.Move(target,backup);}else Directory.Delete(target);}Directory.Move(stage,target);VerifyExisting(target);return backup??"";}
   catch{if(Directory.Exists(stage)){if(all!=null)DeleteKnown(stage,all,true);else{ // cleanup only files from known staging namespace, never recurse
      DeleteKnown(stage,Embedded().Concat(new[]{new Entry(SetupName,1,new string('0',64)),new Entry(LegacyManagerName,1,new string('0',64))}).ToArray(),true);
    }}if(backup!=null&&!Directory.Exists(target)&&Directory.Exists(backup))Directory.Move(backup,target);throw;}
  }
  internal static void Uninstall(string raw){string target=Target(raw);RefuseRunningManager(target);var entries=VerifyExisting(target);string moved=UniqueSibling(target,"removing");Directory.Move(target,moved);try{DeleteKnown(moved,entries,true);}catch{throw new InvalidOperationException("Removal stopped; remaining verified files are at "+moved+". Local settings were not changed.");}}
  internal static string LinkPath {get{return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"GlanceForge Manager.lnk");}}
  internal static string LegacyLinkPath {get{return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"K-Touch Manager.lnk");}}
  static object Shell(){var t=Type.GetTypeFromProgID("WScript.Shell");if(t==null)throw new InvalidOperationException("Windows shortcut service unavailable.");return Activator.CreateInstance(t);}
  static object ShortcutObject(object shell,string path){return shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});}
  static object Property(object obj,string k){return obj.GetType().InvokeMember(k,BindingFlags.GetProperty,null,obj,null);}
  static void SetProperty(object obj,string k,object v){obj.GetType().InvokeMember(k,BindingFlags.SetProperty,null,obj,new[]{v});}
  internal static void Shortcut(string target,string path){string file=At(target,ManagerName);if(File.Exists(path)&&!OwnedShortcut(target,path))throw new InvalidOperationException("An unrelated Start Menu shortcut already exists; it was not changed.");Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));var shell=Shell();var link=ShortcutObject(shell,path);SetProperty(link,"TargetPath",file);SetProperty(link,"Arguments","--manager");SetProperty(link,"WorkingDirectory",target);SetProperty(link,"Description","GlanceForge Manager (public local-only build)");SetProperty(link,"IconLocation",file+",0");link.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);}
  internal static void MigrateShortcut(string target,string newer,string legacy){Shortcut(target,newer);if(!Same(newer,legacy)&&OwnedShortcut(target,legacy))File.Delete(legacy);}
  internal static bool ShortcutUsesIcon(string target,string path){if(!OwnedShortcut(target,path))return false;try{var l=ShortcutObject(Shell(),path);string value=Convert.ToString(Property(l,"IconLocation"));return value.StartsWith(At(target,ManagerName)+",",StringComparison.OrdinalIgnoreCase);}catch{return false;}} internal static bool OwnedShortcut(string target,string path,string arguments="--manager"){if(!File.Exists(path))return false;try{var link=ShortcutObject(Shell(),path);return new[]{ManagerName,LegacyManagerName}.Any(n=>Same(Convert.ToString(Property(link,"TargetPath")),At(target,n)))&&Convert.ToString(Property(link,"Arguments"))==arguments;}catch{return false;}}
  internal static string Registered(){using(var k=Registry.CurrentUser.OpenSubKey(RegistryPath)){if(k==null)return "";if(Convert.ToString(k.GetValue("InstallerProductId",""))!=Product)throw new InvalidOperationException("A conflicting Windows registration exists; no change was made.");return Convert.ToString(k.GetValue("InstallLocation",""));}}
  internal static void RegistryGuard(string target){string old=Registered();if(!string.IsNullOrEmpty(old)&&!Same(old,target))throw new InvalidOperationException("Another installer-owned GlanceForge Manager is registered. Uninstall it explicitly first, or choose that registered folder.");}
  internal static void Register(string target){RegistryGuard(target);using(var key=Registry.CurrentUser.CreateSubKey(RegistryPath)){key.SetValue("InstallerProductId",Product);key.SetValue("DisplayName","GlanceForge Manager (public)");key.SetValue("DisplayVersion","0.19.0");key.SetValue("Publisher","GlanceForge project (unofficial)");key.SetValue("InstallLocation",target);key.SetValue("DisplayIcon",At(target,ManagerName));key.SetValue("UninstallString","\""+At(target,SetupName)+"\" --uninstall \""+target+"\"");key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);}}
  internal static void RemoveRegistration(string target){string old=Registered();if(!string.IsNullOrEmpty(old)&&Same(old,target))Registry.CurrentUser.DeleteSubKeyTree(RegistryPath,false);if(OwnedShortcut(target,LinkPath))File.Delete(LinkPath);if(OwnedShortcut(target,LegacyLinkPath))File.Delete(LegacyLinkPath);string startup=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"K-Touch Local Bridge.lnk");if(OwnedShortcut(target,startup,"--bridge"))File.Delete(startup);string startupDir=System.IO.Path.GetDirectoryName(startup);if(Directory.Exists(startupDir))foreach(string link in Directory.GetFiles(startupDir,"K-Touch Local Bridge_*.lnk")){string name=System.IO.Path.GetFileName(link);var m=System.Text.RegularExpressions.Regex.Match(name,@"\AK-Touch Local Bridge_([a-f0-9]{32})\.lnk\z");if(m.Success&&OwnedShortcut(target,link,"--bridge --profile "+m.Groups[1].Value))File.Delete(link);}}
  internal static bool RunningFrom(string target){return Same(SelfPath,At(target,SetupName))||Same(SelfPath,At(target,LegacySetupName));}
  internal static void QueueRemoval(string target){string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"GlanceForgeManagerUninstall-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(SelfPath,file,false);var psi=new ProcessStartInfo(file,"--uninstall-worker \""+target+"\" "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true};Process.Start(psi);}
 }
 internal sealed class SetupForm:Form{
  readonly TextBox path,report;readonly CheckBox shortcut;readonly Button browse,install,remove;bool preview;
  protected override bool ShowWithoutActivation{get{return preview;}}
  internal SetupForm(string initial,bool sample=false){preview=sample;Text="GlanceForge Manager Setup";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Core.SelfPath);Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(700,430);MinimumSize=new Size(560,380);StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(16,25,35);ForeColor=Color.FromArgb(237,248,251);AutoScroll=true;
   L("GLANCEFORGE MANAGER",22,18,650,46,22,true);L("Windows user-level installer • offline • unsigned build",22,67,650,36,12,false);L("Install the public Manager and optional local bridge. No firmware is included, no configuration or pairing is changed, and nothing starts automatically.",22,107,652,64,10,false);L("Install folder",22,174,650,25,12,true);
   path=new TextBox{Text=initial,Location=new Point(22,204),Size=new Size(510,28)};Controls.Add(path);browse=B("Browse",548,199,124,36);shortcut=new CheckBox{Text="Create a Start Menu shortcut (optional)",Location=new Point(22,245),Size=new Size(650,32),ForeColor=ForeColor,Checked=false};Controls.Add(shortcut);install=B("Install / upgrade",22,289,205,45);remove=B("Uninstall",240,289,140,45);var close=B("Close",533,289,139,45);
   report=new TextBox{Location=new Point(22,349),Size=new Size(650,60),ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=preview?"OFFLINE PREVIEW — no system paths changed.":"Choose an install folder. Local settings are stored separately."};Controls.Add(report);
   browse.Click+=(s,e)=>{if(preview)return;using(var d=new FolderBrowserDialog{Description="Choose dedicated local app folder"})if(d.ShowDialog(this)==DialogResult.OK)path.Text=d.SelectedPath;};close.Click+=(s,e)=>Close();install.Click+=(s,e)=>{if(preview)return;try{string target=Core.Target(path.Text);Core.RegistryGuard(target);if(MessageBox.Show(this,"Install or upgrade the unsigned public manager in:\n"+target+"\n\nNo firmware, autorun, pairing or settings changes. Existing verified installation is backed up.","Confirm installation",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;string backup=Core.Install(target);string extra="";try{Core.Register(target);if(shortcut.Checked)Core.MigrateShortcut(target,Core.LinkPath,Core.LegacyLinkPath);}catch(Exception ex){extra=" Optional Windows registration/shortcut not completed: "+ex.Message;}report.Text="Installed. Nothing launched. "+(backup.Length>0?"Previous verified app backup: "+backup+" ":"")+extra;}catch(Exception ex){report.Text=ex.Message;}};
   remove.Click+=(s,e)=>{if(preview)return;try{string target=Core.Target(path.Text);if(MessageBox.Show(this,"Remove the verified installed program only? Settings and pairing files remain separate and untouched.","Confirm uninstall",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;Core.VerifyExisting(target);if(Core.RunningFrom(target)){Core.QueueRemoval(target);Close();return;}Core.Uninstall(target);Core.RemoveRegistration(target);report.Text="Program removed. Settings and pairing preserved.";}catch(Exception ex){report.Text=ex.Message;}};
  }
  void L(string t,int x,int y,int w,int h,float size,bool bold){Controls.Add(new Label{Text=t,Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=ForeColor});}
  Button B(string t,int x,int y,int w,int h){var b=new Button{Text=t,Location=new Point(x,y),Size=new Size(w,h),BackColor=Color.FromArgb(128,212,222),ForeColor=Color.FromArgb(16,25,35),FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",10,FontStyle.Bold)};Controls.Add(b);return b;}
 }
 internal static class Program{
  [STAThread] static int Main(string[] args){
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   try{
    if(args.Length==2&&args[0]=="--selftest")return Tests.Run(args[1]);
    if(args.Length==2&&args[0]=="--preview"){using(var f=new SetupForm(@"C:\Users\Example\AppData\Local\Programs\KTouch Manager",true)){f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(SystemInformation.VirtualScreen.Left-2000,SystemInformation.VirtualScreen.Top-2000);f.Show();Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(args[1]);}}return 0;}
    if(args.Length==4&&args[0]=="--auto-update"){string target=Core.Target(args[1]);if(!PublisherTrust.Available||!Core.Hex(args[3])||PublisherTrust.FileSha(Core.SelfPath)!=args[3]||!PublisherTrust.Verify(Core.SelfPath))throw new InvalidOperationException("Automatic application requires an authorized signed publisher and exact verified setup digest. Nothing installed.");Core.RegistryGuard(target);Core.VerifyExisting(target);int pid;if(int.TryParse(args[2],out pid))try{using(var prior=Process.GetProcessById(pid)){if(!prior.WaitForExit(15000))throw new InvalidOperationException("Manager did not close. Update not applied.");}}catch(ArgumentException){}string backup=Core.Install(target);Core.Register(target);MessageBox.Show("Verified Manager update applied. Reopen Manager. The previous app was preserved as a backup.","GlanceForge Manager");return 0;}
if(args.Length==3&&args[0]=="--uninstall-worker"){string target=Core.Target(args[1]);var entries=Core.VerifyExisting(target);if(Core.HashFile(Core.SelfPath)!=entries.Single(x=>x.Path==Core.SetupName||x.Path==Core.LegacySetupName).Hash)throw new InvalidOperationException("Uninstaller identity does not match installation.");int pid;if(int.TryParse(args[2],out pid))try{using(var prior=Process.GetProcessById(pid)){if(!prior.WaitForExit(10000))throw new InvalidOperationException("Close setup and retry uninstall.");}}catch(ArgumentException){}Core.Uninstall(target);Core.RemoveRegistration(target);MessageBox.Show("Program removed. Local settings and pairing preserved.","GlanceForge Manager");return 0;}
    if(args.Length==2&&args[0]=="--uninstall"){string target=Core.Target(args[1]);if(MessageBox.Show("Remove verified GlanceForge Manager program files from:\n"+target+"\nLocal settings and pairing are preserved.","Confirm uninstall",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return 1;Core.VerifyExisting(target);if(Core.RunningFrom(target)){Core.QueueRemoval(target);return 0;}Core.Uninstall(target);Core.RemoveRegistration(target);MessageBox.Show("Program removed. Local settings and pairing preserved.","GlanceForge Manager");return 0;}
    if(args.Length!=0)throw new InvalidOperationException("Unsupported Setup command.");string initial=Core.Registered();using(var form=new SetupForm(string.IsNullOrEmpty(initial)?Core.DefaultPath:initial))Application.Run(form);return 0;
   }catch(Exception ex){MessageBox.Show(ex.Message,"GlanceForge Manager Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 2;}
  }
 }
}
