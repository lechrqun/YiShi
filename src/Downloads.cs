// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading;
using System.Threading.Tasks;
using Box=System.Drawing.Rectangle;
using U=YiShi.StudioUI;
using Forms=System.Windows.Forms;

namespace YiShi {
    internal sealed partial class Downloads:ContentControl {
        internal Options Preferences;
        internal Action Persist;
        void EnableHearing(bool enable){
            if(Preferences!=null)Preferences.BetterFilm=enable;
            if(Persist!=null)Persist();
            Build();Status(enable?"影视增强识别已启用":"已关闭增强识别，模型仍保留在本机");
        }
        FrameworkElement HearingTile(){
            bool ready=FilmHearing.Ready,on=ready&&(Preferences==null||Preferences.BetterFilm);
            string source=ready?null:FilmHearing.Nearby();
            var tile=Tile("影视增强识别",ready?(on?"已安装 · 本地预译使用增强识别":"已安装 · 可直接启用"):source!=null?"已找到本机模型，不用联网":"选装 · 多人对白与嘈杂场景，需语音识别组件",
                ready?"462 MiB":Caption(FilmHearing.Bundle.Length),ready?(on?"关闭":"启用"):source==null?"下载":"本地启用",delegate{
                if(ready){EnableHearing(!on);return;}
                Ask("影视增强识别",source==null?"从 GitHub 下载 Whisper small，约 485 MiB。仅处理本地影片，视频不会上传。":"校验已有模型并安装，不重复下载。",source==null?"开始下载":"本地启用",()=>FetchHearing(source));
            },ready);
            return tile;
        }
        async void FetchHearing(string source){
            if(active!=null||FilmHearing.Installing||ResourceStore.Relocating)return;
            if(FilmHearing.Ready){EnableHearing(true);return;}
            var cancel=active=new CancellationTokenSource();var ct=cancel.Token;
            FilmHearing.Installing=true;
            footer.Children.Clear();scroll.IsEnabled=choices.IsEnabled=false;
            note=U.Line("影视增强识别",13,U.Main,true);
            progress=new ProgressBar{Minimum=0,Maximum=1,Height=7,Foreground=Ink.B(U.Accent)};
            footer.Children.Add(U.Row(new UIElement[]{U.Stack(note,U.Gap(6),progress),null,U.Btn("取消",cancel.Cancel,"alert",null,34)},0,12,92));
            string error=null;
            try{
                var tick=System.Diagnostics.Stopwatch.StartNew();
                download=Task.Run(()=>FilmHearing.Install(source,ct,x=>{
                    if(tick.ElapsedMilliseconds<100&&x<1)return;
                    tick.Restart();
                    Dispatcher.BeginInvoke(new Action(delegate{
                        if(active!=cancel||exiting)return;
                        progress.Value=x;note.Text=(x<.8&&source==null?"下载中":"校验与安装")+"   ·   Whisper small    "+(int)(100*x)+"%";
                    }));
                }),ct);
                await download;
            }catch(OperationCanceledException){error="已取消，保留下载进度";}
            catch{error="未能安装，请检查网络、文件和剩余空间后重试。";}
            finally{active=null;download=null;cancel.Dispose();FilmHearing.Installing=false;}
            if(exiting)return;
            if(closing){Close();return;}
            if(error!=null){Build();Status(error,true);}else EnableHearing(true);
        }

        internal Action<string> Changed;
        internal Func<string,string> BeforeRemove;
        readonly Grid panel=new Grid();
        TextBlock note;
        ProgressBar progress;
        ScrollViewer scroll;
        StackPanel footer;
        StackPanel choices;
        bool art,exiting,closing,componentView;
        int filter;
        static int ArtGroup(string id){
            return id.StartsWith("pet")&&id!="pet9"?2:3;
        }
        Button GroupChoice(int which,string text){
            return U.Btn(text,delegate{if(active!=null)return;filter=which;scroll=null;Build();},
                filter==which?"active":"ghost",null,31,12.8);
        }
        string[] request;
        string wanted;
        CancellationTokenSource active;
        Task download;
        static string Caption(long size){return ResourceStore.Bytes(size);}
        internal Action OpenSettings;
        internal Func<bool> MicIdle=delegate{return true;};
        MicPanel micPage;
        internal void Microphone(){
            if(active!=null)return;
            if(micPage!=null)micPage.Detach();
            panel.Children.Clear();
            micPage=new MicPanel(Build,MicIdle,null,525);
            panel.Children.Add(U.B(micPage,U.Paper,14,16));
        }
        internal event EventHandler Closed;
        internal Downloads(){
            FontFamily=Ink.Cn;Content=panel;
            if(Package.Preview)LocalInput.Bind(panel,delegate(string path){
                if(micPage==null)ChooseArchive(path);else micPage.ChooseFile(path);
            },s=>Status(s,true));
            HorizontalContentAlignment=HorizontalAlignment.Stretch;
            VerticalContentAlignment=VerticalAlignment.Stretch;
        }
        internal void Close(){
            if(micPage!=null){micPage.Detach();micPage=null;}
            if(active!=null && !exiting){closing=true;active.Cancel();return;}
            if(Closed!=null)Closed(this,EventArgs.Empty);
        }
        internal void Open(Box anchor,string[] ids,string style){
            if(active==null){
                request=ids;wanted=style;art=style!=null;filter=0;
                if(style!=null || ids!=null){scroll=null;componentView=false;}
                Build();
            }
        }
        internal void Shut(){
            exiting=true;
            if(active!=null){
                active.Cancel();
                // Wait for the worker only, never its UI continuation.
                var worker=download;
                if(worker!=null)try{worker.Wait(2500);}catch(AggregateException){}
            }
            Close();
        }
        internal bool Busy{get{return active!=null;}}
        internal void Build(){
            if(micPage!=null){micPage.Detach();micPage=null;}
            if(active!=null)return;
            double offset=scroll==null?0:scroll.VerticalOffset;
            panel.Children.Clear();
            var title=U.Row(new UIElement[]{U.Line("资源管理",19,U.Main,true),
                U.Line((CudaKit.Linked?"可用  ":"已安装  ")+(ResourceStore.InstalledCount+(FilmHearing.Ready?1:0)+(CudaKit.Ready?1:0))+" / "+(ResourceStore.Packs.Length+2)+
                    "    ·    "+Caption(ResourceStore.Packs.Where(p=>ResourceStore.Has(p.Id)).Sum(p=>p.Size)+FilmHearing.InstalledBytes+CudaKit.InstalledBytes),12.6,U.Soft),
                FloatWindow.FrameButtons(),U.Btn("",Close,"ghost","close",32)},151,0,64,34);

            var language=U.Btn("按语种下载",delegate{Tab(false);},!art && !componentView?"active":"ghost","listen",35);
            var parts=U.Btn("共享组件",delegate{if(active==null){art=false;componentView=true;scroll=null;Build();}},componentView?"active":"ghost",null,35);
            var looks=U.Btn("外观与动作",delegate{Tab(true);},art?"active":"ghost","study",37);
            var tabs=U.B(U.Row(new UIElement[]{language,null,parts,null,looks},0,4,0,4,0),"0C111C",12,4);
            choices=U.Stack(tabs,U.Gap(12));
            var head=U.Stack(title,U.Gap(13),choices);
            var items=new StackPanel();
            var group=ResourceStore.Packs.Where(p=>p.IsArt==art).OrderByDescending(p=>request!=null && request.Contains(p.Id)).ToArray();
            if(art){
                if(filter>0)group=group.Where(p=>ArtGroup(p.Id)==filter).ToArray();
                choices.Children.Add(U.Row(new UIElement[]{GroupChoice(0,"全部外观"),GroupChoice(2,"可爱卡通"),GroupChoice(3,"主题与节日")},0,0,0));
                choices.Children.Add(U.Gap(7));
                var missing=group.Where(p=>!ResourceStore.Has(p.Id)).ToArray();
                bool complete=missing.Length==0;
                string[] action={"一键下载全部外观","","一键下载卡通","一键下载主题"};
                int[] styles={26,0,9,17};
                var batch=U.Btn(complete?"全部已安装":action[filter],delegate{
                    if(!complete)Install(missing,null,new ResourceChoice());
                },complete?"active":"primary",null,41,13.7);
                batch.IsEnabled=!complete;
                string titleText=complete?styles[filter]+" 款外观均可使用":"还需下载 "+missing.Length+" 组   ·   "+Caption(missing.Sum(p=>OnlineMedia.Bytes(p)));
                string[] sub={"26 款外观 · 分为 12 组","","9 个卡通角色","含圣诞默认配乐"};
                var subtitle=U.Line(complete?"当前外观保持不变。":sub[filter]+" · 占用 "+Caption(missing.Sum(p=>p.Size)),11.8,U.Soft);
                choices.Children.Add(U.B(U.Row(new UIElement[]{
                    U.Stack(U.Line(titleText,14,U.Main,true),U.Gap(5),subtitle),null,batch},0,9,157),U.Card,12,12,U.BorderInk));
                choices.Children.Add(U.Gap(12));
            }else if(!componentView){
                var core=ResourceStore.Resolve(ResourceStore.Starter).ToArray();
                var all=ResourceStore.Resolve(group.Where(p=>p.Id!="voice-zh-plus").Select(p=>p.Id)).ToArray();
                choices.Children.Add(U.Row(new UIElement[]{
                    Preset("轻量 · 中英翻译与朗读",core),null,Preset("全部语种 · 标准语音",all)},0,10,0));
                choices.Children.Add(U.Gap(12));
            }else{
                var missing=ResourceStore.Resolve(group.Select(p=>p.Id)).ToArray();
                bool complete=missing.Length==0;
                var batch=U.Btn(complete?"已全部安装":"一键下载共享组件",delegate{
                    if(!complete)Confirm(missing.Select(p=>p.Id).ToArray(),null);
                },complete?"active":"primary",null,41,13.6);
                batch.IsEnabled=!complete;
                choices.Children.Add(U.B(U.Row(new UIElement[]{
                    U.Stack(U.Line(complete?"全部组件已就绪":"还需 "+missing.Length+" 组    ·    "+Caption(missing.Sum(p=>OnlineMedia.Bytes(p))),14,U.Main,true),
                    U.Gap(4),U.Line("含语言词表、识屏、听译和中文角色，不含外观",11.6,U.Soft)),null,batch},0,6,160),U.Card,12,10,U.BorderInk));
                choices.Children.Add(U.Gap(10));
            }
            if(!art){
                items.Children.Add(HearingTile());
                items.Children.Add(CudaTile());
                items.Children.Add(Tile("虚拟麦克风","通话发译声 · 单独安装，需系统授权","VB-Audio","配置",Microphone,false));
            }
            if(!art && !componentView){
                items.Children.Add(U.Line("只下载所选语言需要的组件。共享模型已安装时不会重复下载。",12,U.Soft));
                items.Children.Add(U.Gap(8));
                bool listen=ResourceStore.Has("listen");
                items.Children.Add(Tile("语音识别","15 种语言共用，跟读和听译需要",Caption(ResourceStore.Item("listen").Bytes),
                    listen?"已安装":"下载",delegate{if(listen){componentView=true;scroll=null;Build();}else Confirm(new[]{"listen"},null);},listen));
                foreach(var lang in YiShi.Language.All){
                    items.Children.Add(LanguageRow(lang));
                    if(lang.Code=="zh"){
                        const string optional="voice-zh-plus";
                        bool added=ResourceStore.Has(optional);
                        long bytes=added?ResourceStore.Item(optional).Size:ResourceStore.Resolve(new[]{optional}).Sum(p=>p.Bytes);
                        items.Children.Add(Tile("中文自由朗读 · 可选","中英等多语通话人物音色，支持中文译文",Caption(bytes),
                            added?"管理":"下载",delegate{
                                if(added){componentView=true;scroll=null;request=new[]{optional};Build();}
                                else Confirm(new[]{optional},null);
                            },added));
                    }
                }
            }else foreach(var p in group){
                var item=p;bool installed=ResourceStore.Has(item.Id);
                items.Children.Add(Tile(item.Name,item.Note,Caption(installed?item.Size:OnlineMedia.Bytes(item)),installed?"移除":"下载",
                    delegate{if(installed)ConfirmRemove(item);else if(item.IsArt)Install(new[]{item},null,new ResourceChoice());else Confirm(new[]{item.Id},null);},installed,item.IsArt?item.Id:null));
            }
            scroll=U.Scroll(items);
            var grid=new Grid();
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            footer=new StackPanel{Margin=new Thickness(0,12,0,0)};
            grid.Children.Add(head);Grid.SetRow(scroll,1);grid.Children.Add(scroll);
            Grid.SetRow(footer,2);grid.Children.Add(footer);
            panel.Children.Add(U.B(grid,U.Paper,13,13));
            scroll.ScrollToVerticalOffset(offset);
            ResetFooter();
            if(request!=null && !componentView)Confirm(request,wanted);
            request=null;wanted=null;
        }
        void Tab(bool next){if(active!=null)return;art=next;filter=0;componentView=false;scroll=null;Build();}
        FrameworkElement Preset(string title,Module[] parts){
            var button=U.Btn("",delegate{Confirm(parts.Select(p=>p.Id).ToArray(),null);},"",null,63);
            button.Content=U.Stack(U.Line(title,14,U.Main,true),U.Gap(3),
                U.Line(parts.Length==0?"已安装":"下载  "+Caption(parts.Sum(p=>OnlineMedia.Bytes(p))),12,U.Accent));
            button.IsEnabled=parts.Length>0;
            System.Windows.Automation.AutomationProperties.SetName(button,title);
            return button;
        }
        FrameworkElement LanguageRow(Language language){
            string lang=language.Code;
            string label=YiShi.Language.Chinese(lang)?"简繁共用 · 4 个场景角色":language.Local;
            var description=U.Stack(U.Line(language.Name,13.8,U.Main,true),U.Gap(2),U.Line(label,11.8,U.Soft));
            var text=LanguageButton("翻译",lang,ResourceStore.TextFor(lang));
            var speak=LanguageButton("朗读",lang,ResourceStore.SpeechFor(lang));
            var card=U.B(U.Row(new UIElement[]{description,text,null,speak},0,149,7,149),U.Card,10,10,U.BorderInk);
            card.Margin=new Thickness(0,0,4,6);return card;
        }
        Button LanguageButton(string action,string code,string[] ids){
            Module[] missing=ResourceStore.Resolve(ids).ToArray();
            bool installed=missing.Length==0;
            long bytes=missing.Sum(p=>OnlineMedia.Bytes(p));
            var b=U.Btn(action+(installed?"   已安装":"   "+Caption(bytes)),delegate{
                if(!installed)Confirm(ids,null);
                else{scroll=null;componentView=true;request=ids;Build();}
            },installed?"ghost":"active",null,35,12.3);
            b.ToolTip=String.Join("、",ids.Select(id=>ResourceStore.Item(id).Name))+(installed?" · 查看组件":"");
            System.Windows.Automation.AutomationProperties.SetName(b,YiShi.Language.Label(code)+action);
            return b;
        }
        FrameworkElement Tile(string label,string detail,string size,string verb,Action run,bool installed,string artId=null){
            var text=U.Stack(U.Line(label,14,U.Main,true),U.Gap(4),U.Line(detail,12.2,U.Soft));
            var tag=U.Line(size,12.3,installed?U.Soft:U.Accent);
            tag.ToolTip=installed?"已安装占用空间":"下载大小";
            FrameworkElement info=text;
            if(artId!=null && artId.StartsWith("pet")){
                string style=Friends.Styles[artId=="pet9"?Friends.Noel:artId[3]-'0'];
                var source=LookCatalog.CatalogCell(style,0);
                if(source!=null){
                    var mini=new Image{Source=source,Width=46,Height=46,Margin=new Thickness(-2,-4,0,-4)};
                    System.Windows.Media.RenderOptions.SetBitmapScalingMode(mini,System.Windows.Media.BitmapScalingMode.HighQuality);
                    mini.ToolTip=U.B(U.Stack(new Image{Source=source,Width=176,Height=176},U.Line(label+"   "+Friends.Endings[Friends.Index(style)],13,U.Main,true)),U.Card,10,9);
                    ToolTipService.SetInitialShowDelay(mini,180);
                    info=U.Row(new UIElement[]{mini,null,text},46,8,0);
                }
            }
            var row=U.Row(new UIElement[]{info,tag,U.Btn(verb,run,installed?"ghost":"active",null,34,13)},0,88,72);
            var card=U.B(row,U.Card,11,12,U.BorderInk);card.Margin=new Thickness(0,0,4,7);return card;
        }
        void ResetFooter(){
            footer.Children.Clear();
            var route=new ResourceChoice();
            int count=route.Files.Count;
            string source=route.Problem?"本地包不可读 · 改用网络":
                count==0?"GitHub 联网下载":"本地 "+count+" 组 · 缺少时联网";
            Button select=null;
            if(Package.Preview){
                Action<string> fail=s=>Status(s,true);
                select=U.Btn("选择资源包",()=>ResourceShelf.Pick(Window.GetWindow(this),ChooseArchive,fail),"active",null,30,12.3);
                select.ToolTip=I18n.T("选择收到的 ZIP，或拖入 Resources 文件夹。支持 Ctrl + V");
                LocalInput.Bind(select,ChooseArchive,fail);
            }
            var line=U.Line(source,12.2,U.Soft);
            line.ToolTip=count>0?route.Local:"从 GitHub 一式资源库下载，基础运行库由 PyPI 提供。安装前核验文件。";
            Button toggle=null;
            if(count>0||ResourceChoice.NetworkOnly)toggle=U.Btn(ResourceChoice.NetworkOnly?"本地优先":"仅用网络",
                delegate{ResourceChoice.NetworkOnly=!ResourceChoice.NetworkOnly;ResetFooter();},"ghost",null,28,12);
            footer.Children.Add(U.Row(new UIElement[]{line,toggle,select,
                U.Btn("存储位置",delegate{if(OpenSettings!=null && active==null)OpenSettings();},"ghost",null,28,12)},0,toggle==null?0:78,Package.Preview?104:0,82));
            footer.Children.Add(U.Gap(6));
            note=U.T(Package.Preview?"支持断点续传，也可拖入分享 ZIP 或 Resources 文件夹。":"按语种查看新增下载量，在共享组件中移除不再使用的资源。",12.4,U.Accent);
            footer.Children.Add(note);
        }
        internal void ChooseArchive(string file){
            if(active==null && string.Equals(Path.GetFileName(file),CudaKit.Prefix+".zip",StringComparison.OrdinalIgnoreCase)){AskCuda(file);return;}
            if(FilmHearing.LocalSource(file)){FetchHearing(file);return;}
            if(!Package.Preview || active!=null)return;
            try{
                string chosen=ResourceShelf.Select(file,true);
                var have=ResourceShelf.Contents(chosen);
                request=null;wanted=null;
                Build();
                var ids=have.Where(id=>!ResourceStore.Has(id)).ToArray();
                if(ids.Length==0){Status("这些组件已经安装。可继续选择其他资源包。");return;}
                Confirm(ids,null);
            }catch(Exception e){Status(ResourceShelf.Explain(e),true);}
        }
        void Status(string text,bool problem=false){
            ResetFooter();note.Text=text;note.ToolTip=text;
            note.Foreground=Ink.B(problem?U.Warn:U.Accent);
        }
        void Ask(string question,string detail,string verb,Action yes,bool terms=false,Action license=null){
            footer.Children.Clear();
            var row=U.Row(new UIElement[]{U.Line(question,14,U.Main,true),terms?U.Btn("查看许可",license??OnlineMedia.ReadTerms,"ghost",null,36,12):null,U.Btn("取消",ResetFooter,"ghost",null,36),null,
                U.Btn(verb,yes,"primary",null,36 )},0,terms?86:0,64,6,111);
            var info=U.T(detail,12.1,U.Soft);info.LineHeight=19;
            footer.Children.Add(U.B(U.Stack(row,U.Gap(6),info),U.Card,11,11,U.BorderInk));
        }
        void Confirm(string[] ids,string style){
            if(active!=null)return;
            var list=ResourceStore.Resolve(ids).ToArray();
            if(list.Length==0){if(style!=null)Use(style);else ResetFooter();return;}
            string title=style!=null?"下载并使用「"+Magic.StyleName(style)+"」":list.Length==1?"下载"+list[0].Name:"下载 "+list.Length+" 组所需资源";
            var route=new ResourceChoice();
            bool plus=list.Any(p=>p.Id=="voice-zh-plus"),terms=list.Any(p=>p.Id=="poly");
            if(plus)title=list.Length>3?"一键下载 "+list.Length+" 组组件？":"添加中文自由朗读？";
            string detail=route.Description(list)+" · 安装占用 "+Caption(list.Sum(p=>p.Size))+"。";
            if(plus)detail+="人物音色需 AVX2 和约 3 GiB 可用内存，可能误读。";
            if(terms)detail+="开始即同意多语朗读许可及附件 A。";
            if(!terms&&!plus&&list.Length<4)detail+="  "+String.Join("、",list.Select(p=>p.Name));
            Ask(title,detail,style==null?"开始下载":"下载并应用",delegate{Install(list,style,route);},terms);
        }
        void ConfirmRemove(Module p){
            if(active!=null)return;
            var block=ResourceStore.Blocker(p.Id);
            if(block!=null){Status(block,true);return;}
            Ask("移除「"+p.Name+"」？","可释放 "+Caption(p.Size)+"。保留设置和收藏，可随时重新下载。","确认移除",delegate{
                string problem=BeforeRemove==null?null:BeforeRemove(p.Id);
                if(problem!=null){Status(problem,true);return;}
                try{ResourceStore.Remove(p);if(Changed!=null)Changed(null);Build();Status("已移除「"+p.Name+"」");}
                catch{Status("资源正在使用或目录已改变，请关闭相关功能后重试。",true);}
            });
        }
        void Use(string style){if(Changed!=null)Changed(style);Close();}
        async void Install(Module[] list,string style,ResourceChoice route){
            if(active!=null)return;
            var source=new CancellationTokenSource();active=source;var cancel=source.Token;
            footer.Children.Clear();scroll.IsEnabled=choices.IsEnabled=false;
            note=U.Line("正在准备…",13,U.Main,true);progress=new ProgressBar{Minimum=0,Maximum=1,Height=6,Foreground=Ink.B(U.Accent)};
            var stop=U.Btn("取消下载",delegate{source.Cancel();},"alert",null,34,12.7);
            footer.Children.Add(U.Row(new UIElement[]{U.Stack(note,U.Gap(6),progress),null,stop},0,12,92));
            string result=art?"外观下载完成。请到「外观与贴边」悬停预览、单击应用。":"下载完成，已可离线使用。";bool success=false;
            try{
                long total=list.Sum(p=>p.Bytes);long done=0;int step=0;
                foreach(var item in list){
                    cancel.ThrowIfCancellationRequested();int position=++step;string local=route.For(item);
                    var ticker=System.Diagnostics.Stopwatch.StartNew();
                    long prior=done;bool first=true;
                    download=Task.Run(delegate{
                        ResourceStore.Install(item,local,cancel,delegate(double value){
                            if(!first&&ticker.ElapsedMilliseconds<200&&value<1)return;
                            first=false;ticker.Restart();
                            double share=(prior+value*item.Bytes)/total;
                            string label=OnlineMedia.Status(item,local,value,true);
                            Dispatcher.BeginInvoke(new Action(delegate{
                                if(active!=source || exiting)return;
                                progress.Value=share;
                                note.Text=(list.Length>1?position+"/"+list.Length+"  ":"")+label+"   "+Math.Floor(share*100)+"%";
                                note.ToolTip=note.Text;
                            }));
                        });
                    });
                    await download;
                    done+=item.Bytes;
                }
                success=true;
            }catch(InvalidDataException){result="校验未通过，未安装该组件。可切换「仅用网络」后重试。";}
            catch(UnauthorizedAccessException e){result=ResourceShelf.Explain(e);}
            catch(IOException e){result=ResourceShelf.Explain(e);}
            catch(Exception){result="未能完成下载。请检查网络、磁盘空间和存储位置后重试。";}
            finally{active=null;download=null;source.Dispose();Diagnostics.Mark(success?LogKind.资源已安装:LogKind.资源下载未完成);}
            if(exiting)return;
            if(Changed!=null)Changed(null);
            if(closing){Close();return;}
            if(success && style!=null){Use(style);return;}
            Build();Status(!success && cancel.IsCancellationRequested?"已保留进度，可在相同位置继续下载。":result,!success && !cancel.IsCancellationRequested);
            if(!success){
                footer.Children.Remove(note);
                var retry=U.Btn(cancel.IsCancellationRequested?"继续下载":"重试",delegate{
                    Confirm(list.Select(p=>p.Id).ToArray(),style);
                },"active",null,30,12.3);
                footer.Children.Add(U.Row(new UIElement[]{note,null,retry},0,6,90));
            }
        }
#if DEV
        internal FrameworkElement Proof{get{return panel;}}
        internal void ProofArt(){Tab(true);}
        internal void ProofRequest(string id){
            wanted=id;art=true;
            request=new[]{ResourceStore.ForStyle(id)};
            Build();
        }
#endif
    }
}
