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
        static readonly string[] seals={"D5612A","E37871","C94B31","428578","D67760","497965","726BBA","B85E2D","739044","BB412D"};
        static readonly double[] span={242,243,249,253,241,260,242,240,247};
        const string Choc="552F26";
        internal static void Warm(int k){
            if(k<0 || k>=Styles.Length)return;
#if !ART_ONLY
            if(!ResourceStore.OwnsStyle(Styles[k]))return;
#endif
            if(Sigil(k)){WarmSign(k);return;}
            WarmMotion(k,false,false);
            if(Local(k))return;
            if(k==Noel){bool ready=HolidayCue.LocalSong;Portraits.Prime(9,true);return;}
            Portraits.Prime(k,true);
        }
        void CelScene(bool demo,bool slow){
            Ink.Ring(d,B("1B4F2B23"),null,155);
            Ink.Ring(d,B("FFFDF3"),Pen("F5FFFBEC",1.2),153);
            Ink.Ring(d,B(Portraits.Wash[id]),Pen("76"+seals[id],1),148.8);
            double q=H(p,.01,.66);
            for(int j=0;j<4;j++){
                if(q>.0001)Ink.Arc(d,Pen("B4"+seals[id],1.63),143.2,j*90-86,82*q);
                At(0,0,90*j);Dot(0,-143,2.32,seals[id]);End();
            }
            if(!PlayStrip(demo,slow))Portraits.Draw(d,id,0,0,span[id],1);
        }
        void PetIcon(){
            if(p>=.50){
                Dot(0,0,26.4,"FFFCED");
                E(0,0,25.3,25.3,Portraits.Wash[id],"C5"+seals[id],1.1);
                Portraits.Draw(d,id,0,0,span[id]*.218,0);
                return;
            }
            switch(id){
            case 0:
                At(0,0,-14);
                S("M-25,0 Q-19,-18 2,-14 Q12,-12 16,-6 Q27,-16 25,-11 L22,-1 Q28,14 24,12 L14,7 Q4,20 -14,12 Q-25,9 -25,0Z","F4AA43",Choc,2.65);
                S("M-23,3 Q-7,14 16,4 Q9,13 -4,13 Q-19,13 -23,3Z","E58336");
                L("M-9,-10 Q-3,-1 -9,10 M0,-7 Q6,-4 0,-1 Q6,2 0,6 M7,-6 Q13,-3 7,0 Q13,3 6,6","A5482C",1.95);
                L("M-19,-4 Q-16,-9 -12,-8","FFF0A6",2.3);Dot(-15,0,2.48,Choc);End();break;
            case 1:
                At(0,0,8);
                for(int a=0;a<5;a++){
                    At(0,0,72*a);S("M-7,-4 Q-17,-22 -1,-24 Q14,-24 7,-5Z","FFCD56",Choc,2.4);End();
                }
                E(0,0,9,9,"FFFAE0",Choc,2);
                S("M0,5 C-15,-4 -1,-8 0,-3 C6,-9 11,-2 0,5Z","EB6853");End();break;
            case 2:
                S("M-1,-11 C-16,-23 -28,-7 -20,11 Q-14,25 0,20 Q14,25 20,10 C29,-8 13,-23 -1,-11Z","F7503D",Choc,2.5);
                S("M-19,5 Q3,28 21,-1 Q17,20 5,19 L-1,18 Q-15,23 -19,5Z","D2372E");
                L("M-1,-10 Q0,-19 -7,-25",Choc,3.3);S("M-3,-17 Q1,-29 17,-24 Q14,-13 -3,-17Z","86AC54",Choc,2.28);
                L("M-16,0 Q-15,-7 -10,-7","FFFACD",4.4);break;
            case 3:
                E(0,-2,18,18,"FFD067",Choc,2.62);
                L("M-11,-6 Q-9,-14 1,-14","FFFCEE",4.3);
                S("M-25,13 Q-22,3 -10,10 Q-16,8 -9,4 Q-1,14 13,6 Q22,-1 26,-13 Q32,16 5,18 C10,19 10,24 16,24 Q-7,27 -12,16 Q-20,12 -25,13Z","6DBE9B","255748",2.4);
                L("M-3,15 Q9,16 17,8","DBF4BB",2.6);break;
            case 4:
                L("M-25,-16 C-1,-1 4,-2 24,-21","652D21",5.12);
                L("M-25,-16 C-1,-1 4,-2 24,-21","D9593E",2.37);
                E(0,5,17.8,17.8,"FFBB49",Choc,2.5);
                L("M-16,2 Q-4,-4 16,2 M0,9 L0,22",Choc,2.54);Dot(0,10,4,Choc);Dot(-8,-4,2.7,"FFEABB");
                StarFlower(12,-12,0,.61,"FFCCC3","F7776F","773533");break;
            case 5:
                S("M-3,-27 C-36,-19 -27,27 1,25 Q18,26 26,8 C-3,27 -24,-7 -3,-27Z","FFD76D",Choc,2.35);
                StarFlower(7,-4,0,.68,"FFE16E","F3AB32","975222");break;
            case 6:
                E(0,0,24.5,24.5,"F1EFFF","524370",2.15);
                S("M0,-21 C-4,-10 -16,-4 -14,7 C-11,24 15,23 15,5 Q15,-5 0,-21Z","8ECAFD","56427C",2.54);
                L("M-7,1 L-4,-6","FFFFFF",3.24);Star5(13,7,.58,15);break;
            case 7:
                L("M-3,-2 Q0,-23 16,-23",Choc,3.5);
                S("M9,-19 Q-5,-30 -16,-24 Q-2,-11 9,-19Z","76974A",Choc,1.9);
                E(-3,6,17,16,"F04B3D",Choc,2.6);L("M-14,3 Q-12,-3 -9,-2",Cream,3.7);break;
            case 8:
                At(0,-1,-23);
                L("M-4,23 L-4,5",Choc,3.22);
                E(-6,9,12,12,"8AB569",Choc,2.32);E(-4,-3,12,12,"FFFAE7",Choc,2.32);
                E(-2,-15,12,12,"FFABA4",Choc,2.32);
                S("M7,4 Q5,-4 22,-6 Q21,8 7,4Z","77A944",Choc,2);End();break;
            }
        }
    }
}
