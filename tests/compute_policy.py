# SPDX-License-Identifier: GPL-3.0-only
"""Run with YiShi's bundled interpreter and -B, no device access."""
import sys, os
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"src"))
import translate as t
import natural_zh

os.environ.pop("YISHI_CUDA_DIR", None)
assert t._cuda_index(1024) is None
os.environ["YISHI_CUDA_DIR"] = "dummy"
t._cuda_cards=[]
assert t._cuda_index(1024) is None
t._cuda_cards=[(0, "A"),(1, "B")]
natural_zh.nvidia_free=lambda:{"A":700,"B":1700}
assert t._cuda_index(2304) is None and t._cuda_index(1536)==1
natural_zh.nvidia_free=lambda:{}
assert t._cuda_index(1024) is None
natural_zh.nvidia_free=lambda:{"B":5000}

class Model:
    def __init__(self,root,device,compute_type,**kw):
        self.gpu=device=="cuda"
        if self.gpu:
            assert compute_type=="int8_float32" and kw['device_index']==1
            if root=='bad':raise RuntimeError("driver unavailable")
        else:
            assert compute_type=="int8"
    def translate_batch(self, data, **kw):
        if self.gpu:raise RuntimeError("memory pressure")
        return data
    def encode(self, audio):
        return ("gpu" if self.gpu else "cpu",audio)
    def align(self, encoded):
        if self.gpu:raise RuntimeError("alignment failure")
        assert encoded[0]=="cpu"
        return encoded[1]

assert not t.AdaptiveModel("text", Model, "bad", 4, 1024).gpu
a=t.AdaptiveModel("asr",Model,"good",4,1536)
b=t.AdaptiveModel("text",Model,"good",4,1024)
assert a.gpu and b.gpu and t.compute_state()=="GPU/GPU"
sample=object()
assert a.run(lambda w:w.align(w.encode(sample))) is sample
assert t.compute_state()=="CPU/GPU"
assert b.translate_batch(sample) is sample
assert t.compute_state()=="CPU/CPU" and t._cuda_index(1024) is None
print("OK: disabled, no dedicated GPU, low VRAM, best GPU, missing metrics, failed load, aligned retry, same input, CPU fallback")
