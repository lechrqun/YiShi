// SPDX-License-Identifier: GPL-3.0-only
// A hidden, non-activating WPF panel. No keystrokes, screen capture,
// microphone, preference writes, playback devices or real chats.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal sealed partial class PaletteFace {
        internal ChartFace HoverScene {get{return sample==null?null:sample.Scene;}}
        internal bool HoverInstalled {get{return sample!=null && sample.Installed;}}
        internal void SimulatePreviewTick(){LookStep(null,EventArgs.Empty);}
    }
    internal static class LookPreviewChecks {
        static int checks;
        static void Check(bool pass,string detail){
            if(!pass)throw new Exception(detail);checks++;
        }
        static void Render(PaletteFace panel,string path){
            panel.UpdateLayout();
            int w=(int)Math.Round(panel.ActualWidth),h=(int)Math.Round(panel.ActualHeight);
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(panel);
            if(path==null)return;
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using(var stream=File.Create(path))encoder.Save(stream);
        }
        static Point Center(PaletteFace panel,string id){
            Rect r=panel.Target("theme."+id);
            Check(!r.IsEmpty,"No such tile "+id);
            return new Point(r.X+r.Width*.5,r.Y+r.Height*.5);
        }
        static void Tab(PaletteFace panel,string id,bool compare){
            int k=Friends.Index(id);
            panel.Reset();
            panel.Dispatch("look");panel.Dispatch("tab."+(Friends.Cel(k)?"cartoon":Friends.Wide(k)?"meadow":Friends.Local(k)?"album":"traditional"));
            if(compare)panel.Dispatch("faces");
            panel.UpdateLayout();
        }
        static async Task Exercise(Application app,string[] args){
            Window host=null;
            int result=1;
            try{
                string folder=args.Length>0?args[0]:null;
                if(folder!=null)Directory.CreateDirectory(folder);
                var opt=new Options{Style=Magic.OriginId,Motion="normal"};
                if(args.Length>1)opt.ToolsTheme=args[1];
                StudioUI.Configure(opt.ToolsTheme);
                var panel=new PaletteFace(opt);
                int applied=0;
                panel.Command=delegate(string key){
                    Check(key.StartsWith("theme."),"Unexpected command "+key);
                    applied++;opt.Style=key.Substring(6);
                };
                host=new Window{Width=766,Height=590,WindowStyle=WindowStyle.None,
                    ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,
                    Opacity=0,IsHitTestVisible=false,Focusable=false,Content=panel};
                host.Show();await Task.Delay(90);
                Tab(panel,"nyx",false);
                panel.Hover(Center(panel,"nyx"));
                Check(panel.HoverScene==null,"Missing debounce");
                await Task.Delay(365);
                Check(panel.HoverScene!=null && panel.HoverScene.StyleId=="nyx","No automatic hover");
                Check(applied==0 && opt.Style==Magic.OriginId,"Hover persisted");
                panel.Hover(new Point(1,1));
                Check(panel.HoverScene==null && opt.Style==Magic.OriginId,"Hover cancellation");
                panel.Hover(Center(panel,"nyx"));
                panel.Hover(Center(panel,"summer-flora"));
                await Task.Delay(305);
                Check(panel.HoverScene!=null && panel.HoverScene.StyleId=="summer-flora","Stale hover");
                foreach(bool compare in new[]{false,true})foreach(string id in Magic.Styles){
                    Tab(panel,id,compare);
                    var point=Center(panel,id);
                    panel.Hover(point);
                    panel.SimulatePreviewTick();
                    var mini=panel.HoverScene;
                    Check(mini!=null && mini.StyleId==id && mini.Demo && !mini.Focusable && !mini.IsHitTestVisible,"Passive preview "+id);
                    bool owned=ResourceStore.OwnsStyle(id);
                    Check(panel.HoverInstalled==owned && (mini.Parent!=null)==owned,"Preview ownership "+id);
                    Check(panel.Labels["theme."+id].StartsWith(LookCatalog.Verb(id)),"Action "+id);
                    for(int part=0;part<3;part++)Check(LookCatalog.Thumbnail(id,part)!=null,"Catalog "+id+" part "+part);
                    if(!owned)Friends.Warm(Friends.Index(id));
                    mini.Progress=.845;mini.Time=3.74;mini.InvalidateVisual();
                    bool save=folder!=null && (id=="nyx" || id=="summer-flora" || id==Magic.MoonId || id=="kitten" || id=="snow-gift" || id=="album-24");
                    Render(panel,save?Path.Combine(folder,(compare?"pair-":"look-")+id+".png"):null);
                    panel.Hover(new Point(2,2));
                    Check(panel.HoverScene==null && applied==0 && opt.Style==Magic.OriginId,"Unsaved preview "+id);
                }
                string applyId=ResourceStore.OwnsStyle("nyx")?"nyx":Magic.OriginId;
                opt.Motion="off";Tab(panel,applyId,false);
                var target=Center(panel,applyId);panel.Hover(target);
                await Task.Delay(270);
                Check(panel.HoverScene!=null && panel.HoverScene.Progress>.9,"Disabled motion should show still");
                panel.Press(target,false);panel.Press(target,true);
                Check(panel.HoverScene==null && applied==1 && opt.Style==applyId && panel.Page=="look","Single click apply");
                Tab(panel,"summer-flora",false);
                panel.Hover(Center(panel,"summer-flora"));panel.Reset();
                await Task.Delay(250);
                Check(panel.HoverScene==null && applied==1 && opt.Style==applyId,"Preview on reset");
                if(ResourceStore.OwnsStyle("nyx"))Check(Friends.PaintingLoaded(Friends.Flora) && Friends.PaintingLoaded(Friends.Night),"Missing art");
                int motions=MotionStrip.All.Take(10).Count(s=>s!=null);
                MotionStrip.RefreshBundled();
                Check(MotionStrip.All.Take(10).Count(s=>s!=null)==motions,"Reload");
                Console.WriteLine("PASS "+checks+" checks for "+Magic.Styles.Length+" styles, "+motions+" optional cartoons, "+Friends.FromAlbum.Length+" optional actor clips.");
                result=0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);}
            finally{
                if(host!=null)host.Close();
                Friends.DropPaint();MotionStrip.Clear();Panorama.Shutdown();
                app.Shutdown(result);
            }
        }
        [STAThread] static int Main(string[] args){
            Console.SetOut(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true});
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Exercise(app,args);};
            return app.Run();
        }
    }
    internal sealed partial class Friends {
        internal static bool PaintingLoaded(int id){return Painting(id)!=null;}
    }
}
