// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static partial class InPlaceProof {
        static void Keycap(ShortcutEditor edit,string key){
            var button=Tree<Button>(edit).Single(b=>(string)b.Tag==key);
            var root=(FrameworkElement)edit.Content;
            var pt=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),root);
            var hit=VisualTreeHelper.HitTest(root,pt);
            Check(hit!=null && (hit.VisualHit==button || button.IsAncestorOf(hit.VisualHit)),"click "+key);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));Wait();
        }
        static void Until(Func<bool> done,string message,int timeout=23000){
            var clock=Stopwatch.StartNew();
            while(!done() && clock.ElapsedMilliseconds<timeout)Wait(20);
            Check(done(),message+"  "+(ui.desk==null?"":ui.desk.Status));
        }
        static void DeskProof(Options opt){
            var desk=ui.desk;Shot("quick");
            Check(!desk.ReadyText && StarterText.Entries>200,"trial entries "+StarterText.Entries);
            string copied="";desk.TextSink=x=>copied=x;
            Press("复制译文");Check(copied.Contains("改乘"),"copy trial sentence");
            Wave audio=null;desk.VoiceSink=w=>audio=w;
            Press("朗读译文");Until(()=>audio!=null,"Chinese system speech, audio sink");
            Check(audio.Pcm.Length>10000,"Chinese "+audio.Rate+"Hz");
            audio=null;Press("读原文");Until(()=>audio!=null,"English system speech, audio sink");
            Check(audio.Pcm.Length>10000,"English "+audio.Rate+"Hz");
            Press("交换语言");Press("翻译");Press("复制译文");Check(copied.Contains("earlier"),"translate back");
            Press("换一句");Press("语速");Shot("quick-speed");Press("0.75");Check(opt.VoiceSpeed==.75,"set slow");Press("语速");Press("1.25");Check(opt.VoiceSpeed==1.25,"set fast");
            var input=Tree<TextBox>(desk).First(b=>!b.IsReadOnly);input.Text="你好";Press("翻译");Press("复制译文");Check(copied=="Hello","type Chinese");
            input.Text="How are you?";Press("翻译");Press("复制译文");Check(copied=="你好吗？","type English");
            Nav("general");Shot("general");Check(!SignInLaunch.Active,"auto disabled");
            Press("已关闭");Check(SignInLaunch.Active,"auto mock on");Press("已开启");Check(!SignInLaunch.Active,"auto mock off");
            Nav("feedback");desk=ui.desk;Shot("feedback");
            string draft="";desk.MailSink=x=>draft=x;
            var desc=Tree<TextBox>(desk).First(b=>!b.IsReadOnly);
            desc.Text="页面问题#&? / 重现条件";Press("撰写邮件");
            Check(draft.StartsWith("mailto:3126044756@qq.com?") && !draft.Contains("Windows") && !draft.Contains("页面问题"),"address and encoded draft without report");
            Press("附上诊断日志");Press("撰写邮件");Shot("report");
            Check(draft.Contains("Windows") && !draft.Contains("Earlier") && !draft.Contains("D%3A"),"bounded diagnostic no paths");
            Press("改进计划");Shot("improve");Press("使用帮助");Shot("help");
            opt.ShotLocation=Path.GetFullPath("sample-shots-"+Guid.NewGuid().ToString("N").Substring(0,7));
            Nav("gallery");Shot("empty");Check(ui.desk.CurrentShot==null,"empty gallery");
            var img=new BitmapImage(new Uri(Path.GetFullPath("quick.png")));
            string file=Controller.SavePNG(img,opt.ShotLocation);
            File.Copy(file,Path.Combine(opt.ShotLocation,"unrelated.png"));
            Press("刷新");Shot("gallery");
            Check(ui.desk.CurrentShot==file && ShotStore.List(opt.ShotLocation).Length==1,"only app images");
            Check(ShotStore.Load(file,0).PixelWidth==img.PixelWidth && ShotStore.ClipboardImage(file).GetImage()!=null,"png and image clipboard formats in memory");
            int actions=0;ui.desk.PhotoSink=(verb,path)=>{Check(path==file,"selected file "+verb);actions++;};
            Press("复制图片");Press("显示文件位置");Press("另存为");Press("分享");Check(actions==4,"file operations routed to test sinks");
            Press("放大");Shot("zoom");KeyPress(Key.Escape);Check(Host.Face.Pane=="gallery","first Esc closes zoom");KeyPress(Key.Escape);Check(!Host.Hosting,"second Esc returns to menu");
            opt.ShotLocation="";
        }
    }
}
