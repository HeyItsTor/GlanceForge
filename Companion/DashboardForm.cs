using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KTouchLocal {
 class DashboardForm:Form {
  static readonly Color Bg=Color.FromArgb(18,27,33),PanelColor=Color.FromArgb(32,46,53),Accent=Color.FromArgb(89,201,190),TextColor=Color.FromArgb(234,240,237),Mut=Color.FromArgb(164,187,191),Gold=Color.FromArgb(242,193,106);
  Label device,bridge,usage,last,activity,sourceInfo; Button start,stop,refresh,push,saveRepo;TextBox repo;NumericUpDown p5,p7;DateTimePicker r5,r7;CheckBox u5,u7,startup;ComboBox plan;bool changingStartup=false;
  System.Windows.Forms.Timer timer;bool busy=false;bool isPreview=false;protected override bool ShowWithoutActivation{get{return isPreview;}}string note="Ready. This app communicates with your K-Touch over the local network only.";
  public DashboardForm(bool preview=false){
   isPreview=preview;Text="GlanceForge Local Dashboard";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Config.Exe);ClientSize=new Size(940,666);MinimumSize=new Size(956,705);MaximumSize=new Size(956,705);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=Bg;ForeColor=TextColor;Font=new Font("Segoe UI",10);
   Label title=L("GLANCEFORGE  /  LOCAL DASHBOARD",18,14,650,38,22,TextColor,true);var manage=B(this,"Manage K-Touch",735,14,185,38,Accent);manage.Click+=(a,b)=>{if(isPreview)return;using(var m=new ManagerForm())m.ShowDialog(this);};
   L("Independent local telemetry • public data sources • no ChatGPT sign-in or account access",20,55,900,26,10,Mut);
   var d=Card(20,90,440,170);var w=Card(480,90,440,170);
   LabelOn(d,"DEVICE CONNECTION",16,12,410,23,12,Accent,true);
   device=LabelOn(d,"Checking configured K-Touch…",16,42,410,70,11,TextColor);
   usage=LabelOn(d,"Usage data status: checking…",16,118,410,35,10,Mut);
   LabelOn(w,"LOCAL BRIDGE",16,12,410,23,12,Accent,true);
   bridge=LabelOn(w,"Checking local processes…",16,42,410,52,11,TextColor);
   startup=new CheckBox{Text="Start bridge at Windows sign-in",Location=new Point(16,84),Size=new Size(410,23),ForeColor=Mut,BackColor=Color.Transparent,Font=new Font("Segoe UI",9)};w.Controls.Add(startup);if(!preview)try{startup.Checked=StartupShortcut.Enabled();}catch{startup.Enabled=false;}else startup.Enabled=false;
   startup.CheckedChanged+=(s,e)=>{if(changingStartup||isPreview)return;bool enabled=startup.Checked;
    if(MessageBox.Show(this,enabled?"Start the local K-Touch bridge automatically when you sign in to Windows?":"Disable the local K-Touch bridge's sign-in startup shortcut?","Startup preference",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){changingStartup=true;startup.Checked=!enabled;changingStartup=false;return;}
    try{SetNote(StartupShortcut.Set(enabled));}catch(Exception ex){changingStartup=true;startup.Checked=!enabled;changingStartup=false;SetNote(ex.Message);}
   };
   start=B(w,"Start",16,109,124,38,Accent);stop=B(w,"Stop",148,109,124,38,Color.FromArgb(115,76,72));refresh=B(w,"Refresh",280,109,144,38,Color.FromArgb(59,83,93));
   var manual=Card(20,275,900,272);
   LabelOn(manual,"CHATGPT WORK / CODEX  •  MANUAL ENTRY",16,12,850,26,12,Accent,true);
   last=LabelOn(manual,"Last local submission: checking…",16,40,866,30,10,Mut);
   LabelOn(manual,"Enter values from official Settings → Usage. This app cannot read the account's quotas automatically.",16,70,870,28,10,Gold);
   LabelOn(manual,"5-hour remaining",16,110,170,23,10,TextColor,true);
   LabelOn(manual,"Weekly remaining",16,153,170,23,10,TextColor,true);
   p5=N(manual,184,108);p7=N(manual,184,151);
   LabelOn(manual,"%",254,111,25,24,11,Mut);LabelOn(manual,"%",254,154,25,24,11,Mut);
   LabelOn(manual,"Reset (local time)",289,110,140,23,10,TextColor);
   LabelOn(manual,"Reset (local time)",289,153,140,23,10,TextColor);
   r5=D(manual,430,108,DateTime.Now.AddHours(1));r7=D(manual,430,151,DateTime.Now.AddDays(1));
   u5=C(manual,"Unknown",685,108);u7=C(manual,"Unknown",685,151);
   u5.Checked=true;u7.Checked=true;u5.CheckedChanged+=(s,e)=>{p5.Enabled=r5.Enabled=!u5.Checked;};u7.CheckedChanged+=(s,e)=>{p7.Enabled=r7.Enabled=!u7.Checked;};p5.Enabled=r5.Enabled=p7.Enabled=r7.Enabled=false;
   LabelOn(manual,"Plan",16,206,66,24,10,TextColor,true);
   plan=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(83,201),Size=new Size(174,29),BackColor=Color.FromArgb(41,60,69),ForeColor=TextColor};plan.Items.AddRange(new object[]{"Unknown","Free","Plus","Pro","Team","Business","Enterprise","Edu"});plan.SelectedIndex=0;manual.Controls.Add(plan);
   push=B(manual,"Send actual usage",685,200,195,44,Accent);
   LabelOn(manual,"Manual entry is not independently verified. A separately enabled Dot usage feed may update it later.",16,244,866,20,9,Mut);
   var gh=Card(20,558,900,50);
   LabelOn(gh,"Optional public GitHub repo",12,13,218,27,10,Mut);
   repo=new TextBox{Location=new Point(231,12),Size=new Size(400,28),BackColor=Color.FromArgb(41,60,69),ForeColor=TextColor,BorderStyle=BorderStyle.FixedSingle};gh.Controls.Add(repo);if(!preview)try{repo.Text=File.ReadAllText(Path.Combine(Config.Base,"public-repo.txt")).Trim();}catch{}
   saveRepo=B(gh,"Save",646,7,113,36,Color.FromArgb(59,83,93));LabelOn(gh,"Owner / repo",768,14,122,24,9,Mut);
   activity=L(note,20,615,900,26,9,TextColor);
   sourceInfo=L("PC source: "+(preview?"Synthetic host":Environment.MachineName)+"  •  device: private trusted LAN  •  no automatic startup changes",20,638,900,16,8,Mut);
   start.Click+=(s,e)=>RunAction(()=>Processes.Start());stop.Click+=(s,e)=>{if(MessageBox.Show(this,"Stop only the GlanceForge local telemetry bridge? The screen and firmware will remain on.","Stop local bridge",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)RunAction(()=>Processes.Stop());};
   refresh.Click+=(s,e)=>RunAction(()=>{
    var a=Processes.Find();if(a.Count>1)return "Multiple bridge processes detected; no extra update started.";
    if(a.Count==1){if(Processes.SignalRefresh())return "Local bridge refresh requested; source rate limits apply.";return "Existing local bridge updates the open page every 15 seconds.";}
    return Worker.Cycle();
   });
   push.Click+=(s,e)=>{try{int a=u5.Checked?-1:(int)p5.Value,b=u7.Checked?-1:(int)p7.Value;long now=Config.Now(),ar=u5.Checked?0:Config.Epoch(r5.Value),br=u7.Checked?0:Config.Epoch(r7.Value);if(a<0&&b<0&&MessageBox.Show(this,"Mark both usage windows unavailable on the display?","Manual usage",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;var x=Manual.Create(a,ar,b,br,plan.SelectedItem.ToString(),now);string confirmation="Confirm these values copied from official Settings → Usage:\r\n\r\n5-hour: "+(a<0?"unknown":a+"% / reset "+Config.FormatEpoch(ar))+"\r\nWeekly: "+(b<0?"unknown":b+"% / reset "+Config.FormatEpoch(br))+"\r\n\r\nThis is a manual local entry, not an account lookup.";if(MessageBox.Show(this,confirmation,"Confirm manual usage entry",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)RunAction(()=>Manual.Send(x));}catch(Exception ex){SetNote(ex.Message);}};
   saveRepo.Click+=(s,e)=>{string v=repo.Text.Trim();if(v.Length>0&&!System.Text.RegularExpressions.Regex.IsMatch(v,@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z")){SetNote("Enter a public GitHub owner/repository name.");return;}RunAction(()=>{File.WriteAllText(Path.Combine(Config.Base,"public-repo.txt"),v);return "Public repo saved. Existing legacy bridge may require Stop / Start to load it.";});};
   timer=new System.Windows.Forms.Timer{Interval=10000};timer.Tick+=(s,e)=>RefreshStatus();
   FormClosed+=(s,e)=>timer.Stop();if(!preview)Shown+=(s,e)=>{RefreshStatus();timer.Start();};
   if(preview){var sample=new Status{Dev=new Dictionary<string,object>{{"release","ANTARIUM_KT_018"},{"trial",false},{"wifi",true},{"usage_paired",true},{"usage_snapshot",false},{"screen","HOME"}},Procs=new List<WorkerRef>(),Last=Tuple.Create(Manual.Create(-1,0,-1,0,"Unknown",Config.Now()),"Synthetic preview")};ApplyStatus(sample);SetNote("OFFLINE PREVIEW - no device, token, source or process queried.");start.Enabled=stop.Enabled=refresh.Enabled=push.Enabled=saveRepo.Enabled=false;}
  }
  Panel Card(int x,int y,int w,int h){var p=new Panel{Location=new Point(x,y),Size=new Size(w,h),BackColor=PanelColor};Controls.Add(p);return p;}
  Label L(string s,int x,int y,int w,int h,float size,Color c,bool bold=false){return LabelOn(this,s,x,y,w,h,size,c,bold);}
  Label LabelOn(Control parent,string s,int x,int y,int w,int h,float size,Color c,bool bold=false){var l=new Label{Text=s,Location=new Point(x,y),Size=new Size(w,h),ForeColor=c,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),AutoEllipsis=true};parent.Controls.Add(l);return l;}
  Button B(Control p,string s,int x,int y,int w,int h,Color c){var b=new Button{Text=s,Location=new Point(x,y),Size=new Size(w,h),BackColor=c,ForeColor=c==Accent?Bg:TextColor,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand};b.FlatAppearance.BorderSize=0;p.Controls.Add(b);return b;}
  NumericUpDown N(Control parent,int x,int y){var n=new NumericUpDown{Minimum=0,Maximum=100,Value=0,Location=new Point(x,y),Size=new Size(65,26),BackColor=Color.FromArgb(41,60,69),ForeColor=TextColor};parent.Controls.Add(n);return n;}
  DateTimePicker D(Control parent,int x,int y,DateTime v){var d=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="MMM d, yyyy  h:mm tt",Value=v,Location=new Point(x,y),Size=new Size(235,28)};parent.Controls.Add(d);return d;}
  CheckBox C(Control parent,string v,int x,int y){var b=new CheckBox{Text=v,Location=new Point(x,y),Size=new Size(124,28),ForeColor=Mut};parent.Controls.Add(b);return b;}
  void SetNote(string s){note=s;activity.Text=s;}
  void SetBusy(bool x){busy=x;start.Enabled=stop.Enabled=refresh.Enabled=push.Enabled=saveRepo.Enabled=!x;}
  class Status {public Dictionary<string,object> Dev;public string Err;public List<WorkerRef> Procs;public Tuple<Dictionary<string,object>,string> Last;}
  static Status BuildStatus(){var s=new Status();try{s.Dev=Device.Health();}catch(Exception e){s.Err=e.Message;}try{s.Procs=Processes.Find();}catch{s.Procs=null;}s.Last=Manual.Last();return s;}
  void ApplyStatus(Status s){
   if(s.Dev!=null){string state=Config.Bool(s.Dev,"trial")?"Trial - keep on K-Touch":"Accepted";device.Text=String.Format("Connected  •  {0}\r\nPage: {1}\r\nWi-Fi: {2}   |   Firmware: {3}",state,Config.Text(s.Dev,"screen","Unknown"),Config.Bool(s.Dev,"wifi")?"connected":"unavailable",Config.Text(s.Dev,"release","Unknown"));
    device.ForeColor=Config.Bool(s.Dev,"wifi")?TextColor:Gold;usage.Text="Usage: "+(Config.Bool(s.Dev,"usage_paired")?"paired":"not paired")+"  •  "+(Config.Bool(s.Dev,"usage_snapshot")?(Config.Bool(s.Dev,"usage_fresh")?"fresh":"stale")+" ("+Config.Num(s.Dev,"usage_age_s")+"s old)":"no sample");
   }else{device.Text="Configured K-Touch unavailable\r\n"+s.Err;device.ForeColor=Gold;usage.Text="Usage status unavailable";}
   if(s.Procs==null){bridge.Text="Local process status unavailable.\r\nNo new worker will start without confirmation.";bridge.ForeColor=Gold;}
   else if(s.Procs.Count==0){bridge.Text="Stopped\r\nStart the independent local updater.";bridge.ForeColor=Gold;}
   else if(s.Procs.Count==1){bridge.Text=s.Procs[0].Name+" running  •  PID "+s.Procs[0].Pid+"\r\nUpdates only open/requested pages every 15s.";bridge.ForeColor=Accent;}
   else{bridge.Text="Multiple local bridges detected.\r\nNo extra workers will be started.";bridge.ForeColor=Gold;}
   var d=s.Last.Item1;if(d!=null){long a=Config.Num(d,"p5"),b=Config.Num(d,"p7");last.Text=String.Format("Last saved local entry: {0}  •  5h: {1}  |  Weekly: {2}  •  {3}",s.Last.Item2,a<0?"unknown":a+"%",b<0?"unknown":b+"%",Config.FormatEpoch(Config.Num(d,"observed")));}else last.Text="No local usage entry saved. The device may still have a previous snapshot.";
   if(!busy){start.Enabled=s.Procs!=null&&s.Procs.Count==0;stop.Enabled=s.Procs!=null&&s.Procs.Count==1;push.Enabled=s.Dev!=null&&Config.Bool(s.Dev,"usage_paired")&&!Config.Bool(s.Dev,"trial");refresh.Enabled=true;saveRepo.Enabled=true;}
  }
  void RefreshStatus(){if(busy||IsDisposed)return;SetBusy(true);Task.Factory.StartNew<Status>(()=>BuildStatus()).ContinueWith(t=>{if(IsDisposed)return;try{BeginInvoke(new Action(()=>{SetBusy(false);if(t.Status==TaskStatus.RanToCompletion)ApplyStatus(t.Result);}));}catch{}});}
  void RunAction(Func<string> f){if(busy||isPreview)return;SetBusy(true);SetNote("Working…");Task.Factory.StartNew(()=>{string msg;try{msg=f();}catch(Exception e){msg=e.Message;}return Tuple.Create(msg,BuildStatus());}).ContinueWith(t=>{if(IsDisposed)return;try{BeginInvoke(new Action(()=>{SetBusy(false);if(t.Status==TaskStatus.RanToCompletion){SetNote(t.Result.Item1);ApplyStatus(t.Result.Item2);}else SetNote("Operation failed; no account credentials accessed.");}));}catch{}});}
  public static void CapturePreview(string path){using(var f=new DashboardForm(true)){f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(SystemInformation.VirtualScreen.Left-f.Width-120,SystemInformation.VirtualScreen.Top-f.Height-120);f.Show();Application.DoEvents();f.PerformLayout();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(path,System.Drawing.Imaging.ImageFormat.Png);}f.Hide();}}
 }
 static class Program {
  [STAThread] static void Main(string[] args){string id;try{args=ProfileRuntime.ParseArguments(args,out id);if(args.Length>0&&args[0]=="--profiles"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var picker=new ProfilePicker()){if(picker.ShowDialog()!=DialogResult.OK)return;id=picker.SelectedId;}args=new[]{"--manager"};}ProfileRuntime.Select(id??"default");bool manager=args.Length>0&&args[0]=="--manager";if(manager&&ProfileStore.Option(ProfileStore.Root,ProfileRuntime.Id,"device-ip.txt")==""){Application.EnableVisualStyles();using(var wizard=new ProfileSetupForm(ProfileStore.Require(ProfileStore.Root,ProfileRuntime.Id)))wizard.ShowDialog();}}catch(Exception ex){MessageBox.Show(ex.Message,"GlanceForge Manager profile");return;}Directory.CreateDirectory(Config.Work);
   if(args.Length>1&&args[0]=="--stock-preview"){Application.EnableVisualStyles();StockForm.Preview(args[1]);return;}if(args.Length>0&&args[0]=="--manager"){bool own;using(var mm=new Mutex(true,"Local\\KTouchManager_UI_v1"+ProfileRuntime.Suffix,out own)){if(!own)return;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new ManagerForm());mm.ReleaseMutex();}return;}if(args.Length>1&&args[0]=="--manager-preview"){Application.EnableVisualStyles();ManagerForm.Preview(args[1]);return;}if(args.Length>0&&args[0]=="--bridge"){Worker.Run();return;}
   if(args.Length>1&&args[0]=="--screenshot"){Application.EnableVisualStyles();DashboardForm.CapturePreview(args[1]);return;}
   if(args.Length>1&&args[0]=="--self-test"){SelfTest(args[1]);return;}
   bool created;using(var m=new Mutex(true,"Local\\KTouchLocalDashboard_UI_v1"+ProfileRuntime.Suffix,out created)){if(!created)return;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new DashboardForm());m.ReleaseMutex();}
  }
  static void SelfTest(string path){
   var lines=new List<string>();int pass=0,fail=0;Action<bool,string> check=(good,msg)=>{lines.Add((good?"PASS ":"FAIL ")+msg);if(good)pass++;else fail++;};
   try{var h=Device.Health();check(Config.Text(h,"release")=="ANTARIUM_KT_008"&&!Config.Bool(h,"trial")&&Config.Bool(h,"wifi"),"live v008 accepted and online");check(Config.Bool(h,"usage_paired"),"live device paired");var p=Device.Poll();check(Config.Num(p,"boot")>=0,"scoped DPAPI authentication and read-only poll acknowledged");}catch{check(false,"live device or scoped pairing unavailable");}
   try{var p=Processes.Find();check(p.Count==1,"exactly one existing bridge identified without stopping");check(p.Count==1&&p[0].Old,"existing PowerShell bridge preserved");}catch{check(false,"local process identification");}
   foreach(int q in new[]{10,11,12}){try{var d=LocalData.Get(q);check(Config.Num(d,"page")==q&&Config.Text(d,"status")=="OK","native local collector page "+q+" actual data");}catch{check(false,"native local collector page "+q);}}
   long now=Config.Now();try{var d=Manual.Create(76,now+3600,42,now+500000,"Plus",now);check(Config.Num(d,"p5")==76&&Config.Num(d,"r7")==now+500000,"synthetic manual data validation; no push");}catch{check(false,"manual data validation");}
   try{Manual.Create(101,now+100,2,now+100,"Plus",now);check(false,"invalid percentage rejected");}catch{check(true,"invalid percentage rejected");}
   try{Manual.Create(50,now+20000,80,now+500000,"Plus",now);check(false,"invalid reset window rejected");}catch{check(true,"invalid reset window rejected");}
   try{var d=Manual.Create(-1,0,-1,0,"Unknown",now);check(Config.Num(d,"p5")==-1&&Config.Num(d,"r5")==0,"unknown pair supported");}catch{check(false,"unknown pair supported");}
   try{var d=Manual.Last();check(d.Item1!=null&&Config.Num(d.Item1,"observed")>0,"actual last local usage snapshot source identified");}catch{check(false,"actual last local usage snapshot source");}
   lines.Add(pass+"/"+(pass+fail)+" checks passed; no manual snapshot or new worker sent.");File.WriteAllLines(path,lines);Environment.ExitCode=fail==0?0:4;
  }
 }
}
