// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static class ScreenProofW {
        const int W=932,H=604;
        static Brush B(string color){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+color));}
        static void Put(DrawingContext dc,string value,double x,double y,double size,string color,bool bold=false){
            var ft=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,B(color),1);
            dc.DrawText(ft,new Point(x,y));
        }
        static void Save(DrawingVisual visual,string path){
            var pic=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);pic.Render(visual);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pic));
            using(var f=File.Create(path))png.Save(f);
        }
        static void Make(string path,bool dark){
            var v=new DrawingVisual();
            string bg=dark?"111725":"EDF3F9",card=dark?"202C40":"FFFFFF",ink=dark?"F4F9FF":"132237",dim=dark?"D1DDED":"364763",teal=dark?"67ECC4":"006344";
            using(var d=v.RenderOpen()){
                d.DrawRectangle(B(bg),null,new Rect(0,0,W,H));
                d.DrawRoundedRectangle(B(card),null,new Rect(22,22,888,560),30,30);
                d.DrawRoundedRectangle(B(teal),null,new Rect(62,64,18,65),7,7);
                Put(d,"The train leaves in ten minutes.",107,64,47,ink,true);
                Put(d,"The meeting starts at three.",64,172,39,dim);
                d.DrawRectangle(B(bg),null,new Rect(64,265,804,3));
                Put(d,"Weekly limit",64,308,30,ink,true);
                Put(d,"38% left",710,308,30,teal,true);
                d.DrawRoundedRectangle(B(bg),null,new Rect(64,370,787,12),6,6);
                d.DrawRoundedRectangle(B(teal),null,new Rect(64,370,299,12),6,6);
                Put(d,"Resets in 1d 6h",64,401,29,dim);
                Put(d,"example.org/share/2764",64,493,27,teal);
                Put(d,"Gemini Carbon Medium",552,493,26,dim);
            }
            Save(v,path);
        }
        static void Show(Frame f,Result result,string path){
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()){
                var page=BitmapSource.Create(W,H,96,96,PixelFormats.Bgr32,null,f.Data,W*4);
                dc.DrawImage(page,new Rect(0,0,W,H));TranslationFace.Draw(dc,result,false);
            }
            Save(v,path);
        }
        [STAThread]public static int Main(string[] args){
            Directory.CreateDirectory("views");
            int errors=0;
            using(var engine=new LocalEngine()){
                for(int m=0;m<2+args.Length;m++){
                    bool own=m<2;
                    string id=m==0?"ticket":m==1?"night":"input"+(m-1);
                    string path=own?"views/"+id+".png":args[m-2];
                    if(own)Make(path,m==1);
                    using(var bitmap=new System.Drawing.Bitmap(path)){
                        foreach(bool precise in new[]{false,true}){
                            var f=ScreenT.Pixels(bitmap);
                            var res=new Pipeline(engine).Translate(f,"en","zh",precise,CancellationToken.None,null);
                            string key=id+"-"+(precise?"fine":"fast");
                            var all=String.Concat(res.Labels.OrderBy(x=>x.Rect.Y).ThenBy(x=>x.Rect.X).Select(x=>x.Value));
                            var clean=Regex.Replace(all,@"\s+","");
                            Console.WriteLine(key+" rows="+res.Labels.Count+" ocr_ms="+res.Recognition+" translate_ms="+res.Translation);
                            if(own){
                                Show(f,res,"views/"+key+".png");
                                Console.WriteLine(key+" "+String.Join(" | ",res.Labels.Select(x=>x.Value)));
                                bool ticket=Regex.IsMatch(clean,@"(?:十|10)分钟")&&Regex.IsMatch(clean,"发车|出发|开车|开出")&&!clean.Contains("到站");
                                bool time=Regex.IsMatch(clean,@"[3三]点")&&clean.Contains("会议");
                                bool usage=clean.Contains("剩余38%")&&clean.Contains("1天6小时后重置")&&clean.Contains("每周额度");
                                bool intact=!res.Labels.Any(x=>x.Rect.Y>=469);
                                Console.WriteLine("ticket="+ticket+" meeting="+time+" usage="+usage+" link_and_model="+intact);
                                if(!(ticket&&time&&usage&&intact))errors++;
                            }else if(File.Exists("expected.txt")){
                                // Expectations stay in a private test folder. Log only
                                // anonymized counts and indexes; never write input pixels.
                                int n=0;
                                foreach(var s in File.ReadAllLines("expected.txt")){
                                    if(s.Trim()=="")continue;n++;
                                    if((s.StartsWith("!")?clean.Contains(s.Substring(1)):!clean.Contains(s))){
                                        errors++;Console.WriteLine("FAIL "+key+" expectation "+n);
                                    }
                                }
                                bool bad=res.Labels.Any(x=>x.Passage!=null&&Regex.IsMatch(x.Passage.heard,@"(?i)https?://|[a-z0-9]+\.(?:me|org|dev|com|net|io)/|@[a-z]{3}|^(?:gemini (?:neon|carbon|hydrogen|helium)|claude (?:opus|sonnet) [\d.]+|orchestrator \()"));
                                if(bad)errors++;
                                Console.WriteLine("checked="+n+" account_link_version_overpaint="+bad);
                            }
                        }
                    }
                }
            }
            Console.WriteLine("failed="+errors);return errors==0?0:1;
        }
    }
}
#endif
