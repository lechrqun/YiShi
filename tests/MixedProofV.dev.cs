// SPDX-License-Identifier: GPL-3.0-only
// Synthetic-only mixed-script overlay regression, never reads from the desktop.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal static class MixedProofV {
        const int W=1100,H=616;
        sealed class Zone {
            internal string Id;
            internal Box R;
            internal bool Translate;
            internal Zone(string id,int x,int y,int w,int h,bool translate=false){
                Id=id;R=new Box(x,y,w,h);Translate=translate;
            }
        }
        static readonly List<Zone> zones=new List<Zone>();
        static Brush B(string color){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+color));}
        static double Put(DrawingContext dc,string text,Brush b,double x,double y,double size=20,bool bold=false,string face="Microsoft YaHei UI"){
            var ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily(face),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,b,1.0);
            dc.DrawText(ft,new Point(x,y));
            return ft.WidthIncludingTrailingWhitespace;
        }
        static void Save(BitmapSource source,string path){
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(source));
            using(var output=File.Create(path))png.Save(output);
        }
        static RenderTargetBitmap Raster(DrawingVisual view){
            var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(view);return b;
        }
        static void Source(bool dark,string path){
            zones.Clear();
            var view=new DrawingVisual();
            var bg=B(dark?"18191D":"FFFFFF");var side=B(dark?"23252A":"F5F6F8");
            var fg=B(dark?"EFF1F5":"222428");var dim=B(dark?"BCC2CC":"565E6A");
            var chip=B(dark?"353A43":"EBEEF3");
            using(var dc=view.RenderOpen()){
                dc.DrawRectangle(bg,null,new Rect(0,0,W,H));
                dc.DrawRectangle(side,null,new Rect(0,0,245,H));
                var menu=new[]{"工作空间","新建对话","收藏夹","已运行 3 条命令","职业规划","翻译与学习","会议记录","查看更新","帮助与反馈"};
                for(int i=0;i<menu.Length;i++){
                    int y=27+57*i;
                    if(i==3)dc.DrawRoundedRectangle(chip,null,new Rect(13,y-7,217,40),8,8);
                    Put(dc,menu[i],fg,27,y,i==0?21:17,i==0);
                    zones.Add(new Zone("menu"+i,14,y-5,213,36));
                }
                Put(dc,"英文例词与使用说明",fg,280,25,25,true);
                zones.Add(new Zone("heading",265,19,805,44));
                Put(dc,"这里的 released 表示已经发布，不要与 release 混淆。",fg,280,88);
                zones.Add(new Zone("mixed",265,79,805,45));
                Put(dc,"本页用 Save 和 Home 作为英文单词的例子。",fg,280,144);
                zones.Add(new Zone("examples",265,136,805,45));
                int x=280;
                x+=(int)Put(dc,"请保留命令",fg,x,200)+12;
                foreach(string code in new[]{"released","Save","git status"}){
                    int width=code.Length*11+22;
                    dc.DrawRoundedRectangle(chip,null,new Rect(x,196,width,34),9,9);
                    Put(dc,code,fg,x+11,201,19,false,"Consolas");
                    x+=width+12;
                }
                Put(dc,"和命令前后的中文。",fg,x,200);
                zones.Add(new Zone("inline-code",265,190,805,50));
                Put(dc,"已运行 3 条命令，完成测试与验证。",dim,280,262,17);
                zones.Add(new Zone("status",265,254,805,41));
                dc.DrawRectangle(chip,null,new Rect(280,316,780,1));
                string[] sentences={"Please check your email and try again.","The meeting starts at nine tomorrow morning."};
                for(int i=0;i<sentences.Length;i++){
                    int y=352+i*60;
                    Put(dc,sentences[i],fg,280,y,22,false,"Segoe UI");
                    zones.Add(new Zone("sentence"+i,265,y-6,805,45,true));
                }
                string[] labels={"Save","Home","Settings"};
                for(int i=0;i<labels.Length;i++){
                    int left=280+i*194;
                    dc.DrawRoundedRectangle(chip,null,new Rect(left,500,160,53),12,12);
                    Put(dc,labels[i],fg,left+29,511,22,true,"Segoe UI");
                    zones.Add(new Zone(labels[i],left,500,160,53,true));
                }
            }
            Save(Raster(view),path);
        }
        static string Diagnostic(Frame f,Row r){
            var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            var dense=typeof(ScreenContext).GetMethod("Dense",flags);
            var chip=typeof(ScreenContext).GetMethod("InlineBadge",flags);
            if(dense==null || chip==null || dense.GetParameters().Length!=5)return "";
            var fit=r.Fit;
            var ink=fit.Ink;int h=ink.Height;
            int gate=Math.Max(48,(Math.Abs(fit.Paper.B-fit.Color.B)+2*Math.Abs(fit.Paper.G-fit.Color.G)+Math.Abs(fit.Paper.R-fit.Color.R))/4);
            var bounds=new Box(0,0,W,H);
            Func<int,string> measure=threshold=>{
                var left=Box.Intersect(bounds,new Box(ink.Left-6*h,ink.Top-h/3,6*h,h+h*2/3));
                var right=Box.Intersect(bounds,new Box(ink.Right,ink.Top-h/3,6*h,h+h*2/3));
                return String.Join("/",new[]{left,ink,right}.Select(b=>dense.Invoke(null,new object[]{f,fit,b,h,threshold}).ToString()));
            };
            return String.Format(" ink={0} chip={1} gate={2} L/I/R={3} highGate={4}",ink,chip.Invoke(null,new object[]{f,r}),gate,measure(gate),measure(gate*2));
        }
        static int Test(LocalEngine engine,Frame frame,string id,bool precise){
            var rows=engine.Read(frame,"en",precise);
            LineFit.Prepare(frame,rows);
            ScreenContext.Mark(frame,rows,"en");
            ScreenContext.Verify(frame,rows,"en","zh",engine);
            var items=Block.Layout(rows,"en");
            var page=new Pipeline(engine).Translate(frame,"en","zh",precise,CancellationToken.None,null);
            var view=new DrawingVisual();
            using(var dc=view.RenderOpen()){
                var pic=BitmapSource.Create(W,H,96,96,PixelFormats.Bgr32,null,frame.Data,W*4);
                dc.DrawImage(pic,new Rect(0,0,W,H));
                TranslationFace.Draw(dc,page,false);
            }
            var rendered=Raster(view);Save(rendered,id+".png");
            var pix=new byte[W*H*4];rendered.CopyPixels(pix,W*4,0);
            int failures=0;
            using(var log=new StreamWriter(id+".txt",false,System.Text.Encoding.UTF8)){
                log.WriteLine("Raw rows after LineFit, layout, final labels and pixel changes");
                foreach(var row in rows.OrderBy(r=>r.y).ThenBy(r=>r.x))
                    log.WriteLine("{0} {1:f3} CanRead={2} Preserve={4} {3}{5}",row.Rect,row.confidence,ScreenWords.CanRead(row,"en"),row.text,row.Preserve,Diagnostic(frame,row));
                foreach(var b in items)log.WriteLine("block {0} {1}",b.Rect,b.Input);
                foreach(var l in page.Labels)log.WriteLine("paint {0} {1} -> {2}",l.Rect,l.Passage==null?"":l.Passage.heard,l.Value);
                foreach(var z in zones){
                    var hits=page.Labels.Where(l=>l.Rect.IntersectsWith(z.R)).ToList();
                    int changed=0;
                    for(int y=z.R.Top;y<z.R.Bottom;y++)for(int x=z.R.Left;x<z.R.Right;x++){
                        int p=4*(y*W+x);if(pix[p]!=frame.Data[p] || pix[p+1]!=frame.Data[p+1] || pix[p+2]!=frame.Data[p+2])changed++;
                    }
                    bool ok=z.Translate ? changed>0 && hits.Any(l=>l.Value.Any(c=>c>='\u3400' && c<='\u9fff')) : changed==0;
                    string line=String.Format("{0} {1} {2} changed={3} {4}",ok?"PASS":"FAIL",z.Id,z.Translate?"translate":"protect",changed,String.Join(" / ",hits.Select(l=>l.Value)));
                    log.WriteLine(line);if(!ok){failures++;Console.WriteLine(id+" "+line);}
                }
            }
            Console.WriteLine("{0} rows={1} labels={2} checks={3} failures={4}",id,rows.Count,page.Labels.Count,zones.Count,failures);
            return failures;
        }
        [STAThread] public static int Main(string[] args){
            try{
                if(args.Length!=1 || !File.Exists("preview.tag") || !Locations.Same(Environment.CurrentDirectory,AppDomain.CurrentDomain.BaseDirectory))throw new Exception("Isolated test directory required");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                int failed=0;
                using(var engine=new LocalEngine()){
                    foreach(bool dark in new[]{false,true}){
                        string id=dark?"dark":"light";
                        Source(dark,id+"-before.png");
                        using(var bmp=new System.Drawing.Bitmap(id+"-before.png"))
                            foreach(bool precise in new[]{false,true})
                                failed+=Test(engine,ScreenT.Pixels(bmp),id+(precise?"-fine":"-fast"),precise);
                    }
                }
                return failed==0?0:2;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
