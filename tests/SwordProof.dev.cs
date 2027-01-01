// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using System.IO;

namespace YiShi {
    internal static class SwordProof {
        static int failed;
        static void Check(bool v,string detail){
            if(!v)failed++;
            Console.WriteLine("{0}  {1}",v?"PASS":"FAIL",detail);
        }
        static void CheckMotion(){
            foreach(double ratio in new[]{16/9.0,9/16.0,3.6,1.0,1.6,.42,2.37}){
                var start=SwordArt.Pose(ratio,SwordArt.Enter,0,0,true);
                var end=SwordArt.Pose(ratio,SwordArt.Leave,0,0,true);
                bool outside=true,drop=true,forward=true,held=true;
                for(int j=0;j<130;j++){
                    foreach(double y in new[]{-.092,.092}){
                        Point b=SwordArt.Project(start,-j/100.0,y);
                        outside&=b.X>=ratio || b.Y<=0;
                        b=SwordArt.Project(end,-j/100.0,y);
                        drop&=b.X<=0 || b.Y>=1;
                    }
                }
                double last=-99,min=99,max=-99;
                var thrust=SwordArt.Pose(ratio,SwordArt.Hit,0,0,true);
                double priorTip=double.MaxValue,priorGuard=double.MaxValue,priorHilt=double.MaxValue;
                bool lead=true,follow=true;
                for(int i=0;i<=1000;i++){
                    double p=i*.001;
                    var s=SwordArt.Pose(ratio,p,0,0,true);
                    var pt=SwordArt.Project(s,0,0);
                    double x=pt.X*Math.Cos(thrust.angle)+pt.Y*Math.Sin(thrust.angle);
                    var guardA=SwordArt.Project(s,-1,0);
                    var pommel=SwordArt.Project(s,-1.225,0);
                    if(p>=SwordArt.Enter && p<=SwordArt.Leave){
                        lead &= pt.X<guardA.X && guardA.X<pommel.X && pt.X<=priorTip+.00001;
                        follow &= guardA.X<=priorGuard+.00001 && pommel.X<=priorHilt+.00001;
                        priorTip=pt.X;priorGuard=guardA.X;priorHilt=pommel.X;
                    }
                    forward&=x>=last-1e-6;last=x;
                    if(p>=SwordArt.Hit && p<=SwordArt.Release){
                        min=Math.Min(min,x);max=Math.Max(max,x);
                        held&=pt.X>0 && pt.X<ratio && pt.Y>0 && pt.Y<1;
                    }
                }
                held&=max-min<.011;
                Check(outside && held && drop && forward,String.Format("Aspect {0:F3} offscreen {1} pause {2} exit {3} single cut {4}",ratio,outside,held,drop,forward));
                Check(lead && follow,"Point first across the entire shot, no backward slide at guard or pommel");
                var first=SwordArt.Pose(ratio,SwordArt.Launch,0,0,false);
                var crossing=SwordArt.Pose(ratio,.403,0,0,false);
                var gone=SwordArt.Pose(ratio,SwordArt.Exit,0,0,false);
                Point leading=SwordArt.Project(first,0,0),low=SwordArt.Project(crossing,0,0),
                      guard=SwordArt.Project(crossing,-1,0),lastOut=SwordArt.Project(gone,-1.281,0);
                // A blade cannot look as though its grip has taken the lead,
                // including at the end of the stroke and after the cutover.
                bool aligned=true;
                double previous=leading.X;
                for(int i=83;i<=672;i++){
                    var pose=SwordArt.Pose(ratio,i*.001,0,0,false);
                    var point=SwordArt.Project(pose,0,0);
                    var basePoint=SwordArt.Project(pose,-1.05,0);
                    var endPoint=SwordArt.Project(pose,-1.252,0);
                    aligned&=point.X<=previous+.000006 && point.X<basePoint.X && basePoint.X<endPoint.X;
                    previous=point.X;
                }
                Check(Math.Abs(leading.X-SwordArt.SourceX*ratio)<.00002 && low.X>0 && low.X<ratio*.34 && low.Y>.56 &&
                    guard.X>low.X && guard.Y<low.Y && lastOut.X<0 && aligned,
                    "Water drawn from lake, no backwards withdrawal, hilt leaves last");
                var joints=new float[SwordSpine.Count*4*SwordSpine.Rows];
                int turns=0;
                bool ordered=true;
                SwordSpine.Evaluate(SwordArt.Pose(ratio,.477,0,0,true),joints);
                for(int i=1;i<SwordSpine.Count;i++){
                    if(joints[i*4+2]*joints[i*4-2]<0)turns++;
                    ordered&=joints[i*4]>joints[i*4-4] && joints[i*4+3]>0;
                }
                Check(ordered && turns>=2,"Mane strokes pass over and under the blade at least twice");
                double lastMelt=0;
                bool tailFirst=true;
                for(int k=460;k<=729;k++){
                    SwordSpine.Evaluate(SwordArt.Pose(ratio,k*.001,0,0,true),joints);
                    double v=joints[4*SwordSpine.Count+1];
                    tailFirst&=v>=lastMelt && v<=joints[8*SwordSpine.Count-3];
                    lastMelt=v;
                }
                Check(tailFirst && lastMelt>.99,"Ink taken into blade progressively from guard to point");
                var crest=SwordArt.Pose(ratio,(SwordArt.Launch+SwordArt.Skim)*.5,0,0,false);
                var skim=SwordArt.Pose(ratio,SwordArt.Skim,0,0,false);
                var top=SwordArt.Project(crest,0,0);
                var tip=SwordArt.Project(skim,0,0);
                Check(Math.Abs(first.horizon-leading.Y)<.00002 && top.Y<leading.Y-.284 &&
                    Math.Abs(tip.X-SwordArt.SkimX*ratio)<.00002 && Math.Abs(skim.horizon-tip.Y-.009)<.00002,
                    "Rising arc and single surface pass");
            }
        }
        static double CueTime(double pose){
            double lo=0,hi=1;
            for(int i=0;i<45;i++){
                double mid=(lo+hi)*.5;
                if(SwordArt.Cue(true,mid)<pose)lo=mid;else hi=mid;
            }
            return (lo+hi)*.5;
        }
        static void Timing(){
            bool forward=true,matched=true;
            double prev=0,peak=0;
            const int n=16000;
            for(int j=1;j<=n;j++){
                double u=j/(double)n,v=SwordArt.Cue(true,u);
                forward&=v>prev && v<=1;
                matched&=Math.Abs(SwordArt.Cue(false,u)-u)<1e-12;
                peak=Math.Max(peak,n*(v-prev));
                prev=v;
            }
            Check(forward && prev==1 && peak<2.29 && SwordArt.Cue(true,-1)==0 &&
                SwordArt.Cue(true,1.5)==1,"Monotonic shot, bounded rate "+peak);
            Check(matched && SwordArt.Length(false,true)==4.12 && SwordArt.Length(false,false)==1.41 &&
                SwordArt.Length(false,false,true)==2.66,"Lake timing preserved at all speeds");
            double show=SwordArt.Length(true,true),slow=SwordArt.Length(true,false,true),read=SwordArt.Length(true,false);
            Check(show>slow && slow>read && read>3 && read<4 && show<12,"Distinct paced reels with short reading mode");
            double eye=CueTime(.24)-CueTime(.159),coil=CueTime(.69)-CueTime(.558);
            double check=CueTime(SwordArt.Send)-CueTime(SwordArt.Check);
            double slash=CueTime(SwordArt.Away)-CueTime(SwordArt.Send);
            Check(eye*read>.39 && coil*read>.55 && check*read>.135 &&
                slash*show<.66 && slash*read>.15 && slash*read<.24,
                String.Format("Quick eye={0:F3} coil={1:F3} check={2:F3} stroke={3:F3}",eye*read,coil*read,check*read,slash*read));
            Check(SwordArt.Cue(true,.44)<SwordArt.Call && SwordArt.Cue(true,.55)>SwordArt.Call &&
                SwordArt.Cue(true,.916)>SwordArt.Send,"Blade waits, timing knee is after dispatch");
            foreach(double duration in new[]{show,slow,read}){
                int changes=0;
                double p=-1;
                bool moves=true;
                for(int i=0;i<duration*60;i++){
                    double now=i/60.0,u=now/duration;
                    var v=SwordArt.Shot(16.0/9,SwordArt.Cue(true,u),now,0,true);
                    moves&=v.contact>p;
                    p=v.contact;
                    if(Math.Abs(SwordArt.Cue(true,u*show/show)-v.contact)<.000001)changes++;
                }
                Check(moves && changes==Math.Ceiling(duration*60),"Recomputed unique frames on "+duration+"s reel");
            }
        }
        static void Entrance(){
            // Probe the actual shot clock, not just the old bind-space blade.
            foreach(double ar in new[]{16/9.0,9/16.0,3.6,1.0,1.6,.42,2.37}){
                bool early=true,stable=true,clear=true,finite=true;
                var still=DragonStage.At(ar,.149);
                var call=DragonStage.At(ar,.434);
                var aim=DragonStage.At(ar,.59);
                var rush=DragonStage.At(ar,.852);
                Check(still.Lid<.001 && DragonStage.At(ar,.254).Lid>.82 &&
                    call.Jaw>.185 && aim.Jaw<.005 && call.Gaze>aim.Gaze+.2 && rush.X<aim.X-.18*ar,
                    "Lids open, jaw catches, pupil tracks, head rushes in depth");
                double last=-1;
                double lastX=double.MaxValue,handle=double.MaxValue;
                var joints=new float[SwordSpine.Count*4*SwordSpine.Rows];
                for(int i=0;i<=500;i++){
                    double u=i/500.0;
                    var f=SwordArt.Shot(ar,u,SwordArt.Length(true,true)*u,0,true);
                    var tip=SwordArt.Project(f,0,0);
                    var guard=SwordArt.Project(f,-1.13,0);
                    if(u<SwordArt.Call)early&=tip.X>=ar || tip.Y<0;
                    stable&=f.phase>=last && tip.X<=lastX+.00002 && guard.X<=handle+.00002;
                    if(u>.463 && u<.772){
                        var h=DragonStage.At(ar,u);
                        double along=(.5*ar+h.X-tip.X)/(guard.X-tip.X);
                        if(along>.0 && along<1.0){
                            double gap=tip.Y+along*(guard.Y-tip.Y)-.5-h.Y;
                            clear&=gap>=.036;
                        }
                    }
                    last=f.phase;lastX=tip.X;handle=guard.X;
                    if(i%16!=0)continue;
                    SwordSpine.Evaluate(f,joints);
                    for(int j=0;j<joints.Length;j++)
                        finite&=!float.IsNaN(joints[j])&&!float.IsInfinity(joints[j]);
                    for(int j=0;j<8;j++){
                        int k=4*(2*SwordSpine.Count+j+6);
                        finite&=joints[k+1]>joints[k];
                    }
                }
                Check(early && stable && finite,String.Format("Aspect {0:F3} concealed blade {1}, monotone {2}, valid bones {3}",ar,early,stable,finite));
                Check(clear,"Blade clears pupil on approach "+ar);
            }
        }
        static void Editor(bool dark){
            var area=new System.Drawing.Rectangle(-1600,-128,1200,750);
            var draft=new System.Drawing.Rectangle(-1405,408,608,104);
            var ime=new System.Drawing.Rectangle(-1250,523,336,68);
            var map=new EditMap(new[]{draft,ime},new[]{draft,ime},System.Drawing.Rectangle.Empty);
            var chart=new ChartFace{
                Screen=area,Shield=map,StyleId=dark?Magic.RiftId:Magic.LightId,
                Width=800,Height=500,Demo=false
            };
            chart.Measure(new Size(800,500));chart.Arrange(new Rect(0,0,800,500));
            var target=new System.Windows.Media.Imaging.RenderTargetBitmap(1200,750,144,144,PixelFormats.Pbgra32);
            var pixels=new byte[1200*750*4];
            int leaked=0,corners=0,holes=0;
            foreach(double t in new[]{.06,.14,.21,SwordArt.Poster(dark), .32,.374,.418,.435,.47,.502,.574,.638,.696,.762,.806,.825,.856,.942,1,1.28}){
                chart.Time=t*SwordArt.Length(dark,false);chart.Progress=Math.Min(1,t);
                chart.Alpha=t<=1?1:.45;
                chart.InvalidateVisual();chart.UpdateLayout();target.Clear();target.Render(chart);
                target.CopyPixels(pixels,1200*4,0);
                foreach(var box in map.Active){
                    var local=EditMap.Local(area,box);
                    for(int y=local.Top+1;y<local.Bottom-1;y++)for(int x=local.Left+1;x<local.Right-1;x++)
                        if(pixels[(y*1200+x)*4+3]!=0)leaked++;
                }
                if(t==1){
                    foreach(int x in new[]{1,1198})foreach(int y in new[]{1,748})
                        if(pixels[(y*1200+x)*4+3]==255)corners++;
                    for(int y=1;y<473;y++)for(int x=1;x<1199;x++)
                        if(pixels[(y*1200+x)*4+3]!=255)holes++;
                }
            }
            Check(leaked==0 && corners==4 && holes==0,(dark?"Powang":"Hanguang")+" draft and IME leaks="+leaked+", opaque corners="+corners+", reveal pinholes="+holes);
        }
        static void Switching(){
            if(Panorama.ForceVector)return;
            var f=SwordArt.Shot(1.6,.601,1.2,0,true);
            for(int i=0;i<3;i++){
                var a=Panorama.Sword(640,400,1,f,true);
                var b=Panorama.Frame(640,400,.89,3.45,0,false,1.6);
                var c=Panorama.Sword(640,400,1,SwordArt.Pose(1.6,.721,1.935,0,false),false);
                Check(a!=null && b!=null && c!=null && Panorama.Ready,"Sword / moon / sword device reuse "+i);
                Panorama.Release();
            }
        }
        static string path="tests/";
        static void Study(bool dark,bool all){
            var name=dark?"powang":"hanguang";
            var times=dark?new[]{.061,.221,.333,.423,.502,.601,.704,.824,.958}:new[]{.12,.188,.247,.293,.36,.411,.497,.569,.898};
            var dur=SwordArt.Length(dark,true);
            File.WriteAllBytes(path+name+"-motion.png",Preview.Paint(1440,810,1,d=>{
                for(int i=0;i<9;i++){
                    int col=i%3,row=i/3;
                    d.PushTransform(new TranslateTransform(col*480,row*270));
                    d.PushClip(new RectangleGeometry(new Rect(0,0,480,270)));
                    d.DrawRectangle(Ink.B("E9E8E4"),null,new Rect(0,0,480,270));
                    SwordArt.Screen(d,480,270,times[i],times[i]*dur,dark,0,1.5);
                    d.Pop();d.Pop();
                }
            }));
            if(!all)return;
            double key=SwordArt.Poster(dark);
            foreach(int[] size in new[]{new[]{1920,1080},new[]{1300,405},new[]{468,846},new[]{1344,840},new[]{768,768}}){
                int w=size[0],h=size[1];
                File.WriteAllBytes(path+name+"-"+w+".png",Preview.Paint(w,h,1,
                    d=>SwordArt.Screen(d,w,h,key,key*dur,dark,0)));
            }
            File.WriteAllBytes(path+name+"-full.png",Preview.Paint(1600,900,1,d=>SwordArt.Screen(d,1600,900,1,dur,dark,0)));
        }
        [STAThread]static int Main(string[] args){
            Panorama.ForceVector=Array.IndexOf(args,"--vector")>=0;
            Panorama.ForceSoftware=Array.IndexOf(args,"--warp")>=0;
            path+=Panorama.ForceVector?"vector-":Panorama.ForceSoftware?"warp-":"gpu-";
            CheckMotion();Timing();Entrance();
            SwordWash.Snapshot=true;
            bool all=Array.IndexOf(args,"--small")<0;
            Study(false,all);Study(true,all);
            Editor(false);Editor(true);Switching();
            Check(Panorama.Ready!=Panorama.ForceVector,"Renderer ready="+Panorama.Ready+" WARP="+Panorama.Software+" "+Panorama.Issue);
            Panorama.Shutdown();return failed;
        }
    }
}
