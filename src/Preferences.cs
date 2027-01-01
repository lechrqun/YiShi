// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Net;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace YiShi {
    internal static class ReleaseInfo {
        const string Repo="lechrqun/YiShi";
        internal static void Open(){
            using(var start=Process.Start(new ProcessStartInfo("https://github.com/"+Repo+"/releases"){UseShellExecute=true})){}
        }
        internal static string Interpret(string data,out bool visit){
            visit=false;
            var json=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=20};
            var release=json.Deserialize<Dictionary<string,object>>(data);
            object tag,draft,pre;
            if(release==null || !release.TryGetValue("tag_name",out tag) || !release.TryGetValue("draft",out draft) ||
               !release.TryGetValue("prerelease",out pre) || !false.Equals(draft) || !false.Equals(pre))return "未检测到可用的正式版。";
            var match=Regex.Match(tag as string??"",@"^[vV]?(\d{1,6}\.\d{1,6}\.\d{1,6})$");
            Version version;
            if(!match.Success || !Version.TryParse(match.Groups[1].Value,out version))return "未能确认正式版本号，请稍后重试。";
            visit=true;
            return version>ClientRelease.Current?"发现正式版 "+version+"，可在版本页查看说明并下载。":"当前为 "+ClientRelease.Number+"，未发现更新的正式版。";
        }
        internal static string Query(out bool visit){
            visit=false;
            try{
                var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/"+Repo+"/releases/latest");
                req.UserAgent="YiShi/1.0.0";req.Accept="application/vnd.github+json";
                req.AllowAutoRedirect=false;req.Timeout=9000;req.ReadWriteTimeout=9000;req.UseDefaultCredentials=false;
                using(var response=req.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                    var buffer=new char[262145];int n=reader.ReadBlock(buffer,0,buffer.Length);
                    if(n==buffer.Length)return "版本信息过大，请稍后重试。";
                    return Interpret(new string(buffer,0,n),out visit);
                }
            }catch(WebException ex){
                using(var r=ex.Response as HttpWebResponse){
                    if(r!=null && r.StatusCode==HttpStatusCode.NotFound)return "软件暂无公开正式版。资源可在「资源管理」中下载。";
                    if(r!=null && ((int)r.StatusCode==403 || (int)r.StatusCode==429))return "版本服务限制了此次访问，请稍后再检查。";
                }
                return "未能连接到 GitHub，请检查网络后重试。";
            }catch{return "未能读取版本信息，请稍后重试。";}
        }
    }
    internal sealed partial class Studio {
        internal Action<string[]> ResourcesNeeded;
        bool HasCore{get{return ResourceStore.Has("core");}}
        bool HasVoice{get{return HasCore && ResourceStore.Has("listen");}}
        string[] requestedPacks;
        string resourceNotice;
        internal void RefreshInstalledPacks(){
            if(closed)return;
            if(requestedPacks!=null && !ResourceStore.Resolve(requestedPacks).Any()){
                requestedPacks=null;
                if(hasWarning && status.Text==resourceNotice)
                    Notice(tab==2 && section==StudySection.Dialogues?"朗读已就绪 · 点整段播放或单句喇叭试听":"所需资源已就绪，可以继续使用");
            }
            if(tab==2 && section==StudySection.Reader && !StudyBusy && !HasDialog && YiShi.Language.Chinese(A))DrawPage();
        }
        bool NeedPacks(params string[] ids){
            var needed=ResourceStore.Resolve(ids).ToArray();
            if(needed.Length==0)return true;
            requestedPacks=ids.ToArray();
            resourceNotice="请先下载"+String.Join("、",needed.Select(p=>p.Name))+"，完成后再开始。";
            Notice(resourceNotice,true);
            if(ResourcesNeeded!=null)ResourcesNeeded(ids);
            return false;
        }
        bool RequireCore(){return RequirePair(tab==2?A:from,tab==2?B:to);}
        bool RequirePair(string a,string b){return NeedPacks(ResourceStore.Pair(a,b));}
        bool RequirePractice(string lang){return NeedPacks("core","lang-"+lang,"listen");}
        bool RequireSpeech(string lang){return NeedPacks(ResourceStore.SpeechFor(lang));}
        bool RequireVoice(bool recognition=true,bool synthesis=false){
            string a=tab==2?A:from,b=tab==2?B:to;
            var list=ResourceStore.Pair(a,b).ToList();
            if(recognition)list.Add("listen");
            if(synthesis){
                list.AddRange(ResourceStore.SpeechFor(a));
                if(tab==1)list.AddRange(ResourceStore.SpeechFor(b));
            }
            return NeedPacks(list.Distinct().ToArray());
        }
        internal bool HasDialog{get{return modal.Visibility==System.Windows.Visibility.Visible;}}
    }
    internal sealed partial class Controller {
        Downloads downloads;
        bool returnToStudio;
        void UserTheme(object sender,UserPreferenceChangedEventArgs args){
            After(delegate{
                if(Opt.ToolsTheme!="system" || (Room!=null && Room.HasDialog))return;
                if(StudioUI.Configure(Opt.ToolsTheme))RefreshColors();
            });
        }
        void RefreshColors(){
            StudioUI.Configure(Opt.ToolsTheme);Sync();
            if(Room!=null && !Room.HasDialog)Room.RefreshTheme();
            if(downloads!=null)downloads.Build();
        }
        void ApplyStyle(string id){
            if(!Magic.Valid(id) || !ResourceStore.OwnsStyle(id))return;
            Fx.Stop();Opt.UseAppearance(id);Wand.Transitions=Opt.Motion!="off";Wand.SetStyle(id);Save();Hint.Clear();Friends.Warm(Friends.Index(id));Sync();
        }
        bool Ready(string a,string b){return ResourceStore.Pair(a,b).All(ResourceStore.Has);}
        bool ReadyFor(string a,string b){
            if(Ready(a,b))return true;
            OpenResources(ResourceStore.Pair(a,b),null);return false;
        }
        void OpenResources(string[] ids,string style){
            DropDesk();
            if(ids==null && style==null)DetectLibrary();
            if(Menu.Face.Pane!="resources"){
                returnToStudio=Room!=null && Room.Inline && PaletteFace.Tool(Menu.Face.Pane);
                if(returnToStudio)Room.PauseForResources();
            }
            Hint.Clear();Fx.Stop();
            if(downloads==null){
                var d=downloads=new Downloads{Preferences=Opt,Persist=Save};
                d.OpenSettings=delegate{GoDesk("general");};
                d.MicIdle=delegate{return Room==null || (!Room.Live && !Room.Recording && !Room.StudyBusy);};
                d.BeforeRemove=delegate(string id){
                    if(ResourceStore.Item(id).IsArt){
                        Fx.Stop();Fx.ReleasePaint();Panorama.Release();
                        if(ResourceStore.ForStyle(Opt.Style)==id)ApplyStyle(Magic.OriginId);
                    }else{
                        if(On || Writer.Active || (Room!=null && (Room.Live || Room.StudyBusy || !Room.Inline)) || Pad!=null)
                            return "请先结束翻译、录音或播放，并关闭浮动工具。";
                        if(Room!=null)CloseStudio();
                        loaded=false;engine.Unload();
                    }
                    return null;
                };
                d.Changed=delegate(string id){
                    if(closed)return;
                    if(Room!=null)Room.RefreshInstalledPacks();
                    MotionStrip.RefreshBundled();
                    if(id!=null)ApplyStyle(id);
                    Sync();
                };
                d.Closed+=delegate{
                    if(downloads!=d)return;
                    downloads=null;
                    if(Menu.Face.Pane=="resources"){
                        Menu.Unmount();
                        if(!closed && returnToStudio && Room!=null && Room.Inline)Room.RestoreInline();
                    }
                };
            }
            if(!Menu.IsVisible){if(Dock.Collapsed)Dock.Wake();Sync();Menu.Open();}
            downloads.Open(Wand.Bounds,ids,style);
            Menu.Mount("resources",downloads,544,566);
        }
        bool Preferences(string key){
            if(key=="guide"){StartGuide();return true;}
            if(key=="snap" || key=="selecttext"){UseTranslation(key=="snap");return true;}
            if(key=="resources"){OpenResources(null,null);return true;}
            if(key=="replay"){
                Hint.Clear();Fx.Quiet=Room!=null;
                Fx.Cast(Wand,Opt,true);return true;
            }
            if(key.StartsWith("view.")){
                string id=key.Substring(5);
                if(id=="system" || id=="light" || id=="dark"){
                    Opt.ToolsTheme=id;Save();RefreshColors();
                }
                return true;
            }
            if(key.StartsWith("editkey.")){
                int id;if(Int32.TryParse(key.Substring(8),out id))EditShortcut(id);return true;
            }
            if(key=="resetkeys"){
                for(int id=1;id<=9;id++)Free(id);
                Opt.Shortcuts=Hotkeys.Defaults();BindKeys();Save();Sync();return true;
            }
            if(key=="releases"){
                if(Menu.Face.CanVisit)try{ReleaseInfo.Open();}catch{Menu.Face.UpdateStatus="无法打开浏览器。";Sync();}
                return true;
            }
            if(key!="update")return false;
            CheckClient(false);
            return true;
        }
    }
}
