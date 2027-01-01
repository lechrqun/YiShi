// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace YiShi {
    // The app-only trial uses the bilingual examples and labels already shipped
    // with the reader. No Python or network session is created for this tier.
    internal static class StarterText {
        static readonly Dictionary<string,string> zh=new Dictionary<string,string>();
        static readonly Dictionary<string,string> en=new Dictionary<string,string>();
        static readonly string[,] samples={
            {"Could I switch to an earlier train?","我能改乘早一点的车吗？"},
            {"Is there a fee for changing my ticket?","改签需要收费吗？"},
            {"Could you speak a little more slowly?","可以说慢一点吗？"},
            {"Can you hear me?","你能听见我说话吗？"},
            {"I will see you tomorrow.","明天见。"},
            {"Please send me the address.","请把地址发给我。"},
            {"Have a nice day!","祝你今天过得愉快！"},
            {"I would like a cup of coffee.","我想要一杯咖啡。"},
            {"Where is the nearest subway station?","最近的地铁站在哪里？"},
            {"What time does the meeting start?","会议几点开始？"},
            {"Thank you for your help.","谢谢你的帮助。"}
        };
        static string Key(string text){
            return Regex.Replace(text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace('’','\''),@"\s+"," ").Trim().TrimEnd('.','。','!','?','…',' ');
        }
        static void Add(string a,string b){
            if(String.IsNullOrWhiteSpace(a)||String.IsNullOrWhiteSpace(b))return;
            a=a.Trim();b=b.Trim();
            string key=Key(a),rev=Key(b);
            if(key==""||rev=="")return;
            if(!en.ContainsKey(key))en[key]=b;
            if(!zh.ContainsKey(rev))zh[rev]=a;
        }
        static StarterText(){
            for(int i=0;i<Count;i++)Add(samples[i,0],samples[i,1]);
            foreach(string row in new[]{"Hello|你好","Hi|嗨","Hello, world!|你好，世界！","Good morning!|早上好！","Good afternoon!|下午好！",
                "Good evening!|晚上好！","Good night!|晚安！","Thanks!|谢谢！","Thank you!|谢谢你！","You're welcome.|不客气。",
                "See you tomorrow.|明天见。","Goodbye!|再见！","How are you?|你好吗？","I'm fine.|我很好。","I'm sorry.|对不起。",
                "Nice to meet you.|很高兴认识你。","What's your name?|你叫什么名字？","I love you.|我爱你。","I like you.|我喜欢你。",
                "Can you help me?|你能帮我吗？","How much is it?|多少钱？","What time is it?|现在几点了？","I don't understand.|我没听懂。",
                "No problem.|没问题。","Yes.|是的。","No.|不是。","Please wait a moment.|请稍等。","Can I change my ticket?|我可以改签吗？",
                "Does it cost extra to change my ticket?|改签要另外收费吗？","I'm learning English.|我在学英语。","This is a test.|这是一个测试。",
                "Translate|翻译","Translation|翻译","English|英语","Chinese|中文","Welcome!|欢迎！","Welcome to China!|欢迎来到中国！",
                "I want to go home.|我想回家。","Have you eaten?|你吃饭了吗？","What are you doing?|你在干什么？",
                "The weather is nice today.|今天天气很好。","I like this app.|我喜欢这个软件。","Can you say that again?|可以再说一遍吗？"}){
                var pair=row.Split('|');Add(pair[0],pair[1]);
            }
            foreach(string pair in new[]{"the train station|火车站","the subway station|地铁站","the hotel|酒店","the airport|机场",
                "the restroom|洗手间","the bus stop|公交车站","the ticket office|售票处","the exit|出口","the museum|博物馆","the restaurant|餐厅"}){
                var p=pair.Split('|');Add(p[0],p[1]);Add(p[0].Substring(4),p[1]);
                Add("Where is "+p[0]+"?",p[1]+"在哪里？");Add("How do I get to "+p[0]+"?",p[1]+"怎么走？");
                Add("I'd like to go to "+p[0]+".","我想去"+p[1]+"。");
            }
            foreach(string pair in new[]{"coffee|咖啡","tea|茶","milk|牛奶","water|水","juice|果汁","green tea|绿茶","black tea|红茶"}){
                var p=pair.Split('|');Add(p[0],p[1]);
                Add("I like "+p[0]+".","我喜欢"+p[1]+"。");Add("I'd like a cup of "+p[0]+".","我想要一杯"+p[1]+"。");
                Add("A cup of "+p[0]+", please.","请给我一杯"+p[1]+"。");
            }
            foreach(string file in new[]{"lessons.tsv","phrases.tsv","glossary.tsv"}){
                try{
                    foreach(string row in File.ReadLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file),Encoding.UTF8)){
                        if(row==""||row.StartsWith("#"))continue;var t=row.Split('\t');
                        if(file=="lessons.tsv" && t.Length>=4)Add(t[2],t[3]);
                        else if(file=="phrases.tsv" && t.Length>=5){Add(t[3],t[4]);foreach(string w in t[0].Split('|'))Add(w,t[1]);}
                        else if(file=="glossary.tsv" && t.Length==2)Add(t[0],t[1]);
                    }
                }catch(IOException){}
            }
        }
        internal static int Count{get{return samples.GetLength(0);}}
        internal static int Entries{get{return en.Count;}}
        internal static string Sample(int index,bool chinese){return samples[index%Count,chinese?1:0];}
        internal static string Lookup(string text,bool chinese){
            string result;var words=chinese?zh:en;
            if(words.TryGetValue(Key(text),out result))return result;
            var lines=new List<string>();
            foreach(var line in Regex.Split(text,@"(?<=[!?.。！？])\s*|[\r\n]+")){
                if(String.IsNullOrWhiteSpace(line))continue;
                if(!words.TryGetValue(Key(line),out result))return null;
                lines.Add(result);
            }
            return lines.Count==0?null:String.Join(chinese?" ":"",lines);
        }
    }

    internal static class DesktopVoice {
        internal static async Task<T> WinTask<T>(Windows.Foundation.IAsyncOperation<T> req,CancellationToken token){
            var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            req.Completed=delegate(Windows.Foundation.IAsyncOperation<T> op,Windows.Foundation.AsyncStatus status){
                try{done.TrySetResult(op.GetResults());}catch(Exception e){done.TrySetException(e);}
            };
            using(token.Register(delegate{try{req.Cancel();}catch{}done.TrySetCanceled();})){
                if(await Task.WhenAny(done.Task,Task.Delay(15000)).ConfigureAwait(false)!=done.Task){req.Cancel();throw new TimeoutException();}
                return await done.Task.ConfigureAwait(false);
            }
        }
        internal static async Task<Wave> Read(string text,string lang,int speaker,double rate,CancellationToken stop){
            string tag=Language.Chinese(lang)?"zh":lang;
            var voice=SpeechSynthesizer.AllVoices.Where(v=>v.Language.StartsWith(tag+"-",StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(v=>(v.Gender==VoiceGender.Female)==(speaker%2==0))
                .ThenByDescending(v=>v.Language==(tag=="zh"?"zh-CN":"en-US")).FirstOrDefault();
            if(voice==null)throw new NotSupportedException("本机没有此语言的系统声音");
            using(var synth=new SpeechSynthesizer()){
                synth.Voice=voice;
                try{synth.Options.SpeakingRate=rate;}catch{}
                using(var stream=await WinTask(synth.SynthesizeTextToStreamAsync(text),stop).ConfigureAwait(false)){
                    if(stream.Size>33554432)throw new InvalidDataException();
                    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
                        uint n=(uint)stream.Size;
                        if(await WinTask(reader.LoadAsync(n),stop).ConfigureAwait(false)!=n)throw new InvalidDataException();
                        byte[] bytes=new byte[n];reader.ReadBytes(bytes);return Parse(bytes);
                    }
                }
            }
        }
        static Wave Parse(byte[] data){
            int rate=0;
            for(int i=12;i+8<=data.Length;){
                string name=Encoding.ASCII.GetString(data,i,4);int n=BitConverter.ToInt32(data,i+4);i+=8;
                if(n<0||n>data.Length-i)break;
                if(name=="fmt "&&n>=16){
                    if(BitConverter.ToInt16(data,i)!=1||BitConverter.ToInt16(data,i+2)!=1||BitConverter.ToInt16(data,i+14)!=16)break;
                    rate=BitConverter.ToInt32(data,i+4);
                }else if(name=="data"&&n>0&&rate>0){
                    var sound=new byte[n];System.Buffer.BlockCopy(data,i,sound,0,n);return new Wave(sound,rate);
                }
                i+=n+(n&1);
            }
            throw new InvalidDataException("系统语音格式不可用");
        }
    }
}
