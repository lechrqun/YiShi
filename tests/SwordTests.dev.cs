// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
namespace YiShi {
    internal static class SwordTests {
        [STAThread]static void Main(){
            File.WriteAllBytes("docs/sword-icons.png",Preview.Paint(980,402,1,d=>{
                for(int i=0;i<2;i++){
                    double x=i*490;string mode=i==0?Magic.LightId:Magic.RiftId;
                    d.DrawRectangle(Ink.B(i==0?"F4F4F1":"181B1D"),null,new Rect(x,0,490,402));
                    Ink.Txt(d,i==0?"含光   ·   松间剑影":"破妄   ·   一剑开山",x+40,45,22,i==0?"101412":"F8F7F4",true,1);
                    Magic.Button(d,mode,x+111,184,3.08,false,0,0,0);
                    Magic.Button(d,mode,x+358,184,3.24,true,0,0,0);
                    Ink.Line(d,Ink.Pen("848883",1.5),225+x,184,255+x,184);Ink.Line(d,Ink.Pen("848883",1.5),255+x,184,247+x,176);Ink.Line(d,Ink.Pen("848883",1.5),255+x,184,247+x,192);
                    for(int j=0;j<=5;j++)Magic.SwitchIcon(d,mode,x+57+j*74,343,1,.2*j,0,0,0);
                }
            }));
        }
    }
}
