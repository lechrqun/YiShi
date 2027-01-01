// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Runtime.InteropServices;
using System.Text;
namespace YiShi {
    internal static class CheckRunning {
        [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")]static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint value);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint id);
        [STAThread] static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var w=Win.FindWindow(null,Wand.WindowName);
            if(w==IntPtr.Zero){Console.WriteLine("No running wand");return 2;}
            uint pid;GetWindowThreadProcessId(w,out pid);
            bool visible=Win.IsWindowVisible(w);
            int style=GetWindowLong(w,-20);var rect=Win.WindowBox(w);
            uint aff;GetWindowDisplayAffinity(w,out aff);
            bool hit=Win.WindowFromPoint(Win.Center(rect))==w;
            Console.WriteLine("PID {0} | Wand visible {1} | {2} | DPI {3} | topmost {4} | no activation {5} | tool window {6} | center hit {7} | display exclusion {8}",
                pid,visible,rect,Win.GetDpiForWindow(w),(style&8)!=0,(style&0x08000000)!=0,(style&128)!=0,hit,aff);
            return visible&&hit&&(style&8)!=0?0:3;
        }
    }
}
