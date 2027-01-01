// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
namespace YiShi {
    // Opening a snipping UI is not switching to a new translation target.
    // Only inspect the foreground process name; no global key or mouse hooks.
    internal static class CapturePause {
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int capacity);
        static readonly object sync=new object();
        static IntPtr last;
        static uint process;
        static bool snip;
        internal static bool Snipper(string name){
            switch((name??"").ToLowerInvariant()){
                case "screenclippinghost":case "screensketch":case "snippingtool":
                case "snippingtooloverlay":case "snipaste":case "pixpin":case "sharex":
                case "qqscreenshot":case "greenshot":case "lightshot":return true;
                default:return false;
            }
        }
        internal static bool Active(IntPtr foreground){
            if(foreground==IntPtr.Zero)return false;
            uint id;GetWindowThreadProcessId(foreground,out id);
            if(id==0)return false;
            lock(sync){
                if(foreground==last && id==process)return snip;
                last=foreground;process=id;snip=false;
                var text=new StringBuilder(128);GetClassName(foreground,text,text.Capacity);
                string kind=text.ToString().ToLowerInvariant();
                if(kind.Contains("screenshot") || kind.Contains("snipping") || kind.Contains("screenclip") ||
                    kind.Contains("snipper") || kind.Contains("screensnip"))return snip=true;
                try{using(var app=Process.GetProcessById((int)id))snip=Snipper(app.ProcessName);}
                catch(Exception){/* A native overlay may already have closed. */}
                return snip;
            }
        }
    }
}
