// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.Linq;
using System.IO;
namespace YiShi {
 internal static class CrossFilm {
  [STAThread]static int Main(string[] args){
   try{
    var before=SubtitleFiles.Read(args[0]);
    foreach(var n in new[]{"Mac交叉.yisub","Mac交叉.mp4","Mac交叉.srt"}){
      var path=Path.Combine(args[1],n);
      var after=n.EndsWith(".mp4")?FilmContainer.Track(path):SubtitleFiles.Read(path);
      if(after==null||after.Count!=6||before.Count!=6||!after.Zip(before,(x,y)=>x.startMs==y.startMs&&x.endMs==y.endMs&&x.heard==y.heard&&x.translated==y.translated).All(v=>v))throw new Exception(n);
      File.AppendAllText("checks.txt","PASS Windows → Mac code → Windows  "+n+"  6 cues / 12 time points / 12 texts\r\n",System.Text.Encoding.UTF8);
    }
    return 0;
   }catch(Exception e){File.AppendAllText("checks.txt","FAIL "+e,System.Text.Encoding.UTF8);return 1;}
  }
 }
}
#endif
