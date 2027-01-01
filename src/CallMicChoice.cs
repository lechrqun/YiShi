// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Listening {
        internal string ActualMic {
            get {lock(gate)return !closed && !finishing && started[1]?bound[1]:null;}
        }
        // A newly confirmed input must not chase changes in Windows defaults.
        // Keep an already-open stream when the visible hardware ID matches.
        internal bool PinMic(string id){
            if(CoreSound.Follows(id))return false;
            lock(gate){
                if(closed || finishing || !both || sessionDevices)return false;
                if(bound[1]==id && devices[1]!=null)desired[1]=id;
                else Rebind(1,id);
                return true;
            }
        }
    }
    internal sealed class CallMicChoice {
        readonly List<AudioPort> ports;
        readonly string main,comm;
        internal AudioPort Selected {get;private set;}
        readonly StackPanel rows=new StackPanel();
        internal Action Changed;
        static bool Real(AudioPort p){return p!=null && !CoreSound.Follows(p.Id) && !CoreSound.VirtualOutput(p);}
        static bool Headset(AudioPort p){
            return System.Text.RegularExpressions.Regex.IsMatch(p.Name+" "+p.InterfaceName+" "+p.Description,
                "耳机|耳機|耳麦|耳麥|蓝牙|藍牙|Headset|Headphones|Earbuds|Hands[- ]?Free|Bluetooth",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        internal CallMicChoice(List<AudioPort> all,string requested,string defaultId,string communications){
            main=defaultId;comm=communications;
            // A missing explicit choice must never become an open laptop mic.
            string preferred=CoreSound.Follows(requested)?(requested=="@communications"?comm:main):requested;
            ports=all.Where(Real).OrderByDescending(p=>p.Id==preferred).ThenByDescending(Headset).ThenByDescending(p=>p.Id==main).ToList();
            Selected=ports.FirstOrDefault(p=>p.Id==preferred);
        }
        internal static AudioPort Validate(List<AudioPort> current,string id){
            return current.FirstOrDefault(p=>Real(p)&&p.Id==id);
        }
        internal FrameworkElement Build(){
            Draw();
            var scroller=U.Scroll(rows);scroller.MaxHeight=115;
            return scroller;
        }
        void Draw(){
            rows.Children.Clear();
            if(Selected==null)rows.Children.Add(U.T(ports.Count==0?"没有检测到可用麦克风，请连接后重试。":"原麦克风不可用，请重新选一个。",12.2,U.Warn));
            foreach(var item in ports){
                var p=item;
                bool chosen=Selected==p;
                var b=U.Btn("",delegate{
                    if(Selected==p)return;
                    Selected=p;Draw();
                    if(Changed!=null)Changed();
                },chosen?"active":"muted",null,34);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                string caption=p.Id==main?"系统默认":p.Id==comm?"通信默认":Headset(p)?"耳麦":"";
                string tone=chosen?U.Accent:U.Main;
                b.Content=U.Row(new UIElement[]{
                    U.RawLine(chosen?"✓":"○",14,tone,true),U.RawLine(p.Name,12.7,tone,chosen),
                    U.Line(caption,11.4,chosen?U.Accent:U.Soft)},22,0,caption==""?2:57);
                b.ToolTip=p.Name;
                b.Margin=new Thickness(0,2,0,2);
                System.Windows.Automation.AutomationProperties.SetName(b,(chosen?"已选 · ":"")+p.Name+" "+caption);
                rows.Children.Add(b);
            }
        }
    }
}
