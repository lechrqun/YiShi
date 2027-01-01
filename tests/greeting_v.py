# SPDX-License-Identifier: GPL-3.0-only
"""Check the speech-only repair and canonical short reply with no models or devices."""
import os, sys, types
from pathlib import Path
from unittest.mock import patch

os.environ.update(YISHI_LEAN="1", YISHI_THREADS="1", YISHI_CUDA_PREFETCH="0")
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"))
with patch.dict(sys.modules,{"ctranslate2":types.ModuleType("ctranslate2"),
                             "sentencepiece":types.ModuleType("sentencepiece")}):
    import translate as t

def run():
    wishes=[
        ("zh","元蛋快乐","元旦快乐","Happy New Year!"),
        ("zh","原蛋快乐！","元旦快乐！","Happy New Year!"),
        ("zh","元丹快乐啊。","元旦快乐啊。","Happy New Year!"),
        ("zh","圆蛋快乐","元旦快乐","Happy New Year!"),
        ("zh","祝你原蛋快乐","祝你元旦快乐","Happy New Year to you!"),
        ("zh","祝大家元蛋快乐！","祝大家元旦快乐！","Happy New Year, everyone!"),
        ("zh","我祝你元蛋快乐。","我祝你元旦快乐。","Happy New Year to you!"),
        ("zh","元  蛋 快 乐！","元旦快乐！","Happy New Year!"),
        ("zh","提前祝你元蛋快乐","提前祝你元旦快乐","Happy New Year to you in advance!"),
        ("zh","也祝你原旦快乐呀","也祝你元旦快乐呀","Happy New Year to you too!"),
        ("zh","元旦快乐","元旦快乐","Happy New Year!"),
        ("zh","新年快乐！","新年快乐！","Happy New Year!"),
        ("zt","元蛋快樂！","元旦快樂！","Happy New Year!"),
        ("zt","祝你和家人圓蛋快樂！","祝你和家人元旦快樂！","Happy New Year to you and your family!"),
        ("zt","祝你們元蛋快樂","祝你們元旦快樂","Happy New Year to you all!"),
    ]
    for lang,text,clean,english in wishes:
        corrected=t.normalize_greeting(text,lang)
        assert corrected==clean and t.normalize_greeting(corrected,lang)==clean,(text,corrected,clean)
        assert t.quick_reply(corrected,lang,"en")==english,(text,t.quick_reply(corrected,lang,"en"),english)
    print("PASS",len(wishes),"Mandarin and Traditional greetings, including audience and timing")
    assert t.normalize_greeting("你好。原蛋快乐！再见。","zh")=="你好。元旦快乐！再见。"
    assert t.normalize_greeting(" 元 旦 快乐呀！  ","zh")==" 元旦快乐呀！  "
    keep=["鸡蛋快乐","今天买鸡蛋","原单快乐","原单包裹","原蛋","元蛋","这颗圆蛋很可爱","他叫元蛋快乐",
          "祝原蛋快乐","原蛋，快乐一点","我们叫她原蛋","元旦放假几天","元蛋放假几天","元旦快乐吗？",
          "元旦快乐是贺卡内容","他说原蛋快乐","说明书写的是“元蛋快乐”","/原蛋快乐","原蛋快乐.jpg",
          "元蛋快乐@sample","你说元蛋快乐，是真的吗","1234","一二三","谢谢你","明天见"]
    for text in keep:
        assert t.normalize_greeting(text,"zh")==text,text
    for lang in set(t.DIALOG_LANGS)-{"zh"}:
        assert t.normalize_greeting("元蛋快乐",lang)=="元蛋快乐"
        assert t.quick_reply("元旦快乐","zh",lang),lang
    assert not t.quick_reply("元蛋快乐","zh","en")
    assert t.quick_reply("Happy New Year!","en","zh")=="新年快乐！"
    assert t.quick_reply("Happy New Year!","en","zt")=="新年快樂！"
    print("PASS",len(keep),"negative cases, isolated speech channel, 13 target languages and reverse greetings")
if __name__=="__main__":run()
