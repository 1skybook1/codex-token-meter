using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

#if UPDATE_TESTS
[assembly: AssemblyVersion("1.0.0.0")]
#else
[assembly: AssemblyVersion("1.1.2.0")]
#endif

internal static class Releases {
 internal const string Repo="1skybook1/codex-token-meter";
 internal const string Base="https://github.com/"+Repo+"/releases/";
 internal const string Package="Codex-Token-Windows.zip";
 internal const string Plugin="marketplace/plugins/token-usage/.codex-plugin/plugin.json";
 internal static readonly Version Current=Parse(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
 internal class Asset { public string name{get;set;} public string digest{get;set;} }
 internal class Info {
  public string tag_name{get;set;}
  public bool draft{get;set;}
  public bool prerelease{get;set;}
  public Asset[] assets{get;set;}
 }
 internal class PluginInfo {public string version{get;set;} public string name{get;set;}}
 internal class Release {
  public Version Version;
  public string Digest;
  public string Url {get{return Base+"download/v"+Version+"/"+Package;}}
 }
 static Version Parse(string value){
  Version version;
  if(!Version.TryParse(value,out version)||version.Build<0||version.Revision>=0||version.ToString()!=value)
   throw new InvalidDataException("版本号格式无效");
  return version;
 }
 internal static Release Decode(string json){
  var info=new JavaScriptSerializer().Deserialize<Info>(json);
  if(info==null||info.draft||info.prerelease||info.tag_name==null||!info.tag_name.StartsWith("v"))
   throw new InvalidDataException("没有可用的正式版");
  var version=Parse(info.tag_name.Substring(1));
  if(version<=Current)return null;
  foreach(var asset in info.assets??new Asset[0]){
   if(asset.name==Package && Regex.IsMatch(asset.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"))
    return new Release{Version=version,Digest=asset.digest.Substring(7)};
  }
  throw new InvalidDataException("新版缺少 Windows 安装包或 SHA-256 校验值");
 }
 static byte[] Fetch(string url,int limit){
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  for(int redirect=0;redirect<=4;redirect++){
   var uri=new Uri(url);
   if(uri.Scheme!="https"||!uri.IsDefaultPort||!(uri.Host=="github.com"||uri.Host=="api.github.com"||
      uri.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
    throw new InvalidDataException("更新地址不属于 GitHub");
   var req=(HttpWebRequest)WebRequest.Create(uri);
   req.UserAgent="Codex-Token-Meter/"+Current;
   req.Timeout=15000;req.ReadWriteTimeout=20000;req.AllowAutoRedirect=false;
   using(var res=(HttpWebResponse)req.GetResponse()){
    if((int)res.StatusCode>=300&&(int)res.StatusCode<400){
     url=new Uri(uri,res.Headers["Location"]).AbsoluteUri;continue;
    }
    if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>limit)throw new InvalidDataException("响应无效或文件过大");
    using(var input=res.GetResponseStream())
    using(var buffer=new MemoryStream()){
     CopyBounded(input,buffer,limit);return buffer.ToArray();
    }
   }
  }
  throw new InvalidDataException("重定向次数过多");
 }
 static void CopyBounded(Stream input,Stream output,int max){
  var buf=new byte[32768];int len;
  while((len=input.Read(buf,0,buf.Length))>0){
   max-=len;if(max<0)throw new InvalidDataException("更新文件过大");
   output.Write(buf,0,len);
  }
 }
 internal static Release Latest(){
  try{return Decode(Encoding.UTF8.GetString(Fetch("https://api.github.com/repos/"+Repo+"/releases/latest",1048576)));}
  catch(WebException){return Decode(Encoding.UTF8.GetString(Fetch(Base+"latest/download/update.json",65536)));}
 }
 internal static byte[] Download(Release r){return Fetch(r.Url,16*1024*1024);}
 internal static string Hash(byte[] bytes){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
 }

 // Only these runtime files may be replaced. ZIP member names never become arbitrary output paths.
 internal static readonly string[] Files={
  "session.mjs","查看用量.cmd","安装插件.cmd","一键安装.cmd",
  "marketplace/.agents/plugins/marketplace.json",Plugin,
  "marketplace/plugins/token-usage/skills/token-usage/SKILL.md",
  "marketplace/plugins/token-usage/skills/token-usage/usage.mjs","SessionButton.exe"
 };
 internal static void Extract(Release r,byte[] bytes,string stage){
  if(r.Version<=Current||!String.Equals(Hash(bytes),r.Digest,StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("版本或 SHA-256 校验失败，未安装");
  using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
   var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
   foreach(var entry in zip.Entries){
    var key=entry.FullName.Replace('\\','/');
    if(key.StartsWith("/")||key.Contains(":")||key.Contains("../")||entries.ContainsKey(key))
     throw new InvalidDataException("不安全或重复的压缩包路径");
    entries.Add(key,entry);
   }
   foreach(string file in Files){
    ZipArchiveEntry entry;
    if(!entries.TryGetValue("Codex-Token/"+file,out entry)||entry.Length<=0)
     throw new InvalidDataException("缺少 "+file);
    string dest=Path.Combine(stage,file);
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    using(var src=entry.Open())
    using(var dst=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))CopyBounded(src,dst,8*1024*1024);
   }
  }
  var plugin=new JavaScriptSerializer().Deserialize<PluginInfo>(File.ReadAllText(Path.Combine(stage,Plugin)));
  var exe=AssemblyName.GetAssemblyName(Path.Combine(stage,"SessionButton.exe"));
  if(plugin.name!="token-usage"||plugin.version!=r.Version.ToString()||exe.Version.ToString(3)!=plugin.version)
   throw new InvalidDataException("程序或插件版本与 Release 标签不一致");
 }
 internal static void Replace(string root,string stage,string backup,Action restart){
  var done=new List<string>();
  foreach(string file in Files){
   string path=Path.Combine(root,file);
   if(!File.Exists(path))throw new IOException("安装目录缺少 "+file);
   for(string p=path;p!=null && p.Length>=root.Length;p=Path.GetDirectoryName(p)){
    if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("安装路径包含链接，请手动升级");
   }
  }
  try{
   foreach(string file in Files){
    var dest=Path.Combine(root,file);var saved=Path.Combine(backup,file);
    Directory.CreateDirectory(Path.GetDirectoryName(saved));
    File.Move(dest,saved);done.Add(file);
    File.Move(Path.Combine(stage,file),dest);
   }
   restart();
  }catch(Exception failure){
   var errors=new List<string>();
   done.Reverse();
   foreach(string file in done){
    try{
     var dest=Path.Combine(root,file);
     if(File.Exists(dest))File.Move(dest,Path.Combine(stage,file));
     File.Move(Path.Combine(backup,file),dest);
    }catch{errors.Add(file);}
   }
   if(errors.Count>0)throw new IOException("部分文件无法还原，请从此目录恢复："+backup,failure);
   throw;
  }
 }
}

partial class Meter {
 readonly Timer updateTimer=new Timer();
 readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexTokenMeter","disable-auto-check");
 ToolStripMenuItem check,auto;
 Releases.Release pending;
 bool updating;
 void SetupUpdates(){
  var menu=tray.ContextMenuStrip.Items;
  menu.Add(new ToolStripSeparator());
  check=new ToolStripMenuItem("检查更新…  v"+Releases.Current);
  check.Click+=delegate{CheckRelease(true);};menu.Add(check);
  auto=new ToolStripMenuItem("自动检查更新"){Checked=!File.Exists(settings),CheckOnClick=true};
  auto.Click+=delegate{
   try{
    if(auto.Checked)File.Delete(settings);
    else{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(settings,"off");}
    Schedule(6000);
   }catch(Exception ex){auto.Checked=!auto.Checked;MessageBox.Show(ex.Message,"无法保存设置");}
  };
  menu.Add(auto);
  menu.Add("查看 GitHub 发行说明",null,delegate{Process.Start(new ProcessStartInfo(Releases.Base+"latest"){UseShellExecute=true});});
  menu.Add(new ToolStripSeparator());
  tray.BalloonTipClicked+=delegate{if(pending!=null)CheckRelease(true);};
  updateTimer.Tick+=delegate{Schedule(86400000);CheckRelease(false);};
  Schedule(6000);
 }
 void Schedule(int ms){updateTimer.Stop();updateTimer.Interval=ms;if(auto.Checked)updateTimer.Start();}
 static DialogResult Notice(string text,MessageBoxButtons buttons,MessageBoxIcon icon){
  return MessageBox.Show(text,"Codex Token 统计",buttons,icon,MessageBoxDefaultButton.Button1,MessageBoxOptions.DefaultDesktopOnly);
 }
 async void CheckRelease(bool manual){
  if(updating||(!manual&&!auto.Checked))return;
  updating=true;check.Enabled=false;check.Text="正在检查更新…";
  try{
   var release=await Task.Run(()=>Releases.Latest());
   if(IsDisposed||(!manual&&!auto.Checked))return;
   pending=release;
   if(release==null){
    if(manual)Notice("当前已是最新正式版 v"+Releases.Current,MessageBoxButtons.OK,MessageBoxIcon.Information);
    return;
   }
   if(!manual){
    tray.ShowBalloonTip(8000,"Codex Token 统计 · 发现 v"+release.Version,"点击此通知或右键托盘图标检查更新。",ToolTipIcon.Info);return;
   }
   string root=Path.GetDirectoryName(Application.ExecutablePath);
   if(Directory.Exists(Path.Combine(root,".git"))||File.Exists(Path.Combine(root,".git"))){
    if(Notice("这是 Git 源码目录。为保留本地改动，请使用 Git 更新并重新编译，或将安装包解压到独立目录。打开 v"+release.Version+" 发行页？",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
     Process.Start(new ProcessStartInfo(Releases.Base+"tag/v"+release.Version){UseShellExecute=true});
    return;
   }
   if(Notice("当前 v"+Releases.Current+" → 新版 v"+release.Version+"\n\n从 github.com/"+Releases.Repo+" 下载并校验 Windows 发行包，备份旧文件后更新并重启圆钮。程序未做代码签名。\n\n现在更新吗？",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   check.Text="正在下载并校验…";
   string key=Guid.NewGuid().ToString("N");
   string stage=Path.Combine(root,".meter-stage-"+key),backup=Path.Combine(root,".meter-backup-"+key);
   await Task.Run(()=>Releases.Extract(release,Releases.Download(release),stage));
   if(IsDisposed)return;
   Releases.Replace(root,stage,backup,delegate{
    var args="\""+node+"\" --updated "+Process.GetCurrentProcess().Id;
    var child=Process.Start(new ProcessStartInfo(Path.Combine(root,"SessionButton.exe"),args){WorkingDirectory=root,UseShellExecute=false});
    if(child==null||child.WaitForExit(300))throw new IOException("新程序未能启动");
    child.Dispose();
   });
   Application.Exit();
  }catch(Exception ex){
   if(manual&&!IsDisposed)Notice("无法完成更新。\n"+ex.Message+"\n可以从托盘菜单打开 GitHub 发行说明，手动下载。",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   else if(!IsDisposed)Schedule(3600000);
  }finally{
   if(!IsDisposed){
    updating=false;check.Enabled=true;
    check.Text=pending==null?"检查更新…  v"+Releases.Current:"更新至 v"+pending.Version+"…";
   }
  }
 }
 async void NotifyInstalled(){
  bool ready=true;
  var root=AppDomain.CurrentDomain.BaseDirectory;
  if(File.Exists(Path.Combine(root,".meter-plugin-installed"))){
   ready=await Task.Run(delegate{
    try{
     var cli=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c \"一键安装.cmd\" --refresh"){
      WorkingDirectory=root,CreateNoWindow=true,UseShellExecute=false};
     using(var p=Process.Start(cli))return p.WaitForExit(60000)&&p.ExitCode==0;
    }catch{return false;}
   });
  }
  if(!IsDisposed)tray.ShowBalloonTip(8000,"圆钮已更新至 v"+Releases.Current,ready?"更新完成。":"查询插件刷新失败，请重新运行一键安装.cmd。",ready?ToolTipIcon.Info:ToolTipIcon.Warning);
 }
}
