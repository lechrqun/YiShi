// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
namespace YiShi {
    // An old application-specific assignment can survive a restart. Only list
    // assignments whose endpoint belongs to a detected VB audio adapter.
    internal sealed class AppPins {
        internal int Pid;
        internal long Started;
        internal string Label;
        internal readonly Dictionary<int,string> Pinned=new Dictionary<int,string>();
        internal static bool IsDevice(string stored,string id){
            if(String.IsNullOrEmpty(stored)||String.IsNullOrEmpty(id))return false;
            if(AppInputPlan.Equal(stored,id))return true;
            string prefix=AppInputPlan.Prefix+id+"#";Guid category;
            return stored.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) &&
                   Guid.TryParseExact(stored.Substring(prefix.Length),"B",out category);
        }
        internal static List<AppPins> Find(SoundMap map,out bool supported){
            var results=new List<AppPins>();supported=true;
            if(!(map.Api is WindowsSoundPolicy) || !map.Outputs.Concat(map.Inputs).Any(CablePair.IsCable))return results;
            try{
                using(var api=new WindowsInput()){
                    var ids=new HashSet<int>(CoreSound.SessionClients(0).Seen);
                    ids.UnionWith(CoreSound.MicClients().Seen);
                    foreach(string name in new[]{"Weixin","WeChat"})
                        foreach(var p in Process.GetProcessesByName(name))using(p){ids.Add(p.Id);}
                    var done=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    int self=Process.GetCurrentProcess().Id;
                    foreach(int pid in ids.Where(x=>x>0&&x!=self)){
                        try{
                            using(var p=Process.GetProcessById(pid)){
                                if(p.SessionId!=MicClient.Session||p.HasExited)continue;
                                string app=p.ProcessName,path=p.MainModule.FileName;
                                if(String.IsNullOrEmpty(path)||done.Contains(path))continue;
                                var result=new AppPins{Label=MicClient.IsChat(app)?"微信":app,Pid=p.Id,Started=p.StartTime.ToUniversalTime().Ticks};
                                for(int i=0;i<6;i++){
                                    string value=api.Preference(pid,i/3,i%3);
                                    if((i<3?map.Outputs:map.Inputs).Any(x=>CablePair.IsCable(x)&&IsDevice(value,x.Id)))result.Pinned[i]=value;
                                }
                                if(result.Pinned.Count>0){results.Add(result);done.Add(path);}
                            }
                        }catch{}
                    }
                }
            }catch{supported=false;}
            return results;
        }
        internal string Type {
            get{
                bool input=Pinned.Keys.Any(i=>i>=3),output=Pinned.Keys.Any(i=>i<3);
                return input&&output?"播放和麦克风":input?"麦克风":"播放";
            }
        }
        internal bool Release(){
            using(var p=Process.GetProcessById(Pid))
            using(var api=new WindowsInput()){
                if(p.HasExited||p.SessionId!=MicClient.Session||p.StartTime.ToUniversalTime().Ticks!=Started)return false;
                foreach(var item in Pinned){
                    int i=item.Key;
                    if(p.HasExited||CoreSound.MicClients().Active.Count!=0)return false;
                    var now=api.Preference(Pid,i/3,i%3);
                    if(String.IsNullOrEmpty(now))continue;
                    if(!AppInputPlan.Equal(now,item.Value)||!api.ClearCable(Pid,i/3,i%3,now))return false;
                }
                return Pinned.Keys.All(i=>String.IsNullOrEmpty(api.Preference(Pid,i/3,i%3)));
            }
        }
    }
}
