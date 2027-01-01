// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    // This test renders in memory and never sends keystrokes or uses the clipboard.
    internal static class PadTest {
        static int failures;
        static void Check(string name,bool ok){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
        static async Task Run(Application app){
            WritePad pad=null;
            try{
                Check("Skip lost focus",!ManualPaste.Matches("one","one",2,2,false,false));
                Check("Skip other input",!ManualPaste.Matches("one","two",2,2,true,false));
                Check("Skip active modifiers",!ManualPaste.Matches("one","one",2,2,true,true));
                Check("Skip new clipboard content",!ManualPaste.Matches("one","one",2,3,true,false));
                Check("Skip unknown identity",!ManualPaste.Matches(null,null,2,2,true,false));
                Check("Explicit paste accepted only for the original target",ManualPaste.Matches("one","one",2,2,true,false));
                var keys=ManualPaste.Gesture();
                Check("Only Ctrl V down and V Ctrl up",keys.Length==4 && keys[0].key==17 && keys[1].key==86 && keys[2].key==86 &&
                    keys[3].key==17 && keys[0].flags==0 && keys[1].flags==0 && keys[2].flags==2 && keys[3].flags==2 &&
                    System.Runtime.InteropServices.Marshal.SizeOf(keys[0])==40);
                pad=new WritePad(new Options()){SimulateFocus=true};
                pad.SetDraft("正在输入");
                await Task.Delay(123);
                pad.SetDraft("谢谢你的帮助！");
                await Task.Delay(65);Check("No previous draft displayed",pad.Result=="");
                var clock=Stopwatch.StartNew();
                while(pad.Result=="" && clock.ElapsedMilliseconds<9000)await Task.Delay(58);
                Check("On-device draft becomes English",pad.Result=="Thank you for your help!");
                var visual=pad.SamplePanel;
                visual.Measure(new Size(401,384));visual.Arrange(new Rect(0,0,401,384));visual.UpdateLayout();
                var target=new RenderTargetBitmap(802,768,192,192,PixelFormats.Pbgra32);target.Render(visual);
                File.WriteAllBytes("tests/pad.png",Preview.Bytes(target));
                foreach(string sample in new[]{"验证码 123456","/clear","https://example.org","密码是测试","message\u202eonly","SSO token=sample"}){
                    pad.SetDraft(sample);
                    Check("Manual draft blocked without enabling commit",pad.Result=="" && !pad.CanCommit && pad.Description.Contains("未翻译"));
                }
                await Task.Delay(720);
                Check("Protected input does not re-arm",pad.Result=="" && !pad.CanCommit);
                pad.SimulateFocus=false;pad.SetDraft("已暂停");await Task.Delay(740);
                Check("Paused draft stays local",pad.Result=="");
                pad.SimulateFocus=true;pad.SetDraft("明天见");
                await Task.Delay(85);pad.SetDraft("");
                await Task.Delay(510);Check("Discard stale work",pad.Result=="");
                pad.Close();pad=null;
            }catch(Exception ex){Console.WriteLine(ex);failures++;}
            finally{if(pad!=null)pad.Close();app.Shutdown(failures==0?0:1);}
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}
