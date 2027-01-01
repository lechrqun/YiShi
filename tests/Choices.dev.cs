// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace YiShi {
    internal static class Choices {
        public const int W=1200,H=1120;
        internal static void Page(DrawingContext d,double t){
            d.DrawRectangle(Ink.B("F4F3EF"),null,new Rect(0,0,W,H));
            d.DrawRectangle(Ink.B("1D2024"),null,new Rect(W/2,0,W/2,H));
            for(int side=0;side<2;side++){
                double x=side*W/2;
                string c=side==0?"141816":"F5F3EF",text=side==0?"5E625F":"BCC1C3",thin=side==0?"D8D6CF":"383C40";
                Ink.Txt(d,side==0?"星图、卦象与月色":"水墨、线描与山水",x+49,55,25,c,true,1);
                Ink.Txt(d,"一式    /    悬浮图标",x+391,55,16,text,false,1);
                for(int row=0;row<(side==0?7:6);row++){
                    int i=row>=4?row*2+side:row+side*4;
                    var id=Magic.Styles[i];
                    double spacing=side==0?144:168;
                    double y=95+spacing*(row+.5);
                    Ink.Line(d,Ink.Pen(thin,1),x+48,y-spacing*.5,x+550,y-spacing*.5);
                    Magic.Button(d,id,x+105,y,1.79,false,0,.1,0);
                    var pen=Ink.Pen(text,1.45);
                    Ink.Line(d,pen,x+178,y,x+206,y);Ink.Line(d,pen,x+206,y,x+198,y-6);
                    Ink.Line(d,pen,x+206,y,x+198,y+6);
                    double p=1;
                    if(t>=0){
                        double elapsed=t-row*.115;
                        p=Win.Limit((elapsed-.4)/1.12,0,1)-Win.Limit((elapsed-3.24)/.8,0,1);
                    }
                    Magic.SwitchIcon(d,id,x+282,y,2.06,p,0,t,0);
                    Ink.Txt(d,Magic.StyleName(id)+"   ·   "+Magic.AfterName(id),x+360,y-15,17.6,c,true,1);
                    Ink.Txt(d,Magic.Story(id),x+360,y+18,14.2,text,false,1);
                }
            }
        }
        [STAThread]static void Main(){
            File.WriteAllBytes("tests/options.png",Preview.Paint(W,H,1,d=>Page(d,-1)));
            File.WriteAllBytes("tests/proof-icons.png",Preview.Paint(860,79*Magic.Styles.Length,1,d=>{
                for(int i=0;i<Magic.Styles.Length;i++){
                    var id=Magic.Styles[i];double y=39.5+i*79;
                    d.DrawRectangle(Ink.B(i%2==0?"E9EAEC":"22232B"),null,new Rect(0,y-39.5,860,79));
                    for(int j=0;j<10;j++)Magic.SwitchIcon(d,id,43+86*j,y,1.24,j/9.0,0,0,0);
                }
            }));
        }
    }
}
