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
        // Twelve hand-drawn zodiac marks. This avoids small-size Unicode
        // fallback differences and allows each sign to be written on screen.
        static readonly string[] Zodiac={
            "M0,8 C0,-16 -13,-8 -7,-1 M0,7 C0,-16 13,-8 7,-1",
            "M-8,-8 Q0,2 8,-8 M0,-3 A5.8,5.8 0 1 1 -.1,-3",
            "M-7,-8 Q0,-5 7,-8 M-4,-7 L-4,7 M4,-7 L4,7 M-7,8 Q0,5 7,8",
            "M8,-5 C-1,-10 -12,-4 -7,1 C-3,4 0,-3 -6,-4 M-8,5 C1,10 12,4 7,-1 C3,-4 0,3 6,4",
            "M-5,-1 A3.5,3.5 0 1 0 -1,2 C1,-3 -7,-8 0,-9 Q9,-10 5,0 Q1,11 9,5",
            "M-9,-6 Q-6,-11 -6,-2 L-6,5 Q-6,-11 -2,-6 L-2,5 Q-2,-11 2,-6 L2,0 Q3,-7 7,-3 Q10,4 0,8 M2,-1 Q2,5 8,9",
            "M-9,6 L9,6 M-9,2 L-4,2 A5,5 0 1 1 4,2 L9,2",
            "M-9,-6 Q-6,-11 -6,-2 L-6,5 Q-6,-11 -2,-6 L-2,5 Q-2,-11 2,-6 L2,1 Q2,7 8,5 M6,3 L9,5 6,8",
            "M-7,7 L7,-7 M-1,-7 L7,-7 7,1 M-7,-2 L2,7",
            "M-9,-5 Q-6,-9 -4,-2 L-3,4 Q-2,-9 2,-7 C6,-5 0,9 -3,8 M1,3 C7,-8 12,3 6,5 Q3,7 1,3",
            "M-9,-1 L-4,-5 -2,-1 3,-5 5,-1 9,-5 M-9,6 L-4,2 -2,6 3,2 5,6 9,2",
            "M-6,-8 Q1,0 -6,8 M6,-8 Q-1,0 6,8 M-9,0 L9,0"
        };
        const string BlueBlack="111536",LeafGold="E3BC78",Chalk="FFEDBB";
        const string Card="M0,-66 L33,-66 Q40,-66 40,-59 L40,59 Q40,66 33,66 L-33,66 Q-40,66 -40,59 L-40,-59 Q-40,-66 -33,-66Z";
        const string Cartouche="M0,-61 L29,-61 Q29,-54 35,-54 L35,54 Q29,54 29,61 L-29,61 Q-29,54 -35,54 L-35,-54 Q-28,-54 -29,-61Z";
        const string Needle="M0,-34 L5,-7 18,-18 7,-4 26,0 7,4 18,18 4,7 0,34 -4,7 -18,18 -7,4 -26,0 -7,-4 -18,-18 -4,-7Z";
        void ArcanaArt(){
            Ground(149,"~2E5084/1B315B/111533/191935","7BBFFF",.228);
            double q=Flow(.004,.303);
            Track(149,-90,360,q,Gilt,1.59,"FFE6A2",4.9);
            Track(146,-90,-360,Flow(.019,.315),"B7CA9855",.69);
            Track(138,90,-360,Flow(.071,.347),LeafGold,.86,"A5EBFF");
            Watch(145,144,12,5.45,Flow(.061,.378),Chalk,"C494A5D6");
            Track(113,90,360,Flow(.092,.364),Gilt,1.16,"F8C978");
            Track(111.1,-90,-360,Flow(.112,.372),"769EC6",.52);
            Track(104,-90,360,Flow(.187,.499),"97DEC789",.8);
            // Inner sky. The rotating divider bisects the Ecliptic, then
            // settles before the cards open.
            for(int j=0;j<12;j++){
                double a=30*j;
                double birth=.128+.0175*j;
                At(0,0,a);
                double u=Flow(birth,birth+.128);
                if(u>0){
                    At(0,-125.4,0,1.06);
                    Script(Zodiac[j],u,Chalk,1.85,null,"FFDF87",1.85);End();
                    At(0,0,15);
                    StepLine(new P(0,-116),new P(0,-135),u,"ACBB965F",.59);
                    Facet(0,-125,2.5*H(u,.24,1),"95D9F4");
                    End();
                }
                u=Flow(birth-.057,birth+.125);
                if(u>0){
                    StepLine(new P(0,-106),Ink.Polar(106,30),u,"824D93AF",.87);
                    StepLine(new P(0,-106),Ink.Polar(106,-30),u,"84E3BE85",.71);
                    Facet(0,-106,2.55*H(u,0,1),"B6ECFF");
                    for(int side=-1;side<=1;side+=2){
                        At(0,0,0,side,1);
                        Script("M0,-107 Q8,-109 14,-101 Q24,-91 29,-100 Q23,-98 25,-103 Q15,-96 10,-106",u,"BDD8974D",.73);
                        if(j%3==0)Script("M0,-166 C7,-155 18,-150 33,-146 Q14,-154 8,-145 Q11,-154 0,-158",u,LeafGold,1.1,"343557");
                        End();
                    }
                    if(j%3==0)Facet(0,-153,8.8*H(u,.22,1),"~A9F9FF/3989C4/283573");
                    else Glint(0,-149,6.35*u,Glimmer);
                }
                End();
            }
            var spin=1-W(.05,.567);
            At(0,0,-17*spin);
            for(int j=0;j<8;j++){
                At(0,0,45*j);
                Script("M0,-98 L12,-55 68,-70 36,-20 96,0 45,9",Flow(.18+.012*j,.47+.012*j),"94EBC782",1.19);
                if(p>.34){
                    double k=W(.34,.55);
                    Glint(0,-96,7*k,"FDE9B7");
                    Dot(0,-85,1.44*k,"FCDF9A");
                    Dot(0,-80,1.17*k,"FCDF9A");
                }
                End();
            }
            End();
            for(int i=0;i<32;i++){
                var v=Ink.Polar(68+(i*27)%30,101*i+13);
                double r=W(.28+.007*i,.49+.007*i)*(i%5==0?2.1:1);
                if(r>.03)Glint(v.X,v.Y,1.54*r,"C1D8F7FF",17*i);
            }
            double fan=W(.408,.68);
            if(fan>0)for(int i=-1;i<=1;i+=2){
                At(34*i*fan,7*fan,21.4*i*fan,.88);
                Script(Card,Flow(.342,.535),Gilt,1.96,"17345E/232054/151737","FFDD81",3);
                Script(Cartouche,Flow(.437,.591),LeafGold,.94);
                if(p>.484){
                    double u=W(.484,.666);
                    for(int a=0;a<4;a++){
                        At(0,0,a*180);
                        if(a<2)Script("M-30,-46 L0,-32 30,-46 0,-2 -30,-46 M-31,-49 L0,-18 31,-49",u,"AB9FD5EF",.89);
                        else Glint(22,-47,6*u,Chalk);
                        End();
                    }
                    Track(26,-90,360,u,LeafGold,1.17);
                    At(0,0,0,i,1);
                    Script("M8,-21 C-22,-16 -13,15 8,20 C-28,27 -32,-24 8,-21Z",u,"FBE6B0",1.27,Gilt);
                    Glint(10,0,9*u,"CCECFF");End();
                }
                End();
            }
            if(p>.408){
                At(0,16*(1-W(.408,.783)),0,1.08);
                StarFace(Flow(.407,.644),Flow(.518,.691),Flow(.563,.89),W(.71,.968),false);
                End();
            }
            double star=W(.691,.96);
            if(star>0)for(int i=-1;i<=1;i+=2){
                At(0,0,i>0?0:180);
                Script("M-37,-85 Q-13,-79 0,-94 Q15,-80 37,-85 M-28,-83 Q0,-70 28,-83",star,LeafGold,1.3);
                Facet(0,-91,4.4*star,"79BEE2");End();
            }
        }
        const string StarLake="M-30,17 L-23,14 -18,10 -15,12 -7,6 5,13 14,10 21,15 30,11 30,43 -30,43Z";
        void StarFace(double shape,double trim,double land,double star,bool small){
            Script(Card,shape,Gilt,small?4:2.26,"172244/162656/342558","FFF8CF",3.6);
            Script(Cartouche,trim,Chalk,small?1.9:.87);
            if(land>0 && !small){
                Script("M-9,-51 l3,5 m-3,0 l3,-5 M-3,-51 l2,5 2,-5 M4,-51 v5 M8,-51 v5",land,Chalk,1.2);
                Script("M-31,44 V-23 A31,19 0 0 1 31,-23 V44Z",land,LeafGold,1.15,"282659/4474AA/FFBE8A");
                Script(StarLake,land,"E8BB93",.6,"463C6E/233A69");
                Script("M-30,23 Q-8,22 1,24 L30,21 30,42 -30,42Z",land,"6DABB5",.6,"479BA7/264D74");
                Script("M-30,15 Q-23,15 -16,23 Q-9,27 -17,30 L-30,34Z M30,18 L13,25 Q27,25 12,32 L30,35Z",land,"9BCBB6",.68,"153153");
                Script("M-2,24 L5,24 M-7,26 L2,26 M-4,29 L9,29 M-12,32 L3,32 M-9,35 L16,35 M-19,39 L8,39",land,"F7EBBA",1.13);
                Script("M-22,52 Q-11,56 -5,53 M5,53 Q11,56 22,52",land,Gilt,1);
                Glint(0,53,5*land,Chalk);
                for(int j=0;j<7;j++){
                    var z=Ink.Polar(25,51.4*j-90);
                    Glint(z.X,-8+z.Y*.85,land*2.9,Ivory);
                }
            }
            if(star<=0)return;
            At(0,small?0:-10,0,star*(small?1.15:.74));
            Dot(0,0,31,"~FFFFEFA6/65FFE597/00ECBE73");
            S(Needle,Gilt,Chalk,small?2:.89);
            S("M0,-30 V30 L-4,6 -22,0 -4,-6Z",Ivory);
            Facet(0,0,5,"25769D",Ivory);End();
        }
        void StarCard(){
            if(p<.5){
                At(0,0,-14,.364);Script(Card,1,Gilt,5.4,BlueBlack);
                Script(Cartouche,1,LeafGold,2);
                E(0,0,28,41,null,LeafGold,2);
                S("M5,-22 C-14,-18 -11,16 9,16 C-17,32 -37,-18 5,-22Z","FFDA91",Ivory,1.4);
                Glint(11,-5,12,Ivory);
                for(int j=-1;j<=1;j+=2)Facet(0,44*j,5,"6FFAFF");
                End();return;
            }
            for(int j=-1;j<=1;j+=2){
                At(10*j,1,23*j,.315);
                S(Card,"464781/304176",Gilt,5);
                S(Cartouche,null,"FEE098",1.7);End();
            }
            At(0,-1,0,.359);StarFace(1,1,1,1,true);End();
        }

    }
}
