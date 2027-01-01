// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
namespace YiShi{
    internal sealed partial class Friends{
        const string Bark="583933",Honey="A96333",Parchment="FFF6DD",Snow="FFFDF6";
        void BoxAt(double x,double y,double w,double h,double radius,string c,string edge=null,double pen=3){
            d.DrawRoundedRectangle(B(c),Pen(edge,pen),new Rect(x,y,w,h),radius,radius);
        }
        void Stripe(double x,double y,double x2,double y2,string c,double z){
            d.DrawLine(Pen(c,z),new P(x,y),new P(x2,y2));
        }
        void Star5(double x,double y,double z,double tilt,string gold="FFF5A5/FFC948/F38A33",string edge="9C522F"){
            At(x,y,tilt,z);
            S("M-2,-15 Q0,-20 3,-15 L7,-7 L16,-5 Q21,-4 17,0 L11,6 L12,15 Q13,19 8,17 L0,13 L-8,17 Q-13,19 -12,14 L-10,5 L-17,-1 Q-20,-5 -15,-5 L-6,-7Z",gold,edge,2.5);
            L("M-10,-2 L-4,-3 L0,-10","FFFFE6",2.1);End();
        }
        static readonly DrawingGroup[] valley=new DrawingGroup[3],bank=new DrawingGroup[3];
        static double Mix(double a,double b,double v){return a+(b-a)*v;}
        void CloudBank(double x,double y,double scale,string colour){
            At(x,y,0,scale);
            S("M-157,17 Q-156,-5 -123,0 Q-118,-25 -90,-19 C-82,-55 -37,-66 -12,-42 C18,-100 86,-71 87,-23 Q114,-31 126,-7 Q156,-12 160,16 Q110,28 4,22 Q-96,29 -157,17Z",colour);
            End();
        }
        void DriftClouds(int season,double t){
            double dx=2.42*t;
            string c=season==0?"FFFDF5/DDFAFFFB":season==1?"68F9BCAC/44F5C9D4":"2C72A9E2/105EA4EE";
            CloudBank(104+dx,109,.929,c);CloudBank(384+dx*.63,57,.576,c);
            CloudBank(1035+dx*.55,86,.8,c);CloudBank(1194+dx,156,.57,c);
            if(season>0){
                for(int j=0;j<31;j++){
                    double x=66+((151*j+53)%1180),y=19+(53*j+22)%208;
                    double l=.65+.28*Math.Sin(3.1*t+j*2.9);
                    Alpha(l);if(j%5==0)Glint(x,y,3+j%7,"FFFBD6",18*j);else Dot(x,y,j%3==0?2.4:1.2,"FFF4D5");End();
                }
            }else{
                for(int j=0;j<3;j++){
                    At(820+j*49+11*t,101-13*j+8*Math.Sin(t+j*.53),-13,j==1?.82:.59);
                    double op=.7+.28*Math.Sin(t*4+j*1.62);
                    At(0,0,0,1,op);
                    L("M-16,-8 Q-5,-9 0,3 Q6,-8 17,-8","A05B8698",4.3);End(2);
                }
            }
        }
        void WindowPane(double x,double y,double z,int season){
            At(x,y,0,z);
            BoxAt(-16,-26,32,46,10,season==0?"4195AA/76C4C9":season==1?"FFF2CC/FBA059":"FFF7BE/FF9D40",season==0?"774937":"613E4B",3.9);
            L("M-14,-5 L15,-5 M0,-24 L0,18",season==0?"FFEDB4":"B36034",3.4);
            L("M-19,19 L19,19",season==2?"FFF2F0":"A2593D",6.2);
            if(season!=0)E(0,-4,48,53,"~A2FFF2AB/45FF9F42/00FC853A");End();
        }
        void Lodge(double x,double y,double z,bool warm,int season){
            At(x,y,0,z);
            bool snow=season==2;
            string line=season>0?"434267":"945E40",roof=season>0?"98516A/A53953/352F56":warm?"FB9970/DC5745/B34732":"75CDC2/329E97/187579";
            BoxAt(42,-160,21,73,3,season>0?"C28473/704369":"FFD28F/BF633A",line,4);
            BoxAt(38,-165,30,12,4,"E59357",line,3);
            S("M-83,-5 L-73,-91 Q-2,-167 74,-91 L82,-4Z",season>0?"C58B7F/735F85/605679":"FFF6C4/FFE9AB/FFCB85",line,4.8);
            L("M-77,-59 Q-12,-45 72,-59 M-57,-77 L-58,-13 M55,-79 L56,-13","637F4930",5.1);
            S("M-99,-71 Q-53,-151 3,-155 Q64,-134 101,-70 L76,-63 Q23,-100 1,-116 Q-29,-89 -69,-62Z",roof,line,4.9);
            if(snow){
                S("M-100,-72 Q-89,-120 -57,-126 Q-41,-150 -22,-146 C-4,-176 41,-151 50,-129 Q84,-122 101,-70 Q81,-65 70,-82 Q57,-80 43,-101 Q27,-95 -2,-124 Q-17,-109 -34,-110 Q-43,-93 -62,-93 Q-81,-65 -100,-72Z","FFFFFF/D1F1FB/8EBBE4","5579AB",2.8);
            }else{
                L("M-81,-84 Q-49,-127 -4,-141 Q39,-129 81,-83","84FFE1A7",4);
                for(int i=-3;i<=3;i++)Stripe(i*20,-130+Math.Abs(i)*14,i*22,-109+Math.Abs(i)*13,"50843D30",3);
            }
            BoxAt(-18,-50,36,57,16,season>0?"6B4673/3C385B":"BE7850/85442D",line,3.68);
            Dot(8,-20,3.8,"FFDB7A");
            E(0,-85,12,12,season==0?"61B6C6":"FFDA80",line,3.8);
            L("M-9,-85 L9,-85 M0,-94 L0,-76","FDE7B4",2.55);
            for(int i=-1;i<=1;i+=2)WindowPane(i*43,-42,.76,season);
            End();
        }
        void Fir(double x,double y,double z,int season,bool far=false){
            bool cold=season==2;
            At(x,y,0,z);
            BoxAt(-6,-53,12,55,4,cold?"524361":"815939");
            string light=season==0?far?"84C885/589F80":"8DCA62/328769/21625E":cold?far?"5C88AE/2E527D":"25717E/184666/162D4E":"605683/253958";
            for(int i=0;i<3;i++){
                double k=1-.16*i;
                At(0,-34-34*i,0,k);
                S("M0,-89 C-9,-62 -21,-32 -48,0 Q-41,14 -23,9 Q-15,20 0,14 Q14,19 23,8 Q42,14 47,2 Q19,-30 0,-89Z",light);
                if(cold){
                    S("M0,-91 Q-13,-62 -22,-48 Q-21,-38 -33,-32 Q-38,-20 -49,-6 Q-41,7 -26,-2 Q-17,9 -4,-1 Q3,9 19,0 Q34,8 48,-5 Q32,-22 27,-40 L19,-44 Q6,-76 0,-91Z",far?"B4D3EA/83ADD1":"FFFDFD/E0F3FF/A8CDE8","4075A2",1.2);
                }else if(!far){
                    S("M-39,-3 Q-21,-28 -7,-55 Q-6,-32 -23,-13 Q-17,-12 -9,-22 Q-17,-3 -39,-3Z","36F3FFAB");
                }
                End();
            }
            End();
        }
        void Orchard(double x,double y,double z,bool light,int season){
            At(x,y,0,z);
            string trunk=season==0?"894F39":"494469";
            Stripe(0,-132,-3,2,trunk,21);
            L("M0,-42 Q7,-77 49,-100 M-43,-110 Q-2,-85 -1,-36",trunk,11);
            S("M-5,-31 L-4,-73 L-10,-49Z","68FFDF91");
            string bush=season==0?light?"C7E469/9DC959/57994F":"70C689/55AC74/267A62":"8273A0/504D82/324B6E";
            E(-33,-109,46,45,bush);E(35,-123,41,53,bush);E(-7,-160,56,59,bush);E(18,-118,45,52,bush);
            for(int i=0;i<12;i++){
                double a=-51+((i*47)%98),b=-179+(i*29)%89;
                At(a,b,-31+i*15);
                E(0,0,4,7,i%3==0?"8CFFF4A2":"548DE670");End();
            }
            if(light)for(int i=0;i<6;i++){
                double a=-42+(i*31)%96,b=-167+(i*29)%83;
                E(a,b,7.5,8,"FFC459/E86946");Dot(a-2,b-3,1.7,Parchment);
            }
            End();
        }
        void Hedge(double x,double y,double z,int season){
            At(x,y,0,z);
            string c=season==0?"BDDE5B/70B452/3B9261":season==1?"7F7E99/4D5580/233F5D":"B1D5F1/769EC9/4683AB";
            S("M-128,5 Q-120,-27 -95,-28 Q-83,-60 -48,-45 Q-28,-82 7,-57 C45,-75 69,-30 69,-27 Q104,-41 109,-15 Q129,-10 131,4Z",c);
            if(season==2)S("M-121,-10 Q-122,-32 -96,-33 Q-80,-62 -49,-48 Q-23,-85 5,-62 C51,-76 67,-40 73,-32 Q111,-41 111,-14 Q77,-9 68,-22 Q48,-13 9,-36 Q-22,-24 -50,-36 Q-59,-23 -83,-25 Q-98,-11 -121,-10Z","FFFEF9/D5F0FE");
            else for(int i=0;i<13;i++){
                double a=-84+i*14,b=-5-(i*23)%32;
                At(a,b,i*38);E(0,0,3,6.5,i%2==0?"61FFF498":"807AB957");End();
            }
            End();
        }
        void Mill(double x,double y,double scale,int season,double tm){
            At(x,y,0,scale);
            S("M-39,0 L-26,-116 L25,-116 L40,1Z",season==0?"FFF8CC/E8BD7E":"D8A180/96757F","895440",3);
            S("M-40,-122 Q-28,-147 1,-155 Q27,-145 41,-118Z","EF9260/D24B37","9D493D",3);
            WindowPane(0,-53,.65,season);
            At(0,-117,tm*14);
            for(int i=0;i<4;i++){
                At(0,0,i*90);
                L("M0,0 L0,-92","A7744A",5);
                S("M0,-22 L0,-88 L19,-86 L16,-28Z","FFFAED/FFE5A0","9B7151",2);
                for(int j=0;j<4;j++)Stripe(2,-36-j*14,16,-33-j*14,"A9A07B5C",1.7);
                End();
            }
            E(0,0,9,9,"FFC158","9A4635",3.5);End(2);
        }
        void BuildValley(int s,bool front){
            bool frost=s==2,day=s==0;
            if(front){
                if(!frost){
                    // Corners are part of the frame, clear of running feet.
                    for(int i=-1;i<=1;i+=2){
                        At(640+i*640,667,0,-i,1);
                        Hedge(0,72,1.92,s);Hedge(112,76,1.1,s);
                        for(int j=0;j<13;j++){
                            double x=(j*73)%201,y=-6+(x*.37)+(j*41)%38;
                            At(x,y,(j*37)%54-32);
                            S("M-2,46 Q-8,15 -1,4 Q7,31 -2,46Z",day?"569432":"475F63");
                            S("M-4,22 Q-29,18 -25,0 Q-4,4 -4,22Z M0,28 Q5,6 23,13 Q19,28 0,28Z",day?"CFEA63/6DAB3C":"728B7B/325450");
                            if(j%3!=0)StarFlower(0,0,j*19,.55+.14*(j%5),j%4==0?"FFF4DD":"FFFFFA",j%4==0?"FFA13F":j%4==1?"FF8F85":"FFED98",day?"BA922E":"875573");
                            End();
                        }
                        End();
                    }
                }else{
                    S("M-1000,557 Q-4,561 324,738 L-1000,995Z M942,742 Q1299,584 2444,543 L2444,972Z","F7FCFF/B0D2EF/7BABD0");
                    for(int i=-1;i<=1;i+=2){
                        At(640+i*641,697,0,-i,1);Hedge(9,19,1.34,2);Hedge(108,46,1.16,2);End();
                    }
                }
                return;
            }
            string mt=day?"A4E2D2/83CAB0/52A599":frost?"4C71AA/356CA4/284574":"C89FB3/836892/555588";
            S("M-2000,326 Q-37,335 14,244 Q99,129 179,243 C253,116 346,94 438,245 Q513,207 580,249 Q680,173 755,264 Q848,209 925,254 C1010,137 1080,142 1140,210 Q1294,122 1435,244 L2240,246 L2240,512 L-2000,512Z",mt);
            if(frost)S("M178,244 Q266,117 332,163 L380,194 L330,184 L312,200 L268,181 L231,222 L223,211Z M936,249 Q1024,144 1096,186 L1112,198 L1068,193 L1042,207 L1018,188Z","D8EDFE/9CBDE6");
            else if(day){
                S("M194,229 Q302,98 391,186 Q287,159 230,265Z M926,249 Q1017,156 1077,182 Q994,192 965,278Z","70E2F5CA");
            }
            S("M-2200,347 Q13,250 343,302 Q514,234 719,307 Q1178,220 1777,304 L2600,460 L-2170,460Z",day?"C8DF70/61B970":frost?"C9E2F7/547BAB":"B993A7/535980");
            for(int i=0;i<34;i++){
                double x=-33+i*45,y=319+18*Math.Sin(i*.53);
                Fir(x,y,.31+(i%5)*.061,s,true);
            }
            S("M-2000,417 Q-20,246 295,336 Q567,367 789,302 Q1031,250 1466,313 L2292,468 L2323,680 L-2000,680Z",
                day?"AADE73/80C76B/45A367":frost?"F4FDFF/ADCAE5/6494C3":"AF8BA7/515E89/2E416A");
            if(!frost){
                S("M56,382 Q158,335 391,361 Q582,367 923,317 Q1101,279 1433,340 L1493,406 Q980,429 64,422Z",day?"8DCC54/58A451":"888398/536687");
                for(int j=0;j<9;j++){
                    At(961+j*34,327+j*.48,-8,1.3,1);
                    S("M-2,7 Q38,0 75,-3 Q36,8 -2,12Z",day?"88F1EC75":"4099F1D0");End();
                }
            }
            Lodge(99,387,1.21,true,s);Lodge(219,386,.697,false,s);
            Lodge(1006,363,.688,true,s);Lodge(1114,378,.947,false,s);Lodge(1226,383,1.27,true,s);
            Lodge(785,345,.45,false,s);Lodge(566,335,.354,true,s);
            if(frost){Fir(9,420,2.05,s);Fir(330,382,.617,s);Fir(1140,408,1.07,s);Fir(1263,421,1.82,s);}
            else{Orchard(19,417,1.34,true,s);Orchard(187,413,.53,false,s);Orchard(1167,410,.834,true,s);Orchard(1266,406,1.24,false,s);}
            for(int j=0;j<9;j++)Hedge(-32+176*j,393+12*Math.Sin(j),.98-j%4*.1,s);
            // A winding, vanishing path gives a constant ground plane between houses.
            d.DrawRectangle(B(frost?"D1E9FB/FAFDFF/BDE0FC":day?"ABD95F/80C75A/54AC63":"5F8084/406872/385D75"),null,new Rect(-2600,385,6500,2280));
            S("M-2600,386 Q-38,301 136,377 Q438,432 709,362 Q1120,343 1340,396 L2419,405 L2559,877 L-2600,893Z",
                day?"B7E55D/91D258/6DB64D":frost?"BCD8F5/E7F7FE/C9DFED":"8A8DA7/5B7E83/365574");
            if(day)S("M0,426 Q418,365 938,405 Q739,413 603,428 T0,426Z M810,395 Q1096,392 1340,453 Q1139,428 810,410Z","60FFF28D");
            S("M566,320 Q604,334 599,357 Q575,377 571,416 C549,502 131,516 195,655 Q188,701 -324,937 L1578,930 C1075,767 1242,586 968,524 Q692,449 655,405 Q632,369 622,346 Q604,330 592,320Z",
                day?"F2D474/FFEFB5/EDBF74":frost?"DAEEFF/FFFDF5/AACFF0":"D8A894/E9AB7E/8A6A7E");
            if(day)S("M552,454 C504,505 216,541 229,621 Q271,536 542,480Z M792,502 Q988,547 1094,624 Q1050,557 792,502Z","75FFFECE");
            for(int j=0;j<58;j++){
                double x=(j*467+59)%1330-15,y=422+(j*357)%289;
                double q=(y-352)/340,rg=126+416*q;
                if(Math.Abs(x-635)<rg){
                    E(x,y,(4+j%5)*q+4,1.6+q*(j%4),frost?"6C6596CA":day?"57BA7B43":"4989586D");
                    E(x-2,y-2,5+q*3,1+q,frost?"8BFFFFFF":"80FFFFD5");
                }else if(!frost){
                    At(x,y,j%5*6-15,.68+q);
                    S("M-5,1 L-12,-6 Q-8,-6 -3,-3 L-1,-11 Q1,-7 1,-4 L6,-9 L4,0Z",j%2==1?"73E9EE79":"69509450");End();
                    if(j%4==1){Dot(x+8,y-10,3.83,"FBF9DC");Dot(x+9,y-10,1.75,"FFAE3A");}
                }
            }
        }
        void Still(int season,bool front){
            var layers=front?bank:valley;
            if(layers[season]==null){
                var group=new DrawingGroup();
                using(var dc=group.Open()){
                    new Friends(dc,id,1,0,0,0,true).BuildValley(season,front);
                }
                group.Freeze();layers[season]=group;
            }
            Plate(front?1:0,layers[season]);
        }
        void Sky(int season,double t,double w,double h){
            bool frost=season==2;
            bool day=season==0;
            string first=day?"5CBCE5":frost?"111F4C":"2A3766";
            d.DrawRectangle(B(first),null,new Rect(640-w/2-2,360-h/2-2,w+4,h+4));
            d.DrawRectangle(B(day?"62C9F7/9CE5F7/FFF8C2":frost?"122855/2C5289/7C9EC0":"393E84/936B99/FFC084"),null,new Rect(640-w*.5-2,-40,w+4,476));
            if(frost)At(647,-4);
            E(337,114,day?172:153,day?172:153,day?"~D9FFF69B/6CFFFEDE/00FFEDA0":"~BCFFF5AA/57DFCDBB/00FFDF99");
            E(337,114,day?38:47,day?38:47,day?"FFFCCC/FFF7B0":"FFFCE2/FFECAC");
            if(!day){Dot(326,101,9.1,"38D8985C");Dot(343,137,5,"50D6AF72");Dot(315,121,4,"37E8B469");}
            if(frost)End();
            DriftClouds(season,t);Still(season,false);
            if(!frost)Mill(291,367,.876,season,t);
            if(h>1050)d.DrawRectangle(B(day?"67B455":frost?"C9DFED":"365574"),null,new Rect(640-w*.5-2,878,w+4,Math.Max(0,h/2-516)));
        }
        void PresentAt(double x,double y,double z,int group,double spin){
            string paper=group==0?"FF5C56/E1233D/99203A":group==1?"5EDECE/23909B/216584":group==2?"FFD164/EA7636/BE3734":"D7B5FA/8872D8/5151BA";
            string tape=group==1?"FFFAE2/FFC56D/E78945":"FFF7B9/F9C336/E27B20";
            const string outline="562F46";
            At(x,y,spin,z);
            E(0,2,78,13,"~9D344779/683A5380/00473879");
            BoxAt(-52,-68,104,70,9,paper,outline,4.2);
            BoxAt(-11,-62,22,64,1,tape,outline,2.6);
            BoxAt(-58,-81,116,24,5,paper,outline,4);
            BoxAt(-13,-81,26,24,2,tape,outline,2.5);
            L("M-46,-74 L-28,-74 M-43,-49 L-43,-15","A8FFFFDD",3.4);
            for(int i=-1;i<=1;i+=2){
                At(0,-86,0,i*.74,.67);
                S("M0,2 C57,-57 68,-4 20,-2 L1,8Z",tape,outline,4.2);
                L("M12,-3 Q41,-23 42,-17","BA462C",3.7);End();
            }
            E(0,-85,9,8,tape,outline,3.5);End();
        }
        void Ornament(double x,double y,double z,int kind,double lit){
            At(x,y,0,z);
            if(lit>.04){
                Alpha(lit);E(0,0,44,44,"~89FFDE89/39FF9D44/00FF7825");End();
            }
            BoxAt(-5,-20,10,10,2,Gold,"74422E",1.95);
            string fill=kind==0?"*FF8A58/E93845/B50E40":kind==1?"*FFFFCF/FFD653/EB7823":"*B8FFFF/56C5DA/3764B4";
            E(0,0,15.6,16.1,fill,"673043",2.64);
            if(kind==2)L("M-14,-3 Q-1,8 15,-3","DEFFFFFF",3.3);
            else if(kind==0)L("M-14,0 L-8,5 L-2,1 L3,6 L9,2 L14,4","F3E19F",2.41);
            L("M-10,-6 Q-8,-11 -3,-11","FFFFFF",3);
            Dot(8,7,2.2,"8AFFFFFA");End();
        }
        void SnowFir(double x,double y,double z){
            At(x,y,0,z);
            E(0,6,205,24,"~82385687/66457994/003E4075");
            BoxAt(-30,-90,60,95,12,"A25838/512A38","282749",4.2);
            for(int j=0;j<4;j++){
                double k=1-j*.154;
                At(0,-63-j*86,0,k);
                const string tree="M-4,-234 C-36,-131 -94,-98 -133,-86 L-108,-81 C-122,-52 -159,-28 -188,-18 Q-163,3 -130,1 Q-109,22 -75,11 Q-46,39 0,22 Q47,44 75,13 Q125,27 139,-1 Q171,6 193,-19 Q149,-34 120,-84 L134,-85 Q53,-122 0,-235Z";
                S(tree,j%2==0?"247F74/12625F/104154":"35917D/1C6E65/155269","162F4C",4.7);
                Clip(tree);
                S("M-184,-22 Q-129,-18 -114,-41 Q-83,-27 -75,-49 Q-14,-21 3,-50 Q51,-31 90,-44 Q130,-53 179,-19 Q133,-45 105,-27 Q73,-15 40,-23 Q13,-5 -17,-19 Q-72,5 -109,-21 Q-153,-6 -184,-22Z","414CCDA6");
                for(int j2=-3;j2<=3;j2++){
                    At(38*j2,-49+Math.Abs(j2)*5,3*j2);
                    L("M-13,-26 Q-11,-8 -23,2 M6,-42 Q8,-15 0,0 M17,-17 Q21,-6 17,4","4953C997",5.4);End();
                }
                End();
                S("M-176,-31 Q-126,-60 -120,-93 Q-103,-103 -89,-101 Q-30,-165 0,-234 Q15,-193 39,-168 Q55,-141 88,-116 Q115,-125 119,-93 Q130,-51 178,-28 Q144,-13 116,-44 Q102,-23 78,-38 Q53,-5 31,-30 Q12,-11 -21,-28 Q-59,-8 -80,-38 Q-94,-29 -119,-39 Q-140,-18 -176,-31Z",
                  "C1DFF0/ECF9FF/FFFEF6","447AA3",3.35);
                S("M-142,-47 Q-112,-67 -106,-84 Q-91,-77 -77,-92 Q-49,-116 -24,-162 Q-53,-84 -72,-68 Q-106,-49 -142,-47Z M29,-134 Q68,-96 87,-77 Q70,-71 47,-83Z","7B96C3DD");
                if(j==3){
                    S("M-69,-116 Q-33,-155 0,-238 Q9,-188 55,-132 Q11,-138 0,-125 Q-33,-142 -69,-116Z","FFFFFF/C6E9F9");
                }
                for(int i=0;i<7;i++){
                    double v=(i+.47)/7;
                    double ax=Mix(-147,159,v),ay=-74+38*4*v*(1-v)-16*v;
                    if(i>0){
                        double av=v-1.0/7;
                        Stripe(Mix(-147,159,av),-74+38*4*av*(1-av)-16*av,ax,ay,"9D6A38",3.47);
                    }
                    E(ax,ay,5,5,"DAB476","884433",1.7);
                }
                for(int r=-1;r<=1;r++){
                    int kind=(j+3+r)%3;
                    Ornament(r*103+(r==0?(j%2==0?-21:15):6),r==0?-7:-16,1.105-.126*r*r,kind,0);
                }
                End();
            }
            End();
        }
        // Branches, baubles, wires and the presents share one stationary
        // plate. Illuminate their exact positions without rebuilding the tree.
        static readonly Brush[,] lamps=new Brush[3,65];
        static Brush Radiance(int k,double alpha){
            int i=(int)(64*Sat(alpha)+.5);
            Brush light=lamps[k,i];
            if(light==null){
                light=B(k==0?"~D9FFF895/6EFDAD23/00FC5F36":k==1?"FFFFC2":"~62FFE68A/24FFAD40/00FF7825").Clone();
                light.Opacity=i/64.0;light.Freeze();lamps[k,i]=light;
            }
            return light;
        }
        void ChristmasTree(double x,double y,double z,double lit,double t,double spark){
            At(x,y,0,z);
            if(lit>0)for(int j=0;j<4;j++){
                At(0,-63-j*86,0,1-j*.154);
                for(int i=0;i<7;i++){
                    double q=(j*7+i)*.029,power=H(lit,q,q+.153);
                    if(power<=0)continue;
                    double v=(i+.47)/7,alpha=power*(.69+.17*Math.Sin(t*5+j*3.9+i));
                    var pt=new P(Mix(-147,159,v),-74+38*4*v*(1-v)-16*v);
                    d.DrawEllipse(Radiance(0,alpha),null,pt,37,37);
                    d.DrawEllipse(Radiance(1,alpha),null,pt,8.4,8.4);
                    d.DrawEllipse(Radiance(1,power),null,pt,4.3,4.3);
                }
                for(int r=-1;r<=1;r++){
                    double rad=39*(1.105-.126*r*r);
                    var pt=new P(r*103+(r==0?(j%2==0?-21:15):6),r==0?-7:-16);
                    d.DrawEllipse(Radiance(2,lit*.68),null,pt,rad,rad);
                }
                End();
            }
            double y0=-438,beat=Math.Sin(t*3.45)*.76;
            if(spark>.01){
                double breath=.83+.17*Math.Sin(4.5*t);
                Alpha(spark*breath);
                E(0,y0,151,151,"~EBFFEE7B/A4FFBA46/00FF8F4D");
                Glint(0,y0,77+beat*6,"D5FFF494",9);
                Glint(0,y0,83,"CEFFFEC7",-35);End();
            }
            Star5(0,y0,2.1+.35*Bounce(spark,.01,.997),0,spark<.24?"FAD36D/E69936":"FFFDE2/FFF48A/FFBE36","A95628");
            if(spark>.04){
                Alpha(spark);Glint(-6,y0-4,18+3.54*beat,"FFFFFF",24);End();
            }
            End();
        }
        void Ribbon(double x,double y,double z,double wiggle){
            At(x,y,0,z);
            const string line="832C34",shine="FFF4AD/FFC34F/DA6F22";
            for(int s=-1;s<=1;s+=2){
                At(0,0,wiggle*s,s,1);
                S("M0,1 Q11,-26 44,-42 C74,-63 89,-19 71,-3 Q58,7 4,13Z",shine,line,4.4);
                S("M8,4 C69,-28 79,-5 57,0 Q37,1 8,4Z","DD691A/9D3520",line,2);
                L("M20,-17 Q60,-56 69,-33","FFFAD6",6);
                S("M5,8 Q46,-1 103,31 L74,32 L72,54 Q42,19 2,19Z",shine,line,3.8);End();
            }
            BoxAt(-19,-12,38,36,9,shine,line,4);
            L("M-10,-5 Q-7,-9 3,-7","FFFFDF",3.4);End();
        }
        void PhotoGift(double open,double spring,bool top){
            string red="FC7457/E6313B/B81F3D",ribbon="FFF2A1/FFBE4F/EF8E26",edge="651F37";
            if(!top){
                BoxAt(-116,-108,232,121,13,"973049/7B1730",edge,5.6);
                E(0,-98,115,18,"531335",edge,5);
                Alpha(open);E(0,-111,162,90,"~FDFDE8B7/C3FFAC34/00FE7227");End();
            }else{
                S("M-118,-98 Q-75,-88 118,-98 L116,0 Q111,13 100,13 L-100,13 Q-118,13 -118,-2Z",red,edge,5);
                S("M-113,-94 L-79,-90 L-78,9 L-105,8 L-113,-2Z","5C91182F");
                L("M-98,-76 L-96,-13 M86,-76 L102,-76","8AFFBA87",6.3);
                BoxAt(-21,-94,42,108,1,ribbon,"B75C22",2.4);
                Stripe(-10,-89,-10,6,"8AFFEBAB",5);
                Star5(1,-47,1.45,9,"FFFCCE/FFD349/F3902D","9D3C29");
                for(int i=-1;i<=1;i+=2){
                    for(int j=0;j<3;j++)Glint(i*(56+12*(j==1?0:1)),j*27-70,j==1?10:5,"FFD996",0);
                }
            }
        }
        void GiftLid(double release,double settle){
            double ground=H(release,.77,1);
            if(ground>.001){Alpha(ground);E(-250,39,127,18,"~845578A2/465980AC/0046769C");End();}
            At(-250*release,-105-316*4*release*(1-release)+120*release+7*settle,8*release+349*Ease(release)+4*settle,1-.231*release);
            BoxAt(-129,-31,258,55,11,"FA7D61/E32437/B6102C","6C2337",5);
            BoxAt(-25,-31,50,55,3,Gold,"AF4F26",2.4);
            L("M-110,-20 L-76,-20 M39,-21 L103,-21","BDFFCE91",4.8);
            Ribbon(0,-35,1.05,3*settle);End();
        }
        void Flakes(double t,bool close){
            int n=close?18:46;
            for(int j=0;j<n;j++){
                double turn=(j*1.4352+1);
                double x=(j*277+34+(close?57:0))%1316-13+(close?17:7)*Math.Sin(t*1.59+turn);
                double y=(49+121*j+t*((close?54:22)+(j*7)%23)+(close?385:0))%792-36;
                double r=(.87+(j*13)%5*.47)*(close?1.47:.87);
                if(close && x>275 && x<1002 && y>126 && y<579)continue;
                if(j%6!=0){
                    Dot(x,y,r,close?"B7FFFFFF":"C2DEFFFF");
                }else{
                    At(x,y,turn*80+17*t,r*.28);
                    for(int i=0;i<3;i++){
                        At(0,0,i*60);
                        L("M0,-10 L0,10 M-3,-7 L0,-4 L3,-7 M-3,7 L0,4 L3,7","D0F5FFFF",2.1);End();
                    }
                    End();
                }
            }
        }
        internal static void PrimeSnow(double pixelsWide,double pixelsTall,double scale,bool slow){
            if(scale<=0 || pixelsWide<20 || pixelsTall<20)return;
            // This invisible drawing starts exactly the three static plates.
            // No screen copy, device or music is involved.
            var scratch=new DrawingGroup();
            using(var dc=scratch.Open()){
                WideFrame(dc,Noel,pixelsWide/scale,pixelsTall/scale,0,0,scale,false,slow);
            }
        }
        void SnowScene(double width,double height,double dpi,bool demo,bool slow){
            double k=Math.Min(width/1264,height/714);
            d.PushClip(new RectangleGeometry(new Rect(0,0,width,height)));
            At(width*.5-640*k,height*.5-360*k,0,k);
            BindPaint(width/k,height/k,k*dpi);
            Sky(2,clock,width/k,height/k);Winter(p,clock,demo,slow);Still(2,true);End(2);
        }
        void WinterBadge(){
            if(p>.5)Portraits.Draw(d,9,0,0,57,0);
            else PresentAt(0,16,.382,0,-8);
        }
        // Draw the actual performance after the static plate. The ground and
        // camera stay fixed so the reindeer's own step has a point of contact.
        internal static int WinterFrame(MotionStrip clip,double u,bool demo,bool slow){
            double span=Duration(Noel,demo,slow);
            double length=clip.Duration(demo,slow);
            double t=Sat((span*u-Math.Max(0,span-length)*.39)/Math.Min(length,span));
            return clip.Position(t,demo,slow);
        }
        void Winter(double u,double t,bool demo,bool slow){
            double s=u*5.8;
            double shake=6.4*Bounce(s,.106,.64)+10*Bounce(s,.66,1.13);
            double light=H(s,1.694,2.803),star=H(s,2.725,2.921);
            double tumble=Ramp(s,1.654,2.839),land=Bounce(s,2.838,3.529);
            double hop=Arc(s,1.124,1.593),catchLid=Bounce(s,1.595,1.981);
            Flakes(t,false);
            Plate(5,delegate(Friends f){
                f.SnowFir(413,570,1.045);
                f.PresentAt(236,580,.90,3,-8);f.PresentAt(319,591,1.09,0,6);
                f.PresentAt(491,567,1.27,1,-4);f.PresentAt(359,622,.62,1,-4);
                f.E(847,609,152,21,"~725C82A7/34599DC1/00348491");
            });
            ChristmasTree(413,570,1.045,light,t,star);
            var strip=Strip(Noel);
            var deer=strip==null || strip.Broken?null:strip.Frame(WinterFrame(strip,u,demo,slow));
            if(deer==null)Portraits.Draw(d,9,824,375,486,1);
            else d.DrawImage(deer,new Rect(533,89,598,598));
            E(579,631,116,18,"~995681A5/53598DBD/00348491");
            At(572+shake*.49,616-51*hop+3*catchLid,shake*.57-5*hop,.75,.75);
            PhotoGift(tumble,catchLid,false);PhotoGift(tumble,catchLid,true);End();
            At(572+shake*.49,616-51*hop+3*catchLid,shake*.57-5*hop,.75);
            GiftLid(tumble,land);End();
            double arc=Ramp(s,1.94,2.84);
            if(arc>.001 && arc<.999){
                for(int i=0;i<5;i++){
                    double q=Sat(arc-.028*i);
                    double x=Mix(569,413,q)+94*Arc(q,0,1),y=Mix(540,112,q)-85*Arc(q,0,1);
                    Alpha((5-i)*.20);
                    Glint(x,y,19-2*i,"FFF7AB",i*27);End();
                }
            }
            if(star>.02){
                double s1=H(s,2.829,3.564);
                if(s1<.999)for(int i=0;i<6;i++){
                    double a=(i+.113)*Math.PI/3,r=59+61*s1;
                    Glint(413+Math.Cos(a)*r,112+Math.Sin(a)*r,15*Arc(s1,0,1),"FFED8D",15*i);
                }
            }
            // A winter robin waits for the lights before landing on the snow.
            if(s>3.12){
                double fly=H(s,3.12,4.696),perch=H(s,4.32,4.68);
                double landing=Bounce(s,4.683,5.204);
                double px=Mix(1377,1034,fly),py=Mix(317,606,fly)-104*Arc(fly,.04,.936)+4*landing;
                At(px,py,8*Math.Sin(t*9)*(1-perch)+12*Breath(s,5.03,5.45),1.21);
                L("M-6,-9 L-10,5 M6,-9 L4,5","64333F",3.4);
                S("M9,-16 L42,-31 L29,-20 L43,-19 L17,-6Z","874452/512C43","593449",2.6);
                S("M-28,-26 C-27,-50 -2,-51 10,-38 Q18,-30 22,-12 Q20,-2 3,0 Q-28,3 -28,-26Z","FF774B/C42A40","753246",3.1);
                S("M-26,-17 Q-17,-29 -8,-17 Q1,-9 15,-9 Q-14,7 -26,-17Z","FFF9CF/FFD399");
                S("M-27,-27 L-40,-21 L-26,-18Z",Gold,"74393A",2.3);
                E(-15,-30,4.4,5.2,"38283B");Dot(-16,-32,1.6,White);
                At(7,-24,48*Math.Sin(s*20)*(1-perch)-15);
                S("M-4,0 Q6,-8 23,-1 Q15,10 1,9 Q-7,7 -4,0Z","F95845/A52A3B","8E2A42",2.3);End();
                End();
            }
            Flakes(t,true);
        }
    }
}
