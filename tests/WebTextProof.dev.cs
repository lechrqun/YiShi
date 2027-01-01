// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Media;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    // No call to the live service. Requests are blocked before the transport.
    internal static class WebTextProof {
        static int passed;
        static void Check(bool x,string label){if(!x)throw new Exception(label);Console.WriteLine("PASS "+label);passed++;}
        static string Json(string s){return "{\"responseStatus\":200,\"responseData\":{\"translatedText\":\""+s+"\"}}";}
        static Label RowOf(string input,string output,int y){
            var box=new Box(0,y,306,19);
            var row=new Row(box,input){Fit=new LineFit{Slot=box,Ink=box,Em=16,Color=Colors.Black,Paper=Colors.White}};
            return new Label(row,output){Passage=new SpokenLine{heard=input,translated=output,Side=2}};
        }
        [STAThread] public static int Main(string[] args){
            if(!File.Exists("isolated.flag")||!File.Exists("preview.tag")||!Locations.Same(Environment.CurrentDirectory,AppDomain.CurrentDomain.BaseDirectory))return 2;
            string good="The train leaves in ten minutes.";
            Check(WebText.Allowed(good),"single public sentence");
            Check(WebText.Allowed(new string('中',166))&&!WebText.Allowed(new string('中',167)),"UTF-8 byte cap");
            foreach(var s in new[]{"password 123","验证码 567","one@example.org","https://example.org","Pin 21","a\nb","tel 12345678","two\u202e lines","api-key here","very long "+new string('q',510)})
                Check(!WebText.Allowed(s),"privacy filter "+passed);
            Check(WebText.Decode(Json("火车十分钟后发车。"),good,"zh")=="火车十分钟后发车。","valid web response");
            Check(WebText.Decode("not json",good,"zh")==null,"malformed reply");
            Check(WebText.Decode(Json("<script>假消息</script>"),good,"zh")==null,"unsafe web content");
            Check(WebText.Decode(Json("0 分钟后发车"),"Train departs in 10 minutes","zh")==null,"changed digits");
            Check(WebText.Decode(Json("好的").Replace("200","429"),good,"zh")==null,"limited status");
            Check(WebText.Decode(Json("好的").Replace("200","200,\"quotaFinished\":true"),good,"zh")==null,"quota");
            Check(WebText.Decode(Json("Not translated here."),good,"zh")==null,"wrong language");
            Check(Bilingual.Guess("在 GitHub 阅读项目说明","en")=="zh","Chinese with a brand");
            Check(Bilingual.Guess("The name of the cat is 小白.","zh")=="en","English with a name");
            WebText.SimulateOffline=true;Check(WebText.Once(good,"en","zh",CancellationToken.None)==null,"disconnected");
            WebText.SimulateOffline=false;WebText.SimulateFailure=true;
            Check(WebText.Once(good,"en","zh",CancellationToken.None)==null,"transport failure");
            bool cancelled=false;try{WebText.Once(good,"en","zh",new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
            Check(cancelled,"cancelled before sending");
            WebText.SimulateFailure=false;
            var res=new Result{Area=new Box(0,0,320,220),Target="zh"};
            res.Labels.Add(RowOf(good,"火车十分钟后出发。",4));res.Labels.Add(RowOf("Visit https://example.org","访问",44));
            Check(Controller.Reviewable(res,EditMap.Empty).SequenceEqual(new[]{good}),"screen preview excludes address");
            var confirmed=new Dictionary<string,string>{{good,"列车将在十分钟后出发。"}};
            Check(Controller.ApplyAnswers(res,confirmed,EditMap.Empty)==1 && res.Labels[1].Value=="访问" && res.Labels[0].Passage.translated==res.Labels[0].Value,"checked text only, reading matches overlay");
            var white=Enumerable.Repeat((byte)255,340*60*4).ToArray();
            var f=new Frame(new Box(0,0,340,60),white){RecoverSource=true};
            var r=RowOf("测试内容","",14).Fit;
            r.Slot=r.Ink=new Box(15,14,66,20);r.Anchor=15;
            int pos=(21*340+129)*4;white[pos]=white[pos+1]=white[pos+2]=0;
            r.FitLatin(f,new List<Box>(),"A paragraph with many words.");
            Check(r.Slot.Right>81 && r.Slot.Right<129 && r.Original.Rect==r.Slot,"blank margin, single pixel icon and restoration bounds");
            white[pos]=white[pos+1]=white[pos+2]=255;
            r.FitLatin(f,new List<Box>{new Box(168,10,110,24)},"A paragraph with many words.");
            Check(r.Slot.Right>129 && r.Slot.Right<168,"neighbouring control preserved");
            Console.WriteLine("PASS offline tests "+passed);return 0;
        }
    }
}
#endif
