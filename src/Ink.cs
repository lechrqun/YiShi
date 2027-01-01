// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static class Ink {
        static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
        static readonly Dictionary<string,Geometry> paths=new Dictionary<string,Geometry>();
        public static readonly FontFamily Face=new FontFamily("Segoe UI, Microsoft YaHei UI, Yu Gothic UI, Malgun Gothic");
        public static readonly FontFamily Cn=new FontFamily("Microsoft YaHei UI, Segoe UI, Yu Gothic UI, Malgun Gothic");
        public static Color C(string s){return (Color)ColorConverter.ConvertFromString("#"+s);}
        public static SolidColorBrush B(string s){
            SolidColorBrush b;
            if(!brushes.TryGetValue(s,out b)){b=new SolidColorBrush(C(s));b.Freeze();brushes[s]=b;}
            return b;
        }
        public static SolidColorBrush Alpha(string s,double a){
            var c=B(s).Color;c.A=(byte)Math.Max(0,Math.Min(255,Math.Round(c.A*a,MidpointRounding.AwayFromZero)));
            var brush=new SolidColorBrush(c);brush.Freeze();return brush;
        }
        public static LinearGradientBrush Fade(double angle,params string[] shades){
            var g=new LinearGradientBrush{StartPoint=new P(.5-Math.Cos(angle)*.5,.5-Math.Sin(angle)*.5),EndPoint=new P(.5+Math.Cos(angle)*.5,.5+Math.Sin(angle)*.5)};
            for(int i=0;i<shades.Length;i++)g.GradientStops.Add(new GradientStop(B(shades[i]).Color,i/(shades.Length-1.0)));
            g.Freeze();return g;
        }
        public static RadialGradientBrush Radial(double x,double y,params string[] shades){
            var g=new RadialGradientBrush{GradientOrigin=new P(x,y)};
            for(int i=0;i<shades.Length;i++)g.GradientStops.Add(new GradientStop(B(shades[i]).Color,i/(shades.Length-1.0)));
            g.Freeze();return g;
        }
        public static Pen Pen(Brush brush,double width){
            var p=new Pen(brush,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            if(p.CanFreeze)p.Freeze();return p;
        }
        public static Pen Pen(string s,double width){return Pen(B(s),width);}
        public static void Line(DC d,Pen pn,double x,double y,double x2,double y2){d.DrawLine(pn,new P(x,y),new P(x2,y2));}
        public static P Polar(double radius,double degrees){double a=degrees*Math.PI/180;return new P(radius*Math.Cos(a),radius*Math.Sin(a));}
        public static void Arc(DC d,Pen pn,double radius,double begin,double degrees){
            var g=new StreamGeometry();
            using(var c=g.Open()){
                c.BeginFigure(Polar(radius,begin),false,false);
                c.ArcTo(Polar(radius,begin+degrees),new Size(radius,radius),0,Math.Abs(degrees)>180,
                    degrees>=0?SweepDirection.Clockwise:SweepDirection.Counterclockwise,true,false);
            }
            g.Freeze();d.DrawGeometry(null,pn,g);
        }
        public static void Shape(DC d,string path,Brush b,Pen p){
            Geometry g;
            if(!paths.TryGetValue(path,out g)){g=Geometry.Parse(path);g.Freeze();paths[path]=g;}
            d.DrawGeometry(b,p,g);
        }
        public static void Dot(DC d,Brush b,double x,double y,double r){d.DrawEllipse(b,null,new P(x,y),r,r);}
        public static void Ring(DC d,Brush b,Pen p,double r){d.DrawEllipse(b,p,new P(),r,r);}
        public static void Star(DC d,Brush brush,double x,double y,double size,double angle){
            d.PushTransform(new TranslateTransform(x,y));
            if(angle!=0)d.PushTransform(new RotateTransform(angle));
            d.PushTransform(new ScaleTransform(size,size));
            Shape(d,"M0,-1 C0.115,-.26 .24,-.11 .88,0 C.24,.11 .115,.26 0,1 C-.115,.26 -.24,.11 -.88,0 C-.24,-.11 -.115,-.26 0,-1 Z",brush,null);
            d.Pop(); if(angle!=0)d.Pop(); d.Pop();
        }
        public static void Gem(DC d,Brush brush,Pen p,double x,double y,double size){
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new RotateTransform(45));
            d.DrawRectangle(brush,p,new Rect(-size*.707,-size*.707,size*1.414,size*1.414));
            d.Pop();d.Pop();
        }
        public static FormattedText Words(string text,double size,Brush b,bool bold,double dpi){
            return Words(text,size,b,bold,dpi,Cn);
        }
        public static FormattedText Words(string text,double size,Brush b,bool bold,double dpi,FontFamily family){
            return new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                new Typeface(family,FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,b,dpi);
        }
        public static void Txt(DC d,string text,double x,double cy,double size,string color,bool bold,double dpi){
            var f=Words(text,size,B(color),bold,dpi);d.DrawText(f,new P(x,cy-f.Height/2));
        }
        public static void Center(DC d,string text,double cx,double cy,double size,string color,bool bold,double dpi){
            var f=Words(text,size,B(color),bold,dpi);d.DrawText(f,new P(cx-f.Width/2,cy-f.Height/2));
        }
        public static void Rounded(DC d,Rect r,double radius,Brush b,Pen p){d.DrawRoundedRectangle(b,p,r,radius,radius);}
    }
}
