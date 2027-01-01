// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Reflection;
using System.Linq;
namespace YiShi {
 internal static class UpdateProof {
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
    static bool Rejected(Action run){try{run();return false;}catch(InvalidDataException){return true;}}
    [STAThread] public static int Main(string[] args){
     try{
      string home=SetupFlow.Root;
      string root=Path.GetFullPath(Path.Combine(home,"..","fixture-"+Guid.NewGuid().ToString("N").Substring(0,7)));
      string app=Path.Combine(root,"app"),data=Path.Combine(root,"models",Locations.Release);
      string exe=Path.Combine(app,"一式.exe");
      Directory.CreateDirectory(app); Directory.CreateDirectory(data);
      File.Copy(Assembly.GetExecutingAssembly().Location,exe);
      Locations.PointTo(app,data);
      File.WriteAllText(Path.Combine(data,"model.sample"),"unaltered");
      string[] keep={"preview.origin","options.json",@"译文截图\fixture.png",@"通话记录\sample.txt","words.tsv"};
      foreach(string s in keep.Concat(new[]{"preview.tag","bridge.py","files.sha256"})){
        string path=Path.Combine(app,s);
        Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"fixture");
      }
      var version=AssemblyName.GetAssemblyName(args[0]).Version.ToString(3);
      var tag="v"+version;
      string live="{\"draft\":false,\"prerelease\":false,\"tag_name\":\""+tag+"\"}";
      Check(ClientRelease.Parse(live)==null,"same version ignored");
      typeof(ClientRelease).GetField("Current",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,new Version(0,9,9));
      Check(ClientRelease.Parse(live)==tag,"new stable release detected");
      Check(ClientRelease.Parse(live.Replace("false","true"))==null && ClientRelease.Parse(live.Replace("prerelease\":false","prerelease\":true"))==null && ClientRelease.Parse(live.Replace(tag,"v0.8.0"))==null,"draft prerelease downgrade ignored");
      var sfile=Path.Combine(home,ClientRelease.Asset);
      var zip=File.ReadAllBytes(sfile); var sig=File.ReadAllBytes(sfile+".sig");
      ClientRelease.Verify(tag,zip,sig);
      Check(Rejected(()=>ClientRelease.Verify("v8.0.1",zip,sig)),"wrong release refused");
      zip[8]^=1;
      Check(Rejected(()=>ClientRelease.Verify(tag,zip,sig)),"modified package refused");
      bool started=false;
      ClientRelease.TestRestart=x=>started=x==app;
      var action=new[]{"--apply-update","2147483646",tag,app};
      File.WriteAllBytes(sfile,zip);
      Check(ClientRelease.Apply(action)==15&&!started&&File.ReadAllText(Path.Combine(app,"bridge.py"))=="fixture","old app intact after failure");
      zip[8]^=1;File.WriteAllBytes(sfile,zip);
      int code=ClientRelease.Apply(action);
      Check(code==0&&started,"signed update applied and restart requested "+code);
      Check(File.ReadAllBytes(exe).SequenceEqual(File.ReadAllBytes(args[0])),"installed binary identical");
      Check(keep.All(s=>File.ReadAllText(Path.Combine(app,s))=="fixture"),"preferences, captures, history, vocabulary and source preserved");
      Check(File.ReadAllText(Path.Combine(app,"resources.path")).Trim()==data&&File.ReadAllText(Path.Combine(data,"model.sample"))=="unaltered","custom resources intact");
      Check(File.Exists(Path.Combine(SetupFlow.Previous,"一式.exe")),"previous application retained");
      return 0;
     }catch(Exception e){Console.WriteLine(e);return 1;}
    }
 }
}