// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.Threading;
namespace YiShi {
    internal static class ExtraWarmV {
        static int checks;
        static void Check(bool ok,string name){
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);checks++;
        }
        static void Main(){
            foreach(string lang in "ja ko fr de es it pt ru uk nl tr pl".Split(' ')){
                Check(!Studio.AllowDraft(lang,"",false) && !Studio.AllowDraft(lang,"outdated",false) &&
                    !Studio.AllowDraft(lang,Wave.Policy,true) && Studio.AllowDraft(lang,Wave.Policy,false),lang+" draft requires agreement + headroom");
            }
            Check(Studio.AllowDraft("zh","",true) && Studio.AllowDraft("en","",false),"base routes unchanged");
            string ja="明けましておめでとうございます。今年もよろしくお願いします。";
            string[] jp=Studio.DispatchParts(ja,"ja",-1);
            Check(jp.Length==2 && jp[0].EndsWith("。") && String.Concat(jp)==ja,"split complete Japanese sentence, exact text");
            Check(Studio.DispatchParts("今日の値段は123.45円です。","ja",-1).Length==1,"single take, decimal kept");
            string fr="Je vous souhaite une bonne année ! Merci pour ces douze mois passés ensemble.";
            string[] fp=Studio.DispatchParts(fr,"fr",-1);
            Check(fp.Length==2 && fp[0].EndsWith("!") && String.Concat(fp)==fr,"French sentence boundary");
            Check(Studio.DispatchParts("Heute ist der 3. Januar und wir besuchen morgen unseren Vater in Prag.","de",-1).Length==1,"ordinal intact");
            string first=jp[0];int renders=0;
            var h=new VoiceHead(first,"ja",Wave.Policy,1,3,2,22,1.2,delegate{Interlocked.Increment(ref renders);return new Wave(new byte[]{4,5},22050);});
            Check(!h.Match(ja,"ja",Wave.Policy,1,3,2,22,1.2)&&!h.Match(first,"ja","",1,3,2,22,1.2)
                &&!h.Match(first,"ja",Wave.Policy,0,3,2,22,1.2)&&!h.Match(first,"ja",Wave.Policy,1,4,2,22,1.2)
                &&!h.Match(first,"ja",Wave.Policy,1,3,3,22,1.2)&&!h.Match(first,"ja",Wave.Policy,1,3,2,23,1.2)
                &&!h.Match(first,"ja",Wave.Policy,1,3,2,22,1.0),"reject mismatched content, policy, speaker, route, capture, start and speed");
            Check(h.Match(first,"ja",Wave.Policy,1,3,2,22,1.2) && h.Take(CancellationToken.None).Pcm[0]==4 &&
                h.Take(CancellationToken.None)==null && renders==1,"exact candidate reused once");
            var lost=new VoiceHead(first,"ja",Wave.Policy,1,3,2,22,1.2,()=>null);lost.Forget();
            Check(!lost.Match(first,"ja",Wave.Policy,1,3,2,22,1.2)&&lost.Take(CancellationToken.None)==null,"discarded candidate not sent");
            Console.WriteLine(checks+" checks; mocked waves only");
        }
    }
}
#endif
