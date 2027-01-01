// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Public sheets contain only a small still and both forms of the button.
    // They are safe to read before a theme pack exists. No private artwork
    // or audio is bundled, queried online, or included in the catalog.
    internal static class LookCatalog {
        const int IconSize=48;
        static readonly System.Collections.Generic.Dictionary<string,BitmapSource[]> sheets=
            new System.Collections.Generic.Dictionary<string,BitmapSource[]>();
        internal static BitmapSource Thumbnail(string id,int part){
            int k=Friends.Index(id);
            if(Friends.Local(k)){
                var clip=Friends.Strip(k);
                if(clip!=null && !clip.Broken)return clip.Thumb(part!=1);
            }
            return CatalogCell(id,part);
        }
        internal static BitmapSource CatalogCell(string id,int part){
            if(!Magic.Valid(id)||part<0||part>2)return null;
            BitmapSource[] cells;
            if(!sheets.TryGetValue(id,out cells)){
                using(var stream=typeof(LookCatalog).Assembly.GetManifestResourceStream("YiShi.Catalog."+id+".png")){
                    if(stream==null)return null;
                    var bitmap=new BitmapImage();
                    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                    bitmap.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                    bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                    int w=bitmap.PixelWidth,h=bitmap.PixelHeight-IconSize;
                    if(w<2*IconSize || h<1)return null;
                    cells=new BitmapSource[]{
                        new CroppedBitmap(bitmap,new Int32Rect(0,0,w,h)),
                        new CroppedBitmap(bitmap,new Int32Rect(0,h,IconSize,IconSize)),
                        new CroppedBitmap(bitmap,new Int32Rect(IconSize,h,IconSize,IconSize))};
                    foreach(var cell in cells)cell.Freeze();
                    sheets.Add(id,cells);
                }
            }
            return cells[part];
        }
        internal static void Still(DC d,string id,double x,double y,double w,double h,int part=0){
            var image=Thumbnail(id,part);
            if(image==null)return;
            double scale=Math.Min(w/image.PixelWidth,h/image.PixelHeight);
            w=image.PixelWidth*scale;h=image.PixelHeight*scale;
            var shown=new Rect(x-w*.5,y-h*.5,w,h);
            if(scale>=.9){d.DrawImage(image,shown);return;}
            var group=new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group,BitmapScalingMode.HighQuality);
            using(var box=group.Open())box.DrawImage(image,shown);
            group.Freeze();d.DrawDrawing(group);
        }
        internal static void Icon(DC d,string id,double x,double y,double scale,bool active){
            if(ResourceStore.OwnsStyle(id))Magic.Button(d,id,x,y,scale,active,0,.14,0);
            else Still(d,id,x,y,66*scale,66*scale,active?2:1);
        }
        internal static string Verb(string id){
            if(ResourceStore.OwnsStyle(id))return "应用";
            return "下载";
        }
    }
    internal sealed partial class PaletteFace {
        void Available(DC d,string id,double x,double y){
            if(ResourceStore.OwnsStyle(id)){
                if(id==Opt.Style)Ink.Dot(d,Ink.B(Letter(Blue)),x,y,3.25);
                return;
            }
            Ink.Dot(d,Ink.B(Surface("EAF2FF")),x,y,9);
            string icon="M0,-5 L0,2 M-3,-1 L0,2 3,-1 M-4.5,2.5 L-4.5,5 4.5,5 4.5,2.5";
            Glyph(d,icon,x,y,Blue,1.26);
        }
        // A passive miniature on the panel: no top-level window, keyboard
        // polling, audio, or writes to the user's chosen translation style.
        sealed class LookPreview:Canvas {
            internal readonly ChartFace Scene;
            internal readonly bool Installed;
            readonly PaletteFace face;
            readonly bool slim,wide,poster;
            readonly string style;
            readonly double ratio;
            internal LookPreview(PaletteFace parent,string id){
                face=parent;style=id;ratio=face.Ratio;
                IsHitTestVisible=false;Focusable=false;
                slim=face.Page=="faces";
                int actor=Friends.Index(id);
                Installed=ResourceStore.OwnsStyle(id);
                wide=Magic.FullScreen(id);
                var clip=Friends.Strip(actor);
                poster=Installed && (Friends.Cel(actor) || actor==Friends.Noel) && (clip==null || clip.Broken);
                // The look page keeps the pointer's row and every other
                // theme exposed. The comparison page uses the side rail.
                Width=ratio*(slim?182:508);Height=ratio*(slim?326:184);
                SetLeft(this,(slim?14:L)*ratio);SetTop(this,(slim?122:375)*ratio);
                double w=slim?166:wide?276:169,h=wide?w*9/16:slim?166:169;
                Scene=new ChartFace{StyleId=id,Demo=true,Width=w*ratio,Height=h*ratio,ClipToBounds=true,
                    IsHitTestVisible=false,Focusable=false};
                RenderOptions.SetBitmapScalingMode(Scene,BitmapScalingMode.HighQuality);
                SetLeft(Scene,((slim?91:149)-w*.5)*ratio);
                SetTop(Scene,((slim?99:92)-h*.5)*ratio);
                if(Installed)Children.Add(Scene);
            }
            protected override void OnRender(DC d){
                d.PushTransform(new ScaleTransform(ratio,ratio));
                double w=slim?182:508,h=slim?326:184;
                face.Fill(d,new Rect(0,0,w,h),13,White,Edge);
                bool dark=Friends.Sigil(Friends.Index(style)) || style==Magic.ChalkId || style==Magic.InkId;
                face.Fill(d,slim?new Rect(7,14,168,170):new Rect(8,7,282,170),10,dark?"172337":"F3F6FB");
                if(!Installed)LookCatalog.Still(d,style,slim?91:149,slim?99:92,slim?166:wide?276:169,169);
                double x=slim?14:307,y=slim?213:32;
                face.Label(d,Magic.StyleName(style),x,y,16,TextInk,true);
                face.EffectBadge(d,x+(slim?128:159),y,wide);
                face.Label(d,poster?"立绘 · 可下载角色动作":Magic.Story(style),x,y+25,slim?11.2:12.5,Secondary,false,slim?155:191);
                if(!slim){
                    LookCatalog.Icon(d,style,x+17,98,.616,false);
                    face.Glyph(d,"M-6,0 L6,0 M2,-4 L6,0 2,4",x+49,98,Quiet,1.25);
                    LookCatalog.Icon(d,style,x+81,98,.616,true);
                    face.Label(d,Magic.AfterName(style),x+107,98,12.2,Secondary,false,81);
                    face.Divider(d,x,128,487);
                }
                string tip=Installed?(style==face.Opt.Style?"当前外观 · 移开返回":"单击应用 · 移开取消"):
                    Friends.Local(Friends.Index(style))?"拟人动作 · 单击下载":"离线预览 · 单击下载";
                if(slim)face.Divider(d,14,267,166);
                face.Label(d,tip,x,slim?294:151,12.5,Blue,true);
                d.Pop();
            }
        }
        readonly Stopwatch lookClock=new Stopwatch();
        DispatcherTimer lookTimer;
        LookPreview sample;
        string candidate;
        void EndLookPreview(){
            if(lookTimer!=null)lookTimer.Stop();
            lookClock.Reset();candidate=null;
            if(sample==null)return;
            int actor=Friends.Index(sample.Scene.StyleId);
            Children.Remove(sample);sample=null;
            if(Friends.Strip(actor)!=null)MotionStrip.Clear();
            if(actor==Friends.Noel)Friends.DropPaint();
        }
        void TryLookPreview(string key){
            EndLookPreview();
            if(!IsVisible || (Page!="look" && Page!="faces") || !key.StartsWith("theme.",StringComparison.Ordinal))return;
            string id=key.Substring(6);
            if(!Magic.Valid(id))return;
            candidate=id;
            if(lookTimer==null){
                lookTimer=new DispatcherTimer(DispatcherPriority.Background);
                lookTimer.Tick+=LookStep;
            }
            lookTimer.Interval=TimeSpan.FromMilliseconds(145);
            lookTimer.Start();
        }
        void LookStep(object sender,EventArgs e){
            if(!IsVisible || candidate==null || hot!="theme."+candidate || (Page!="look" && Page!="faces")){
                EndLookPreview();return;
            }
            if(sample==null){
                sample=new LookPreview(this,candidate);
                Children.Add(sample);
                lookTimer.Interval=TimeSpan.FromMilliseconds(42);
                lookClock.Restart();
            }
            if(!sample.Installed){
                lookTimer.Stop();lookClock.Reset();return;
            }
            int k=Friends.Index(candidate);
            bool still=Opt.Motion=="off" || !SystemParameters.ClientAreaAnimation;
            double t=lookClock.Elapsed.TotalSeconds;
            bool clip=Friends.Cel(k) || Friends.Local(k);
            // The first mini-frame is already legible. Hover is a quick
            // excerpt, while the separate play button uses the entire take.
            double u=still?(clip?.64:.93):clip?Math.Min(1,.12+t/4.2):Math.Min(1,.33+t/2.70);
            sample.Scene.Progress=u;
            sample.Scene.Time=u*(k>=0?Friends.Duration(k,true,false):Magic.BladeTheme(candidate)?SwordArt.Length(candidate==Magic.RiftId,true,false):4.1);
            sample.Scene.InvalidateVisual();
            if(still || u>=1)lookTimer.Stop();
        }
    }
}
