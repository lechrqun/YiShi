// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading;
using System.Text.RegularExpressions;
namespace YiShi {
    internal static class ScreenGuardV {
        [STAThread] public static int Main(string[] args){
            if(!File.Exists("preview.tag")||args.Length<2)return 2;
            try{
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                using(var engine=new LocalEngine())foreach(string file in args.Skip(1)){
                    using(var b=new Bitmap(file)){
                        var f=ScreenT.Pixels(b);
                        var system=SystemReader.Read(f,"zh");
                        if(system!=null)Console.WriteLine("system Han "+system.Count(r=>Regex.IsMatch(r.text,@"[\u3400-\u9fff]")));
                        foreach(bool fine in new[]{false,true}){
                            var rows=engine.Read(f,"en",fine);
                            LineFit.Prepare(f,rows);ScreenContext.Mark(f,rows,"en");ScreenContext.Verify(f,rows,"en","zh",engine);
                            var items=Block.Layout(rows,"en");
                            Console.WriteLine((fine?"fine":"fast")+" rows "+rows.Count+" candidates "+items.Count);
                            foreach(var r in items){
                                string value=r.Input.Length>36?r.Input.Substring(0,36):r.Input;
                                int cnt=system==null?-1:system.Count(z=>z.Rect.IntersectsWith(r.Rect)&&Regex.IsMatch(z.text,@"[\u3400-\u9fff]"));
                                Console.WriteLine("  "+r.Rect.X+","+r.Rect.Y+" "+r.Rect.Width+"x"+r.Rect.Height+" Han="+cnt+" "+value);
                            }
                            var page=new Pipeline(engine).Translate(f,"en","zh",fine,CancellationToken.None,null);
                            Console.WriteLine("painted "+page.Labels.Count);
                            foreach(var l in page.Labels)Console.WriteLine(l.Rect.X+","+l.Rect.Y+" "+l.Value.Substring(0,Math.Min(22,l.Value.Length)));
                        }
                    }
                }
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
