// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    // Cast the speakers that actually deliver the lines. Characters mentioned
    // by a narrator do not acquire the narrator's lines. Only built-in scripts
    // receive this metadata, never an import with a matching filename.
    internal sealed class StudyCast {
        internal const int Mature=6;
        internal readonly string Title,A,B,Voices;
        internal StudyCast(string title,string a,string b,string voices){
            Title=title;A=a;B=b;Voices=voices;
        }
        internal string Role(bool second){return second?B:A;}
        internal static readonly int[] MandarinIds={0,1,2,3,Mature};
        internal static readonly string[] CharacterTones={"轻柔","清爽","明快","沉稳","清晰","明朗","成熟温和"};
        internal static readonly StudyCast[] Short={
            new StudyCast("改签车票","旅客","售票员","01"),
            new StudyCast("咖啡小店","顾客","店员","12"),
            new StudyCast("问路与换乘","游客","路人","23"),
            new StudyCast("校园借书","学生","馆员","03"),
            new StudyCast("线上会议","同事","汇报人","32"),
            new StudyCast("酒店入住","住客","前台","30"),
            new StudyCast("约朋友见面","邀约人","朋友","21"),
            new StudyCast("面试开场","面试官","应聘者","30"),
            new StudyCast("餐厅点单","顾客","服务员","12"),
            new StudyCast("快递查询","顾客","客服","03")
        };
        internal static StudyCast Scene(int row){
            return row<0 || row/4>=Short.Length?null:Short[row/4];
        }
        internal static readonly StudyCast[] Library={
            new StudyCast("改签那班早车","母亲","售票员","61"),
            new StudyCast("在机场找回一只旧箱子","旅客","行李员","12"),
            new StudyCast("租房看房与押金","租客","带看人","03"),
            new StudyCast("项目会上重新排期","负责人","调研员","61"),
            new StudyCast("蓝牙耳机为什么没有声音","求助者","同伴","12"),
            new StudyCast("第一次参加读书会","新成员","主持人","03"),
            new StudyCast("把点错的菜换回来","顾客","服务员","21"),
            new StudyCast("第一次见面试官","面试官","妮娜","30"),
            new StudyCast("和邻居借一台相机","借用人","邻居","23"),
            new StudyCast("夜里抵达小旅馆","住客","前台","61"),
            new StudyCast("讨论一份不一致的数据","审阅人","撰写人","32"),
            new StudyCast("错过包裹后的电话","收件人","客服","10"),
            new StudyCast("高考模拟 · 校车改线","老师","","6"),
            new StudyCast("高考模拟 · 一次被改变的比赛","同学","汤姆","21"),
            new StudyCast("四级模拟 · 校园共享工具","主持人","利奥","21"),
            new StudyCast("六级模拟 · 城市夜间温度","讲解员","","3"),
            new StudyCast("雅思模拟 · 社区课程咨询","咨询人","接待员","16"),
            new StudyCast("托福模拟 · 动物为什么会绕路","讲师","学生","32"),
            new StudyCast("专四模拟 · 博物馆里的声音","馆员","","6"),
            new StudyCast("专八模拟 · 口述史的空白","受访者","采访者","30"),
            new StudyCast("寄往昨天的明信片","旁白","","0"),
            new StudyCast("听得见星星的修理铺","旁白","女孩","30"),
            new StudyCast("最后一班渡船","旁白","哥哥","61"),
            new StudyCast("十七号座位的地图","旁白","","6")
        };
        internal static StudyCast BuiltIn(string name){
            return Library.FirstOrDefault(t=>String.Equals(t.Title,name,StringComparison.Ordinal));
        }
        internal static int Gender(int id){return id==0||id==2||id==Mature?0:1;}
        internal static bool ValidActor(int id){return Array.IndexOf(MandarinIds,id)>=0;}
        internal static string Name(int id){return ManualVoice.Actors[id];}
        internal static string Display(bool english,int id){
            return !english?Name(id):id<2?ManualVoice.EnglishNames[id]:Name(id-2);
        }
        internal static int[] Choices(bool english){
            return english?Enumerable.Range(0,9).ToArray():MandarinIds;
        }
        string Key(bool english){return (english?"en/":"zh/")+Title;}
        internal string DefaultPair(Options opt,bool english){
            if(!english)return Voices;
            // Keep lightweight English available without the optional model.
            // Natural mode uses per-role character voices and also allows manual picks.
            bool premium=opt.EnglishReading>=2;
            return String.Concat(Voices.Select(ch=>{
                int actor=ch-'0';
                return (char)('0'+(premium?actor+2:Gender(actor)));
            }));
        }
        internal bool Valid(string pair,bool english){
            if(pair==null || pair.Length!=Voices.Length || (pair.Length==2&&pair[0]==pair[1]))return false;
            return pair.All(c=>english?c>='0'&&c<='8':ValidActor(c-'0'));
        }
        internal string Pair(Options opt,bool english){
            string pair;
            if(opt.LessonVoices!=null && opt.LessonVoices.TryGetValue(Key(english),out pair)&&Valid(pair,english))return pair;
            return DefaultPair(opt,english);
        }
        internal int Voice(Options opt,bool second,bool english){
            string pair=Pair(opt,english);
            return pair[second&&pair.Length>1?1:0]-'0';
        }
        internal void Select(Options opt,bool second,bool english,int value){
            if(opt.LessonVoices==null)opt.LessonVoices=new Dictionary<string,string>();
            if(value<0){opt.LessonVoices.Remove(Key(english));return;}
            var pair=Pair(opt,english).ToCharArray();int i=second?1:0;
            if(i>=pair.Length || !Choices(english).Contains(value))return;
            char next=(char)('0'+value);
            if(pair.Length==2&&pair[1-i]==next)pair[1-i]=pair[i];
            pair[i]=next;
            opt.LessonVoices[Key(english)]=new string(pair);
        }
    }
    internal sealed partial class Studio {
        ListeningTrack readingTrack;
        StudyCast ReadingCast {
            get{return tab==2&&section==StudySection.Reader&&listeningPart>=0&&readingTrack!=null?readingTrack.Cast:null;}
        }
        Button ScriptButton(StudyCast plan,bool second,bool english,bool reader){
            bool blind=!reader&&section==StudySection.ListeningRoom&&hideText;
            int current=plan.Voice(opt,second,english);
            string who=blind?(second?"B":"A"):plan.Role(second);
            string name=StudyCast.Display(english,current);
            string compact=blind&&english&&current<2?(current==0?"女声":"男声"):name;
            var b=U.Btn((blind?who+" ":String.Empty)+compact+" ▾",delegate{
                var ids=StudyCast.Choices(english);
                bool pair=plan.B.Length>0;
                int other=pair?plan.Voice(opt,!second,english):-1;
                var choices=ids.Select(id=>{
                    string tone=english&&id<2?"轻量":StudyCast.CharacterTones[english?id-2:id];
                    return StudyCast.Display(english,id)+"   ·   "+tone+(id==other?"   ·   互换角色":"");
                }).Concat(new[]{"恢复本篇推荐配音"}).ToArray();
                Choose(who+"   ·   只更换本篇"+(english?"英文":"中文")+"配音",choices,Array.IndexOf(ids,current),i=>{
                    if(i<0||i>ids.Length)return;
                    int pick=i==ids.Length?-1:ids[i];
                    if(pick==current)return;
                    if(english && pick>=2&&!ResourceStore.Has("voice-zh-plus")){NeedPacks("voice-zh-plus");return;}
                    bool resume=!reader&&streamPlayer!=null&&!lessonPaused;
                    if(reader||section==StudySection.Dialogues)StopSpeech();else StopLesson();
                    ClearReading();plan.Select(opt,second,english,pick);Save();DrawPage();
                    if(resume)TogglePlayer();
                });
            },"",null,reader?32:31,12.2);
            b.Padding=new System.Windows.Thickness(1,0,1,0);
            b.ToolTip=who+" · "+name+" · 只更换本篇配音";
            System.Windows.Automation.AutomationProperties.SetName(b,(string)b.ToolTip);
            return b;
        }
    }
}
