// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        public const string WandId="wand", SkyId="mansions", TaoId="bagua",InkId="bagua-dark";
        public const string GoldId="bagua-five",LineId="bagua-line",ChalkId="bagua-chalk",OriginId="bagua-origin";
        public static readonly string[] ClassicStyles={WandId,SkyId,GoldId,OriginId,TaoId,InkId,LineId,ChalkId,LightId,RiftId,MoonId,RiverId,MirrorId};
        static string[] Catalogue(){
            var result=new string[ClassicStyles.Length+Friends.Styles.Length];
            ClassicStyles.CopyTo(result,0);Friends.Styles.CopyTo(result,ClassicStyles.Length);
            return result;
        }
        public static readonly string[] Styles=Catalogue();
        internal static bool FullScene(string id){return id==MoonId || id==RiverId || id==MirrorId;}
        internal static bool FullScreen(string id){
            return FullScene(id) || BladeTheme(id) || Friends.Full(Friends.Index(id));
        }
        // Tenths include the exit fade. Keep each preset relative to the
        // artwork: tracing a dial takes fewer beats than crossing a landscape.
        internal static int StandardTenths(string id){
            int actor=Friends.Index(id);
            if(actor==Friends.Noel)return 26;
            if(Friends.Sigil(actor))return actor==Friends.Night || actor==Friends.Flora?15:13;
            if(Friends.Cel(actor) || Friends.Local(actor)){
                var take=Friends.Strip(actor);
                if(take==null || take.Broken)return 15;
                // Use the selected gesture, not the silent lead-in or tail.
                return Win.Clamp((int)Math.Round(take.Span*6.5),12,22);
            }
            switch(id){
                case LightId:return 22;
                case RiftId:return 25;
                case MoonId:return 17;
                case MirrorId:case RiverId:return 19;
                case TaoId:case InkId:return 12;
                case LineId:case ChalkId:return 10;
                case SkyId:case GoldId:return 9;
                default:return 8;
            }
        }
        internal static int PresetTenths(string id,string pace){
            int n=StandardTenths(id);
            if(pace=="fast")return (n*6+5)/10;
            if(pace=="slow")return Friends.Index(id)==Friends.Noel?48:(n*16+5)/10;
            return n;
        }
        public static string StyleName(string style){
            int friend=Friends.Index(style);if(friend>=0)return Friends.Names[friend];
            switch(style){
                case MirrorId:return "镜海浮月";case RiverId:return "江月入画";case MoonId:return "摇落月";case LightId:return "含光";case RiftId:return "破妄";
                case OriginId:return "一生二";case InkId:return "墨夜归燕";case TaoId:return "山水入扇";case GoldId:return "五色流转";
                case LineId:return "双龙白描";case ChalkId:return "玄星罗盘";case SkyId:return "二十八宿";
                default:return "魔法星图";
            }
        }
        public static bool Valid(string style){return Array.IndexOf(Styles,style)>=0;}
        static readonly Brush Jade=Ink.Fade(1.12,"FFF1BE","9DFFEA","499FAD","C0FCEE");
        static readonly Brush Metal=Ink.Fade(.88,"B98849","FFE3AA","FFF7E1","DDAC67","FFF2C8");
        static readonly Brush Aqua=Ink.Radial(.24,.15,"1D6263","14404B","092839","060F1C");
        static readonly Brush DiskMagic=Ink.Radial(.5,.5,"DB1C1D51","E0161A48","DE151335","EB151839","DF1D204B","7722185A","00141450");
        static readonly Brush DiskSky=Ink.Radial(.5,.5,"E7052435","E8093042","E7082030","EC0A1D30","E309192C","77062E3F","0006355D");
        static readonly Brush WarmLight=Ink.Radial(.5,.5,"FDF8DBA2","87FFCA63","45F8B04D","00EB7B3F");
        static readonly Brush Frost=Ink.Radial(.5,.5,"ECFFFFFF","8F9DE7FF","3B649BFC","005FEBFD");
        static readonly Brush Mint=Ink.Radial(.5,.5,"CEBCFFDE","648DF9CA","3049D9AA","0024BAAC");
        static readonly FontFamily Serif=new FontFamily("STKaiti, KaiTi, SimSun, Microsoft YaHei UI, Segoe UI");
        // Line order is from the centre outwards. South sits at twelve o'clock.
        static readonly string[] Lines={"101","000","110","111","010","001","100","011"};
        const string Names="离坤兑乾坎艮震巽";
        const string Xiu="角亢氐房心尾箕斗牛女虚危室壁奎娄胃昴毕觜参井鬼柳星张翼轸";
        static readonly P[] Dipper={new P(-48,17),new P(-33,6),new P(-16,5),new P(0,-4),new P(5,-26),new P(36,-29),new P(31,-4),new P(0,-4)};
        static readonly P[] Constellation={new P(-84,8),new P(-62,-44),new P(-33,-26),new P(-10,-83),new P(23,-44),new P(72,-54),new P(85,-7),new P(48,14),new P(66,58),new P(15,84),new P(-7,46),new P(-47,63),new P(-71,37),new P(-84,8)};
        static readonly P[] InnerStars={new P(-33,-26),new P(-24,11),new P(-7,46),new P(6,9),new P(48,14),new P(23,-44),new P(6,9),new P(-33,-26)};
        static readonly string[] Elements={"火","土","金","水","木"};
        static readonly string[] Groups={"青龙","玄武","白虎","朱雀"};
        static readonly string[] GroupInk={"83F6D3","8ABEFF","FFF4D8","FFA986"};
        static readonly double[] StarRadii={89,80,95,91,76,85,95, 83,92,79,82,96,85,94, 80,95,89,91,84,95,80, 92,80,85,100,88,75,92};

        static double Seg(double t,double a,double b){return Win.Limit((t-a)/(b-a),0,1);}
        static double Ease(double x){return x*x*(3-2*x);}
        static void Glint(DC d,P p,Brush flare,double r,double angle){
            if(r<=0)return;
            Ink.Dot(d,flare,p.X,p.Y,r*2.15);
            Ink.Star(d,Brushes.White,p.X,p.Y,r,angle);
            Ink.Dot(d,Brushes.White,p.X,p.Y,r*.23);
        }
        // A partial path is cut by true accumulated length. Its last vertex is
        // the luminous pen, never a whole polyline behind a changing opacity.
        static void Trace(DC d,P[] path,Pen pen,double progress,Brush flare){
            if(progress<=0 || path.Length<2)return;
            double length=0;
            for(int i=1;i<path.Length;i++)length+=(path[i]-path[i-1]).Length;
            double left=length*Math.Min(progress,1);
            var geo=new StreamGeometry();P head=path[0];
            using(var c=geo.Open()){
                c.BeginFigure(head,false,false);
                for(int i=1;i<path.Length && left>0;i++){
                    Vector v=path[i]-path[i-1];double dist=v.Length;
                    if(dist<.001)continue;
                    head=path[i-1]+v*Math.Min(1,left/dist);
                    c.LineTo(head,true,false);left-=dist;
                }
            }
            geo.Freeze();d.DrawGeometry(null,pen,geo);
            if(progress<1 && flare!=null)Glint(d,head,flare,6,8);
        }
        static void Sweep(DC d,double r,double begin,double span,double u,Pen pen,Brush light){
            if(u<=0)return;
            if(u>=1 && Math.Abs(span)>=359.995)Ink.Ring(d,null,pen,r);
            else Ink.Arc(d,pen,r,begin,Math.Min(1,u)*span);
            if(u<1 && light!=null){
                double a=begin+u*span;
                double tail=Math.Sign(span)*Math.Min(Math.Abs(span)*u,20);
                Ink.Arc(d,Ink.Pen("59FFFBCD",pen.Thickness+1.25),r,a-tail,tail);
                Glint(d,Ink.Polar(r,a),light,6.2,0);
            }
        }
        static void Stroke(DC d,Pen pen,P from,P to,double u){
            if(u>0)d.DrawLine(pen,from,from+(to-from)*Math.Min(1,u));
        }
        static void Glyph(DC d,string value,P p,double size,string color,double u){
            if(u<=0)return;
            var f=Ink.Words(value,size,Ink.B(color),false,1,Serif);
            if(u<1)d.PushClip(new RectangleGeometry(new Rect(p.X-size*1.3,p.Y-size*.75,size*2.6,size*1.5*u)));
            d.DrawText(f,new P(p.X-f.Width/2,p.Y-f.Height/2));
            if(u<1)d.Pop();
        }
        public static void Button(DC d,string style,double x,double y,double scale,bool active,double hover,double phase,double busy){
            int friend=Friends.Index(style);
            if(friend>=0){Friends.Icon(d,friend,x,y,scale,active?1:0,hover,phase,busy);return;}
            if(active){Translated(d,style,x,y,scale,hover,phase,busy);return;}
            if(FullScene(style)){
                d.PushTransform(new TranslateTransform(x,y));double m=scale*(1+.05*hover);
                d.PushTransform(new ScaleTransform(m,m));
                if(style==MirrorId)MirrorFace(d,hover,phase,busy);else if(style==MoonId)MoonOrb(d,hover,phase,busy);else RiverOrb(d,hover,phase,busy);
                d.Pop();d.Pop();return;
            }
            if(BladeTheme(style)){
                d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(scale,scale));
                Ink.Dot(d,Shadow,0,2.1,30.5);
                double m=1+hover*.05;
                d.PushTransform(new ScaleTransform(m,m));
                LandscapeSeal(d,style==RiftId,hover);
                if(busy>0){
                    Ink.Arc(d,Ink.Pen(Snow,1.65),26.05,phase*210,73);
                    Ink.Arc(d,Ink.Pen(Carbon,1.85),26.05,phase*210+180,73);
                }
                d.Pop();d.Pop();d.Pop();return;
            }
            if(style==WandId){Wand(d,x,y,scale,false,hover,phase,busy);return;}
            if(style==OriginId){OriginButton(d,x,y,scale,hover,phase,busy);return;}
            if(style!=SkyId){MonoButton(d,x,y,scale,hover,phase,busy,style);return;}
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(scale,scale));
            Ink.Dot(d,Shadow,0,2.25,31.6);
            if(hover>0 || busy>0){
                d.PushOpacity(Win.Limit(.4+hover*.45+busy*.27,0,1));
                Ink.Dot(d,Teal,0,0,32);d.Pop();
            }
            double grow=1+.05*hover;
            d.PushTransform(new ScaleTransform(grow,grow));
            Ink.Ring(d,Ink.B("080C12"),Ink.Pen("7D0E1423",1.45),24.65);
            Ink.Ring(d,Aqua,Ink.Pen(Metal,1.12),23.75);
            Ink.Ring(d,null,Ink.Pen("AE80ECE1",.67),18.55);
            Ink.Ring(d,null,Ink.Pen("604BC19E",.45),12.1);
            for(int i=0;i<28;i++){
                P a=Ink.Polar(21.1,i*360/28.0-90+11*hover);
                if(i%7==0)Ink.Gem(d,Metal,null,a.X,a.Y,1.6);
                else Ink.Dot(d,Ink.B("CEFFF3D1"),a.X,a.Y,.63);
            }
            d.PushTransform(new RotateTransform(-12+hover*16));
            d.PushTransform(new TranslateTransform(1.55,2.05));d.PushTransform(new ScaleTransform(.325,.325));
            Trace(d,Dipper,Ink.Pen("F5DE9D",3.3),1,null);
            for(int j=0;j<7;j++){
                var p=Dipper[j];Ink.Dot(d,WarmLight,p.X,p.Y,11);
                Ink.Dot(d,Ink.B("FFFAE4"),p.X,p.Y,4.3);
            }
            d.Pop();d.Pop();d.Pop();
            Ink.Star(d,Ink.B("7DFFE8"),6,9,4.35,0);
            Ink.Star(d,Ink.B("FFF8CF"),-9,-8.1,2.6,-8);
            if(busy>0){
                Ink.Arc(d,Ink.Pen(Jade,1.65),25.5,phase*199,62);
                Ink.Arc(d,Ink.Pen(Metal,1.25),25.5,phase*199+180,34);
            }
            d.Pop();d.Pop();d.Pop();
        }
        static void Compass(DC d,double u,double t,Brush accent,Brush light){
            double arm=Seg(u,.23,.96);
            Sweep(d,139,-90,360,arm,Ink.Pen(accent,1.15),light);
            Sweep(d,144,-90,-360,Seg(u,.28,1),Ink.Pen("C9FDE5B7",.6),WarmLight);
            Sweep(d,134.5,90,-360,Seg(u,.19,.88),Ink.Pen("91F8E9CD",.5),null);
            var minor=Ink.Pen("9AF1E3C0",.65);
            var major=Ink.Pen(accent,1.15);
            for(int i=0;i<120;i++){
                double v=Seg(arm*1.1-i/120.0,0,.1);if(v<=0)break;
                double a=-90+3*i;
                Stroke(d,i%5==0?major:minor,Ink.Polar(139.5,a),Ink.Polar(i%5==0?144:141.2,a),v);
            }
            for(int j=0;j<8;j++){
                double v=Ease(Seg(u,.33+.048*j,.59+.048*j));if(v<=0)continue;
                d.PushTransform(new RotateTransform(j*45));
                double h=j%2==0?22:11;
                var path=new[]{new P(-5.6,-144),new P(0,-144-h),new P(5.6,-144),new P(0,-149),new P(-5.6,-144)};
                Trace(d,path,Ink.Pen(accent,.85),v,null);
                if(v>.5){
                    double k=2*v-1;
                    Ink.Gem(d,Ink.B("111C36"),Ink.Pen(accent,.9),0,-140,4.5*k);
                    Ink.Gem(d,accent,null,0,-140,2.15*k);
                    Ink.Star(d,accent,0,-149,4.7*k,0);
                    Ink.Dot(d,light,0,-149,9*k);
                    if(j%2==0){
                        Ink.Dot(d,accent,0,-171,1.15*k);
                        for(int s=-1;s<=1;s+=2){
                            Trace(d,new[]{new P(s*6,-147),new P(s*10,-152),new P(s*19,-146),new P(s*32,-144)},minor,k,null);
                            Ink.Gem(d,accent,null,s*10,-152,1.54*k);
                        }
                    }
                }
                d.Pop();
            }
            if(u>.84){
                double a=t*48-90;
                d.PushOpacity(Seg(u,.84,.99));
                for(int i=0;i<2;i++){
                    P p=Ink.Polar(139,a+180*i);
                    Ink.Arc(d,Ink.Pen("99FFF7CB",1.65),139,a+180*i-26,26);
                    Glint(d,p,light,5.3,0);
                }
                d.Pop();
            }
        }
        static void Mansions(DC d,double u,double t){
            double q=Seg(u,.01,.49);
            Sweep(d,57,-90,360,Seg(u,.06,.58),Ink.Pen("B996EDDE",.71),Mint);
            Sweep(d,61,90,-360,Seg(u,.13,.69),Ink.Pen("78E6F3F9",.53),null);
            Sweep(d,109,-90,360,Seg(u,.2,.86),Ink.Pen(Metal,.9),WarmLight);
            Sweep(d,113,90,-360,Seg(u,.24,.93),Ink.Pen("8BB7E8E1",.67),null);
            for(int i=0;i<2;i++){
                d.PushTransform(new RotateTransform(22.5+90*i));
                d.PushTransform(new ScaleTransform(1,.45));
                Sweep(d,56,-90,360,q,Ink.Pen("679DF3E3",.88),null);d.Pop();d.Pop();
            }
            Trace(d,Dipper,Ink.Pen("514FDEC9",4.75),q,null);
            Trace(d,Dipper,Ink.Pen("FFECB1",1.3),q,WarmLight);
            double dist=0,total=0;
            for(int i=1;i<Dipper.Length;i++)total+=(Dipper[i]-Dipper[i-1]).Length;
            for(int i=0;i<7;i++){
                if(i>0)dist+=(Dipper[i]-Dipper[i-1]).Length;
                double f=Ease(Seg(q,dist/total,dist/total+.125));
                var c=Dipper[i];
                if(f<=0)break;
                Glint(d,c,WarmLight,f*(5.8+Math.Sin(3.95*t+i)*1.4),5);
                d.DrawEllipse(Ink.B("FFF9DE"),Ink.Pen("C8FFEFA9",.65),c,2*f,2*f);
            }
            P pole=new P(15,27);
            if(q>.5)Glint(d,pole,Mint,8.6*Seg(q,.5,.89),0);
            for(int j=0;j<4;j++){
                double a=180-j*90;
                double v=Seg(u,.195+.076*j,.717+.076*j);if(v<=0)continue;
                string tint=GroupInk[j];
                var pen=Ink.Pen(tint,.96);
                Sweep(d,105,a+42,-84,v,pen,j==3?Sun:Mint);
                Stroke(d,Ink.Pen("93DAC79F",.6),Ink.Polar(61,a+45),Ink.Polar(134,a+45),v);
                Glyph(d,Groups[j],Ink.Polar(68,a),9.6,tint,Seg(v,.16,.72));
                var group=new P[7];
                for(int i=0;i<7;i++){
                    double ang=a+(3-i)*90/7.0;
                    group[i]=Ink.Polar(StarRadii[j*7+i],ang);
                    double k=Seg(v,.108*i,.108*i+.28);
                    if(k<=0)continue;
                    Glyph(d,Xiu.Substring(j*7+i,1),Ink.Polar(123.7,ang),12.5,tint,Seg(k,.08,.93));
                    P p=group[i];
                    Stroke(d,Ink.Pen("7094CAEA",.5),Ink.Polar(104,ang),p,k);
                    Ink.Gem(d,Ink.B(tint),null,Ink.Polar(110.9,ang).X,Ink.Polar(110.9,ang).Y,1.75*k);
                }
                Trace(d,group,Ink.Pen("446CD1F8",3.9),v,null);
                Trace(d,group,pen,v,Frost);
                for(int i=0;i<7;i++){
                    double k=Seg(v,.136*i,.136*i+.138);if(k<=0)continue;
                    P p=group[i];double r=i==0||i==4?2.4:1.8;
                    Ink.Dot(d,j>1?Sun:Teal,p.X,p.Y,k*7);
                    Ink.Dot(d,Ink.B(tint),p.X,p.Y,r*k);
                    Ink.Dot(d,Brushes.White,p.X,p.Y,r*.67*k);
                    if(i==0 || i==4)Ink.Star(d,Ink.B(tint),p.X,p.Y,5*k,10);
                }
            }
        }
        static void Arcana(DC d,double u,double t){
            double f=Seg(u,0,.39);
            if(f>0){
                double e=Ease(f);
                Ink.Dot(d,Glow,0,0,e*43);
                Ink.Star(d,Ink.B("86A9AAFF"),0,0,29*e,45);
                Ink.Star(d,Pearl,0,0,22.5*e,0);
                Ink.Star(d,Brushes.White,0,0,14*e,0);
            }
            var silver=Ink.Pen("B7C4E8FE",.8);
            Sweep(d,98,90,-360,Seg(u,.13,.77),silver,Teal);
            Sweep(d,103,-90,360,Seg(u,.1,.82),Ink.Pen(Pearl,.74),Sun);
            Sweep(d,126,90,-360,Seg(u,.25,.9),Ink.Pen("BCB9B6FF",.8),null);
            d.PushTransform(new RotateTransform(-13+t*5.8));
            for(int i=0;i<12;i++){
                double a=i*30;
                double u1=Seg(u,.2+i*.041,.42+i*.041);
                if(u1<=0)continue;
                Sweep(d,115.5,a+6,18,u1,Ink.Pen("DDC5C4FF",.82),null);
                Sweep(d,119.1,a+9,12,u1,Ink.Pen("93A3DDFF",.7),null);
                var p=Ink.Polar(115.5,a);
                double r=i%3==0?5.6:3.55;
                Ink.Gem(d,Ink.B("221F46"),Ink.Pen(Pearl,1),p.X,p.Y,r*u1);
                Ink.Gem(d,Ink.B("FFFFED"),null,p.X,p.Y,r*.48*u1);
                if(i%3==0){
                    Ink.Dot(d,Glow,p.X,p.Y,13*u1);
                    Ink.Star(d,Ink.B("FFFFDD"),p.X,p.Y,11*u1,a);
                }
                if(i%2==0)Stroke(d,Ink.Pen("5867B7EE",.75),Ink.Polar(98,a),Ink.Polar(98,a+120),u1);
            }
            d.Pop();
            d.PushTransform(new RotateTransform(-3+t*2.95));
            var q=Seg(u,.066,.8);
            var p2=Seg(u,.23,.91);
            Trace(d,Constellation,Ink.Pen("5D8292FF",4),q,null);
            Trace(d,Constellation,Ink.Pen("BAF5FF",1.24),q,Frost);
            Trace(d,InnerStars,Ink.Pen("EBFFE8B2",.9),p2,WarmLight);
            for(int i=0;i<13;i++){
                double k=Ease(Seg(q,i/13.5,i/13.5+.106));
                P p=Constellation[i];
                Glint(d,p,i%3==0?Sun:Teal,k*(i%3==0?10.15:5.86)*(.94+.13*Math.Sin(i*3.5+4*t)),7);
            }
            d.Pop();
        }
        // The same renderer is used for the live overlay, settings previews,
        // artwork and deterministic, frame-by-frame regression tests.
        public static void Draw(DC d,string style,double cx,double cy,double scale,double t,double progress,double bloom){
            double u=Win.Limit(progress,0,1);if(u<=0 || scale<=0)return;
            int friend=Friends.Index(style);
            if(friend>=0){Friends.Stage(d,friend,cx,cy,scale,u,t);return;}
            if(style==RiverId){RiverScroll.Draw(d,cx,cy,scale,u,t,0);return;}
            if(style==MirrorId){MirrorStroke.Draw(d,cx,cy,scale,u,t,0);return;}
            if(style==MoonId){MoonTide.Draw(d,cx,cy,scale,u,t,0);return;}
            if(BladeTheme(style)){SwordArt.Draw(d,cx,cy,scale,u,t,style==RiftId,0);return;}
            if(style==OriginId){Origin(d,cx,cy,scale,t,u,bloom);return;}
            if(style==GoldId){Classic(d,cx,cy,scale,t,u,bloom);return;}
            if(style==LineId || style==ChalkId){PlainSeal(d,cx,cy,scale,t,u,bloom,style==ChalkId);return;}
            if(style==TaoId || style==InkId){Seal(d,cx,cy,scale,t,u,bloom,style==InkId);return;}
            bool sky=style==SkyId;
            d.PushTransform(new TranslateTransform(cx,cy));d.PushTransform(new ScaleTransform(scale,scale));
            var body=sky?DiskSky:DiskMagic;
            var accent=sky?Jade:Rim;var flare=sky?Mint:Frost;
            double breadth=Ease(Seg(u,0,.44));
            Ink.Dot(d,body,0,0,181*breadth);
            if(u<.48){
                double z=1-u/.48;
                d.PushOpacity(z*.49);
                Ink.Ring(d,null,Ink.Pen(accent,.9),.1+151*breadth);
                d.Pop();
            }
            for(int i=0;i<89;i++){
                double r=21+i*71%149;
                if(r>181*breadth)continue;
                double a=i*137.5077+t*(5+i%11);
                P p=Ink.Polar(r+3*Math.Sin(t*1.57+i),a);
                double size=(.66+.36*Math.Sin(i*6.74+t*4.7))*Seg(u,i*.005,i*.005+.23);
                if(i%9==0)Ink.Star(d,accent,p.X,p.Y,2.76*size,9);
                else Ink.Dot(d,Ink.B(sky?"C2ADFFF3":"C4D4D9FF"),p.X,p.Y,size);
            }
            Compass(d,u,t,accent,flare);
            if(sky)Mansions(d,u,t);else Arcana(d,u,t);
            if(bloom>0){
                double k=1-bloom;
                d.PushOpacity(Win.Limit(bloom,0,1));
                Ink.Ring(d,null,Ink.Pen("AEFFF9E1",1.03),144+k*30);
                for(int i=0;i<16;i++){
                    var p=Ink.Polar(145+(17+i%3*6)*k,i*22.5);
                    Glint(d,p,flare,3.9*bloom,0);
                }
                d.Pop();
            }
            d.Pop();d.Pop();
        }
    }
}
