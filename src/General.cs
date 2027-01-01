// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Controller {
        internal bool CheckShortcutStatus{get{return hotkeysEnabled;}}
        internal void CommitHome(string path){
            if(!CanRelocate)throw new InvalidOperationException();
            loaded=false;engine.Unload();Fx.Stop();Fx.ReleasePaint();Panorama.Release();
            ResourceStore.SwitchHome(path);Diagnostics.Mark(LogKind.切换资源目录);MotionStrip.RefreshBundled();Sync();
        }
    }
    internal sealed partial class DeskPanel {
        CancellationTokenSource copying;
        Button Switch(string label,bool value,Action<bool> change){
            var b=U.Btn(value?"已开启":"已关闭",delegate{
                try{change(!value);ui.PersistDesk();General();Note("已更新 · "+label);}
                catch{Note("无法保存，请检查当前用户的写入权限。",true);}
            },value?"active":"",null,31,12.6);
            b.ToolTip=label;return b;
        }
        string BrowseFolder(string title,string initial){
            using(var dialog=new Forms.FolderBrowserDialog{Description=title,SelectedPath=initial,ShowNewFolderButton=true}){
                return dialog.ShowDialog(new FolderOwner(ui.Menu))==Forms.DialogResult.OK?dialog.SelectedPath:null;
            }
        }
        readonly Border settingsBar=new Border();
        internal string Section {get;private set;}
        static readonly string[] sections={"general","help","feedback","about"};
        static readonly string[] sectionNames={"通用设置","快捷键","反馈与帮助","关于一式"};
        void OpenSection(string key){
            if(left || Section==key || copying!=null)return;
            CloseSound();
            if(Section=="feedback")opt.IncludeReport=false;
            Section=key;
            var tabs=new UIElement[sections.Length];
            for(int i=0;i<sections.Length;i++){
                string id=sections[i];
                var tab=U.Btn(sectionNames[i],delegate{OpenSection(id);},id==key?"active":"ghost",null,33,13);
                tab.Tag="settings."+id;
                tab.ToolTip=I18n.T(sectionNames[i]);
                System.Windows.Automation.AutomationProperties.SetAutomationId(tab,"settings."+id);
                tabs[i]=tab;
            }
            settingsBar.Child=U.B(U.Row(tabs),U.Quiet,10,4);
            if(key=="help")ShortcutSettings();
            else if(key=="feedback")Feedback();
            else if(key=="about")About();
            else General();
        }
        Button checkVersion,versionPage;
        TextBlock versionStatus;
        internal void RefreshAbout(){
            if(left || Section!="about" || versionStatus==null)return;
            var face=ui.Menu.Face;
            versionStatus.Text=I18n.T(face.UpdateStatus);
            checkVersion.IsEnabled=!face.Checking;
            checkVersion.Content=I18n.T(face.Checking?"正在检查…":"检查更新");
            versionPage.IsEnabled=face.CanVisit;
        }
        void About(){
            var logo=new Viewbox{Width=64,Height=64,Child=new Studio.StudioMark{Width=25,Height=25}};
            var title=U.Stack(U.Line("一式   YiShi",20,U.Main,true),U.Gap(4),
                U.Line("版本 "+ClientRelease.Number+"    ·    Windows x64",13,U.Soft),
                U.Gap(4),U.Line(Package.Edition+"   ·   "+(ResourceStore.InstalledCount+(FilmHearing.Ready?1:0)+(CudaKit.Ready?1:0))+" / "+(ResourceStore.Packs.Length+2)+" "+I18n.T("组资源"),13,U.Accent,true));
            var guide=U.Btn("新手引导",delegate{ui.StartGuide();},"active",null,34);
            guide.Tag="about.guide";
            var intro=Card(U.Row(new UIElement[]{logo,null,title,guide},72,10,0,110));
            checkVersion=U.Btn("检查更新",delegate{ui.Action("update");},"primary",null,36);
            versionPage=U.Btn("前往版本页",delegate{ui.Action("releases");},"",null,36);
            versionStatus=Info("");
            var update=Card(U.Row(new UIElement[]{checkVersion,null,versionPage},0,8,0),U.Gap(8),versionStatus);
            var license=Card(U.Line("GPL-3.0-only",14,U.Main,true),U.Gap(6),
                Info("源码可依照许可使用、修改和分发。本软件不提供任何担保。"),
                Info("语音模型与第三方组件另有许可，详见 notices。"),U.Gap(10),
                U.Row(new UIElement[]{U.Btn("查看许可全文",delegate{ui.Action("license");}),null,
                    U.Btn("定位源码",delegate{ui.Action("sources");})},0,8,0));
            Body(U.Stack(intro,U.Gap(10),update,U.Gap(10),license));
            RefreshAbout();Note("© 2026 YiShi contributors");
        }
        internal void ShortcutSettings(){
            if(left || Page!="general")return;
            var list=U.Stack();
            for(int i=0;i<PaletteFace.actionNames.Length;i++){
                int id=i+1;
                string title=PaletteFace.actionNames[i];
                bool waiting=i==5&&!ui.Menu.Face.CanUndo || i>=7&&!ui.Menu.Face.Translating;
                string status=opt.Shortcuts[i]==0?"已停用":waiting?(i>=7?"翻译中可用":"替换后可用"):
                    !ui.CheckShortcutStatus || ui.Menu.Face.Keys.Contains(id)?"":"被占用";
                var edit=U.Btn(Hotkeys.Name(opt.Shortcuts[i]),delegate{ui.Action("editkey."+id);},"",null,32,13);
                edit.Tag="editkey."+id;
                System.Windows.Automation.AutomationProperties.SetName(edit,I18n.T(title)+" "+Hotkeys.Name(opt.Shortcuts[i]));
                edit.ToolTip=I18n.T("点组合键，逐个换键");
                if(i>0)list.Children.Add(U.Gap(7));
                list.Children.Add(U.Row(new UIElement[]{U.Line(title,13.6,U.Main,true),
                    U.Line(status,12,status=="被占用"?"B47126":U.Soft),edit},0,89,179));
            }
            var reset=U.Btn("全部恢复默认",delegate{ui.Action("resetkeys");ShortcutSettings();},"",null,32);
            var options=U.Row(new UIElement[]{Info("可单独清除或恢复默认键位。"),reset},0,146);
            Body(U.Stack(Card(list),U.Gap(8),options));
            Note("点组合键，逐个换键");
        }
        internal void RefreshShortcutSettings(){if(Section=="help" && !left)ShortcutSettings();}
        void General(){
            var languages=new ComboBox{Height=31,VerticalContentAlignment=VerticalAlignment.Center,
                FontFamily=Ink.Cn,FontSize=13,MaxDropDownHeight=284};
            foreach(var language in YiShi.Language.All)languages.Items.Add(new ComboBoxItem{Content=language.Local,Tag=language.Code});
            languages.SelectedIndex=Array.FindIndex(YiShi.Language.All,x=>x.Code==opt.InterfaceLanguage);
            if(languages.SelectedIndex<0)languages.SelectedIndex=1;
            System.Windows.Automation.AutomationProperties.SetName(languages,I18n.T("界面语言"));
            languages.SelectionChanged+=delegate{
                var item=languages.SelectedItem as ComboBoxItem;
                if(item==null || (string)item.Tag==opt.InterfaceLanguage)return;
                string code=(string)item.Tag;
                languages.Dispatcher.BeginInvoke(new Action(delegate{
                    I18n.Start(code);opt.InterfaceLanguage=code;ui.PersistDesk();
                    if(ui.Menu.Hosting && ui.Menu.Face.Pane=="general")ui.GoDesk("general");
                }));
            };
            var theme=new ComboBox{Height=31,VerticalContentAlignment=VerticalAlignment.Center,FontFamily=Ink.Cn,FontSize=13};
            foreach(string label in new[]{"明亮","深色","跟随系统"})theme.Items.Add(I18n.T(label));
            theme.SelectedIndex=opt.ToolsTheme=="dark"?1:opt.ToolsTheme=="system"?2:0;
            System.Windows.Automation.AutomationProperties.SetName(theme,I18n.T("一式与工具的外观"));
            theme.SelectionChanged+=delegate{
                if(theme.SelectedIndex<0)return;
                string chosen=new[]{"light","dark","system"}[theme.SelectedIndex];
                theme.Dispatcher.BeginInvoke(new Action(delegate{
                    if(left)return;
                    ui.Action("view."+chosen);
                    if(ui.Menu.Face.Pane=="general")ui.GoDesk("general");
                }));
            };
            var languageCard=Card(Pair("界面语言",languages,202),U.Gap(3),Info("仅改变界面文字，不改变翻译方向。"),U.Gap(9),Pair("一式与工具的外观",theme,202));
            languageCard.Padding=new Thickness(12,8,12,8);
            var sign=Switch("开机自启",SignInLaunch.Active,SignInLaunch.Set);
            var open=Switch("启动时显示即译",opt.ShowOnStart,x=>opt.ShowOnStart=x);
            var quiet=Switch("自启时仅显示悬浮球",opt.StartupQuiet,x=>opt.StartupQuiet=x);
            quiet.IsEnabled=SignInLaunch.Active && opt.ShowOnStart;
            var studio=Switch("学习工具默认浮窗",opt.StudioDetached,x=>opt.StudioDetached=x);
            var shortcut=U.Btn("创建或检查",delegate{
                try{
                    string link=UserShortcut.CreateDesktop(Path.Combine(SetupFlow.Root,"一式.exe"));
                    Note("图标已就绪  ·  "+Path.GetFileNameWithoutExtension(link)+"    重复操作不会多建。");
                }catch{Note("未能创建，请检查当前账户的桌面位置和写入权限。",true);}
            },"active",null,31,12.6);
            var startup=Card(Pair("桌面快捷方式",shortcut,106),U.Gap(4),Pair("开机自启",sign,95),U.Gap(4),Pair("打开一式时显示即译与朗读",open,95),
                U.Gap(4),Pair("随系统启动时只显示悬浮球",quiet,95),U.Gap(4),Pair("语言工具默认使用浮窗",studio,95));
            var storage=U.Btn("修改位置",delegate{
                string value=BrowseFolder("请选择存放资源的本地目录，一式会创建单独的子目录。",ResourceStore.Home);
                if(value==null)return;
                try{ProposeMove(ExistingTrial.Target(value));}catch{Note("请选择路径较短的本地目录",true);}
            },"active",null,31,12.6);
            storage.IsEnabled=!ResourceStore.Relocating;
            var reset=U.Btn("恢复默认",delegate{ProposeMove(Locations.DefaultHome);},"ghost",null,31,12.5);
            reset.IsEnabled=storage.IsEnabled&&!Locations.Same(Locations.DefaultHome,ResourceStore.Home);
            Action<string> assetPick=file=>{
                try{string folder=LocalInput.Folder(file);if(folder==null)throw new System.IO.IOException();ProposeMove(ExistingTrial.Target(folder));}
                catch{Note("请选择可写的本地资源位置",true);}
            };
            LocalInput.Bind(storage,assetPick,s=>Note(s,true));
            storage.ToolTip=I18n.T("也可拖入目录，或聚焦后按 Ctrl + V");
            var assetPaste=U.Btn("粘贴",delegate{LocalInput.Paste(assetPick,s=>Note(s,true));},"ghost",null,31,12.5);
            var resourceCard=Card(Pair("离线资源位置",U.Row(new UIElement[]{assetPaste,reset,null,storage},63,82,6,94),245),U.Gap(4),
                Info(ResourceStore.Home),U.Gap(3),Info("更改时会先校验复制结果。原目录中的文件会保留。"));
            var shot=U.Btn("修改位置",delegate{
                string value=BrowseFolder("请选择截图保存目录。原截图仍会保留在原来的位置。",ShotStore.Folder(opt));
                if(value==null)return;
                if(!Locations.Local(value)){Note("请选择本地文件夹",true);return;}
                opt.ShotLocation=value;ui.PersistDesk();General();Note("截图保存位置已更新，旧图保留在原目录。");
            },"",null,31,12.6);
            Action<string> shotPick=file=>{
                string folder=LocalInput.Folder(file);
                if(folder==null){Note("请选择可用的截图目录",true);return;}
                Body(Card(Info("将后续截图保存到 "+folder+" ？旧图保留在原目录。"),U.Gap(10),
                    U.Row(new UIElement[]{U.Btn("取消",General),null,U.Btn("使用此位置",delegate{opt.ShotLocation=folder;ui.PersistDesk();General();},"primary")},0,8,0)));
            };
            LocalInput.Bind(shot,shotPick,s=>Note(s,true));
            shot.ToolTip=I18n.T("也可拖入目录，或聚焦后按 Ctrl + V");
            var shotPaste=U.Btn("粘贴",delegate{LocalInput.Paste(shotPick,s=>Note(s,true));},"ghost",null,31,12.5);
            var clear=U.Btn("恢复默认",delegate{opt.ShotLocation="";ui.PersistDesk();General();Note("已恢复默认截图位置");},"ghost",null,31,12.6);
            clear.IsEnabled=!String.IsNullOrEmpty(opt.ShotLocation);
            var copyShots=Switch("截图后自动复制",opt.AutoCopyShots,x=>opt.AutoCopyShots=x);
            var photos=Card(Pair("截图后自动复制到剪贴板",copyShots,95),U.Gap(5),Pair("截图保存与相册",U.Row(new UIElement[]{shotPaste,clear,null,shot},63,82,6,94),245),U.Gap(3),Info(ShotStore.Folder(opt)));
            var extra=U.Btn("查看截图",delegate{ui.GoDesk("gallery");},"",null,35);
            foreach(var block in new[]{startup,resourceCard,photos})block.Padding=new Thickness(12,8,12,8);
            var boost=Switch("人物语音显卡加速",!opt.ForceCpuSpeech,x=>{opt.ForceCpuSpeech=!x;LocalEngine.SetProcessor(!x);});
            boost.IsEnabled=!ui.ManualBlocked;
            var clearVoice=U.Btn("释放内存",delegate{LocalEngine.ReleaseCharacters();General();Note("已释放空闲人物模型，下一次朗读时载入");},"ghost",null,31,12.4);
            clearVoice.IsEnabled=!ui.ManualBlocked;
            var performance=Card(Pair("人物语音显卡加速",boost,95),U.Gap(4),Pair(LocalEngine.DeviceLabel,clearVoice,102),
                U.Gap(3),Info("显存不足时自动使用 CPU，音色不变。"),
                U.Gap(3),Info("听译自动调节 · "+(LocalEngine.Conserve?"节省内存":"标准")+" · 每个模型最多 "+LocalEngine.CurrentBudget().Threads+" 个 CPU 线程"),
                U.Gap(6),Pair("听译加速 · "+(!CudaKit.Driver?"当前用 CPU":opt.DisableCuda?"已关闭":CudaKit.Checking?"本机检测中":!CudaKit.Ready?"当前用 CPU":CudaKit.Linked?"复用本机运行库":"自动选择 GPU 或 CPU"),
                    U.Btn("资源管理",delegate{ui.GoDesk("resources");},"",null,31,12.6),102));
            performance.Padding=new Thickness(12,8,12,8);
            Body(U.Stack(languageCard,U.Gap(6),SoundCard(),U.Gap(6),startup,U.Gap(6),performance,U.Gap(6),HearingCard(),U.Gap(6),resourceCard,U.Gap(6),photos,U.Gap(6),extra));
            Note("开机自启仅对当前用户生效，默认关闭。");
        }
        void ProposeMove(string next){
            if(!ui.CanRelocate || ResourceStore.Relocating){Note("请先结束翻译、听译或下载，再更换位置。",true);return;}
            if(Locations.Same(next,ResourceStore.Home)){Note("当前已使用这个目录");return;}
            var found=ResourceStore.ReadState(next);
            long size=ResourceStore.Packs.Where(p=>ResourceStore.Has(p.Id)&&!found.Contains(p.Id)).Sum(p=>p.Size);
            var path=Field(next,68,true);
            var choose=U.Row(new UIElement[]{U.Btn("返回",General),null,U.Btn("确认并切换",delegate{MoveNow(next);},"primary")},0,9,0);
            Body(U.Stack(Card(U.Line("更改离线资源位置",16,U.Main,true),U.Gap(14),Info("新位置"),U.Gap(6),path,U.Gap(6),Info(I18n.T("已识别本地组件")+"  "+found.Count+" / "+ResourceStore.Packs.Length),U.Gap(12),
                Info("最多需要额外 "+(size/1048576.0).ToString("0.0")+" MiB。将复制已安装资源，跳过相同的组件。新位置校验成功后自动生效，原目录不删除。"),U.Gap(16),choose)));
            Note("切换过程中离开本页可取消，已完成的副本会保留。");
        }
        internal async void MoveNow(string next){
            if(!ui.CanRelocate || ResourceStore.Relocating)return;
            settingsBar.IsEnabled=false;
            var op=copying=new CancellationTokenSource();
            ResourceStore.Relocating=true;
            Body(Card(U.Line("正在准备新目录",16,U.Main,true),U.Gap(10),
                Info("完成后自动切换。取消后仍会使用原来的资源目录。"),U.Gap(10),U.Btn("取消复制",op.Cancel)));
            string message;bool error=false;
            try{
                await Task.Run(()=>ResourceStore.StageCopy(next,op.Token,x=>Dispatcher.BeginInvoke(new Action(delegate{if(copying==op)Note("复制与校验 · "+x);}))));
                op.Token.ThrowIfCancellationRequested();if(left)throw new OperationCanceledException();
                ui.CommitHome(next);message="已开始使用新位置，原目录保留。";
            }catch(OperationCanceledException){message="已取消，原位置未改变。";}
            catch{message="切换失败。请检查目标空间、权限或同名组件。";error=true;}
            finally{settingsBar.IsEnabled=true;ResourceStore.Relocating=false;copying=null;op.Dispose();}
            if(!left){General();Note(message,error);}
        }
    }
}
