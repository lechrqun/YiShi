// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

namespace YiShi {
    // Local development fixtures only. Generated samples are AI-synthesized.
    // Read notices/Supertonic-3-OpenRAIL.txt before running the optional
    // synthesis cases. No end-user preference file is opened or modified.
    internal static class PolyProof {
        static readonly Dictionary<string,string> lines=new Dictionary<string,string>{
            {"ja","こんにちは。明日の朝、駅で会いましょう。"},
            {"ko","안녕하세요. 내일 아침에 역에서 만나요."},
            {"fr","Bonjour, on se retrouve demain matin à la gare ?"},
            {"de","Guten Morgen, wir treffen uns morgen am Bahnhof."},
            {"es","Buenos días, ¿nos vemos mañana en la estación?"},
            {"it","Buongiorno, ci vediamo domani alla stazione."},
            {"pt","Bom dia, vamos nos encontrar amanhã na estação?"},
            {"ru","Доброе утро, давайте встретимся завтра на вокзале."},
            {"uk","Доброго ранку, зустрінемося завтра на вокзалі."},
            {"nl","Goedemorgen, we zien elkaar morgen op het station."},
            {"tr","Günaydın, yarın sabah istasyonda buluşalım."},
            {"pl","Dzień dobry, spotkajmy się jutro na dworcu."}
        };
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            int failures=0;
            foreach(var lang in Language.All){
                if(!Wave.Supports(lang.Code) || Wave.Extra(lang.Code)!=lines.ContainsKey(lang.Code))return 1;
            }
            using(var synthesis=new LocalEngine())using(var stt=new LocalEngine()){
                bool refused=false;
                try{synthesis.Say(lines["ja"],"ja",0,1);}
                catch(InvalidOperationException){refused=true;}
                if(!refused)return 2;
                Console.WriteLine("PASS all language assets present, additional model unavailable without its terms");
                if(!args.Contains("--model-fixtures"))return 0;
                var output=args.Length>1?args[1]:"";
                stt.ReadyForVoice();
                for(int s=0;s<2;s++)foreach(var item in lines){
                    string lang=item.Key;
                    var watch=Stopwatch.StartNew();
                    var wave=synthesis.Say(item.Value,lang,s,1,Wave.Policy);
                    long elapsed=watch.ElapsedMilliseconds;
                    var raw=SoundProof.Resample(wave);
                    var r=stt.Practice(item.Value,raw,lang);
                    // Round-trip recognition helps detect empty, mismatched
                    // and truncated speech. It is not a pronunciation score.
                    var ok=wave.Rate==44100 && raw.Length>29000 && raw.Length<208000 &&
                        !String.IsNullOrWhiteSpace(r.heard) && r.count>0 && r.matched>=r.count*.55;
                    if(!ok)failures++;
                    Console.WriteLine("{0} {1} {2} {3} ms {4:F2} s {5}/{6}  {7}",
                        ok?"PASS":"FAIL",lang,s,elapsed,wave.Pcm.Length/88200.0,r.matched,r.count,r.heard);
                    if(output.Length>0)SoundProof.Wav(Path.Combine(output,"poly-"+lang+s+".wav"),wave);
                }
                var slow=synthesis.Say(lines["fr"],"fr",0,.8,Wave.Policy);
                var normal=synthesis.Say(lines["fr"],"fr",0,1,Wave.Policy);
                if(slow.Pcm.Length<=normal.Pcm.Length*1.1)failures++;
                else Console.WriteLine("PASS slow playback");
            }
            return failures;
        }
    }
}
