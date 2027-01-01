// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
namespace YiShi {
    internal static class PanelStudy {
        [STAThread] static void Main(string[] args){Render(args[0]);}
        internal static void Render(string folder){
            var file=new Options{Style=Magic.MoonId,Precision=true,Follow=true};
            var menu=new PaletteFace(file);
            for(int k=1;k<=7;k++)if(k!=6)menu.Keys.Add(k);
            Directory.CreateDirectory(folder);
            foreach(string variant in new[]{"main","look","faces","cute","cuteIcons","meadow","meadowIcons","album","albumIcons","src","dst","writing","active","help","about","find","search","missing","translating"}){
                menu.Reset();menu.Writing=menu.CanUndo=false;
                menu.Page=variant=="main"?"":variant;
                if(variant=="cute" || variant=="cuteIcons"){
                    menu.Cartoon=true;menu.Page=variant=="cute"?"look":"faces";
                }
                if(variant=="meadow" || variant=="meadowIcons"){
                    menu.Cartoon=false;menu.Meadow=true;menu.Page=variant=="meadow"?"look":"faces";
                }
                if(variant=="album" || variant=="albumIcons"){
                    if(!Friends.HasAlbum)continue;
                    menu.Meadow=menu.Cartoon=false;menu.Album=true;
                    menu.Page=variant=="album"?"look":"faces";
                }
                if(variant=="active"){
                    menu.Page="writing";menu.Writing=menu.CanUndo=true;menu.WriteStatus="已替换为英语，等你发送";
                }
                if(variant=="search" || variant=="missing" || variant=="find"){
                    menu.Page="find";menu.Find(variant=="search"?"翻译":variant=="missing"?"没有此项":"");
                }
                if(variant=="translating"){menu.Page="";menu.Translating=true;menu.Status="12 处 · 145 ms";menu.Region=true;}
                var data=Preview.Paint(PaletteFace.W,PaletteFace.H,1.5,d=>menu.Paint(d,PaletteFace.W,PaletteFace.H,1.5));
                File.WriteAllBytes(Path.Combine(folder,variant+".png"),data);
            }
        }
    }
}