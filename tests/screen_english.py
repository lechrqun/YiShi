# SPDX-License-Identifier: GPL-3.0-only
"""Run with the offline engine's interpreter and the installed English pair."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'src'))
import translate as t
def main():
    local=t.Local()
    tests=[
        ("To Him be the glory forever",("荣耀","永远","归于他")),
        ("Glory be to God!",("荣耀","上帝")),
        ("It's mucus.",("黏液",)),
        ("That is only blood.",("只是血",)),
        ("I get that too.",("我也会这样",)),
        ("It's mucus.after I wash my nose I get that too.",("黏液","我清洗鼻子后也会这样")),
        ("I get that too when I run.",("跑步时也会这样",)),
        ("When I exercise, I get that too.",("运动时也会这样",)),
        ("I get that too after I thoroughly clean my teeth.",("彻底清洗牙齿后也会这样",)),
        ("I get that too when I drink coffee.",("咖啡","同样")),
        ("They already had a load in them.",("他们体内","已经")),
        ('We just hit 25K followers!', ('2.5 万','粉丝')),
        ('I have 2.5M subscribers.', ('250 万','订阅者')),
        ('I paid $20K for my subscription.', ('2 万美元','订阅')),
        ('I sent @Taylor a DM. Please check your email.', ('@Taylor','私信','邮件')),
        ('Anthropic released a new version of Claude.', ('Anthropic','Claude','新版本')),
        ('I spent £55K on this car.', ('5.5 万英镑','车')),
        ('This post has 50k views.', ('5 万次浏览',)),
        ('I got 25K likes and 16K shares.', ('2.5 万个赞','1.6 万次分享')),
        ('It costs $29.99.', ('$29.99',)),
        ('You saved 10% on your order.', ('10%','省')),
        ("Let's get them 1.25M subscribers, shall we?",('125 万订阅者','他们')),
        ('I can pay $1OOk. Did you get the message?', ('$1OOk','收到')),
        ('Meet @charlie at noon.', ('@charlie','中午')),
        ('Oh i see', ('原来如此',)),
        ('Grok', ()),
        ('support@example.org', ()),
        ("I wish I had 8K likes.",('8000个赞',)),
        ('They refused to refund the €12k I paid for Gemini for school.',('他们','1.2 万欧元','Gemini','学习')),
        ('They decided to block AI tools before we paid.',('我们付款前','AI 工具')),
        ('Open the settings.', ('设置',)),
    ]
    texts=[x for x,_ in tests]
    warm=t._screen_english(local,texts,"zh",False)
    actual=t._screen_english(local,texts,"zh",True)
    assert all(a is None or a==b for a,b in zip(warm,actual))
    assert t._screen_english(local,texts[::-1],"zh",False)==actual[::-1]
    for (src,want),out in zip(tests,actual):
        assert (not out if not want else all(x in out for x in want)),(src,out)
        assert '97103' not in out and not out.endswith('。。'),out
    print('PASS',len(tests),'English screen cases, mixed units, sentence boundaries and cached results')
    ctl=t._screen_clean
    assert ctl('At $1Ok, not $200k')=='At $1Ok, not $200k'
    assert ctl('$10Ok and $1o0k')=='$100k and $100k'
    assert ctl('Al is my friend.')=='Al is my friend.'
    assert ctl('Al research and Al tools')=='AI research and AI tools'
    assert t._fact_value('4K')=='4000' and not t._SCREEN_FACT.search("buy a 4K display")
    assert t._magnitude('1.2B')=='12 亿'
    assert t._screen_english(local,['They have 7k followers.'],'zt',True)[0].find('粉絲')>=0
    class Lost(t.Local):
        def model(self,name):return self
        def translate(self,strings,b):return ['没有了。' for s in strings]
    assert t._screen_english(Lost(),['There are 120k views.'],'zh',True)==['']
    assert not t.keep_facts('It costs $200.','费用是$100。')
    print('PASS ambiguous OCR, literal model names, Traditional Chinese and missing number protection')
    assert not t._screen_polish("It's a battery.","是电池感觉很糟 It's a battery.","zh")
    assert t._screen_polish("Try GPT.","试试 GPT。","zh")
    assert not t._network_phrase("I get that too if I subscribe.")
    assert not t._reply_sense("He had a load in the truck already.","sperm")
    assert t._screen_rewrite("I get that too when I pay.").startswith("I get that")
    # Screen proximity exists only on lookup. The same string in separate
    # columns and the next frame must not inherit a cached slang meaning.
    import bridge
    def nearby(lines,rows):
        req=bridge.checked(dict(cmd="lookup",screen=True,src="en",dst="zh",texts=lines,screenRows=rows))
        return bridge.do(req,None)["values"]
    phrase="An earlier deposit!"
    a="He had a load in him already."
    b="It’s mucus. After I do a deep cleansing of my anus I get that too."
    bank="Log in to your bank account."
    rent="Ask the landlord about this lease."
    rows=[[32,100,18],[590,100,18],[32,240,18],[590,250,18],[33,720,18]]
    result=nearby([a,bank,b,phrase,phrase],rows)
    assert result[0]=="他体内已经有精液了。" and result[4]=="是之前留下的精液！",result
    assert result[2]=="这是黏液。我彻底清洗肛门后也会这样。",result
    assert "存入" in result[3] and "精液" not in result[3],result
    assert "押金" in nearby([rent,phrase],rows[1::2])[1]
    for other in ([[600,220,18],[32,230,18]],[[32,100,18],[32,950,18]]):
        assert "精液" not in nearby([b,a],other)[1]
    assert "精液" not in nearby([a],rows[:1])[0]
    assert "精液" not in nearby([a,b+" The patient saw a doctor."],rows[:3:2])[0]
    assert "精液" not in t._screen_english(local,[phrase],"zh",True)[0]
    assert not t._reply_sense(phrase,"deposits of ore in sediment")
    assert not t._reply_sense(phrase,"")
    for invalid in ([[-1,0,20]],[[20,20,0]],[[0,0,True]],[[0,0]],[[20,20,14],[0,0,21]]):
        try:nearby([a],invalid)
        except ValueError:pass
        else:raise AssertionError(invalid)
    print("PASS context, column separation, no cross-frame slang, banking, rent, unfounded echoes and row validation")
if __name__=='__main__':main()
