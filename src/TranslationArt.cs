// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static partial class Magic {
        // Each chart has one counterpart. A feature of the original drawing
        // (light, pearls, five colours, two fish, folds, wing, arch or axis)
        // survives the transition. None of the icons contains a status glyph.
        public static string AfterName(string id){
            int friend=Friends.Index(id);if(friend>=0)return Friends.Endings[friend];
            switch(id){
                case MirrorId:return "银蚌含珠";case RiverId:return "仗剑行舟";case MoonId:return "一叶月舟";case LightId:return "松间剑影";case RiftId:return "一剑开山";
                case WandId:return "星火宫灯"; case SkyId:return "珍珠天球仪";
                case GoldId:return "五色梅盏"; case OriginId:return "游鱼成双";
                case TaoId:return "山水折扇"; case InkId:return "月下飞燕";
                case LineId:return "双龙玉璜"; case ChalkId:return "定向罗盘";
                default:return "";
            }
        }
        public static string Story(string id){
            int friend=Friends.Index(id);if(friend>=0)return Friends.Tales[friend];
            switch(id){
                case MirrorId:return "众月映海，蚌中凝珠";case RiverId:return "墨开江月，仗剑行舟";case MoonId:return "刀光画月，舟头灯明";case LightId:return "松下留白，剑影入水";case RiftId:return "重剑过关，赤日照山";
                case WandId:return "杖尖的星火点亮宫灯";case SkyId:return "北斗升起，星珠落在球面";
                case GoldId:return "金木水火土，各占一瓣";case OriginId:return "两尾游鱼首尾相逐，绕成一环";
                case TaoId:return "纸上山水沿扇骨铺开";case InkId:return "一笔墨化作掠月的燕子";
                case LineId:return "圆弧成玉，双龙相向";case ChalkId:return "八方刻度间，长针定向";
                default:return "";
            }
        }
        static void Translated(DC d,string id,double x,double y,double scale,double hover,double phase,double busy,double open=1){
            d.PushTransform(new TranslateTransform(x,y));
            double k=scale*(1+.045*hover);
            d.PushTransform(new ScaleTransform(k,k));
            if(id==RiverId)RiverSkiff(d,open,hover,phase,busy);
            else if(id==MirrorId)PearlShell(d,open,hover);
            else if(id==MoonId)MoonSkiff(d,open,hover,phase,busy);
            else if(BladeTheme(id))BladeIcon(d,id==RiftId,hover,busy,phase,open);
            else if(id==WandId)Lantern(d,hover,phase,busy,open);
            else if(id==SkyId)CelestialGlobe(d,hover,phase,busy,open);
            else if(id==GoldId)BlossomCup(d,hover,phase,busy,open);
            else if(id==OriginId)Koi(d,hover,phase,busy,open);
            else if(id==TaoId)Fan(d,hover,phase,busy,open);
            else if(id==InkId)Swallow(d,hover,phase,busy,open);
            else if(id==LineId)DragonJade(d,hover,phase,busy,open);
            else CompassNeedle(d,hover,phase,busy,open);
            if(busy>0){
                Ink.Arc(d,Ink.Pen(Snow,1.36),28.55,phase*186,62);
                Ink.Arc(d,Ink.Pen(Carbon,1.3),28.55,phase*186+180,62);
            }
            d.Pop();d.Pop();
        }
        static readonly Brush Lamp=Ink.Radial(.54,.48,"FFF8D8","F7D8A6","D67570","893366","461A4D");
        static readonly Brush LampSide=Ink.Fade(.3,"221848","6B407E","A56CA0","382357");
        static readonly Brush Gilt=Ink.Fade(.78,"FFFACF","D49648","FFE8AA","F3BE6B","956229","FFE99B");
        static readonly Brush BlueBlack=Ink.B("161326");
        static void Lantern(DC d,double hover,double phase,double busy,double open){
            // One star is passed from the wand to the centre of a six-sided lamp.
            d.PushTransform(new RotateTransform((1-open)*-19+hover*5+busy*4*Math.Sin(phase*4),0,-22));
            Ink.Dot(d,Glow,0,-3,27);
            var dark=Ink.Pen(BlueBlack,1.75);var light=Ink.Pen(Gilt,1.27);
            d.DrawEllipse(null,Ink.Pen(BlueBlack,3.4),new P(0,-23.2),3.6,3.6);
            d.DrawEllipse(null,light,new P(0,-23.2),3.6,3.6);
            Ink.Shape(d,"M-20,-15 Q-12,-16 -6,-21 L6,-21 Q11,-16 20,-15 L14,12 L-14,12 Z",LampSide,dark);
            Ink.Shape(d,"M-20,-15 L-10,-13 -7,10 -14,11 Z M20,-15 L10,-13 7,10 14,11 Z",Violet,light);
            Ink.Shape(d,"M-10,-13 L10,-13 7.65,10 -7.65,10 Z",Lamp,light);
            Ink.Shape(d,"M-21,-16 L-10,-20 0,-22 10,-20 21,-16 20,-13 10,-14 -10,-14 -20,-13 Z",Gilt,dark);
            Ink.Shape(d,"M-19,-15 L-10,-17 10,-17 19,-15",null,Ink.Pen("452240",1.15));
            Ink.Dot(d,Sun,0,-2,10*open);
            Ink.Star(d,Ink.B("B3574C"),0,-2,9,5);
            Ink.Star(d,Ink.B("FFFEED"),0,-2,7.25*open,5);
            Ink.Star(d,Ink.B("FFFBD9"),-4.25,-7,2.0*open,3);
            Ink.Star(d,Ink.B("FFFBD9"),4.6,3,2.2*open,3);
            Ink.Shape(d,"M-16,9 L16,9 16,12 6,15 -6,15 -16,12 Z",Gilt,dark);
            Ink.Line(d,Ink.Pen("31183D",1.18),-12,11,12,11);
            for(int j=-1;j<=1;j++){
                double xx=j*14,yy=j==0?15:12;
                d.PushTransform(new TranslateTransform(xx,yy));
                d.PushTransform(new RotateTransform(-10*hover+6*(1-open)*j));
                double z=j==0?1:.68;
                d.PushTransform(new ScaleTransform(z,z));
                Ink.Line(d,Ink.Pen(BlueBlack,2.6),0,0,0,6.2);
                Ink.Dot(d,Gilt,0,2,1.95);
                Ink.Shape(d,"M0,4 Q3,5 3,12 L-3,12 Q-3,5 0,4 Z",Gilt,Ink.Pen(BlueBlack,1.22));
                d.Pop();d.Pop();d.Pop();
            }
            Ink.Star(d,Ink.B("FFF4B7"),19,-13,4.75,6);
            d.Pop();
        }
        static readonly Brush Sphere=Ink.Radial(.32,.21,"33767B","13535C","08334A","051932","071427");
        static void CelestialGlobe(DC d,double hover,double t,double busy,double open){
            var metal=Ink.Pen(Gilt,1.85);var outer=Ink.Pen("05212A",1.6);
            Ink.Shape(d,"M-2,13 L2,13 3.5,20 13,23 13,25 -13,25 -13,23 -3.5,20 Z",Gilt,outer);
            Ink.Line(d,Ink.Pen("79461D",1),-9.5,23,9.5,23);
            Ink.Dot(d,Gilt,0,18.7,3.25);
            d.PushTransform(new TranslateTransform(0,-4.1));
            d.PushTransform(new RotateTransform(25+hover*12+28*(1-open)+busy*5*Math.Cos(t*4)));
            Ink.Line(d,Ink.Pen("142235",4.2),0,-25,0,23);
            Ink.Line(d,metal,0,-25,0,22);
            Ink.Dot(d,Gilt,0,-24.6,2.2);
            Ink.Ring(d,null,Ink.Pen("111B28",4.28),21.44);
            Ink.Ring(d,null,metal,21.44);
            Ink.Ring(d,Sphere,Ink.Pen("E7C98E",.9),18.78);
            d.DrawEllipse(null,Ink.Pen("AA6FC4BB",.74),new P(),9.5,18.5);
            d.DrawEllipse(null,Ink.Pen("887FE5CC",.75),new P(),18.5,7.3);
            d.PushTransform(new RotateTransform(-37));
            d.PushTransform(new TranslateTransform(1.85,1.35));
            d.PushTransform(new ScaleTransform(.342,.342));
            Trace(d,Dipper,Ink.Pen("FFE0A8",3.23),open,null);
            for(int i=0;i<7;i++){
                var p=Dipper[i];double size=Ease(Seg(open,.074*i,.42+.074*i));
                Ink.Dot(d,WarmLight,p.X,p.Y,9.4*size);
                Ink.Dot(d,Snow,p.X,p.Y,4.1*size);
            }
            d.Pop();d.Pop();d.Pop();
            Ink.Star(d,Ink.B("E8FEFF"),-8,-10,3.34,1);
            Ink.Star(d,Ink.B("EAFFE9"),6,11,2.47,3);
            d.Pop();
            d.PushTransform(new RotateTransform(-16+open*19));
            string band="M-19,-6 C-35,0 -19,7 0,7 C19,7 35,0 19,-6";
            Ink.Shape(d,band,null,Ink.Pen("0F1625",4.22));
            Ink.Shape(d,band,null,Ink.Pen(Gilt,2.08));
            for(int j=-2;j<=2;j++)Ink.Dot(d,Snow,j*7,7-.36*j*j,.99);
            d.Pop();d.Pop();
        }
        static readonly Brush[] Petals={
            Ink.Fade(1.48,"FFB292","DF5D45","591D23"),Ink.Fade(1.48,"FFF2A9","E3A13A","79471A"),
            Ink.Fade(1.48,"FFFDF5","DFEFED","8B918A"),Ink.Fade(1.48,"9FDFFF","3E86BE","173753"),
            Ink.Fade(1.48,"9CF0C8","40AC8B","12574E")
        };
        static void BlossomCup(DC d,double hover,double t,double busy,double open){
            d.PushTransform(new RotateTransform(-34*(1-open)+hover*8+busy*t*34));
            Ink.Dot(d,Shadow,0,1,29);
            const string petal="M0,0 L-10,-13 C-14,-18 -9,-26 0,-26 C9,-26 14,-18 10,-13 Z";
            for(int pass=0;pass<2;pass++)for(int j=0;j<5;j++){
                double grow=.29+.71*Ease(Seg(open,j*.07,.70+j*.07));
                d.PushTransform(new RotateTransform(j*72));
                d.PushTransform(new ScaleTransform(grow,grow));
                if(pass==0)Ink.Shape(d,petal,Ink.B("0E312C"),Ink.Pen("0C2222",3.65));
                else{
                    Ink.Shape(d,petal,Ink.B("0E312C"),Ink.Pen(Gilt,1.74));
                    Ink.Shape(d,"M0,-6 C-2,-11 -8,-13 -8,-17 C-8,-24 8,-24 8,-17 C8,-13 2,-11 0,-6 Z",Petals[j],Ink.Pen("FFE6AC",.67));
                    Ink.Shape(d,"M-5,-17 Q-4,-21 1,-20",null,Ink.Pen("AEFFFFFF",1.08));
                    Ink.Line(d,Ink.Pen("96FFE4B1",1.05),0,-7,0,-15);
                }
                d.Pop();d.Pop();
            }
            Ink.Ring(d,Ink.B("001D1B"),Ink.Pen(Gilt,1.2),7.85);
            YinYang(d,6.2,1,8+hover*30);
            d.Pop();
        }

        static readonly Brush JadeStone=Ink.Fade(1.9,"FCFCFC","DDDEDE","FFFFFF","C6C7C7","F6F6F6");
        static void DragonJade(DC d,double hover,double t,double busy,double open){
            d.PushTransform(new RotateTransform((1-open)*19-hover*7+busy*6*Math.Sin(3*t),0,-23));
            Ink.Shape(d,"M0,-26 Q-4,-18 -19,-3 M0,-26 Q4,-18 19,-3",null,Ink.Pen(Snow,3.44));
            Ink.Shape(d,"M0,-26 Q-4,-18 -19,-3 M0,-26 Q4,-18 19,-3",null,Ink.Pen(Carbon,1.68));
            Ink.Gem(d,Carbon,Ink.Pen(Snow,1.18),0,-22,4.42);
            Ink.Dot(d,Snow,0,-22,1.17);
            Ink.Shape(d,"M0,-18 L0,-7",null,Ink.Pen(Carbon,1.94));
            Ink.Dot(d,Snow,0,-7.7,4.91);
            Ink.Dot(d,Carbon,0,-7.7,3.85);
            Ink.Dot(d,Snow,0,-7.7,1.72);
            Ink.Shape(d,"M0,13 L0,24",null,Ink.Pen(Snow,3.7));
            Ink.Shape(d,"M0,13 L0,24",null,Ink.Pen(Carbon,1.48));
            Ink.Gem(d,Carbon,Ink.Pen(Snow,1.12),0,23,5.2);
            string arc="M-25,-5 A25.2,25.2 0 0 0 25,-5 L14,-5 A14.25,14.25 0 0 1 -14,-5 Z";
            d.PushTransform(new TranslateTransform(0,-2.5));
            Ink.Shape(d,arc,JadeStone,Ink.Pen(Snow,3.85));
            Ink.Shape(d,arc,JadeStone,Ink.Pen(Carbon,1.95));
            d.PushTransform(new TranslateTransform(0,-6));
            for(int j=-2;j<=2;j++){
                d.PushTransform(new RotateTransform(180+j*21.7));
                Ink.Shape(d,"M-3,-18 Q-3.5,-23 .5,-22 C4,-22 4,-17 .8,-17 Q-1.35,-17 -.85,-19.4",null,Ink.Pen(Carbon,1.28));
                d.Pop();
            }
            d.Pop();
            for(int j=-1;j<=1;j+=2){
                d.PushTransform(new ScaleTransform(j,1));
                const string dragon="M13,3 Q15,.5 14,-3 L8,-2 Q5,-2 6,-7 L10,-10 17,-13 25,-10 21,-8 Q27,-5 24,2 L21,5";
                Ink.Shape(d,dragon,JadeStone,Ink.Pen(Snow,3.92));
                Ink.Shape(d,dragon,JadeStone,Ink.Pen(Carbon,2.06));
                Ink.Dot(d,Carbon,15,-7.8,2.25);
                Ink.Dot(d,Snow,14.5,-8.2,.79);
                Ink.Shape(d,"M7,-4.2 L10.5,-5 M19,-5 Q23,-.5 17.8,1.3 Q15.9,1 17,-1.5",null,Ink.Pen(Carbon,1.3));
                Ink.Arc(d,Ink.Pen(Carbon,.95),18.95,14,16);
                d.Pop();
            }
            d.Pop();d.Pop();
        }
        static void CompassNeedle(DC d,double hover,double t,double busy,double open){
            const string shell="M-10,-23 L10,-23 23,-10 23,10 10,23 -10,23 -23,10 -23,-10 Z";
            Ink.Shape(d,shell,Carbon,Ink.Pen(Carbon,3.05));
            Ink.Shape(d,shell,Carbon,Ink.Pen(Snow,1.24));
            Ink.Ring(d,Snow,Ink.Pen(Carbon,1.5),20.2);
            Ink.Ring(d,null,Ink.Pen(Carbon,1),12.75);
            for(int i=0;i<32;i++){
                double a=(i*360/32.0);
                P p=Ink.Polar(18.1,a),q=Ink.Polar(i%4==0?13.7:16,a);
                d.DrawLine(Square(Carbon,i%4==0?2:1.05),p,q);
            }
            Ink.Shape(d,"M-9,0 L9,0 M0,-9 L0,9",null,Ink.Pen("A4A4A4",1));
            double a0=35+hover*13+busy*18*Math.Sin(t*3)-135*(1-open)+17*Math.Sin(open*Math.PI*3)*(1-open);
            d.PushTransform(new RotateTransform(a0));
            Ink.Shape(d,"M0,-26 L5.1,0 0,26 -5.1,0 Z",Carbon,Ink.Pen(Snow,1.73));
            Ink.Shape(d,"M0,0 L3.15,1 0,19 -3.15,1 Z",Snow,Ink.Pen(Carbon,1.42));
            Ink.Ring(d,Carbon,Ink.Pen(Snow,1.3),4.48);
            Ink.Dot(d,Snow,0,0,1.58);
            d.Pop();
        }
    }
}
