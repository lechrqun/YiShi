// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    internal enum LogKind { 打开一式,申请翻译,翻译完成,翻译未完成,朗读完成,朗读未完成,资源已安装,资源下载未完成,截图已保存,截图未保存,切换资源目录,界面异常,本地引擎超时,人物音色内存不足,通话音色生成未完成,通话音色已就绪 }
    internal static class Diagnostics {
        // Event names are fixed at compile time. Never accept free-form
        // exception messages, activity titles, language inputs or paths here.
        static readonly Queue<string> events=new Queue<string>();
        internal const string Email="3126044756@qq.com";
        internal static void Mark(LogKind kind){
            lock(events){while(events.Count>=12)events.Dequeue();events.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+kind);}
        }
        internal static string Report(){
            var text=new StringBuilder("一式 "+ClientRelease.Number+"  ·  "+Package.Edition);
            text.AppendLine().AppendLine("系统  Windows "+Environment.OSVersion.Version+"  "+(Environment.Is64BitProcess?"x64":"x86"));
            text.AppendLine("已安装组件  "+ResourceStore.InstalledCount+" / "+ResourceStore.Packs.Length);
            text.AppendLine("本机引擎  "+(File.Exists(ResourceStore.Interpreter)?"已找到":"未下载或缺失"));
            text.AppendLine("资源位置  "+(Locations.Same(Locations.DefaultHome,ResourceStore.Home)?"默认":"自定义"));
            text.AppendLine("本次运行的最近事件");
            lock(events)foreach(string e in events)text.AppendLine(e);
            return text.ToString().Trim();
        }
        internal static string Draft(string kind,string message,string report){
            string body=message.Trim()+(String.IsNullOrWhiteSpace(report)?"":"\r\n\r\n"+report);
            return "mailto:"+Email+"?subject="+Uri.EscapeDataString("一式 · "+kind)+"&body="+Uri.EscapeDataString(body);
        }
    }
    internal sealed partial class DeskPanel {
        string issue="";
        int helpTab;
        TextBox description,preview;
        static readonly string[] reasons={"问题反馈","改进计划","使用帮助"};
#if DEV
        internal Action<string> MailSink;
#endif
        void Feedback(){
            var tabs=U.Row(Enumerable.Range(0,3).Select(i=>(UIElement)U.Btn(reasons[i],delegate{helpTab=i;Feedback();},helpTab==i?"active":"ghost",null,34,13)).ToArray());
            var contact=U.Row(new UIElement[]{U.Line("作者邮箱",13,U.Soft),Field(Diagnostics.Email,34,true,14),
                null,U.Btn("复制邮箱",delegate{Copy(Diagnostics.Email);},"",null,32,12.6)},77,0,8,94);
            var header=Card(contact);
            if(helpTab==2){
                Body(U.Stack(tabs,U.Gap(9),header,U.Gap(9),
                    Card(U.Line("首次使用",14.5,U.Main,true),U.Gap(4),Info("在「即译与朗读」里试中英例句。需要翻译任意句子或识屏，下载轻量包即可。"),
                        U.Gap(8),U.Btn("重看操作演示",delegate{ui.GoDesk("guide");},"active",null,33)),
                    U.Gap(9),Card(U.Line("朗读或听译没声音",14.5,U.Main,true),U.Gap(4),
                        Info("即译可重选朗读输出。通话前先选好耳麦和播放设备，再「测麦克风」。文字聊天可自动复制译文，发送译声另需虚拟麦克风。")),
                    U.Gap(9),Card(U.Line("快捷键没有反应",14.5,U.Main,true),U.Gap(4),
                        Info(I18n.T("设置")+" → "+I18n.T("快捷键")+"  ·  "+I18n.T("点组合键，逐个换键")+"\n"+I18n.T("译文截图")+"  ·  "+Hotkeys.Name(opt.Shortcuts[7])))));
                Note("问题仍未解决，可到「问题反馈」联系作者。");return;
            }
            var kind=helpTab==0?"请描述操作、遇到的问题和预期结果":"你最想改进哪一步？可以写下具体场景。";
            description=Field(issue,68);description.MaxLength=800;
            description.TextChanged+=delegate{issue=description.Text;};
            var attach=U.Btn(opt.IncludeReport?"已附诊断 · 移除":"附上诊断日志",delegate{opt.IncludeReport=!opt.IncludeReport;Feedback();},
                opt.IncludeReport?"active":"",null,30,12.3);
            preview=Field(opt.IncludeReport?Diagnostics.Report():"",75,true,12);
            var exporter=U.Btn("导出日志",ExportReport,"ghost",null,30,12.4);
            LocalInput.FileTarget(exporter,ExportReport,s=>Note(s,true));
            var toggle=U.Row(new UIElement[]{U.Line("日志预览",13.4,U.Main,true),exporter,null,attach},0,86,5,124);
            var report=Card(toggle,U.Gap(4),opt.IncludeReport?(UIElement)preview:Info("默认不附日志。可预览系统、组件数量和本次事件。"),
                U.Gap(4),Info("不读取对话、截图、录音、密钥或目录。是否发送由你决定。"));
            var bottom=U.Row(new UIElement[]{U.Btn("复制反馈内容",delegate{Copy(FeedbackMessage());}),null,
                U.Btn("撰写邮件",DraftEmail,"primary")},0,9,0);
            var form=Card(Info(kind),U.Gap(4),description);
            var body=U.Stack(tabs,U.Gap(8),header,U.Gap(8));
            if(helpTab==1)body.Children.Add(U.Stack(Card(U.Line("下一步的改进方向",14,U.Main,true),U.Gap(4),
                Info("中文音色一致性、快语速字幕和跨平台体验。欢迎自愿提交建议。不会在后台上传使用记录。")),U.Gap(8)));
            body.Children.Add(form);body.Children.Add(U.Gap(8));body.Children.Add(report);body.Children.Add(U.Gap(9));body.Children.Add(bottom);
            Body(body);Note("只打开邮件草稿。如未设置邮件应用，可复制内容手动发送。");
        }
        string FeedbackMessage(){return issue.Trim()+(opt.IncludeReport?"\r\n\r\n"+preview.Text:"");}
        void DraftEmail(){
            string link=Diagnostics.Draft(reasons[helpTab],issue,opt.IncludeReport?preview.Text:null);
            if(link.Length>1900){Note("邮件链接过长。请复制反馈内容，手动粘贴到邮件中。",true);return;}
            try{
#if DEV
                if(MailSink!=null)MailSink(link);else
#endif
                using(var p=Process.Start(new ProcessStartInfo(link){UseShellExecute=true})){}
                Note("请核对邮箱与正文，在邮件应用里自行发送。");
            }catch{Note("未能打开邮件应用。请复制反馈内容并手动发送。",true);}
        }
        void ExportReport(){ExportReport(null);}
        void ExportReport(string directory){
            if(!opt.IncludeReport){opt.IncludeReport=true;Feedback();Note("请先核对日志内容，确认后再次点击导出。");return;}
            var dialog=new Microsoft.Win32.SaveFileDialog{Title=I18n.T("保存诊断日志"),Filter="文本文件|*.txt",FileName="一式诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"};
            if(directory!=null)dialog.InitialDirectory=directory;
            try{if(dialog.ShowDialog(ui.Menu)==true){File.WriteAllText(dialog.FileName,preview.Text,Encoding.UTF8);Note("已保存当前预览的日志，可手动作为邮件附件。");}}
            catch{Note("保存没有完成，请换一个目录。",true);}
        }
    }
}
