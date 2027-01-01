// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class FilmDeck {
        sealed class ImageArea:FrameworkElement {
            readonly FilmDeck deck;
            internal ImageArea(FilmDeck owner){deck=owner;}
            protected override void OnRender(DrawingContext ctx){
                double w=ActualWidth,h=ActualHeight;
                ctx.DrawRectangle(Ink.B(deck.full?"000000":"0C1320"),null,new Rect(0,0,w,h));
                if(!deck.ready||deck.disposed||w<1||h<1)return;
                if(deck.source.HasVideo&&deck.source.NaturalVideoWidth>0&&deck.source.NaturalVideoHeight>0){
                    double a=deck.source.NaturalVideoWidth,b=deck.source.NaturalVideoHeight;
                    double k=Math.Min(w/a,h/b);
                    ctx.DrawVideo(deck.source,new Rect((w-k*a)/2,(h-k*b)/2,k*a,k*b));return;
                }
                // A visual cue for an audio-only file; it does not capture an input level.
                double gap=Math.Min(12,w/49),mid=h*.37;
                for(int i=-15;i<=15;i++){
                    double height=gap*(1.3+4*Math.Abs(Math.Cos(i*.62)*Math.Sin(i*.97+.6)))*(1-.035*Math.Abs(i));
                    ctx.DrawRoundedRectangle(Ink.B(Math.Abs(i)<5?"A8D7FF":"4972AB"),null,
                        new Rect(w*.5+i*gap-.23*gap,mid-.5*height,.46*gap,height),gap*.22,gap*.22);
                }
            }
        }
        sealed class PlayerView {
            readonly FilmDeck deck;
            readonly bool big;
            readonly ImageArea image;
            readonly TextBlock time,hint,lineHeading;
            internal readonly TextBlock Caption;
            readonly Border cueBox;
            readonly Slider seek;
            readonly ProgressBar translationBar=new ProgressBar{Height=7,Minimum=0,Maximum=100,Foreground=Ink.B(U.Accent),Background=Ink.B(U.BorderInk)};
            readonly TextBlock translationLabel=U.Line("",12.2,U.Accent,true);
            readonly StackPanel translationState=U.Stack();
            readonly Button play,format,speed,volume,toggle,font,previous,more;
            readonly StackPanel rows;
            readonly FrameworkElement transcript;
            readonly ColumnDefinition side;
            readonly Button follow;
            readonly Grid body;
            readonly Border shell;
            readonly Grid picture;
            readonly Border controls;
            internal bool ChoosingOutput;
            internal bool Held{get{return ChoosingOutput || controls.IsMouseCaptureWithin || controls.IsKeyboardFocusWithin && Keyboard.IsKeyDown(Key.Tab);}}
            internal bool ControlsShown{get{return controls.Visibility==Visibility.Visible;}}
            internal void ShowControls(bool show){
                if(!big)return;
                bool cinema=deck.full;
                controls.Visibility=!cinema||show?Visibility.Visible:Visibility.Collapsed;
                picture.Cursor=cinema&&!show?Cursors.None:Cursors.Hand;
                int margin=cinema?(show?126:Math.Max(22,(int)(picture.ActualHeight*.055))):24;
                cueBox.Margin=new Thickness(20,0,20,margin);
            }
            internal FrameworkElement Root;
            internal int Page;
            int shown=-1,lastPage=-1,lastCue=-2;
            bool sliding,tracking=true;
            const int PageSize=6;
            internal PlayerView(FilmDeck owner,bool large){
                deck=owner;big=large;
                image=new ImageArea(deck);
                picture=new Grid{ClipToBounds=true,Background=Ink.B("0C1320"),MinHeight=110,Cursor=Cursors.Hand};
                picture.Children.Add(image);
                hint=U.T("",big?15:12.2,"F2F6FF",true);hint.TextAlignment=TextAlignment.Center;
                var badge=U.B(hint,"A609121F",7,5);
                badge.HorizontalAlignment=HorizontalAlignment.Center;badge.VerticalAlignment=VerticalAlignment.Top;
                badge.Margin=new Thickness(12,9,12,0);picture.Children.Add(badge);
                Caption=U.Raw("",16,"FFFFFF",true);
                Caption.TextAlignment=TextAlignment.Center;
                cueBox=U.B(Caption,"CD080C15",6,7);
                cueBox.HorizontalAlignment=HorizontalAlignment.Center;cueBox.VerticalAlignment=VerticalAlignment.Bottom;
                cueBox.Margin=new Thickness(big?20:9,0,big?20:9,big?24:8);
                picture.Children.Add(cueBox);
                picture.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                    e.Handled=true;
                    if(big)deck.PictureClick(e.ClickCount);else deck.Toggle();
                };
                picture.SizeChanged+=delegate{Fit(picture);};
                play=U.Btn("播放",deck.Toggle,"primary",null,33,12.9);
                time=U.Line("00:00 / 00:00",11.9,U.Main,true);
                time.TextAlignment=TextAlignment.Right;
                seek=new Slider{Minimum=0,Maximum=1,SmallChange=1000,LargeChange=5000,IsMoveToPointEnabled=true,Height=26,
                    VerticalAlignment=VerticalAlignment.Center,ToolTip="拖动进度，字幕跟随画面"};
                System.Windows.Automation.AutomationProperties.SetName(seek,"播放位置");
                seek.ValueChanged+=delegate{if(!sliding)deck.Seek((int)seek.Value);};
                speed=U.Btn("1×",deck.Rate,"",null,31,12.4);speed.ToolTip=I18n.T("点击切换 0.5 至 2 倍速");
                format=U.Btn("",deck.Format,"active",null,31,12.3);
                volume=U.Btn("静音",deck.Mute,"",null,31,12.2);
                font=U.Btn("",deck.Font,"",null,31,12.1);
                toggle=U.Btn(big?"全屏":"放大观看",delegate{if(big)deck.Full();else deck.Expand();},"active",null,31,12.4);
                toggle.ToolTip=big?"F11 或双击画面切换全屏，Esc 返回":"在大窗口中观看并查看字幕列表";
                var transport=U.Row(new UIElement[]{play,null,seek,null,time},70,8,0,7,126);
                Button output=null;
                output=U.Btn("输出 ▾",delegate{
                    var menu=new ContextMenu();
                    foreach(var entry in CoreSound.Ports(false)){
                        var port=entry;
                        if(CoreSound.VirtualOutput(port))continue;
                        string label=CoreSound.Follows(port.Id)?port.Name+"    "+CoreSound.LabelLocal(port.Id):port.Name;
                        var selected=new MenuItem{Header=label,IsCheckable=true,IsChecked=(deck.opt.QuickOutput??"")==port.Id};
                        selected.Click+=delegate{
                            deck.opt.QuickOutput=port.Id;deck.save();
                            if(deck.running)deck.PlaySound();
                            deck.notify(CoreSound.LabelLocal(port.Id),false);
                        };
                        menu.Items.Add(selected);
                    }
                    if(big){ChoosingOutput=true;menu.Closed+=delegate{ChoosingOutput=false;deck.Reveal();};}
                    menu.PlacementTarget=output;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;menu.IsOpen=true;
                },"",null,31,12);
                output.ToolTip="选择本地影片和即译的播放设备";
                var buttons=U.Row(new UIElement[]{format,null,font,null,speed,null,volume,null,output,null,toggle},0,4,0,4,50,4,68,4,61,4,79);
                translationState.Children.Add(U.Gap(6));translationState.Children.Add(translationLabel);
                translationState.Children.Add(U.Gap(4));translationState.Children.Add(translationBar);
                var control=U.Stack(translationState,U.Gap(7),transport,U.Gap(6),buttons);
                controls=U.B(control,"00000000",14,0);
                lineHeading=U.Line("字幕",13.2,U.Main,true);
                rows=U.Stack();
                previous=U.Btn("上一页",()=>{tracking=false;Page=Math.Max(0,Page-1);Lines(true);},"ghost",null,30,11.8);
                more=U.Btn("下一页",()=>{tracking=false;Page++;Lines(true);},"ghost",null,30,11.8);
                follow=U.Btn("跟随",()=>{tracking=true;Lines(true);},"active",null,30,11.8);
                var title=U.Row(new UIElement[]{lineHeading,previous,more,follow},0,56,56,51);
                var listing=U.Stack(title,U.Gap(5),rows);
                transcript=big?(FrameworkElement)U.Scroll(listing):listing;
                transcript.Margin=big?new Thickness(14,0,0,0):new Thickness(0,7,0,0);
                var left=new Grid();
                left.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
                left.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                if(!big){
                    picture.Height=188;
                    left.SizeChanged+=delegate{
                        var playerWindow=System.Windows.Window.GetWindow(left);
                        if(playerWindow==null)return;
                        double added=Math.Max(0,playerWindow.ActualHeight-(playerWindow is Palette?590:672));
                        picture.Height=188+Math.Min(added*.72,Math.Max(0,left.ActualWidth*.56-188));
                    };
                }
                left.Children.Add(picture);Grid.SetRow(controls,1);left.Children.Add(controls);
                body=new Grid();
                if(big){
                    body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    side=new ColumnDefinition{Width=new GridLength(324)};body.ColumnDefinitions.Add(side);
                    body.Children.Add(left);Grid.SetColumn(transcript,1);body.Children.Add(transcript);
                    body.SizeChanged+=delegate{Resize();};
                    shell=U.B(body,U.Paper,0,12);Root=shell;
                }else Root=U.Stack(left,transcript);
            }
            void Resize(){
                if(!big)return;
                bool show=!deck.full&&body.ActualWidth>=842;
                side.Width=new GridLength(show?Math.Min(365,Math.Max(279,.29*body.ActualWidth)):0);
                transcript.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                shell.Padding=deck.full?new Thickness(0):new Thickness(12);
                shell.Background=Ink.B(deck.full?"000000":U.Paper);
                Grid.SetRow(controls,deck.full?0:1);
                controls.VerticalAlignment=VerticalAlignment.Bottom;
                controls.Background=Ink.B(deck.full?"E5121A28":"00000000");
                controls.MaxWidth=deck.full?850:Double.PositiveInfinity;
                controls.Margin=deck.full?new Thickness(16,0,16,17):new Thickness(0);
                controls.Padding=deck.full?new Thickness(15,5,15,13):new Thickness(0);
                time.Foreground=Ink.B(deck.full?"FFFFFF":U.Main);
                ShowControls(deck.revealed);
            }
            void Fit(FrameworkElement picture){
                double size=(big?Math.Max(17,Math.Min(40,picture.ActualWidth*.027)):14.2)+(deck.opt.HearSize-1)*(big?4:1.7);
                double width=Math.Max(190,picture.ActualWidth-(big?70:38));
                double height=Math.Max(54,picture.ActualHeight*.72);
                Caption.MaxWidth=width;
                do{
                    Caption.FontSize=size;Caption.LineHeight=size*1.38;
                    Caption.Measure(new Size(width,Double.PositiveInfinity));
                    if(Caption.DesiredSize.Height<=height || size<=10.5)break;
                    size-=.8;
                }while(true);
            }
            void Lines(bool force){
                int count=deck.cues.Count;
                if(tracking)Page=deck.active>=0?deck.active/PageSize:deck.position==0?0:Page;
                int pages=Math.Max(1,(count+PageSize-1)/PageSize);
                Page=Math.Min(Page,pages-1);
                if(!force&&shown==deck.revision&&lastPage==Page&&lastCue==deck.active)return;
                lastPage=Page;lastCue=deck.active;shown=deck.revision;
                lineHeading.Text="字幕  "+count+(pages>1?"  ·  "+(Page+1)+"/"+pages:"");
                previous.IsEnabled=Page>0;more.IsEnabled=Page+1<pages;
                follow.Content=tracking?"跟随中":"跟随";
                System.Windows.Automation.AutomationProperties.SetName(follow,(string)follow.Content);
                rows.Children.Clear();
                if(count==0){
                    rows.Children.Add(U.T(deck.processing?"正在识别对白，第一句译好后就能边看边译。":"点「开始预译」生成字幕。可点任意一句跳到对应位置。",12.6,U.Soft));
                    return;
                }
                for(int i=Page*PageSize;i<Math.Min((Page+1)*PageSize,count);i++){
                    int index=i;var line=deck.cues[i];bool on=index==deck.active;
                    string text=FilmFile.Subtitle(line,deck.opt.HearDual);
                    var item=U.Btn("",delegate{tracking=true;deck.Jump(index);},on?"active":"",null,Double.NaN,12.4);
                    item.HorizontalContentAlignment=HorizontalAlignment.Stretch;item.Padding=new Thickness(8,7,8,7);
                    var words=U.Raw(text,12.6,on?U.Accent:U.Main,on);words.LineHeight=18;
                    var stamp=U.Line(Time(line.startMs),11.7,on?U.Accent:U.Soft,true);
                    stamp.VerticalAlignment=VerticalAlignment.Top;
                    item.Content=U.Row(new UIElement[]{stamp,words},line.startMs<3600000?46:63,0);
                    item.Margin=new Thickness(0,0,2,5);item.ToolTip=I18n.T("从此句开始播放");
                    System.Windows.Automation.AutomationProperties.SetName(item,"跳转 "+Time(line.startMs)+" "+text);
                    rows.Children.Add(item);
                }
            }
            internal void Update(bool force,bool changed){
                if(force){
                    image.InvalidateVisual();Resize();
                    format.Content=deck.opt.HearDual?"双语字幕":"只看译文";
                    font.Content="字号 · "+new[]{"小","中","大"}[deck.opt.HearSize];
                    toggle.Content=big?(deck.full?"退出全屏":"全屏"):"放大观看";
                }
                string msg=deck.broken?"此格式无法播放，可阅读下方字幕":!deck.ready?"正在打开本地文件…":
                    deck.waiting?"等待下一段译文，译好后自动续播":deck.finished?"已播完":
                    !deck.source.HasVideo?"本地音频":!deck.requested&&deck.position==0?(deck.processing?"预译中 · 可点播放":"点击画面播放"):"";
                hint.Text=msg;
                ((FrameworkElement)hint.Parent).Visibility=msg==""?Visibility.Collapsed:Visibility.Visible;
                if(changed||force){
                    string subtitle=deck.active<0?"":FilmFile.Subtitle(deck.cues[deck.active],deck.opt.HearDual);
                    Caption.Text=subtitle;cueBox.Visibility=subtitle==""?Visibility.Collapsed:Visibility.Visible;
                    Fit((FrameworkElement)image.Parent);
                }
                play.Content=deck.requested?"暂停":deck.finished?"重播":"播放";
                play.IsEnabled=deck.ready&&!deck.broken;
                speed.Content=deck.rates[deck.rate].ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"×";
                translationState.Visibility=!(big&&deck.full)&&(deck.processing||deck.translatedFile)?Visibility.Visible:Visibility.Collapsed;
                if(deck.translatedFile&&!deck.processing){translationLabel.Text="预译完成   100%    ·    "+deck.cues.Count+" 条字幕";translationBar.IsIndeterminate=false;translationBar.Value=100;}
                if(deck.processing){
                    bool known=deck.duration>0;
                    int percent=known?(int)Math.Min(99,100L*deck.decoded/deck.duration):0;
                    translationBar.IsIndeterminate=!known||deck.decoded==0;
                    translationBar.Value=percent;
                    translationLabel.Text=(deck.decoded==0?"正在准备预译…":"预译进度   "+(known?percent+"%    ":"")+Time(deck.decoded)+(known?" / "+Time(deck.duration):""))+"    ·    "+deck.cues.Count+" 条字幕";
                }
                volume.ToolTip=deck.speakerName;
                volume.Content=deck.muted?"取消静音":"静音";
                sliding=true;
                seek.Maximum=Math.Max(1,deck.duration);
                seek.IsEnabled=deck.ready;seek.Value=Math.Min(deck.position,seek.Maximum);
                sliding=false;
                time.Text=Time(deck.position)+" / "+Time(deck.duration);
                foreach(var b in new[]{play,volume,format,font,toggle,speed}){
                    string name=(string)b.Content;
                    if(System.Windows.Automation.AutomationProperties.GetName(b)!=name)
                        System.Windows.Automation.AutomationProperties.SetName(b,name);
                }
                if(!deck.full)Lines(force);
            }
        }
    }
}
