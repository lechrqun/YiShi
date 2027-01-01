// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
namespace YiShi {
    // Reproducible illustrated walkthrough. Only synthetic UI samples are
    // sent to the on-device models. No desktop captures enter exported media.
    internal static class Film {
        const int W=960,H=600,Fps=30;
        const double k=1.5,ox=48,oy=80,wx=835,wy=291,px=156,py=55,panelScale=.80,endX=931;
        static Result zh,ja;
        static string reply;
        static PaletteFace menu;
        static readonly double[,] Keys={
            {0,714,384},{.31,714,384},{.97,wx,wy},{2.65,wx,wy},
            {3.41,ox+573,oy+314},{4.18,ox+573,oy+314},{4.91,wx,wy},{5.28,wx,wy},
            {5.88,px+610*panelScale,py+133*panelScale},{6.25,px+610*panelScale,py+133*panelScale},{6.89,px+302*panelScale,py+211*panelScale},
            {7.14,px+302*panelScale,py+211*panelScale},{7.7,px+720*panelScale,py+45*panelScale},{8.11,px+720*panelScale,py+45*panelScale},
            {8.75,wx,wy},{9.7,wx,wy},{10.36,px+109*panelScale,py+249*panelScale},{10.75,px+109*panelScale,py+249*panelScale},
            {11.32,px+295*panelScale,py+325*panelScale},{11.64,px+295*panelScale,py+325*panelScale},{12.29,802,410},{13.85,802,410},
            {14.43,wx,wy},{14.67,wx,wy},{15.37,endX,wy},{15.56,endX,wy},{16.13,762,355},
            {17.11,762,355},{17.8,958,wy},{18.11,958,wy},{18.38,endX,wy},{18.67,endX,wy},
            {19.38,wx,wy},{19.6,wx,wy},{20.25,721,384},{20.85,721,384}
        };
        static double Ease(double t){t=Win.Limit(t,0,1);return t*t*(3-2*t);}
        static P PointAt(double t){
            for(int i=1;i<Keys.GetLength(0);i++)if(Keys[i,0]>=t){
                double q=Ease((t-Keys[i-1,0])/(Keys[i,0]-Keys[i-1,0]));
                return new P(Keys[i-1,1]+q*(Keys[i,1]-Keys[i-1,1]),Keys[i-1,2]+q*(Keys[i,2]-Keys[i-1,2]));
            }
            return new P(721,384);
        }
        static void Cursor(D d,double t){
            P p=PointAt(t);d.PushTransform(new TranslateTransform(p.X,p.Y));
            double press=1;
            foreach(double key in new[]{1.15,3.68,5.08,6.04,7.02,7.93,9.08,9.55,10.55,11.52,14.63,18.64}){
                double progress=(t-key)/.35;
                if(progress<0 || progress>=1)continue;
                press=1-.13*Math.Sin(Math.PI*progress);
                d.PushOpacity(.95*(1-progress));
                Ink.Ring(d,null,Ink.Pen(key==5.08 || key==9.55?"FFE6A5":"9498F9",2.6),4+26*Ease(progress));
                d.Pop();
            }
            d.PushTransform(new ScaleTransform(press,press));
            Ink.Shape(d,"M0,0 L2.2,22.7 L7.5,16.4 L12.1,25 L16.3,22.65 L11.7,14.35 L20,14 Z",Brushes.White,Ink.Pen("161C38",1.38));
            d.Pop();d.Pop();
        }
        static void Cast(D d,double t,double start,double draw,double hold,string id){
            double elapsed=t-start;if(elapsed<0 || elapsed>draw+hold+.39)return;
            double u=Win.Limit(elapsed/draw,0,1);
            double bloom=u<1?0:1-Ease((elapsed-draw)/.34);
            double outFade=Ease((elapsed-draw-hold)/.39);
            if(id==Magic.TaoId || id==Magic.InkId){
                SumiPainting.Draw(d,W*.5,H*.5,H*.64/360.0,.68*u+.32*Ease(u),id==Magic.InkId,outFade);
            }else{
                d.PushOpacity(1-outFade);
                Magic.Draw(d,id,W*.5,H*.5,H*.64/360.0,elapsed,u,bloom);d.Pop();
            }
        }
        static string Caption(double t){
            if(t<1.15)return "单击悬浮球，翻译当前屏幕";
            if(t<2.74)return "太极起笔，五行和八卦在屏幕中央连成图";
            if(t<3.23)return "译文显示在原位置";
            if(t<4.85)return "隔着译文，仍然能操作原窗口";
            if(t<6.04)return "右键打开菜单，随时切换语言";
            if(t<7.02)return "选择日语作为译文语言";
            if(t<8.68)return "切换语言后，一式会自动重新翻译";
            if(t<9.55)return "再点一次悬浮球，收起译文";
            if(t<10.55)return "右键打开「外观与贴边」";
            if(t<11.52)return "点击样式，立即应用并预览";
            if(t<14.3)return "二十八宿沿星轨依次点亮";
            if(t<15.65)return "按住左键，把悬浮球拖到屏幕边缘";
            if(t<17.12)return "鼠标移开，悬浮球自动隐去";
            if(t<18.62)return "把鼠标移回原位置，悬浮球就会滑出";
            return "拖离边缘，悬浮球恢复常显";
        }
        static void Draw(D d,double t){
            if(t>=20.8666){DraftPage(d,t-20.8666);return;}
            bool active=t>=2.32 && t<9.08;
            bool jp=t>=7.75 && active;
            bool panel=(t>=5.08 && t<7.93) || (t>=9.55 && t<11.52);
            bool lang=t>=6.04 && t<7.02;
            bool look=t>=10.55 && panel;
            var style=t<11.52?Magic.TaoId:Magic.SkyId;
            Brand.Night(d,W,H);
            Emblem.Draw(d,54,42,25);
            Ink.Txt(d,"一式",74,41.5,18,"FFFFFF",true,k);
            Ink.Line(d,Ink.Pen("6E7496",.8),127,34,127,49);
            Ink.Txt(d,"本地屏幕翻译",143,42,14,"BFC9E8",false,k);
            Ink.Txt(d,"本地示例  ·  操作演示",772,42,12.5,"BFC9E8",false,k);
            d.PushTransform(new TranslateTransform(ox,oy));
            for(int j=0;j<11;j++)Ink.Rounded(d,new Rect(-j*.7,5-j*.24,664+j*1.4,436+j*.93),14+j*.6,Ink.B("0F000211"),null);
            d.PushClip(new RectangleGeometry(new Rect(0,0,664,436),15,15));
            DemoScene.Draw(d,false,k);
            if(t>=3.68){
                double u=Ease((t-3.68)/.21);
                Ink.Rounded(d,new Rect(550,303,43,23),12,Ink.B("6058C9"),null);
                Ink.Dot(d,Brushes.White,562+19*u,314.5,8);
            }
            if(active){
                d.PushOpacity(Ease((t-2.32)/.095));
                d.PushTransform(new ScaleTransform(1/k,1/k));
                TranslationFace.Draw(d,jp?ja:zh,false);d.Pop();d.Pop();
            }
            d.Pop();Ink.Rounded(d,new Rect(0,0,664,436),15,null,Ink.Pen("516984CB",1.1));d.Pop();
            Cast(d,t,1.15,1.17,.18,Magic.TaoId);
            Cast(d,t,7.02,.73,.075,Magic.TaoId);
            Cast(d,t,11.52,1.62,.64,Magic.SkyId);
            P cursor=PointAt(t);
            double at=wx+(endX-wx)*(Ease((t-14.67)/.70)-Ease((t-18.67)/.71));
            double reveal=1-Ease((t-16.49)/.255)+Ease((t-17.73)/.19);
            bool busy=(t>=1.15 && t<2.32) || (t>=7.02 && t<7.75);
            if(reveal>0){
                double dist=(cursor-new P(at,wy)).Length;
                d.PushOpacity(reveal);
                double turn=Win.Limit((t-2.32)/.41,0,1)-Win.Limit((t-7.02)/.29,0,1)+Win.Limit((t-7.75)/.41,0,1)-Win.Limit((t-9.08)/.29,0,1);
                Magic.SwitchIcon(d,style,at+47*(1-reveal),wy,1,turn,dist<30?1:0,t,busy?1:0);
                d.Pop();
            }
            if(reveal<1){
                d.PushOpacity(1-reveal);d.PushTransform(new TranslateTransform(W-11,wy-28));
                HandleArt.Paint(d,11,56,"right");d.Pop();d.Pop();
            }
            if(panel){
                menu.Opt.Target=t<7.02?"zh":"ja";menu.Page=lang?"dst":look?"look":"";
                menu.Opt.Style=style;menu.Translating=active;menu.Status=busy?"翻译中":active?"译文已显示":"本地翻译";
                d.PushTransform(new TranslateTransform(px,py));
                d.PushOpacity(Ease((t-(t<9?5.08:9.55))/.12));
                d.PushTransform(new ScaleTransform(panelScale,panelScale));
                menu.Paint(d,PaletteFace.W,PaletteFace.H,k*panelScale);
                if(lang && t>6.74)Ink.Rounded(d,new Rect(221,171,164,80),11,null,Ink.Pen("5691F9",1.6));
                if(look && t>11.2)Ink.Rounded(d,new Rect(231,305,159,42),9,null,Ink.Pen("5691F9",1.6));
                d.Pop();
                d.Pop();d.Pop();
            }
            Cursor(d,t);Ink.Center(d,Caption(t),W*.5,557,17,"ECF0FE",true,k);
        }
        static void DraftPage(D d,double t){
            Brand.Night(d,W,H);
            Emblem.Draw(d,54,42,25);
            Ink.Txt(d,"一式",74,41.5,18,"FFFFFF",true,k);
            Ink.Line(d,Ink.Pen("6E7496",.8),127,34,127,49);
            Ink.Txt(d,"输入翻译",143,42,14,"BFC9E8",false,k);
            Ink.Txt(d,"模拟输入框  ·  本地模型实测译文",706,42,12.5,"BFC9E8",false,k);
            bool enabled=t>=1.38 && t<8.87,ready=t>=5.3 && t<7.23;
            bool undo=t>=7.23;
            string hint=t<1.38?"先点进要使用的聊天输入框":t<2.55?"按 Ctrl + Alt + I，仅在这个窗口开启":
                t<3.95?"用中文打字":t<5.3?"停笔 1.35 秒后，自动原位替换":
                t<7.23?"核对译文，确认后由你发送":t<8.87?"按 Ctrl + Alt + U，恢复刚才的原文":"再按 Ctrl + Alt + I，关闭输入翻译";
            string state=!enabled?"未开启":ready?"已替换 · 等你发送":undo?"已还原原文":t<4.02?"仅当前窗口":"等待停笔";
            Ink.Rounded(d,new Rect(94,133,770,329),24,Ink.B("F4F6F8"),null);
            Ink.Txt(d,"消息草稿",128,174,19,"1F2A33",true,k);
            Ink.Txt(d,"简体中文  →  英语",247,174,14.7,"435665",false,k);
            Ink.Dot(d,Ink.B(enabled?"158775":"9AABB4"),604,174,4);
            Ink.Txt(d,state,620,174,14.6,"315358",false,k);
            Ink.Rounded(d,new Rect(125,214,653,133),14,Brushes.White,Ink.Pen(enabled?"56A497":"919BB6",1.35));
            const string msg="我马上就到。";
            string value=ready?reply:msg.Substring(0,Win.Clamp((int)((t-2.37)*3.66),0,msg.Length));
            var words=Ink.Words(value,26,Ink.B("1A242E"),false,k);
            d.DrawText(words,new P(153,269-words.Height/2));
            if(((int)(t*2.7)%2)==0)Ink.Line(d,Ink.Pen("497F99",1.6),156+words.Width,252,156+words.Width,285);
            Magic.Button(d,Magic.TaoId,821,280,1,false,0,t,0);
            if(enabled){
                Ink.Dot(d,Ink.B("111720"),804,295,7.7);Ink.Dot(d,Ink.B("ACEEE0"),804,295,6.6);
                Ink.Line(d,Ink.Pen("13272B",2),801,298,807,292);
            }
            Ink.Rounded(d,new Rect(127,380,153,43),10,Ink.B("23334F"),null);
            Ink.Center(d,ready||t>=7.23&&t<8.87?"Ctrl + Alt + U":"Ctrl + Alt + I",204,401,15.2,"F1F5FF",true,k);
            Ink.Txt(d,ready||t>=7.23&&t<8.87?"还原原文":"开启或关闭",303,401,14.5,"465C6D",false,k);
            Ink.Txt(d,"切换窗口时暂停，不会自动发送",529,401,14.5,"4A6176",false,k);
            Ink.Center(d,hint,W*.5,550,18,"ECF0FE",true,k);
        }
        static void Sequence(D d,double t){
            d.DrawRectangle(Ink.B("171B24"),null,new Rect(0,0,1400,1026));
            double p=Win.Limit(t/2.31,0,1);
            double outFade=Ease((t-3.52)/.675);
            double show=Win.Limit((t-2.31)/.5,0,1)-Win.Limit((t-3.70)/.46,0,1);
            for(int i=0;i<Magic.ClassicStyles.Length;i++){
                string id=Magic.ClassicStyles[i];double x=i>=10?(i-9.5)*1400/3:140+280*(i%5),y=i>=10?144:482+338*(i/5);
                if(Magic.FullScene(id))Gallery.Miniature(d,id,x,y,.796,p,t,outFade,550,311);
                else if(Magic.BladeTheme(id)){
                    d.PushClip(new RectangleGeometry(new Rect(x-137,y-139,274,271),13,13));
                    SwordArt.Draw(d,x,y,.79,SwordArt.Cue(id==Magic.RiftId,p),t,id==Magic.RiftId,outFade);
                    d.Pop();
                }
                else if((id==Magic.TaoId || id==Magic.InkId) && p>0)
                    SumiPainting.Draw(d,x,y,.794,.68*p+.32*Ease(p),id==Magic.InkId,outFade);
                else{
                    d.PushOpacity(1-outFade);
                    Magic.Draw(d,id,x,y,.796,t,p,p<1?0:1-Ease((t-2.31)/.36));
                    d.Pop();
                }
                Magic.SwitchIcon(d,id,x-56,y+154,.925,show,0,t,0);
                Ink.Txt(d,Magic.StyleName(id),x-17,y+153,17.5,"F6F0DB",true,1);
            }
        }
        static void Render(string ffmpeg,bool loop){
            int w=loop?1400:1440,h=loop?1026:900,fps=loop?15:Fps,n=loop?64:919;
            int dpi=loop?96:144;
            string encoding=loop?@"-filter_complex ""scale=1190:872:flags=lanczos,split[a][b];[a]palettegen=max_colors=196:stats_mode=full:reserve_transparent=1[p];[b][p]paletteuse=dither=none:diff_mode=rectangle"" -loop 0 -y docs/styles.gif"
                :"-c:v libx264 -threads 4 -crf 16 -preset veryfast -pix_fmt yuv420p -movflags faststart -y docs/demo.mp4";
            var cmd=new ProcessStartInfo(ffmpeg,"-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size "+w+"x"+h+" -framerate "+fps+" -i pipe:0 -an "+encoding)
                {CreateNoWindow=true,RedirectStandardInput=true,UseShellExecute=false};
            using(var proc=Process.Start(cmd)){
                var bmp=new RenderTargetBitmap(w,h,dpi,dpi,PixelFormats.Pbgra32);
                byte[] pixels=new byte[w*h*4];
                for(int i=0;i<n;i++){
                    var v=new DrawingVisual();
                    using(var d=v.RenderOpen()){
                        if(loop)Sequence(d,i/(double)fps);else Draw(d,i/(double)fps);
                    }
                    bmp.Render(v);bmp.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                    if(!loop && new[]{69,131,199,248,340,396,506,552,711,827}.Contains(i))
                        File.WriteAllBytes("tests/frame"+i+".png",Preview.Bytes(bmp));
                }
                proc.StandardInput.Close();proc.WaitForExit();
                if(proc.ExitCode!=0)throw new InvalidOperationException("Video encoder failed.");
            }
        }
        [STAThread]static void Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            SumiPainting.Prepare();SumiPainting.Snapshot=true;MoonTide.Snapshot=false;
            if(args.Length>1 && args[1]=="--styles"){Render(args[0],true);return;}
            menu=new PaletteFace(new Options());for(int i=1;i<=7;i++)menu.Keys.Add(i);
            var frame=Proof.FrameFromPng(Preview.Paint(DemoScene.W,DemoScene.H,k,d=>DemoScene.Draw(d,false,k)));
            using(var engine=new LocalEngine()){
                var pipe=new Pipeline(engine);
                reply=engine.Draft("我马上就到。","zh","en");
                zh=pipe.Translate(frame,"en","zh",false,CancellationToken.None,null);
                ja=pipe.Translate(frame,"en","ja",false,CancellationToken.None,null);
                Console.WriteLine(String.Join(" / ",zh.Labels.Select(r=>r.Value)));
                Console.WriteLine(String.Join(" / ",ja.Labels.Select(r=>r.Value)));
            }
            Render(args[0],true);
            Render(args[0],false);
        }
    }
}
