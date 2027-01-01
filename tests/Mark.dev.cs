// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
namespace YiShi {
    internal static class MarkTest {
        [STAThread]static void Main(){
            File.WriteAllBytes("tests/emblem.png",Preview.Paint(960,530,1,d=>{
                d.DrawRectangle(Ink.B("F8F8F6"),null,new Rect(0,0,960,530));
                d.DrawRectangle(Ink.B("131414"),null,new Rect(530,0,430,530));
                Emblem.Draw(d,265,265,460);
                Emblem.Draw(d,745,211,315);
                double x=576;
                foreach(int n in new[]{16,20,24,32,48,64}){
                    Emblem.Draw(d,x+n/2,442,n);x+=n+24;
                }
            }));
        }
    }
}
