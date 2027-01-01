// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Net;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        StudyCoach coach;
        CancellationTokenSource pendingTurn;
        string coachText="",coachPrompt="",coachLast="",coachNotice="";
        int coachTopic,coachLimit=3;
        bool readCoachReplies;
        string[] Topics {get{return new[]{"日常聊天","校园生活","出门旅行","模拟面试",A=="en"?"雅思口语":"我的家乡",A=="en"?"托福口语":"学习习惯"};}}
        void StopCoach(){
            if(pendingTurn!=null){pendingTurn.Cancel();pendingTurn=null;}
            if(coach!=null){coach.Dispose();coach=null;}
            readCoachReplies=false;
            coachText=coachPrompt=coachLast=coachNotice="";
            if(section==StudySection.Coach)section=StudySection.Reader;
        }
        FrameworkElement CoachSetup(){
            var title=PracticePair(true);
            var budget=U.Line("默认关闭   ·   每天最多 "+StudyCoach.DailyLimit+" 次",12,U.Mauve,true);
            var head=U.Row(new UIElement[]{title,null,budget},0,12,-1);
            var address=StudyInput("http://127.0.0.1:11434/v1/chat/completions",320);
            var model=StudyInput("",96);
            var key=new PasswordBox{Height=34,MaxLength=512,Padding=new Thickness(8,4,8,4),BorderThickness=new Thickness(1),
                BorderBrush=Ink.B(U.BorderInk),VerticalContentAlignment=VerticalAlignment.Center,FontFamily=Ink.Cn,
                Background=Ink.B(U.Input),Foreground=Ink.B(U.Main),CaretBrush=Ink.B(U.Main),FontSize=14};
            var help=U.T("填写可信的 Chat Completions 兼容接口与模型名。示例地址指向本机服务，云端请填 HTTPS 全址。AI 会员不一定包含 API 额度。",12.5,U.Soft);
            help.LineHeight=19;
            var error=U.T("",12.3,U.Warn);
            var limit=U.Btn("本次 "+coachLimit+" 轮",null,"",null,34,12.7);
            limit.Click+=delegate{
                coachLimit=coachLimit==1?3:coachLimit==3?6:1;
                limit.Content="本次 "+coachLimit+" 轮";
            };
            limit.ToolTip=I18n.T("点击在 1、3、6 轮间切换");
            var start=U.Btn("启用本次练习",delegate{
                try{
                    using(var password=key.SecurePassword){
                        coach=new StudyCoach(address.Text.Trim(),model.Text.Trim(),password,coachLimit);
                    }
                    key.Clear();coachPrompt=StudyPhrases.Prompt(A,coachTopic);
                    DrawPage();Notice("尚未发送 · 说完或输入后，核对文字再发送");
                }catch{
                    if(coach!=null){coach.Dispose();coach=null;}
                    error.Text="请检查完整接口地址、模型名和密钥。地址须以 /chat/completions 结尾，外部服务须用 HTTPS 和密钥。";
                }
            },"primary",null,36);
            var offline=U.Btn("离线情景对话",delegate{ChangeStudy(StudySection.Dialogues);},"ghost",null,36,12.7);
            var controls=U.Row(new UIElement[]{offline,null,limit,null,start},117,6,95,7,0);
            var privacy=U.T("识别与朗读留在本机。每次确认只发你的练习文字、上一句提问和固定提示，回复上限 64 tokens。服务商可能计费，失败也占次数。切页或停用会清除密钥。",12.4,U.Soft);
            privacy.LineHeight=19;
            return U.Stack(head,U.Gap(6),help,U.Gap(10),
                U.B(U.Stack(U.Line("接口地址",12.6,U.Main,true),U.Gap(5),address,U.Gap(9),
                    U.Row(new UIElement[]{U.Line("模型名",12.5,U.Main,true),model},68,0),U.Gap(8),
                    U.Row(new UIElement[]{U.Line("API 密钥",12.5,U.Main,true),key},68,0),U.Gap(7),
                    U.T("本机服务可留空密钥。请使用服务商提供的模型名和 API 密钥。",12.1,U.Soft)),U.Card,12,11,U.BorderInk),
                U.Gap(8),privacy,U.Gap(6),error,U.Gap(6),controls);
        }
        FrameworkElement CoachPage(){
            if(coach==null)return CoachSetup();
            bool sending=pendingTurn!=null;
            bool busy=working || Recording || sending;
            int left=coach.Remaining;
            var label=U.Line(YiShi.Language.Label(A)+"  ·  已发 "+coach.Sent+" 轮  ·  "+(left<0?"无法读取额度":"还可发送 "+left+" 轮"),13.3,U.Mauve,true);
            var close=U.Btn(sending?"停止并清除":"停用并清除",delegate{
                StopSpeech();EndPractice(false);checkTicket++;working=false;EraseRecording();StopCoach();
                section=StudySection.Coach;DrawPage();Notice("已停用陪练，清除了本次密钥与练习文字");
            },"ghost",null,30,12.6);
            var host=U.Line(coach.Endpoint.Authority+"    ·    "+coach.Model,12,U.Soft);host.ToolTip=coach.Endpoint.AbsoluteUri;
            var topic=U.Select(Topics[coachTopic],delegate{
                Choose("切换话题将清空当前输入，已用次数不变",Topics,coachTopic,delegate(int n){
                    StopSpeech();coachTopic=n;coachPrompt=StudyPhrases.Prompt(A,n);coachLast=coachText=coachNotice="";DrawPage();
                });
            });topic.Height=32;topic.IsEnabled=!busy;
            var play=U.Btn("听示范",delegate{Say(coachPrompt,A);},"","play",32,12.6);play.IsEnabled=!busy;
            var automatic=U.Btn(readCoachReplies?"自动朗读 ✓":"自动朗读回复",delegate{
                if(!readCoachReplies && !RequireSpeech(A))return;
                if(!readCoachReplies && Wave.Extra(A) && opt.VoiceAgreement!=Wave.Policy){ModelTerms(A,null);return;}
                readCoachReplies=!readCoachReplies;
                if(!readCoachReplies)StopSpeech();
                DrawPage();Notice(readCoachReplies?"收到回复后自动在当前朗读设备播放":"已关闭自动朗读");
            },readCoachReplies?"active":"",null,32,12.3);
            automatic.IsEnabled=!busy;
            var prompt=U.T(coachPrompt,15,U.Main,true);prompt.LineHeight=22;
            var setup=U.Stack(U.Row(new UIElement[]{label,close},0,95),host,U.Gap(9),
                U.Row(new UIElement[]{topic,null,play,null,automatic},0,7,94,7,106),U.Gap(8));
            var prior=U.Line("你    "+coachLast,12.1,U.Soft);prior.ToolTip=coachLast;
            if(coachLast!=""){setup.Children.Add(prior);setup.Children.Add(U.Gap(4));}
            setup.Children.Add(U.B(U.Stack(U.Line(coachLast==""?"开场白  ·  本地示例":"AI 回复",12,U.Accent,true),U.Gap(4),prompt),U.Card,11,11));
            var text=StudyInput(coachText,StudyCoach.TextLimit,65);text.IsEnabled=!busy;
            var count=U.Line(coachText.Length+" / "+StudyCoach.TextLimit,12,U.Soft);
            text.TextChanged+=delegate{coachText=text.Text;count.Text=coachText.Length+" / "+StudyCoach.TextLimit;};
            var record=U.Btn(Recording?"结束录音":"说"+YiShi.Language.Label(A),delegate{if(Recording)EndPractice(true);else BeginPractice();},
                Recording?"alert":"",Recording?"stop":"mic",35,13);
            record.IsEnabled=!sending && !working;
            var send=U.Btn(sending?"等待回复…":"确认发送本轮",SubmitCoach,"primary",null,35);
            send.IsEnabled=!busy && left>0;
            recordingStatus=U.T(Recording?"正在本地录音…":working?"正在本机识别…":left==0?"本次额度已用完，仍可回听。":
                left<0?"无法读取本地额度，暂停发送。":coachNotice!=""?coachNotice:"每次只发这一轮对话，录音结束后可修改文字。",12.2,U.Soft);
            var ports=U.Stack(Port("练习麦克风",1),U.Gap(5),SpeakOptions());ports.IsEnabled=!busy;
            return U.Stack(setup,U.Gap(8),U.Row(new UIElement[]{U.Line("你的回答    ·    可说或输入",12.6,U.Soft),count},0,-1),
                U.Gap(4),text,U.Gap(7),U.Row(new UIElement[]{record,null,send},0,8,0),U.Gap(6),recordingStatus,U.Gap(8),ports);
        }
        void CoachTranscript(string heard){
            if(coach==null || section!=StudySection.Coach)return;
            string speech=(heard??"").Trim();
            if(speech.Length==0)coachNotice="没有听清，原有输入已保留。";
            else{
                coachText=speech.Substring(0,Math.Min(speech.Length,StudyCoach.TextLimit));
                coachNotice=speech.Length>StudyCoach.TextLimit?"录音较长，已取前 120 个字符。请检查后再发送。":"录音已在本机转成文字，检查无误后再发送。";
            }
            DrawPage();Notice("没有发送录音或文字");
        }
        async void SubmitCoach(){
            if(closed || tab!=2 || section!=StudySection.Coach || coach==null || pendingTurn!=null || Recording || working)return;
            string text=coachText.Trim();
            if(text.Length==0 || text.Length>StudyCoach.TextLimit){Notice("请先输入或说一句简短的"+YiShi.Language.Label(A),true);return;}
            StopSpeech();
            var session=coach;
            var body=session.Body(coachPrompt,text,A);
            try{
                if(!session.Reserve()){Notice("今天或本次的练习额度已用完",true);return;}
            }catch{Notice("无法记录额度，未发送练习内容",true);return;}
            var request=new CancellationTokenSource();pendingTurn=request;
            request.CancelAfter(19000);
            DrawPage();Notice("只发送这一轮的练习文字，正在等待回复…");
            try{
                string answer;
                using(SecureString key=session.RequestKey()){
                    answer=await Task.Run(delegate{return session.Ask(body,key,request.Token);});
                }
                if(closed || session!=coach || request!=pendingTurn)return;
                coachLast=text;coachPrompt=answer;coachText="";
                coachNotice="回答不会自动发送。可以听示范，再说下一句。";
                Notice("已收到 AI 回复 · 点「听示范」用本地语音播放");
                if(readCoachReplies && Wave.Supports(A))Say(answer,A);
            }catch(Exception error){
                var web=error as WebException;
                var response=web==null?null:web.Response as HttpWebResponse;
                int code=response==null?0:(int)response.StatusCode;
                if(response!=null)response.Dispose();
                if(closed || session!=coach || request!=pendingTurn)return;
                coachNotice=code==401 || code==403?"服务拒绝授权，请停用后检查密钥。":
                    code==429?"服务额度不足或请求过快。没有自动重试。":
                    code==400 || code==404?"请检查模型名和兼容接口是否支持 max_tokens。":
                    "未取得有效回复，请检查服务和模型。没有自动重试。";
                Notice("本次请求已计入额度，输入已保留",true);
            }finally{
                Array.Clear(body,0,body.Length);
                request.Dispose();
                if(request==pendingTurn){pendingTurn=null;if(!closed)DrawPage();}
            }
        }
    }
}
