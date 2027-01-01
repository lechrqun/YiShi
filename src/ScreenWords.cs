// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace YiShi {
    // Screen overlays must have evidence for both the source and the result.
    // Manual text, subtitle and call translations don't use these rules.
    internal static class ScreenWords {
        static readonly Regex Han=new Regex(@"[\u3400-\u9fff\uf900-\ufaff]");
        static readonly Regex East=new Regex(@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af\uf900-\ufaff]");
        static readonly Regex Words=new Regex(@"[a-zA-Z]+");
        static readonly Regex Names=new Regex(@"^(?:dot|grok|cookie|neuralink|claude|anthropic|python(?:w)?|codex|github|gitlab|openai|chatgpt|windows|macos|microsoft|wechat|vscode|nodejs|javascript|typescript|android|ios|yiShi|ubuntu|google|chrome|edge|gemini|api|gpu|cpu|cuda|html|css|json|sql|pdf|zip|exe|png|jpg|mp[34])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        // A bare hostname with a path (possibly ellipsized) is as sensitive
        // as a URL with a scheme. A product SKU is not a prose sentence.
        static readonly Regex Address=new Regex(@"(?i)(?:^|[\s(<])(?:[a-z0-9-]+\.)+[a-z]{2,24}(?:[/#?][^\s]*|\.{2,}|…|$)");
        static readonly Regex Product=new Regex(@"(?ix)^[\W_]*(?:
            (?:claude\s+code|openai\s+codex|google\s+a[il1]\s+(?:pro|ultra)|(?:orchestrator|router|agent)\s*\([\w .+-]{1,24}\))|
            (?:(?:gemini|gpt|claude|llama|deepseek|grok|qwen|mistral|copilot)\s+)?(?:[a-z][\w-]{1,18}\s+)?v?\d+(?:\.\d+){1,3}(?:\s+(?:pro|mini|medium|large|low|high|preview|flash|max|thinking))?|
            (?:gemini|gpt|claude|llama|deepseek|grok|qwen|mistral|copilot)\s+[\w.-]+(?:\s+[\w.-]+)?\s+(?:medium|low|high|pro|flash|preview|mini|max|thinking)
          )(?:\s*new)?(?:\s+[o0v©@ⓘi]| \s+CD)?\s*$");
        static readonly Regex IconWord=new Regex(@"^(?:[^\p{L}\p{Nd}]+|[OoQ0Il|@©®✓▷▶○◯●◉□◆■])$");
        static readonly Regex Mark=new Regex(@"^(?:[^\p{L}\p{Nd}]{1,4}|[OoQ0©®✓▷▶○◯●◉□◆■])\s+(?=[\p{L}]{2})");
        static readonly Regex Noise=new Regex(@"(?:[$＄￥¥€£]\s*[$＄￥¥€£]|[|\\_#~]{2,}|\uFFFD)");
        static readonly Regex Money=new Regex(@"[$＄￥¥€£]");
        static readonly Regex UsefulShort=new Regex(@"^(?:yes|no|ok|go|on|off|up|add|new|try|run|end|all|buy|pay|set|log|cut|win|map|top|hot|out|in|day|see|you|me|red|key|tip|help|home|back|exit|open|save|edit|more|file|view|copy|next|send|find|show|hide|play|stop)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        // Account lines, badges and the label next to a score can be one OCR
        // box or a series of boxes. Preserve their pixels as well as their text.
        static readonly Regex Account=new Regex(@"@[\p{L}\d_]{2,}");
        static readonly Regex Record=new Regex(@"(?<!\d)\d{1,3}\s*[-–]\s*\d{1,3}(?:\s*[-– ]\s*\d{1,2})?\s*$");
        static readonly Regex Team=new Regex(@"^(?:[A-Za-z]{1,3}\s+)?[A-Z][a-zA-Z]+(?:\s+[A-Z][a-zA-Z]+){0,2}$");
        static readonly Regex TimeFragment=new Regex(@"^[^a-zA-Z]*[A-Z]{0,5}\d{1,2}\s*:\s*[0-9oO]{2}\s*(?:[AaPp][Mm])?$");
        // A group of short titles with aligned post counts is a list of names
        // and hashtags, not a column of independent English sentences.
        static readonly Regex Metric=new Regex(@"^(?:\d{1,3}(?:[,.]\d{3})+|\d+(?:[.]\d+)?[KMB])(?:\s.{0,10})?$",RegexOptions.IgnoreCase);
        static readonly Regex Topic=new Regex(@"^#?(?:\p{Lu}[\p{L}'’-]*|[0-9]{4})(?:\s+(?:\p{Lu}[\p{L}'’-]*|[0-9]{4})){0,3}$");
        static void PreserveTrendTitles(List<Row> rows,HashSet<Row> keep){
            var metrics=rows.Where(r=>Metric.IsMatch(r.text.Trim())).ToList();
            foreach(var name in rows){
                string caption=name.text.Trim();
                if(name.text.Length>48 || !(Topic.IsMatch(caption) || caption.Contains(",") &&
                   caption.Split(',').All(t=>Topic.IsMatch(t.Trim()))))continue;
                int em=name.h;
                // A translated "trending" prefix in another script can leave
                // the topic list indented by two or three characters in OCR.
                bool related=caption.Contains(",") && rows.Any(r=>keep.Contains(r) &&
                    name.x-r.x>=0 && name.x-r.x<=em*3 && name.y-r.y>=em && name.y-r.y<=em*2.45 &&
                    Topic.IsMatch(r.text.Trim()));
                var column=metrics.Where(c=>Math.Abs(c.x-name.x)<=em*(related?3:.55) && Math.Abs(c.y-name.y)<em*17).ToList();
                if(column.Count<2)continue;
                // The number of posts can be omitted. Interpolate only inside
                // the same narrow value column, between two observed counts.
                bool between=column.Any(c=>c.y<name.y) && column.Any(c=>c.y>name.y);
                if(!between && !column.Any(c=>c.y>=name.Rect.Bottom-em*.15 && c.y-name.y<=em*4.1))continue;
                // Only hide titles in a short, repeating list, never a sentence.
                if(column.Max(c=>c.y)-column.Min(c=>c.y)>=em*3)keep.Add(name);
            }
        }
        internal static HashSet<Row> Metadata(List<Row> rows,string language){
            var keep=new HashSet<Row>();
            if(language!="en")return keep;
            bool feed=rows.Count(r=>Account.IsMatch(r.text))>=2;
            if(rows.Any(x=>Regex.IsMatch(x.text,@"(?i)\b(?:daily|weekly|monthly|\d+h)\s+limit\b")))
                foreach(var r in rows.Where(x=>x.text.Trim().Equals("left",StringComparison.OrdinalIgnoreCase)))
                    if(rows.Any(t=>t.x<r.x&&r.x-t.x<=r.h*34&&Math.Abs(r.y-t.y)<r.h&&Regex.IsMatch(t.text,@"(?i)\blimit\b")))keep.Add(r);
            if(feed||rows.Count(x=>Metric.IsMatch(x.text.Trim()))>=3)PreserveTrendTitles(rows,keep);
            // In recurring social sidebars, short topic names can fall below
            // the final readable count or next to a separately detected handle.
            var names=rows.Where(x=>Topic.IsMatch(x.text.Trim())&&x.text.Length<=24).ToList();
            var counts=rows.Where(x=>Metric.IsMatch(x.text.Trim())).ToList();
            foreach(var r in names){
                if(counts.Count(x=>Math.Abs(x.x-r.x)<r.h&&Math.Abs(x.y-r.y)<r.h*24)>=2 &&
                   names.Count(x=>Math.Abs(x.x-r.x)<r.h&&Math.Abs(x.y-r.y)<r.h*25)>=2)keep.Add(r);
                if(rows.Any(x=>x.text.Contains("@")&&Math.Abs(r.x-x.x)<r.h*1.2&&x.y>r.y&&x.y-r.y<r.h*2.1))keep.Add(r);
            }
            foreach(var r in rows){
                string s=r.text.Trim();
                bool handle=Account.IsMatch(s) && (s.StartsWith("@") && s.Count(Char.IsWhiteSpace)<2 ||
                    s.Length<65 && s.Count(Char.IsWhiteSpace)<=6 &&
                    !Regex.IsMatch(s,@"(?i)^(?:hey|hi|hello|dear|ask|see|follow|meet|thanks?|visit|contact)\b") &&
                    Regex.IsMatch(s,@"@[\p{L}\d_]+(?:\s*[·•|/]\s*.*|\s+[\d:]+.*)?$"));
                bool score=Record.IsMatch(s) && s.Length<40 && (feed || Regex.IsMatch(s,@"\d[-–]\d+[-–]\d"));
                if(!handle&&!score)continue;
                if(score&&s.Any(Char.IsLetter)&&!Team.IsMatch(Record.Replace(s,"").Trim()))continue;
                keep.Add(r);
                foreach(var prior in rows){
                    if(prior==r || prior.text.Length>42 || prior.text.Count(Char.IsWhiteSpace)>4)continue;
                    int em=Math.Max(prior.h,r.h);
                    int dx=r.x-prior.Rect.Right;
                    // A verification badge and a second badge can separate a
                    // display name from its handle. Do not cross a wide gutter.
                    bool badges=handle && s.StartsWith("@") && Team.IsMatch(prior.text.Trim());
                    bool beside=dx>=-em*.25 && dx<=(badges?4:handle?3:2)*em &&
                        Math.Abs((r.y+r.h*.5)-(prior.y+prior.h*.5))<=em*.46;
                    bool stacked=handle && Math.Abs(r.x-prior.x)<em*.65 &&
                        r.y-prior.Rect.Bottom>=-em*.15 && r.y-prior.Rect.Bottom<=em*.82;
                    if((beside||stacked) && (handle||Team.IsMatch(prior.text.Trim())))keep.Add(prior);
                }
            }
            return keep;
        }
        internal static bool Separate(string previous,string word,int gap,int height){
            if(string.IsNullOrEmpty(previous)||string.IsNullOrEmpty(word)||word.Length<2)return false;
            return IconWord.IsMatch(previous)&&gap>=Math.Max(3,height*.30)&&previous!="I"&&previous!="l";
        }
        internal static bool IconPrefix(string s){return Mark.IsMatch(s);}
        internal static string StripIcon(string s){return Mark.Replace(s,"",1);}
        internal static bool CanRead(Row row,string lang){
            if(row.Preserve)return false;
            string s=(row.text??"").Trim();
            if(s.Length==0||s.Length>900||!s.Any(Char.IsLetter)||Noise.IsMatch(s))return false;
            if(Money.IsMatch(s)&&!s.Any(char.IsDigit))return false;
            if(Language.Chinese(lang))return Han.IsMatch(s);
            if(lang=="ja")return Regex.IsMatch(s,@"[\u3040-\u30ff\u3400-\u9fff]");
            if(lang=="ko")return Regex.IsMatch(s,@"[\uac00-\ud7af]");
            if(lang=="ru"||lang=="uk")return Regex.IsMatch(s,@"[\u0400-\u04ff]{2}");
            if(East.IsMatch(s))return false;
            if(Address.IsMatch(s))return false;
            if(lang=="en"&&(Product.IsMatch(s)||Regex.IsMatch(s,@"(?i)^(?:[a-z]*gent\s+pass|(?:new|left)\s*[@Oo0©ⓘ]|\w+\s+drops|(?:[a-z]\.)?flowith)$")))return false;
            var tokens=Words.Matches(s).Cast<Match>().Select(x=>x.Value).ToArray();
            if(tokens.Any(t=>Names.IsMatch(t))&&!tokens.Any(t=>t.Length>=3&&!Names.IsMatch(t)))return false;
            if(lang!="en")return s.Count(c=>char.IsLetter(c))>=2;
            if(Regex.IsMatch(s,@"(?i)^(?:[c©]\s*)?20\d\d\s*.{0,18}(?:corp|inc|ltd)\.?$"))return false;
            if(TimeFragment.IsMatch(s)||s.Contains("©")||s.Contains("®")&&s.Length<30)return false;
            if(s.Length<=5 && Regex.IsMatch(s,@"^[a-z][A-Z]{2,4}$"))return false;
            if(tokens.Length==0||!tokens.Any(t=>t.Length>=2))return false;
            string letters=String.Concat(tokens);
            bool label=UsefulShort.IsMatch(letters);
            if(letters.Length<=2&&!label)return false;
            if(letters.Length<=4 && row.h>62&&!label)return false;
            if(letters.Length<12 && Regex.IsMatch(letters,@"^[OQICUolLijxvV]+$")&&!label)return false;
            if(letters.Length<14&&!label&&!Regex.IsMatch(letters,@"[aeiouyAEIOUY]"))return false;
            if(s.Length>4 && 2*s.Count(c=>Char.IsLetterOrDigit(c))<s.Length)return false;
            if(row.confidence>0 && row.confidence < (letters.Length<=4?.865:.735))return false;
            if(row.h>0&&row.w>0&&row.w<row.h*.60&&letters.Length<=4)return false;
            if(tokens.Length==1&&s.Length<=18&&row.w>row.h*Math.Max(4,letters.Length*1.45)&&!label)return false;
            if(Regex.IsMatch(s,@"(?:^|\s)(?:https?://|www\.|[A-Za-z]:\\)|\S+@\S+\.\S+|^[\w\-.]+\.(?:py|exe|dll|md|pdf|mp4|png|json|txt|zip|com|cn|org|net)$",RegexOptions.IgnoreCase))return false;
            return true;
        }
        internal static bool CanPaint(string source,string output,string lang){
            if(String.IsNullOrWhiteSpace(output)||String.IsNullOrWhiteSpace(source))return false;
            string s=output.Trim();
            if(s.Equals(source.Trim(),StringComparison.OrdinalIgnoreCase)||Noise.IsMatch(s)||!s.Any(Char.IsLetter))return false;
            if(Money.IsMatch(s)&&(!Money.IsMatch(source)||!source.Any(Char.IsDigit)))return false;
            if(Language.Chinese(lang)){
                if(!Han.IsMatch(s))return false;
                // Spliced untranslated contractions are not news headlines,
                // handles or product names. Never paint a duplicated clause.
                if(Regex.IsMatch(s,@"(?i)\b(?:it|that|he|she|there|what|here|who)['’]s\s+[a-z]{2,}\b|\b(?:i|you|we|they)['’](?:m|ll|re|ve)\s+[a-z]{2,}\b")
                    && !Regex.IsMatch(source,@"[""“”]"))return false;
                if(!Regex.IsMatch(source,@"\bname\b",RegexOptions.IgnoreCase) && Regex.IsMatch(s,@"[一-鿿]\s*Name\b"))return false;
                if(Regex.IsMatch(s,@"^[欧歐][拉啦][。！!]*$")&&!Regex.IsMatch(source,@"\bEuler\b",RegexOptions.IgnoreCase))return false;
            }
            if(lang=="en"&&!Regex.IsMatch(s,@"[a-zA-Z]{2}"))return false;
            return true;
        }
    }
}
