// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Text;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
namespace YiShi {
    internal static class DraftTest {
        static int failures;
        static void Check(string name,bool good){
            Console.WriteLine((good?"PASS ":"FAIL ")+name);if(!good)failures++;
        }
        internal sealed class FakeWindow:IChatWindow {
            public volatile string Text="",Box="message";
            public int Reads,Writes;public volatile bool Focus=true;
            public bool Alive {get{return true;}}
            public bool Foreground {get{return Focus;}}
            public DraftField Read(string expected,out string issue){
                issue="";Reads++;
                return new DraftField(Box,Text,delegate(string replacement){Text=replacement;Writes++;return true;});
            }
        }
        static void Logic(){
            var mock=new FakeWindow{Text="我马上就到。"};
            var session=new DraftSession(mock,"zh",1350,v=>"I'll be right there.",()=>false);
            session.Step(0,false);session.Step(1299,false);
            Check("No change before the delay",mock.Writes==0);
            session.Step(1360,false);session.Step(3030,false);
            Check("One change only, no recursive translation",mock.Writes==1 && mock.Text=="I'll be right there." && session.CanUndo);
            mock.Focus=false;session.Step(3050,false);
            Check("Undo unavailable outside the target window",!session.CanUndo);
            mock.Focus=true;mock.Box="search";session.Step(3100,false);
            Check("Undo unavailable in a different control",!session.CanUndo);
            mock.Box="message";session.Step(3150,false);
            Check("Return to the unchanged draft restores undo",session.CanUndo);
            session.Step(3250,true);session.Step(5050,false);
            Check("Undo retains the original",mock.Writes==2 && mock.Text=="我马上就到。" && !session.CanUndo);
            mock.Focus=false;int n=mock.Reads;
            mock.Text="在别处输入";session.Step(8500,false);
            Check("No read or write outside the bound foreground window",mock.Reads==n && mock.Writes==2);
            mock.Focus=true;mock.Box="search";session.Step(9050,false);session.Step(11000,false);
            Check("A different field in the same window is left alone",mock.Writes==2);
            mock.Box="message";
            foreach(var x in new[]{"https://example.org/地址","我的验证码为 135792","English only","a@b.co 联系我",new string('新',370)}){
                mock.Text=x;session.Step(12000,false);session.Step(15000,false);
                Check("Skip non-drafts or protected text",mock.Text==x && mock.Writes==2);
            }
            mock.Text="我马上就到";
            var stale=new DraftSession(mock,"zh",850,v=>{mock.Text+="呀";return "stale";},()=>false);
            stale.Step(0,false);stale.Step(1000,false);
            Check("Last-moment edit defeats stale result",mock.Text=="我马上就到呀" && mock.Writes==2);
            var moved=new DraftSession(mock,"zh",850,v=>{mock.Focus=false;return "stale";},()=>false);
            moved.Step(0,false);moved.Step(1000,false);
            Check("Switch window during local inference blocks the write",mock.Writes==2);
            mock.Focus=true;bool stop=false;
            var cancelled=new DraftSession(mock,"zh",850,v=>{stop=true;return "stale";},()=>stop);
            cancelled.Step(0,false);cancelled.Step(1000,false);
            Check("Disabled mode cannot change a draft",mock.Writes==2);
            var oversized=new DraftSession(mock,"zh",850,v=>new string('A',400),()=>false);
            oversized.Step(0,false);oversized.Step(1000,false);oversized.Step(1800,false);
            Check("Oversized translation cannot break undo",mock.Writes==2 && !oversized.CanUndo && oversized.Status.Contains("较长"));
            var sent=new DraftSession(mock,"zh",850,v=>"Translated.",()=>false);
            sent.Step(0,false);sent.Step(1000,false);mock.Text="";sent.Step(1200,true);
            Check("Cleared message cannot be resurrected",mock.Text=="" && !sent.CanUndo);
        }
        static async Task Until(Func<bool> condition,int limit){
            var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<limit && !condition())await Task.Delay(45);
        }
        sealed class TestForm:Forms.Form {protected override bool ShowWithoutActivation{get{return true;}}}
        static async Task Native(){
            using(var form=new TestForm{Text="YiShi · Test",ShowInTaskbar=false,Width=460,Height=188,StartPosition=Forms.FormStartPosition.Manual,Location=new Drawing.Point(80,112)})
            using(var control=new Forms.TextBox{Left=12,Top=22,Width=410,Text="我马上就到。"})
            using(var secret=new Forms.TextBox{Left=12,Top=63,Width=410,Text="安全测试",PasswordChar='*'})
            using(var readOnly=new Forms.TextBox{Left=12,Top=98,Width=410,Text="只读测试",ReadOnly=true}){
                form.Controls.Add(control);form.Controls.Add(secret);form.Controls.Add(readOnly);
                form.Show();control.SelectionStart=control.Text.Length;control.SelectionLength=0;
                var hwnd=form.Handle;var text=control.Handle;var pass=secret.Handle;var ro=readOnly.Handle;
                await Task.Delay(150);
                var host=new ChatWindow(hwnd){Fixture=text};
                await Task.Run(delegate{
                    string issue;
                    var field=host.Read("",out issue);
                    Check("Win32 reads only the fixture edit",field!=null && field.Value=="我马上就到。");
                    if(field==null)Console.WriteLine("  "+issue);
                    var savedId=host.PasteIdentity();Check("Manual identity is stable on normal edit",savedId!=null && savedId==host.PasteIdentity());
                    host.Fixture=pass;Check("Pad cannot paste to passwords",host.PasteIdentity()==null);Check("Reject password before reading",host.Read("",out issue)==null && issue.Contains("跳过"));
                    host.Fixture=ro;Check("Pad cannot paste to a read-only edit",host.PasteIdentity()==null);Check("Reject read-only edit",host.Read("",out issue)==null && issue.Contains("跳过"));
                    host.Fixture=text;
                });
                var dispatcher=Dispatcher.CurrentDispatcher;
                using(var mode=new WriteMode(a=>dispatcher.BeginInvoke(a))){
                    mode.Changed=delegate(string s){Console.WriteLine("  "+mode.Status);};
                    var watch=Stopwatch.StartNew();
                    mode.Start(host,new Options{WriteDelay=850});
                    await Until(()=>control.Text=="I'll be right there.",9000);
                    Console.WriteLine("  Edit latency including debounce "+watch.ElapsedMilliseconds+" ms");
                    Check("Real local model writes English in the same text box",control.Text=="I'll be right there.");
                    await Until(()=>mode.CanUndo,500);
                    mode.Undo();await Until(()=>control.Text=="我马上就到。",1600);await Task.Delay(1100);
                    Check("Native field restores exact Chinese and holds it",control.Text=="我马上就到。" && !mode.CanUndo);
                    control.Text="明天见";control.SelectionStart=control.Text.Length;
                    await Until(()=>control.Text=="See you tomorrow.",4000);
                    Check("Subsequent draft is translated",control.Text=="See you tomorrow.");
                    mode.Stop();control.Text="保留原文";await Task.Delay(1100);
                    Check("Stop ends polling",control.Text=="保留原文");
                }
                form.Close();
            }
        }
        static async Task Accessible(){
            var control=new TextBox{Text="谢谢你的帮助！",Height=42,Width=360,Margin=new Thickness(12)};
            var win=new Window{Title="YiShi · WPF test",ShowActivated=false,ShowInTaskbar=false,Content=control,
                Width=425,Height=134,Left=48,Top=80};
            win.Show();var hwnd=new WindowInteropHelper(win).Handle;
            control.Select(control.Text.Length,0);await Task.Delay(220);
            try{
                var target=new ChatWindow(hwnd){Fixture=hwnd};
                await Task.Run(delegate{
                    var root=AutomationElement.FromHandle(hwnd);
                    var found=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                    string problem;var field=target.Accessible(found,"",true,out problem);
                    Check("UI Automation selects WPF edit",field!=null && field.Value=="谢谢你的帮助！");
                    if(field==null)Console.WriteLine(problem);
                    else{
                        using(var e=new LocalEngine()){
                            var value=e.Draft(field.Value,"zh","en");
                            Check("UI Automation writes a local translation",value=="Thank you for your help!" && field.Replace(value));
                        }
                    }
                });
                Check("WPF retains new draft",control.Text=="Thank you for your help!");
            }finally{win.Close();}
        }
        static async Task Run(Application app){
            try{Logic();await Native();await Accessible();}
            catch(Exception e){Console.WriteLine(e);failures++;}
            finally{app.Shutdown(failures==0?0:1);}
        }
        [STAThread] static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}
