// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.Text;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;
namespace YiShi {
 internal static class FastMandarinW {
    internal static void InFreshLab(string settings){
        Action<bool,string> check=ReviewW.Check;
        check(ResourceStore.InstalledCount==9&&ResourceStore.Has("voice-zh")&&!ResourceStore.Has("voice-zh-plus"),"nine-pack install without character model");
        var js=new JavaScriptSerializer();
        var opt=js.Deserialize<Options>(File.ReadAllText(settings));
        check(opt.QuickMandarin==0 && opt.ShowOnStart,"fresh quick default");
        var prior=js.Deserialize<Options>("{\"MandarinReading\":2,\"EnglishReading\":4}");
        check(prior.QuickMandarin==-1&&ManualVoice.Role(prior,false)==2&&prior.EnglishReading==4,"existing character, no preload or forced change");
        opt.MandarinPartner=2;opt.CallVoice=5;opt.CallMandarin=3;opt.EnglishReading=1;
        var panel=new DeskPanel(new Controller(opt,true),"quick");
        panel.ExerciseQuickChinese();
        var loaded=Options.Load();
        check(loaded.QuickMandarin==1&&loaded.MandarinReading==0&&loaded.EnglishReading==1&&loaded.MandarinPartner==2&&loaded.CallMandarin==3&&loaded.CallVoice==5,"restart, independent Mandarin/English, lesson partner and call settings");
        var again=new DeskPanel(new Controller(loaded,true),"quick");again.CheckFastReload();
        var legacy=new DeskPanel(new Controller(prior,true),"quick");legacy.CheckLegacy();
    }
 }
 internal sealed partial class DeskPanel {
    void PushQuickW(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();}
    internal void CheckFastReload(){
        ReviewW.Check(QuickChinese==5&&voices.Content.ToString().Contains("快速男声"),"reopen, fast male visible");Leave();
    }
    internal void CheckLegacy(){
        ReviewW.Check(QuickChinese==2&&voices.Content.ToString().Contains("晴晴"),"legacy actor still selected, no secret fallback");Leave();
    }
    internal void ExerciseQuickChinese(){
        Action<bool,string> check=ReviewW.Check;
        var hits=0;var records=0;Wave saved=null;
        VoiceSink=w=>{saved=w;hits++;};
        LocalEngine.SpeechTrace=(lang,id,actor,basic)=>{
            if(lang!="en")check(basic&&!actor&&id==opt.QuickMandarin,"fast engine "+lang+" "+id);
            records++;
        };
        try{
          const string text="The train leaves in ten minutes.";
          original.Text=text;PushQuickW(translate);check(translated.Text.Contains("出发"),"light translation");
          check(voices.Content.ToString().Contains("快速女声"),"fresh fast female visible");
          PushQuickW(read);check(hits==1&&saved!=null&&saved.Rate==24000&&saved.Pcm.Any(x=>x!=0),"woman speaks new Chinese sentence without extra download");
          var female=saved;int n=records;PushQuickW(read);
          check(hits==2&&saved==female&&records==n,"exact repeated voice from cache");
          PushQuickW(voices);ReviewW.Layout(this,618,643);
          var buttons=ReviewW.Children<Button>(quickChoices).ToArray();
          check(buttons.Length==6&&buttons.All(b=>b.ActualWidth>0),"six actual voice buttons");
          PushQuickW(buttons.Single(b=>b.Content.ToString()=="快速男声"));PushQuickW(read);
          check(hits==3&&!saved.Pcm.SequenceEqual(female.Pcm)&&records>n,"switch voice without stale audio");
          ReviewW.Shot("fast-male",this,618,643);
          translated.Select(0,2);UpdateQuick();PushQuickW(read);check(hits==4&&saved!=null,"selection read");
          translated.Select(0,0);PushQuickW(sourceRead);check(hits==5&&saved!=null,"English side retained");
          SwapQuick();original.Text="还有十分钟发车。";PushQuickW(sourceRead);check(hits==6,"Chinese as original");
          string phrase="請提前十分鐘到達。";
          Listen(phrase,"zt");WaitQ();check(hits==7&&saved.Pcm.Any(x=>x!=0),"traditional Chinese, same configured speed");
          int previous=hits;
          Listen("这是一段只用来确认取消功能的句子。","zh");StopQuick();WaitQ();
          check(hits==previous,"cancel leaves no late playback");
        } finally {LocalEngine.SpeechTrace=null;Leave();}
    }
 }
}
#endif
