// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    // Character art is shared by the roundels, theme cards and tray button.
    // Sigils are traced on the translation stage in normalized coordinates.
    internal sealed partial class Friends {
        internal const int PetCount=9, Tarot=9, Halo=10, Flora=11, Night=12, Noel=13;
        internal static readonly string[] Styles={"kitten","bunny","panda","jade-dragon","nine-tails","moon-hare","rain-cloud","flan","dango",
            "arcana","sovereign-ring","summer-flora","nyx","snow-gift"};
        internal static readonly string[] Names={"奶糖猫","垂耳兔","小熊猫","青玉龙","九尾狐","桂月兔","晴雨云","焦糖布丁","糯米团",
            "塔罗星盘","神级魂环","仲夏夜花神","尼克斯","圣诞礼物"};
        internal static readonly string[] Endings={"鱼饼店长","花边围裙","苹果小掌柜","青玉捧珠","桃花铃","月牙糕","雨滴收藏家","奶油尖","一叶三团",
            "星辰显牌","九环归一","花冠盛放","长夜披星","红鼻驯鹿"};
        internal static readonly string[] Tales={"掰开鱼饼分你一半","歪头比心再眨眼","抱着苹果给你点赞","把明珠捧到你面前","耳朵轻颤点头致意","坐在月牙上请你吃糕","托起雨滴贴贴脸颊","把樱桃戴在头顶","三个小团子挤个抱抱",
            "星轨相连，中央翻开星牌","赤金刻纹逐圈汇入神印","风过花冠，花神在月下回眸","银星绕月，点亮夜神的蓝宝石","听铃声，点亮树顶的星"};
        internal static readonly string[] Groups={"点心铺","月下客","小甜点"};
        internal static bool Wide(int k){return k>=PetCount && k<=Noel;}
        internal static bool Cel(int k){return k>=0 && k<PetCount;}
        internal static bool Full(int k){return k==Noel;}
        internal static bool Sigil(int k){return k>=Tarot && k<=Night;}
        internal static double Duration(int k,bool demo,bool slow){
            if(k==Noel)return demo?(HolidayCue.LocalSong?8.72:5.8):slow?4.52:2.63;
            var film=Strip(k);
            if(film!=null && !film.Broken)return film.Duration(demo,slow);
            if(Sigil(k))return demo?(k==Tarot?4.48:k==Halo?4.18:4.72):slow?2.64:1.46;
            return demo?2.5:slow?1.56:.96;
        }
        internal static int Index(string id){return Array.IndexOf(Styles,id);}
        static readonly Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
        static readonly Dictionary<string,Geometry> paths=new Dictionary<string,Geometry>();
        static readonly Dictionary<string,Pen> strokes=new Dictionary<string,Pen>();
        static Brush B(string s){
            if(s==null)return null;
            Brush b;
            if(palette.TryGetValue(s,out b))return b;
            if(s[0]=='*')b=Ink.Radial(.30,.14,s.Substring(1).Split('/'));
            else if(s[0]=='~')b=Ink.Radial(.5,.5,s.Substring(1).Split('/'));
            else if(s.IndexOf('/')>=0)b=Ink.Fade(1.36,s.Split('/'));
            else b=Ink.B(s);
            palette.Add(s,b);return b;
        }
        static Pen Pen(string s,double w){
            if(s==null || w<=0)return null;
            string key=s+"@"+w.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
            Pen pen;
            if(!strokes.TryGetValue(key,out pen)){
                pen=Ink.Pen(B(s),w);
                if(strokes.Count<384)strokes.Add(key,pen);
            }
            return pen;
        }
        static Geometry PathOf(string key){
            Geometry g;
            if(!paths.TryGetValue(key,out g)){
                g=Geometry.Parse(key);g.Freeze();paths.Add(key,g);
            }
            return g;
        }
        static double Sat(double x){return x<0?0:x>1?1:x;}
        static double Ramp(double x,double a,double b){return Sat((x-a)/(b-a));}
        static double Ease(double x){x=Sat(x);return x*x*(3-2*x);}
        static double H(double x,double a,double b){return Ease((x-a)/(b-a));}
        static double Arc(double x,double a,double b){return Math.Sin(Math.PI*Ramp(x,a,b));}
        static double Breath(double x,double a,double b){
            double u=Arc(x,a,b);return u*u;
        }
        static double Wink(double x,double pivot,double span){
            // Fast lid drop, a short hold and a slower release.
            return H(x,pivot-.42*span,pivot-.09*span)*(1-H(x,pivot+.08*span,pivot+.58*span));
        }
        static double Rise(double x,double a,double b){
            double u=Ramp(x,a,b)-1;return 1+u*u*(2.46*u+1.46);
        }
        static double Bounce(double x,double a,double b){
            double u=Ramp(x,a,b);return Math.Sin(3*Math.PI*u)*(1-u)*(1-u);
        }
        const string Cocoa="5A362D",Cream="FFFDF1",White="FFFFFF",Gold="FFF1AE/EDB65D/BD6B31";
        readonly DC d;
        readonly int id;
        readonly double p,clock;
        readonly bool stage;
        Friends(DC context,int kind,double progress,double time,double over,double busy,bool big){
            d=context;id=kind;p=Sat(progress);clock=time;stage=big;
        }
        void At(double x,double y,double angle=0,double sx=1,double sy=double.NaN){
            var m=Matrix.Identity;
            if(sx!=1 || !double.IsNaN(sy))m.Scale(sx,double.IsNaN(sy)?sx:sy);
            if(angle!=0)m.Rotate(angle);
            m.Translate(x,y);d.PushTransform(new MatrixTransform(m));
        }
        void Clip(string s){d.PushClip(PathOf(s));}
        void Alpha(double a){d.PushOpacity(Sat(a));}
        void End(int n=1){while(n-->0)d.Pop();}
        void S(string path,string fill,string stroke=null,double w=4.5){
            d.DrawGeometry(B(fill),Pen(stroke,w),PathOf(path));
        }
        void L(string path,string stroke,double w=3.5){S(path,null,stroke,w);}
        void E(double x,double y,double rx,double ry,string fill,string stroke=null,double w=4){
            d.DrawEllipse(B(fill),Pen(stroke,w),new P(x,y),rx,ry);
        }
        void Dot(double x,double y,double r,string colour){E(x,y,r,r,colour);}
        void Glint(double x,double y,double size,string c="FFF4AF",double a=0){
            At(x,y,a,size);
            S("M0,-1 C.12,-.3 .26,-.11 .86,0 C.25,.11 .13,.3 0,1 C-.13,.3 -.22,.13 -.86,0 C-.25,-.1 -.12,-.3 0,-1Z",c);End();
        }
        void StarFlower(double x,double y,double a,double z,string light,string deep,string edge,double show=1){
            At(x,y,a,z);
            for(int i=0;i<5;i++){
                At(0,0,72*i,1,show);
                S("M0,2 C-15,-7 -13,-24 -3,-22 L0,-19 L3,-22 C16,-24 12,-6 0,2Z",light+"/"+deep,edge,1.6);
                L("M0,-4 L0,-11","91FFFCDF",1);End();
            }
            Dot(0,0,5.6,"FBB736");Dot(-1,-1.8,2.8,"FFF7BD");End();
        }
        internal static void Icon(DC d,int kind,double cx,double cy,double scale,double pose,double over,double t,double busy){
            if(kind<0 || kind>=Styles.Length || scale<=0)return;
            var a=new Friends(d,kind,pose,t,over,busy,false);
            a.At(cx,cy-.6*scale*over,0,scale*(1+.046*over));
            if(Local(kind))a.AlbumIcon();
            else if(Sigil(kind))a.SignIcon();
            else if(kind==Noel)a.WinterBadge();
            else a.PetIcon();
            if(busy>.01){
                Ink.Arc(d,Pen("6543372A",2.8),29.19,t*225,77);
                Ink.Arc(d,Pen("FFF1C5",1.44),29.19,t*225,77);
            }
            a.End();
        }
        internal static void Stage(DC d,int kind,double x,double y,double scale,double u,double t,bool showFirst=false){
            if(kind<0 || (!showFirst && u<=0) || scale<=0)return;
            d.PushTransform(new TranslateTransform(x-180*scale,y-180*scale));
            if(!showFirst)d.PushOpacity(H(u,0,.078));
            WideFrame(d,kind,360*scale,360*scale,u,t,1);
            if(!showFirst)d.Pop();d.Pop();
        }
        internal static void WideFrame(DC dc,int role,double width,double height,double u,double time,double dpi=0,bool demo=true,bool slow=false){
            if(role<0 || role>=Styles.Length || width<1 || height<1)return;
            var a=new Friends(dc,role,u,time,0,0,true);
            if(role==Noel){a.SnowScene(width,height,dpi,demo,slow);return;}
            a.At(width*.5,height*.5,0,Math.Min(width,height)/360);
            if(Sigil(role))a.Sign();else if(Local(role))a.LocalScene(demo,slow);else a.CelScene(demo,slow);
            a.End();
        }
    }
}
