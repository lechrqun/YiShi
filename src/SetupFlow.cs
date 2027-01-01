// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using U=YiShi.StudioUI;

namespace YiShi {
    // The setup view runs as its own process. Only a recognized trial is eligible for an
    // in-place update. A trial keeps the archive folder separate from its shell.
    internal static partial class SetupFlow {
        internal static readonly string[] Titles={"只装软件","轻量中英","全部下载","中英通话"};
        internal static readonly string[] Details={"中英例句与系统声音，之后按需添加","中英双向、屏幕识别与双语朗读","所有语言、语音、听译及 26 款可选外观","含轻量中英、通话翻译和影视听译"};
        internal static readonly string[] Flags={"--setup","--setup-lite","--setup-full","--setup-call"};
        static readonly string[] Payload={"一式.exe","bridge.py","glossary.tsv","learning.py","lessons.tsv","natural_zh.py","phrases.tsv","polyglot.py","say.py","translate.py","vision.py","voice.py","yishi-cpu.dll","yishi-vulkan.dll","LICENSE","models.lock.json","使用说明.txt"};
        internal static string Root{get{return AppDomain.CurrentDomain.BaseDirectory;}}
        internal static string Origin {
            get{
                string file=Path.Combine(Root,"preview.origin");
                if(Package.Preview && File.Exists(file)){
                    try{
                        if(new FileInfo(file).Length<1500){
                            string source=File.ReadAllText(file).Trim();
                            string canonical=ExistingTrial.Canonical(source);
                            if(canonical!=null)return canonical;
                        }
                    }catch{}
                }
                return ExistingTrial.Canonical(Root.TrimEnd('\\'))??Root;
            }
        }
        // Shared by every setup preset. A missing D: must never silently redirect files to C:.
        internal const string InstallBase=@"D:\一式";
#if DEV
        internal static string FixtureBase;
#endif
        internal static string PreferredBase{
            get{
#if DEV
                if(FixtureBase!=null)return FixtureBase;
#endif
                try{
                    var drive=new DriveInfo(@"D:\");
                    if(!drive.IsReady || drive.DriveType!=DriveType.Fixed || !Locations.Local(InstallBase) ||
                       File.Exists(InstallBase))return "";
                    return InstallBase;
                }catch{return "";}
            }
        }
        internal static string DefaultApp{get{
            string home=PreferredBase;
            return home.Length==0?"":Path.Combine(home,"一式");
        }}
        internal static string DefaultData{get{
            string home=PreferredBase;
            return home.Length==0?"":Path.Combine(home,"一式资源",Locations.Release);
        }}
        internal static bool Preferred(string location){
            string home=PreferredBase;
            return home.Length>0 && Locations.Local(location) &&
                String.Equals(Path.GetPathRoot(location),Path.GetPathRoot(home),StringComparison.OrdinalIgnoreCase);
        }
        internal static void CheckWritable(string path){
            try{
                var folder=new DirectoryInfo(path);
                while(folder!=null && !folder.Exists){
                    if(File.Exists(folder.FullName))throw new IOException();
                    folder=folder.Parent;
                }
                if(folder==null||!Locations.Local(folder.FullName))throw new IOException();
                string probe=Path.Combine(folder.FullName,".yishi-write-"+Guid.NewGuid().ToString("N"));
                using(new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){}
            }catch{throw new ArgumentException("无法写入 "+path+"，请检查空间和权限，或手动选择其他位置。");}
        }
        internal static Module[] Parts(int mode,bool older=false){
            if(mode<0||mode>3)throw new ArgumentOutOfRangeException();
            return ResourceStore.Packs.Where(p=>(mode==2) || ((mode==1||mode==3) && ResourceStore.Starter.Contains(p.Id)) || (mode==3 && p.Id=="listen")).ToArray();
        }
        static void PlainCopy(string path,string to){
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("不复制链接文件");
            if(File.Exists(path)){File.Copy(path,to,false);return;}
            Directory.CreateDirectory(to);
            foreach(string file in Directory.EnumerateFileSystemEntries(path))PlainCopy(file,Path.Combine(to,Path.GetFileName(file)));
        }
        internal static void Validate(string app,string data,bool upgrade=false){
            if(!Locations.Local(app) || app.Length>148 || Path.GetFileName(app)=="" || Path.GetDirectoryName(app)==null)
                throw new ArgumentException("请选择路径较短的本地软件目录");
            if(!Locations.Local(data) || data.Length>150 || Path.GetFileName(data)!=Locations.Release)
                throw new ArgumentException("请选择路径较短的本地资源位置");
            app=Path.GetFullPath(app).TrimEnd('\\');data=Path.GetFullPath(data).TrimEnd('\\');
            if(Locations.Same(app,Root) || (app+"\\").StartsWith(Root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase) ||
                (app+"\\").StartsWith(data+"\\",StringComparison.OrdinalIgnoreCase) ||
                (data+"\\").StartsWith(app+"\\",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("软件与资源请选两个独立的目录");
            if(File.Exists(app)||(Directory.Exists(app) && Directory.EnumerateFileSystemEntries(app).Any() && (!upgrade||!ExistingTrial.Known(app))))
                throw new ArgumentException(ExistingTrial.Problem(app));
            if(File.Exists(data))throw new ArgumentException("资源位置不是目录");
        }
        internal static void CopyShell(string input,string app,string data,bool upgrade=false,bool keep=true){
            StageShell(input,app,data,upgrade,keep,null);
        }
        internal static void StageShell(string input,string app,string data,bool upgrade,bool keep,UpdateRelay relay){
            if(upgrade){
                if(relay==null)CheckUpgrade(app,data);else CheckIdentity(app,data);
            }else Validate(app,data);
            string parent=Path.GetDirectoryName(app);
            Directory.CreateDirectory(parent);
            string tmp=Path.Combine(parent,".YiShi-setup-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(tmp);
                foreach(string name in Payload)PlainCopy(Path.Combine(input,name),Path.Combine(tmp,name));
                PlainCopy(Path.Combine(input,"notices"),Path.Combine(tmp,"notices"));
                if(Package.Bundled)PlainCopy(Path.Combine(input,"files.sha256"),Path.Combine(tmp,"files.sha256"));
                if(Package.Preview){
                    PlainCopy(Path.Combine(input,"preview.tag"),Path.Combine(tmp,"preview.tag"));
                    File.WriteAllText(Path.Combine(tmp,"preview.origin"),Origin,new UTF8Encoding(false));
                    if(!ResourceChoice.NetworkOnly && ResourceShelf.Current!=ResourceShelf.Default)ResourceShelf.Remember(tmp,ResourceShelf.Current);
                }
                Locations.PointTo(tmp,data);
                if(upgrade){if(relay!=null)relay.Replace(tmp,keep);else Swap(tmp,app,data,keep);return;}
                if(Directory.Exists(app)){
                    if(!Locations.Local(app)||Directory.EnumerateFileSystemEntries(app).Any())throw new IOException("目标目录不为空");
                    Directory.Delete(app,false);
                }
                Directory.Move(tmp,app);
            }finally{
                if(Directory.Exists(tmp)&&Locations.Same(Path.GetDirectoryName(tmp),parent)&&Locations.Local(tmp)
                    &&Path.GetFileName(tmp).StartsWith(".YiShi-setup-"))Directory.Delete(tmp,true);
            }
        }
        internal static void InstallResources(int mode,string data,CancellationToken cancel,Action<string,double> show,bool older=false){
            ResourceStore.SelectForSetup(data);
            var missing=Parts(mode,older).Where(p=>!ResourceStore.Has(p.Id)).ToArray();
            double total=missing.Sum(p=>(double)p.Bytes),done=0;
            if(total==0)return;
            var route=new ResourceChoice();
            if(new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<missing.Sum(p=>p.Size)+missing.Max(p=>route.Needed(p))+16777216)
                throw new IOException("资源盘空间不足");
            foreach(var p in missing){
                cancel.ThrowIfCancellationRequested();
                string existing=Path.Combine(data,p.Id),saved=null;
                if(Directory.Exists(existing)){
                    string marker=Path.Combine(existing,".ready");
                    if(!Locations.Local(marker)||!File.Exists(marker)||new FileInfo(marker).Length>128||
                        !String.Equals(File.ReadAllText(marker).Trim(),p.Hash,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("目标已有不同版本组件，请另选位置");
                    saved=Path.Combine(data,".original-"+p.Id+"-"+Guid.NewGuid().ToString("N"));
                    Directory.Move(existing,saved);
                }
                try{
                double now=done;
                string path=route.For(p);
                var clock=Stopwatch.StartNew();
                ResourceStore.Install(p,path,cancel,
                    delegate(double progress){
                        if(clock.ElapsedMilliseconds<180&&progress>0&&progress<1)return;
                        clock.Restart();
                        show(OnlineMedia.Status(p,path,progress,false),(now+p.Bytes*progress)/total);
                    });
                done+=p.Bytes;
                }catch{
                    if(saved!=null && !Directory.Exists(existing))Directory.Move(saved,existing);
                    throw;
                }
            }
        }
        internal static int Run(int mode){
            if(Package.Bundled && Package.Check()!=0){
                MessageBox.Show("软件文件不完整。请重新获取一式。","一式",MessageBoxButton.OK,MessageBoxImage.Error);return 11;
            }
            var app=new Application();StudioUI.Configure("light");
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            return app.Run(new SetupWindow(mode));
        }
    }
    internal static partial class ResourceStore {
        internal static void SelectForSetup(string path){
            if(!Locations.Local(path)||Path.GetFileName(path)!=Locations.Release)throw new ArgumentException("资源位置不可用");
            lock(gate){Home=path;var state=ReadState();ready.Clear();ready.UnionWith(state);}
        }
    }
    internal sealed partial class SetupWindow:Window {
        readonly TextBox appDir,assetDir;
        readonly ComboBox choices=new ComboBox{Height=35,FontFamily=Ink.Cn,FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,
            Visibility=Visibility.Collapsed};
        bool changing;
        void OfferInstall(string path){
            string data,version;
            if(!ExistingTrial.Match(path,out data,out version))return;
            foreach(ComboBoxItem candidate in choices.Items)if(Locations.Same((string)candidate.Tag,path))return;
            choices.Items.Add(new ComboBoxItem{Content=version+"   ·   "+path,Tag=path,ToolTip=path});
        }
        void ShowChoice(string path){
            changing=true;
            try{
                OfferInstall(path);
                foreach(ComboBoxItem entry in choices.Items)if(Locations.Same((string)entry.Tag,path))choices.SelectedItem=entry;
                bool several=choices.Items.Count>1;
                choices.ToolTip=path;
                choices.Visibility=several?Visibility.Visible:Visibility.Collapsed;
                appDir.Visibility=several?Visibility.Collapsed:Visibility.Visible;
                appDir.ToolTip=path;
            }finally{changing=false;}
        }
        readonly TextBlock note;
        readonly StackPanel levels;
        readonly Button start,cancel,pick,repair;
        readonly TextBlock available;
        ResourceChoice route;
        readonly Button network;
        string priorApp,priorData,existingVersion;
        bool restoring {get{return existingVersion!=null;}}
        bool older {get{return restoring&&existingVersion!="六测";}}
        readonly ProgressBar bar;
        readonly CheckBox automatic,immediate,desktop,updateProgram,keepData;
        readonly Grid revision;
        bool updating {get{return restoring && updateProgram.IsChecked==true;}}
        void UpdateMode(){
            keepData.IsEnabled=updating;immediate.IsEnabled=!restoring;
            if(restoring && !updating && mode==0)mode=3;
            start.Content=updating?"更新一式":restoring?"只补资源":"开始安装";
            System.Windows.Automation.AutomationProperties.SetName(start,start.Content.ToString());
            Discover();
        }
        void ChooseUserFolders(){
            if(restoring||busy||installed)return;
            string folder=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#if DEV
            if(UserFolderForTest!=null)folder=UserFolderForTest;
#endif
            if(String.IsNullOrEmpty(folder)||!Locations.Local(folder)){
                Message("无法读取用户目录，请点击浏览手动选择。",true);return;
            }
            appDir.Text=Path.Combine(folder,"Programs","YiShi");
            assetDir.Text=Path.Combine(folder,"YiShi","Resources",Locations.Release);
            CheckLocation();
        }
#if DEV
        internal static string UserFolderForTest;
#endif
        void CheckLocation(){
            if(restoring||busy||installed||route==null)return;
            string root;
            try{root=ExistingTrial.NormalizeChoice(appDir.Text);}catch{Message("请检查安装目录。",true);return;}
            if(ExistingTrial.Known(root)){SetExisting(root);return;}
            if(Locations.Local(root) && String.IsNullOrWhiteSpace(assetDir.Text)){
                try{assetDir.Text=Locations.Under(Path.GetDirectoryName(root));}catch{}
            }
            Discover();
        }
        int mode;readonly int initialMode;
        bool busy,installed,committing;
        CancellationTokenSource operation;
        static TextBox PathBox(string text){
            return new TextBox{Text=text,Background=Ink.B(U.Input),BorderThickness=new Thickness(0),Padding=new Thickness(8,7,7,6),FontFamily=Ink.Cn,
                Height=35,FontSize=13.5,Foreground=Ink.B(U.Main),VerticalContentAlignment=VerticalAlignment.Center};
        }
        UIElement Location(string label,TextBox entry,bool resource){
            var field=new Grid();
            field.Children.Add(entry);
            if(!resource)field.Children.Add(choices);
            return U.Row(new UIElement[]{U.Line(label,13.5,U.Main,true),field,null,U.Btn("浏览…",delegate{
                if(busy||installed)return;
                if(restoring){if(!resource)BrowseExisting();else Message("更新时沿用原位置。可在一式的资源管理里更改资源位置。",false);return;}
                using(var dialog=new Forms.FolderBrowserDialog{Description=resource?"选择资源存储目录，自动创建一式资源子目录":"选择已安装的一式目录，或选空目录新安装",ShowNewFolderButton=true}){
                    if(dialog.ShowDialog(new FolderOwner(this))!=Forms.DialogResult.OK)return;
                    try{
                        string folder=dialog.SelectedPath;
                        entry.Text=resource?ExistingTrial.Target(folder):ExistingTrial.SelectFolder(folder);CheckLocation();
                    }catch{Message("请另选可写的本地文件夹",true);}
                }
            },"",null,35,12.8)},76,0,8,76);
        }
        internal SetupWindow(int choice){
            Title="一式 · 自定义安装";Background=Ink.B(U.Paper);ResizeMode=ResizeMode.CanMinimize;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(706,SystemParameters.WorkArea.Width-22);Height=Math.Min(742,SystemParameters.WorkArea.Height-24);
            var hero=U.Row(new UIElement[]{new Studio.StudioMark{Width=43,Height=43},U.Stack(U.Line("安装一式",24,U.Main,true),U.Gap(4),
                U.Line((Package.Preview?"六测联网版 R6W  ·  Windows x64":"Windows x64")+"    ·    "+ClientRelease.Number+"    ·    GPL-3.0-only",12.4,U.Soft))},58,0);
            levels=U.Stack();mode=initialMode=choice;
            appDir=PathBox(SetupFlow.DefaultApp);assetDir=PathBox(SetupFlow.DefaultData);
            var location=U.B(U.Stack(Location("软件位置",appDir,false),U.Gap(10),Location("资源位置",assetDir,true),
                U.Gap(8),SetupFlow.DefaultApp.Length>0?(UIElement)U.Line("默认装在 D 盘。更新沿用原位置，可从「软件位置」选择已安装的版本。",12.2,U.Soft):
                U.Btn("没有可用的 D 盘？点此选用当前用户目录",ChooseUserFolders,"active",null,32,12.6)),U.Card,12,13,U.BorderInk);
            automatic=new CheckBox{Content="开机自启",FontFamily=Ink.Cn,FontSize=13.5,IsChecked=false};
            immediate=new CheckBox{Content="以后打开时显示即译与朗读",FontFamily=Ink.Cn,FontSize=13.5,IsChecked=true};
            desktop=new CheckBox{Content="创建桌面快捷方式",FontFamily=Ink.Cn,FontSize=13.5,IsChecked=false};
            updateProgram=new CheckBox{Content="更新已安装的一式",FontFamily=Ink.Cn,FontSize=13.4,IsChecked=true};
            keepData=new CheckBox{Content="保留设置、截图与记录",ToolTip="不勾选时旧数据留在旁边的更新前目录。已装资源仍会沿用。",FontFamily=Ink.Cn,FontSize=13.4,IsChecked=true};
            revision=U.Row(new UIElement[]{updateProgram,keepData,U.Line("旧版自动备份",12.3,U.Soft)},205,240,0);
            revision.Margin=new Thickness(0,0,0,12);revision.Visibility=Visibility.Collapsed;
            updateProgram.Click+=delegate{if(updating)mode=0;UpdateMode();};
            keepData.Click+=delegate{UpdateMode();};
            var checks=U.Row(new UIElement[]{desktop,automatic,immediate},202,125,0);
            foreach(var field in new[]{appDir,assetDir}){
                var entry=field;entry.LostKeyboardFocus+=delegate{CheckLocation();};
                entry.ToolTip="拖入目录、粘贴路径或复制文件夹后按 Ctrl + V";
                LocalInput.Bind(entry,delegate(string file){
                    if(installed||busy||restoring)return;
                    string folder=LocalInput.Folder(file);
                    if(folder==null){Message("请选择本机目录",true);return;}
                    try{entry.Text=entry==assetDir?ExistingTrial.Target(folder):ExistingTrial.SelectFolder(folder);CheckLocation();}
                    catch{Message("此目录不可用",true);}
                },s=>Message(s,true),true);
            }
            start=U.Btn("开始安装",Go,"primary",null,41,14);
            cancel=U.Btn("取消",delegate{if(busy){if(committing)return;operation.Cancel();Message("正在停止，保留已完成的组件…",false);}else Close();},"",null,41,14);
            note=U.T("",12.6,U.Soft);note.Height=41;note.LineHeight=19;
            bar=new ProgressBar{Minimum=0,Maximum=100,Height=4,Foreground=Ink.B(U.Accent),Background=Ink.B(U.BorderInk),BorderThickness=new Thickness(0)};
            available=U.Line("",12.8,U.Main,true);
            pick=U.Btn("选择资源包",()=>ResourceShelf.Pick(this,SelectSource,s=>Message(s,true)),"active",null,33,12.5);
            repair=U.Btn("选择已装版本",ToggleExisting,"",null,33,12.5);
            pick.ToolTip="选择分享 ZIP 或其中任何一个资源包，也可拖入整个 Resources 文件夹";
            LocalInput.Bind(pick,SelectSource,s=>Message(s,true));
            network=U.Btn("仅用网络",delegate{if(!busy && !installed){ResourceChoice.NetworkOnly=!ResourceChoice.NetworkOnly;Discover();}},"ghost",null,33,12.3);
            network.ToolTip="切换本次安装的资源来源，不更改磁盘上的资源";
            var sources=U.Row(new UIElement[]{available,network,null,pick,null,repair},0,89,6,112,8,155);
            if(!Package.Preview)sources.Visibility=Visibility.Collapsed;
            var group=U.Stack(hero,U.Gap(13),sources,U.Gap(9),levels,U.Gap(6),location,
                U.Gap(12),revision,checks,U.Gap(11),bar,U.Gap(4),note,U.Gap(6),U.Row(new UIElement[]{U.Btn("查看多语朗读许可",OnlineMedia.ReadTerms,"ghost",null,32,12.4),cancel,null,start},0,95,8,154));
            group.Margin=new Thickness(26,21,26,17);group.Width=659;
            var shell=new Grid{Background=Ink.B(U.Paper)};
            shell.Children.Add(new Viewbox{Child=group,Stretch=Stretch.Uniform});Content=shell;
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(busy){e.Cancel=true;if(!committing)operation.Cancel();}};
            Discover();
            if(Package.Preview){
                var found=ExistingTrial.Candidates();
                foreach(string path in found)OfferInstall(path);
                choices.SelectionChanged+=delegate{
                    if(changing||busy||installed||!restoring)return;
                    var target=choices.SelectedItem as ComboBoxItem;
                    if(target!=null)SetExisting((string)target.Tag);
                };
                var preferred=found.FirstOrDefault(ExistingTrial.PreferredInstall);
                if(preferred!=null)SetExisting(preferred);
            }
        }
        void Discover(){
            route=new ResourceChoice();
            try{
                string path=ExistingTrial.BaseChoice(assetDir.Text);
                ResourceStore.SelectForSetup(ExistingTrial.Target(path));
            }catch{ResourceStore.SelectForSetup(Locations.DefaultHome);}
            int count=route.Files.Count;
            string status=route.Problem?"本地包不可读 · 改用网络":
                count==0?"GitHub 联网下载":"本地 "+count+" 组 · 缺少时联网";
            int ready=ResourceStore.InstalledCount;
            available.Text=(restoring?existingVersion+" · ":"")+(updating && mode==0?"本地更新 · 无需下载":ready>0?"已就绪 "+ready+" / "+ResourceStore.Packs.Length:status);
            available.ToolTip=updating && mode==0?"保留现有资源，不联网下载。":count>0?route.Local:"GitHub 一式资源库，基础运行库取自 PyPI。点击开始后才会联网。";
            network.Content=ResourceChoice.NetworkOnly?"本地优先":"改用网络";
            network.Visibility=ResourceChoice.NetworkOnly||count>0?Visibility.Visible:Visibility.Hidden;
            Redraw();
        }
        void SelectSource(string file){
            if(busy||installed)return;
            try{ResourceShelf.Select(file,false);Discover();}
            catch(Exception ex){Message(ResourceShelf.Explain(ex),true);}
        }
        void ToggleExisting(){
            if(installed||busy)return;
            if(restoring){
                existingVersion=null;revision.Visibility=Visibility.Collapsed;
                choices.Visibility=Visibility.Collapsed;appDir.Visibility=Visibility.Visible;
                appDir.ToolTip="可拖入安装目录或粘贴路径";
                appDir.Text=ExistingTrial.Known(priorApp)?priorApp+"-新版":priorApp;assetDir.Text=priorData;mode=initialMode;
                appDir.IsReadOnly=assetDir.IsReadOnly=false;immediate.IsEnabled=automatic.IsEnabled=true;
                repair.Content="选择已装版本";start.Content="开始安装";System.Windows.Automation.AutomationProperties.SetName(repair,repair.Content.ToString());System.Windows.Automation.AutomationProperties.SetName(start,start.Content.ToString());
                Discover();return;
            }
            string found=ExistingTrial.Detected();
            if(found==null)BrowseExisting();else SetExisting(found);
        }
        void BrowseExisting(){
            var dlg=new Microsoft.Win32.OpenFileDialog{Title="选择已安装的一式四测、五测或六测",Filter="一式程序|一式.exe",CheckFileExists=true};
            if(dlg.ShowDialog(this)==true)SetExisting(Path.GetDirectoryName(dlg.FileName));
        }
        internal void SetExisting(string root){
            string data,version;
            if(!ExistingTrial.Match(root,out data,out version)){
                if(restoring)ShowChoice(appDir.Text);
                Message(ExistingTrial.Problem(root),true);return;
            }
            if(!restoring){priorApp=appDir.Text;priorData=assetDir.Text;}
            existingVersion=version;appDir.Text=root;assetDir.Text=data;
            mode=0;keepData.IsChecked=true;ShowChoice(root);
            appDir.IsReadOnly=assetDir.IsReadOnly=true;immediate.IsEnabled=automatic.IsEnabled=false;
            repair.Content="返回新安装";start.Content="补装资源";System.Windows.Automation.AutomationProperties.SetName(repair,repair.Content.ToString());System.Windows.Automation.AutomationProperties.SetName(start,start.Content.ToString());
            revision.Visibility=Visibility.Visible;updateProgram.IsChecked=true;
            ResourceStore.SelectForSetup(data);
            UpdateMode();
        }
        void Message(string text,bool warn){note.Text=text;note.Foreground=Ink.B(warn?U.Warn:U.Soft);}
        void Redraw(){
            levels.Children.Clear();
            foreach(int i in new[]{0,1,3,2}){
                int k=i;var parts=SetupFlow.Parts(k,older).Where(p=>!ResourceStore.Has(p.Id)).ToArray();
                long bytes=route.Required(parts);
                var option=U.Btn("",delegate{if(!busy&&!installed){mode=k;Discover();}},i==mode?"active":"muted",null,56);
                option.HorizontalContentAlignment=HorizontalAlignment.Stretch;option.IsEnabled=!restoring||updating||k!=0;
                var content=U.Row(new UIElement[]{U.Line(i==mode?"●":"○",17,i==mode?U.Accent:U.Soft),
                    U.Stack(U.Line(updating&&k==0?"只更新软件":SetupFlow.Titles[k],14.2,U.Main,true),U.Gap(2),U.Line(updating&&k==0?"原位置替换，沿用已安装资源":SetupFlow.Details[k],12.3,U.Soft)),
                    U.Line(k==0?"无需联网":parts.Length==0?"已就绪":bytes==0?"从本地安装":"↓ "+ResourceStore.Bytes(bytes),13.4,i==mode?U.Accent:U.Main,true)},34,0,117);
                content.Margin=new Thickness(10,0,0,0);option.Content=content;option.Tag=k;
                System.Windows.Automation.AutomationProperties.SetName(option,updating&&k==0?"只更新软件":SetupFlow.Titles[k]);
                option.Margin=new Thickness(0,0,0,6);levels.Children.Add(option);
            }
            var selected=SetupFlow.Parts(mode,older).Where(p=>!ResourceStore.Has(p.Id)).ToArray();
            string detail=mode==0?"先试用中英例句与系统朗读，可在一式「资源管理」里随时联网下载。":
                selected.Length==0?"所选组件已就绪。完成后请重新打开原有软件。":
                route.Description(selected)+"，安装 "+selected.Length+" 组，占用 "+ResourceStore.Bytes(selected.Sum(p=>p.Size))+"。";
            if(selected.Any(p=>p.Id=="poly"))detail+="\n开始即同意多语朗读许可及附件 A。中文角色需 AVX2，建议有 3 GiB 可用内存。";
            else if(restoring && selected.Length>0)detail+="\n仅补齐缺少的组件，保留原有软件和设置。完成后重新打开一式。";
            else if(mode!=0 && route.Required(selected)>0)detail+="\n来源为 GitHub 和 PyPI，支持断点续传。也可选本地 ZIP 离线安装。";
            if(updating)detail=(keepData.IsChecked==true?"更新程序，保留本机数据。":"原数据留在更新前目录，新版从默认设置开始。")+
                 (selected.Length==0?"资源无需重新下载。":route.Description(selected)+"，补齐 "+selected.Length+" 组。")+
                 (selected.Any(p=>p.Id=="poly")?"\n同意多语朗读许可及附件 A 后更新。运行中的一式会自动重启。":"\n一式将自动退出并重启。旧版请先完成预译，保存未完成的内容。");
            if(!restoring && (String.IsNullOrWhiteSpace(appDir.Text)||String.IsNullOrWhiteSpace(assetDir.Text))){
                Message("请选择软件和资源位置。D 盘不可用时，需要手动选择其他磁盘。",true);return;
            }
            Message(detail,false);
        }
        async void Go(){
            if(busy)return;
            if(installed){
                try{SetupComplete.Launch(appDir.Text);Close();}
                catch{Message("请打开软件目录中的一式.exe",true);}
                return;
            }
            string app=appDir.Text,data=ExistingTrial.BaseChoice(assetDir.Text);
            try{
                app=ExistingTrial.NormalizeChoice(app);
                if(!restoring && ExistingTrial.Known(app)){SetExisting(app);return;}
                if(String.IsNullOrWhiteSpace(app)||String.IsNullOrWhiteSpace(data))
                    throw new ArgumentException("请手动选择软件和资源位置。");
                if(Path.GetFileName(data)!=Locations.Release)data=ExistingTrial.Target(data);
                if(restoring){
                    string check,v;
                    if(!ExistingTrial.Match(app,out check,out v)||v!=existingVersion||!Locations.Same(check,data))
                        throw new ArgumentException("原程序或资源路径已改变，请重新选择。");
                    if(updating)SetupFlow.CheckIdentity(app,data,existingVersion);
                }else SetupFlow.Validate(app,data);
                if(!restoring||updating)SetupFlow.CheckWritable(Path.GetDirectoryName(app));
                if(mode!=0)SetupFlow.CheckWritable(data);
            }catch(Exception ex){Message(ex is ArgumentException?ex.Message:"安装位置不可用，请检查路径",true);return;}
            appDir.Text=app;assetDir.Text=data;
            bool upgrade=updating,keep=keepData.IsChecked==true;
            revision.IsEnabled=choices.IsEnabled=false;
            busy=true;operation=new CancellationTokenSource();network.IsEnabled=pick.IsEnabled=repair.IsEnabled=false;
            appDir.IsEnabled=assetDir.IsEnabled=levels.IsEnabled=desktop.IsEnabled=automatic.IsEnabled=immediate.IsEnabled=start.IsEnabled=false;
            bool complete=false,shortcut=false;UpdateRelay relay=null;
            var warnings=new System.Collections.Generic.List<string>();
            Message("正在校验与安装，可在下方停止。",false);
            try{
                await Task.Run(delegate{
                    bool first;
                    using(var claim=new Mutex(true,@"Local\YiShi.Setup.1A136B30",out first)){
                        if(!first)throw new ArgumentException("已有一份安装包正在处理，请等待完成。");
                        try{
                            if(upgrade)relay=new UpdateRelay(app,data,existingVersion,operation.Token,delegate(string tip,bool commit){
                                Dispatcher.Invoke(new Action(delegate{
                                    operation.Token.ThrowIfCancellationRequested();
                                    if(commit){committing=true;cancel.IsEnabled=false;}
                                    bar.Value=commit?98:91;Message(tip,false);
                                }));
                            });
                            SetupFlow.InstallResources(mode,data,operation.Token,delegate(string name,double pct){
                                Dispatcher.BeginInvoke(new Action(delegate{if(busy&&!committing){bar.Value=pct*87;Message(name+"    ·    总进度 "+Math.Floor(pct*100)+"%",false);}}));
                            },older);
                            operation.Token.ThrowIfCancellationRequested();
                            if(!restoring||upgrade)SetupFlow.StageShell(SetupFlow.Root,app,data,upgrade,keep,relay);
                        }finally{claim.ReleaseMutex();}
                    }
                });
                installed=true;ExistingTrial.Remember(app);bar.Value=100;start.Content="打开一式";cancel.Content="完成";System.Windows.Automation.AutomationProperties.SetName(start,start.Content.ToString());System.Windows.Automation.AutomationProperties.SetName(cancel,cancel.Content.ToString());
                if(!restoring && !upgrade && !File.Exists(Path.Combine(app,"options.json"))){
                    try{
                        string on=immediate.IsChecked==true?"true":"false";
                        File.WriteAllText(Path.Combine(app,"options.json"),"{\"ShowOnStart\":"+on+",\"QuickMandarin\":0}",Encoding.UTF8);
                    }
                    catch{warnings.Add("启动页面未设置，可在一式的设置中更改。");}
                }
                string outcome=upgrade?(keep?"更新完成，数据已保留。":"更新完成，旧数据保存在 "+SetupFlow.Previous+"。"):restoring?"所选资源已就绪。":"安装完成。";
                if(desktop.IsChecked==true){
                    try{
                        string link=UserShortcut.CreateDesktop(Path.Combine(app,"一式.exe"));
                        shortcut=true;
                        outcome+="桌面图标已核对  ·  "+Path.GetFileNameWithoutExtension(link)+"。";
                    }catch{warnings.Add("未能创建桌面快捷方式，可在一式的设置中补建。");}
                }
                if(!restoring && automatic.IsChecked==true){
                    try{SignInLaunch.EnableAt(Path.Combine(app,"一式.exe"));}
                    catch{warnings.Add("未能设置开机自启，可在一式的设置中重试。");}
                }
                Message(outcome+String.Join(" ",warnings),warnings.Count>0);
                complete=true;
            }catch(OperationCanceledException){Message("已停止。在相同位置重新安装可续传并复用已安装组件。",false);}
            catch(Exception e){
                Message(installed?"软件已就绪，有选项未写入。可在通用设置中重新选择。":
                    e is ArgumentException?e.Message:ResourceShelf.Explain(e),true);
            }finally{
                operation.Dispose();operation=null;busy=committing=false;cancel.IsEnabled=start.IsEnabled=true;revision.IsEnabled=choices.IsEnabled=!installed;
                if(!installed){
                    appDir.IsEnabled=assetDir.IsEnabled=levels.IsEnabled=desktop.IsEnabled=network.IsEnabled=pick.IsEnabled=repair.IsEnabled=true;
                    automatic.IsEnabled=immediate.IsEnabled=!restoring;
                }
            }
            if(complete){
                if(relay!=null&&relay.Reopen){
                    try{
                        Message("更新完成，正在重新打开一式…",false);
                        SetupComplete.Reopen(app,relay.Minimized);
                        if(warnings.Count==0){Close();return;}
                    }catch{warnings.Add("更新已完成。请点「打开一式」重新启动。");}
                }
                try{
                    var finish=new SetupComplete(app,data,ResourceStore.InstalledCount,upgrade,restoring&&!upgrade,
                        keep,SetupFlow.Previous,shortcut,String.Join("\n",warnings));
                    finish.Present(this);
                }catch{
                    // Keep the completed wizard usable if the summary window cannot be displayed.
                    if(IsVisible)Message(note.Text+" 请在此处打开一式，或点「完成」退出。",true);
                }
            }
        }
    }
}
