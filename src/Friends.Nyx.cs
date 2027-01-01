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
        // Nyx. Eight lunar stations around an enamel bezel. A tilted moon
        // lights a three-quarter portrait. The veil and the wing coverts
        // travel on separate arcs as the star is drawn above her hand.
        const string Opal="FFFFFA/C9F7FF/B2B5FF/D6BBF0/FFF7F5";
        const string RimGold="FFFAD6/FDD295/C89A67/FBE5AD";
        const string Deep="090F2F",Ice="DEF6FF",Cobalt="385E9A";
        const string NightSilk="152D60/231E52/342C78/141341/09122E";
        const string NightSkin="FFF8E6/F8D6CF/E3BCCF/BD97C1";
        const string MoonArc="M65,-44 C61,42 -38,72 -74,-8 C-64,82 69,72 65,-44Z";
        
        const string SmallMoon="M-6,-8 C-11,1 -5,11 5,8 C13,6 12,-5 6,-9 C10,-4 8,5 1,5 C-5,5 -8,0 -6,-8Z";
        const string NorthernStar="M0,-18 L2.33,-4.6 Q5,-1.3 13,0 Q4,1.2 2.1,5 L0,18 -2.2,4.4 Q-4.8,1.3 -13,0 Q-4.2,-1.7 -2.1,-5Z";
        void Polaris(double x,double y,double q,double k,double turn=0){
            if(q<.0001)return;
            At(x,y,turn,k*H(q,0,1));
            Dot(0,0,27,"~FFFFFFFF/998ACBFF/305DAAFF/0096BAFE");
            At(0,0,45,.66);S(NorthernStar,"BC9EDAFF",Ice,.74);End();
            S(NorthernStar,RimGold,White,.74);
            Glint(0,0,12.25,Ivory);Dot(0,0,1.7,White);End();
        }
        void SkyDial(){
            // Let moonlight run along the leading arc before the dark sky
            // settles onto the page. The centre never grows as a black disc.
            double wash=W(.008,.235);
            if(wash>.001){
                Alpha(wash);
                Dot(0,0,167,"~007FAAFF/127FAAFF/357FAAFF/007FAAFF");
                Dot(0,0,144,"~59438D/343576/14224F/080B29/0C1336");
                End();
            }
            Track(144,-109,360,Flow(.002,.33),Silver,1.65,"CDEEFF",4.12);
            Track(141,87,-360,Flow(.029,.373),"B298A2E1",.72,"A2A2FF");
            Track(117,-90,360,Flow(.06,.349),RimGold,1.23,"FFE8CA");
            Track(115,-90,-360,Flow(.084,.37),"8884C6EF",.59);
            Watch(139,180,5,3.9,Flow(.06,.405),Ice,"986BA0CD");
            for(int j=0;j<24;j++){
                var u=Flow(.026+j*.009,.224+j*.009);
                if(u<.001)continue;
                At(0,0,15*j);
                Script("M0,-124 L32,-118 M0,-131 Q15,-113 34,-126",u,"777D9BDC",.81);
                if(j%3==0){
                    for(int side=-1;side<=1;side+=2){
                        At(0,0,0,side,1);
                        Script("M0,-161 C7,-147 16,-140 33,-139 Q12,-141 10,-127 Q3,-142 0,-142",u,Silver,1.16,"282955/28224F");
                        Script("M0,-110 Q3,-126 15,-131 Q23,-135 22,-128 Q21,-124 18,-127 M0,-113 L6,-124 Q9,-131 15,-136",u,"C3EBD8BB",.83);
                        End();
                    }
                    Facet(0,-141,9.51*u,"~B6FCFF/679AED/2E367E",Ice);
                    Polaris(0,-141,W(.251,.573),.44);
                    Dot(0,-126,1.84*u,Ivory);
                }else{
                    At(0,-129,j%3==1?-90:90,.646);
                    Script(SmallMoon,u,Ice,1.26,Opal);End();
                    Glint(0,-144,4.12*u,Ice);
                }
                End();
            }
            for(int i=0;i<83;i++){
                var v=Ink.Polar(53+(i*47)%59,i*137.5077);
                var r=W(.119+.004*i,.208+.004*i)*(i%6==0?3.2:i%3==0?1.38:.72);
                if(r>.04)Glint(v.X,v.Y,r,i%5==0?"F3E5FF":"C6B0D9FF",i%2==0?0:45);
            }
            double moon=W(.014,.348);
            if(moon<=0)return;
            At(-4,-22+16*(1-moon),160-22*(1-moon),1.03);
            Dot(0,0,76*moon,"~7CF4E8FB/52B9E7FF/00C6A9FC");
            Track(63,90,360,Flow(.277,.53),"8EC6D5FF",.84);
            Script(MoonArc,Flow(.014,.317),Ice,1.05,"8AC5F4/F6E0F7/FFFAE4/79ACE4","D6F2FF",3.51);
            Script("M-72,4 C-54,76 56,74 64,-25",Flow(.16,.447),"D28085CE",.9);
            End();
        }
        // Each primary feather has a curved spine and a separated, split
        // trailing tip. The wingtips travel outward before the down opens.
        const string Primary="M0,0 Q14,-24 48,-36 C64,-41 81,-45 94,-62 Q89,-46 77,-39 L86,-42 Q74,-29 60,-24 L64,-24 Q50,-14 26,-10 Q7,-7 0,0Z";
        const string Shaft="M3,-2 Q20,-20 53,-28 Q80,-39 89,-55 M34,-21 Q49,-24 58,-33 M53,-27 Q60,-26 69,-33";
        void LunarWing(int side,double q){
            if(q<=.0001)return;
            At(0,0,0,side,1);
            At(16,19,12*(1-q));
            for(int j=6;j>=0;j--){
                var t=H(q,.043*(6-j),1);
                if(t<=0)continue;
                At(0,0,-18+j*7.74,.91+.02*Math.Min(j,6-j),1-.052*j);
                Script(Primary,t,"B7C9F4",1.01,j%2==0?"404887/142357/233471/788CD1":"474B9A/273872/142851","C9F8FF",1.4);
                Script(Shaft,H(t,.4,1),"BC6F92C6",.86);End();
            }
            for(int j=0;j<5;j++){
                var t=H(q,.15+.055*j,1);
                if(t<.001)continue;
                At(2,0,-19+j*11,.62+.014*j,.8);
                Script(Primary,t,Silver,1.48,"28306A/5362A7/1D2962");
                Script("M6,-4 Q47,-29 62,-32",t,"7DC7F7",1.25);
                At(62,-32,52);Facet(0,0,3*t,"83BFFF",Ice);End(2);
            }
            End(2);
        }
        const string SeaHair="M-21,-62 Q-9,-80 16,-68 C38,-60 35,-41 48,-33 C67,-24 65,-47 57,-46 C84,-45 72,-13 51,-22 Q62,-12 75,-14 Q91,-1 61,6 Q111,16 102,-16 C126,17 84,26 75,22 Q104,28 102,47 Q88,34 62,53 Q85,62 91,41 Q93,80 48,65 Q22,45 -10,62 C-16,76 -75,73 -67,39 Q-62,55 -47,41 C-75,47 -83,16 -75,10 Q-78,26 -57,19 C-70,-6 -37,1 -38,-39 Q-38,-52 -21,-62Z";
        const string Waves="M6,-65 C45,-56 25,-28 58,-24 C68,-22 75,-32 67,-39 M21,-56 C43,-33 26,-21 54,-8 Q77,5 84,-3 M28,-28 C42,19 81,-16 70,-7 Q62,-2 53,-4 M41,-5 Q45,10 71,12 Q93,15 102,2 M42,19 C76,41 91,17 98,36 M46,28 C60,29 74,45 58,55 M-20,-60 C-46,-44 -23,-25 -49,-9 Q-60,-1 -49,10 M-29,-23 Q-27,-10 -44,9 Q-54,27 -68,25 M-17,-12 C-46,-3 -17,25 -56,35 M-33,19 Q-39,48 -59,55";
        const string Neck="M-11,-25 C-10,-13 -9,-6 -21,-3 Q-33,-2 -37,7 C-39,17 -45,24 -55,28 L-48,41 Q-22,31 -19,23 L21,29 Q38,38 54,32 L47,17 Q38,16 33,5 Q31,-5 17,-6 Q7,-8 10,-32Z";
        const string StarHand="M-31,4 C-40,6 -43,24 -55,27 Q-64,19 -71,-2 L-70,-10 Q-67,-15 -68,-22 Q-74,-20 -75,-14 Q-79,-9 -82,-15 L-88,-24 Q-92,-30 -93,-26 L-90,-17 Q-96,-21 -98,-25 Q-102,-28 -100,-22 L-92,-11 -82,-4 Q-79,8 -76,22 C-69,51 -58,49 -48,44 Q-37,39 -28,24";
        const string Cup="M-69,-18 Q-73,-12 -78,-12 Q-81,-9 -79,-7 M-90,-17 Q-87,-12 -82,-11 M-97,-22 Q-91,-14 -84,-10 M-77,0 Q-78,4 -74,10";
        const string Veil="M-87,-2 Q-79,8 -73,8 C-68,32 -46,25 -34,4 Q-28,-8 -15,2 Q-11,12 -1,13 C13,11 12,-3 26,-1 Q42,23 63,27 Q76,25 86,17 Q85,51 62,54 Q83,62 92,45 Q86,68 53,73 C53,84 79,76 84,67 Q81,89 48,90 Q25,87 -1,105 Q-8,91 -55,88 C-66,88 -84,77 -83,61 Q-74,76 -58,69 C-76,65 -94,32 -87,-2Z";
        const string Folds="M-85,9 Q-68,79 -16,30 M-83,28 Q-67,65 -45,57 Q-27,52 -14,33 M-74,55 Q-49,80 -29,71 Q-19,64 -10,58 M-50,87 C-29,87 -14,74 -10,57 M-81,67 Q-65,90 -37,80 M27,9 C35,55 74,52 82,28 M15,16 C47,69 76,42 85,22 M9,35 Q46,91 82,59 Q60,85 12,62 M10,54 Q18,82 56,85 Q25,83 13,71 M52,88 Q67,88 76,78 M-6,19 Q-7,61 -1,99 M2,24 Q3,62 13,93";
        const string GoldYoke="M-34,4 Q-21,3 -17,13 Q-9,26 -1,25 Q22,15 29,0 Q19,19 22,42 Q8,52 0,70 Q-4,53 -21,43 Q-16,17 -34,4Z";
        const string Sleeve="M21,21 Q45,45 81,19 L86,14 Q89,40 72,51 C48,73 17,56 16,53 C44,52 60,35 21,21Z";
        const string Touch="M63,25 Q55,17 37,17 L18,17 Q13,14 10,12 Q5,8 -2,7 Q-5,7 0,10 L5,13 C1,13 -3,11 -7,11 Q-13,11 -8,13 L-1,16 Q-6,15 -9,15 Q-11,16 -8,18 L-1,21 Q1,24 12,21 C20,21 34,31 45,35 Q53,40 61,34 L67,31Z";
        void Drape(double q){
            if(q<.0001)return;
            Script(Neck,q,"F1D5EF",1.29,NightSkin);
            Script(StarHand,q,"FCE5F6",1.03,NightSkin,"F2D2D9",1.53);
            Script(Cup,H(q,.62,.967),"A856679A",.78);
            Script("M-78,3 Q-77,7 -70,3 M-78,1 Q-73,5 -71,2 M-77,8 Q-74,12 -69,9",H(q,.6,.93),RimGold,1.35);
            Script(Veil,H(q,.03,.876),Opal,1.26,NightSilk,"D6C2FF",2.18);
            Script(Folds,H(q,.35,.988),"A98DA3DB",1);
            Script(GoldYoke,H(q,.344,.94),RimGold,.99,"272350/32448B/1C3565/101235");
            Script("M-32,3 Q-19,14 -15,27 Q-9,43 0,51 Q10,36 16,26 Q20,8 29,1 M-36,9 Q-14,23 -26,51 M25,4 Q46,47 17,57 M-32,0 Q-14,29 -2,34 L26,8",H(q,.4,.982),RimGold,1.16);
            Script(Touch,H(q,.294,.936),"FDF3DA",.76,NightSkin);
            Script("M0,15 Q7,18 10,16 M-2,18 Q4,21 10,18 M5,12 Q12,17 16,17 M45,19 Q39,27 40,33",H(q,.62,.98),"C6806591",.75);
            Script("M37,17 Q34,24 40,33 Q36,28 34,28 Q29,23 32,17Z",H(q,.572,.95),RimGold,.95,"313165/9A7FCA");
            Script("M36,17 Q30,22 38,31 M43,16 Q39,19 39,22",H(q,.59,.95),RimGold,.73);
            Script(Sleeve,H(q,.338,.922),Opal,1.21,"6A7399DC/C534316D/DC2F1E53");
            Script("M25,24 Q76,44 84,18 Q81,60 44,58 M84,21 Q86,43 45,49",H(q,.567,1),Silver,.84);
            if(q>.68){
                double t=H(q,.68,1);
                Facet(-.8,41,t*9.3,"*A7FFFF/598CDF/432B8A/251D62",Chalk);
                Polaris(-.8,41,t,.53);
                for(int j=-1;j<=1;j+=2){
                    At(0,0,0,j,1);
                    Script("M0,55 Q37,93 75,73 M1,63 Q21,93 51,87",t,"D3EBBE90",.79);
                    for(int a=0;a<7;a++){
                        double x=7+a*9,y=55+(.98*x-.008*x*x);
                        Dot(x,y,(a%2==0?1.14:1.78)*t,"FFDEAA");
                    }
                    End();
                }
            }
        }
        const string Cheek="M-29,-28 Q-25,-43 -3,-43 C15,-43 27,-24 20,-7 C26,-18 33,-11 25,-2 Q23,1 17,1 Q7,16 -11,21 Q-15,21 -18,17 L-28,4 Q-34,-3 -29,-28Z";
        const string Bangs="M-30,-9 C-35,9 -25,14 -41,23 C-35,16 -45,7 -39,-7 C-33,-20 -38,-41 -10,-46 Q18,-56 32,-26 C37,-17 31,-3 46,-4 Q35,2 27,-7 Q24,-15 19,-7 Q14,-2 14,5 Q7,-12 -5,-19 Q-11,-21 -16,-28 Q-18,-16 -30,-9Z";
        const string Braid="M14,-9 Q17,-17 9,-19 Q37,-21 32,9 C29,18 44,21 51,15 C50,22 39,25 33,23 Q43,35 60,27 Q56,48 38,42 C43,56 68,59 73,43 Q78,61 59,65 Q45,66 39,57 C44,65 36,75 28,73 Q35,69 29,56 C20,44 45,38 21,25 C13,21 6,17 14,-9Z";
        void Muse(double t){
            if(t<=0)return;
            At(-3,-39,-8);
            if(t>.5){
                Alpha(H(t,.55,.97));
                S("M-10,16 Q4,26 11,16 L9,24 L-8,34Z","89754679/008F4D85");
                End();
            }
            Script(Cheek,t,"FFE5EA",1,"FFF9DE/FBD3C4/E6A9BC/B284AB","FFE2D3");
            Script(Bangs,H(t,.064,.929),Opal,1.12,"526DA9/2D3165/1F153F/171238","9FDBFF");
            Script(Braid,H(t,.149,.935),Silver,1.16,"304F86/2B2866/15183D/32245E");
            Script("M-35,6 C-42,-8 -24,-10 -27,-30 M-38,11 C-37,-11 -16,-12 -17,-36 M-10,-36 Q-9,-21 3,-18 M-2,-39 Q29,-32 26,-15 M5,-35 C46,-20 10,-6 27,10 Q29,21 38,20 M16,-11 C22,-5 5,21 33,26 Q42,31 55,31 M24,-7 C15,14 26,19 43,29 Q49,33 54,32 M20,5 C10,28 38,26 35,43 Q34,65 54,60 M53,64 Q84,54 57,45 M36,37 C30,49 32,57 38,61",H(t,.31,1),"B7ABA4EB",.87);
            if(t>.627){
                double r=H(t,.627,.94);Alpha(r);
                E(-22,1,6.1,3.57,"~AFE88890/00F5B5BC");
                E(3,2,9.7,5.1,"~A4E6838E/00F7A6AF");
                S("M-26,-10 Q-23,-14 -17,-10 Q-20,-11 -26,-10Z M-8,-11 Q-2,-17 6,-13 Q-2,-14 -8,-11Z","653952");
                S("M-26,-8 Q-21,-3 -17,-6 Q-21,-1 -25,-5 L-28,-8 -25,-7Z M-9,-6 Q-2,-2 7,-10 L4,-6 9,-8 Q6,-5 3,-5 Q-4,0 -9,-6Z","351C3B","351C3B",.48);
                L("M2,-5 L5,-4 M-20,-5 L-25,-4","613756",.59);
                S("M-12,-6 Q-13,-1 -16,1 Q-15,3 -12,3 L-15,2Z","BB6E7E");
                S("M-17,8 Q-15,6 -13,7 Q-11,6 -7,7 Q-11,10 -17,8Z","A74662");
                L("M-14,9 Q-12,10 -10,9","FFF8E6",.82);
                L("M-24,-17 L-14,-12 -4,-18 M-14,-12 L-14,-8",Gilt,.82);
                Dot(-14,-12,1.32,Ivory);
                L("M19,-8 L22,13 M18,-5 Q24,2 27,-11",Chalk,1.13);
                E(20,-6,2.9,2.9,Gilt,Chalk,.9);
                Facet(22,13,5.89,"*FEFEFF/87BFFC/30367F");
                Dot(22,22,1.57,White);
                End();
            }
            End();
        }
        void Diadem(double q){
            if(q<=.0001)return;
            At(-7,-67,-7);
            for(int k=-1;k<=1;k+=2){
                At(0,0,0,k,1);
                Script("M0,12 Q15,-2 32,0 Q18,-8 11,-18 Q12,-11 5,-9 L0,-23",q,RimGold,1.2,"252D73/425998/22224A","FFE4A6",1.6);
                Script("M0,7 Q13,-1 28,-3 Q36,-3 40,8 Q28,0 23,7 Q16,13 10,4 M5,3 L10,-12",q,RimGold,.91);
                Facet(13,-3,3*H(q,.26,.92),"*E3F5FF/A49DFF/0A3172");
                Dot(19,-1,1.17*q,Ivory);End();
            }
            Facet(0,-1,7.84*q,"*FBFDFF/89C7FD/633FB7/14113C");
            Polaris(0,-1,q,.57);End();
        }
        void NyxArt(){
            SkyDial();
            if(PortraitMedallion(false))return;
            var w=Flow(.229,.628);
            if(w>0 && p>.304){
                Alpha(W(.304,.408));LunarWing(-1,w);LunarWing(1,Flow(.245,.644));End();
            }
            if(p<=.193)return;
            At(0,5*(1-W(.193,.681)));
            double hair=Flow(.193,.511);
            if(hair<.99){
                Alpha(.94*W(.212,.453)*(1-H(hair,.80,.99)));
                S(SeaHair,NightSilk);End();
            }
            if(p>.292 && p<.642){
                Alpha(.78*W(.292,.464)*(1-W(.559,.642)));
                S(Veil,NightSilk);End();
            }
            Script(SeaHair,hair,Silver,1.08,NightSilk,"BFB4F8",2.43);
            Script(Waves,Flow(.266,.591),"C688AFDE",1.04);
            Drape(Flow(.267,.708));
            Muse(Flow(.279,.59));
            Diadem(Flow(.425,.69));
            // A single star slides off the crown and down to her open palm.
            // Its trail follows arc length and fades without a spray of particles.
            if(p>.559 && p<.916){
                const string arc="M-7,-68 C-20,-97 -76,-115 -91,-76 C-97,-59 -78,-50 -84,-36";
                var run=Flow(.559,.811);
                double brightness=W(.559,.622)*(1-W(.768,.916));
                Alpha(brightness);
                Script(arc,run,"DDEAFFE9",.91);
                Script("M-9,-67 C-34,-102 -75,-105 -88,-78 Q-92,-70 -88,-62",run,"B599CEFF",.65);
                P leading;
                if(run>.001){
                    trails[arc].Until(run,out leading);
                    Polaris(leading.X,leading.Y,1,.39+.15*Arc(run,.11,1),42*run);
                }
                End();
            }
            var q=W(.731,.935);
            if(q>0){
                At(-84,-36,6*(1-q),q);
                Track(15,-90,360,Flow(.772,.972),"A1FFE1AE",.96);
                Polaris(0,0,1,1.15+.09*Arc(p,.841,.99));End();
                for(int i=0;i<7;i++){
                    double x=-104+i*5, y=-54-(i*13)%17;
                    Glint(x,y,(i%3==1?3:1.38)*q,Ice);
                }
                for(int j=0;j<22;j++){
                    double r=(j%4==0?3:1.15)*q;
                    Glint(j%2==0?24+j*1.47:-28-j*1.33,32+(j*37)%46,r,j%2==0?Ice:Chalk);
                }
            }
            End();
        }
        void NightPearl(){
            if(p>=.5 && PortraitMedallion(true))return;
            if(p<.5){
                E(0,0,24.3,24.3,"~383986/100D37",Silver,1.62);
                At(0,0,-128,.252);S(MoonArc,Opal,Ice,3.5);End();
                Polaris(5,-4,1,.566);
                return;
            }
            E(0,0,22.4,22.4,"~7776BD/151339",Silver,1.29);
            for(int j=-1;j<=1;j+=2){
                At(0,0,0,j,1);
                S("M0,15 Q8,6 25,-13 Q26,-7 18,1 L24,-1 Q18,11 0,15Z",Opal,White,.87);
                L("M4,12 Q18,3 23,-8",Cobalt,.93);End();
            }
            At(0,-4,0,.96);S("M-16,-8 Q0,2 16,-8 Q9,6 0,11 Q-9,6 -16,-8Z",NightSilk,RimGold,1.6);End();
            Polaris(0,-6,1,.774);
            Facet(0,18,5.64,"*FFFFFF/9A9AE4/334687");
        }

    }
}
