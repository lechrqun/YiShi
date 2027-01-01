# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Small offline PP-OCR recognizers for scripts not installed in Windows."""
import os,sys
import zlib
from collections import OrderedDict
from pathlib import Path
from translate import SPLIT, assets
import cv2
import numpy as np
import onnxruntime as ort

cv2.setNumThreads(2)
cv2.ocl.setUseOpenCL(False)
ort.set_default_logger_severity(3)
ROOT=Path(sys.executable).resolve().parent.parent/"models"/"ocr"
REC={"ja":"v6/rec/small","zh":"v6/rec/small","zt":"v6/rec/small",
     "ko":"rec/korean","ru":"rec/eslav","uk":"rec/eslav","en":"v2/rec/en_mobile"}
def session(path):
    opts=ort.SessionOptions()
    opts.log_severity_level=3
    opts.intra_op_num_threads=min(8,max(2,(os.cpu_count() or 4)//2))
    opts.inter_op_num_threads=1
    opts.add_session_config_entry("session.intra_op.allow_spinning","0")
    opts.add_session_config_entry("session.inter_op.allow_spinning","0")
    opts.enable_mem_pattern=True
    opts.enable_cpu_mem_arena=True
    opts.add_session_config_entry("session.use_env_allocators","0")
    return ort.InferenceSession(str(path),opts,providers=["CPUExecutionProvider"])

class Reader:
    def __init__(self):
        self.det=None
        self.rec=None
        self.name=None
        self.cache=OrderedDict()
        self.lut=np.stack([(np.arange(256,dtype=np.float32)/255.-m)/s for m,s in
                          zip([.485,.456,.406],[.229,.224,.225])],axis=1)
    def prepare(self,lang):
        folder=REC.get(lang,"rec/latin")
        if not self.det:
            self.det=session(ROOT/"v6/det/tiny/model.onnx")
        if self.name!=folder:
            self.rec=None
            self.cache.clear()
            script={"en":"en","zh":"cjk","zt":"cjk","ja":"cjk","ko":"ko","ru":"eslav","uk":"eslav"}.get(lang,"latin")
            base=assets("ocr-"+script) if SPLIT else ROOT/folder
            self.rec=session(base/"model.onnx")
            chars=(base/"dict.txt").read_text(encoding="utf-8-sig").splitlines()
            n=self.rec.get_outputs()[0].shape[-1]
            if len(chars)==n-2: chars=[""]+chars+[" "]
            elif len(chars)==n-1: chars=[""]+chars
            if len(chars)!=n:raise ValueError("OCR character table")
            self.chars=chars
            self.name=folder
    def detect(self,im,precise):
        h,w=im.shape[:2]
        limit=1888 if precise else 1376
        factor=min(limit/max(h,w),1.55 if max(w,h)<1024 else 1.12)
        nw,nh=[max(32,round(p*factor/32)*32) for p in (w,h)]
        scaled=cv2.resize(im,(nw,nh),interpolation=cv2.INTER_LINEAR)
        buf=np.empty((1,3,nh,nw),np.float32)
        for i in range(3):
            cv2.LUT(scaled[:,:,i],np.ascontiguousarray(self.lut[:,i]),dst=buf[0,i])
        prob=self.det.run(None,{"x":buf})[0][0,0]
        mask=cv2.threshold(prob,.23,255,cv2.THRESH_BINARY)[1].astype("uint8")
        contours=cv2.findContours(mask,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)[-2]
        boxes=[]
        rx=w/prob.shape[1]; ry=h/prob.shape[0]
        for c in contours:
            x,y,ww,hh=cv2.boundingRect(c)
            if ww<3 or hh<3 or hh>ww*2.65 or ww*hh<15:continue
            area=cv2.contourArea(c)
            if area<8:continue
            score=cv2.mean(prob[y:y+hh,x:x+ww],mask[y:y+hh,x:x+ww])[0]
            if score<.45:continue
            d=min(hh*.64,max(1.25,1.36*area/max(1,cv2.arcLength(c,True))))
            l=max(0,round((x-d)*rx))
            t=max(0,round((y-d)*ry))
            r=min(w,round((x+ww+d)*rx))
            b=min(h,round((y+hh+d)*ry))
            if b-t<7 or r-l<6:continue
            boxes.append((l,t,r,b))
        return sorted(boxes,key=lambda b:(b[1],b[0]))[:420]
    def infer(self,im,entries):
        n=len(entries)
        width=max(48,((max(x[0] for x in entries)+15)//16)*16)
        buf=np.zeros((n,3,48,width),np.float32)
        for k,(cw,box,key) in enumerate(entries):
            x,y,r,b=box
            crop=cv2.resize(im[y:b,x:r],(cw,48),interpolation=cv2.INTER_LINEAR)
            buf[k,:,:,:cw]=crop.transpose(2,0,1)
        buf-=127.5
        buf*=1/127.5
        for k,(cw,box,key) in enumerate(entries):buf[k,:,:,cw:]=0
        pred=self.rec.run(None,{"x":buf})[0]
        indices=np.argmax(pred,axis=2)
        for k,(cw,box,key) in enumerate(entries):
            ids=indices[k]
            keep=(ids!=0)&np.r_[True,ids[1:]!=ids[:-1]]
            score=float(pred[k,keep,ids[keep]].mean()) if keep.any() else 0.
            text=''.join(self.chars[i] for i in ids[keep]).strip()
            if score<.68 or not text or (len(text)<=2 and score<.75):text=''
            self.cache[key]=(text,score)
    def read(self,raw,w,h,lang,precise=False):
        self.prepare(lang)
        im=cv2.cvtColor(np.frombuffer(raw,dtype=np.uint8).reshape(h,w,4),cv2.COLOR_BGRA2BGR)
        boxes=self.detect(im,precise)
        work=[];todo=[]
        for box in boxes:
            x,y,r,b=box
            key=(r-x,b-y,zlib.crc32(np.ascontiguousarray(im[y:b,x:r])))
            work.append((box,key))
            if key not in self.cache:
                cw=max(16,min(2048,round((r-x)*48/(b-y))))
                todo.append((cw,box,key))
            else:self.cache.move_to_end(key)
        todo.sort()
        i=0
        while i<len(todo):
            # Limit the width/batch product for recognizers with a large CJK alphabet.
            max_pixels=1600 if self.name in ("rec/korean","v6/rec/small") else 4200
            j=i+1
            while j<len(todo) and j-i<10 and (j-i+1)*todo[j][0]<=max_pixels and todo[j][0]<todo[i][0]*1.7:j+=1
            self.infer(im,todo[i:j])
            i=j
        rows=[]
        for (x,y,r,b),key in work:
            text,score=self.cache.get(key,('',0.0))
            if not text:continue
            trim=max(0,round(.13*(b-y)))
            side=min(trim,max(0,int(.08*(r-x))))
            rows.append({"x":x+side,"y":y+trim,"w":r-x-2*side,"h":b-y-2*trim,"text":text,"confidence":round(score,4)})
        while len(self.cache)>1400:self.cache.popitem(last=False)
        return rows
