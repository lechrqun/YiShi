// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using U=YiShi.StudioUI;

namespace YiShi {
    // A click-through bilingual strip. The guarded desktop editor always wins
    // when space is limited. Do not leave a stale caption during silence.
    internal sealed class Captions:FloatWindow {
        readonly DispatcherTimer expiry=new DispatcherTimer();
        readonly DispatcherTimer trail=new DispatcherTimer();
        readonly TextBlock prior=U.Raw("");
        SpokenLine lastFinal;
        readonly EditGuard guard=new EditGuard();
        readonly TextBlock original=U.Raw(""),translated=U.Raw("");
        readonly Border panel;
        Box monitor,avoid;
        double scale;
        int anchor;
        internal bool Standing;
        internal Captions():base(true,false){
            Title=I18n.T("一式 · 双语字幕");
            original.TextAlignment=translated.TextAlignment=TextAlignment.Center;
            original.Foreground=Ink.B("CEDAE9");translated.Foreground=Ink.B("FAFDFF");
            original.LineStackingStrategy=translated.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            translated.FontWeight=FontWeights.SemiBold;
            prior.TextAlignment=TextAlignment.Center;prior.Foreground=Ink.B("AAC5DAEA");
            prior.Visibility=Visibility.Collapsed;prior.TextTrimming=TextTrimming.CharacterEllipsis;
            prior.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            panel=U.B(U.Stack(prior,original,translated),"E109101C",14,0);
            panel.Padding=new Thickness(22,12,22,13);
            Content=panel;
            expiry.Tick+=delegate{Clear();};
            trail.Tick+=delegate{trail.Stop();prior.Visibility=Visibility.Collapsed;ArrangeLine();};
            guard.Changed=delegate{ArrangeLine();};
        }
        internal void Begin(Box screen,Box region){
            monitor=screen;avoid=region;scale=Win.Scale(Win.Center(screen));Ensure();guard.Begin(screen);
        }
        internal static Box Position(Box screen,Box skip,int width,int height,int chosen,EditMap shield){
            int x=screen.Left+(screen.Width-width)/2;
            int margin=Math.Max(14,screen.Height/18);
            int top=screen.Top+margin,mid=screen.Top+(screen.Height-height)*2/3,bottom=screen.Bottom-height-margin;
            int near=skip.IsEmpty?mid:skip.Top-height-12;
            int[] tries=chosen==2?new[]{top,bottom,mid}:chosen==1?new[]{mid,bottom,top}:new[]{bottom,near,top,mid};
            foreach(int y in tries){
                var box=new Box(x,y,width,height);
                if(!screen.Contains(box) || (!skip.IsEmpty && box.IntersectsWith(skip)))continue;
                if(!shield.Active.Any(b=>b.IntersectsWith(box)))return box;
            }
            return Box.Empty;
        }
        void ArrangeLine(){
            if(!Standing || monitor.IsEmpty)return;
            panel.Measure(new Size(monitor.Width/scale*.9,monitor.Height/scale*.5));
            int w=Math.Min((int)(monitor.Width*.92),Win.Px((panel.DesiredSize.Width+2)*scale));
            int h=Win.Px((panel.DesiredSize.Height+1)*scale);
            var rect=Position(monitor,avoid,w,h,anchor,guard.Current);
            if(rect.IsEmpty){Hide();return;}
            Present(rect);
        }
        internal void Set(SpokenLine item,bool dual,int size,int pos,bool movie){
            if(item==null || String.IsNullOrWhiteSpace(item.heard)){Clear();return;}
            anchor=pos;
            double pt=Win.Limit((size==0?20:size==1?25:31)*Math.Min(1.08,monitor.Width/(1440*scale)),16,34);
            string pre=movie?"":item.Side==1?"我   ":"对方   ";
            original.Text=pre+item.heard;
            original.Visibility=dual && !String.IsNullOrWhiteSpace(item.translated)?Visibility.Visible:Visibility.Collapsed;
            translated.Text=(dual?"":pre)+(String.IsNullOrWhiteSpace(item.translated)?item.heard:item.translated);
            double usable=monitor.Width/scale*.85;
            if(movie && item.Side==0 && lastFinal!=null && item!=lastFinal &&
               !String.IsNullOrWhiteSpace(lastFinal.translated) && lastFinal.translated!=item.translated){
                prior.Text=lastFinal.translated;
                prior.Visibility=Visibility.Visible;trail.Stop();
                trail.Interval=TimeSpan.FromSeconds(1.8);trail.Start();
                lastFinal=null;
            }
            if(movie && item.Side==0 && !item.partial)lastFinal=item;
            prior.FontSize=pt*.65;prior.MaxWidth=usable;prior.LineHeight=pt*.98;prior.MaxHeight=prior.LineHeight;
            original.LineHeight=pt*1.07;translated.LineHeight=pt*1.37;
            original.FontSize=pt*.74;translated.FontSize=pt;
            original.MaxWidth=translated.MaxWidth=usable;
            original.MaxHeight=original.LineHeight*2;translated.MaxHeight=translated.LineHeight*3;
            translated.TextTrimming=original.TextTrimming=TextTrimming.CharacterEllipsis;
            translated.Foreground=Ink.B(item.partial?"CFDDE8":item.Side==1?"B3F5DD":"FAFDFF");
            Standing=true;ArrangeLine();expiry.Stop();
            if(item.Side!=2){
                expiry.Interval=TimeSpan.FromSeconds(Win.Limit(2.1+translated.Text.Length*.106,3.5,9));
                expiry.Start();
            }
        }
        internal void Clear(){
            trail.Stop();prior.Text="";prior.Visibility=Visibility.Collapsed;lastFinal=null;
            expiry.Stop();Standing=false;original.Text=translated.Text="";if(IsVisible)Hide();
        }
        internal void End(){Clear();guard.Stop();}
        protected override void OnClosed(EventArgs e){expiry.Stop();trail.Stop();guard.Dispose();base.OnClosed(e);}
    }
}
