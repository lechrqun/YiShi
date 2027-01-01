// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Threading.Tasks;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        int dialogTicket;
        void Dialog(UIElement child,Action dismiss,double width=464){
            var shade=U.B(null,"C0060B14",17,0);
            shade.MouseLeftButtonDown+=delegate{dismiss();};
            var box=U.B(child,"182132",16,18,U.BorderInk);
            box.Width=width;box.VerticalAlignment=VerticalAlignment.Center;
            if(root.Children.Count>1)root.Children[0].IsEnabled=false;
            // Shade covers the entire tool. Only the actual dialog may shrink to fit.
            var fit=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(8),Child=box};
            modal.Children.Add(shade);modal.Children.Add(fit);modal.Visibility=Visibility.Visible;
            KeyboardNavigation.SetTabNavigation(modal,KeyboardNavigationMode.Cycle);
        }
        void ModelTerms(string lang,Action resume){
            HideChoices();StopSpeech();
            if(!ResourceStore.Has("poly")){
                NeedPacks("poly");
                return;
            }
            string terms;
            try{terms=File.ReadAllText(Wave.ModelPath(@"poly\LICENSE"),System.Text.Encoding.UTF8);}
            catch{Notice("未找到独立语音许可，请检查安装文件",true);return;}
            bool allowed=opt.VoiceAgreement==Wave.Policy;
            string title=allowed?"额外语音许可 · 已启用":lang==null?"额外语音许可":"启用"+YiShi.Language.Label(lang)+"等 12 种语音";
            var head=U.Row(new UIElement[]{U.Line(title,18,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var scope=U.T("日语、韩语、法语、德语、西班牙语、意大利语、葡萄牙语、俄语、乌克兰语、荷兰语、土耳其语和波兰语使用本地 Supertonic 3 模型。",13.1,U.Soft);
            scope.LineHeight=20;
            var warning=U.T("使用本模型须遵守许可第 5 条和附件 A 的全部限制。对外播放或分享时须明确告知声音由 AI 合成，不得冒充他人。",13.1,U.Main,true);
            warning.LineHeight=21;
            var copy=new TextBox{Text=terms,IsReadOnly=true,IsReadOnlyCaretVisible=true,
                FontFamily=new FontFamily("Segoe UI"),FontSize=12.7,Height=235,TextWrapping=TextWrapping.Wrap,
                VerticalScrollBarVisibility=ScrollBarVisibility.Visible,Background=Ink.B(U.Input),Padding=new Thickness(9,6,6,6),
                BorderThickness=new Thickness(0),Foreground=Ink.B(U.Main),CaretBrush=Ink.B(U.Main)};
            U.Dress(copy);
            var policy=U.Stack(U.Line("BigScience Open RAIL-M   ·   2022-08-18",13,U.Accent,true),U.Gap(8),copy);
            var decline=U.Btn(allowed?"停用额外语音":"暂不启用",delegate{
                HideChoices();if(allowed){opt.VoiceAgreement="";Save();}
                Notice("额外语音未启用 · 翻译、识别和中英文朗读可用");
                if(resume!=null)resume();
            },"",null,40,13.2);
            var agree=U.Btn(allowed?"关闭":"同意许可并启用",delegate{
                HideChoices();
                if(!allowed){opt.VoiceAgreement=Wave.Policy;Save();}
                Notice(allowed?"额外语音已启用":"已启用额外语音 · 再点一次朗读才会播放");
                if(resume!=null)resume();
            },"primary",null,40,13.4);
            var foot=U.T("仅适用于这 12 种语音。停用后仍可翻译、识别和朗读中英文。一式源码按 GPL-3.0 发布。",12,U.Soft);
            foot.LineHeight=18;
            var panel=U.Stack(head,U.Gap(10),scope,U.Gap(10),U.B(warning,"223840",11,11),
                U.Gap(12),policy,U.Gap(11),foot,U.Gap(13),U.Row(new UIElement[]{decline,null,agree},0,9,0));
            Dialog(panel,HideChoices,478);
            if(IsVisible)copy.Focus();
        }
        static TextBox TextField(string text){
            return new TextBox{Text=text??"",AcceptsReturn=true,FontSize=15.4,FontFamily=Ink.Cn,Height=83,MaxLength=480,
                VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(3,4,3,2),BorderThickness=new Thickness(0),
                TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ink.B(U.Input),
                Foreground=Ink.B(U.Main),CaretBrush=Ink.B(U.Main)};
        }
        void Correct(SpokenLine line){
            if(line==null || line.partial || Recording || closed)return;
            StopSpeech();HideChoices();
            int id=dialogTicket;
            var head=U.Row(new UIElement[]{U.Line("校对这句话",17.5,U.Main,true),U.Btn("",HideChoices,"ghost","close",31)},0,31);
            var origin=TextField(line.heard);origin.MaxLength=2200;var result=TextField(line.translated);result.MaxLength=3000;
            U.Dress(origin);U.Dress(result);
            var hint=U.T("可以改原话后重新翻译，或直接改译文。新对话不会覆盖这份草稿。",12.7,U.Soft);hint.LineHeight=19;
            var translate=U.Btn("重新翻译",null,"",null,31,12.6);
            int revision=0;
            origin.TextChanged+=delegate{revision++;};result.TextChanged+=delegate{revision++;};
            var keep=U.Btn("只保存",null,"",null,40);
            var play=U.Btn("保存并朗读",null,"primary","play",40);
            translate.Click+=async delegate{
                string raw=origin.Text.Trim();
                if(raw.Length==0){hint.Text="请输入要翻译的原话。";return;}
                int v=revision;
                translate.IsEnabled=keep.IsEnabled=play.IsEnabled=false;
                hint.Text="正在本地翻译…";
                try{
                    string updated=await Task.Run(delegate{return tutor.Draft(raw,line.From,line.To);});
                    if(closed || id!=dialogTicket)return;
                    if(revision!=v){hint.Text="你刚才又做了修改，已保留最新的输入。";return;}
                    if(String.IsNullOrWhiteSpace(updated)){hint.Text="没有可用的译文，请手动修改。";return;}
                    result.Text=updated;hint.Text="已更新译文。核对后再点朗读。";
                }catch{if(!closed && id==dialogTicket)hint.Text="这句暂时译不出来，你也可以直接输入译文。";}
                finally{if(!closed && id==dialogTicket)translate.IsEnabled=keep.IsEnabled=play.IsEnabled=true;}
            };
            Action<bool> commit=delegate(bool read){
                if(closed || id!=dialogTicket)return;
                string raw=origin.Text.Trim(),edited=result.Text.Trim();
                if(raw.Length==0 || edited.Length==0){hint.Text="请补全原话和译文。";return;}
                var corrected=new SpokenLine{Side=line.Side,From=line.From,To=line.To,heard=raw,translated=edited};
                bool revised=tab==1 && currentCall!=null && currentCall.Revise(line,corrected);
                int index=recent.IndexOf(line);
                if(index>=0)recent[index]=corrected;
                else if(tab!=1){recent.Add(corrected);while(recent.Count>80)recent.RemoveAt(0);}
                HideChoices();
                int pos=line.Side==1?1:0;
                if(visible[pos]==line){visible[pos]=corrected;UpdateTile(pos);}
                if(latest==line){latest=corrected;Redisplay();}
                Notice(revised?"已校对本次通话记录":tab==1?"已更改此处显示，已归档的原文保留":"已存入本次记录 · 关闭面板即清除");
                if(!read)return;
                if(Wave.Extra(line.To) && opt.VoiceAgreement!=Wave.Policy){
                    ModelTerms(line.To,delegate{Correct(corrected);});return;
                }
                Say(edited,line.To);
            };
            keep.Click+=delegate{commit(false);};play.Click+=delegate{commit(true);};
            var label=U.Row(new UIElement[]{U.Line("原话   ·   "+YiShi.Language.Label(line.From),13,U.Mauve,true),translate},0,99);
            var actions=U.Row(new UIElement[]{U.Btn("取消",HideChoices,"ghost",null,40),null,keep,null,play},76,7,120,7,0);
            var panel=U.Stack(head,U.Gap(8),hint,U.Gap(10),label,U.Gap(5),U.B(origin,"101825",10,7,U.BorderInk),
                U.Gap(14),U.Line("译文   ·   "+YiShi.Language.Label(line.To),13,U.Accent,true),U.Gap(8),
                U.B(result,"101825",10,7,U.BorderInk),U.Gap(12),U.Line("AI 合成   ·   "+outputs[voicePort].Name,12.5,U.Soft),
                U.Gap(12),actions);
            Dialog(panel,HideChoices);
            if(IsVisible)result.Focus();
        }
    }
}
