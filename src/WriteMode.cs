// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace YiShi {
    // One transient edit session. The window handle, draft, original text and
    // translated text never go into Options, a log, or the clipboard.
    internal sealed class DraftSession {
        public const int MaxLength=360;
        public const string Paused="已暂停 · 切回聊天窗口继续";
        readonly IChatWindow target;
        readonly string source;
        readonly int delay;
        readonly Func<string,string> translate;
        readonly Func<bool> cancelled;
        string field="",sample=null,original=null,output=null,protectedText=null,retainedStatus=null;
        long since;
        public string Status="等待聊天输入框";
        public string Notice;
        bool atBoundField;
        public bool CanUndo {get{return atBoundField && original!=null && output!=null && output==sample;}}
        public DraftSession(IChatWindow window,string from,int wait,Func<string,string> translator,Func<bool> stop){
            target=window;source=from;delay=wait;translate=translator;cancelled=stop;
        }
        static readonly Regex Ignore=new Regex(@"(?:https?://|www\.|\w+://|[\w.+-]+@[\w.-]+\.[a-zA-Z]{2,}|[A-Za-z]:[\\/]|\\\\[^\\\s]+\\|(?<!\d)\d{6,}(?!\d)|验证码|驗證碼|密码|密碼|口令|密钥|密鑰|动态码|動態碼|安全码|安全碼|私钥|助记词|password|passcode|secret|token\s*[:=]|api[_ -]?key\s*[:=]|(?:\b(?:otp|pin|cvc|cvv|2fa|verification\s*code|security\s*code|one.time\s*(?:code|password))\b)|(?:\d[ \-]?){13,19}|(?:^|\D)\d{3}[- ]\d{3}(?:$|\D)|[\x7f\u2028\u2029\u202a-\u202e\u2066-\u2069]|(?m:^\s*[!/#@])|[\x00-\x08\x0B\x0C\x0E-\x1F])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static bool Protected(string s){
            return !String.IsNullOrEmpty(s) && s.Length<=MaxLength && Ignore.IsMatch(s);
        }
        static bool HasSource(string s,string a){
            if(String.IsNullOrWhiteSpace(s) || s.Length>MaxLength || Protected(s))return false;
            if(Language.Chinese(a))return Regex.IsMatch(s,@"[\u3400-\u9fff]") && !Regex.IsMatch(s,@"[\u3040-\u30ff]");
            if(a=="ko")return Regex.IsMatch(s,@"[\uac00-\ud7af]");
            if(a=="ja")return Regex.IsMatch(s,@"[\u3040-\u30ff\u3400-\u9fff]");
            if(a=="uk" || a=="ru")return Regex.IsMatch(s,@"[\u0400-\u04ff]");
            return Regex.IsMatch(s,@"[a-zA-ZÀ-ž]{2,}") && !Regex.IsMatch(s,@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]");
        }
        static bool UnsafeOutput(string original,string output){
            // Automatic replacements must still be safe, readable and undoable.
            // Do not turn a normal draft into a command, or silently drop a line.
            if(Regex.IsMatch(output,@"[\x00-\x08\x0b\x0c\x0e-\x1f\u007f\u2028\u2029\u202a-\u202e\u2066-\u2069]|(?m:^\s*[!/#@])"))return true;
            return Regex.Matches(output,"\\r\\n|\\r|\\n").Count!=Regex.Matches(original,"\\r\\n|\\r|\\n").Count;
        }
        bool Apply(DraftField first,string replacement){
            if(cancelled() || !target.Foreground)return false;
            string problem;var now=target.Read(field,out problem);
            return now!=null && now.Id==first.Id && now.Value==first.Value &&
                !cancelled() && target.Foreground && now.Replace(replacement);
        }
        void Forget(){original=output=protectedText=null;}
        public void Step(long time,bool undo){
            Notice=null;atBoundField=false;
            if(cancelled())return;
            if(!target.Foreground){since=time;Status=Paused;return;}
            string issue;DraftField current=target.Read(field,out issue);
            if(current==null){Status=issue;since=time;return;}
            if(field=="")field=current.Id;
            if(current.Id!=field){Status="请回到已绑定的输入框";since=time;return;}
            atBoundField=true;
            string text=current.Value;
            if(String.IsNullOrWhiteSpace(text)){
                sample=text;since=time;Forget();Status="等待输入";return;
            }
            if(undo){
                if(output==text && original!=null && Apply(current,original)){
                    sample=protectedText=original;original=output=retainedStatus=null;
                    Status=Notice="已还原原文，继续编辑后再翻译";
                }else{atBoundField=false;Status=Notice="消息已变化，保留当前文字";}
                return;
            }
            if(text==output){
                sample=text;Status="已翻译 · 等你发送";return;
            }
            if(text==protectedText){Status=retainedStatus??"保留原文";return;}
            if(text!=sample){
                sample=text;since=time;protectedText=retainedStatus=null;
                if(output!=null && !text.StartsWith(output,StringComparison.Ordinal))Forget();
                if(Protected(text)){protectedText=text;Status=retainedStatus="含敏感信息、链接或指令，保留原文";return;}
                Status=HasSource(text,source)?"等待停笔":"等待"+Language.Label(source);
                return;
            }
            if(time-since<delay || !HasSource(text,source))return;
            string raw=text;
            if(output!=null && text.StartsWith(output,StringComparison.Ordinal)){
                string suffix=text.Substring(output.Length);
                if(!HasSource(suffix,source))return;
                raw=original+suffix;
            }
            if(raw.Length>MaxLength || Regex.Matches(raw,"\n").Count>4){protectedText=text;Status=retainedStatus="仅支持短消息";return;}
            // A failed or inconclusive result is not retried on an unchanged
            // draft. That prevents a busy loop and avoids recursive translation.
            protectedText=text;
            string translated=translate(raw);
            if(cancelled())return;
            if(!target.Foreground){protectedText=null;since=time;Status=Paused;return;}
            if(String.IsNullOrWhiteSpace(translated) || translated==text || translated==raw || UnsafeOutput(raw,translated)){
                Status=retainedStatus="未找到可靠译文，已保留原文";return;
            }
            // The undo reader must be able to recognise the full replacement.
            if(translated.Length>MaxLength){
                Status=retainedStatus="译文较长，请用兼容译写";Notice=Status;return;
            }
            if(!Apply(current,translated)){
                Status=retainedStatus="无法替换，可使用兼容译写";return;
            }
            original=raw;sample=output=translated;protectedText=null;
            Status="已翻译 · 等你发送";Notice="已替换译文，发送前请核对";
        }
    }

    internal sealed class WriteMode:IDisposable {
        public Action<string> Changed;
        public string Status {get;private set;}
        public bool Active {get{return run!=null;}}
        public bool CanUndo {get;private set;}
        public bool Paused {get{return Active && !run.Window.Foreground;}}
        readonly Action<Action> dispatch;
        RunState run;

        sealed class RunState:IDisposable {
            public readonly IChatWindow Window;
            public readonly LocalEngine Engine=new LocalEngine{ReclaimIdle=true};
            public readonly string From,To;
            public readonly int Delay;
            public volatile bool Closed;
            public int Undo;
            public readonly AutoResetEvent Signal=new AutoResetEvent(false);
            public RunState(IChatWindow window,Options opts){
                Window=window;From=opts.WriteFrom;To=opts.WriteTo;Delay=opts.WriteDelay;
            }
            public string Translate(string draft){
                if(Closed || !Window.Foreground)return null;
                return Engine.Draft(draft,From,To);
            }
            public void Dispose(){
                Closed=true;
                try{Signal.Set();}catch(ObjectDisposedException){}
                Engine.Dispose();
            }
        }
        public WriteMode(Action<Action> send){dispatch=send;Status="未开启";}
        public bool Start(Options options){
            var window=new ChatWindow(Win.GetForegroundWindow());
            if(!window.Alive || !window.Foreground)return false;
            Start(window,options);return true;
        }
        internal void Start(IChatWindow target,Options options){
            Stop();
            run=new RunState(target,options);var current=run;
            Status="等待聊天输入框";
            var worker=new Thread(new ThreadStart(delegate{Watch(current);}));
            worker.IsBackground=true;worker.Name="YiShi input translation";
            worker.SetApartmentState(ApartmentState.MTA);worker.Start();
        }
        public void Restart(Options options){
            if(run!=null)Start(run.Window,options);
        }
        void Watch(RunState item){
            var clock=Stopwatch.StartNew();
            var draft=new DraftSession(item.Window,item.From,item.Delay,item.Translate,()=>item.Closed);
            string last=null;bool previous=false,hinted=false;int attempts=0;
            try{
                while(!item.Closed && item.Window.Alive){
                    if(item.Window.Foreground && (Win.Down(1) || Win.Down(17) || Win.Down(18) || Win.Down(91) || Win.Down(92) || Win.Down(229))){
                        item.Signal.WaitOne(75);continue;
                    }
                    bool undo=Interlocked.Exchange(ref item.Undo,0)!=0;
                    try{
                        draft.Step(clock.ElapsedMilliseconds,undo);
                        attempts=0;
                    }catch(Exception){
                        if(item.Closed)return;
                        draft.Status="暂时无法替换，已保留当前文字";
                        if(++attempts>=4)break;
                    }
                    string current=draft.Status,notice=draft.Notice;
                    bool ready=attempts==0 && draft.CanUndo && item.Window.Foreground;
                    if((current=="此输入框不支持直接替换" || current=="无法替换，可使用兼容译写") && current!=last && !hinted && item.Window.Foreground){
                        notice="可在输入翻译菜单使用「兼容译写」";hinted=true;
                    }
                    if(current!=last || ready!=previous || notice!=null){
                        last=current;previous=ready;
                        dispatch(delegate{
                            if(run!=item)return;Status=current;CanUndo=ready;
                            if(Changed!=null)Changed(notice);
                        });
                    }
                    if(item.Closed)break;
                    item.Signal.WaitOne(item.Window.Foreground?165:380);
                }
            }finally{
                item.Signal.Dispose();item.Engine.Dispose();
                dispatch(delegate{
                    if(run!=item)return;
                    run=null;Status="已关闭";CanUndo=false;
                    if(Changed!=null)Changed("输入翻译已停止");
                });
            }
        }
        public void Undo(){
            if(run==null || !run.Window.Foreground)return;
            Interlocked.Exchange(ref run.Undo,1);
            try{run.Signal.Set();}catch(ObjectDisposedException){}
        }
        public void Stop(){
            var old=run;run=null;Status="未开启";CanUndo=false;
            if(old!=null)old.Dispose();
        }
        public void Dispose(){Stop();}
    }
}
