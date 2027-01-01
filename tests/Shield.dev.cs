// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using Size=System.Drawing.Size;

namespace YiShi {
    internal static class ShieldTest {
        static int failed;
        static void Check(bool good,string what){
            Console.WriteLine((good?"PASS ":"FAIL ")+what);
            if(!good)failed++;
        }
        static async Task Until(Func<bool> test,int ms=2100){
            var sw=Stopwatch.StartNew();
            while(!test() && sw.ElapsedMilliseconds<ms)await Task.Delay(30);
        }
        static Box BoxOf(FrameworkElement el){
            var tl=el.PointToScreen(new Point(0,0));var br=el.PointToScreen(new Point(el.ActualWidth,el.ActualHeight));
            return Box.FromLTRB(Win.Px(tl.X),Win.Px(tl.Y),Win.Px(br.X),Win.Px(br.Y));
        }
        static async Task Native(){
            using(var form=new Forms.Form{TopMost=true,ShowInTaskbar=false,
                StartPosition=Forms.FormStartPosition.Manual,Location=new Pt(55,140),
                Width=692,Height=476,Text="YiShi · Native edit test"}){
                Forms.Control[] boxes={
                    new Forms.TextBox{Text="Private sample text"},
                    new Forms.TextBox{PasswordChar='*',Text="Test"},
                    new Forms.TextBox{Text="An unfocused draft",Multiline=true,Height=58},
                    new Forms.RichTextBox{Text="A rich document",Height=60},
                    new Forms.ComboBox{Text="Hello"},
                    new Forms.TextBox{Text="Read-only field",ReadOnly=true}
                };
                int y=14,changes=0;
                foreach(var box in boxes){
                    box.Top=y;box.Left=30;box.Width=494;form.Controls.Add(box);
                    y+=box.Height+16;box.TextChanged+=delegate{changes++;};
                }
                form.Show();await Task.Delay(305);
                var area=form.RectangleToScreen(form.ClientRectangle);
                using(var guard=new EditGuard{OnlyWindow=form.Handle,SkipProvider=true})
                using(var grab=new Grabber()){
                    guard.Begin(area);
                    var bounds=boxes.Select(b=>Win.WindowBox(b.Handle)).ToArray();
                    foreach(var b in bounds)Check(guard.Current.Bounds.Any(r=>r.Contains(b)),"Win32 native field "+b);
                    Check(changes==0,"Guard leaves native controls unchanged");
                    bool isOwned=Win.WindowFromPoint(Win.Center(area))==form.Handle ||
                        boxes.Any(b=>Win.WindowFromPoint(Win.Center(area))==b.Handle);
                    Check(isOwned,"Sample window is visible");
                    if(isOwned){
                        grab.Grab(area,guard);grab.Changed(true);
                        var frame=grab.Copy(area,null);
                        bool solid=true;
                        foreach(var b in bounds){
                            var z=EditMap.Local(area,b);
                            for(int iy=z.Top;iy<z.Bottom;iy++)for(int ix=z.Left;ix<z.Right;ix++)
                                if(frame.Data[(iy*area.Width+ix)*4]!=128)solid=false;
                        }
                        Check(solid,"Every native edit is hidden before OCR");
                        boxes[2].Text="This is a replacement sample.";
                        await Task.Delay(150);Win.DwmFlush();grab.Grab(area,guard);
                        double delta=grab.Changed(false);
                        Check(delta<.0001,"Typing alone does not trigger another scan "+delta);
                    }
                    boxes[2].Top-=4;boxes[2].Width+=48;
                    await Until(()=>guard.Current.Bounds.Any(r=>r.Contains(Win.WindowBox(boxes[2].Handle))));
                    Check(guard.Current.Bounds.Any(r=>r.Contains(Win.WindowBox(boxes[2].Handle))),"Native resize is tracked");
                    guard.Stop();Check(guard.Current.Bounds.Length==0,"Guard does not remain attached after stop");
                }
                form.Close();
            }
        }
        static async Task Managed(){
            var panel=new StackPanel{Margin=new Thickness(18)};
            var title=new TextBlock{Text="Visible heading",FontSize=22,Margin=new Thickness(20)};
            var note=new TextBox{Text="Generated note",AcceptsReturn=true,Height=64};
            var secret=new PasswordBox{Password="sample",Height=30};
            var doc=new RichTextBox{Height=88,Document=new FlowDocument(new Paragraph(new Run("Editable document")))};
            var field=new TextBox{Text="Retain the original",Height=35,IsReadOnly=true};
            panel.Children.Add(title);
            var fields=new FrameworkElement[]{note,secret,doc,field};
            foreach(var el in fields){el.Margin=new Thickness(5);panel.Children.Add(el);}
            var win=new Window{Title="YiShi · Accessible edits",ShowActivated=false,ShowInTaskbar=false,Topmost=true,
                Content=panel,Width=500,Height=496,Left=38,Top=45};
            try{
                win.Show();var handle=new WindowInteropHelper(win).Handle;await Task.Delay(130);
                using(var guard=new EditGuard{OnlyWindow=handle}){
                    var area=Win.WindowBox(handle);guard.Begin(area);
                    await Until(()=>fields.All(v=>guard.Current.Bounds.Any(b=>b.Contains(BoxOf(v)))));
                    foreach(var el in fields){
                        var b=BoxOf(el);
                        Check(guard.Current.Bounds.Any(r=>r.Contains(b)),"WPF "+el.GetType().Name+" "+b);
                    }
                    Check(!guard.Current.Bounds.Any(r=>r.IntersectsWith(BoxOf(title))),"WPF labels remain translatable");
                    note.Height+=39;note.Text+="\n新一行";
                    await Task.Delay(30);
                    await Until(()=>guard.Current.Bounds.Any(b=>b.Contains(BoxOf(note))));
                    Check(guard.Current.Bounds.Any(b=>b.Contains(BoxOf(note))),"WPF multiline growth");
                    Check(note.Text.EndsWith("新一行") && field.Text=="Retain the original","WPF draft unchanged");
                }
            }finally{win.Close();}
        }
        static void Partial(){
            var display=new Box(-1700,-90,1200,750);
            var article=new Box(-1720,45,285,89);
            var local=EditMap.Local(display,article);
            Check(local==new Box(0,135,265,89),"Negative monitor origin and cropped area");
            var field=new Box(-1415,315,401,91);
            var ime=new Box(-1380,417,328,69);
            var mask=new EditMap(new[]{field,ime},new[]{field,ime},Box.Empty);
            var face=new ChartFace{Progress=1.0,StyleId=Magic.MoonId,Screen=display,Shield=mask,Width=800,Height=500};
            face.Measure(new System.Windows.Size(800,500));face.Arrange(new Rect(0,0,800,500));
            var pic=new RenderTargetBitmap(1200,750,144,144,PixelFormats.Pbgra32);
            pic.Render(face);var pixels=new byte[1200*750*4];pic.CopyPixels(pixels,1200*4,0);
            foreach(var a in mask.Active){
                Box hole=EditMap.Local(display,a);int max=0;
                for(int y=hole.Top+2;y<hole.Bottom-2;y++)for(int x=hole.Left+2;x<hole.Right-2;x++)
                    max=Math.Max(max,(int)pixels[(y*1200+x)*4+3]);
                Check(max==0,"Full scene leaves the active editor and candidate list open at 150% "+hole);
            }
            Check(pixels[(270*1200+701)*4+3]>=244,"Scene outside the input area is opaque");
            var lonely=Box.FromLTRB(15,15,601,140);
            Check(!mask.Blocks(display,lonely),"Unrelated message unaffected by IME");
        }
        static void Paragraph(){
            var words="File name and description stay together, even on narrower screens.";
            var a=LineBreaks.Flow(words,new[]{200,198,173,84});
            Check(String.Join(" ",a)==words && a.All(s=>s.Length>0),"Words in wrapped paragraph retain boundaries");
            var chinese="选中文件后，按回车键继续。右侧的窗口会显示更多选项。";
            var b=LineBreaks.Flow(chinese,new[]{247,318,105});
            Check(String.Concat(b)==chinese && !b.Any(r=>r.StartsWith("，") || r.StartsWith("。")),"Chinese punctuation stays with previous line");
            var unicode=LineBreaks.Flow("A\u0308 🎑 cafe\u0301",new[]{66,80,90});
            Check(!unicode.Any(s=>s.Length>0 && (Char.IsLowSurrogate(s[0]) || Char.IsHighSurrogate(s[s.Length-1]) || s[0]=='\u0308')),"Unicode clusters remain intact");
        }
        static async Task Run(Application app){
            try{Paragraph();Partial();await Managed();await Native();}
            catch(Exception e){Console.WriteLine(e);failed++;}
            finally{app.Shutdown(failed>0?1:0);}
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}
