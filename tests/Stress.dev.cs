// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    class Stress {
        static string[] content=new[]{
            "The morning train arrives at the main station at noon.",
            "Try another way to connect to your account.",
            "You can change these settings at any time.",
            "Are you sure you want to close this window?",
            "Choose the language for your next journey.",
            "Please note that you need to save your changes first.",
            "Leave a message and we will reply as soon as possible.",
            "A password is required before you can continue.",
            "Select a different folder for your files.",
            "Click the button below to continue the installation.",
            "The next chapter starts here.",
            "Would you like to enable automatic updates?",
            "This feature is currently unavailable.",
            "Your order has been shipped.",
            "The next train leaves in ten minutes.",
            "A few clouds drifted across the sky.",
            "Try refreshing the page later.",
            "Do you want to save a copy of this document?",
            "Check your internet connection and try again.",
            "Choose the people you want to share this file with.",
            "Look for the small path next to the old bridge.",
            "We have updated the terms of service.",
            "Pick a location on the map and press the button.",
            "You can open a new project from this window.",
            "The system will start again in five seconds.",
            "No recent items were found on this computer.",
            "Keep this window open until the download finishes.",
            "You can view all your files in one place."
        };
        static string[] words=new[]{"File","Edit","View","Search","Filter","Settings","Language","Help","Open folder","Save as","Start","New project","Cancel","Download","Install now","Exit","Run","Report","Appearance","Privacy","Network","Home","Sign in","Display settings","History","User name","Password","Personal"};
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            using(var engine=new LocalEngine()){
                var pipeline=new Pipeline(engine);
                engine.Warm("en","zh",false);
                for(int variant=0;variant<2;variant++){
                    var f=Proof.FrameFromPng(Preview.Paint(2560,1600,1,delegate(DrawingContext d){
                        d.DrawRectangle(Ink.B("161A26"),null,new Rect(0,0,2560,1600));
                        for(int i=0;i<28;i++){
                            DemoScene.Text(d,words[i],55,80+i*51,21,"DBE4FA",false,1);
                            DemoScene.Text(d,content[i],400,80+i*51,21,"F4F8FE",false,1);
                            DemoScene.Text(d,variant==0?words[27-i]:content[27-i]+" ("+(i+1)+")",1470,80+i*51,21,"E5F3FF",false,1);
                        }
                    }));
                    engine.Clear();
                    for(int j=0;j<2;j++){
                        var clock=Stopwatch.StartNew();long first=-1;
                        var data=pipeline.Translate(f,"en","zh",false,CancellationToken.None,(p,r)=>{if(first<0 && r.Labels.Count>0)first=clock.ElapsedMilliseconds;});
                        long ms=clock.ElapsedMilliseconds;
                        var pic=Preview.Paint(2560,1600,1,d=>TranslationFace.Draw(d,data,false));
                        Console.WriteLine("Page {0} iteration {1}: {2} labels, {3} uncached. OCR {4} ms | translation {5} ms | first data {6} ms | total {7} ms | WPF + PNG {8} ms",
                            variant,j,data.Labels.Count,data.Pending,data.Recognition,data.Translation,first,ms,clock.ElapsedMilliseconds-ms);
                        if(data.Labels.Count<74)return 2;
                    }
                }
            }
            return 0;
        }
    }
}
