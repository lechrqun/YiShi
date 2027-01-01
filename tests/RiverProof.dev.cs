// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static class RiverProof {
        static void Test(double[] times,string file,int w,int h,int cols){
            File.WriteAllBytes(file,Preview.Paint(w*cols,h*(times.Length/cols),1,delegate(DC d){
                for(int j=0;j<times.Length;j++){
                    double t=times[j];
                    d.PushTransform(new TranslateTransform((j%cols)*w,(j/cols)*h));
                    d.DrawRectangle(Ink.B(j%2==0?"161B24":"EFEEEA"),null,new Rect(0,0,w,h));
                    Panorama.Draw(d,Magic.RiverId,w,h,Win.Limit(t,0,1),4.1*t,Win.Limit((t-1.21)*4.1/.72,0,1));d.Pop();
                }
            }));
        }
        [STAThread]static void Main(){
            Test(new[]{.095,.18,.31,.395,.53,.603,.673,.72,.802,.919,1.086,1.296},"tests/ink-story.png",502,291,3);
            Test(new[]{.593,.791,1.125},"tests/ink-portrait.png",358,671,3);
            Test(new[]{.603,.76,1.086},"tests/ink-wide.png",1024,307,1);
        }
    }
}
