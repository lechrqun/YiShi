// SPDX-License-Identifier: GPL-3.0-only
#if DEV
// Offscreen fixture. Never opens a window, captures a screen, reads preferences
// or interacts with the system clipboard. All pixels come from DrawingVisual.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal static class PickProof {
        static readonly StringBuilder report=new StringBuilder();
        static int count;
        static void Assert(bool value,string description){
            if(!value)throw new InvalidOperationException(description);
            report.AppendLine("PASS "+description);count++;
        }
        static Label RowAt(string text,int x,int y,int w,int align=0,int height=36){
            var slot=new Box(x,y,w,height);
            return new Label(new Row(slot,"fixture"){
                Fit=new LineFit{Slot=slot,Cy=y+height*.5,Anchor=align==2?slot.Right:x,Align=align,Em=23,Paper=Colors.White,Color=Ink.C("172340")}
            },text);
        }
        static Box World(Box area,Box region){region.Offset(area.Left,area.Top);return region;}
        static byte[] Pixels(BitmapSource image){
            var bgr=new FormatConvertedBitmap(image,PixelFormats.Bgr32,null,0);
            var pixels=new byte[bgr.PixelWidth*bgr.PixelHeight*4];bgr.CopyPixels(pixels,bgr.PixelWidth*4,0);
            return pixels;
        }
        static bool Solid(byte[] bytes,int stride,Box local,int value){
            for(int y=local.Top;y<local.Bottom;y++)for(int x=local.Left;x<local.Right;x++){
                int p=4*(stride*y+x);
                for(int i=0;i<3;i++)if(bytes[p+i]!=value)return false;
            }
            return true;
        }
        static bool SameRGB(byte[] a,byte[] b){
            if(a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(i%4!=3 && a[i]!=b[i])return false;
            return true;
        }
        static void Run(string output){
            var area=new Box(-1261,315,740,428);
            var page=new Result{Area=area,Target="zh"};
            var previous=new Result{Area=area,Target="zh"};
            var host=new IntPtr(21);var next=new IntPtr(22);
            Assert(Controller.MatchesSnapshot(page,page,host,host,false),"stable rendered page accepted");
            Assert(!Controller.MatchesSnapshot(previous,page,host,host,false),"replaced page rejected before and after read");
            Assert(!Controller.MatchesSnapshot(page,page,host,next,false),"foreground switch rejected even if old labels remain");
            Assert(!Controller.MatchesSnapshot(page,page,host,host,true),"in-progress follow refresh cannot use old page");
            Assert(!Controller.MatchesSnapshot(page,page,IntPtr.Zero,IntPtr.Zero,false),"missing foreground rejected");
            var top=RowAt("一式翻译",32,34,260);
            var mid=RowAt("学习新语言",32,98,676,1);
            var right=RowAt("欢迎使用",345,162,363,2);
            var hidden=RowAt("合成的输入内容",32,233,432);
            var old=RowAt("被保护的编辑框",32,294,432);
            page.Labels.AddRange(new[]{mid,old,right,hidden,top,RowAt("  ",620,233,78),
                RowAt("outside",-1,0,86),RowAt("outside",700,20,180),RowAt("thin",350,17,1)});
            var visual=new DrawingVisual();
            using(var d=visual.RenderOpen()){
                d.DrawRectangle(Ink.B("EBEFF6"),null,new Rect(0,0,area.Width,area.Height));
                TranslationFace.Draw(d,page,false);
            }
            var scene=new RenderTargetBitmap(area.Width,area.Height,96,96,PixelFormats.Pbgra32);scene.Render(visual);
            var source=Pixels(scene);
            var first=World(area,hidden.Rect);var second=World(area,old.Rect);
            var partial=new Box(area.Left-12,area.Top+360,92,95);
            var current=new EditMap(new[]{first,partial},new[]{first},Box.Empty);
            var displayed=new EditMap(new[]{second},new[]{second},Box.Empty);
            Frame frame;
            int readings=0;
            using(var grab=new Grabber{SyntheticSource=delegate{readings++;return source;}})
            using(var guard=new EditGuard()){
                grab.Grab(area,guard);frame=grab.Copy(area,null);
            }
            Assert(readings==1 && source.SequenceEqual(frame.Data),"isolated synthetic Grabber reads only supplied pixels");
            frame.Shield=current;
            var image=Controller.SnapshotImage(frame,displayed);
            Assert(image.IsFrozen && image.PixelWidth==740 && image.PixelHeight==428,"frozen snapshot has physical dimensions");
            Assert(!Solid(source,area.Width,hidden.Rect,128),"test pixels existed before masking");
            Assert(Solid(frame.Data,area.Width,hidden.Rect,128),"current input fully masked");
            Assert(Solid(frame.Data,area.Width,old.Rect,128),"displayed input remains masked after focus change");
            Assert(Solid(frame.Data,area.Width,new Box(0,360,80,68),128) &&
                !Solid(frame.Data,area.Width,new Box(80,360,1,68),128),"input clipped correctly at negative monitor coordinates");
            Assert(!Solid(frame.Data,area.Width,top.Rect,255),"visible translated glyphs remain after masking");
            var saved=Task.Run(delegate{return Controller.SavePNG(image,Path.Combine(output,"译文截图"));}).Result;
            BitmapFrame loaded;
            using(var file=File.OpenRead(saved))loaded=BitmapFrame.Create(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            Assert(loaded.PixelWidth==area.Width && loaded.PixelHeight==area.Height && SameRGB(frame.Data,Pixels(loaded)),
                "PNG round trip preserves every visible RGB pixel");
            top.Fit.Original=new SourceRun(frame,top.Rect);
            for(int k=0;k<3;k++)frame.Data[4*((top.Rect.Y+8)*area.Width+top.Rect.Right-15)+k]=251;
            var clean=Pixels(Controller.SnapshotImage(frame,displayed,page,false));
            Assert(Solid(clean,area.Width,new Box(top.Rect.Right-22,top.Rect.Y+5,19,17),255),"opaque repaint removes residual source glyphs");
            foreach(var masked in new[]{old.Rect,hidden.Rect}){
                bool ok=true;
                for(int y=masked.Top;y<masked.Bottom;y++)for(int x=masked.Left;x<masked.Right;x++){
                    int j=4*(y*area.Width+x);
                    ok &= clean[j]==246 && clean[j+1]==239 && clean[j+2]==235;
                }
                Assert(ok,"masked edits use background only, including previous focus");
            }
            var lines=new PickLines(page,frame.Shield);
            Assert(lines.Count==3,"skip hidden, invisible, blank and out-of-bounds labels");
            lines.All();
            var wanted=String.Join(Environment.NewLine,top.Value,mid.Value,right.Value);
            Assert(lines.Text==wanted,"select all in visual reading order, excluding masked content");
            var package=ManualPaste.PrivateText(lines.Text);
            Assert(package.GetText(TextDataFormat.UnicodeText)==wanted &&
                package.GetDataPresent("CanUploadToCloudClipboard",false) && package.GetDataPresent("CanIncludeInClipboardHistory",false),
                "in-memory private Unicode payload without accessing clipboard");
            var hits=lines.Highlight().ToArray();
            Assert(hits.Length==3 && Math.Abs(hits[0].Left-32)<.01 && Math.Abs(hits[1].Left+hits[1].Width/2-370)<.01 &&
                Math.Abs(hits[2].Right-708)<.01,"left, centered and right-aligned selections");
            double start=hits[0].Left,step=hits[0].Width/4;
            Assert(lines.PointAt(new Point(start+step,49),true,false) && lines.PointAt(new Point(start+step*3,49),false,false) &&
                lines.Text=="式翻","drag two internal CJK characters");
            lines.PointAt(new Point(start+step*3,49),true,false);lines.PointAt(new Point(start+step,49),false,false);
            Assert(lines.Text=="式翻" && lines.Highlight().Count()==1,"reverse selection");
            lines.PointAt(new Point(hits[1].Right,112),false,false);
            Assert(lines.Text=="译"+Environment.NewLine+mid.Value && lines.Highlight().Count()==2,"cross-line drag");
            Assert(!lines.PointAt(new Point(661,170),true,true) && lines.Text==right.Value,"double click whole line");
            Assert(!lines.PointAt(new Point(90,247),true,true) && lines.Text=="" && !lines.Highlight().Any(),"masked input cannot be selected");
            var desktopPage=new Result{Area=area,Target="zh"};
            var icon=RowAt("语言学习",122,105,100,1,64);
            icon.Fit.Desktop=new DesktopCaption(2,"");
            desktopPage.Labels.Add(icon);
            var wrapped=new PickLines(desktopPage,EditMap.Empty);wrapped.All();
            var rows=wrapped.Highlight().ToArray();
            Assert(rows.Length==2 && rows[0].Bottom==rows[1].Top && wrapped.Text==icon.Value,"two-line caption retains undivided text");
            wrapped.PointAt(new Point(170,153),true,true);
            Assert(wrapped.Text=="学习","double-click bottom caption row");
            wrapped.PointAt(new Point(172,121),true,false);wrapped.PointAt(new Point(172,153),false,false);
            Assert(wrapped.Text=="言学" && wrapped.Highlight().Count()==2,"partial drag across caption wrap");
            var bottomPage=new Result{Area=area,Target="zh"};
            bottomPage.Labels.Add(RowAt("下方译文",32,382,676,1));
            var bottom=new PickLines(bottomPage,EditMap.Empty);
            Assert(bottom.Obstructed(new Rect(130,376,465,45))!=0 && bottom.Obstructed(new Rect(130,8,465,45))==0,
                "toolbar can avoid bottom text before selection");
            var empty=new PickLines(new Result{Area=area,Target="en"},EditMap.Empty);empty.All();
            Assert(empty.Count==0 && empty.Text=="" && !empty.PointAt(new Point(),true,true),"empty page");
            string[] samples={"Wii.. i","简体中文","繁體中文","おはよう","반갑습니다","Cafe\u0301","Grüße","¡Hola!","Città","São Paulo",
                "Привет","Добрий день","Goedendag","İşlem","Dziękuję"};
            for(int idx=0;idx<Language.All.Length;idx++){
                string value=samples[idx];
                var part=new Result{Area=area,Target=Language.All[idx].Code};
                var row=RowAt(value,12,10,63,1);
                part.Labels.Add(row);
                var picker=new PickLines(part,EditMap.Empty);picker.All();
                var r=picker.Highlight().Single();
                Assert(r.Width<=63.01 && picker.Text==value,"fit and copy "+part.Target);
                var safe=new System.Collections.Generic.HashSet<int>(System.Globalization.StringInfo.ParseCombiningCharacters(value)){value.Length};
                picker.PointAt(new Point(12,26),true,false);
                for(double x=12;x<80;x+=.5){
                    picker.PointAt(new Point(x,26),false,false);
                    if(!safe.Contains(picker.Text.Length))throw new InvalidOperationException("split combining sequence");
                    picker.Highlight().ToArray();
                }
                Assert(picker.Text==value,"drag respects text elements "+part.Target);
            }
            lines.All();
            var window=new TextPick(image,lines);
            var pane=(FrameworkElement)window.Content;
            foreach(int scale in new[]{100,150,200}){
                int w=area.Width*100/scale,h=area.Height*100/scale;
                pane.Measure(new Size(w,h));pane.Arrange(new Rect(0,0,w,h));pane.UpdateLayout();
                var render=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                render.Render(pane);
                Assert(VisualTreeHelper.HitTest(pane,new Point(62*100/scale,56*100/scale))!=null,"offscreen hit test at "+scale+"%");
                Controller.SavePNG(render,Path.Combine(output,"选取-"+scale));
            }
            Assert(!window.IsVisible && window.Hwnd==IntPtr.Zero && !window.Copied,"no window shown and no clipboard command");
            window.Close();
        }
        [STAThread] static int Main(){
            var output=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"proof");Directory.CreateDirectory(output);
            try{
                Run(output);
                report.AppendLine("PASS "+count+" checks. Synthetic pixels and text only.");
                Console.WriteLine("PASS {0} checks",count);return 0;
            }catch(Exception ex){
                report.AppendLine(ex.ToString());Console.Error.WriteLine(ex);return 1;
            }finally{File.WriteAllText(Path.Combine(output,"checks.txt"),report.ToString(),Encoding.UTF8);}
        }
    }
}
#endif
