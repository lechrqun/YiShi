// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Studio {
        SoundClinic clinic;
        internal void FollowComputer(){
            if(AudioInUse)return;
            StopSpeech();
            opt.CallPlayback=opt.CallMicrophone="";
            sourcePort=micPort=0;previousCallMic=-1;
            Array.Clear(narrationOutputs,0,narrationOutputs.Length);
            RefreshDeviceMenus();
        }
        void InspectSound(){
            HideChoices();StopSpeech();if(tab==0)PauseFilm();
            Action exit=delegate{
                HideChoices();if(!closed){DrawPage();Notice("可在声音排查中试听和更换设备。");}
            };
            clinic=new SoundClinic(exit,()=>!closed&&!AudioInUse&&!StudyBusy&&!choosingInput,delegate{
                FollowComputer();Save();
            }){Height=455};
            Dialog(clinic,HideChoices,485);
        }
    }
    internal sealed partial class DeskPanel {
        SoundClinic clinic;
        void CloseSound(){if(clinic!=null){clinic.Detach();clinic=null;}}
        void InspectSound(){
            CloseSound();
            clinic=new SoundClinic(delegate{CloseSound();General();},()=>!left&&!ui.ManualBlocked,delegate{
                opt.CallMicrophone=opt.CallPlayback="";
                if(ui.Room!=null)ui.Room.FollowComputer();
                ui.PersistDesk();
            });
            Body(clinic,false);Note("通话结束后，一式会在应用释放麦克风时恢复原输入。");
        }
        FrameworkElement SoundCard(){
            var row=Pair("扬声器与麦克风",U.Btn("声音排查",InspectSound,"active",null,32,13),112);
            var panel=Card(row,U.Gap(2),Info("视频无声、通话听不见时，在这里检测和更换设备。"));
            panel.Padding=new Thickness(12,8,12,8);return panel;
        }
    }
}
