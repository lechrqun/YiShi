// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    // Real vector artwork shared between the installer, app and project readme.
    internal static class Brand {
        static void Bmp(string path,int width,int height,double dpi,Action<DC> draw){
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen())draw(dc);
            var b=new RenderTargetBitmap(Win.Px(width*dpi),Win.Px(height*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);
            b.Render(visual);
            var plain=new FormatConvertedBitmap(b,PixelFormats.Bgr24,null,0);
            var png=new BmpBitmapEncoder();png.Frames.Add(BitmapFrame.Create(plain));
            using(var f=File.Create(path))png.Save(f);
        }
        internal static void Night(DC d,double w,double h){
            d.DrawRectangle(Ink.Fade(1.04,"0D1024","16253C","0B1723","090F20"),null,new Rect(0,0,w,h));
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            Ink.Dot(d,Ink.Radial(.47,.45,"90353877","00504A9E"),w*.18,h*.15,w*.42);
            Ink.Dot(d,Ink.Radial(.49,.55,"5532A499","000C5969"),w*.77,h*.9,w*.45);
            for(int i=0;i<135;i++){
                double x=(.121+i*.6180339)%1*w,y=(.278+(.881739*i+i*i*.099364))%1*h;
                if(i%21==0)Ink.Star(d,Ink.B("96FFDFAC"),x,y,w<300?2.55:5.8,4);
                else Ink.Dot(d,Ink.B("8493BAE1"),x,y,(.52+.25*(i%3))*(w<300?.61:1.37));
            }
            d.Pop();
        }
        const string MainName="一式";
        static void TitleWord(DC d,double x,double y,double size,string color,double dpi){
            var face=new FontFamily("华文行楷, STXingkai, KaiTi, STKaiti, SimSun, Microsoft YaHei UI");
            var writing=Ink.Words(MainName,size,Ink.B(color),false,dpi,face);
            d.DrawText(writing,new P(x-writing.Width/2,y-writing.Height/2));
        }
        static void Wizard(DC d){
            d.DrawRectangle(Ink.B("121416"),null,new Rect(0,0,164,314));
            TitleWord(d,82,47,35,"FBFBF6",2);
            Ink.Center(d,"Y I S H I",82,79,10.5,"CDCECA",false,2);
            Emblem.Draw(d,82,164,125);
            Ink.Center(d,"本地屏幕与输入翻译",82,259,11.3,"F1F1EF",false,2);
            Ink.Center(d,"Windows    /    x64",82,283,9.3,"BFC2C4",false,2);
        }
        static void Header(DC d){
            d.DrawRectangle(Brushes.White,null,new Rect(0,0,150,57));
            TitleWord(d,59,28,23.4,"121416",2);
            Emblem.Draw(d,116,28.5,42);
        }
        [STAThread]static void Main(){
            Bmp("packaging/wizard.bmp",164,314,2,Wizard);
            Bmp("packaging/header.bmp",150,57,2,Header);
            File.WriteAllBytes("tests/wizard.png",Preview.Paint(164,314,2,Wizard));
            File.WriteAllBytes("docs/mark.png",Preview.Paint(512,512,1,d=>Emblem.Draw(d,256,256,510)));
            File.WriteAllBytes("docs/cover.png",Preview.Paint(1280,640,1,delegate(DC d){
                d.DrawRectangle(Ink.B("FAFAF8"),null,new Rect(0,0,1280,640));
                const string dark="151719", muted="555A5D";
                SwordArt.Draw(d,924,320,1.77,1,3,false,0);
                Emblem.Draw(d,107,100,46);
                Ink.Txt(d,"Y I S H I",146,99,20,dark,true,1);
                Ink.Line(d,Ink.Pen("A2A6A7",1.2),251,100,333,100);
                Ink.Txt(d,"Windows  x64",354,99,18,muted,false,1);
                TitleWord(d,245,255,173,dark,1);
                Ink.Txt(d,"看不懂的字，一式便明。",85,407,38,dark,true,1);
                Ink.Line(d,Ink.Pen("C1C4C2",1),88,474,544,474);
                Ink.Txt(d,"本地屏幕翻译与输入翻译     /     15 种语言",87,529,22,muted,false,1);
            }));
        }
    }
}
