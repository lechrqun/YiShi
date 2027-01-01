// SPDX-License-Identifier: GPL-3.0-only
// The normal path never contacts a translation service. No persistent tokens.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal static class Bilingual {
        internal static bool Pair(string a,string b){return a=="en"&&b=="zh" || a=="zh"&&b=="en";}
        static readonly Regex Han=new Regex("[\u3400-\u9fff]");
        static readonly Regex Latin=new Regex(@"\b[A-Za-z]{2,}\b");
        static readonly Regex English=new Regex(@"(?i)\b(the|for|with|and|from|into|when|this|that|how|not|about|your|you|we|to|at|in|of|on|is|be|it|can|are|has|have|by|my|was|as|will|only|free|used|use|open|save|new|please|time|limit|change|hours|more|every|next|home|last|all|no|day|today|what|they|them|our|up|their|been|but|after|before|left|name|here|there|why|could|would|too|she|his|or|one|now|other|her|may|over|them|if)\b");
        static readonly Regex Address=new Regex(@"(?i)(?:\S+://\S+|\b[\w.-]+\.(?:com|cn|org|io|net|edu|gov|me)(?:/[^\s]*)?|@\S+)");
        static string Text(List<Row> lines){return Address.Replace(String.Join(" ",lines.Where(r=>!String.IsNullOrEmpty(r.text)).Select(r=>r.text))," ");}
        internal static string Guess(string input,string fallback){
            string s=Address.Replace(input," ");
            int n=Han.Matches(s).Count,m=Latin.Matches(s).Count;
            if(n==0)return m>0||Regex.IsMatch(s,"[a-zA-Z]")?"en":fallback;
            return m>=5 && English.IsMatch(s) && m>=n*2?"en":"zh";
        }
        internal static List<Row> Alternate(LocalEngine engine,Frame f,List<Row> lines,string a,string b,bool precise,CancellationToken token){
            // Clear English sentences or mixed UI pages keep the selected
            // direction. A nearly all-Chinese page can otherwise appear to an
            // English-only recognizer as punctuation or scattered initials.
            var text=Text(lines);
            int cn=Han.Matches(text).Count,words=Latin.Matches(text).Count;
            if(a=="en" && ((words>=5 && English.Matches(text).Count>=2) ||
                Regex.IsMatch(text,@"(?i)\b(?:reset[s]? in|weekly limit|free credits|account settings|new year)\b")))return null;
            if(a=="zh" && cn>=3 && (cn*2>=words||cn>=12))return null;
            token.ThrowIfCancellationRequested();
            List<Row> other;
            try{other=engine.Read(f,b,precise);}
            catch(OperationCanceledException){throw;}catch(Exception){return null;}
            token.ThrowIfCancellationRequested();
            if(other==null||other.Count==0)return null;
            string alt=Text(other);
            int han=Han.Matches(alt).Count,latin=Latin.Matches(alt).Count;
            if(a=="en"){
                if(han<2 || han<latin*2 || (words>=4&&English.IsMatch(text)&&han<words*2))return null;
                return other;
            }
            return latin>=2 && (cn==0 || latin>=cn*3 && English.IsMatch(alt)) ? other:null;
        }
    }
    internal static class WebText {
        internal const string Host="api.mymemory.translated.net";
        // GET parameters can be logged by the service. Restrict to selected
        // public work, reject common identifiers and never send raw pixels.
        static readonly Regex Restricted=new Regex(@"(?ix)
          https?://|www\.|[a-z]:[\\/]|\\\\|@|\b[\w.-]+\.(?:com|cn|org|io|net|edu|gov|me)\b
          |[\r\n\x00-\x1F\x7F\u200B-\u200F\u2028-\u202E\u2066-\u2069<>]
          |(?:\d[ .-]?){6}|(?:[A-Za-z0-9_/+=-]{28,})
          |验证码|驗證碼|密码|密碼|密钥|密鑰|手机号|手机号碼|电话|電話|住址|账号|帳號|身份证|信用卡|口令|银行卡|私钥|令牌|验证码|助记词
          |\b(?:otp|passcode|password|secret|token|bearer|api[ _-]?key|cvv|pin|iban|two.factor|verification.code|access.code|bank.account|credit.card|phone.number|ssh-rsa)\b
          |(?:sk|ghp|github_pat|xoxb)[_-][A-Za-z0-9]{4,}",RegexOptions.CultureInvariant);
        internal static bool Allowed(string input){
            return !String.IsNullOrWhiteSpace(input) && input.Length<=500 && Encoding.UTF8.GetByteCount(input)<=500 &&
                !Restricted.IsMatch(input) && input.Any(Char.IsLetter);
        }
#if DEV
        internal static bool SimulateOffline,SimulateFailure;
        internal static Func<WebReview,bool> ReviewInFixture;
#endif
        internal static bool Available(){
#if DEV
            if(SimulateOffline)return false;
            if(SimulateFailure)return true;
#endif
            try{return NetworkInterface.GetIsNetworkAvailable();}catch{return false;}
        }
        static string Tag(string code){return code=="zh"?"zh-CN":code=="zt"?"zh-TW":code=="pt"?"pt-PT":code;}
        static string Fetch(string s,string a,string b,CancellationToken ct){
            var url="https://"+Host+"/get?q="+Uri.EscapeDataString(s)+"&langpair="+Uri.EscapeDataString(Tag(a)+"|"+Tag(b));
            if((int)ServicePointManager.SecurityProtocol!=0 && (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12)==0)
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.Method="GET";req.AllowAutoRedirect=false;req.Timeout=3600;req.ReadWriteTimeout=3500;
            req.Credentials=null;req.UserAgent="YiShi/1.0 (manual translation)";req.Accept="application/json";
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(ct.Register(()=>req.Abort()))
            using(var r=(HttpWebResponse)req.GetResponse()){
                if(r.StatusCode!=HttpStatusCode.OK || r.ContentLength>131072 || r.ResponseUri.Host!=Host)return null;
                using(var stream=r.GetResponseStream())using(var buf=new MemoryStream()){
                    var block=new byte[4096];int n;
                    while((n=stream.Read(block,0,block.Length))>0){
                        ct.ThrowIfCancellationRequested();
                        if(n+buf.Length>131072)return null;
                        buf.Write(block,0,n);
                    }
                    return Encoding.UTF8.GetString(buf.ToArray());
                }
            }
        }
        static string Figures(string s){
            return String.Join("|",Regex.Matches(s.Replace(",","").Replace("，",""),@"\d+(?:\.\d+)?%?").Cast<Match>().Select(m=>m.Value));
        }
        internal static string Decode(string json,string s,string b){
            if(String.IsNullOrEmpty(json)||json.Length>131072)return null;
            try{
                var ser=new JavaScriptSerializer{MaxJsonLength=131072,RecursionLimit=14};
                var root=ser.Deserialize<Dictionary<string,object>>(json);
                if(Convert.ToString(root["responseStatus"])!="200" ||
                    root.ContainsKey("quotaFinished") && String.Equals(Convert.ToString(root["quotaFinished"]),"true",StringComparison.OrdinalIgnoreCase))return null;
                var data=root["responseData"] as Dictionary<string,object>;
                string msg=WebUtility.HtmlDecode(data["translatedText"] as string).Trim();
                if(msg.Length>Math.Min(2400,Math.Max(45,s.Length*9)) || String.Equals(s,msg,StringComparison.OrdinalIgnoreCase) ||
                   Restricted.IsMatch(msg) || !msg.Any(Char.IsLetter) || Figures(msg)!=Figures(s) ||
                   Regex.IsMatch(msg,@"(?i)MYMEMORY WARNING|QUERY LENGTH LIMIT|INVALID LANGUAGE|NO QUERY|quota exceeded|[\uFFFD]"))return null;
                if(Language.Chinese(b) && !Regex.IsMatch(msg,@"[\u3400-\u9fff]") ||
                   b=="en" && !Regex.IsMatch(msg,@"[a-zA-Z]{2}"))return null;
                return msg;
            }catch{return null;}
        }
        internal static string Once(string s,string a,string b,CancellationToken ct){
            if(!Allowed(s)||Language.Find(a)==null||Language.Find(b)==null||a==b)return null;
            ct.ThrowIfCancellationRequested();
            try{
                if(!Available())return null;
#if DEV
                if(SimulateFailure)throw new WebException("offline fixture");
#endif
                string raw=Fetch(s,a,b,ct);
                ct.ThrowIfCancellationRequested();
                var value=Decode(raw,s,b);
#if DEV
                if(ReviewInFixture!=null && value==null)Console.WriteLine("Rejected service reply; bytes "+(raw==null?0:raw.Length));
#endif
                return value;
            }catch(Exception ex){
#if DEV
                if(ReviewInFixture!=null)Console.WriteLine("Request failed "+ex.GetType().Name+" "+(ex is WebException?((WebException)ex).Status.ToString():""));
#endif
                GC.KeepAlive(ex);ct.ThrowIfCancellationRequested();return null;}
        }
        internal static string L(string zh,string en){
            return !I18n.Localized || I18n.Code=="zt"?I18n.T(zh):en;
        }
        internal static List<string> Confirm(IEnumerable<string> candidates,string a,string b,CancellationToken ct){
            var items=candidates.Where(Allowed).Distinct(StringComparer.Ordinal).Take(12).ToList();
            if(items.Count==0||ct.IsCancellationRequested)return new List<string>();
            var shell=new WebReview(items,a,b);
#if DEV
            if(ReviewInFixture!=null)return ReviewInFixture(shell)?shell.Selection():new List<string>();
#endif
            using(ct.Register(()=>shell.Dispatcher.BeginInvoke(new Action(delegate{if(shell.IsVisible)shell.Close();})))){
                if(!ct.IsCancellationRequested && shell.ShowDialog()==true && !ct.IsCancellationRequested)return shell.Selection();
            }
            return new List<string>();
        }
    }
    internal sealed class WebReview:Window {
        readonly List<KeyValuePair<CheckBox,string>> rows=new List<KeyValuePair<CheckBox,string>>();
        readonly Button send;
#if DEV
        internal bool FixtureConfirmed;
#endif
        internal List<string> Selection(){return rows.Where(q=>q.Key.IsChecked==true).Select(q=>q.Value).ToList();}
        static SolidColorBrush B(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
        static TextBlock T(string s,double size,string color,bool bold=false){
            return new TextBlock{Text=s,Foreground=B(color),TextWrapping=TextWrapping.Wrap,FontSize=size,
               FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,10)};
        }
        static Button Btn(string title,bool active){
            return new Button{Content=title,Padding=new Thickness(15,6,15,6),Margin=new Thickness(6,0,0,0),MinHeight=36,BorderThickness=new Thickness(0),
               Background=B(active?"#2467D1":"#E8EFF6"),Foreground=active?Brushes.White:B("#1B3550"),FontSize=14};
        }
        void Update(){if(send!=null)send.IsEnabled=rows.Any(x=>x.Key.IsChecked==true);}
        internal WebReview(List<string> items,string a,string b){
            Title=WebText.L("一式 · 本次联网翻译","YiShi · Translate online once");
            Width=Math.Min(580,SystemParameters.WorkArea.Width-20);Height=Math.Min(532,SystemParameters.WorkArea.Height-30);
            MinWidth=Math.Min(400,Width);MinHeight=Math.Min(365,Height);
            Background=Brushes.White;Topmost=true;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
            var outer=new DockPanel{Margin=new Thickness(23,19,23,18)};Content=outer;
            var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);outer.Children.Add(top);
            top.Children.Add(T(WebText.L("只发送这次勾选的文字","Send only the text you select")+"   ·   "+YiShi.Language.Label(a)+" → "+YiShi.Language.Label(b),18,"#142A43",true));
            top.Children.Add(T(WebText.L("MyMemory 会收到所选文字、语种和网络地址，服务方可能记录请求。请仅选公开内容。不会发送截图、音频或后续画面。","MyMemory receives the chosen text, languages and IP address and may log requests. Select public text only. No images, audio or later screens are sent."),13,"#445972"));
            var foot=new StackPanel();DockPanel.SetDock(foot,Dock.Bottom);outer.Children.Add(foot);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var back=Btn(WebText.L("只用本机","Use local"),false);back.IsCancel=true;
            back.Click+=delegate{DialogResult=false;};
            send=Btn(WebText.L("确认联网翻译","Translate once"),true);
            send.Click+=delegate{
#if DEV
                if(WebText.ReviewInFixture!=null){FixtureConfirmed=Selection().Count>0;return;}
#endif
                if(Selection().Count>0)DialogResult=true;
            };
            bar.Children.Add(back);bar.Children.Add(send);
            foot.Children.Add(T(WebText.L("每次最多列出 12 段，每段限 500 字节。超限、断网或无法显示时保留本机译文。","Up to 12 paragraphs, 500 bytes each. Local translations remain if offline, over the limit or too long to display."),12.5,"#485F76"));
            foot.Children.Add(bar);
            var list=new StackPanel();var scroll=new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
               VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,4,0,12),Background=B("#F5F8FC"),Padding=new Thickness(12)};
            outer.Children.Add(scroll);
            if(items.Count>1){
                var all=new CheckBox{Content=WebText.L("全选下列文字","Select all shown"),Margin=new Thickness(0,0,0,13),FontWeight=FontWeights.SemiBold};
                all.Click+=delegate{foreach(var row in rows)row.Key.IsChecked=all.IsChecked==true;Update();};list.Children.Add(all);
            }
            foreach(var s in items){
                var row=new CheckBox{Content=T(s,14,"#142D47"),IsChecked=items.Count==1,HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,0,0,3)};
                System.Windows.Automation.AutomationProperties.SetName(row,s);
                rows.Add(new KeyValuePair<CheckBox,string>(row,s));row.Click+=delegate{Update();};list.Children.Add(row);
            }
            Update();
        }
    }
    internal sealed partial class Controller {
        string singleSource;
        internal static int ApplyAnswers(Result page,Dictionary<string,string> answers,EditMap guard){
            int total=0;
            var groups=page.Labels.Where(l=>l.Passage!=null).GroupBy(l=>l.Passage).ToList();
            foreach(var group in groups){
                string answer;
                if(!answers.TryGetValue(group.Key.heard,out answer)||!ScreenWords.CanPaint(group.Key.heard,answer,page.Target))continue;
                var labels=group.OrderBy(l=>l.Rect.Y).ToList();
                if(labels.Any(l=>guard.Blocks(page.Area,l.Rect)))continue;
                var pieces=LineBreaks.Flow(answer,labels.Select(l=>l.Rect.Width).ToArray(),Language.Chinese(page.Target)?labels.Max(l=>l.Fit.Em)*.92:0);
                bool ok=true;
                for(int i=0;i<labels.Count;i++){
                    var fit=labels[i].Fit;var box=labels[i].Rect;
                    double room=fit.Align==1?box.Width:fit.Align==2?fit.Anchor-box.Left:box.Right-fit.Anchor;
                    if(!LineBreaks.Legible(pieces[i],room,fit.Em,page.Target)){ok=false;break;}
                }
                if(!ok)continue;
                var line=new SpokenLine{heard=group.Key.heard,translated=answer,Side=2};
                for(int i=0;i<labels.Count;i++){
                    int at=page.Labels.IndexOf(labels[i]);
                    page.Labels[at]=labels[i].WithText(pieces[i],line);
                }
                total++;
            }
            return total;
        }
        internal static List<string> Reviewable(Result page,EditMap guard){
            return page.Labels.Where(l=>l.Passage!=null).OrderBy(l=>l.Rect.Top).ThenBy(l=>l.Rect.Left)
                .GroupBy(l=>l.Passage).Where(g=>!g.Any(x=>guard.Blocks(page.Area,x.Rect)))
                .Select(g=>g.Key.heard).Where(WebText.Allowed).Distinct(StringComparer.Ordinal).Take(12).ToList();
        }
        async void ReviewWebPage(Result page,int id,CancellationToken token){
            if(token.IsCancellationRequested||!CurrentPage(id)||Last!=page)return;
            string a=page.Target==Opt.Source?Opt.Target:Opt.Source,b=page.Target;
            string status=WebText.L("已保留本机译文","Local translation kept");
            try{
                var choices=Reviewable(page,Guard.Current);
                singleSource=WebText.L("本机翻译","Local");Sync();
                if(!WebText.Available()){status=WebText.L("当前离线，使用本机译文","Offline · local translation");return;}
                if(choices.Count==0){status=WebText.L("没有适合联网的短段落，已保留本机译文","No eligible paragraphs. Local translation kept.");return;}
                var subset=WebText.Confirm(choices,a,b,token);
                if(token.IsCancellationRequested||!CurrentPage(id)||Last!=page||subset.Count==0)return;
                var safe=Reviewable(page,Guard.Current);subset.RemoveAll(s=>!safe.Contains(s));
                if(subset.Count==0)return;
                singleSource=WebText.L("联网翻译中","Online…");Sync();Hint.Tell(Wand,singleSource,2200);
                var answers=new Dictionary<string,string>(StringComparer.Ordinal);
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
                    timeout.CancelAfter(8500);
                    var gate=new SemaphoreSlim(3);
                    try{
                        var tasks=subset.Select(async value=>{
                            await gate.WaitAsync(timeout.Token).ConfigureAwait(false);
                            try{return await Task.Run(()=>WebText.Once(value,a,b,timeout.Token),timeout.Token).ConfigureAwait(false);}
                            catch(OperationCanceledException){return null;}
                            finally{gate.Release();}
                        }).ToArray();
                        try{await Task.WhenAll(tasks);}catch(OperationCanceledException){}
                        for(int i=0;i<tasks.Length;i++)
                            if(tasks[i].Status==TaskStatus.RanToCompletion&&tasks[i].Result!=null)answers[subset[i]]=tasks[i].Result;
                    }finally{gate.Dispose();}
                }
                if(token.IsCancellationRequested||!CurrentPage(id)||Last!=page)return;
                var revised=new Result{Area=page.Area,Target=b,Recognition=page.Recognition,Translation=page.Translation,
                   N=page.N,Pending=0,Obstacles=page.Obstacles,Labels=new List<Label>(page.Labels)};
                int count=ApplyAnswers(revised,answers,Guard.Current);
                if(count>0){
                    Last=revised;Layer.Update(revised,Opt.Dark);SavePassages(revised);RaiseControls();
                    singleSource=WebText.L("联网","Online")+" "+count;
                    status=WebText.L("已用 MyMemory 翻译 ","MyMemory · ")+count+WebText.L(" 段，其余保留本机结果"," paragraphs. Others kept locally.");
                }else{
                    singleSource=WebText.L("本机翻译","Local");
                    status=WebText.L("未获得可显示的联网译文，已保留本机结果","Online translation unavailable. Local result kept.");
                }
            }catch(OperationCanceledException){}catch{singleSource=WebText.L("本机翻译","Local");}
            finally{
                if(!token.IsCancellationRequested&&id==revision&&On&&!closed){Hint.Tell(Wand,status,3100);Sync();}
            }
        }
    }
}
