// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
using V=System.Windows.Vector;
namespace YiShi {
    internal sealed partial class Friends {
        const string JadeSilk="B9E1A0/68B297/153953";
        const string RoseGold="FFF7CD/F0C995/ED9091/FFD7A3";
        const string Iris="FFFAD8/FBD5BD/E38782/B44961";
        const string LeafOne="M0,0 C-3,-10 -16,-13 -23,-30 C-4,-26 0,-21 0,0Z";
        const string Petal="M0,3 C-6,-1 -14,-13 -9,-19 Q-6,-25 0,-22 Q11,-26 11,-15 Q8,-3 0,3Z";
        const string Draped="M-32,-28 C-33,-80 38,-77 51,-35 Q60,-17 51,-1 C47,9 54,15 65,10 Q59,22 50,21 C66,27 78,12 75,1 Q95,42 38,53 Q43,57 62,52 Q39,82 2,77 L-40,66 Q-12,54 -17,30Z";
        const string Forehead="M-39,-23 C-38,-39 -30,-43 -16,-48 Q9,-45 16,-30 L31,-2 Q37,15 20,24 Q10,35 34,41 Q3,76 -52,59 C-49,45 -16,43 -16,33 Q-15,26 -20,24 L-32,24 Q-41,22 -39,15 L-43,13 Q-44,11 -41,9 Q-45,9 -44,5 L-43,3 Q-50,2 -51,-1 L-42,-13 Q-41,-20 -39,-23Z";
        const string Fringe="M-46,-22 C-44,-42 -29,-58 -6,-55 C25,-54 39,-34 32,-11 Q24,9 43,13 Q28,23 12,3 Q14,18 32,25 C20,28 20,31 21,35 Q-3,32 3,-12 C0,-8 -3,-4 -11,-3 Q0,-19 -10,-29 Q-30,-13 -49,-15 L-28,-26 Q-39,-21 -46,-22Z";
        void Blossom(double x,double y,double a,double r,double u,bool bud=false){
            if(u<=.001 || r<.01)return;
            At(x,y,a,r*(.4+.6*u));
            if(u<1)Alpha(u);
            double v=H(u,.07,.88);
            for(int i=0;i<5;i++){
                At(0,0,72*i,.85+.15*v,.55+.45*v);
                S(Petal,bud?JadeSilk:Iris,Ivory,1.04);
                L("M0,-1 Q-6,-8 -4,-16 M0,-1 Q1,-9 5,-13",bud?"ADFFD980":"B5AD4854",.75);End();
            }
            if(!bud)for(int j=0;j<5;j++){
                At(0,0,72*j+36,.55);
                S(Petal,"FFFDED/FDD5B4/E56F77","FFF1BD",1.01);End();
            }
            Dot(0,0,4.84,Gilt);
            for(int i=0;i<5;i++){
                At(0,0,i*72);Dot(0,-6,1.85,Chalk);End();
            }
            if(u<1)End();End();
        }
        void FloraArt(){
            Ground(142,"~4A886F/16474E/092937/092330","FFB799",.29);
            Track(141.4,90,360,Flow(.018,.35),RoseGold,1.49,"FFE2B1",4.49);
            Track(138.8,90,-360,Flow(.022,.34),"91E2E5AF",.87);
            Track(97,-90,360,Flow(.173,.55),Gilt,1.17);
            Track(93,-90,-360,Flow(.211,.57),"85CEE5BD",.74);
            for(int j=0;j<10;j++){
                double b=.043+.025*j,u=Flow(b,b+.229);
                if(u<=0)continue;
                At(0,0,36*j);
                for(int side=-1;side<=1;side+=2){
                    At(0,0,0,side,1);
                    Script("M0,-151 Q54,-141 33,-109 C20,-89 -3,-111 16,-120 C30,-127 30,-113 21,-112 M0,-102 Q7,-116 1,-133 Q16,-143 36,-140",u,RoseGold,1.35,null,"FFE9AD",1.9);
                    Script("M0,-154 C4,-138 33,-149 39,-110 Q36,-135 17,-125 Q9,-117 0,-120",u,"E3E7A7",.77);
                    Script("M0,-110 Q12,-85 30,-95 Q18,-90 12,-100 Q12,-90 25,-87",u,JadeSilk,1.29);
                    At(12,-133,12,.66);
                    Script(LeafOne,u,Chalk,1.24,JadeSilk);End();
                    At(13,-122,99,.46);
                    Script(LeafOne,u,Chalk,1.26,JadeSilk);End();
                    Facet(22,-115,2.83*H(u,.31,1),Iris);
                    End();
                }
                var bloom=W(b+.187,b+.415);
                Blossom(0,-126,27*j,j%5==0?1.08:j%2==0?.73:.67,bloom);
                if(bloom>0){
                    At(0,0,18);
                    Script("M0,-164 Q7,-149 0,-141 Q-7,-149 0,-164Z",bloom,Gilt,.96,JadeSilk);
                    Facet(0,-136,bloom*3.85,Iris);Glint(0,-99,6.65*bloom,Chalk);End();
                }
                End();
            }
            if(PortraitMedallion(false) || p<=.31)return;
            At(3,2);
            double t=Flow(.31,.639),f=Flow(.447,.749),h=Flow(.498,.755),a=W(.641,.91);
            Script(Draped,t,Gilt,1.75,"1D4E53/174552/132D41","FFD49D",3.31);
            Script(Forehead,f,Chalk,1.32,"FFF4D0/F8CEAC/C47B78","FFE1AC",2.98);
            Script(Fringe,h,Gilt,1.46,"2D6E69/0F3B45/15273C","FFDABD");
            Script("M-41,-37 Q-23,-67 8,-57 M-27,-24 Q9,-51 -2,-16 M8,-40 C17,-21 3,-5 23,8 M38,-22 Q28,24 58,15 M38,-40 C58,-2 22,24 63,26 Q72,26 78,17 M35,30 Q53,39 77,23 C67,46 41,41 32,47 M28,55 Q33,65 50,59",Flow(.57,.849),RoseGold,.94);
            if(a<=0){End();return;}
            Alpha(a);
            S("M-36,-14 Q-30,-20 -18,-17 Q-29,-17 -36,-14Z","704440");
            S("M-36,-10 Q-33,-4 -23,-9 L-20,-12 Q-31,-7 -36,-10Z","392333","462638",.8);
            S("M-44,9 Q-36,11 -32,8 Q-37,14 -43,11Z","C74758");
            E(-25,1,11,5.73,"~A2E57765/00E97277");
            L("M-16,23 Q-9,23 -6,18 M-15,35 Q-3,45 12,40","BB79375B",.91);
            L("M-18,38 Q1,58 24,36",Chalk,1.47);
            Facet(1,47,4.96,"~FFFAAF/D77554");
            L("M-13,-64 Q-6,-91 -27,-83 Q-34,-80 -26,-76 M-18,-57 Q-25,-80 -43,-70 Q-55,-66 -43,-63",RoseGold,1.01);
            for(int i=0;i<3;i++){
                At(1,-54,45*i,.92);S(LeafOne,JadeSilk,Gilt,1.45);End();
            }
            Blossom(-21,-53,12,.59,1);
            Blossom(7,-51,23,1.06,1);
            Blossom(28,-33,65,.51,1);
            Blossom(15,-16,62,.49,1,true);
            L("M15,-10 L15,6",Chalk,1.36);Facet(15,11,6.13,Iris);
            S("M-57,55 Q-19,45 0,65 Q21,51 49,60 Q1,99 -57,55Z","3F8D75/0B3343",Gilt,1.25);
            L("M-57,55 Q-35,56 -6,77 M-26,72 Q3,56 45,59",Gilt,1);
            Blossom(3,69,0,.65,1);
            for(int j=0;j<7;j++){
                var v=Ink.Polar(78,141+j*11);
                Glint(v.X,v.Y,3.2+(j*5)%4,Chalk);
            }
            End(2);
        }
        void RoseCameo(){
            if(p>=.5 && PortraitMedallion(true))return;
            if(p<.5){
                E(0,0,24,24,"~307879/0F394C",RoseGold,2.1);
                At(1,18);S(LeafOne,JadeSilk,Chalk,1.8);End();
                At(0,17,0,-1,1);S(LeafOne,JadeSilk,Chalk,1.8);End();
                At(0,14,0,.83,1.21);S(Petal,Iris,Chalk,1.3);End();
                Glint(0,-17,5,Chalk);return;
            }
            for(int i=-1;i<=1;i+=2){At(0,18,0,.88*i,.66);S(LeafOne,JadeSilk,Chalk,2);End();}
            Blossom(0,-1,10,1.12,1);Facet(0,0,4,"FFFAAD");
        }

    }
}
