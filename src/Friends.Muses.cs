// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using P=System.Windows.Point;

namespace YiShi {
    internal sealed partial class Friends {
        // Each portrait is an intact transparent painting. Only the setting
        // moves: a moon crossing a dial, a star orbiting, or tumbling petals.
        static readonly BitmapSource[] museImages=new BitmapSource[2];
        static BitmapSource Painting(int kind){
            int slot=kind==Night?1:0;
            if(museImages[slot]!=null)return museImages[slot];
            string name=kind==Night?"YiShi.NightMuse.png":"YiShi.FloraMuse.png";
            using(var stream=ResourceStore.Art(name)){
                if(stream==null)return null; // Standalone legacy viewers use drawn fallback.
                var image=new BitmapImage();
                image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                image.StreamSource=stream;image.EndInit();image.Freeze();
                return museImages[slot]=image;
            }
        }
        static readonly DrawingGroup[] engraved=new DrawingGroup[4];
        bool PortraitMedallion(bool badge){
            bool night=id==Night;
            var source=Painting(id);
            if(source==null)return false;
            int index=(night?1:0)+(badge?2:0);
            if(engraved[index]==null){
                double r=badge?24.2:night?111:96;
                var group=new DrawingGroup{ClipGeometry=new EllipseGeometry(new P(0,0),r,r)};
                RenderOptions.SetBitmapScalingMode(group,BitmapScalingMode.HighQuality);
                Rect target=badge?(night?new Rect(-39,-24,75,75):new Rect(-45,-25,73,73)):
                    (night?new Rect(-113,-103,223,223):new Rect(-97,-90,195,195));
                using(var g=group.Open()){
                    g.DrawEllipse(B(night?"~F8D7DE/857FCB/393975/181434":"~FFF2BC/EFAF76/2E7B72/123C44"),null,new P(),r,r);
                    g.DrawImage(source,target);
                }
                group.Freeze();engraved[index]=group;
            }
            if(badge){
                Dot(0,0,26.3,night?"302A58":"185853");
                d.DrawDrawing(engraved[index]);
                E(0,0,24.7,24.7,null,night?Opal:RoseGold,1.76);
                if(night)Polaris(-17,17,1,.45);
                else Blossom(-16,16,23,.33,1);
                return true;
            }
            double reveal=W(.135,.425);
            if(reveal>.001){
                Alpha(reveal);d.DrawDrawing(engraved[index]);End();
            }
            double radius=night?111:96;
            Track(radius,90,360,Flow(.095,.516),night?RimGold:RoseGold,1.15,Ivory,2.08);
            Track(radius-1.8,90,-360,Flow(.163,.535),"7BFFF8DF",.54);
            if(night)MoonJewel();else PetalWind();
            return true;
        }
        void MoonJewel(){
            double move=Flow(.282,.893);
            if(move<=0)return;
            // The leading star draws a fine second orbit outside the portrait.
            var point=Ink.Polar(113.9,-90+360*move);
            double sparkle=W(.283,.375)*(1-W(.855,.973));
            if(sparkle>.001){
                Alpha(sparkle);
                Track(113.9,-90+360*move,-62,Math.Min(1,move*360/62),RimGold,1.23);
                Polaris(point.X,point.Y,1,.69,move*92);End();
            }
            // The sparks end on the painted sapphire and chains, not the face.
            double glow=W(.38,.771);
            if(glow>.001){
                Alpha(glow);
                Dot(.2,31,19,"~B47BF9FF/604C67FF/00394FF9");
                Polaris(-1,32,1,.25+.43*Breath(p,.52,.864),-16);
                Glint(1,-66,2+5*Breath(p,.46,.643),Ivory,5);
                Glint(-43,-34,1.52+3.35*Breath(p,.52,.732),Ice,21);
                Glint(29,-17,1.96+4.12*Breath(p,.67,.9),Ivory,14);
                End();
            }
            for(int j=0;j<8;j++){
                var a=Ink.Polar(129.4,j*45+22.5);
                Glint(a.X,a.Y,1.85+4*Breath(p,.353+j*.053,.584+j*.053),Ivory);
            }
        }
        void PetalWind(){
            // Loose petals drift around the subject. An edge-on petal
            // presents a thinner outline, changing its own roll in flight.
            for(int i=0;i<12;i++){
                double u=Ramp(p,.18+i*.037,.53+i*.039);
                if(u<=0 || u>=1)continue;
                int side=(i%2==0?-1:1);
                double x=side*(77+(i*23)%26+13*Math.Sin(u*5.2+i));
                double y=-126+242*u+12*u*u;
                double roll=Math.Sin(u*6.283+i*.72);
                double size=.29+.036*(i%5);
                Alpha(Arc(u,0,1));
                At(x,y,side*(u*221+i*43),size*(.4+.6*Math.Abs(roll)),size);
                S(Petal,roll<0?"FFF5E7/F8BCAE/E78974":"FFE4CB/EC8875/BB4F59","FFF9D4",.85);
                L("M0,1 Q-2,-7 -2,-17","99FFF8DF",1.02);
                End(2);
            }
            double bud=Flow(.391,.737);
            if(bud<=0)return;
            for(int side=-1;side<=1;side+=2){
                At(0,0,0,side,1);
                Script("M0,98 Q42,96 70,71 Q83,61 78,54 Q76,51 73,54",bud,RoseGold,1.26,null,Ivory,1.7);
                for(int i=0;i<3;i++){
                    double turn=i*17+12;
                    var q=Ink.Polar(97,90-turn);
                    At(q.X,q.Y,38-turn*1.37,.41);
                    Script(LeafOne,bud,Chalk,1.35,JadeSilk);End();
                    Dot(q.X,q.Y,bud*1.69,Ivory);
                }
                End();
            }
            Blossom(0,96,8,.64,Flow(.458,.835));
            Glint(-3,1,1.5+5*Breath(p,.47,.76),Ivory,7);
            Glint(17,-77,1.2+4*Breath(p,.628,.876),Ivory);
            Glint(-54,-5,1+4*Breath(p,.754,.98),Ivory);
        }
    }
}
