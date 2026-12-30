using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Net.Http;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
[assembly:System.Reflection.AssemblyInformationalVersion("1.1.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.1.0.0")]
class Studio:Form {
 const string url="http://127.0.0.1:17860/";
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string dir=Path.Combine(root,"desktop");
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern bool SetDllDirectory(string path);
 [STAThread] static void Main(){
  bool first;
  using(var mutex=new Mutex(true,"Local\\VoxTraceStudio17860",out first)){
   using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\VoxTraceStudio17860.Show")){
    if(!first){signal.Set();return;}
    SetProcessDPIAware();SetDllDirectory(dir);
    Application.EnableVisualStyles();
    using(var studio=new Studio()){
     var listener=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>{
      try{studio.BeginInvoke((Action)studio.ShowStudio);}catch(InvalidOperationException){}
     },null,Timeout.Infinite,false);
     Application.Run(studio);
     listener.Unregister(null);
    }
   }
  }
 }
 static readonly string Project=ReadProject();
 static string ReadProject(){
  try{
   string value=File.ReadAllText(Path.Combine(dir,"repository.txt")).Trim();
   if(System.Text.RegularExpressions.Regex.IsMatch(value,@"^[A-Za-z0-9-]+/[A-Za-z0-9_][A-Za-z0-9_.-]*$"))return value;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return "Yeeexiu/VoxTrace";
 }
 static Version ReleaseVersion(string tag){
  var match=System.Text.RegularExpressions.Regex.Match(tag??"",@"^v?(\d+\.\d+\.\d+)(?:-preview\.(\d+))?$");
  Version value;
  return match.Success&&Version.TryParse(match.Groups[1].Value+"."+(match.Groups[2].Success?match.Groups[2].Value:"2147483647"),out value)?value:null;
 }
 ToolStripMenuItem update;
 bool checking;
 async Task<string> LatestStable(){
  System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
  using(var http=new HttpClient()){
   http.Timeout=TimeSpan.FromSeconds(18);
   http.DefaultRequestHeaders.UserAgent.ParseAdd("VoxTrace/"+Application.ProductVersion);
   string json=await http.GetStringAsync("https://api.github.com/repos/"+Project+"/releases/latest");
   var row=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(json);
   string tag=row["tag_name"] as string;
   if((bool)row["draft"]||(bool)row["prerelease"]||ReleaseVersion(tag)==null||tag.Contains("-"))throw new FormatException();
   return tag;
  }
 }
 async Task CheckUpdates(){
  if(checking)return;
  checking=true;
  update.Enabled=false;
  string state="error",tag="";
  try{
   if(web.CoreWebView2!=null&&web.Source!=null&&web.Source.AbsoluteUri==url)
    web.CoreWebView2.PostWebMessageAsString("version:checking:");
   tag=await LatestStable();
   var installed=ReleaseVersion(Application.ProductVersion);
   if(installed==null)throw new FormatException();
   int diff=ReleaseVersion(tag).CompareTo(installed);
   state=diff>0?"new":diff==0?"current":"ahead";
  }catch(Exception ex){
   try{File.AppendAllText(Path.Combine(dir,"updates.log"),DateTime.Now+" update check: "+ex.GetType().Name+Environment.NewLine);}catch(Exception){}
  }finally{
   checking=false;
   if(!IsDisposed&&!Disposing){
    update.Enabled=true;
    if(web.CoreWebView2!=null&&web.Source!=null&&web.Source.AbsoluteUri==url){
     web.CoreWebView2.PostWebMessageAsString("version:"+state+":"+tag);
    }else MessageBox.Show(english?"Please open the studio to check for updates.":"请在工作台加载完成后检查更新。","VoxTrace");
   }
  }
 }
 bool english;
 NotifyIcon tray;
 bool quitRequested,hideOnClose,wasMaximized;
 ToolStripMenuItem exitChoice,hideChoice;
 string preference;
 void ShowStudio(){
  Show();
  if(WindowState==FormWindowState.Minimized)WindowState=wasMaximized?FormWindowState.Maximized:FormWindowState.Normal;
  Activate();SetForegroundWindow(Handle);
 }
 void SetCloseMode(bool hide,bool save){
  hideOnClose=hide;exitChoice.Checked=!hide;hideChoice.Checked=hide;
  if(save){
   try{Directory.CreateDirectory(Path.GetDirectoryName(preference));File.WriteAllText(preference,hide?"tray":"exit");}
   catch(IOException){MessageBox.Show(this,"无法保存关闭偏好。");}
   catch(UnauthorizedAccessException){MessageBox.Show(this,"无法保存关闭偏好。");}
  }
 }
 void SetupTray(string file){
  preference=Path.Combine(Path.GetDirectoryName(file),"close-action.txt");
  var menu=new ContextMenuStrip();
  menu.ShowImageMargin=true;
  menu.Items.Add("显示主界面",null,(s,e)=>ShowStudio());
  var choice=new ToolStripMenuItem("点击关闭时");
  exitChoice=new ToolStripMenuItem("退出程序",null,(s,e)=>SetCloseMode(false,true));
  hideChoice=new ToolStripMenuItem("最小化到托盘",null,(s,e)=>SetCloseMode(true,true));
  choice.DropDownItems.Add(exitChoice);choice.DropDownItems.Add(hideChoice);menu.Items.Add(choice);
  bool hide=false;
  try{hide=File.Exists(preference)&&File.ReadAllText(preference)=="tray";}catch(IOException){}catch(UnauthorizedAccessException){}
  SetCloseMode(hide,false);
  update=new ToolStripMenuItem("检查更新");
  update.Click+=async(s,e)=>{
   ShowStudio();
   if(loading||web.CoreWebView2==null||web.Source==null||web.Source.AbsoluteUri!=url){
    MessageBox.Show(this,english?"Please wait for the studio to load.":"请等待工作台加载完成。","VoxTrace");return;
   }
   await web.ExecuteScriptAsync("window.openVersionPanel?.()");
   await CheckUpdates();
  };
  menu.Items.Add(update);
  menu.Items.Add("关于",null,async(s,e)=>{
   ShowStudio();
   if(!loading && web.CoreWebView2!=null && web.Source!=null && web.Source.AbsoluteUri==url)
    await web.ExecuteScriptAsync("window.openVersionPanel?.()");
   else MessageBox.Show(this,"声迹 VoxTrace · 1.1.0\n基于 Breeze TTS 2 的本地语音工作台。","关于声迹");
  });
  menu.Items.Add("退出",null,(s,e)=>{quitRequested=true;Close();});
  tray=new NotifyIcon{Icon=Icon,ContextMenuStrip=menu,Text="声迹 · VoxTrace",Visible=true};
  tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowStudio();};
  tray.BalloonTipClicked+=(s,e)=>ShowStudio();
  Resize+=(s,e)=>{if(WindowState!=FormWindowState.Minimized)wasMaximized=WindowState==FormWindowState.Maximized;};
  wasMaximized=WindowState==FormWindowState.Maximized;
  FormClosing+=(s,e)=>{
   if(hideOnClose&&!quitRequested&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
  };
  FormClosed+=(s,e)=>{tray.Visible=false;tray.Dispose();menu.Dispose();};
 }
 async void NotifyCompletion(object sender,CoreWebView2WebMessageReceivedEventArgs e){
  if(e.Source!=url)return;
  string message;
  try{message=e.TryGetWebMessageAsString();}catch(ArgumentException){return;}
  if(message=="check-updates"){await CheckUpdates();return;}
  if(message=="lang:en"||message=="lang:zh"){
   english=message=="lang:en";
   var items=tray.ContextMenuStrip.Items;
   string[] captions=english?new[]{"Show main window","On close","Check for updates","About","Quit"}:new[]{"显示主界面","点击关闭时","检查更新","关于","退出"};
   for(int i=0;i<captions.Length;i++)items[i].Text=captions[i];
   items[2].ToolTipText=english?"Check GitHub Releases":"查看 GitHub 发布版本";
   hideChoice.Text=english?"Minimize to tray":"最小化到托盘";
   exitChoice.Text=english?"Quit":"退出程序";
   Text=english?"VoxTrace · Voice Studio":"声迹 VoxTrace · 语音工作台";
   return;
  }
  int count;
  if(message!=null && message.StartsWith("complete:") && int.TryParse(message.Substring(9),out count) && count>0)
   tray.ShowBalloonTip(5000,english?"VoxTrace · Generation complete":"声迹 · 语音生成完成",english?"Clips ready: "+count+". Click to listen.":"共生成 "+count+" 条，点击返回工作台试听。",ToolTipIcon.Info);
 }
 Label status=new Label();
 WebView2 web=new WebView2();
 Process server;
 HttpClient client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(3)};
 Studio(){
  Text="声迹 VoxTrace · 语音工作台";StartPosition=FormStartPosition.Manual;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var area=Screen.PrimaryScreen.WorkingArea;
  float scale;using(var g=CreateGraphics())scale=g.DpiX/96f;
  MinimumSize=new Size(Math.Min(area.Width,(int)(980*scale)),Math.Min(area.Height,(int)(660*scale)));
  var file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxTraceStudio","window-size.txt");
  int w=1687,h=1304,dpi=120;
  bool maximized=false;
  try{
   var fields=File.ReadAllLines(file);
   int x,y,z;
   if(fields.Length==4 && int.TryParse(fields[0],out x) && int.TryParse(fields[1],out y)
       && int.TryParse(fields[2],out z) && x>0 && y>0 && x<=65535 && y<=65535 && z>=48 && z<=960){
    w=x;h=y;dpi=z;maximized=fields[3]=="max";
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  var ratio=96.0*scale/dpi;
  Size=new Size(Math.Min(area.Width,(int)Math.Round(w*ratio)),Math.Min(area.Height,(int)Math.Round(h*ratio)));
  // Center the restored outer bounds on the display, keeping the taskbar accessible.
  var display=Screen.PrimaryScreen.Bounds;
  Location=new Point(
   Math.Max(area.Left,Math.Min(area.Right-Width,display.Left+(display.Width-Width)/2)),
   Math.Max(area.Top,Math.Min(area.Bottom-Height,display.Top+(display.Height-Height)/2)));
  if(maximized)WindowState=FormWindowState.Maximized;
  Resize+=(s,e)=>{if(WindowState!=FormWindowState.Minimized)maximized=WindowState==FormWindowState.Maximized;};
  FormClosing+=(s,e)=>{
   var size=WindowState==FormWindowState.Normal?Size:RestoreBounds.Size;
   if(size.Width<=0 || size.Height<=0)return;
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    File.WriteAllLines(file,new[]{size.Width.ToString(),size.Height.ToString(),((int)Math.Round(96*scale)).ToString(),maximized?"max":"normal"});
   }catch(IOException){}catch(UnauthorizedAccessException){}
  };
  SetupTray(file);
  BackColor=Color.FromArgb(11,17,35);status.ForeColor=Color.Turquoise;
  status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleCenter;
  status.Font=new Font("Microsoft YaHei UI",15);status.Text="正在连接语音工作台";
  web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;
  Controls.Add(status);Controls.Add(web);status.Hide();Shown+=Launch;
 }
 ProcessStartInfo launchInfo;
 async void WatchBackend(){
  int failures=0;
  var since=Stopwatch.StartNew();
  while(!IsDisposed && !Disposing){
   await Task.Delay(1200);
   if(IsDisposed||Disposing)return;
   try{
    if(!server.HasExited)continue;
    if(since.Elapsed.TotalMinutes>3)failures=0;
    since.Restart();
    try{File.AppendAllText(Path.Combine(dir,"backend.log"),DateTime.Now+" backend exited "+server.ExitCode.ToString("X8")+Environment.NewLine);}catch(IOException){}
    if(++failures>2)throw new Exception("Repeated backend exits");
    await web.ExecuteScriptAsync("window.dispatchEvent(new Event('studioOffline'))");
    if(IsDisposed||Disposing)return;
    server.Dispose();
    server=Process.Start(launchInfo);
    for(int i=0;!server.HasExited;i++){
     if(IsDisposed||Disposing)return;
     if(await Ready()){
      if(!IsDisposed)await web.ExecuteScriptAsync("window.dispatchEvent(new Event('studioOnline'))");
      break;
     }
     if(i>240)throw new TimeoutException();
     await Task.Delay(900);
    }
   }catch(Exception){
    if(!IsDisposed&&!Disposing)MessageBox.Show(this,english?"Local service unavailable. Restart VoxTrace and check desktop/backend.log.":"本地服务未能恢复，请重启声迹并查看 desktop/backend.log。","VoxTrace");
    return;
   }
  }
 }
 async Task<bool> Ready(){
  try{return (await client.GetStringAsync(url+"health")).Contains("sample_rate") && (await client.GetStringAsync(url)).Contains("id=\"spectrum\"");}
  catch{return false;}
 }
 bool loading=true;
 async Task PrepareWindow(){
   var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxTraceStudio","WebView"));
   await web.EnsureCoreWebView2Async(env);
   web.CoreWebView2.WebMessageReceived+=NotifyCompletion;
   await web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync("if(window===top)window.voxTraceDesktop=true;");
   web.CoreWebView2.NavigationStarting+=(s,e)=>{if(!e.Uri.StartsWith(url,StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
   var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
   web.CoreWebView2.NavigationCompleted+=(s,e)=>{
    if(e.IsSuccess){
     status.Hide();web.Focus();
     if(loading)web.CoreWebView2.PostWebMessageAsString("boot:"+status.Text);
     loaded.TrySetResult(true);
    }else loaded.TrySetException(new IOException("工作台加载失败，请重新启动。"));
   };
   status.TextChanged+=(s,e)=>{
    if(loading&&loaded.Task.Status==TaskStatus.RanToCompletion&&!IsDisposed)
     web.CoreWebView2.PostWebMessageAsString("boot:"+status.Text);
   };
   // Keep the production origin so local storage, voices and the canvas survive startup.
   var core=web.CoreWebView2;
   core.AddWebResourceRequestedFilter(url,CoreWebView2WebResourceContext.Document);
   core.WebResourceRequested+=(s,e)=>{
    if(!loading||e.Request.Uri!=url||e.ResourceContext!=CoreWebView2WebResourceContext.Document)return;
    var page=File.ReadAllText(Path.Combine(root,"breeze-tts","breeze_infer","web.html"));
    page=page.Replace("<html lang=", "<html class='booting' lang=");
    var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(page),false);
    e.Response=env.CreateWebResourceResponse(stream,200,"OK","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
   };
   web.CoreWebView2.NewWindowRequested+=(s,e)=>{
    e.Handled=true;
    string home="https://github.com/"+Project;
    if(e.IsUserInitiated&&(e.Uri==home||e.Uri==home+"/releases/latest")){
     try{Process.Start(new ProcessStartInfo(e.Uri){UseShellExecute=true});}
     catch(Exception){MessageBox.Show(this,e.Uri,"VoxTrace");}
    }
   };
   web.CoreWebView2.Navigate(url);
   await loaded.Task;
 }
 async void Launch(object sender,EventArgs args){
  try{
   var windowTask=PrepareWindow();
   {
    if(await Ready())throw new Exception("17860 端口已被占用，请退出另一份工作台。");
    if(!File.Exists(Path.Combine(dir,"accepted-v1.1"))){
     var prompt="首次使用需联网下载 GPU 运行库和模型，请预留 25 GB 空间。请阅读随包 desktop/MODEL-LICENSE.txt。模型及本地输出限研究和非商业用途，商用需另获书面许可。\n\n是否已阅读并同意模型许可，继续安装？";
     if(MessageBox.Show(this,prompt,"声迹 · 首次配置",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){quitRequested=true;Close();return;}
     File.WriteAllText(Path.Combine(dir,"accepted-v1.1"),"1.1");
    }
   if(IsDisposed)return;
    var info=new ProcessStartInfo(Path.Combine(root,@"runtime\python.exe"),"\""+Path.Combine(dir,"server.py")+"\" "+Process.GetCurrentProcess().Id);
    info.WorkingDirectory=Path.Combine(root,"breeze-tts");info.UseShellExecute=false;info.CreateNoWindow=true;
    info.EnvironmentVariables["PYTHONUTF8"]="1";
    if(File.Exists(Path.Combine(dir,"progress.txt"))) File.Delete(Path.Combine(dir,"progress.txt"));
    launchInfo=info;
    server=Process.Start(info);
    var timer=Stopwatch.StartNew();
    for(int i=0;!await Ready();i++){
     if(IsDisposed)return;
     if(server.HasExited||timer.Elapsed.TotalHours>8)throw new Exception("模型服务未能启动，请检查端口 17860 和 desktop\\backend.log。");
     string msg="正在准备运行环境";
     try{msg=File.ReadAllText(Path.Combine(dir,"progress.txt"));}catch(IOException){}
     status.Text=msg+"\n"+((int)timer.Elapsed.TotalSeconds)+" 秒 · 首次下载可能较久，请保持联网";
     await Task.Delay(750);
    }
   }
   if(IsDisposed)return;
   await windowTask;
   if(IsDisposed)return;
   loading=false;
   web.CoreWebView2.PostWebMessageAsString("boot-ready");
   if(server!=null)WatchBackend();
  }catch(Exception ex){if(!IsDisposed){MessageBox.Show(this,ex.Message,"VoxTrace 启动失败");quitRequested=true;Close();}}
 }
}

