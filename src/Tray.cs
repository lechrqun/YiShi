// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Reflection;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal sealed partial class Controller {
        internal bool InTray;
        Forms.NotifyIcon tray;
        Icon trayImage;
        void StartTray(){
            if(tray!=null)return;
            try{
                trayImage=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                var list=new Forms.ContextMenuStrip();
                list.Items.Add(I18n.T("打开一式"),null,(s,e)=>After(RestoreTray));
                list.Items.Add(I18n.T("显示悬浮球"),null,(s,e)=>After(ShowAgain));
                list.Items.Add(I18n.T("资源管理"),null,(s,e)=>After(delegate{RestoreTray();Action("resources");}));
                list.Items.Add(new Forms.ToolStripSeparator());
                list.Items.Add(I18n.T("退出一式"),null,(s,e)=>After(Exit));
                tray=new Forms.NotifyIcon{Icon=trayImage??SystemIcons.Application,Text="一式 · YiShi",ContextMenuStrip=list,Visible=true};
                tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)After(RestoreTray);};
            }catch{EndTray();}
        }
        void EndTray(){
            if(tray!=null){
                var list=tray.ContextMenuStrip;tray.Visible=false;tray.Dispose();tray=null;
                if(list!=null)list.Dispose();
            }
            if(trayImage!=null){trayImage.Dispose();trayImage=null;}
        }
        internal void ToTray(){
            if(closed||InTray)return;
            StartTray();
            if(tray==null){Menu.MinimizeFrame();return;}
            PrivacyStop();Dock.Suspend();Wand.Hide();Hint.Clear();InTray=true;
            try{tray.ShowBalloonTip(1800,"一式",I18n.T("已收至托盘，点击图标恢复，右键可退出一式。"),Forms.ToolTipIcon.Info);}catch{}
        }
        void ResumeBall(){
            if(!InTray)return;
            InTray=false;Dock.Resume();
        }
        internal void RestoreTray(){
            if(closed)return;
            ResumeBall();ShowSettings();
        }
    }
}