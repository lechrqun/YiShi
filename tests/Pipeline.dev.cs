// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.IO;
namespace YiShi {
    internal class PipeTest {
        public static readonly string[] Cases = {
            "en|Segoe UI|Open a new document|Choose the language you want to use.|Welcome to your workspace.",
            "zh|Microsoft YaHei UI|打开新的文档|请选择要使用的语言。|今天下午三点开会。",
            "zt|Microsoft JhengHei UI|開啟新的文件|請選擇您要使用的語言。|今天下午三點開會。",
            "ja|Yu Gothic UI|新しいファイルを開く|使用する言語を選択してください。|今日はとてもいい天気ですね。",
            "ko|Malgun Gothic|새 문서를 엽니다|사용할 언어를 선택하세요.|오늘은 날씨가 참 좋아요.",
            "fr|Segoe UI|Ouvrir un document|Sélectionnez la langue à utiliser.|Il fait très beau aujourd'hui.",
            "de|Segoe UI|Neue Datei öffnen|Wählen Sie die gewünschte Sprache aus.|Heute ist das Wetter schön.",
            "es|Segoe UI|Abrir un documento|Seleccione el idioma que desea usar.|Hoy hace muy buen tiempo.",
            "it|Segoe UI|Apri un documento|Seleziona la lingua da usare.|Oggi è una bella giornata.",
            "pt|Segoe UI|Abrir um documento|Selecione o idioma que deseja usar.|Hoje está um dia lindo.",
            "ru|Segoe UI|Открыть новый файл|Выберите нужный язык.|Сегодня хорошая погода.",
            "uk|Segoe UI|Відкрити новий файл|Виберіть потрібну мову.|Сьогодні гарна погода.",
            "nl|Segoe UI|Open een nieuw bestand|Selecteer de gewenste taal.|Het is vandaag mooi weer.",
            "tr|Segoe UI|Yeni bir belge aç|Kullanmak istediğiniz dili seçin.|Bugün hava çok güzel.",
            "pl|Segoe UI|Otwórz nowy plik|Wybierz język, którego chcesz używać.|Dzisiaj jest piękna pogoda."
        };
        [STAThread]static void Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            using(var e=new LocalEngine()){
                var pipe=new Pipeline(e);
                var warm=Stopwatch.StartNew();e.Warm("en","zh",false);
                Console.WriteLine("Init {0} ms",warm.ElapsedMilliseconds);
                var sample=Bench.Render(Bench.Examples,"Microsoft YaHei UI",21,1400,true);
                for(int i=0;i<3;i++){
                    var r=pipe.Translate(sample,"en","zh",false,CancellationToken.None,null);
                    Console.WriteLine("{0}/{1} rows OCR {2} ms MT {3} ms ({4} uncached)",r.Labels.Count,r.N,r.Recognition,r.Translation,r.Pending);
                    if(i==0)Console.WriteLine(String.Join(" / ",r.Labels.Select(l=>l.Value)));
                }
                int num=0;
                foreach(var c in Cases){
                    var vals=c.Split('|');var a=vals[0];
                    var input=Bench.Render(vals.Skip(2).ToArray(),vals[1],26,850,++num%2==0);
                    var sw=Stopwatch.StartNew();
                    var rows=args.Contains("latin") ? SystemReader.Read(input,"en") : e.Read(input,a,true);
                    string[] texts=rows.Select(r=>r.text).ToArray();
                    Console.WriteLine("{0} {1}ms | {2}",a,sw.ElapsedMilliseconds,String.Join(" / ",texts));
                    if(args.Contains("all")){
                        sw.Restart();
                        var result=e.Run(texts,a,Language.Chinese(a)?"en":"zh",false);
                        Console.WriteLine("→ {0} ms | {1}",sw.ElapsedMilliseconds,String.Join(" / ",result));
                    }
                }
            }
        }
    }
}
