using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;

namespace KTouchSetup {
 internal static class Tests {
  static int pass;
  static List<string> log=new List<string>();
  static void Check(bool b,string label){if(!b)throw new Exception("FAIL "+label);pass++;log.Add("PASS "+label);}
  static void Refuse(Action a,string label){try{a();}catch{Check(true,label);return;}throw new Exception("FAIL "+label);}
  internal static int Run(string requested){
   string tmp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
   string root=Path.GetFullPath(requested).TrimEnd(Path.DirectorySeparatorChar);
   if(!root.StartsWith(tmp+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(root).StartsWith("KTouchManagerSetup-QA-",StringComparison.Ordinal)||Directory.Exists(root)||File.Exists(root))return 9;
   Directory.CreateDirectory(root);string receipt=Path.Combine(root,"qa.log");
   try{
    var embedded=Core.Embedded();Check(embedded.Length==8&&embedded.Select(x=>x.Path).SequenceEqual(Core.PayloadNames),"exact eight public payload paths");
    Check(embedded.All(x=>!x.Path.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)&&!x.Path.EndsWith(".img",StringComparison.OrdinalIgnoreCase)&&!x.Path.Contains("dpapi")),"no firmware images or tokens");
    Refuse(()=>Core.Target(Core.DataPath),"protected data folder rejected");Refuse(()=>Core.Target(Path.GetPathRoot(root)),"drive root rejected");Refuse(()=>Core.Target(@"\\example.invalid\share"),"UNC refused");Refuse(()=>Core.Target("relative"),"relative path refused");
    string data=Path.Combine(root,"synthetic-settings");Directory.CreateDirectory(data);string sentinel=Path.Combine(data,"paired-manager.dpapi");File.WriteAllText(sentinel,"fixture-not-a-real-token");string dataHash=Core.HashFile(sentinel);
    string target=Path.Combine(root,"App with space");string backup=Core.Install(target);Check(backup==""&&Directory.Exists(target),"actual fresh install");var installed=Core.VerifyExisting(target);Check(installed.Length==9,"actual ownership manifest and setup executable");
    Check(installed.All(x=>File.Exists(Path.Combine(target,x.Path.Replace('/',Path.DirectorySeparatorChar)))),"all installed files exist");Check(Core.HashFile(Path.Combine(target,Core.SetupName))==Core.HashFile(Core.SelfPath),"actual cached uninstaller identity");
    Check(Core.HashFile(sentinel)==dataHash,"external synthetic settings untouched");
    string link=Path.Combine(root,"test-shortcut.lnk");Core.Shortcut(target,link);Check(File.Exists(link)&&Core.OwnedShortcut(target,link),"actual native Windows shortcut target and --manager");Check(Core.ShortcutUsesIcon(target,link),"native shortcut points to embedded Manager icon");
    string oldLink=Path.Combine(root,"old-brand.lnk"),newLink=Path.Combine(root,"new-brand.lnk");Core.Shortcut(target,oldLink);Core.MigrateShortcut(target,newLink,oldLink);Check(File.Exists(newLink)&&Core.OwnedShortcut(target,newLink)&&!File.Exists(oldLink),"owned legacy shortcut migrated to new brand");File.WriteAllText(oldLink,"unrelated legacy shortcut");string oldHash=Core.HashFile(oldLink);Core.MigrateShortcut(target,newLink,oldLink);Check(Core.HashFile(oldLink)==oldHash,"unrelated legacy shortcut preserved");File.Delete(newLink);File.Delete(oldLink);
    string linkUnowned=Path.Combine(root,"not-owned.lnk");File.WriteAllText(linkUnowned,"unrelated");string linkHash=Core.HashFile(linkUnowned);Refuse(()=>Core.Shortcut(target,linkUnowned),"unrelated shortcut overwrite refused");Check(Core.HashFile(linkUnowned)==linkHash,"unrelated shortcut unchanged");
    string unrelated=Path.Combine(root,"unrelated");Directory.CreateDirectory(unrelated);string unrelatedFile=Path.Combine(unrelated,"do-not-touch.txt");File.WriteAllText(unrelatedFile,"sentinel");string unrelatedHash=Core.HashFile(unrelatedFile);Refuse(()=>Core.Install(unrelated),"nonempty unowned folder refused");Refuse(()=>Core.Uninstall(unrelated),"unowned uninstall refused");Check(Core.HashFile(unrelatedFile)==unrelatedHash,"unowned content unchanged");
    string extra=Path.Combine(target,"my-notes.txt");File.WriteAllText(extra,"preserve");Refuse(()=>Core.Install(target),"upgrade with unowned extra file refused");Refuse(()=>Core.Uninstall(target),"uninstall with unowned extra file refused");Check(File.ReadAllText(extra)=="preserve","extra content untouched");File.Delete(extra);
    string manager=Path.Combine(target,"KTouchManager.exe");byte[] original=File.ReadAllBytes(manager);File.WriteAllText(manager,"tampered");Refuse(()=>Core.Install(target),"modified managed executable upgrade refused");Refuse(()=>Core.Uninstall(target),"modified managed executable removal refused");Check(File.ReadAllText(manager)=="tampered","modified file not overwritten or removed");File.WriteAllBytes(manager,original);
    string marker=Path.Combine(target,Core.Mark);string valid=File.ReadAllText(marker);File.WriteAllText(marker,valid.Replace("KTouchManager.exe","../outside.exe"));Refuse(()=>Core.VerifyExisting(target),"path traversal manifest rejected");File.WriteAllText(marker,valid);
    backup=Core.Install(target);Check(Directory.Exists(target)&&Directory.Exists(backup)&&backup.StartsWith(target+".backup-",StringComparison.Ordinal),"actual upgrade keeps previous verified backup");Check(Core.VerifyExisting(backup).Length==9&&Core.VerifyExisting(target).Length==9,"current and prior verified after upgrade");Check(Core.HashFile(sentinel)==dataHash,"upgrade preserves external settings");
    Core.Uninstall(target);Check(!Directory.Exists(target)&&Directory.Exists(backup),"actual uninstall removes managed program only, keeps backup");Check(Core.HashFile(sentinel)==dataHash,"uninstall preserves external settings and pairing");
    Check(Core.OwnedShortcut(target,link),"matching shortcut identity remains discoverable even after target removed");File.Delete(link);Check(!File.Exists(link),"synthetic optional shortcut removed");Core.Uninstall(backup);Check(!Directory.Exists(backup),"verified backup removable explicitly by own installer");
    string empty=Path.Combine(root,"empty-folder");Directory.CreateDirectory(empty);Check(Core.Install(empty)==""&&Core.VerifyExisting(empty).Length==9,"actual empty dedicated folder install");Core.Uninstall(empty);Check(!Directory.Exists(empty),"empty dedicated folder uninstall");
    Check(File.Exists(unrelatedFile)&&File.Exists(sentinel)&&File.Exists(linkUnowned),"all unrelated fixture files preserved");
    log.Add(pass+"/"+pass+" actual setup tests PASS; local isolated fixture only; no real settings, registry, network, app launch, firmware or pairing.");
    File.WriteAllLines(receipt,log,new UTF8Encoding(false));return 0;
   }catch(Exception e){log.Add(e.ToString());File.WriteAllLines(receipt,log,new UTF8Encoding(false));return 7;}
  }
 }
}
