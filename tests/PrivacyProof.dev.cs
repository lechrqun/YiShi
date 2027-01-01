// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace YiShi {
    // Processes synthetic values and in-memory clipboard data only. Never reads
    // or writes the system clipboard. The settings path is isolated in DEV.
    internal static class PrivacyProof {
        static int n;
        static void Check(bool ok,string step){
            if(!ok)throw new InvalidOperationException(step);
            n++;
        }
        static void Drafts(){
            int attempts=0;
            foreach(var entry in new[]{
                "请用这个验证码 2345","請確認密碼","我发的动态码是 1234","这是我的密鑰",
                "reach me at test@example.invalid",@"看 D:/samples/测试","号码 123 456",
                "security code is 1212", "use PIN 2041", "Here is the OTP", "API_key: test",
                "please read \u202eagain", "Do not type 1234 1234 1234 1234", "去 https://example.invalid",
                "请看 "+new string('新',361), "请确认安全碼", @"资料在 \\server\test", "/中文命令"}){
                var field=new DraftTest.FakeWindow{Text=entry};
                foreach(string lang in new[]{"zh","en"}){
                    var draft=new DraftSession(field,lang,850,v=>{attempts++;return "unexpected";},()=>false);
                    draft.Step(0,false);draft.Step(900,false);
                    Check(field.Text==entry && field.Writes==0 && attempts==0,"protected sample "+n);
                }
            }
            foreach(string label in new[]{"password","验证码","驗證碼","🔑 PIN","one-time","search-box","omnibox","検索","검색","mot de passe","suche","buscar","cerca","pesquisar","поиск","пошук","zoeken","arama","szukaj"})
                Check(ChatWindow.PrivateField(label),"protected label "+label);
            foreach(string label in new[]{"写消息","Type a message","Message Claude","Send a message","Chat input","draft","compose","回覆"})
                Check(!ChatWindow.PrivateField(label),"safe editor "+label);
            foreach(string replacement in new[]{"line\nunexpected","/command","Hey\u0000","hello\u202Ehow","!bot","@notify"}){
                var w=new DraftTest.FakeWindow{Text="晚上见"};
                var d=new DraftSession(w,"zh",850,v=>replacement,()=>false);
                d.Step(0,false);d.Step(860,false);Check(w.Writes==0,"unsafe response "+n);
            }
            foreach(int delay in new[]{850,1350,2200}){
                var w=new DraftTest.FakeWindow{Text="谢谢。"};
                var d=new DraftSession(w,"zh",delay,v=>"Thank you.",()=>false);
                d.Step(0,false);d.Step(delay-1,false);Check(w.Writes==0,"delay");
                d.Step(delay+1,false);Check(w.Writes==1 && d.CanUndo,"writes once");
                w.Focus=false;d.Step(delay+2,true);Check(w.Writes==1 && !d.CanUndo,"paused");
                w.Focus=true;w.Box="other";d.Step(delay+3,true);Check(w.Writes==1 && !d.CanUndo,"wrong field");
                w.Box="message";d.Step(delay+4,true);Check(w.Text=="谢谢。" && w.Writes==2 && !d.CanUndo,"undo");
                d.Step(delay*3,false);Check(w.Writes==2,"undo retained");
            }
        }
        static void ClipboardContract(){
            var obj=ManualPaste.PrivateText("sample only");
            Check(obj.GetText(TextDataFormat.UnicodeText)=="sample only","local unicode payload");
            foreach(var name in new[]{"ExcludeClipboardContentFromMonitorProcessing","CanIncludeInClipboardHistory","CanUploadToCloudClipboard"}){
                var content=obj.GetData(name,false) as MemoryStream;
                Check(content!=null && content.Length==4 && content.ToArray().All(x=>x==0),name);
            }
            Check(ManualPaste.Gesture().All(key=>key.key==17 || key.key==86),"only paste, no send");
            Check(!ManualPaste.Matches("a","a",0,0,true,false),"no sequence");
            Check(!ManualPaste.Matches("a","a",9,9,true,true),"held keys");
            Check(!ManualPaste.Matches("a","a",9,9,false,false),"window changed");
            Check(!ManualPaste.Matches("a","b",9,9,true,false),"focus changed");
            Check(!ManualPaste.Matches("a","a",9,10,true,false),"data changed");
        }
        static void Settings(){
            string path=Options.FileName;
            Check(path.EndsWith(@"\tests\state\options.json",StringComparison.OrdinalIgnoreCase),"dev path");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var before=File.Exists(path)?File.ReadAllBytes(path):null;
            try{
                File.WriteAllText(path,"{\"Source\":\"xx\",\"Target\":\"xx\",\"Dark\":true,\"WriteFrom\":\"fr\",\"WriteTo\":\"ja\",\"WriteDelay\":157,\"HearVoice\":134,\"HearSize\":-25,\"VoiceAgreement\":\"bad\",\"Pos\":true,\"X\":2147483647,\"Style\":\"retired\",\"Edge\":\"out\",\"Motion\":\"fast\"}");
                var a=Options.Load();
                Check(a.Source=="en" && a.Target=="zh" && a.Dark && a.WriteFrom=="fr" && a.WriteTo=="ja","independent repair");
                Check(a.HearVoice==1 && a.HearSize==0 && a.WriteDelay==1350 && a.Motion=="normal","limits");
                Check(!a.Pos && a.Edge=="" && Magic.Valid(a.Style) && a.VoiceAgreement=="","fallback");
                File.WriteAllText(path,"{");
                Check(Options.Load().Target=="zh","truncated json");
                File.WriteAllText(path,new string(' ',65536)+"{\"Dark\":true}");
                Check(!Options.Load().Dark,"oversized preferences");
                var settings=new Options{Source="fr",Target="de",WriteFrom="zh",WriteTo="en",Dark=true,Follow=false,HearSize=2,HearAnchor=2,AutoHide=false,Motion="slow",HolidayMusic=false,Pos=true,X=-610,Y=80,Edge="left"};
                Check(settings.Save(),"atomic save");
                using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    settings.Source="es";Check(!settings.Save(),"fail on locked file");
                }
                Check(!Directory.EnumerateFiles(Path.GetDirectoryName(path),".yishi-*.tmp").Any(),"no stale temp");
                var old=Options.Load();
                Check(old.Source=="fr" && old.Target=="de" && old.HearSize==2 && old.HearAnchor==2 && !old.AutoHide && old.Dark && !old.Follow && !old.HolidayMusic && old.Motion=="slow" && old.Edge=="left" && old.X==-610,"last good settings survived");
                foreach(string style in Magic.Styles){
                    settings.Style=style;
                    Check(settings.Save() && Options.Load().Style==style,"theme persists "+style);
                }
                var fields=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
                foreach(var tag in new[]{"text","draft","clipboard","secret","screenshot","audio","contact","window","session","recording","history"})
                    Check(!fields.Keys.Any(k=>k.Equals(tag,StringComparison.OrdinalIgnoreCase)),"no "+tag);
            }finally{if(before==null)File.Delete(path);else File.WriteAllBytes(path,before);}
        }
        [STAThread] static int Main(){
            try{
                Drafts();ClipboardContract();Settings();
                Console.WriteLine("PASS "+n+" draft safety, protected labels, manual clipboard payload and settings assertions");return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+n+" "+e);return 1;}
        }
    }
}