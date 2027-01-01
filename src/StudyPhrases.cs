// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
namespace YiShi {
    // Original parallel scenes in lessons.tsv order. Brackets mark the
    // context-specific expression. Rows 40..45 are local speaking prompts.
    internal static class StudyPhrases {
        static readonly Dictionary<string,string[]> texts=new Dictionary<string,string[]>{
            {"zh",@"我能[改乘]早一点的车吗？
下一班九点[一刻]发车。
改签要[另外收费]吗？
不用，到检票口[出示]这张票就好。
天热的时候你[推荐]喝什么？
来骑车的人都很[喜欢]我们的冰茶。
能麻烦你[不加]糖吗？
当然。您在这儿喝还是[带走]？
打扰一下，[去]美术馆怎么走？
坐这辆公交车，第三站[下车]。
我需要[换乘公交车]吗？
不用，美术馆就在车站正[对面]。
我想[借]这本书写论文。
好的，这本书[下周五要还]。
如果时间不够，可以在线[续借]吗？
可以，[除非]有别人已经预约了。
你的声音老是[断断续续]。
我先[插上]耳机。
好多了。你能[再讲一遍]那些数字吗？
好的。五月份销售额[增长了]百分之十。
我用陈这个姓[订了房]。
欢迎入住。您[更喜欢]高层的房间吗？
[可以的话]好呀。早餐几点供应？
[七点到十点]，在楼下餐厅。
这周六有空一起[看场电影]吗？
[恐怕]我得上班到六点。
七点在电影院见[怎么样]？
好呀。我会[提前]订票。
这个职位的什么地方[吸引]了你？
我[很想]和一支小型设计团队合作。
能[举个例子]，说说你喜欢做的项目吗？
我参与把一家空置的店铺[改成]了阅览室。
这道汤里[含有]乳制品吗？
有的。我们还有一款[用橄榄油做的]番茄汤。
听起来不错。可以来[一小碗]吗？
当然。我会[另外]配一些面包。
[我来电是想问]一个还没送到的包裹。
请问您[手边有]快递单号吗？
有的，我慢慢[念给你听]。
谢谢，预计[最晚明天下午]送到。
今天最让你开心的是什么？
你希望学校做出哪些改变？
下一次旅行你想去哪儿？
说说一个让你自豪的项目吧。
你最喜欢家乡的哪个地方？为什么？
你喜欢自己学习还是小组学习？请说一个理由。
能麻烦你说慢一点吗？".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"zt",@"我能[改搭]早一點的車嗎？
下一班九點[一刻]發車。
改票要[另外收費]嗎？
不用，到驗票口[出示]這張票就好。
天熱的時候你[推薦]喝什麼？
騎自行車來的客人都很[喜歡]我們的冰茶。
能麻煩你[不加]糖嗎？
當然。您要內用還是[外帶]？
打擾一下，[去]美術館怎麼走？
坐這班公車，第三站[下車]。
我需要[轉乘公車]嗎？
不用，美術館就在車站正[對面]。
我想[借]這本書寫論文。
好的，這本書[下週五要還]。
如果時間不夠，可以線上[續借]嗎？
可以，[除非]有別人已經預約了。
你的聲音老是[斷斷續續]。
我先[插上]耳機。
好多了。你能[再講一遍]那些數字嗎？
好的。五月份銷售額[成長了]百分之十。
我用陳這個姓[訂了房]。
歡迎入住。您[比較喜歡]高樓層的房間嗎？
[可以的話]好呀。早餐幾點供應？
[七點到十點]，在樓下餐廳。
這週六有空一起[看場電影]嗎？
[恐怕]我得上班到六點。
七點在電影院見[怎麼樣]？
好呀。我會[提前]訂票。
這個職位的什麼地方[吸引]了你？
我[很想]和一個小型設計團隊合作。
能[舉個例子]，說說你喜歡做的專案嗎？
我參與把一家空置的店面[改成]了閱覽室。
這道湯裡[含有]乳製品嗎？
有的。我們還有一款[用橄欖油做的]番茄湯。
聽起來不錯。可以來[一小碗]嗎？
當然。我會[另外]配一些麵包。
[我來電是想問]一個還沒送到的包裹。
請問您[手邊有]包裹追蹤號碼嗎？
有的，我慢慢[念給你聽]。
謝謝，預計[最晚明天下午]送到。
今天最讓你開心的是什麼？
你希望學校做出哪些改變？
下一次旅行你想去哪裡？
說說一個讓你自豪的專案吧。
你最喜歡家鄉的哪個地方？為什麼？
你喜歡自己學習還是分組學習？請說一個理由。
能麻煩你說慢一點嗎？".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"ja",@"もう少し早い列車に[変更できますか]？
次の列車は九時[十五分]に出ます。
変更には[追加料金]がかかりますか？
いいえ、改札でこの切符を[見せて]ください。
暑い日には何が[おすすめ]ですか？
うちのアイスティーはサイクリストに[人気]ですよ。
砂糖[抜きで]お願いできますか？
もちろんです。店内でお召し上がりですか、それとも[お持ち帰り]ですか？
すみません、美術館へはどう[行けば]いいですか？
このバスに乗って、三つ目の停留所で[降りて]ください。
バスの[乗り換え]は必要ですか？
いいえ、美術館はバス停のすぐ[向かい]ですよ。
レポートを書くためにこの本を[借りたい]のですが。
はい、[返却期限]は来週の金曜日です。
時間が足りなければ、オンラインで[延長]できますか？
はい、ほかの方の予約が[入っていなければ]大丈夫です。
声が何度も[途切れます]。
ちょっとヘッドセットを[つなぎます]ね。
ずっとよくなりました。数字を[もう一度説明して]もらえますか？
はい。五月の売り上げは十パーセント[伸びました]。
陳という名前で[予約]しています。
いらっしゃいませ。上の階のお部屋を[ご希望]ですか？
はい、[できれば]。朝食は何時からですか？
階下の食堂で[七時から十時まで]です。
今週の土曜日、一緒に[映画を見に]行かない？
[あいにく]六時まで仕事なんだ。
じゃあ、七時に映画館で会うのは[どう]？
いいね。[前もって]チケットを取っておくよ。
この仕事のどんなところに[ひかれました]か？
少人数のデザインチームで[ぜひ]働いてみたいです。
楽しかったプロジェクトの[例を一つ]挙げてもらえますか？
空き店舗を読書室に[改装する]のを手伝いました。
このスープには乳製品が[入っています]か？
はい。オリーブオイル[で作った]トマトスープもあります。
いいですね。[小さめの器に一杯]いただけますか？
かしこまりました。パンも[別に]お持ちします。
まだ届いていない荷物について[お電話しました]。
追跡番号は[お手元に]ありますか？
はい、ゆっくり[読み上げます]ね。
ありがとうございます。[明日の午後までに]届く予定です。
今日は何が一番楽しかったですか？
学校のどんなところを変えたいですか？
次の旅行ではどこに行きたいですか？
自慢できるプロジェクトについて教えてください。
故郷で一番好きな場所はどこですか？その理由も教えてください。
一人で勉強するのと、みんなで勉強するのと、どちらが好きですか？理由を一つ教えてください。
もう少しゆっくり話していただけますか？".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"ko",@"좀 더 이른 기차로 [바꿀 수 있을까요]?
다음 기차는 아홉 시 [십오 분]에 출발합니다.
변경하면 [추가 요금]이 있나요?
아니요. 개찰구에서 이 표를 [보여] 주시면 됩니다.
더운 날에는 어떤 음료를 [추천하세요]?
저희 아이스티가 자전거를 타는 분들께 [인기]가 많아요.
설탕 [없이] 주실 수 있나요?
그럼요. 여기서 드실 건가요, [포장해] 드릴까요?
실례합니다. 미술관에 어떻게 [가면] 되나요?
이 버스를 타고 세 번째 정류장에서 [내리세요].
버스를 [갈아타야] 하나요?
아니요. 미술관은 정류장 바로 [맞은편]에 있어요.
과제를 쓰려고 이 책을 [빌리고] 싶어요.
네. [반납일]은 다음 주 금요일입니다.
시간이 더 필요하면 온라인으로 [연장]할 수 있나요?
네. 다른 분이 예약하지 [않았다면] 가능합니다.
목소리가 자꾸 [끊겨요].
제가 헤드셋을 [연결해] 볼게요.
훨씬 낫네요. 수치를 [다시 설명해] 주시겠어요?
네. 오월 매출이 십 퍼센트 [늘었습니다].
천이라는 이름으로 [예약]했어요.
어서 오세요. 높은 층의 방을 [선호하시나요]?
[가능하면] 좋겠어요. 아침 식사는 몇 시에 나오나요?
아래층 식당에서 [일곱 시부터 열 시까지]입니다.
이번 토요일에 같이 [영화 보러] 갈래?
[아쉽지만] 여섯 시까지 일해야 해.
일곱 시에 영화관에서 만나는 건 [어때]?
좋아. 내가 [미리] 표를 예매할게.
이 직무의 어떤 점에 [끌리셨나요]?
소규모 디자인 팀과 [꼭] 일해 보고 싶습니다.
즐겁게 참여한 프로젝트의 [예를 하나] 들어 주시겠어요?
빈 가게를 독서실로 [바꾸는] 일을 도왔습니다.
이 수프에 유제품이 [들어 있나요]?
네. 올리브유로 [만든] 토마토 수프도 있어요.
좋네요. [작은 그릇으로 하나] 주시겠어요?
물론이죠. 빵도 [따로] 가져다드릴게요.
아직 오지 않은 택배 때문에 [전화드렸어요].
혹시 운송장 번호가 [있으신가요]?
네. 천천히 [읽어 드릴게요].
감사합니다. [내일 오후까지] 도착할 예정입니다.
오늘 가장 즐거웠던 일은 무엇이었나요?
학교에서 어떤 점을 바꾸고 싶나요?
다음에는 어디로 여행을 가고 싶나요?
자랑스러운 프로젝트를 소개해 주세요.
고향에서 가장 좋아하는 장소는 어디인가요? 이유도 알려 주세요.
혼자 공부하는 게 좋아요, 여럿이 공부하는 게 좋아요? 이유를 하나 말해 주세요.
조금만 더 천천히 말씀해 주시겠어요?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
{"fr",@"Est-ce que je peux [changer] mon billet pour un train plus tôt ?
Le prochain part à neuf heures [et quart].
Y a-t-il un [supplément] pour le changement ?
Non, il suffit de [montrer] ce billet au contrôle.
Que me [conseillez]-vous quand il fait chaud ?
Notre thé glacé est [très apprécié] des cyclistes.
Je pourrais l'avoir [sans] sucre, s'il vous plaît ?
Bien sûr. Sur place ou [à emporter] ?
Excusez-moi, comment [aller] au musée des beaux-arts ?
Prenez ce bus et [descendez] au troisième arrêt.
Je dois [changer de bus] ?
Non, le musée est juste [en face de] l'arrêt.
Je voudrais [emprunter] ce livre pour ma dissertation.
Bien sûr. Il faut le [rendre] vendredi prochain.
Si j'ai besoin de plus de temps, je peux [prolonger] le prêt en ligne ?
Oui, [sauf si] quelqu'un d'autre l'a réservé.
Le son [se coupe] sans arrêt.
Je vais [brancher] mon casque.
C'est beaucoup mieux. Pourriez-vous [reprendre] les chiffres ?
Oui. En mai, les ventes ont [augmenté de] dix pour cent.
J'ai une [réservation] au nom de Chen.
Bienvenue. Vous [préférez] une chambre à un étage élevé ?
Oui, [si possible]. À quelle heure sert-on le petit déjeuner ?
[De sept heures à dix heures], dans la salle du bas.
Tu es libre pour [aller au cinéma] samedi ?
[J'ai bien peur] de devoir travailler jusqu'à six heures.
On se retrouve au cinéma à sept heures, [ça te va] ?
Parfait. Je prendrai les billets [à l'avance].
Qu'est-ce qui vous a [attiré] dans ce poste ?
[J'aimerais beaucoup] travailler avec une petite équipe de designers.
Pouvez-vous me donner [un exemple de] projet qui vous a plu ?
J'ai aidé à [transformer] une boutique vide en salle de lecture.
Cette soupe [contient]-elle des produits laitiers ?
Oui, mais nous avons aussi une soupe de tomates [préparée avec] de l'huile d'olive.
Ça me plaît. Je pourrais en avoir [un petit bol] ?
Bien sûr. Je vous apporterai du pain [à part].
[Je vous appelle au sujet d']un colis qui n'est pas arrivé.
Avez-vous le numéro de suivi [sous la main] ?
Oui, je vais vous le [lire à voix haute] lentement.
Merci. Il devrait arriver [d'ici demain après-midi].
Quel a été le meilleur moment de votre journée ?
Qu'aimeriez-vous changer dans votre école ?
Où aimeriez-vous partir pour votre prochain voyage ?
Parlez-moi d'un projet dont vous êtes fier.
Quel est votre endroit préféré dans votre ville natale et pourquoi ?
Préférez-vous étudier seul ou en groupe ? Donnez une raison.
Pourriez-vous parler un peu plus lentement ?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"de",@"Könnte ich auf einen früheren Zug [umbuchen]?
Der nächste fährt um [Viertel nach] neun.
Kostet die Umbuchung einen [Aufpreis]?
Nein, Sie müssen nur diese Fahrkarte am Eingang [vorzeigen].
Was [empfehlen] Sie an heißen Tagen?
Unser Eistee ist bei Radfahrern sehr [beliebt].
Könnte ich ihn bitte [ohne] Zucker haben?
Natürlich. Für hier oder [zum Mitnehmen]?
Entschuldigung, wie [komme] ich zum Kunstmuseum?
Nehmen Sie diesen Bus und [steigen] Sie an der dritten Haltestelle aus.
Muss ich den [Bus wechseln]?
Nein, das Museum liegt direkt [gegenüber] der Haltestelle.
Ich möchte dieses Buch für meinen Aufsatz [ausleihen].
Gern. Sie müssen es nächsten Freitag [zurückgeben].
Kann ich die Leihfrist online [verlängern], wenn ich mehr Zeit brauche?
Ja, [es sei denn], jemand hat es vorgemerkt.
Ihre Stimme [setzt ständig aus].
Ich werde mein Headset [anschließen].
Viel besser. Könnten Sie die Zahlen noch einmal [durchgehen]?
Klar. Im Mai ist der Umsatz [um] zehn Prozent gestiegen.
Ich habe eine [Reservierung] auf den Namen Chen.
Willkommen. Hätten Sie [lieber] ein Zimmer weiter oben?
Ja, [wenn möglich]. Wann gibt es Frühstück?
[Von sieben bis zehn] im Speisesaal unten.
Hast du diesen Samstag Zeit, [ins Kino zu gehen]?
[Ich fürchte], ich muss bis sechs arbeiten.
[Wie wäre es], wenn wir uns um sieben vor dem Kino treffen?
Klingt gut. Ich buche die Karten [im Voraus].
Was hat Sie an dieser Stelle [gereizt]?
Ich würde [sehr gern] mit einem kleinen Designteam arbeiten.
Könnten Sie mir [ein Beispiel für] ein Projekt nennen, das Ihnen Spaß gemacht hat?
Ich habe geholfen, einen leeren Laden in einen Lesesaal [umzuwandeln].
[Enthält] diese Suppe Milchprodukte?
Ja, aber wir haben auch eine [mit Olivenöl] zubereitete Tomatensuppe.
Das klingt gut. Könnte ich [eine kleine Schale] bekommen?
Natürlich. Ich bringe Ihnen etwas Brot [dazu].
[Ich rufe wegen] eines Pakets an, das noch nicht angekommen ist.
Haben Sie [zufällig] die Sendungsnummer zur Hand?
Ja, ich werde sie Ihnen langsam [vorlesen].
Danke. Es sollte [bis morgen Nachmittag] ankommen.
Was war heute Ihr schönster Moment?
Was würden Sie an Ihrer Schule ändern?
Wohin möchten Sie als Nächstes reisen?
Erzählen Sie von einem Projekt, auf das Sie stolz sind.
Welchen Ort in Ihrer Heimatstadt mögen Sie besonders und warum?
Lernen Sie lieber allein oder in einer Gruppe? Nennen Sie einen Grund.
Könnten Sie bitte etwas langsamer sprechen?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"es",@"¿Podría [cambiar] mi billete por uno para un tren más temprano?
El siguiente sale a las nueve [y cuarto].
¿Hay algún [cargo adicional] por el cambio?
No, solo tiene que [mostrar] este billete en la entrada.
¿Qué me [recomienda] para un día de calor?
Nuestro té helado es muy [popular entre] los ciclistas.
¿Me lo podría preparar [sin] azúcar, por favor?
Por supuesto. ¿Para tomar aquí o [para llevar]?
Disculpe, ¿cómo [llego] al museo de arte?
Tome este autobús y [bájese] en la tercera parada.
¿Tengo que [cambiar de autobús]?
No, el museo está justo [enfrente de] la parada.
Quisiera [sacar prestado] este libro para mi ensayo.
Claro. Tiene que [devolverlo] el próximo viernes.
Si necesito más tiempo, ¿puedo [renovar] el préstamo por internet?
Sí, [a menos que] otra persona lo haya reservado.
Se te [corta] la voz todo el tiempo.
Voy a [conectar] los auriculares.
Mucho mejor. ¿Podrías [repasar] las cifras otra vez?
Claro. Las ventas [subieron] un diez por ciento en mayo.
Tengo una [reserva] a nombre de Chen.
Bienvenido. ¿[Prefiere] una habitación en un piso alto?
Sí, [si es posible]. ¿A qué hora sirven el desayuno?
[De siete a diez], en el comedor de abajo.
¿Tienes tiempo para [ir al cine] este sábado?
[Me temo que] tengo que trabajar hasta las seis.
¿Qué te [parece] si quedamos en el cine a las siete?
Perfecto. Reservaré las entradas [con antelación].
¿Qué le [atrajo] de este puesto?
[Tengo muchas ganas de] trabajar con un equipo pequeño de diseño.
¿Puede darme [un ejemplo de] un proyecto que le haya gustado?
Ayudé a [convertir] una tienda vacía en una sala de lectura.
¿Esta sopa [contiene] lácteos?
Sí, pero también tenemos una sopa de tomate [hecha con] aceite de oliva.
Suena bien. ¿Podría traerme [un tazón pequeño]?
Por supuesto. Le traeré un poco de pan [aparte].
[Llamo por] un paquete que aún no ha llegado.
¿Tiene [a mano] el número de seguimiento?
Sí, se lo voy a [leer en voz alta] despacio.
Gracias. Debería llegar [a más tardar mañana por la tarde].
¿Cuál fue el mejor momento de tu día?
¿Qué cambiarías de tu escuela?
¿Adónde te gustaría ir en tu próximo viaje?
Háblame de un proyecto del que estés orgulloso.
¿Cuál es tu lugar favorito de tu ciudad natal y por qué?
¿Prefieres estudiar a solas o en grupo? Da una razón.
¿Podría hablar un poco más despacio, por favor?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"it",@"Potrei [cambiare] il biglietto e prendere un treno prima?
Il prossimo parte alle nove [e un quarto].
C'è un [supplemento] per il cambio?
No, basta [mostrare] questo biglietto all'ingresso.
Cosa mi [consiglia] quando fa caldo?
Il nostro tè freddo è molto [apprezzato] dai ciclisti.
Potrei averlo [senza] zucchero, per favore?
Certo. Lo beve qui o lo vuole [da portare via]?
Mi scusi, come [arrivo] al museo d'arte?
Prenda questo autobus e [scenda] alla terza fermata.
Devo [cambiare autobus]?
No, il museo è proprio [di fronte alla] fermata.
Vorrei [prendere in prestito] questo libro per il mio saggio.
Certo. Va [restituito] venerdì prossimo.
Se mi serve più tempo, posso [rinnovare] il prestito online?
Sì, [a meno che] qualcun altro non l'abbia prenotato.
La tua voce [va e viene].
Aspetta, provo a [collegare] le cuffie.
Molto meglio. Potresti [ripassare] i dati un'altra volta?
Certo. A maggio le vendite sono [aumentate del] dieci per cento.
Ho una [prenotazione] a nome Chen.
Benvenuto. [Preferisce] una camera a un piano alto?
Sì, [se possibile]. A che ora servite la colazione?
[Dalle sette alle dieci], nella sala al piano di sotto.
Sei libero per [andare al cinema] questo sabato?
[Temo di] dover lavorare fino alle sei.
[Che ne dici] di vederci al cinema alle sette?
Perfetto. Prenoto i biglietti [in anticipo].
Cosa l'ha [attirata] di questa posizione?
[Mi piacerebbe molto] lavorare con un piccolo gruppo di designer.
Può farmi [un esempio di] un progetto che le è piaciuto?
Ho contribuito a [trasformare] un negozio vuoto in una sala di lettura.
Questa zuppa [contiene] latticini?
Sì, ma abbiamo anche una zuppa di pomodoro [preparata con] olio d'oliva.
Ottimo. Posso averne [una ciotola piccola]?
Certo. Le porto anche del pane [a parte].
[Chiamo per] un pacco che non è ancora arrivato.
Ha [per caso] il numero di tracciamento?
Sì, glielo [leggo] lentamente.
Grazie. Dovrebbe arrivare [entro domani pomeriggio].
Qual è stato il momento più bello della tua giornata?
Che cosa cambieresti nella tua scuola?
Dove vorresti andare per il tuo prossimo viaggio?
Parlami di un progetto di cui vai fiero.
Qual è il tuo posto preferito nella tua città natale e perché?
Preferisci studiare da solo o in gruppo? Spiega il motivo.
Potrebbe parlare un po' più lentamente, per favore?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
{"pt",@"Posso [trocar] minha passagem por uma para um trem mais cedo?
O próximo sai às nove [e quinze].
Há alguma [taxa extra] pela troca?
Não, basta [mostrar] esta passagem na entrada.
O que você [recomenda] para um dia de calor?
Nosso chá gelado [faz sucesso] entre os ciclistas.
Pode ser [sem] açúcar, por favor?
Claro. É para tomar aqui ou [para viagem]?
Com licença, como [chego] ao museu de arte?
Pegue este ônibus e [desça] no terceiro ponto.
Preciso [trocar de ônibus]?
Não, o museu fica bem [em frente ao] ponto.
Queria [pegar emprestado] este livro para a minha redação.
Claro. É preciso [devolver] o livro na próxima sexta-feira.
Se precisar de mais tempo, posso [renovar] o empréstimo pela internet?
Sim, [a menos que] outra pessoa tenha reservado o livro.
Sua voz está [falhando] o tempo todo.
Deixe eu [conectar] meu fone de ouvido.
Bem melhor. Você poderia [revisar] os números mais uma vez?
Claro. As vendas [subiram] dez por cento em maio.
Tenho uma [reserva] em nome de Chen.
Boas-vindas! [Prefere] um quarto em um andar alto?
Sim, [se possível]. A que horas é servido o café da manhã?
[Das sete às dez], no salão do andar de baixo.
Você tem tempo para [ir ao cinema] neste sábado?
[Infelizmente], tenho que trabalhar até as seis.
[Que tal] nos encontrarmos no cinema às sete?
Combinado. Vou comprar os ingressos [com antecedência].
O que mais [chamou sua atenção] nesta vaga?
[Tenho muita vontade de] trabalhar com uma pequena equipe de design.
Pode me dar [um exemplo de] um projeto de que gostou?
Ajudei a [transformar] uma loja vazia em uma sala de leitura.
Esta sopa [contém] laticínios?
Sim, mas também temos uma sopa de tomate [feita com] azeite.
Parece ótima. Pode me trazer [uma tigela pequena]?
Claro. Vou trazer um pouco de pão [à parte].
[Estou ligando por causa de] um pacote que ainda não chegou.
Por acaso você tem o código de rastreamento [à mão]?
Sim, vou [ler em voz alta] devagar.
Obrigado. Deve chegar [até amanhã à tarde].
Qual foi o melhor momento do seu dia?
O que você mudaria na sua escola?
Aonde você gostaria de ir na próxima viagem?
Fale de um projeto do qual você se orgulha.
Qual é o seu lugar favorito na sua cidade natal e por quê?
Você prefere estudar por conta própria ou em grupo? Dê uma razão.
Poderia falar um pouco mais devagar, por favor?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"ru",@"Можно [поменять] билет на более ранний поезд?
Следующий отправляется в [четверть десятого].
За обмен нужна [доплата]?
Нет, просто [покажите] этот билет у турникета.
Что вы [посоветуете] в жаркий день?
Наш холодный чай очень [популярен] среди велосипедистов.
Можно мне [без] сахара, пожалуйста?
Конечно. Здесь или [с собой]?
Извините, как [добраться] до художественного музея?
Садитесь на этот автобус и [выйдите] на третьей остановке.
Нужно [пересаживаться] на другой автобус?
Нет, музей прямо [напротив] остановки.
Я хочу [взять] эту книгу для работы над эссе.
Конечно. Её нужно [вернуть] в следующую пятницу.
Если мне нужно больше времени, можно [продлить] срок через интернет?
Да, [если только] её уже не забронировал кто-то другой.
Ваш голос постоянно [пропадает].
Сейчас [подключу] гарнитуру.
Так гораздо лучше. Можете ещё раз [пройтись по] цифрам?
Конечно. В мае продажи [выросли на] десять процентов.
У меня [бронь] на фамилию Чэнь.
Добро пожаловать. Вы [предпочитаете] номер этажом повыше?
Да, [если можно]. Когда подают завтрак?
[С семи до десяти], в столовой внизу.
Можешь [сходить в кино] в эту субботу?
[Боюсь], мне придётся работать до шести.
[Как насчёт] того, чтобы встретиться у кинотеатра в семь?
Отлично. Я куплю билеты [заранее].
Что вас [привлекло] в этой должности?
Мне [очень хочется] работать с небольшой командой дизайнеров.
Можете привести [пример] проекта, который вам понравился?
Я помогал [превратить] пустой магазин в читальный зал.
Этот суп [содержит] молочные продукты?
Да, но у нас есть и томатный суп, [приготовленный на] оливковом масле.
Отлично. Можно мне [небольшую тарелку]?
Конечно. Я принесу хлеб [отдельно].
[Я звоню по поводу] посылки, которая ещё не пришла.
Номер для отслеживания у вас [под рукой]?
Да, сейчас я его медленно [прочитаю вслух].
Спасибо. Посылка должна прийти [к завтрашнему дню после обеда].
Что вам сегодня понравилось больше всего?
Что бы вы изменили в своей школе?
Куда вы хотите поехать в следующий раз?
Расскажите о проекте, которым вы гордитесь.
Какое место в родном городе вы любите больше всего и почему?
Вы предпочитаете учиться самостоятельно или в группе? Назовите одну причину.
Вы не могли бы говорить немного медленнее?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"uk",@"Чи можна [обміняти] квиток на раніший потяг?
Наступний відправляється о дев’ятій [п’ятнадцять].
За обмін потрібна [доплата]?
Ні, просто [покажіть] цей квиток на вході.
Що ви [порадите] у спекотний день?
Наш холодний чай дуже [популярний] серед велосипедистів.
Можна мені [без] цукру, будь ласка?
Звичайно. Тут чи [із собою]?
Перепрошую, як [дістатися] до художнього музею?
Сідайте на цей автобус і [виходьте] на третій зупинці.
Мені треба [пересідати] на інший автобус?
Ні, музей просто [навпроти] зупинки.
Я хочу [взяти] цю книжку для роботи над есе.
Звісно. Її потрібно [повернути] наступної п’ятниці.
Якщо мені знадобиться більше часу, можна [продовжити] термін онлайн?
Так, [якщо тільки] її не замовив хтось інший.
Ваш голос постійно [зникає].
Зараз [під’єднаю] гарнітуру.
Так значно краще. Можете ще раз [пояснити] ці цифри?
Звичайно. У травні продажі [зросли на] десять відсотків.
У мене є [бронювання] на прізвище Чень.
Ласкаво просимо. Ви [віддаєте перевагу] номеру на вищому поверсі?
Так, [якщо можна]. Коли подають сніданок?
[Із сьомої до десятої], у їдальні внизу.
Можеш [сходити в кіно] цієї суботи?
[Боюся], мені доведеться працювати до шостої.
[Як щодо] того, щоб зустрітися біля кінотеатру о сьомій?
Чудово. Я куплю квитки [заздалегідь].
Що вас [привабило] в цій посаді?
Мені [дуже хочеться] працювати з невеликою командою дизайнерів.
Можете навести [приклад] проєкту, який вам сподобався?
Я допомагав [перетворити] порожню крамницю на читальну залу.
Цей суп [містить] молочні продукти?
Так, але ми маємо і томатний суп, [приготований на] оливковій олії.
Чудово. Можна мені [маленьку миску]?
Звичайно. Хліб принесу [окремо].
[Я телефоную щодо] посилки, яка ще не надійшла.
У вас [під рукою] є номер для відстеження?
Так, я повільно [прочитаю] його вголос.
Дякую. Посилка має надійти [завтра до другої половини дня].
Що вам сьогодні сподобалося найбільше?
Що б ви змінили у своїй школі?
Куди хочете поїхати наступного разу?
Розкажіть про проєкт, яким пишаєтеся.
Яке ваше улюблене місце в рідному місті й чому?
Ви волієте вчитися самостійно чи в групі? Назвіть одну причину.
Ви не могли б говорити трохи повільніше?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"nl",@"Kan ik mijn kaartje [omboeken] naar een eerdere trein?
De volgende vertrekt om [kwart over] negen.
Zijn er [extra kosten] voor de wijziging?
Nee, u hoeft dit kaartje alleen bij het poortje te [laten zien].
Wat [raadt] u aan op een warme dag?
Onze ijsthee is erg [populair bij] fietsers.
Mag ik hem [zonder] suiker, alstublieft?
Natuurlijk. Voor hier of [om mee te nemen]?
Pardon, hoe [kom ik bij] het kunstmuseum?
Neem deze bus en [stap uit] bij de derde halte.
Moet ik [overstappen] op een andere bus?
Nee, het museum ligt pal [tegenover] de halte.
Ik wil dit boek graag [lenen] voor mijn opstel.
Prima. U moet het volgende vrijdag [terugbrengen].
Kan ik de leentermijn online [verlengen] als ik meer tijd nodig heb?
Ja, [tenzij] iemand anders het boek heeft gereserveerd.
Je stem [valt steeds weg].
Ik zal mijn headset [aansluiten].
Dat is veel beter. Kun je de cijfers nog eens [doornemen]?
Natuurlijk. De omzet is in mei met tien procent [gestegen].
Ik heb een [reservering] op naam van Chen.
Welkom. Heeft u [liever] een kamer op een hogere verdieping?
Ja, [als het kan]. Hoe laat is het ontbijt?
[Van zeven tot tien] in de eetzaal beneden.
Heb je zaterdag tijd om [naar de film] te gaan?
[Ik ben bang dat] ik tot zes uur moet werken.
[Wat dacht je ervan] om om zeven uur bij de bioscoop af te spreken?
Goed idee. Ik koop de kaartjes [van tevoren].
Wat [sprak u aan] in deze functie?
Ik zou [heel graag] met een klein ontwerpteam werken.
Kunt u een [voorbeeld] geven van een project dat u leuk vond?
Ik heb geholpen een lege winkel [om te bouwen] tot leeszaal.
[Bevat] deze soep zuivelproducten?
Ja, maar we hebben ook tomatensoep [gemaakt met] olijfolie.
Dat klinkt goed. Mag ik [een kleine kom]?
Zeker. Ik geef er wat brood [apart] bij.
[Ik bel over] een pakket dat nog niet is aangekomen.
Heeft u het volgnummer [bij de hand]?
Ja, ik zal het langzaam [voorlezen].
Dank u. Het zou [uiterlijk morgenmiddag] moeten aankomen.
Wat was het leukste moment van je dag?
Wat zou je op je school veranderen?
Waar wil je de volgende keer naartoe reizen?
Vertel eens over een project waar je trots op bent.
Wat is je favoriete plek in je geboortestad en waarom?
Studeer je liever alleen of in een groep? Noem één reden.
Zou u iets langzamer kunnen praten?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
{"tr",@"Biletimi daha erken bir trenle [değiştirebilir miyim]?
Sıradaki tren dokuzu [çeyrek geçe] kalkıyor.
Değişiklik için [ek ücret] var mı?
Hayır, girişte bu bileti [göstermeniz] yeterli.
Sıcak bir günde ne [önerirsiniz]?
Bisikletçiler buzlu çayımızı [çok seviyor].
[Şekersiz] alabilir miyim lütfen?
Tabii. Burada mı içeceksiniz, [paket] mi olsun?
Affedersiniz, sanat müzesine nasıl [gidebilirim]?
Bu otobüse binin ve üçüncü durakta [inin].
Başka bir otobüse [aktarma yapmam] gerekiyor mu?
Hayır, müze durağın tam [karşısında].
Ödevim için bu kitabı [ödünç almak] istiyorum.
Tabii. Gelecek cuma [iade etmeniz] gerekiyor.
Daha fazla zaman gerekirse süreyi internetten [uzatabilir miyim]?
Evet, başkası [ayırtmadıysa] uzatabilirsiniz.
Sesiniz sürekli [kesiliyor].
Kulaklığımı [takayım].
Şimdi çok daha iyi. Rakamların üzerinden tekrar [geçebilir misiniz]?
Tabii. Mayıs ayında satışlar yüzde on [arttı].
Chen adına bir [rezervasyonum] var.
Hoş geldiniz. Üst katlarda bir oda [tercih eder misiniz]?
Evet, [mümkünse]. Kahvaltı saat kaçta servis ediliyor?
Aşağıdaki yemek salonunda [yediden ona kadar].
Bu cumartesi [sinemaya gitmek] için vaktin var mı?
[Korkarım] altıya kadar çalışmam gerekiyor.
Yedide sinemada buluşmaya [ne dersin]?
Harika. Biletleri [önceden] alırım.
Bu pozisyonun hangi yönü [ilginizi çekti]?
Küçük bir tasarım ekibiyle çalışmayı [çok istiyorum].
Keyif aldığınız bir projeye [örnek] verebilir misiniz?
Boş bir dükkânın okuma salonuna [dönüştürülmesine] yardım ettim.
Bu çorba süt ürünü [içeriyor mu]?
Evet, ama zeytinyağıyla [yapılmış] domates çorbamız da var.
Kulağa güzel geliyor. [Küçük bir kâse] alabilir miyim?
Elbette. [Yanında] biraz ekmek getireyim.
Henüz gelmeyen bir paket [için arıyorum].
Takip numarası [elinizde] mi acaba?
Evet, yavaşça [okuyayım].
Teşekkürler. [Yarın öğleden sonraya kadar] elinizde olur.
Bugün en güzel anınız neydi?
Okulunuzda neyi değiştirirdiniz?
Bir sonraki seyahatinizde nereye gitmek istersiniz?
Gurur duyduğunuz bir projeyi anlatır mısınız?
Memleketinizde en sevdiğiniz yer neresi ve neden?
Yalnız mı yoksa grupla mı çalışmayı tercih edersiniz? Bir neden söyleyin.
Biraz daha yavaş konuşabilir misiniz?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
            {"pl",@"Czy mogę [zmienić] bilet na wcześniejszy pociąg?
Następny odjeżdża o dziewiątej [piętnaście].
Czy za zmianę jest [dodatkowa opłata]?
Nie, wystarczy [pokazać] ten bilet przy bramce.
Co pan [poleca] na upalny dzień?
Nasza mrożona herbata [cieszy się popularnością] wśród rowerzystów.
Czy mogę prosić [bez] cukru?
Oczywiście. Na miejscu czy [na wynos]?
Przepraszam, jak [dojechać] do muzeum sztuki?
Proszę wsiąść do tego autobusu i [wysiąść] na trzecim przystanku.
Czy muszę się [przesiadać] do innego autobusu?
Nie, muzeum jest dokładnie [naprzeciwko] przystanku.
Chcę [wypożyczyć] tę książkę do pracy pisemnej.
Oczywiście. [Termin zwrotu] mija w przyszły piątek.
Czy mogę [przedłużyć] wypożyczenie przez internet, jeśli zabraknie mi czasu?
Tak, [chyba że] ktoś inny ją zarezerwował.
Głos co chwilę [zanika].
Chwileczkę, [podłączę] słuchawki.
Teraz jest znacznie lepiej. Czy możemy jeszcze raz [omówić] te liczby?
Pewnie. W maju sprzedaż [wzrosła o] dziesięć procent.
Mam [rezerwację] na nazwisko Chen.
Witamy. Czy [woli] pani pokój na wyższym piętrze?
Tak, [jeśli można]. O której podajecie śniadanie?
[Od siódmej do dziesiątej] w jadalni na dole.
Masz czas, żeby [pójść do kina] w tę sobotę?
[Obawiam się], że muszę pracować do szóstej.
[A może] spotkamy się przy kinie o siódmej?
Świetnie. Zarezerwuję bilety [z wyprzedzeniem].
Co pana [zainteresowało] w tej ofercie pracy?
[Bardzo chcę] pracować z małym zespołem projektowym.
Czy może pan podać [przykład] projektu, który sprawił panu przyjemność?
Pomagałem [przekształcić] pusty sklep w czytelnię.
Czy ta zupa [zawiera] nabiał?
Tak, ale mamy też zupę pomidorową [przygotowaną z] oliwą.
Brzmi świetnie. Czy mogę prosić o [małą miseczkę]?
Oczywiście. Podam też trochę chleba [osobno].
[Dzwonię w sprawie] przesyłki, która jeszcze nie dotarła.
Czy ma pani [pod ręką] numer przesyłki?
Tak, zaraz powoli [przeczytam] go na głos.
Dziękuję. Przesyłka powinna dotrzeć [najpóźniej jutro po południu].
Co było dzisiaj najlepszą częścią twojego dnia?
Co chcesz zmienić w swojej szkole?
Dokąd chcesz pojechać w następną podróż?
Opowiedz o projekcie, z którego odczuwasz dumę.
Jakie jest twoje ulubione miejsce w rodzinnym mieście i dlaczego?
Wolisz uczyć się samodzielnie czy w grupie? Podaj jeden powód.
Czy może pan mówić trochę wolniej?".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)},
        };
        static readonly string[] prompts={
            "What was the best part of your day?",
            "What would you change about your school?",
            "Where would you like to go on your next trip?",
            "Tell me about a project you're proud of.",
            "What is your favorite place in your hometown, and why?",
            "Do you prefer studying alone or with a group? Give one reason.",
            "Would you mind speaking a little more slowly?"
        };
        internal static string Prompt(string language,int number){
            return language=="en"?prompts[number]:texts[language][40+number];
        }
        static string Term(Lesson item,string language){
            return texts[language][item.SceneIndex];
        }
        internal static string Focus(Lesson item,string language){
            if(language=="en")return item.Answer;
            string line=Term(item,language);
            int start=line.IndexOf('[')+1;
            return line.Substring(start,line.IndexOf(']')-start);
        }
        internal static string Sentence(Lesson item,string language){
            if(language=="en")return item.Full;
            return Term(item,language).Replace("[","").Replace("]","");
        }
        internal static SpokenLine Pair(Lesson item,string a,string b){
            return new SpokenLine{From=a,To=b,heard=Sentence(item,a),translated=Sentence(item,b),Side=3};
        }
    }
}
