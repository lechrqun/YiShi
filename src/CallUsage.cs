// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using U=YiShi.StudioUI;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    internal sealed class CallUse {
        internal string App,Input,Output;
        internal static string Name(string process,bool wechat,bool web){
            switch((process??"").ToLowerInvariant()){

                case "wechat":case "weixin":return wechat?"微信":"";
                case "msedge":case "chrome":case "firefox":return web?"浏览器":"";
                default:return "";
            }
        }
    }
    internal static partial class CoreSound {
        // WASAPI session metadata only. No IAudioClient and no sample access.
        [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface SessionManager {
            void SessionControl(IntPtr id,uint flags,out IntPtr control);
            void Volume(IntPtr id,uint flags,out IntPtr volume);
            void Sessions(out SessionList list);
        }
        [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface SessionList {
            void Count(out int count);
            void Get(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
        }
        [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface SessionInfo {
            void State(out int state);
            void Name(out IntPtr name);void SetName(IntPtr name,IntPtr context);
            void Icon(out IntPtr name);void SetIcon(IntPtr name,IntPtr context);
            void Group(out Guid id);void SetGroup(ref Guid id,IntPtr context);
            void Watch(IntPtr events);void Unwatch(IntPtr events);
            void Key(out IntPtr id);void Instance(out IntPtr id);
            [PreserveSig]int ProcessId(out uint id);
        }
        static Dictionary<string,string> Busy(Enumeration items,int flow,Dictionary<int,string> apps){
            var result=new Dictionary<string,string>();
            Endpoints endpoints=null;
            try{
                items.List(flow,1,out endpoints);
                uint n;endpoints.Count(out n);
                for(uint i=0;i<n;i++){
                    Endpoint point=null;object manager=null;SessionList sessions=null;
                    try{
                        endpoints.Item(i,out point);
                        Guid iid=typeof(SessionManager).GUID;
                        point.Activate(ref iid,23,IntPtr.Zero,out manager);
                        ((SessionManager)manager).Sessions(out sessions);
                        int total;sessions.Count(out total);
                        for(int k=0;k<total;k++){
                            object obj=null;
                            try{
                                sessions.Get(k,out obj);
                                var session=(SessionInfo)obj;
                                int state;session.State(out state);
                                if(state!=1)continue;
                                uint id;
                                string label;
                                if(session.ProcessId(out id)!=0 || !apps.TryGetValue((int)id,out label))continue;
                                string key;point.Id(out key);
                                if(result.ContainsKey(label) && result[label]!=key)result[label]=null;
                                else result[label]=key;
                            }catch(COMException){}finally{Drop(obj);}
                        }
                    }catch(Exception){}finally{Drop(sessions);Drop(manager);Drop(point);}
                }
            }finally{Drop(endpoints);}
            return result;
        }
        internal static CallUse Detect(bool wechat,bool web){
            if(!wechat && !web)return null;
            Enumeration items=null;
            try{
                var ids=new Dictionary<int,string>();
                foreach(var process in new[]{"WeChat","Weixin","msedge","chrome","firefox"}){
                    string app=CallUse.Name(process,wechat,web);
                    if(app=="")continue;
                    foreach(var p in Process.GetProcessesByName(process))using(p){try{ids[p.Id]=app;}catch{}}
                }
                if(ids.Count==0)return null;
                items=(Enumeration)new Devices();
                var mic=Busy(items,1,ids);
                if(mic.Count==0)return null;
                var play=Busy(items,0,ids);
                foreach(var app in new[]{"微信","浏览器"}){
                    string capture,render;
                    if(!mic.TryGetValue(app,out capture))continue;
                    play.TryGetValue(app,out render);
                    return new CallUse{App=app,Input=capture,Output=render};
                }
            }catch{}finally{Drop(items);}
            return null;
        }
    }

    internal sealed class CallEdge {
        string prior="",notice="";
        int consecutive,absent;
        internal bool ShouldShow(string app){
            if(String.IsNullOrEmpty(app)){
                prior="";consecutive=0;
                if(++absent>=3)notice="";
                return false;
            }
            absent=0;
            consecutive=prior==app?consecutive+1:1;prior=app;
            if(consecutive<2 || notice==app)return false;
            notice=app;return true;
        }
    }

    internal sealed partial class Controller {
        readonly CallEdge edge=new CallEdge();
        readonly Stopwatch callScan=Stopwatch.StartNew();
        volatile bool callLocked;
        bool checkingCall;
        FloatWindow callPrompt;
        void CloseCallPrompt(){
            var old=callPrompt;callPrompt=null;if(old!=null)old.Close();
        }
        bool CanNudge(){
            return !closed && !callLocked && (Room==null || !Room.Live && !Room.Recording) &&
                !Picker.IsVisible && !dragging && selectingText==null;
        }
        async void CheckCallUsage(){
            bool w=Opt.RemindWeChat,b=Opt.RemindBrowser;
            if(!w && !b){if(callPrompt!=null)CloseCallPrompt();return;}
            if(checkingCall || callScan.ElapsedMilliseconds<2400 || !CanNudge())return;
            callScan.Restart();checkingCall=true;
            try{
                var use=await Task.Run(()=>CoreSound.Detect(w,b));
                if(!CanNudge() || w!=Opt.RemindWeChat || b!=Opt.RemindBrowser)return;
                if(use==null && callPrompt!=null)CloseCallPrompt();
                if(edge.ShouldShow(use==null?"":use.App))OfferCall(use);
            }catch{}finally{checkingCall=false;}
        }
        void OfferCall(CallUse use){
            CloseCallPrompt();
            var alert=callPrompt=new FloatWindow(false,false);
            alert.Title=I18n.T("一式 · 通话提醒");
            var later=U.Btn("忽略",CloseCallPrompt,"ghost",null,32,12.4);
            var open=U.Btn("打开通话翻译",delegate{
                CloseCallPrompt();
                if(!CanNudge())return;
                if(!Wand.IsVisible || Dock.Collapsed)ShowAgain();
                OpenStudio(1);
                if(Room!=null)Room.CheckEndpoints(use);
            },"primary",null,34,12.6);
            var title=U.Line(use.App+"正在使用麦克风",14,U.Main,true);
            var note=U.Line("一式尚未收音 · 确认设备后再开始",12,U.Soft);
            var card=U.B(U.Stack(title,U.Gap(5),note,U.Gap(12),U.Row(new UIElement[]{later,null,open},68,10,0)),U.Paper,13,14,U.BorderInk);
            card.Width=304;card.Height=125;
            alert.Content=new Viewbox{Stretch=Stretch.Uniform,Child=card};
            var screen=Forms.Screen.FromPoint(Win.Center(Wand.Bounds)).WorkingArea;
            double dpi=Win.Scale(Win.Center(screen));int width=Win.Px(304*dpi),height=Win.Px(125*dpi);
            alert.Present(new Box(screen.Right-width-16,screen.Bottom-height-16,width,height));
            Win.Later(dispatcher,18000,delegate{if(callPrompt==alert)CloseCallPrompt();});
        }
    }
}
