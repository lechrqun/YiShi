// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace YiShi {
    // A display name can be renamed by the user. Require Windows'
    // adapter and endpoint description properties, a unique matched
    // recording pin, and concrete IDs on both ends. Unknown mixers and
    // output-only devices are intentionally ineligible for automatic use.
    internal sealed class CablePair {
        internal readonly AudioPort Send,Receive;
        CablePair(AudioPort render,AudioPort capture){Send=render;Receive=capture;}
#if DEV
        internal static CablePair VoiceTestPair(){
            return new CablePair(new AudioPort("模拟译声输出","fixture-send"),new AudioPort("模拟接收","fixture-listen"));
        }
#endif
        internal static bool IsCable(AudioPort port){
            if(port==null||CoreSound.Follows(port.Id))return false;
            return Regex.IsMatch((port.InterfaceName??"").Trim().ToUpperInvariant(),@"^VB-AUDIO (?:VIRTUAL CABLE|CABLE [ABCD])$");
        }
        internal bool SharesOutput(IEnumerable<AudioPort> outputs,string render){
            // Pack 46 exposes both CABLE Input and CABLE In 16 Ch for one recording pin.
            return outputs.Any(p=>p.Id==render && IsCable(p) &&
                String.Equals(p.InterfaceName.Trim(),Send.InterfaceName.Trim(),StringComparison.OrdinalIgnoreCase));
        }
        static string Wire(AudioPort port,bool mic){
            if(CoreSound.Follows(port.Id))return null;
            string adapter=(port.InterfaceName??"").Trim().ToUpperInvariant();
            var match=Regex.Match(adapter,@"^VB-AUDIO (?:VIRTUAL CABLE|CABLE ([ABCD]))$");
            if(!match.Success)return null;
            string code=match.Groups[1].Value;
            string name="CABLE"+(code==""?"":"-"+code)+(mic?" OUTPUT":" INPUT");
            return String.Equals(name,(port.Description??"").Trim(),StringComparison.OrdinalIgnoreCase)?adapter:null;
        }
        internal static List<CablePair> Find(List<AudioPort> outputs,List<AudioPort> inputs){
            var result=new List<CablePair>();
            foreach(var output in outputs){
                var id=Wire(output,false);if(id==null)continue;
                var peers=inputs.Where(p=>Wire(p,true)==id).ToList();
                if(peers.Count==1 && outputs.Count(p=>Wire(p,false)==id)==1 && output.Id!=peers[0].Id)
                    result.Add(new CablePair(output,peers[0]));
            }
            return result;
        }
        internal bool Available(List<AudioPort> outputs,List<AudioPort> inputs,string render,string mic,
                                Func<string,bool,string> resolve){
            if(CoreSound.Follows(render) || CoreSound.Follows(mic) || render==Send.Id || mic==Receive.Id)return false;
            if(!outputs.Any(p=>p.Id==render && !IsCable(p)) ||
               !inputs.Any(p=>p.Id==mic && !IsCable(p)))return false;
            if(!Find(outputs,inputs).Any(p=>p.Send.Id==Send.Id && p.Receive.Id==Receive.Id))return false;
            // A Windows default is shared with other apps and may carry
            // microphone monitoring or notification sounds. Never target it.
            foreach(var role in new[]{"","@communications"}){
                var playback=resolve(role,false);var recording=resolve(role,true);
                if(String.IsNullOrEmpty(playback) || String.IsNullOrEmpty(recording) ||
                   SharesOutput(outputs,playback) || recording==Receive.Id)return false;
            }
            return true;
        }
        internal bool Connected(Listening capture,string outputSelection,string micSelection){
            if(capture==null || !capture.Active)return false;
            var render=CoreSound.Resolve(outputSelection,false);var mic=CoreSound.Resolve(micSelection,true);
            return capture.Uses(render,mic) && Available(CoreSound.Ports(false),CoreSound.Ports(true),render,mic,CoreSound.Resolve);
        }
        internal static bool Sendable(SpokenLine item,string mine,string remote){
            return item!=null && !item.partial && SuitableText(item,mine,remote);
        }
        internal static bool SuitableText(SpokenLine item,string mine,string remote){
            if(item==null || item.uncertainNumber || item.Side!=1 || item.From!=mine || item.To!=remote ||
               String.IsNullOrWhiteSpace(item.heard) || String.IsNullOrWhiteSpace(item.translated) ||
               item.translated.Length>480 || mine==remote || Language.Chinese(mine) && Language.Chinese(remote))
                return false;
            string a=Regex.Replace(item.heard,@"[^\p{L}\p{N}]", "");
            string b=Regex.Replace(item.translated,@"[^\p{L}\p{N}]", "");
            if(a.Length==0 || b.Length==0 || b.Equals(a,StringComparison.OrdinalIgnoreCase))return false;
            if(Language.Chinese(mine) && remote!="ja" && Regex.IsMatch(b,@"[\u3400-\u9fff]"))return false;
            if(Language.Chinese(remote) && !Regex.IsMatch(b,@"[\u3400-\u9fff]"))return false;
            if(remote=="ja" && !Regex.IsMatch(b,@"[\u3040-\u30ff]"))return false;
            return true;
        }
    }
}
