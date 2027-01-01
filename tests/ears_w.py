# SPDX-License-Identifier: GPL-3.0-only
import os,sys,base64,wave,re,json,difflib,unicodedata
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(root/'src'),str(root/'tests')]
import voice,say,translate
from reader_v import samples
model=voice.Recognizer(True)
def clean(s):return re.sub(r'[^\w]','',translate.cn_locale(unicodedata.normalize("NFKC",s).casefold(),'zh'))
def verify(id,wav,sr,lang,txt):
 a=wav.astype('float32')/32768
 a=np.interp(np.arange(0,len(a),sr/16000.),np.arange(len(a)),a).astype('float32')
 a=np.pad(a,(1600,4000))
 heard=model.infer(a,lang,live=True)
 value=round(difflib.SequenceMatcher(None,clean(txt),clean(heard)).ratio(),3)
 print(id,lang,value,txt,heard,sep='\t',flush=True)
if sys.argv[1]=='wav':
 for p in sorted(Path.cwd().glob('*.wav')):
  lang=re.search('-(..)',p.stem)[1] if not p.name.startswith('speed') else 'en'
  if lang not in voice.LANGS:lang='zh'
  with wave.open(str(p),'rb') as r:verify(p.stem,np.frombuffer(r.readframes(r.getnframes()),'<i2'),r.getframerate(),lang,'')
elif sys.argv[1]=='bank':
 path=say.MANDARIN/'dialogue'
 a=np.memmap(path/'takes.pcm',dtype='<i2',mode='r')
 for idx,(txt,takes) in enumerate(json.loads((path/'lines.json').read_text(encoding='utf8')).items()):
  for pos,(ix,n) in enumerate(takes):verify('zh-%d-%d'%(idx,pos),a[ix:ix+n],24000,'zh',txt)
elif sys.argv[1] in ('en','en-other'):
 for idx,txt in enumerate(samples()):
  actor=idx%2 if sys.argv[1]=='en' else 1-idx%2
  result=say.synthesize(txt,'en',actor,1)
  verify('en-%d-%d'%(idx,actor),np.frombuffer(base64.b64decode(result['audio']),'<i2'),result['rate'],'en',txt)
