// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace YiShi {
    internal static class Gallery {
        static void Pair(DrawingContext d,string id,double x,double y,double k){
            Magic.Button(d,id,x-46*k,y,k,false,0,0,0);
            Ink.Line(d,Ink.Pen("97A1AC",1.2*k),x-9*k,y,x+9*k,y);
            Ink.Line(d,Ink.Pen("97A1AC",1.2*k),x+9*k,y,x+4*k,y-5*k);
            Ink.Line(d,Ink.Pen("97A1AC",1.2*k),x+9*k,y,x+4*k,y+5*k);
            Magic.Button(d,id,x+46*k,y,k,true,0,0,0);
        }
        // Fit a virtual monitor inside the comparison grid using the
        // application's own reveal, with no screen capture involved.
        internal static void Miniature(DrawingContext d,string id,double x,double y,double k,double p,double t,double fade,int w=330,int h=278){
            d.PushTransform(new TranslateTransform(x-w*.5*k,y-h*.5*k));
            d.PushTransform(new ScaleTransform(k,k));
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),19,19));
            Panorama.Draw(d,id,w,h,p,t,fade);
            d.Pop();d.Pop();d.Pop();
        }
        [STAThread] static void Main(){
            SumiPainting.Prepare(); SumiPainting.Snapshot=true;
            File.WriteAllBytes("tests/gallery.png",Preview.Paint(1800,1395,1,delegate(DrawingContext d){
                d.DrawRectangle(Ink.Fade(.77,"121822","1F2532","11161E"),null,new Rect(0,0,1800,1395));
                for(int i=0;i<Magic.ClassicStyles.Length;i++){
                    double x=i>=10?300+600*(i-10):180+360*(i%5),y=i>=10?184:639+455*(i/5);var id=Magic.ClassicStyles[i];
                    if(Magic.FullScene(id))Miniature(d,id,x,y,1,1,4.38,0,568,320);
                    else if(Magic.BladeTheme(id)){
                        d.PushClip(new RectangleGeometry(new Rect(x-170,y-178,340,346),16,16));
                        SwordArt.Draw(d,x,y,1,SwordArt.Poster(id==Magic.RiftId),1.53,id==Magic.RiftId,0);
                        d.Pop();
                    }else Magic.Draw(d,id,x,y,1.0,1.53,1,0);
                    Ink.Center(d,Magic.StyleName(id),x,y+185,20,"F0F1F6",true,1);
                    Pair(d,id,x,y+235,.94);
                }
            }));
            File.WriteAllBytes("tests/status.png",Preview.Paint(1140,488,1.25,delegate(DrawingContext d){
                d.DrawRectangle(Ink.B("F4F5F6"),null,new Rect(0,0,1140,488));
                Ink.Txt(d,"原文",54,40,19,"202226",true,1.25);
                Ink.Txt(d,"译文",140,40,19,"202226",true,1.25);
                Ink.Txt(d,"单击翻译，再按一次就能回到原文。",228,40,15,"484B52",false,1.25);
                Ink.Line(d,Ink.Pen("D5D7DA",1),50,70,1090,70);
                for(int i=0;i<Magic.ClassicStyles.Length;i++){
                    double x=i>=10?201+369*(i-10):133+218*(i%5),y=i>=10?128:264+136*(i/5);var id=Magic.ClassicStyles[i];
                    Pair(d,id,x,y,1.14);
                    Ink.Center(d,Magic.StyleName(id),x,y+51,15,"383A42",false,1.25);
                }
            }));
            File.WriteAllBytes("tests/stages.png",Preview.Paint(1200,900,1,delegate(DrawingContext d){
                double[] times={.07,.14,.23,.315,.382,.49,.61,.69,.765,.871,.932,1};
                d.DrawRectangle(Ink.B("DDDDDD"),null,new Rect(0,0,1200,900));
                for(int j=0;j<times.Length;j++){
                    double x=150+(j%4)*300,y=150+(j/4)*300,p=times[j];
                    Magic.Draw(d,Magic.OriginId,x,y,.88,p*3.48,p,0);
                }
            }));
        }
    }
}
