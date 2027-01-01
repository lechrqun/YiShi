// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DC=System.Windows.Media.DrawingContext;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        internal BitmapSource Snapshot(string message){
            StudioProof.Layout(root,W,H);
            Notice(message);
            StudioProof.Layout(root,W,H);
            var snap=new RenderTargetBitmap(792,1008,144,144,PixelFormats.Pbgra32);
            snap.Render(root);snap.Freeze();return snap;
        }
        internal void ShowSample(SpokenLine a,SpokenLine b){
            opt.HearVoice=1;
            ProofCaption(a);ProofCaption(b);
        }
        internal void CorrectForDemo(SpokenLine item){Correct(item);}
        internal void SlowSample(){opt.HearVoice=0;opt.HearSlow=true;}
        internal void Example(){opt.HearSlow=false;Target(2);}
        internal void SampleResponse(Reply response,byte[] fixture){
            clip=fixture;
            feedback="识别到  “"+response.heard+"”\n匹配 "+response.matched+" / "+response.count;
            DrawPage();StudioProof.Layout(root,W,H);page.ScrollToEnd();
        }
    }

    // Example recordings come from the shipped local Kokoro voices. The
    // rendered WPF controls use sample lines. Nothing is captured or sent.
    internal static class VoiceFilm {
        sealed class Scene {
            internal string title,description,quote,translation,tag;
            internal BitmapSource panel;
            internal double start,end,voiceStart,length;
            internal double[] peaks;
        }
        const int W=1440,H=900,Fps=30,Rate=24000,N=96;
        const double X=82;
        static readonly List<Scene> shots=new List<Scene>();
        static readonly MemoryStream sound=new MemoryStream();
        static Wave Speech(LocalEngine engine,string value,string code,int speaker=0,double speed=1){
            var result=engine.Say(value,code,speaker,speed);
            if(result.Rate!=Rate)throw new InvalidDataException();
            return result;
        }
        static void Add(string title,string description,string quote,string translation,string tag,BitmapSource face,Wave wave){
            var item=new Scene{title=title,description=description,quote=quote,translation=translation,tag=tag,panel=face};
            item.start=sound.Length/(2.0*Rate);
            sound.Write(new byte[Rate*2],0,Rate*2);
            item.voiceStart=item.start+1;
            item.length=wave.Pcm.Length/(2.0*Rate);
            sound.Write(wave.Pcm,0,wave.Pcm.Length);
            item.peaks=new double[N];
            int samples=wave.Pcm.Length/2;
            for(int j=0;j<N;j++){
                int lo=samples*j/N,hi=samples*(j+1)/N;
                double energy=0;
                for(int k=lo;k<hi;k++){
                    double value=BitConverter.ToInt16(wave.Pcm,k*2)/32768.0;energy+=value*value;
                }
                item.peaks[j]=Math.Min(1,Math.Pow(energy/Math.Max(1,hi-lo),.30)*2.70);
            }
            double span=Math.Max(4.35,item.length+2.08);
            int tail=2*(int)Math.Round((span-item.length-1)*Rate);
            sound.Write(new byte[tail],0,tail);
            item.end=sound.Length/(2.0*Rate);shots.Add(item);
        }
        static void Prepare(Studio room){
            using(var voice=new LocalEngine()){
                var station=new SpokenLine{Side=2,heard="Could you tell me how to get to the train station?",
                    translated="能告诉我怎么去火车站吗？",From="en",To="zh"};
                var ask=new SpokenLine{Side=0,heard="Would you mind speaking a little more slowly?",
                    translated="能麻烦你说慢一点吗？",From="en",To="zh"};
                var answer=new SpokenLine{Side=1,heard="当然，我再说一遍。",translated="Of course. Let me say that again.",From="zh",To="en"};
                room.ProofPage(0);
                Add("听电影里的对白","右键选「影视字幕」，选电脑声音。\n已有字幕时，也能只框住字幕区域。",
                    station.heard,station.translated,"英语   /   女声   /   常速",room.Snapshot("字幕示例 · 电脑声音也会包含其他应用"),
                    Speech(voice,station.heard,"en"));
                room.ShowSample(ask,answer);
                Add("分清是谁在说话","对方的声音和你的麦克风分开识别。\n开启前，请先征得对方同意。",
                    ask.heard,ask.translated,"英语   /   对方说的话",room.Snapshot("通话示例 · 识别出原话后，核对两边的译文"),
                    Speech(voice,ask.heard,"en"));
                room.CorrectForDemo(answer);
                Add("核对后，再点朗读","改好原话可以重新翻译，也能直接改译文。\n通话软件要接入所选输出，对方才能听到。",
                    answer.translated,answer.heard,"英语   /   男声   /   译文",room.Snapshot("点击才会播放，不会自动送入通话"),
                    Speech(voice,answer.translated,"en",1));
                room.SlowSample();room.TestWord(ask,"would you mind");
                Add("点词看用法","点原句里的词或短语，听清怎么说。\n把 mind 后的动词换成 opening 试试。",
                    "Would you mind …?","能麻烦你……吗？","英语   /   女声   /   慢速",room.Snapshot("慢速 0.8× · 点选词语，听清短语里的连读"),
                    Speech(voice,"Would you mind?","en",0,.8));
                room.Example();
                string example="Would you mind opening the window?";
                var line=Speech(voice,example,"en");
                Add("换个场景，再说一遍","切到「例句」听一遍，再点「跟读例句」。\n只有你按下跟读，才会打开麦克风。",
                    example,"能麻烦你开一下窗吗？","英语   /   女声   /   例句",room.Snapshot("听读示范 · 练习前请检查跟读麦克风"),line);
                var response=voice.Practice(example,SoundProof.Resample(line),"en");
                if(response.count<=0 || response.matched<4)throw new Exception("No example response");
                room.SampleResponse(response,SoundProof.Resample(line));
                Add("对照文字，回听发音","跟读结束后对照识别结果，点「听自己」回放。\n这里用合成例句做了跟读测试。",
                    "能麻烦你开一下窗吗？",example,"普通话   /   女声   /   例句释义",room.Snapshot("匹配的是识别到的文字，发音请回听对照"),
                    Speech(voice,"能麻烦你开一下窗吗？","zh"));
            }
        }

        static double S(double q){q=Win.Limit(q,0,1);return q*q*(3-2*q);}
        static void Lines(DC d,string s,double y,double size,double pitch,string color,bool bold){
            var label=Ink.Words(s,size,Ink.B(color),bold,1);
            label.MaxTextWidth=583;label.LineHeight=pitch;
            d.DrawText(label,new Point(X,y));
        }
        static void Panel(DC d,double time){
            d.DrawRectangle(Ink.Fade(.55,"0B1420","111C2A","101724"),null,new Rect(0,0,W,H));
            d.DrawEllipse(Ink.Radial(.5,.5,"3062AF9E","170B3B48","000D1823"),null,new Point(870,174),770,628);
            Emblem.Draw(d,X+18,88,39);
            Ink.Txt(d,"一式",X+53,88,25,"EFF7F8",true,1);
            Ink.Line(d,Ink.Pen("4F6872",1),X+128,76,X+128,101);
            Ink.Txt(d,"本地语音演示",X+152,88,20,"B4C7D9",false,1);
            int index=shots.FindIndex(s=>time<s.end);if(index<0)index=shots.Count-1;
            Scene item=shots[index];
            double pos=time-item.start;
            double intro=S(pos/.30),outro=S((item.end-time)/.28);
            double played=Win.Limit((time-item.voiceStart)/item.length,0,1);
            for(int i=0;i<shots.Count;i++){
                double l=X+i*52,y=179;
                Ink.Line(d,Ink.Pen("405563",3),l,y,l+40,y);
                if(i>index)continue;
                double k=i<index?1:Win.Limit(pos/(item.end-item.start),0,1);
                Ink.Line(d,Ink.Pen(U.Accent,3),l,y,l+40*k,y);
            }
            Ink.Txt(d,"0"+(index+1)+"    /    0"+shots.Count,X+328,178,16,"B3C7D8",false,1);
            d.PushOpacity(Math.Min(intro,outro));
            d.PushTransform(new TranslateTransform(0,13*(1-intro)-9*(1-outro)));
            Ink.Txt(d,item.title,X,255,44,"F0F4FA",true,1);
            Lines(d,item.description,313,21.4,35,"B4C5D7",false);
            Ink.Line(d,Ink.Pen("314655",1),X,429,X+573,429);
            Ink.Txt(d,item.tag,X,478,18,U.Accent,true,1);
            Lines(d,item.quote,517,30.5,41,U.Main,true);
            Lines(d,item.translation,610,19.6,30,U.Soft,false);
            for(int i=0;i<N;i++){
                double u=i/(double)(N-1),v=played-u;
                double h=3+item.peaks[i]*36*(1+.26*Math.Exp(-v*v*410));
                var color=played==0 || v<0?"394F62":v<.016?"F9FCFB":"85D1BB";
                Ink.Rounded(d,new Rect(X+i*6,718-h,3.5,2*h),1.72,Ink.B(color),null);
            }
            double tx=756,ty=72;
            Ink.Rounded(d,new Rect(tx-3,ty-2,600,766),28,Ink.B("46050C14"),null);
            d.DrawImage(item.panel,new Rect(tx,ty,594,756));
            d.Pop();d.Pop();
            Ink.Txt(d,"本片语音均由 AI 合成     ·     使用独立样例",X,815,17.4,"9EB3C4",false,1);
        }
        [STAThread]static int Main(string[] args){
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var room=new Studio(new Options());
            try{Prepare(room);}finally{room.Close();}
            if(!Directory.Exists("tests/state"))Directory.CreateDirectory("tests/state");
            string path="tests/state/YiShi-demo-"+Guid.NewGuid().ToString("N")+".wav";
            try{
                SoundProof.Wav(path,new Wave(sound.ToArray(),Rate));
                int n=(int)Math.Ceiling(shots.Last().end*Fps);
                string cmd="-hide_banner -loglevel error -y -f rawvideo -pix_fmt bgra -video_size "+W+"x"+H+
                    " -framerate "+Fps+" -i pipe:0 -i "+path+
                    " -c:v libx264 -threads 4 -crf 17 -preset veryfast -pix_fmt yuv420p -c:a aac -b:a 112k -ar 48000 -movflags faststart docs/voice.mp4";
                var frame=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
                byte[] raw=new byte[W*H*4];
                using(var pipe=Process.Start(new ProcessStartInfo(args[0],cmd){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true})){
                    for(int i=0;i<n;i++){
                        var v=new DrawingVisual();double t=i/(double)Fps;
                        using(var d=v.RenderOpen())Panel(d,t);
                        frame.Render(v);frame.CopyPixels(raw,W*4,0);
                        pipe.StandardInput.BaseStream.Write(raw,0,raw.Length);
                        if(shots[3].voiceStart+.64<=t && t<shots[3].voiceStart+.64+1.0/Fps)
                            File.WriteAllBytes("docs/voice.png",Preview.Bytes(frame));
                    }
                    pipe.StandardInput.Close();pipe.WaitForExit();
                    Console.WriteLine("Voice film: "+n+" frames, "+shots.Count+" local AI samples, encoder "+pipe.ExitCode);
                    return pipe.ExitCode;
                }
            }finally{if(File.Exists(path))File.Delete(path);}
        }
    }
}
