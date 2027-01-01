// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using IOPath=System.IO.Path;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        void CopyCall(string text){
            if(String.IsNullOrWhiteSpace(text)){Notice("暂时没有可复制的文字");return;}
            try{
#if DEV
                if(CallCopySink!=null){CallCopySink(text);return;}
#endif
                Clipboard.SetDataObject(ManualPaste.PrivateText(text),true);
                Notice("已复制，可直接粘贴");
            }catch{Notice("剪贴板忙，请稍后再试",true);}
        }
#if DEV
        internal Action<string> CallCopySink;
#endif
        void RevealCall(string path){
            try{
                string folder=CallJournal.Home;
                if(!Locations.Local(folder))throw new IOException();
                if(String.IsNullOrEmpty(path)){ShotStore.Reveal(folder,false);return;}
                if(!File.Exists(path) || !Locations.Local(path) || !Locations.Same(IOPath.GetDirectoryName(path),folder))throw new IOException();
                var start=new ProcessStartInfo(IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    "/select,\""+IOPath.GetFullPath(path)+"\""){UseShellExecute=false};
                using(var p=Process.Start(start)){}
            }catch{Notice("文件已移动或无法打开",true);}
        }
        void ExportCall(string doc,string target){
            if(String.IsNullOrWhiteSpace(doc)){Notice("识别到完整发言后即可导出");return;}
            var save=new Microsoft.Win32.SaveFileDialog{Title=I18n.T("另存双语通话记录"),Filter="纯文本|*.txt",DefaultExt=".txt",AddExtension=true,
                FileName="一式-通话-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",OverwritePrompt=true};
            try{
                if(target!=null)save.InitialDirectory=target;
                if(save.ShowDialog(Inline?(Window)Host:this)!=true)return;
                if(!Locations.Local(save.FileName) || !save.FileName.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))throw new IOException();
                File.WriteAllText(save.FileName,doc,new UTF8Encoding(true));
                Notice("已导出通话记录");
            }catch{Notice("导出失败，请检查文件夹与权限",true);}
        }
        void CallHistory(){
            if(currentCall==null){ChooseCall();return;}
            ShowCall(currentCall,null);
        }
        static string DateLabel(string file){
            var bits=IOPath.GetFileName(file).Split('-');
            var date=bits[1];var time=bits[2];
            return date.Substring(0,4)+"-"+date.Substring(4,2)+"-"+date.Substring(6)+"   "+time.Substring(0,2)+":"+time.Substring(2,2)+":"+time.Substring(4);
        }
        void ChooseCall(){
            HideChoices();
            var titles=new List<string>();var actions=new List<Action>();
            var opened=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var item in calls){
                var j=item;opened.Add(j.TextFile);
                titles.Add((j==currentCall?"最近  ":"本次  ")+j.Started.ToString("MM-dd   HH:mm:ss")+"    "+j.Count+" 段"+(j.Sealed?"":" · 整理中"));
                actions.Add(()=>ShowCall(j,null,true));
            }
            foreach(var path in CallJournal.Past(CallJournal.Home)){
                if(opened.Contains(path))continue;
                var f=path;titles.Add("双语记录    "+DateLabel(f));actions.Add(()=>ShowCall(null,f,true));
            }
            foreach(var path in CallJournal.Voices(CallJournal.Home)){
                var f=path;titles.Add("录音位置    "+DateLabel(f)+"   ·   第 "+IOPath.GetFileNameWithoutExtension(f).Split('-').Last()+" 段");
                actions.Add(()=>RevealCall(f));
            }
            if(titles.Count==0){
                Dialog(U.Stack(U.Line("通话记录",17,U.Main,true),U.Gap(15),U.T("还没有记录。点「记录与录音」可选择在通话结束后保留全文和摘要。旧录音也会在这里列出。",13,U.Soft),
                    U.Gap(18),U.Btn("知道了",HideChoices,"primary")),HideChoices);return;
            }
            Choose("历次通话与录音",titles,-1,i=>actions[i]());
        }
        void ShowCall(CallJournal journal,string path,bool fromList=false){
            HideChoices();
            string report="",transcript="",summary="";
            if(path!=null){
                try{
                    if(!Locations.Local(path) || !Locations.Same(IOPath.GetDirectoryName(path),CallJournal.Home)
                        || new FileInfo(path).Length>16000000)throw new IOException();
                    report=File.ReadAllText(path);
                    const string mark="\r\n双语全文\r\n";
                    int index=report.IndexOf(mark,StringComparison.Ordinal);
                    transcript=index<0?report:report.Substring(index+mark.Length);
                    summary=index<0?"该记录没有独立摘要":report.Substring(0,index).TrimEnd();
                }catch{Notice("无法打开记录，请检查本地文件",true);return;}
            }
            var title=U.Line("通话记录",17,U.Main,true);
            var bar=U.Row(new UIElement[]{title,U.Btn(fromList?"返回":"历次通话",ChooseCall,"",null,31,12.4),null,U.Btn("",HideChoices,"ghost","close",31)},0,92,8,31);
            var sheet=TextField("");sheet.MaxLength=0;sheet.Height=278;sheet.FontSize=13.6;sheet.IsReadOnly=true;
            sheet.Padding=new Thickness(11,7,11,8);sheet.IsReadOnlyCaretVisible=true;sheet.IsUndoEnabled=false;
            U.Dress(sheet);
            int mode=0;string previous="";
            var full=U.Btn("双语全文",null,"active",null,32,12.7);
            var brief=U.Btn("本地摘要",null,"",null,32,12.7);
            var hint=U.Line("",11.8,U.Soft);
            Action refresh=delegate{
                if(journal!=null){
                    title.Text=journal.Started.ToString("MM-dd HH:mm")+"  ·  "+journal.Count+" 段";
                    if(sheet.SelectionLength>0)return;
                    transcript=journal.Transcript();summary=journal.Summary();
                }
                var txt=mode==0?transcript:summary;
                if(String.IsNullOrWhiteSpace(txt))txt="识别到完整的发言后，会显示在这里。";
                if(previous!=txt){
                    bool bottom=sheet.VerticalOffset>=sheet.ExtentHeight-sheet.ViewportHeight-3;
                    double y=sheet.VerticalOffset;sheet.Text=previous=txt;
                    if(mode==1)sheet.ScrollToHome();else if(bottom && journal!=null && !journal.Sealed)sheet.ScrollToEnd();else sheet.ScrollToVerticalOffset(y);
                }
                hint.Text=mode==1?"摘要由本机摘录，请核对人名、时间和安排。":
                    journal!=null && journal.Incomplete?"部分声音未处理，请核对内容。":
                    journal!=null && !journal.SaveText?"仅本次查看，关闭工具前可复制或导出。":
                    journal!=null && !journal.Sealed?"通话结束后，全文和摘要将保存到本机。":"已保存在本机，可选取任意文字。";
                full.Content=(mode==0?"✓  ":"")+"双语全文";brief.Content=(mode==1?"✓  ":"")+"本地摘要";
            };
            full.Click+=delegate{mode=0;sheet.Select(0,0);refresh();sheet.ScrollToHome();};
            brief.Click+=delegate{mode=1;sheet.Select(0,0);refresh();sheet.ScrollToHome();};
            var copy=U.Btn("复制当前页",delegate{CopyCall(sheet.SelectionLength>0?sheet.SelectedText:mode==0?transcript:summary);},"",null,32,12.3);
            var where=U.Btn("文件位置",delegate{RevealCall(journal!=null?(journal.TextFile!=""?journal.TextFile:journal.AudioFile):path);},"",null,34,12.4);
            Action<string> exportAt=dir=>ExportCall(journal!=null?journal.Document():report,dir);
            var export=U.Btn("导出全文与摘要",()=>exportAt(null),"primary",null,34,12.5);
            LocalInput.FileTarget(export,exportAt,s=>Notice(s,true));
            var actions=U.Row(new UIElement[]{full,null,brief,null,copy},0,6,0,6,125);
            var bottomRow=U.Row(new UIElement[]{where,null,export},0,8,0);
            refresh();
            Dialog(U.Stack(bar,U.Gap(12),actions,U.Gap(9),sheet,U.Gap(9),hint,U.Gap(12),bottomRow),HideChoices,480);
            if(fromList)modalBack=ChooseCall;
            if(journal!=null && !journal.Sealed)callHistoryRefresh=refresh;
        }
    }
}
