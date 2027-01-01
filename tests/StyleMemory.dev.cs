// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
namespace YiShi {
    internal static class StyleMemory {
        [STAThread]static int Main(){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(var log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8)){
                try{
                    var o=new Options();
                    for(int i=0;i<Magic.Styles.Length;i++){
                        string style=Magic.Styles[i];o.UseAppearance(style);
                        o.Motion="custom";o.MotionTenths=17+i*2;
                    }
                    o.UseAppearance(Magic.OriginId);
                    if(!o.Save())throw new IOException("save");
                    var again=Options.Load();
                    foreach(string style in Magic.Styles.Reverse()){
                        again.UseAppearance(style);int i=Array.IndexOf(Magic.Styles,style);
                        if(again.Motion!="custom" || again.MotionTenths!=17+i*2)throw new Exception(style+" changed");
                        log.WriteLine("PASS "+Magic.StyleName(style)+" "+again.Entrance.ToString("0.0")+"s");
                    }
                    var noel=Friends.Styles[Friends.Noel];
                    again.UseAppearance(noel);int saved=again.MotionTenths;again.Motion="slow";
                    again.UseAppearance(Magic.OriginId);again.Motion="off";
                    if(!again.Save())throw new IOException("reload");
                    var third=Options.Load();
                    if(third.Motion!="off")throw new Exception("off");
                    third.UseAppearance(noel);
                    if(third.Motion!="slow" || third.MotionTenths!=saved || Math.Abs(third.Entrance-4.8)>1e-6 || Math.Abs(third.Entrance-third.FadeBudget-4.52)>1e-6)throw new Exception("Noel");
                    if(HolidayCue.LocalSong){
                        var cue=HolidayCue.Music(third.Entrance-third.FadeBudget,0);
                        if(cue==null || cue.Length!=199332*4+44)throw new Exception("shortened bell");
                        log.WriteLine("PASS complete 199332 frames at 44100 Hz + visual fade 0.28s");
                    }else log.WriteLine("NO personal album in this fixture");
                    third.UseAppearance(Magic.OriginId);
                    if(third.Motion!="off")throw new Exception("off lost");
                    log.WriteLine("PASS "+Magic.Styles.Length+" independent presets + custom values / Noel 4.8s / reload twice");return 0;
                }catch(Exception ex){log.WriteLine(ex);return 3;}
            }
        }
    }
}
