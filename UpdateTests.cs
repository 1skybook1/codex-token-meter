using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
class UpdateTests {
 static void Check(bool ok){if(!ok)throw new Exception("Check failed");}
 static void Reject(Action operation){
  try{operation();}catch(InvalidDataException){return;}
  throw new Exception("Invalid data accepted");
 }
 static string Info(string tag,string digest){
  return new JavaScriptSerializer().Serialize(new{tag_name=tag,assets=new[]{new{name=Releases.Package,digest="sha256:"+digest}}});
 }
 static void Copy(string from,string to){
  foreach(string name in Releases.Files){
   string dest=Path.Combine(to,name);
   Directory.CreateDirectory(Path.GetDirectoryName(dest));
   File.Copy(Path.Combine(from,name),dest);
  }
 }
 public static void Main(string[] args){
  try{Run(args);}catch(Exception e){
   for(;e!=null;e=e.InnerException)Console.Error.WriteLine(e.GetType().Name+": "+e.Message);
   Environment.ExitCode=1;
  }
 }
 static void Run(string[] args){
  if(args.Length==1&&args[0]=="--hold"){System.Threading.Thread.Sleep(2500);return;}
  if(args.Length==1&&args[0]=="--online"){
   var latest=Releases.Latest();
   if(latest!=null){
    var bytes=Releases.Download(latest);
    Releases.Extract(latest,bytes,Path.Combine(Path.GetTempPath(),"Meter verification "+Guid.NewGuid().ToString("N")));
    Console.WriteLine("Verified public package: "+Releases.Hash(bytes));
   }
   Console.WriteLine("GitHub check passed. Current version: "+Releases.Current+" available: "+(latest==null?"none":latest.Version.ToString()));return;
  }
  string temp=Path.Combine(Path.GetTempPath(),"Meter test "+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  string zip=args[0];
  byte[] package=File.ReadAllBytes(zip);
  string digest=Releases.Hash(package);
  string tag="v"+args[1];
  var candidate=Releases.Decode(Info(tag,digest));
  Check(candidate!=null && candidate.Url.EndsWith("/"+tag+"/"+Releases.Package));
  Check(Releases.Decode(Info("v1.0.0",digest))==null);
  Check(Releases.Decode(Info("v0.9.0",digest))==null);
  Check(Releases.Decode(Info("v1.10.0",digest)).Version>Releases.Decode(Info("v1.9.0",digest)).Version);
  Reject(()=>Releases.Decode(Info("v2.0.0-beta",digest)));
  Reject(()=>Releases.Decode(Info("v1.1.0","invalid")));
  Reject(()=>Releases.Decode(Info("v2.0.0",digest).Replace("{\"tag_name\"","{\"prerelease\":true,\"tag_name\"")));
  string stage=Path.Combine(temp,"stage"),root=Path.Combine(temp,"installed");
  Reject(()=>Releases.Extract(candidate,new byte[64],stage));
  Reject(()=>Releases.Extract(Releases.Decode(Info("v999.999.999",digest)),package,Path.Combine(temp,"wrong")));
  using(var mem=new MemoryStream()){
   using(var z=new ZipArchive(mem,ZipArchiveMode.Create,true))z.CreateEntry("../outside");
   byte[] bad=mem.ToArray();
   Reject(()=>Releases.Extract(Releases.Decode(Info("v1.1.0",Releases.Hash(bad))),bad,stage));
  }
  Releases.Extract(candidate,package,stage);
  Copy(stage,root);
  string keep=Path.Combine(root,"session.mjs");
  File.WriteAllText(keep,"previous");
  try{
   Releases.Replace(root,stage,Path.Combine(temp,"rollback"),delegate{throw new ApplicationException("failed launch");});
   throw new Exception("did not roll back");
  }catch(ApplicationException){}
  Check(File.ReadAllText(keep)=="previous");
  string exe=Path.Combine(root,"SessionButton.exe");
  using(var locked=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.None)){
   try{Releases.Replace(root,stage,Path.Combine(temp,"locked"),()=>{});throw new Exception("lock ignored");}catch(IOException){}
  }
  Check(File.ReadAllText(keep)=="previous");
  // Exercise Windows replacement of an executable mapped by a running process.
  File.Copy(Assembly.GetExecutingAssembly().Location,exe,true);
  if(args.Length>2 && args[2]=="--mapped"){
   using(var process=Process.Start(new ProcessStartInfo(exe,"--hold"){UseShellExecute=false,CreateNoWindow=true})){
    try{
     Check(!process.WaitForExit(500));
     Releases.Replace(root,stage,Path.Combine(temp,"backup"),delegate{Check(File.ReadAllText(keep)!="previous");});
    }finally{process.WaitForExit();}
   }
  }else Releases.Replace(root,stage,Path.Combine(temp,"backup"),()=>{});
  Check(File.ReadAllText(Path.Combine(temp,"backup","session.mjs"))=="previous");
  Check(File.ReadAllText(keep)!="previous");
  Console.WriteLine("Release parsing, digest, version, ZIP paths, rollback, file locks and replacement passed.");
 }
}
