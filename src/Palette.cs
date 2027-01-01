// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // The menu stays out of the foreground so opening a control cannot
    // change the chat window, selection or IME composition underneath it.
    internal sealed partial class PaletteFace:Canvas {
        internal const int W=766,H=590;
        const double L=221;
        double wide,tall,dx,dy,extra;
        internal double Shift {get{return Page=="look"?wide/2:0;}}
        double R {get{return 729+extra;}}
        double C {get{return 508+extra;}}
        void Offset(DC d,double x,double y){
            d.PushTransform(new TranslateTransform(x,y));dx=x;dy=y;
        }
        void ResetOffset(DC d){d.Pop();dx=dy=0;}
        const string TextInk="20262F",Secondary="626C78",Quiet="737E8D",
            Edge="E5E8ED",Blue="226AD9",Green="26B768",White="FFFFFF";
        public Options Opt;
        public bool Translating,Region,Writing,CanUndo,Paused;
        internal bool Cartoon,Album;
        public string WriteStatus="未开启",Status="本地翻译",Page="";
        public readonly HashSet<int> Keys=new HashSet<int>();
        public Action<string> Command;
        internal Action OpenSearch,CloseSearch;
        internal Action<string> Navigate,FrameCommand;
        internal string Pane="";
        internal static bool Tool(string id){return id=="learn" || id=="film" || id=="call";}
        internal string Query="";
        internal int Highlight;
        string hot="",down="",returnTo="";
        double dpi=1,scale=1;
        readonly Dictionary<string,Rect> hits=new Dictionary<string,Rect>();
        readonly List<string> order=new List<string>();
        internal readonly Dictionary<string,string> Labels=new Dictionary<string,string>();
        static readonly string[] nav={"screen","writing","look","film","call","learn"};
        static readonly string[] names={"屏幕翻译","输入翻译","外观与贴边","影视字幕","通话翻译","点词跟读"};
        static readonly double[] centers={175,202,380,254,281,308};
        static readonly string[] tints={"347FF0","7162E4","A056D8","ED6055","19AC87","E99A2E","657898","778492"};
        static readonly string[] glyphs={
          "M-7,-6 L7,-6 7,4 -7,4 Z M0,4 L0,7 M-4,7 L4,7",
          "M-6,-6 L6,-6 M-6,-6 L-6,-3 M6,-6 L6,-3 M0,-6 L0,6 M-3,6 L3,6",
          "M-2,1 Q0,-2 5,-6 Q8,-8 7,-5 Q2,2 1,3 Z M-2,1 C-8,1 -4,5 -7,6 Q0,8 1,3",
          "M-7,-5 L7,-5 7,5 -7,5 Z M-1.3,-2.1 L2,0 -1.3,2.1 Z M-4,7 L4,7",
          "M-7,-1 L-7,2 M-3.5,-5 L-3.5,5 M0,-7 L0,7 M3.5,-4 L3.5,4 M7,-2 L7,1",
          "M0,-4 Q-3,-7 -7,-5 L-7,5 Q-3,4 0,6 Q3,4 7,5 L7,-5 Q3,-7 0,-4 L0,6",
          "M-8,-5.5 L8,-5.5 8,5.5 -8,5.5 Z M-4.8,-2 L-4.5,-2 M-1.6,-2 L-1.3,-2 M1.6,-2 L1.9,-2 M4.6,-2 L4.9,-2 M-4,1.8 L4,1.8",
          "M0,-7 A7,7 0 1 1 -.01,-7 M-1,0 L0,0 0,3.5 M-1,3.5 L1,3.5 M0,-3.4 L0,-3.1"};
        static readonly int[] themeOrder={10,11,12,8,9,7,6,4,5,2,3,0,1};
        internal static readonly string[] actionNames={"翻译或收起译文","框选翻译区域","收边或找回悬浮球","打开或关闭设置","开启或关闭输入翻译","恢复输入原文","打开兼容译写","保存译文截图","选取译文复制"};
        internal static readonly Rect FindRect=new Rect(25,80,161,34);
        internal double Ratio {get{return scale;}}
        internal bool Finding {get{return Page=="find";}}
        internal string ActiveKey {get{return hot;}}
        public PaletteFace(Options options){
            Opt=options;StudioUI.Configure(Opt.ToolsTheme);PickCollection();
            Loaded+=delegate{UpdateTargets();};
            MouseMove+=delegate(object o,MouseEventArgs e){Hover(e.GetPosition(this));};
            MouseLeave+=delegate{EndLookPreview();hot=down="";InvalidateVisual();};
            IsVisibleChanged+=delegate{if(!IsVisible)EndLookPreview();};
        }
        internal void Hover(P point){
            string key=Hit(point);
            if(hot==key)return;
            hot=key;Cursor=key==""?Cursors.Arrow:key=="find"?Cursors.IBeam:Cursors.Hand;
            TryLookPreview(key);
            InvalidateVisual();
        }
        internal string Hit(P point){
            point=new P(point.X/scale,point.Y/scale);
            foreach(string key in order)if(hits[key].Contains(point))return key;
            return "";
        }
        internal Rect Target(string key){
            Rect r;
            if(!hits.TryGetValue(key,out r))return Rect.Empty;
            return new Rect(r.X*scale,r.Y*scale,r.Width*scale,r.Height*scale);
        }
        internal void Press(P point,bool up){
            string key=Hit(point);hot=key;
            if(!up)down=key;
            else{
                bool ok=down==key && key!="";
                down="";
                if(ok)Dispatch(key);
            }
            InvalidateVisual();
        }
        void Zone(string key,Rect r,string label){
            r.Offset(dx,dy);hits[key]=r;order.Add(key);Labels[key]=label;
        }
        public void Reset(){
            EndLookPreview();
            Page=hot=down=Query=returnTo="";Highlight=0;PickCollection();
            if(sliding!=""){BeginAnimation(SwitchPhaseProperty,null);sliding="";}
            InvalidateVisual();
        }
        // Animate a single short change. No timer or animation remains
        // when the switch settles or the control panel is dismissed.
        static readonly DependencyProperty SwitchPhaseProperty=DependencyProperty.Register(
            "SwitchPhase",typeof(double),typeof(PaletteFace),
            new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
        string sliding="";
        double Phase {get{return (double)GetValue(SwitchPhaseProperty);}}
        bool SwitchOn(string id){
            return id=="holidaySound"?Opt.HolidayMusic:id=="edge"?Opt.AutoHide:id=="dark"?Opt.Dark:id=="follow"?Opt.Follow:Opt.Precision;
        }
        void SetSwitch(string key){
            bool was=SwitchOn(key);
            double from=sliding==key?Phase:was?1:0;
            if(Command!=null)Command(key);
            bool active=SwitchOn(key);
            if(was==active)return;
            BeginAnimation(SwitchPhaseProperty,null);
            sliding="";SetValue(SwitchPhaseProperty,active?1.0:0.0);
            if(!IsVisible || !SystemParameters.ClientAreaAnimation || Opt.Motion=="off")return;
            sliding=key;
            BeginAnimation(SwitchPhaseProperty,new DoubleAnimation(from,active?1:0,TimeSpan.FromMilliseconds(138)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
            });
        }
        internal string restoredQuery;
        string lastToolQuery;
        int lastToolHit;
        internal void RestoreToolSearch(){
            if(lastToolQuery==null)return;
            string search=lastToolQuery;int hit=lastToolHit;lastToolQuery=null;
            restoredQuery=search;Dispatch("find");restoredQuery=null;Find(search);Highlight=Math.Max(0,Math.Min(hit,Found.Count-1));InvalidateVisual();
        }
        public void Dispatch(string key){
            if(Tool(key)||key.StartsWith("jump.")&&Tool(key.Substring(5))){
                if(!Tool(Pane)){lastToolQuery=Finding?Query:null;lastToolHit=Highlight;}
            }else if(!Tool(Pane)&&key!="maximize"&&key!="minimize")lastToolQuery=null;
            if(key=="maximize"||key=="minimize"){if(FrameCommand!=null)FrameCommand(key);return;}
            if(Pane!="" && Navigate!=null)Navigate(key);
            EndLookPreview();
            if(key=="find"){
                if(!Finding){returnTo=Page;Find("");}
                Page="find";Highlight=0;
                if(OpenSearch!=null)OpenSearch();InvalidateVisual();return;
            }
            if(Finding){
                if(CloseSearch!=null)CloseSearch();
                Page=returnTo;Query="";Highlight=0;
                if(key=="previous")key="";
            }
            if(key.StartsWith("jump.")){
                key=key.Substring(5);
                Album=Friends.HasAlbum && (key=="album" || key=="albumIcons");
                if(Album){Meadow=Cartoon=false;Page=key=="album"?"look":"faces";}
                else if(key=="cute" || key=="cuteIcons"){Meadow=false;Cartoon=true;Page=key=="cute"?"look":"faces";}
                else if(key=="meadow" || key=="meadowIcons"){Meadow=true;Cartoon=false;Page=key=="meadow"?"look":"faces";}
                else if(key=="look" || key=="faces"){Meadow=false;Cartoon=false;Page=key;}
                else if(key=="film" || key=="call" || key=="learn" || key=="resources" || key=="help" || DeskPanel.IsDesk(key)){if(Command!=null)Command(key);}
                else Page=key=="screen"?"":key;
            }else if(key=="previous")Page=Page=="faces"?"look":Page=="wsrc"||Page=="wdst"?"writing":"";
            else if(key=="holidaySound" || key=="edge" || key=="precise" || key=="follow" || key=="dark")SetSwitch(key);
            else if(key=="screen")Page="";
            else if(key=="tab.traditional" || key=="tab.cartoon" || key=="tab.meadow" || (Friends.HasAlbum && key=="tab.album")){
                Album=key=="tab.album";
                Meadow=key=="tab.meadow";Cartoon=key=="tab.cartoon";
            }
            else if(key=="look" || key=="lookCard"){
                if(key=="lookCard")PickCollection();
                Page="look";
            }
            else if(key=="writing" || key=="faces" || key=="src" || key=="dst" || key=="wsrc" || key=="wdst")Page=key;
            else if(key!=""){
                string action=key;
                if(key.StartsWith("lang.")){
                    action=Page+"."+key.Substring(5);Page=Page=="wsrc"||Page=="wdst"?"writing":"";
                }
                if(Command!=null)Command(action);
            }
            hot=down="";InvalidateVisual();
        }
        void Fill(DC d,Rect r,double radius,string fill,string line=null){
            Ink.Rounded(d,r,radius,Ink.B(Surface(fill)),line==null?null:Ink.Pen(Surface(line),.85));
        }
        void Label(DC d,string value,double x,double cy,double size,string colour=TextInk,bool bold=false,double width=0){
            string label=(value=="一式"||x<53&&value!=null&&value.Length==1||Finding&&value==Query)?value:I18n.T(value);
            if(I18n.Localized){
                if(x>=62 && x<70 && cy>117)width=119;
                if(x==32 && cy>=120)width=150;
                if(x>=645 && cy<55)width=40;
                if(width==0 && x>208)width=Math.Max(32,R-x-6);
            }
            var t=Ink.Words(label??"",size,Ink.B(Letter(colour)),bold,dpi);
            if(I18n.Localized && width>0 && t.Width>width)
                t=Ink.Words(label,Math.Max(10,Math.Min(size,size*width/t.Width)),Ink.B(Letter(colour)),bold,dpi);
            if(width>0){t.MaxTextWidth=width;t.MaxLineCount=1;t.Trimming=TextTrimming.CharacterEllipsis;}
            d.DrawText(t,new P(x,cy-t.Height*.5));
        }
        void Mid(DC d,string text,double x,double cy,double size,string colour=TextInk,bool bold=false,double width=0){
            string label=I18n.T(text);
            if(I18n.Localized && width>0){
                var f=Ink.Words(label,size,Ink.B(Letter(colour)),bold,dpi);
                if(f.Width>width){
                    f=Ink.Words(label,Math.Max(9.5,size*width/f.Width),Ink.B(Letter(colour)),bold,dpi);
                    f.MaxTextWidth=width;f.MaxLineCount=1;f.Trimming=TextTrimming.CharacterEllipsis;
                    d.DrawText(f,new P(x-width/2,cy-f.Height/2));return;
                }
            }
            Ink.Center(d,label,x,cy,size,Letter(colour),bold,dpi);
        }
        void Glyph(DC d,string path,double x,double y,string colour,double weight=1.45,double size=1){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(size,size));
            Ink.Shape(d,path,null,Ink.Pen(Letter(colour),weight));d.Pop();d.Pop();
        }
        void Divider(DC d,double x,double y,double right,string tint="EBEDF0"){
            Ink.Line(d,Ink.Pen(Surface(tint),1),x,y,right,y);
        }
        void Card(DC d,double y,double h){Fill(d,new Rect(L,y,C,h),13,White,Edge);}
        internal bool BallHidden;
        bool Over(string id){return hot==id || down==id;}
        void HoverZone(DC d,string key,Rect r,string label,double radius=8){
            Zone(key,r,label);
            if(Over(key))Fill(d,r,radius,down==key?"E4EAF2":"F2F5F9");
        }
        void Arrow(DC d,double x,double y,bool downArrow=false){
            Glyph(d,downArrow?"M-4,-2 L0,2 4,-2":"M-2,-4 L2,0 -2,4",x,y,"83909F",1.55);
        }
        void Badge(DC d,int i,double x,double y){
            Fill(d,new Rect(x-11.5,y-11.5,23,23),6.5,tints[i]);
            Glyph(d,glyphs[i],x,y,White,1.52,.91);
        }
        void Segments(DC d,string[] ids,string[] texts,int picked,double x,double y,double width,double height){
            double step=(width-6)/ids.Length;
            Fill(d,new Rect(x,y,width,height),9,"EBEEF3");
            for(int i=0;i<ids.Length;i++){
                Rect r=new Rect(x+3+i*step,y+3,step,height-6);
                bool active=picked==i;
                Zone(ids[i],r,texts[i]);
                if(active){
                    Fill(d,new Rect(r.X,r.Y+1,r.Width,r.Height),6,"D6DBE1");
                    Fill(d,r,6,down==ids[i]?"F7FAFD":White,"DCE1E8");
                }else if(Over(ids[i]))Fill(d,r,6,down==ids[i]?"DAE0E8":"F6F8FB");
                Mid(d,texts[i],r.X+r.Width*.5,r.Y+r.Height*.5,13,active?TextInk:Secondary,active,r.Width-7);
            }
        }
        void SwitchRow(DC d,string id,string name,string hint,bool enabled,double y){
            HoverZone(d,id,new Rect(L+6,y-29,C-12,58),name,9);
            Label(d,name,L+19,y-10,14.5);
            Label(d,hint,L+19,y+11,12,Secondary,false,406);
            DrawSwitch(d,id,enabled,R-58,y);
        }
        void DrawSwitch(DC d,string id,bool enabled,double x,double y){
            double phase=sliding==id?Phase:enabled?1:0;
            Rect track=new Rect(x,y-11,39,22);
            if(phase<1)Fill(d,track,11,Over(id)?"ADB7C4":"C8CFD7");
            if(phase>0){
                d.PushOpacity(phase);Fill(d,track,11,Over(id)?"20A95C":Green);d.Pop();
            }
            double cx=x+11+17*phase;
            Ink.Dot(d,Ink.B("24343A50"),cx,y+.9,8.6);
            Ink.Dot(d,Ink.B(White),cx,y,down==id?7.7:8.5);
        }
        void Button(DC d,string key,string text,Rect r,bool primary=false,bool enabled=true,string symbol=null){
            if(enabled)Zone(key,r,text);
            string fill=!enabled?"F2F3F6":primary?(down==key?"1956B1":Over(key)?"1E60C9":"2973E5"):
                down==key?"DCE3EB":Over(key)?"E6EBF2":"EFF2F6";
            string fg=!enabled?"939CAA":primary?White:"354050";
            Fill(d,r,9,fill);
            double x=r.X+r.Width*.5,y=r.Y+r.Height*.5;
            if(symbol!=null){Glyph(d,symbol,x-10-7*text.Length,y,fg,1.6);x+=11;}
            Mid(d,text,x,y,13.7,fg,primary,r.Width-(symbol==null?12:32));
        }

        string Current(){
            if(Pane!="")return Pane;
            if(Page=="wsrc" || Page=="wdst")return "writing";
            if(Page=="faces")return "look";
            if(Page=="src" || Page=="dst" || Page=="")return "screen";
            return Page;
        }
        void Frame(DC d){
            for(int i=0;i<8;i++)
                Fill(d,new Rect(1+i,3+i,W+wide-2-2*i,H+tall-4-2*i),21-i*.58,"09172336");
            Rect body=new Rect(10,9,W+wide-20,H+tall-20);
            Fill(d,body,15,"F6F7F9","C7CDD6");
            d.PushClip(new RectangleGeometry(body,15,15));
            d.DrawRectangle(Ink.B(Surface("EDF0F4")),null,new Rect(10,9,191,H+tall-20));
            Ink.Line(d,Ink.Pen(Surface("DFE3E9"),1),201,9,201,H+tall-11);
            d.Pop();
            Emblem.Draw(d,49,45,35);
            Label(d,"一式",76,44,20,"171D25",true);
            Label(d,"YiShi",125,46,13,"687481");
            Fill(d,FindRect,9,White,Finding||Over("find")?"97B9F3":"E2E6ED");
            Zone("find",FindRect,"搜索设置");
            Glyph(d,"M3.4,3.4 L7.4,7.4 M5.1,0 A5.1,5.1 0 1 1 5.099,-.01",43,96,"798494",1.5);
            Label(d,Finding && Query!=""?Query:"搜索设置",59,97,13.1,Quiet,false,118);
            var extras=new[]{"quick","gallery","resources","general"};
            var titles=new[]{"即译与朗读","截图相册","资源管理","设置"};
            var marks=new[]{"译","图","↓","设"};
            var tones=new[]{"2172CB","1D8D8D","376DCC","687A9E"};
            var places=new[]{148,335,412,444};
            var groupNames=new[]{"翻译","听说与记录","个性化与设置"};
            double gap=3+Math.Min(9,tall/16);
            var groupY=new[]{125,231+4*gap,358+9*gap};
            for(int g=0;g<3;g++){
                Label(d,groupNames[g],32,groupY[g],11.4,Quiet,true);
                if(!I18n.Localized)Divider(d,42+groupNames[g].Length*12,groupY[g],178,"D9DFE8");
            }
            for(int i=0;i<extras.Length;i++){
                double y=places[i]+new[]{1,8,11,12}[i]*gap;string key=extras[i];
                Rect r=new Rect(24,y-13-gap*.5,163,26+gap);
                Zone(key,r,titles[i]);bool selected=Pane==key;
                if(selected || Over(key))Fill(d,r,8,selected?"D8E1EE":"E1E7EF");
                Fill(d,new Rect(33,y-11,22,22),6,tones[i]);
                if(key=="resources")Glyph(d,"M0,-7 L0,2 M-4,-2 L0,2 4,-2 M-6,2 L-6,6 6,6 6,2",44,y,White,1.48);
                else if(I18n.Localized && I18n.Code!="zt" && I18n.Code!="ja")
                    Mid(d,new[]{"T","▧","↓","⚙","?"}[i],44,y,12.2,White,true);
                else Label(d,marks[i],i==4?40:37.8,y,12.4,White,true);
                Label(d,titles[i],65,y,14.1,selected?"182535":"2E3641",selected);
                if(key=="resources" && !ResourceStore.Has("core"))Ink.Dot(d,Ink.B("347FF0"),169,y,3.2);
            }
            for(int i=0;i<nav.Length;i++){
                string key=nav[i];bool selected=Current()==key;
                double y=centers[i]+new[]{2,3,10,5,6,7}[i]*gap;Rect r=new Rect(24,y-13-gap*.5,163,26+gap);
                Zone(key,r,names[i]);
                if(selected || Over(key))Fill(d,r,8,down==key?"CED9E8":selected?"D8E1EE":"E1E7EF");
                Badge(d,i,44,y);
                Label(d,names[i],65,y,14.1,selected?"182535":"2E3641",selected);
                if(Opt.StudioDetached && i>=3 && i<=5)Glyph(d,"M-4,4 L4,-4 M-2,-4 L4,-4 4,2",169,y,"84919E",1.25);
            }
            Offset(d,0,tall);Divider(d,29,533,182,"DCE1E7");
            var quit=new Rect(25,534,160,32);Zone("exit",quit,"收至托盘");
            if(Over("exit"))Fill(d,quit,8,"FAE6E4");
            Glyph(d,"M-3.2,-5.3 A6.3,6.3 0 1 0 3.2,-5.3 M0,-8 L0,0",44,550,Over("exit")?"BB3D33":Secondary,1.45);
            Label(d,"收至托盘",65,550,13.3,Over("exit")?"BB3D33":Secondary);
            ResetOffset(d);if(Pane!="")return;
            Offset(d,wide,0);
            HoverZone(d,"hide",new Rect(511,29,74,32),"收起或展开悬浮球");
            if(Over("hide"))Fill(d,new Rect(511,29,74,32),7,"E8ECF1");
            Glyph(d,"M6,-7 L6,7 M-8,0 L2,0 M-2,-4 L2,0 -2,4",529,45,"566576");
            Label(d,BallHidden?"展开":"收边",545,45,13,BallHidden?"176CCD":"536072");
            Ink.Line(d,Ink.Pen(Surface("D8DDE5"),1),591,37,591,53);
            string[] controls={"minimize","maximize"};
            string[] namesFrame={"最小化","最大化或还原"};
            string[] paths={"M-5,3 L5,3","M-5,-5 L5,-5 5,5 -5,5 Z","M-5,-1 L-5,-5 -1,-5 M1,-5 L5,-5 5,-1 M5,1 L5,5 1,5 M-1,5 L-5,5 -5,1"};
            for(int i=0;i<2;i++){
                var r=new Rect(633+35*i,29,33,32);Zone(controls[i],r,namesFrame[i]);
                if(Over(controls[i]))Fill(d,r,6,"D8E1EE");
                Glyph(d,paths[i],r.X+16.5,45,"52627A",1.3);
            }
            var close=new Rect(703,28,33,33);Zone("close",close,"关闭设置");
            if(Over("close"))Fill(d,close,8,"E7EBF1");
            Glyph(d,"M-5,-5 L5,5 M5,-5 L-5,5",719.5,44.5,"465464",1.55);ResetOffset(d);
        }
        void Title(DC d,string text,bool back=false){
            if(back){
                HoverZone(d,"previous",new Rect(L-3,29,32,32),"返回上一页");
                Glyph(d,"M7,0 L-6,0 M0,-6 L-6,0 0,6",L+12,45,"445469",1.7);
            }
            Label(d,text,L+(back?38:1),45,20.5,"191F28",true);
        }
        void PickerHalf(DC d,string key,string code,string caption,double x,double y){
            HoverZone(d,key,new Rect(x,y,208,79),caption+" "+YiShi.Language.Label(code),10);
            Label(d,caption,x+12,y+20,12.3,Secondary);
            var item=YiShi.Language.Find(code);
            Label(d,item.Name,x+12,y+51,17.5,TextInk,true,165);
            string local=item.Local;
            if(!I18n.Localized && item.Name!=local){
                var t=Ink.Words(I18n.T(item.Name),17.5,Ink.B(TextInk),true,dpi);
                Label(d,local,x+20+t.Width,y+52,12.4,Secondary,false,160-t.Width);
            }
            Arrow(d,x+189,y+51,true);
        }
        void Languages(DC d,bool write){
            Card(d,83,95);
            PickerHalf(d,write?"wsrc":"src",write?Opt.WriteFrom:Opt.Source,write?"输入语言":"原文语言",L+8,91);
            PickerHalf(d,write?"wdst":"dst",write?Opt.WriteTo:Opt.Target,write?"替换为":"译文语言",R-216,91);
            string swap=write?"wswap":"swap";
            Zone(swap,new Rect(451+extra/2,106,48,49),"交换语言");
            Fill(d,new Rect(456+extra/2,111,38,38),19,down==swap?"D8E6FC":Over(swap)?"E0ECFF":"F0F3F8");
            Glyph(d,"M-8,-3.3 L7,-3.3 3,-7.4 M8,3.3 L-7,3.3 -3,7.4",475+extra/2,130,Over(swap)?Blue:"4C596E",1.7);
        }
        void DrawMain(DC d){
            Title(d,"屏幕翻译");Languages(d,false);
            if(!Translating && Bilingual.Pair(Opt.Source,Opt.Target)){
                Button(d,"autoPair",Opt.AutoPair?"中英自动 ✓":"手选方向",new Rect(326,27,147,36),Opt.AutoPair);
            }else{
                Button(d,"snap","译文截图",new Rect(326,27,83,36),false,Translating);
                Button(d,"selecttext","选取译文",new Rect(417,27,83,36),false,Translating);
            }
            double gap=Math.Min(32,tall/4);Offset(d,0,gap);Card(d,191,72);
            Label(d,"翻译范围",L+19,226.5,14.5);
            Button(d,"webOnce","联网翻译",new Rect(323,208,102,38),false,!Translating);
            Segments(d,new[]{"full","select"},new[]{"整个屏幕",Region?"重新框选":"框选区域"},Region?1:0,443+extra,208,268,38);
            ResetOffset(d);Offset(d,0,gap*2);Card(d,276,194);
            SwitchRow(d,"follow","跟随画面","滚动页面或切换窗口时更新译文",Opt.Follow,308);
            Divider(d,L+19,340.5,R-19);
            SwitchRow(d,"precise","精细识别","适合小字、菜单和复杂背景",Opt.Precision,373);
            Divider(d,L+19,405.5,R-19);
            SwitchRow(d,"dark","深色底板","在译文后面加深色背景",Opt.Dark,438);
            ResetOffset(d);Offset(d,0,gap*3);Card(d,483,76);
            HoverZone(d,"lookCard",new Rect(L+7,490,214,62),"当前外观 "+Magic.StyleName(Opt.Style),9);
            Magic.Button(d,Opt.Style,259,521,.78,Translating,0,.13,0);
            Label(d,Magic.StyleName(Opt.Style),294,510.5,14.1,TextInk,true,123);
            Arrow(d,294+Math.Min(123,Ink.Words(I18n.T(Magic.StyleName(Opt.Style)),14.1,Ink.B(TextInk),true,dpi).Width)+13,511);
            Ink.Dot(d,Ink.B("29B671"),297,532,3.2);
            Label(d,!ResourceStore.Has("core")?"按需下载":Status=="本地翻译"?"本机离线":Status,307,531.5,12,Secondary,false,139);
            var tap=new Rect(466+extra,499,245,44);
            string action=Translating?"收起译文":Region?"翻译选区":"翻译屏幕";
            Zone("toggle",tap,action);
            Fill(d,tap,10,down=="toggle"?"1754AF":Over("toggle")?"1E62CA":Translating?"394963":"266FE3");
            if(Keys.Contains(1)){
                Label(d,action,486+extra,520.5,15,White,true,92);
                Ink.Line(d,Ink.Pen("66FFFFFF",1),583+extra,513,583+extra,529);
                Mid(d,Hotkeys.Name(Opt.Shortcuts[0]).Replace(" + ","+"),646+extra,521,11.8,"F3F6FF");
            }else Mid(d,action,588.5+extra,521,15,White,true);ResetOffset(d);
        }
        void DrawWriting(DC d){
            Title(d,"输入翻译");Languages(d,true);
            Card(d,191,78);
            Label(d,"停笔后替换",L+19,230,14.5);
            Segments(d,new[]{"delay.850","delay.1350","delay.2200"},new[]{"0.85 秒","1.35 秒","2.2 秒"},
                Opt.WriteDelay==850?0:Opt.WriteDelay==2200?2:1,406+extra,211,305,38);
            Card(d,282,177);
            Ink.Dot(d,Ink.B(!Writing?"A1ACBA":Paused?"D88819":Green),244,310,4.3);
            Label(d,Writing?WriteStatus:"等待开启",258,310,15.3,TextInk,true,442);
            Label(d,"先点聊天输入框，再打开此面板。切到别的窗口会自动暂停。",240,339,12.8,Secondary);
            Label(d,"译文只替换草稿，发送由你决定。",240,361,12.8,Secondary);
            Button(d,"writingToggle",Writing?"关闭输入翻译":"在当前窗口开启",new Rect(240,389,226+extra/2,46),true);
            Button(d,"undo","恢复上次原文",new Rect(480+extra/2,389,231+extra/2,46),false,CanUndo&&!Paused);
            Card(d,472,87);
            HoverZone(d,"writePad",new Rect(227,478,496+extra,75),"打开兼容译写",9);
            Label(d,"兼容译写",240,503,14.5);
            Label(d,"输入框无法直接替换时，在独立窗口里翻译后粘贴",240,527,12.3,Secondary);
            if(Keys.Contains(7))Label(d,Hotkeys.Name(Opt.Shortcuts[6]).Replace(" + ","+"),568,514,12.1,Quiet,false,126);
            Arrow(d,702+extra,515);
        }
        bool SourcePage(){return Page=="src" || Page=="wsrc";}
        void DrawLanguage(DC d){
            bool writing=Page=="wsrc" || Page=="wdst",source=SourcePage();
            Title(d,writing?(source?"选择输入语言":"选择替换语言"):(source?"选择原文语言":"选择译文语言"),true);
            string code=writing?(source?Opt.WriteFrom:Opt.WriteTo):(source?Opt.Source:Opt.Target);
            int i=0;
            foreach(var lang in YiShi.Language.All){
                string key="lang."+lang.Code;bool picked=lang.Code==code;
                double x=L+172*(i%3),y=83+88*(i/3);i++;
                var rect=new Rect(x,y,164,80);
                Zone(key,rect,lang.Name);
                Fill(d,rect,11,picked?"E8F1FF":Over(key)?"F0F5FB":White,picked?"74A6F4":Edge);
                Label(d,lang.Name,x+15,y+27,15,picked?Blue:TextInk,true);
                Label(d,lang.Local,x+15,y+54,12.8,picked?"3968A5":Secondary);
                if(picked){
                    Ink.Dot(d,Ink.B("337CE8"),x+140,y+26,8);
                    Glyph(d,"M-3.3,0 L-.5,2.8 4,-2.6",x+140,y+26,White,1.5);
                }
            }
            if(Package.Lite){
                Label(d,"可先选择语言，使用时按需下载资源。",L+4,538,13.6,Secondary);

            }
            else Label(d,"选中另一侧的语言时，两种语言会自动对调。",L+4,541,12.6,Secondary);
        }
        internal bool Meadow;
        void PickCollection(){
            int actor=Friends.Index(Opt.Style);
            Meadow=Friends.Wide(actor);Cartoon=Friends.Cel(actor);Album=Friends.Local(actor);
        }
        void Collections(DC d,bool compare){
            var ids=new[]{"tab.traditional","tab.cartoon","tab.meadow"};
            var texts=new[]{"经典主题","可爱卡通","星图与节日"};
            int selected=Album?3:Meadow?2:Cartoon?1:0;
            if(Friends.HasAlbum){
                ids=new[]{"tab.traditional","tab.cartoon","tab.meadow","tab.album"};
                texts=compare?new[]{"经典","可爱","星图节日","拟人"}:new[]{"经典主题","可爱卡通","星图与节日","拟人动作"};
                if(compare)Segments(d,ids,texts,selected,353,28,256,34);
                else Segments(d,ids,texts,selected,221,71,376,35);
                return;
            }
            if(compare)Segments(d,ids,texts,selected,353,28,251,34);
            else Segments(d,ids,texts,selected,221,71,323,35);
        }
        void DrawMeadow(DC d,bool compare){
            for(int k=Friends.PetCount;k<Friends.LocalStart;k++){
                int i=k-Friends.PetCount;
                string id=Friends.Styles[k],key="theme."+id,name=Friends.Names[k];
                bool chosen=Opt.Style==id;
                var tile=compare?new Rect(L,82+96*i,508,86):new Rect(L+103*i,117,96,178);
                double x=tile.X,y=tile.Y;
                Zone(key,tile,LookCatalog.Verb(id)+(compare?name+" · "+Friends.Endings[k]:name)+EffectHint(id));
                Fill(d,tile,12,chosen?"E8F2FF":Over(key)?"F0F5FB":White,chosen?"7EAFF6":Edge);
                if(compare){
                    LookCatalog.Icon(d,id,x+48,y+43,1,false);
                    Glyph(d,"M-7,0 L7,0 M2,-5 L7,0 2,5",x+100,y+43,Quiet,1.45);
                    LookCatalog.Icon(d,id,x+151,y+43,1,true);
                    Label(d,name+" · "+Friends.Endings[k],x+206,y+31,14.5,chosen?Blue:TextInk,true,292);
                    Label(d,Friends.Tales[k],x+206,y+55,12.7,Secondary,false,293);
                }else{
                    if(!ResourceStore.OwnsStyle(id))LookCatalog.Still(d,id,x+48,y+62,89,89);
                    else if(k==Friends.Noel)LookCatalog.Icon(d,id,x+48,y+62,1.265,true);
                    else Friends.Stage(d,k,x+48,y+62,.245,1,2,true);
                    Mid(d,name,x+48,y+121,13.4,chosen?Blue:TextInk,true);
                    Mid(d,Friends.Endings[k],x+48,y+146,11.6,Secondary);
                }
                Available(d,id,tile.Right-14,y+14);
                if(Magic.FullScreen(id))EffectBadge(d,compare?x+451:x+24,y+(compare?42:14),true);
            }
            if(compare)return;
            Rect view=new Rect(L,307,249,56),audio=new Rect(L+258,307,250,56);
            Zone("faces",view,"比较星图和节日的翻译前后图标");
            Fill(d,view,10,Over("faces")?"E9F2FE":White,Edge);
            int role=Friends.Index(Opt.Style);if(!Friends.Wide(role))role=9;
            LookCatalog.Icon(d,Friends.Styles[role],L+24,335,.634,false);
            Glyph(d,"M-4,0 L4,0 M1,-3 L4,0 1,3",L+46,335,Quiet,1.34);
            LookCatalog.Icon(d,Friends.Styles[role],L+68,335,.634,true);
            Label(d,"翻译前后图标",L+96,335,13.45,TextInk);
            Arrow(d,L+224,335);
            Zone("holidaySound",audio,"圣诞配乐，仅在圣诞礼物动画中播放");
            Fill(d,audio,10,Over("holidaySound")?"F0F5FC":White,Edge);
            Label(d,"圣诞配乐",L+274,326,13.6);
            Label(d,"仅随「圣诞礼物」播放",L+274,346,11.65,Secondary);
            DrawSwitch(d,"holidaySound",Opt.HolidayMusic,R-58,335);
        }
        void DrawPets(DC d,bool compare){
            string[] colours={"985633","246856","6452A3"};
            string[] papers={"FFF6ED","EDF7F1","F4F1FE"};
            var keys=Friends.Styles;
            for(int group=0;group<3;group++){
                double x=L+172*group;
                if(!compare){
                    Fill(d,new Rect(x,117,164,190),12,White,Edge);
                    Fill(d,new Rect(x+7,124,150,28),7,papers[group]);
                    Mid(d,Friends.GroupName(group,Album),x+82,138,12.9,colours[group],true);
                }
                for(int row=0;row<3;row++){
                    int i=Friends.GroupItem(group*3+row,Album);
                    if(i<0)continue;
                    string id=keys[i],key="theme."+id;
                    string name=Friends.Names[i],pair=name+" · "+Friends.Endings[i];
                    bool selected=Opt.Style==id;
                    if(compare){
                        double y=83+162*row;
                        var rect=new Rect(x,y,164,151);
                        Zone(key,rect,LookCatalog.Verb(id)+pair);
                        Fill(d,rect,12,selected?"ECF4FF":Over(key)?papers[group]:White,selected?"78ACF2":Edge);
                        double z=Over(key)?1.015:.963;
                        LookCatalog.Icon(d,id,x+43,y+47,z,false);
                        Glyph(d,"M-6,0 L6,0 M2,-4 L6,0 2,4",x+82,y+48,Quiet,1.36);
                        LookCatalog.Icon(d,id,x+121,y+47,z,true);
                        Available(d,id,x+149,y+14);
                        Mid(d,pair,x+82,y+94,13.1,selected?Blue:TextInk,true);
                        Mid(d,Friends.Tales[i],x+82,y+120,11.7,Secondary);
                    }else{
                        double cy=178+50*row;
                        var rect=new Rect(x+6,cy-23,152,46);
                        Zone(key,rect,LookCatalog.Verb(id)+name);
                        if(selected || Over(key))Fill(d,rect,8,selected?"EAF2FF":papers[group],selected?"A5C7FA":null);
                        LookCatalog.Icon(d,id,x+33,cy,Over(key)?.795:.733,true);
                        Label(d,name,x+61,cy,13.8,selected?Blue:TextInk,selected);
                        Available(d,id,x+141,cy);
                    }
                }
            }
            if(compare)return;
            var preview=new Rect(L,317,C,46);
            Zone("faces",preview,"翻译前后图标对照");
            Fill(d,preview,10,Over("faces")?"E8EDF4":White,Edge);
            int start=Album?Friends.LocalStart:0,count=Album?Friends.FromAlbum.Length:Friends.PetCount;
            int show=Friends.Index(Opt.Style)-start;if(show<0 || show>=count)show=0;
            for(int i=0;i<Math.Min(3,count);i++)LookCatalog.Icon(d,Friends.Styles[start+(show+(count/3)*i)%count],L+26+i*32,340,.55,true);
            Label(d,"翻译前后图标对照",L+117,340,13.4,TextInk);
            Label(d,Album?"拟人动作":"查看九组变化",R-128,340,12.1,Quiet);
            Arrow(d,R-23,340);
        }
        void DrawLook(DC d){
            Title(d,"外观与贴边");
            Collections(d,false);
            Label(d,"悬停预览 · ↓ 下载",R-115,88,12.1,Secondary);
            if(Meadow)DrawMeadow(d,false);else if(Album || Cartoon)DrawPets(d,false);else DrawClassic(d);
            DrawOptions(d);
        }
        static string EffectHint(string id){return Magic.FullScreen(id)?"，全屏特效":"，居中特效";}
        void EffectBadge(DC d,double x,double y,bool full){
            Fill(d,new Rect(x-17.5,y-8.5,35,17),5,full?"E8F2FF":"EFF2F6");
            Mid(d,full?"全屏":"居中",x,y,10.4,full?Blue:Secondary,true);
        }
        void DrawClassic(DC d){
            Card(d,111,250);
            for(int i=0;i<themeOrder.Length;i++){
                string id=Magic.Styles[themeOrder[i]],key="theme."+id;
                string name=Magic.StyleName(id);bool selected=Opt.Style==id;
                double x=231+(i%3)*164,y=121+(i/3)*46;
                var rect=new Rect(x,y,159,42);
                Zone(key,rect,LookCatalog.Verb(id)+name+EffectHint(id));
                if(selected || Over(key))Fill(d,rect,9,selected?"E8F1FF":"F1F4F8",selected?"A7C8FA":null);
                LookCatalog.Icon(d,id,x+24,y+21,.566,false);
                Label(d,name,x+43,y+21,13.1,selected?Blue:TextInk,selected);
                if(Magic.FullScreen(id))EffectBadge(d,x+117,y+21,true);
                Available(d,id,x+146,y+21);
            }
            var faces=new Rect(397,305,318,42);
            Zone("faces",faces,"翻译前后图标对照");
            Fill(d,faces,9,Over("faces")?"E8EDF5":"F3F5F8");
            LookCatalog.Icon(d,Opt.Style,426,326,.518,false);
            Glyph(d,"M-5,0 L5,0 M1,-4 L5,0 1,4",452,326,Quiet,1.15);
            LookCatalog.Icon(d,Opt.Style,478,326,.518,true);
            Label(d,"翻译前后图标对照",514,326,13.2,"415267");
            Arrow(d,694,326);
        }
        void DrawOptions(DC d){
            Card(d,375,184);
            Label(d,"翻译进场",240,403,14.6);
            Button(d,"replay",Magic.FullScreen(Opt.Style)?"全屏预览":"完整预览",new Rect(310,388,82,31));
            string[] choices={"motion.fast","motion.normal","motion.slow","motion.custom","motion.off"};
            Segments(d,choices,new[]{"轻快","标准","舒展","自定义","关闭"},
                Array.IndexOf(choices,"motion."+Opt.Motion),400,386,312,35);
            double seconds=Opt.Entrance;
            if(Opt.Motion=="off"){
                Label(d,"已关闭自动进场。悬停看静帧，手动预览仍可播放完整动画。",240,443,12.6,Secondary);
            }else if(Opt.Motion!="custom"){
                EffectBadge(d,257,443,Magic.FullScreen(Opt.Style));
                string duration=Magic.StyleName(Opt.Style)+"   "+seconds.ToString("0.0")+" 秒";
                Label(d,duration,284,443,13.3,Blue,true);
                Label(d,"各款外观单独记住时长",506,443,12.5,Secondary);
            }else{
                Label(d,"时长   "+seconds.ToString("0.0")+" 秒",240,445,13,Blue,true);
                Button(d,"time.less","−",new Rect(356,430,32,30),false,seconds>.31);
                Button(d,"time.more","+",new Rect(679,430,32,30),false,seconds<9.99);
                Zone("time.bar",new Rect(394,430,279,30),"拖动设置进场秒数，范围 0.3 至 10 秒");
                double fill=260*(seconds-.3)/9.7;
                Fill(d,new Rect(403,442.5,260,5),2.5,"DFE3E9");
                Fill(d,new Rect(403,442.5,Math.Max(.1,fill),5),2.5,"2973E5");
                Ink.Dot(d,Ink.B("2973E5"),403+fill,445,Over("time.bar")?8:6.5);
                Ink.Dot(d,Ink.B(White),403+fill,445,3.3);
            }
            Label(d,"播放时点悬浮球跳过，或在非输入区连按两次空格。空格仍会传给前台应用。",240,475,12.2,Secondary);
            Divider(d,240,494,710);
            SwitchRow(d,"edge","贴边自动收起","默认收在右侧，移到把手展开，拖离边缘可固定位置",Opt.AutoHide,525);
        }
        void DrawFaces(DC d){
            Title(d,"图标对照",true);Collections(d,true);
            if(Meadow){DrawMeadow(d,true);return;}
            if(Album || Cartoon){DrawPets(d,true);return;}
            for(int n=0;n<themeOrder.Length;n++){
                int j=n<7?n:n-7;
                double x=n<7?L:L+259,y=83+j*68;
                string id=Magic.Styles[themeOrder[n]],key="theme."+id;
                string label=Magic.StyleName(id)+" · "+Magic.AfterName(id);
                bool selected=Opt.Style==id;
                Rect r=new Rect(x,y,249,61);
                Zone(key,r,LookCatalog.Verb(id)+label+EffectHint(id));
                Fill(d,r,10,selected?"EAF2FF":Over(key)?"EFF4FC":White,selected?"9CBFF2":Edge);
                LookCatalog.Icon(d,id,x+24,y+30.5,.532,false);
                Glyph(d,"M-4,0 L4,0 M1,-3 L4,0 1,3",x+46,y+30.5,Quiet,1.2);
                LookCatalog.Icon(d,id,x+68,y+30.5,.532,true);
                Available(d,id,x+234,y+16);
                Label(d,label,x+92,y+20,12,selected?Blue:TextInk,true,131);
                bool full=Magic.FullScreen(id);
                if(full)EffectBadge(d,x+111,y+42,true);
                Label(d,Magic.Story(id),x+(full?133:94),y+42,11.2,Secondary,false,full?112:148);
            }
            Label(d,"左为原文状态，右为译文状态",L+275,521,12.2,Secondary);
            Label(d,"悬停预览，单击下载或应用",L+275,542,12.2,Secondary);
        }
        internal string UpdateStatus="这里检查软件版本。下载模型和外观请打开「资源管理」。";
        internal bool Checking,CanVisit;
        static readonly string[] lookups={
            "screen|屏幕翻译|截图 复制 选取 粘贴 全屏 框选 范围 跟随画面 精细识别 深色底板 翻译屏幕 OCR",
            "src|原文语言|从 来源 源语言 输入 原文",
            "dst|译文语言|目标 翻译到 阅读语言",
            "writing|输入翻译|停笔 自动 替换 写作 聊天 兼容译写 还原 输入框",
            "look|外观与贴边|动画 进场 时间 秒 速度 轻快 标准 舒展 自定义 明亮 深色 主题 跟随系统 关闭 隐藏 悬浮球 收边 皮肤 自动收起 样式 全屏特效 居中特效 空格 跳过 五行八卦 阴阳鱼 阴阳双鱼 白底线描 黑底线描 白底水墨 黑底水墨",
            "faces|翻译前后图标|图标对照 原文状态 译文状态",
            "cute|可爱卡通|原创 绘本 点心铺 月下客 小甜点 软萌动物 国风灵兽 软糖精灵 卡通主题 小白龙 玉兔 猫咪 猫猫 小猫 小兔 布丁",
            "cuteIcons|卡通图标对照|卡通图案 卡通状态",
            "meadow|星图与节日|占星 星座 塔罗牌 卡罗牌 魂环 花神 夜神 夜之女神 倪克斯女神 尼克斯女神 Nyx 节日 圣诞驯鹿 圣诞配乐 音乐 静音 声音 全屏特效",
            "meadowIcons|星图和节日图标|魔法 阵法 圣诞图标",
            "film|影视字幕|电影 电视 电影翻译 视频",
            "call|通话翻译|对话 双语 读出 发声 语音 麦克风 线路 自动发送 耳机",
            "learn|点词跟读|朗读 单词 学习 例句 读音 生词 查词 高考 四级 六级 八级 雅思 托福 AI 口语 练习 收藏",
            "help|快捷键|按键 热键 找回 收边 ctrl shift",
            "quick|即译与朗读|中英 翻译 朗读 体验 角色 示例 离线",
            "gallery|截图相册|截图 图库 分享 文件 复制 相册",
            "general|通用设置|桌面图标 快捷方式 补建 开机 自启 路径 存储位置 资源目录 启动",
            "feedback|反馈与帮助|错误 日志 建议 发送 问题 邮箱 改进计划 支持",
            "resources|资源管理|虚拟麦克风 译声 VB-CABLE 下载 资源 离线 全量 轻量 模型 移除 语音 外观",
            "about|关于一式|新手 引导 导航 演示 教程 开源 许可 GPL 源码 版本 版权 更新 轻量 离线 YiShi"
        };
        internal readonly List<string> Found=new List<string>();
        internal void Find(string query){
            Query=query??"";Found.Clear();Highlight=0;
            string q=Query.Trim();
            var sources=new List<string>(lookups);
            if(Friends.HasAlbum){
                sources.Add("album|拟人动作|拟人动作 拟人视频");
                sources.Add("albumIcons|拟人图标对照|动作前后");
            }
            foreach(string line in sources){
                var parts=line.Split('|');
                string words=parts[1]+" "+parts[2]+" "+I18n.T(parts[1])+" "+I18n.T(parts[2]);
                if(parts[0]=="general")words+=" "+I18n.T("设置")+" "+I18n.T("界面语言")+" "+I18n.T("跟随系统");
                if(parts[0]=="look")foreach(string id in Magic.ClassicStyles)words+=" "+Magic.StyleName(id);
                if(parts[0]=="faces")foreach(string id in Magic.ClassicStyles)words+=" "+Magic.AfterName(id);
                if(parts[0]=="cute")words+=" "+String.Join(" ",Friends.Names,0,Friends.PetCount);
                if(parts[0]=="meadow")words+=" "+String.Join(" ",Friends.Names,Friends.PetCount,Friends.LocalStart-Friends.PetCount);
                if(parts[0]=="cuteIcons")words+=" "+String.Join(" ",Friends.Endings,0,Friends.PetCount);
                if(parts[0]=="meadowIcons")words+=" "+String.Join(" ",Friends.Endings,Friends.PetCount,Friends.LocalStart-Friends.PetCount);
                if(parts[0]=="album")words+=" "+String.Join(" ",Friends.Names,Friends.LocalStart,Friends.FromAlbum.Length);
                if(parts[0]=="albumIcons")words+=" "+String.Join(" ",Friends.Endings,Friends.LocalStart,Friends.FromAlbum.Length);
                if(parts[0]=="src" || parts[0]=="dst")foreach(var lang in YiShi.Language.All)
                    words+=" "+lang.Name+" "+lang.Local+" "+lang.Code;
                if(q=="" || words.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)Found.Add(line);
            }
            InvalidateVisual();
        }
        internal void SearchKey(Key key){
            if(key==Key.Escape){Dispatch("previous");return;}
            if(Found.Count==0)return;
            if(key==Key.Enter){Dispatch("jump."+Found[Highlight].Split('|')[0]);return;}
            Highlight=(Highlight+(key==Key.Up?-1:1)+Found.Count)%Found.Count;InvalidateVisual();
        }
        void DrawSearch(DC d){
            Title(d,Query.Trim()==""?"搜索设置":"搜索结果",true);
            if(Found.Count==0){
                Card(d,83,126);
                Label(d,"没有找到匹配的设置",241,125,15,TextInk,true);
                Label(d,"试试“语言”“动画”或“快捷键”。",241,161,13.4,Secondary);
                return;
            }
            // Every destination has a pointer target, including the two extra
            // rows of a personal album. Arrow navigation follows the columns.
            int columns=Found.Count>10?2:1;
            int first=0,last=Found.Count,per=(last+columns-1)/columns;
            double row=Math.Min(43,429.0/per),width=(C-14)/columns;
            Card(d,83,14+row*per);
            for(int j=first;j<last;j++){
                string[] f=Found[j].Split('|');string key="jump."+f[0];
                double y=90+(j%per)*row,x=L+7+(j/per)*width;
                var r=new Rect(x,y,width-1,row-1);
                Zone(key,r,f[1]);
                if(Over(key) || Highlight==j)Fill(d,r,7,Over(key)?"E4EDF9":"ECF3FF");
                Label(d,f[1],x+14,y+(row-1)*.5,14,TextInk,Highlight==j,width-48);
                Arrow(d,x+width-21,y+(row-1)*.5);
            }
            Label(d,"↑ ↓ 选择    Enter 打开    Esc 返回",L+5,546,12.4,Secondary);
        }
        public void Paint(DC d,double width,double height,double pixelScale){
            hits.Clear();order.Clear();Labels.Clear();
            scale=Math.Max(.01,Math.Min(1,Math.Min(width/W,height/H)));
            wide=Math.Max(0,width/scale-W);tall=Math.Max(0,height/scale-H);
            extra=(Page==""||Page=="writing")?wide:0;dpi=pixelScale*scale;
            d.PushTransform(new ScaleTransform(scale,scale));
            Frame(d);
            if(Pane!=""){PressedMark(d);d.Pop();return;}
            Offset(d,(wide-extra)/2,0);
            switch(Page){
                case "":DrawMain(d);break;
                
                
                case "look":DrawLook(d);break;
                case "faces":DrawFaces(d);break;
                case "writing":DrawWriting(d);break;
                case "find":DrawSearch(d);break;
                default:DrawLanguage(d);break;
            }
            ResetOffset(d);
            PressedMark(d);d.Pop();
        }
        void PressedMark(DC d){
            Rect rect;
            if(down!=""&&hits.TryGetValue(down,out rect))Fill(d,rect,7,"351B77CC");
        }
        // Real button peers expose every target and its current state to
        // Windows UI Automation, with the very same bounds as pointer input.
        readonly Dictionary<string,Button> peers=new Dictionary<string,Button>();
        bool queued;
        string Description(string key){
            string s=Labels[key];bool? active=null;
            if(key=="dark")active=Opt.Dark;else if(key=="follow")active=Opt.Follow;
            else if(key=="precise")active=Opt.Precision;else if(key=="edge")active=Opt.AutoHide;
            else if(key=="holidaySound")active=Opt.HolidayMusic;
            if(active!=null)return s+(active==true?"，已开启":"，已关闭");
            if(key==(Album?"tab.album":Meadow?"tab.meadow":Cartoon?"tab.cartoon":"tab.traditional") || key==Current() || key=="theme."+Opt.Style || key=="motion."+Opt.Motion || key=="view."+Opt.ToolsTheme ||
                key=="delay."+Opt.WriteDelay || key==(Region?"select":"full"))return s+"，已选中";
            return s;
        }
        void UpdateTargets(){
            queued=false;
            if(!IsLoaded || !IsVisible)return;
            foreach(string key in new List<string>(peers.Keys))
                if(!hits.ContainsKey(key)){Children.Remove(peers[key]);peers.Remove(key);}
            foreach(string id in order){
                string command=id;
                Button b;
                if(!peers.TryGetValue(id,out b)){
                    b=new Button{Opacity=0,Focusable=false,IsHitTestVisible=false,Background=Brushes.Transparent};
                    b.Click+=delegate{if(IsVisible && hits.ContainsKey(command))Dispatch(command);};
                    System.Windows.Automation.AutomationProperties.SetAutomationId(b,id);
                    peers[id]=b;Children.Add(b);
                }
                System.Windows.Automation.AutomationProperties.SetName(b,Description(id));
                if(id=="minimize"||id=="maximize"||id=="close"||id=="hide"){
                    b.IsHitTestVisible=true;b.ToolTip=I18n.T(Labels[id]);
                    ToolTipService.SetInitialShowDelay(b,260);
                }
                var r=Target(id);SetLeft(b,r.Left);SetTop(b,r.Top);b.Width=r.Width;b.Height=r.Height;
            }
        }
        protected override void OnRender(DC d){
            Paint(d,ActualWidth,ActualHeight,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if(IsLoaded && !queued){
                queued=true;Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(UpdateTargets));
            }
        }
    }

    // Search is the sole text input on the palette. Give keyboard focus
    // only to this small owned editor, never to a row or a language tile.
    internal sealed class FindBox:FloatWindow {
        internal readonly TextBox Editor;
        readonly TextBlock placeholder;
        internal FindBox(PaletteFace face):base(false,true,true,false){
            Title=I18n.T("一式 · 搜索设置");FontFamily=Ink.Cn;
            Background=Ink.B("FFFFFF");
            var stack=new Grid();
            placeholder=new TextBlock{Text="搜索设置",Foreground=Ink.B("758293"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(3,0,0,0)};
            Editor=new TextBox{
                BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=Ink.B("20262F"),
                CaretBrush=Ink.B("176DD8"),VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(1,0,0,0),AcceptsReturn=false,MaxLength=50,IsUndoEnabled=false,
                TextWrapping=TextWrapping.NoWrap,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden
            };
            System.Windows.Automation.AutomationProperties.SetName(Editor,"搜索设置");
            Editor.TextChanged+=delegate{
                placeholder.Visibility=Editor.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                if(face.Finding)face.Find(Editor.Text);
            };
            Editor.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key!=Key.Down && e.Key!=Key.Up && e.Key!=Key.Escape && e.Key!=Key.Enter)return;
                e.Handled=true;face.SearchKey(e.Key);
            };
            stack.Children.Add(placeholder);stack.Children.Add(Editor);Content=stack;
        }
        internal void Start(Box bounds,double ratio){
            Background=Ink.B(StudioUI.Card);Editor.Foreground=Ink.B(StudioUI.Main);
            placeholder.Foreground=Ink.B(StudioUI.Soft);Editor.CaretBrush=Ink.B(StudioUI.Accent);
            FontSize=13.1*ratio;
            Present(bounds);
            Activate();Editor.Focus();Keyboard.Focus(Editor);
        }
        internal void Reset(){if(IsVisible)Hide();Editor.Clear();}
    }
    internal sealed partial class Palette:FloatWindow {
        public readonly PaletteFace Face;
        readonly Wand wand;
        readonly DispatcherTimer poll=new DispatcherTimer();
        // The same key states are supplied by the fixture during UI tests.
        internal Func<int,bool> KeySample=Win.Down;
        FindBox input;
        bool moving,skipEsc,timing;
        internal Action SavePosition;
        internal bool BusyEditor;
        internal void EndEditor(){BusyEditor=false;skipEsc=KeySample(27);}
        void Adjust(P point){
            Face.Opt.Motion="custom";
            Face.Opt.MotionTenths=Win.Clamp(3+(int)Math.Round((point.X/Face.Ratio-Face.Shift-403)*97/260),3,100);
            Face.InvalidateVisual();
        }
        internal Func<System.Drawing.Point> ReadDragPoint=()=>Win.Cursor;
        Box origin;
        System.Drawing.Point anchor;
        public Palette(Wand owner,Options options):base(false,false,true,false){
            wand=owner;Face=new PaletteFace(options);InitHost();
            ConfigureFrame(options.MainFrame??(options.MainFrame=new SavedWindow()),()=>{if(SavePosition!=null)SavePosition();});
            Face.FrameCommand=key=>{if(key=="minimize")MinimizeFrame();else ToggleFrame(false);};Title=I18n.T("一式设置");
            Face.OpenSearch=StartSearch;Face.CloseSearch=EndSearch;
            poll.Interval=TimeSpan.FromMilliseconds(74);
            poll.Tick+=delegate{
                if(!IsVisible){poll.Stop();return;}
                if(BusyEditor || timing || Hosting || Touring || !IsActive)return;
                var p=Win.Cursor;
                if(!KeySample(27))skipEsc=false;
                else if(!skipEsc && !Face.Finding)Dismiss();
                // Other taskbar windows can take focus independently.
            };
            Closed+=delegate{poll.Stop();if(input!=null){input.Close();input=null;}};
        }
        internal bool Owns(IntPtr h){return h!=IntPtr.Zero && (h==Hwnd || (input!=null && input.Hwnd==h));}
        internal void Lift(){
            // Background translation must not steal the foreground or cover an owned dialog.
            if(IsVisible && IsEnabled && IsActive && input!=null && input.IsVisible)input.Raise();
        }
        void StartSearch(){
            if(!IsVisible)return;
            if(input==null){
                input=new FindBox(Face){Owner=this};
                input.Deactivated+=delegate{
                    Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                        if(input!=null && input.IsVisible && !input.IsActive && Face.Finding){
                            if(!Owns(Win.GetForegroundWindow()))Face.SearchKey(Key.Escape);
                        }
                    }));
                };
            }
            var b=Bounds;
            double s=Face.Ratio*Win.GetDpiForWindow(Hwnd)/96.0;
            var rect=new Box(b.Left+Win.Px(55*s),b.Top+Win.Px(85*s),Win.Px(123*s),Win.Px(24*s));
            if(Face.restoredQuery!=null){input.Editor.Text=Face.restoredQuery;input.Editor.CaretIndex=input.Editor.Text.Length;}
            Face.Find(input.Editor.Text);
            input.Start(rect,Face.Ratio);
        }
        void EndSearch(){
            if(input==null)return;
            skipEsc=KeySample(27);
            input.Reset();
        }
        protected override IntPtr Hook(IntPtr h,int m,IntPtr wp,IntPtr lp,ref bool handled){
            if(m==Win.NCHITTEST||Touring)return base.Hook(h,m,wp,lp,ref handled);
            if(m==0x203 && !Hosting && Win.Unpack(lp).Y<70*Face.Ratio*Win.GetDpiForWindow(h)/96.0 && Win.Unpack(lp).X>205*Face.Ratio*Win.GetDpiForWindow(h)/96.0){
                ToggleFrame(false);handled=true;return IntPtr.Zero;
            }
            if(!moving && Hosting && (m==0x201 || m==0x202 || m==0x203) &&
                (Win.Unpack(lp).X>((ActualWidth-Face.ActualWidth)*.5+201*Face.Ratio)*Win.GetDpiForWindow(h)/96.0 || Mouse.Captured!=null))
                return base.Hook(h,m,wp,lp,ref handled);
            if(BusyEditor && m>=0x201 && m<=0x209){handled=true;return IntPtr.Zero;}
            if(m==0x215){moving=false;if(timing){timing=false;Face.Dispatch("motion.custom");}}
            if(timing && (m==0x200 || m==0x202)){
                var point=Win.Unpack(lp);
                Adjust(new P(point.X*96.0/Win.GetDpiForWindow(h)-(ActualWidth-Face.ActualWidth)*.5,0));
                if(m==0x202){
                    timing=false;if(Win.GetCapture()==h)Win.ReleaseCapture();
                    Face.Dispatch("motion.custom");
                }
                handled=true;return IntPtr.Zero;
            }
            if(m==0x20a && Face.Finding){
                int delta=(short)(wp.ToInt64()>>16);
                if(delta!=0)Face.SearchKey(delta>0?Key.Up:Key.Down);
                handled=true;return IntPtr.Zero;
            }
            if(moving && (m==0x200 || m==0x202)){
                var current=ReadDragPoint();var b=origin;
                b.Offset(current.X-anchor.X,current.Y-anchor.Y);
                var work=Forms.Screen.FromPoint(current).WorkingArea;
                Locate(Win.Inside(b,work,2),false);
                if(m==0x202){
                    moving=false;RememberFrame();
                    if(Win.GetCapture()==h)Win.ReleaseCapture();
                }
                handled=true;return IntPtr.Zero;
            }
            if(m==0x201 || m==0x202){
                var p=Win.Unpack(lp);
                double dpi=Win.GetDpiForWindow(h)/96.0;
                var at=new P(p.X/dpi-(ActualWidth-Face.ActualWidth)*.5,p.Y/dpi-(ActualHeight-Face.ActualHeight)*.5);
                if(m==0x201 && Face.Hit(at)=="time.bar"){
                    Adjust(at);Win.SetCapture(h);timing=Win.GetCapture()==h;
                    if(!timing)Face.Dispatch("motion.custom");
                }else if(!FullFrame && m!=0x202 && at.Y<70*Face.Ratio && Face.Hit(at)=="" && !Face.Finding){
                    origin=Bounds;anchor=ReadDragPoint();Win.SetCapture(h);moving=Win.GetCapture()==h;
                }else Face.Press(at,m==0x202);
                handled=true;return IntPtr.Zero;
            }
            return base.Hook(h,m,wp,lp,ref handled);
        }
        internal static Box Place(Box b,Box screen,double ratio){
            double dpi=Math.Min(ratio,Math.Min((screen.Width-4.0)/PaletteFace.W,(screen.Height-4.0)/PaletteFace.H));
            int w=Win.Px(PaletteFace.W*dpi),h=StretchStudy.InitialHeight(Win.Px(PaletteFace.H*dpi),screen.Height,dpi);
            int x=b.Left-screen.Left>=w || b.Left-screen.Left>screen.Right-b.Right?b.Left-w:b.Right;
            return Win.Inside(new Box(x,Win.Center(b).Y-h/2,w,h),screen,2);
        }
        public void Open(){Open(false);}
        internal void Open(bool direct){
            var b=wand.Bounds;var center=Win.Center(b);var screen=Forms.Screen.FromPoint(center).WorkingArea;
            Face.Reset();AcceptInput(true);ShowFrame(Place(b,screen,Win.Scale(center)));if(direct)OpenFromLauncher();else BringForward();
            if(SystemParameters.ClientAreaAnimation && Face.Opt.Motion!="off")
                Face.BeginAnimation(OpacityProperty,new DoubleAnimation(.57,1,TimeSpan.FromMilliseconds(105)){FillBehavior=FillBehavior.Stop});
            poll.Start();
        }
        public void Dismiss(){
            RememberFrame();
            if(Hosting && Face.Navigate!=null)Face.Navigate("dismiss");
            if(Touring)TourDone(false);
            poll.Stop();EndSearch();
            if((moving || timing) && Win.GetCapture()==Hwnd)Win.ReleaseCapture();
            moving=false;if(IsVisible)Hide();Face.Reset();
        }
#if DEV
        internal TextBox SearchControl {get{return input==null?null:input.Editor;}}
#endif
    }
}
