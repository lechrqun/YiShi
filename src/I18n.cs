// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace YiShi {
    // Local interface only. Do not change the input, the translation language or device settings.
    internal static class I18n {
        static volatile Dictionary<string,string> words=new Dictionary<string,string>(StringComparer.Ordinal);
        internal static string Code {get;private set;}
        internal static bool Localized {get{return Code!=null&&Code!="zh";}}
        internal static int Count {get{return words.Count;}}
        static readonly Regex segments=new Regex(@"[\u3400-\u9fff]{2,}",RegexOptions.Compiled);
        internal static void Start(string code){
            if(code==Code)return;
            var map=new Dictionary<string,string>(StringComparer.Ordinal);
            if(Language.Find(code)==null)code="zh";
            if(code!="zh"){
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("YiShi.ui"))
                using(var reader=new StreamReader(stream,Encoding.UTF8)){
                    var header=reader.ReadLine().Split('\t');
                    int col=Array.IndexOf(header,code);
                    if(col<1)throw new InvalidDataException();
                    string line;
                    while((line=reader.ReadLine())!=null){
                        var items=line.Split('\t');
                        if(items.Length>col&&items[col].Length>0)map[items[0]]=items[col];
                    }
                }
            }
            words=map;Code=code;
        }
        internal static string T(string text){
            if(!Localized||String.IsNullOrEmpty(text))return text??"";
            var map=words;string result;
            if(map.TryGetValue(text,out result))return result;
            if(text.Length>320 || text.IndexOf('\\')>=0 || text.Contains("://") || !text.Any(c=>c>=0x3400&&c<=0x9fff))return text;
            var trim=text.Trim(' ','　','·','。','，','…','：','「','」','“','”','▷','▶','＋','↑','↓','✓','›');
            if(trim.Length>0 && map.TryGetValue(trim,out result)){
                int start=text.IndexOf(trim,StringComparison.Ordinal);
                return text.Substring(0,start)+result+text.Substring(start+trim.Length);
            }
            return segments.Replace(text,m=>{string s;return map.TryGetValue(m.Value,out s)?s:m.Value;});
        }
        
        internal static void FitButton(Button button){
            if(!Localized)return;
            var view=new FrameworkElementFactory(typeof(Viewbox));
            view.SetValue(Viewbox.StretchDirectionProperty,StretchDirection.DownOnly);
            view.SetValue(Viewbox.StretchProperty,Stretch.Uniform);
            var block=new FrameworkElementFactory(typeof(TextBlock));
            block.SetBinding(TextBlock.TextProperty,new Binding());
            view.AppendChild(block);
            button.ContentTemplate=new DataTemplate{VisualTree=view};
            button.ToolTip=button.Content;
        }
        internal static void FitTextBlock(TextBlock block,double size){
            if(!Localized)return;
            block.SizeChanged+=delegate{
                if(block.TextWrapping!=TextWrapping.NoWrap||block.ActualWidth<10||String.IsNullOrEmpty(block.Text)||block.Text.Length>135)return;
                var natural=Ink.Words(block.Text,size,block.Foreground,block.FontWeight==FontWeights.SemiBold,1).WidthIncludingTrailingWhitespace;
                if(natural>block.ActualWidth+1 && block.ToolTip==null)block.ToolTip=block.Text;
                double fitted=Math.Max(Math.Min(10,size),size*Math.Min(1,block.ActualWidth/Math.Max(natural,1)));
                if(Math.Abs(fitted-block.FontSize)>.2)block.FontSize=fitted;
            };
        }
    }
    internal sealed class UiLabel:TextBlock{
        static UiLabel(){
            TextProperty.OverrideMetadata(typeof(UiLabel),new FrameworkPropertyMetadata("",null,(obj,value)=>I18n.T(value as string)));
        }
    }
    internal sealed class UiButton:Button{
        protected override void OnContentChanged(object previous,object next){
            if(I18n.Localized && !(next is string))ContentTemplate=null;
            base.OnContentChanged(previous,next);
        }
        static UiButton(){
            ContentProperty.OverrideMetadata(typeof(UiButton),new FrameworkPropertyMetadata(null,null,(obj,value)=>value is string?I18n.T((string)value):value));
        }
    }
}