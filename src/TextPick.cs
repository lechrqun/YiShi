// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace YiShi {
    internal sealed partial class Controller {
        TextPick selectingText;
        bool snapshotPending;
        int shotTicket;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetClipboardSequenceNumber();
#if DEV
        internal Action<System.Windows.DataObject> ShotClipboardSink;
#endif
        internal bool PublishShot(string path,int ticket,uint sequence){
            if(closed || ticket!=shotTicket || !Opt.AutoCopyShots)return false;
            var data=ShotStore.ClipboardImage(path);
#if DEV
            if(ShotClipboardSink==null)return false;
            ShotClipboardSink(data);
#else
            if(sequence!=GetClipboardSequenceNumber())return false;
            Clipboard.SetDataObject(data,true);
#endif
            return true;
        }
        void EndPick(){
            var picker=selectingText;selectingText=null;
            if(picker!=null)picker.Close();
        }
        internal static bool MatchesSnapshot(Result requested,Result shown,IntPtr expected,IntPtr current,bool refreshing){
            return !refreshing && requested!=null && requested==shown && current!=IntPtr.Zero && expected==current;
        }
        bool CurrentSnapshot(Result data){
            return Layer.IsVisible && MatchesSnapshot(data,Layer.Face.Data,foreground,ReadForeground(),
                Fx.AwaitingCover || Busy && Opt.Follow && usePolling);
        }
        internal void UseTranslation(bool save){
            if(closed || selectingText!=null || snapshotPending || !On)return;
            Menu.Dismiss();Hint.Clear();
            var data=Layer.Face.Data;
            if(data==null || !Layer.IsVisible || data.Labels.Count==0 || Fx.AwaitingCover || Busy && Opt.Follow && usePolling){
                Hint.Tell(Wand,"等译文出现后再试",2100);return;
            }
            int id=revision;snapshotPending=true;
            var defer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
            defer.Tick+=delegate{
                defer.Stop();snapshotPending=false;
                if(closed || id!=revision || !On)return;
                if(!CurrentSnapshot(data)){
                    Hint.Tell(Wand,"页面已切换，请在当前译文重试",2300);return;
                }
                try{
                    var area=data.Area;
#if DEV
                    if(SyntheticSource==null && (Guard.OnlyWindow==IntPtr.Zero || !Win.WindowBox(Guard.OnlyWindow).Contains(area)))return;
#endif
                    Frame frame;
                    using(var grab=new Grabber()){
#if DEV
                        grab.SyntheticSource=SyntheticSource;
                        if(grab.SyntheticSource==null)
#endif
                        Win.DwmFlush();
                        grab.Grab(area,Guard);frame=grab.Copy(area,null);
                    }
                    // A foreground switch can occur while DWM is flushing.
                    if(!CurrentSnapshot(data)){
                        Hint.Tell(Wand,"页面已切换，请在当前译文重试",2300);return;
                    }
                    var image=SnapshotImage(frame,Layer.Face.Shield,data,Layer.Face.Dark);
                    if(save){
                        string folder=ShotStore.Folder(Opt);
                        int ticket=++shotTicket;bool copy=Opt.AutoCopyShots;
                        uint sequence=copy?GetClipboardSequenceNumber():0;
                        Task.Run(delegate{
                            string file=null;
                            try{file=SavePNG(image,folder);Diagnostics.Mark(LogKind.截图已保存);}
                            catch{Diagnostics.Mark(LogKind.截图未保存);}
                            After(delegate{
                                if(closed || ticket!=shotTicket)return;
                                string msg=file==null?"截图保存失败，请检查可用空间和目录权限":"已保存到截图相册";
                                if(file!=null && copy){
                                    try{msg=PublishShot(file,ticket,sequence)?"已存相册并复制图片，按 Ctrl + V 粘贴":"已存相册，剪贴板已变化，未覆盖";}
                                    catch{msg="已存相册，剪贴板忙，请在相册里复制";}
                                }
                                Hint.Tell(Wand,msg,3200);
                            });
                        });
                        return;
                    }
                    var text=new PickLines(data,frame.Shield);
                    if(text.Count==0){Hint.Tell(Wand,"当前没有可选取的译文",1800);return;}
                    bool restart=Opt.Follow && usePolling;
                    var pick=new TextPick(image,text);
                    // A one-shot translation may still be publishing partial lines.
                    // Leave it running behind the frozen pane. Only the live polling
                    // loop must pause so it never samples the selection itself.
                    if(restart)Cancel();
                    int frozen=revision;selectingText=pick;
                    pick.Closed+=delegate{
                        if(selectingText!=pick)return;
                        selectingText=null;
                        if(closed || !On || frozen!=revision)return;
                        bool copied=pick.Copied;
                        if(!String.IsNullOrWhiteSpace(pick.Requested))After(delegate{OpenReading(pick.Requested,Opt.Target);});
                        if(!restart){
                            if(copied)Hint.Tell(Wand,"已复制选中的译文",1900);
                            return;
                        }
                        // Let Windows restore focus after closing the picker. If
                        // Alt+Tab closed it, reuse the foreground transition guard
                        // instead of restoring old runs over the new application.
                        var resume=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
                        resume.Tick+=delegate{
                            if(closed || !On || frozen!=revision || selectingText!=null){resume.Stop();return;}
                            IntPtr front=ReadForeground();
                            if(front==IntPtr.Zero || CapturePause.Active(front))return;
                            resume.Stop();
                            if(front!=foreground){
                                Layer.Update(null,Opt.Dark);Last=null;passages.Clear();
                                Watch();
                            }
                            if(frozen==revision){
#if DEV
                                if(SyntheticResume!=null)SyntheticResume();else
#endif
                                Begin(false);
                            }
                            if(copied)Hint.Tell(Wand,"已复制选中的译文",1900);
                        };
                        resume.Start();
                    };
                    pick.Present(area);pick.Activate();pick.Focus();
                }catch{
                    if(selectingText!=null)selectingText.Close();
                    Hint.Tell(Wand,"当前画面无法读取，请重试",2300);
                }
            };
            defer.Start();
        }
        internal static unsafe BitmapSource SnapshotImage(Frame frame,EditMap shown,Result overlay=null,bool dark=false){
            if(frame.Width<=0 || frame.Height<=0 || frame.Data.Length!=checked(frame.Width*frame.Height*4))
                throw new ArgumentException("无效的截图尺寸");
            // Grab already masks the current edits. Include any extra geometry
            // protecting the displayed overlay, even during a focus transition.
            if(shown!=null && !shown.Same(frame.Shield)){
                var bounds=frame.Shield.Bounds.Concat(shown.Bounds).Distinct().ToArray();
                frame.Shield=new EditMap(bounds,frame.Shield.Active,frame.Shield.Composer);
            }
            if(frame.Shield.Bounds.Length!=0){
                fixed(byte* data=frame.Data)Grabber.Mask((IntPtr)data,frame.Area,frame.Shield);
            }
            var image=BitmapSource.Create(frame.Width,frame.Height,96,96,PixelFormats.Bgr32,null,frame.Data,frame.Width*4);
            image.Freeze();
            if(overlay==null || overlay.Area!=frame.Area)return image;
            return FinishSnapshot(frame,image,overlay,dark);
        }
        // Input pixels stay masked for recognition. For the exported picture,
        // fill the mask from the surrounding paper and redraw the current text
        // without the live tracking layer's small transparency.
        static BitmapSource FinishSnapshot(Frame frame,BitmapSource image,Result page,bool dark){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.DrawImage(image,new Rect(0,0,frame.Width,frame.Height));
                foreach(var screen in frame.Shield.Bounds){
                    var area=EditMap.Local(frame.Area,screen);
                    if(area.Width<=0 || area.Height<=0)continue;
                    var shade=MarginColor(frame,area);
                    dc.DrawRectangle(new SolidColorBrush(shade),null,new Rect(area.X,area.Y,area.Width,area.Height));
                }
                if(page.Labels.Any(l=>l.Fit.Original!=null))
                    TranslationFace.Draw(dc,page,dark,frame.Shield);
            }
            var picture=new RenderTargetBitmap(frame.Width,frame.Height,96,96,PixelFormats.Pbgra32);
            picture.Render(visual);picture.Freeze();return picture;
        }
        static Color MarginColor(Frame f,System.Drawing.Rectangle r){
            // Read a sparse ring outside the redaction. A single solid color
            // cannot reproduce any text or controls in the protected field.
            var values=new List<int>();
            for(int x=r.Left;x<r.Right;x+=Math.Max(1,r.Width/42)){
                foreach(int y in new[]{r.Top-3,r.Bottom+2}){
                    if(y<0||y>=f.Height)continue;
                    int p=4*(y*f.Width+x);
                    values.Add((f.Data[p+2]<<16)|(f.Data[p+1]<<8)|f.Data[p]);
                }
            }
            if(values.Count==0)return Color.FromRgb(128,128,128);
            int c=values.GroupBy(v=>v).OrderByDescending(g=>g.Count()).First().Key;
            return Color.FromRgb((byte)(c>>16),(byte)(c>>8),(byte)c);
        }
        internal static string SavePNG(BitmapSource image,string folder){
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"一式-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png");
            var encoder=new PngBitmapEncoder();
            var info=new BitmapMetadata("png");
            info.SetQuery("/tEXt/{str=Software}","YiShi 1.0.0");
            encoder.Frames.Add(BitmapFrame.Create(image,null,info,null));
            using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))encoder.Save(stream);
            return path;
        }
    }
    internal sealed class PickLines {
        sealed class Line {
            internal readonly Rect Slot,InkBounds;
            internal readonly int Offset,Length;
            readonly double scale,overhang;
            FormattedText glyphs;
            int[] marks;
            double[] xs;
            internal Line(int offset,Rect slot,FormattedText text,int length,double x,double width,double sx,double left){
                Offset=offset;Slot=slot;Length=length;glyphs=text;scale=sx;overhang=left;
                InkBounds=new Rect(x,slot.Y,width*sx,slot.Height);
            }
            // Whole-line selection only needs the endpoints. Measure character
            // boundaries lazily on the first drag over this particular row.
            internal int Nearest(double x,string all){
                if(xs==null){
                    marks=StringInfo.ParseCombiningCharacters(all.Substring(Offset,Length)).Concat(new[]{Length}).ToArray();
                    xs=new double[marks.Length];xs[0]=InkBounds.Left;
                    for(int j=1;j<xs.Length-1;j++){
                        int from=marks[j];
                        var g=glyphs.BuildHighlightGeometry(new Point(),from,marks[j+1]-from);
                        double dx=g==null || g.Bounds.IsEmpty?InkBounds.Width*j/(xs.Length-1):(g.Bounds.Left-overhang)*scale;
                        xs[j]=Math.Max(xs[j-1],Math.Min(InkBounds.Right,InkBounds.Left+dx));
                    }
                    xs[xs.Length-1]=InkBounds.Right;glyphs=null;
                }
                int i=0;while(i+1<xs.Length && x>(xs[i]+xs[i+1])*.5)i++;
                return Offset+marks[i];
            }
            internal double Boundary(int index){
                if(index==0)return InkBounds.Left;
                if(index==Length)return InkBounds.Right;
                return xs[Array.BinarySearch(marks,index)];
            }
        }
        readonly List<Line> lines=new List<Line>();
        readonly string all;
        int a,b;
        internal int Count{get{return lines.Count;}}
        internal bool Selected{get{return a!=b;}}
        internal string Text{get{return all.Substring(Math.Min(a,b),Math.Abs(b-a));}}
        internal PickLines(Result data,EditMap shield){
            var sb=new System.Text.StringBuilder();
            var visible=new System.Drawing.Rectangle(0,0,data.Area.Width,data.Area.Height);
            var family=TranslationFace.Family(data.Target);
            foreach(var lab in data.Labels.Where(l=>!String.IsNullOrWhiteSpace(l.Value) && l.Rect.Width>=2 && l.Rect.Height>=3 &&
                visible.Contains(l.Rect) && !shield.Blocks(data.Area,l.Rect))
                .OrderBy(l=>l.Rect.Top).ThenBy(l=>l.Rect.Left)){
                var rect=lab.Rect;var fit=lab.Fit;
                if(lines.Count>0)sb.AppendLine();
                if(fit.Desktop!=null){
                    double compressed;
                    var parts=fit.Desktop.Layout(lab,family,out compressed);
                    double height=rect.Height/(double)fit.Desktop.Lines;
                    int offset=0;
                    for(int i=0;i<parts.Length;i++){
                        var part=parts[i];
                        if(part.Length==0)continue;
                        int at=lab.Value.IndexOf(part,offset,StringComparison.Ordinal);
                        if(at<0)at=offset;
                        var glyphs=Ink.Words(part,fit.Em,Brushes.White,false,1,family);
                        var row=new Rect(rect.X,rect.Y+height*i,rect.Width,height);
                        double width=Math.Min((rect.Width-2)/compressed,glyphs.Width);
                        double start=rect.X+(rect.Width-width*compressed)*.5;
                        lines.Add(new Line(sb.Length+at,row,glyphs,part.Length,start,width,compressed,0));
                        offset=at+part.Length;
                    }
                }else{
                    var ft=Ink.Words(lab.Value,Math.Max(1,fit.Em*(TranslationFace.Asian(data.Target)?.92:1)),Brushes.White,fit.Bold,1,family);
                    double w=Math.Max(.1,ft.Width-ft.OverhangLeading-ft.OverhangTrailing);
                    double available=fit.Align==1?rect.Width:fit.Align==2?fit.Anchor-rect.Left:rect.Right-fit.Anchor;
                    double scale=Math.Min(1,Math.Max(1,available)/w);
                    double x=fit.Align==1?rect.X+(rect.Width-scale*w)*.5:fit.Align==2?fit.Anchor-scale*w:fit.Anchor;
                    var slot=new Rect(rect.X,rect.Y,rect.Width,rect.Height);
                    lines.Add(new Line(sb.Length,slot,ft,lab.Value.Length,x,w,scale,ft.OverhangLeading));
                }
                sb.Append(lab.Value);
            }
            all=sb.ToString();
        }
        internal void All(){a=0;b=all.Length;}
        internal bool PointAt(Point p,bool begin,bool whole){
            double best=Double.MaxValue;Line hit=null;
            foreach(var line in lines){
                var r=line.Slot;
                double dx=Math.Max(0,Math.Max(r.Left-p.X,p.X-r.Right)),dy=Math.Max(0,Math.Max(r.Top-p.Y,p.Y-r.Bottom));
                double d=dx*dx+dy*dy*9;
                if(d<best){best=d;hit=line;}
            }
            if(hit==null || begin && best>400){if(begin)a=b=0;return false;}
            if(whole){a=hit.Offset;b=a+hit.Length;return false;}
            b=hit.Nearest(p.X,all);if(begin)a=b;
            return true;
        }
        internal int Obstructed(Rect region){
            int count=0;
            foreach(var line in lines){
                if(!region.IntersectsWith(line.InkBounds))continue;
                count++;
                if(Math.Min(a,b)<line.Offset+line.Length && Math.Max(a,b)>line.Offset)count+=lines.Count;
            }
            return count;
        }
        internal IEnumerable<Rect> Highlight(){
            foreach(var line in lines){
                int lo=Math.Max(0,Math.Min(a,b)-line.Offset),hi=Math.Min(line.Length,Math.Max(a,b)-line.Offset);
                if(hi<=lo)continue;
                double left=line.Boundary(lo),right=line.Boundary(hi);
                yield return new Rect(left,line.Slot.Y,Math.Max(1,right-left),line.Slot.Height);
            }
        }
    }
    internal sealed class TextPick:FloatWindow {
        internal bool Copied;
        internal string Requested;
        internal TextPick(BitmapSource image,PickLines text):base(false,true){
            var pane=new Pane(image,text);Content=pane;
            Deactivated+=delegate{if(IsVisible)Close();};
            Action copy=delegate{
                if(!text.Selected)return;
                try{Clipboard.SetDataObject(ManualPaste.PrivateText(text.Text),true);Copied=true;}
                catch{pane.Failed=true;pane.InvalidateVisual();return;}
                Close();
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;Close();}
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.A){e.Handled=true;text.All();pane.InvalidateVisual();}
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.C){e.Handled=true;copy();}
            };
            MouseRightButtonDown+=delegate{if(text.Selected)copy();else Close();};
            pane.Copy=copy;pane.ReadSelection=delegate{if(text.Selected){Requested=text.Text;Close();}};pane.Exit=Close;
        }
        sealed class Pane:FrameworkElement {
            readonly BitmapSource image;
            readonly PickLines text;
            internal Action Copy,Exit,ReadSelection;
            internal bool Failed;
            Rect copy,exit,read;
            internal Pane(BitmapSource image,PickLines text){
                this.image=image;this.text=text;Cursor=Cursors.IBeam;
                MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
                    var p=e.GetPosition(this);
                    if(exit.Contains(p)){Exit();return;}
                    if(copy.Contains(p)){Copy();return;}
                    if(read.Contains(p)){ReadSelection();return;}
                    if(text.PointAt(ImagePoint(p),true,e.ClickCount>=2))CaptureMouse();
                    InvalidateVisual();
                };
                MouseMove+=delegate(object s,MouseEventArgs e){
                    var p=e.GetPosition(this);
                    Cursor=copy.Contains(p)||read.Contains(p)||exit.Contains(p)?Cursors.Hand:Cursors.IBeam;
                    if(IsMouseCaptured){text.PointAt(ImagePoint(p),false,false);InvalidateVisual();}
                };
                MouseLeftButtonUp+=delegate{if(IsMouseCaptured)ReleaseMouseCapture();};
            }
            Point ImagePoint(Point p){return new Point(p.X*image.PixelWidth/ActualWidth,p.Y*image.PixelHeight/ActualHeight);}
            protected override void OnRender(DrawingContext d){
                d.DrawImage(image,new Rect(0,0,ActualWidth,ActualHeight));
                d.PushTransform(new ScaleTransform(ActualWidth/image.PixelWidth,ActualHeight/image.PixelHeight));
                foreach(var r in text.Highlight())d.DrawRectangle(Ink.B("80549FFF"),null,r);
                d.Pop();
                copy=exit=read=Rect.Empty;
                if(ActualWidth<155 || ActualHeight<100)return;
                double w=ActualWidth>550?527:ActualWidth>225?209:140,x=(ActualWidth-w)/2,y=ActualHeight-46;
                // Keep the buttons away from the first or last translated row,
                // even before the user starts dragging.
                int best=Int32.MaxValue;
                foreach(double pos in new[]{y,8.0,(ActualHeight-37)*.5}){
                    var r=new Rect(ImagePoint(new Point(x,pos-4)),ImagePoint(new Point(x+w,pos+41)));
                    int overlap=text.Obstructed(r);
                    if(overlap<best){best=overlap;y=pos;}
                    if(best==0)break;
                }
                var bar=new Rect(x,y,w,37);
                Ink.Rounded(d,bar,14,Ink.B("F51A203B"),null);
                if(w>=485)Ink.Txt(d,Failed?"剪贴板忙，请重试":"拖选译文 · 双击整行 · Ctrl+A 全选 · Esc 退出",x+15,y+18,13,"F6F7FF",false,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                copy=new Rect(x+w-131,y,71,37);exit=new Rect(x+w-60,y,60,37);
                if(w>=206){
                    read=new Rect(x+w-200,y,68,37);
                    Ink.Txt(d,"朗读",read.X+15,y+18,14,text.Selected?"94F5D3":"8994AF",true,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                }
                Ink.Txt(d,"复制",copy.X+16,y+18,14,text.Selected?"94F5D3":"8994AF",true,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                Ink.Txt(d,"退出",exit.X+11,y+18,14,"F6F7FF",false,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            }
        }
    }
}
