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
        // Nine ranks are written in depth, then lock into an unbroken sun.
        const string EmberGold="FFF4BC/FFBE4D/ED6435/9F2426/E17D39";
        const string RedGold="FFE08A/EF8350/C53329";
        const string Plume="M-6,0 Q-11,-12 0,-37 Q-1,-30 4,-21 Q13,-5 0,3 Q3,-3 -2,-10 Q-6,-7 -6,0Z";
        const string FirePin="M0,-2 Q-11,-8 -7,-21 Q-4,-36 0,-53 Q2,-40 8,-27 Q19,-12 0,-2Z";
        const string Phoenix="M0,1 C-2,-16 -8,-20 -12,-27 Q-12,-25 -11,-21 Q-19,-30 -15,-41 C-9,-31 2,-35 5,-26 L13,-23 5,-20 Q2,-18 1,-15 Q9,-3 7,6 Q3,18 -2,29 Q-1,19 -8,15 C-14,9 -12,3 -10,-3 Q-9,5 0,1Z";
        void Sunfire(){
            Ground(140,"~A13822/531323/321125/130F1F","FF672A",.25);
            double settle=W(.165,.663);
            for(int j=0;j<9;j++){
                double birth=.001+j*.022,push=W(birth,.465+j*.028);
                if(push<=0)continue;
                double radius=147-12.8*j;
                double travel=(1-push)*(41-10*j);
                At(0,travel,0,.78+.22*push,.16+.84*push);
                var s=Flow(birth,birth+.312);
                Track(radius,-90+j*40,360*(j%2==0?1:-1),s,j%2==0?Gilt:"A4FF9968",j%3==0?1.58:.83,"FFAD39",3.55);
                Track(radius-2,-90+j*40,360*(j%2==0?1:-1),s,"96BC3D22",.75);
                End();
            }
            if(p<.14)return;
            At(0,0,25*(1-settle));
            Watch(144,135,5,5.1,Flow(.14,.475),Chalk,"DDF77935");
            for(int j=0;j<9;j++){
                double a=.15+.026*j;
                double z=Flow(a,a+.24),f=W(a+.111,a+.304);
                if(z<=0)continue;
                At(0,0,j*40);
                for(int side=-1;side<=1;side+=2){
                    At(0,0,0,side,1);
                    Script("M0,-163 Q15,-143 35,-132 L45,-126 12,-132 0,-117",z,Gilt,1.4,"922030/361222","FFCC55",2);
                    Script("M0,-134 L14,-143 41,-130 29,-129 20,-125 Q5,-125 0,-109",z,EmberGold,1.21);
                    Script("M9,-120 Q26,-127 38,-123 L29,-113 34,-114 11,-95 14,-104 0,-97",z,"FB9A51",1.17,"AB3229/5D1621");
                    Script("M0,-115 L21,-126 4,-103 0,-85 M4,-99 L28,-113 8,-95",z,"FEE8A2",.83);
                    At(0,0,20);
                    Script("M0,-143 C5,-135 -8,-127 0,-121 L0,-109 M0,-82 L-9,-75 0,-88 8,-98 20,-100",z,Gilt,1.12);
                    End(2);
                }
                if(f>0){
                    Facet(0,-143,10.3*f,"~FFFDE0/FF9349/C52B13/4E0A19");
                    Glint(0,-143,8*f,White);
                    At(0,0,20);Facet(0,-99,6.71*f,EmberGold);
                    Glint(0,-132,5*f,Chalk);End();
                }
                StepLine(Ink.Polar(82,-90),Ink.Polar(82,-10),z,"B0F0B177",.86);
                StepLine(Ink.Polar(82,-90),Ink.Polar(82,-170),z,"A2FFD178",.71);
                End();
            }
            End();
            double focus=W(.484,.77);
            if(focus>0){
                Dot(0,0,67*focus,"~FFF8BA/EC5E36/722327/450C1F");
                Watch(77,108,6,4.5,Flow(.48,.716),Ivory,"C1F98D49");
                Track(70,-90,-360,Flow(.472,.739),Gilt,1.86,"FFD579",4);
                Track(68,-90,360,Flow(.481,.74),Ivory,.72);
                FireBird(Flow(.531,.943));
            }
        }
        void FireBird(double q){
            if(q<=0)return;
            for(int j=-1;j<=1;j+=2){
                At(0,0,0,j,1);
                Script("M4,19 C4,4 25,-3 23,-21 Q32,-13 31,-22 Q46,-28 45,-40 C48,-28 39,-17 30,-14 Q23,9 9,17Z",q,Gilt,1.44,"F9AC42/F56B22/991629","FFFFA6",2.2);
                Script("M5,32 C10,9 34,7 35,-12 Q53,-27 52,-33 Q51,2 22,11 Q35,8 55,-8 Q51,6 43,9 Q20,10 5,32Z",q,Chalk,1.06,EmberGold);
                Script("M1,44 Q11,19 48,16 Q40,26 27,25 Q29,29 39,30 Q7,33 1,53",q,"FFEDA6",1.58);
                Script("M2,42 Q7,31 18,30 M15,-30 L23,-43 M6,37 Q11,29 35,20 M0,58 Q8,46 26,41 Q19,49 13,47",q,LeafGold,.92);
                End();
            }
            Script(Phoenix,H(q,.07,.888),"FFF2C2",1.53,EmberGold,"FFF8CD",3.45);
            if(q>.77){
                double h=H(q,.77,1);
                Dot(0,-26,1.46*h,"74212C");Glint(0,-26,2.4*h,Ivory);
                Facet(0,9,8*h,"~FEFFC3/FFD367/E23D24");
                Glint(0,9,11.5*h,Ivory);
                Glint(0,-51,8*h,Gilt);
            }
        }
        void FireCrest(){
            if(p<.5){
                E(0,2,19,19,"460C1C",EmberGold,1.8);
                At(0,15,14,1.09);
                S(Plume,EmberGold,Chalk,1.38);End();
                Facet(0,11,5.5,"FFF9AA");
                return;
            }
            E(0,0,24,24,"~EB7635/942324/410F20",Gilt,1.5);
            for(int j=0;j<9;j++){
                At(0,0,j*40);Facet(0,-24,3.3,RedGold,Chalk);End();
            }
            At(0,0,0,.39);FireBird(1);End();
        }

    }
}
