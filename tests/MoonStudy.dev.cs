// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
namespace YiShi {
    internal static class MoonStudy {
        [STAThread]static void Main(){
            Panorama.Prepare(Magic.MoonId);
            MoonTide.Snapshot=true;
            double[] points={.049,.145,.285,.407,.465,.511,.543,.574,.639,.717,.822,.931,1,1.253,1.282,1.324};
            File.WriteAllBytes("tests/tide-frames.png",Preview.Paint(1520,1712,1,delegate(DrawingContext d){
                int i=0;
                foreach(var p in points){
                    double x=i%4*380,y=i/4*428;
                    for(int b=0;b<2;b++){
                        d.PushTransform(new TranslateTransform(x,y+b*214));
                        d.DrawRectangle(Ink.B(b==0?"071526":"ECEEF2"),null,new Rect(0,0,380,214));
                        Panorama.Draw(d,Magic.MoonId,380,214,Win.Limit(p,0,1),4.1*p,Win.Limit((p-1.21)*4.1/.72,0,1));
                        d.Pop();
                    }
                    i++;
                }
            }));
            MoonTide.Snapshot=false;
            foreach(var p in new[]{.106,.33,.598,.705,.783,1,1.28}){
                File.WriteAllBytes("tests/tide-"+Win.Px(p*1000)+".png",Preview.Paint(1168,657,1,d=>{
                    d.DrawRectangle(Ink.B("050D1B"),null,new Rect(0,0,1168,657));
                    Panorama.Draw(d,Magic.MoonId,1168,657,Win.Limit(p,0,1),4.1*p,Win.Limit((p-1.21)*4.1/.72,0,1));
                }));
            }
            File.WriteAllBytes("tests/tide-wide.png",Preview.Paint(1320,418,1,d=>Panorama.Draw(d,Magic.MoonId,1320,418,1,4.46,0)));
            File.WriteAllBytes("tests/tide-portrait.png",Preview.Paint(468,872,1,d=>Panorama.Draw(d,Magic.MoonId,468,872,1,4.46,0)));
        }
    }
}
