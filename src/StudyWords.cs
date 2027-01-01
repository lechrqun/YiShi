// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;

namespace YiShi {
    // The small, always-available glossary covers scene vocabulary before
    // any model download. Its rows are aligned by code, not UI ordering.
    internal static class StudyWords {
        static readonly string[] Codes="en zh zt ja ko fr de es it pt ru uk nl tr pl".Split(' ');
        static readonly string[][] Entries=(@"
hello|你好|你好|こんにちは|안녕하세요|bonjour|hallo|hola|ciao|olá|здравствуйте|вітаю|hallo|merhaba|dzień dobry
thank you|谢谢|謝謝|ありがとうございます|감사합니다|merci|danke|gracias|grazie|obrigado|спасибо|дякую|dank je|teşekkürler|dziękuję
good morning|早上好|早安|おはようございます|좋은 아침이에요|bonjour|guten Morgen|buenos días|buongiorno|bom dia|доброе утро|доброго ранку|goedemorgen|günaydın|dzień dobry
goodbye|再见|再見|さようなら|안녕히 가세요|au revoir|auf Wiedersehen|adiós|arrivederci|até logo|до свидания|до побачення|tot ziens|hoşça kal|do widzenia
friend|朋友|朋友|友達|친구|ami|Freund|amigo|amico|amigo|друг|друг|vriend|arkadaş|przyjaciel
today|今天|今天|今日|오늘|aujourd'hui|heute|hoy|oggi|hoje|сегодня|сьогодні|vandaag|bugün|dzisiaj
tomorrow|明天|明天|明日|내일|demain|morgen|mañana|domani|amanhã|завтра|завтра|morgen|yarın|jutro
time|时间|時間|時間|시간|temps|Zeit|tiempo|tempo|tempo|время|час|tijd|zaman|czas
train|火车|火車|列車|기차|train|Zug|tren|treno|trem|поезд|потяг|trein|tren|pociąg
station|车站|車站|駅|역|gare|Bahnhof|estación|stazione|estação|станция|станція|station|istasyon|stacja
ticket|车票|車票|切符|표|billet|Fahrkarte|billete|biglietto|passagem|билет|квиток|kaartje|bilet|bilet
bus|公交车|公車|バス|버스|bus|Bus|autobús|autobus|ônibus|автобус|автобус|bus|otobüs|autobus
museum|博物馆|博物館|博物館|박물관|musée|Museum|museo|museo|museu|музей|музей|museum|müze|muzeum
book|书|書|本|책|livre|Buch|libro|libro|livro|книга|книга|boek|kitap|książka
library|图书馆|圖書館|図書館|도서관|bibliothèque|Bibliothek|biblioteca|biblioteca|biblioteca|библиотека|бібліотека|bibliotheek|kütüphane|biblioteka
school|学校|學校|学校|학교|école|Schule|escuela|scuola|escola|школа|школа|school|okul|szkoła
question|问题|問題|質問|질문|question|Frage|pregunta|domanda|pergunta|вопрос|запитання|vraag|soru|pytanie
coffee|咖啡|咖啡|コーヒー|커피|café|Kaffee|café|caffè|café|кофе|кава|koffie|kahve|kawa
tea|茶|茶|お茶|차|thé|Tee|té|tè|chá|чай|чай|thee|çay|herbata
sugar|糖|糖|砂糖|설탕|sucre|Zucker|azúcar|zucchero|açúcar|сахар|цукор|suiker|şeker|cukier
water|水|水|水|물|eau|Wasser|agua|acqua|água|вода|вода|water|su|woda
bread|面包|麵包|パン|빵|pain|Brot|pan|pane|pão|хлеб|хліб|brood|ekmek|chleb
soup|汤|湯|スープ|수프|soupe|Suppe|sopa|zuppa|sopa|суп|суп|soep|çorba|zupa
breakfast|早餐|早餐|朝食|아침 식사|petit déjeuner|Frühstück|desayuno|colazione|café da manhã|завтрак|сніданок|ontbijt|kahvaltı|śniadanie
hotel|酒店|飯店|ホテル|호텔|hôtel|Hotel|hotel|albergo|hotel|отель|готель|hotel|otel|hotel
room|房间|房間|部屋|방|chambre|Zimmer|habitación|camera|quarto|комната|кімната|kamer|oda|pokój
movie|电影|電影|映画|영화|film|Film|película|film|filme|фильм|фільм|film|film|film
project|项目|專案|プロジェクト|프로젝트|projet|Projekt|proyecto|progetto|projeto|проект|проєкт|project|proje|projekt
package|包裹|包裹|荷物|택배|colis|Paket|paquete|pacco|pacote|посылка|посилка|pakket|paket|przesyłka
").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(row=>row.Split('|')).ToArray();

        internal static IEnumerable<string> Terms(string code){
            int i=Array.IndexOf(Codes,code);
            if(i>=0)foreach(var row in Entries)yield return row[i];
        }
        internal static string Find(string code,string target,string text){
            int i=Array.IndexOf(Codes,code),j=Array.IndexOf(Codes,target);
            if(i<0 || j<0)return null;
            string key=text.Replace('’','\'').Trim();
            foreach(var row in Entries)if(String.Equals(row[i],key,StringComparison.OrdinalIgnoreCase))return row[j];
            return null;
        }
    }
}
