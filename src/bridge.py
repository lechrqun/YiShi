# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Anonymous pipe protocol. Process lifetime is tied to the native UI."""
import json
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from translate import Local, compute_state, _screen_english, CN
local=Local()
reader=None

def vision():
    global reader
    if reader is None:
        from vision import Reader
        reader=Reader()
    return reader

def do(request,stream):
    cmd=request["cmd"]
    a=request.get("src","en")
    b=request.get("dst","zh")
    if cmd in ("listen", "say", "say_ready", "practice", "word", "cold", "hear_warm"):
        from voice import dispatch
        return dispatch(request,stream)
    if cmd=="warm":
        local.warm(a,b)
        if a not in ("en","zh") or request.get("precise"):vision().prepare(a)
        return {}
    if cmd=="ocr":
        w,h=request["w"],request["h"]
        if w<1 or h<1 or w*h>80000000:raise ValueError("Image bounds")
        n=w*h*4
        raw=stream.read(n)
        if len(raw)!=n:raise EOFError
        return {"rows":vision().read(raw,w,h,a,request.get("precise",False))}
    if cmd=="draft":
        # Drafts use a separate process and bypass the screen-text cache.
        return {"values":[local.draft(request["texts"][0],a,b)]}
    if cmd in ("lookup","run"):
        if request.get("screen") is True and a=="en" and b in CN:
            return {"values":_screen_english(local,request["texts"],b,cmd=="run",request.get("screenRows"))}
        return {"values":local.execute(request["texts"],a,b,cmd=="run",request.get("review") is True)}
    if cmd=="clear":
        local.cache.clear()
        if reader:reader.cache.clear()
        return {}
    raise ValueError("Unknown command")

# One writer, one reader. Never create paths or choose a model from an
# arbitrary field. Fail closed on a malformed or truncated binary frame.
LANGUAGES=frozenset("en zh zt ja ko fr de es it pt ru uk nl tr pl".split())
HEADER_LIMIT=2*1024*1024
def checked(request):
    if not isinstance(request,dict):raise ValueError("Header")
    cmd=request.get("cmd")
    if not isinstance(cmd,str) or len(cmd)>24:raise ValueError("Opcode")
    if request.get("src","en") not in LANGUAGES or request.get("dst","zh") not in LANGUAGES:
        raise ValueError("Language")
    for name in ("text","context"):
        s=request.get(name,"")
        if not isinstance(s,str) or len(s)>8192:raise ValueError("Text")
        s.encode("utf-8")
    if cmd in ("run","lookup","draft"):
        texts=request.get("texts")
        if not isinstance(texts,list) or len(texts)>16384:raise ValueError("Rows")
        if cmd=="draft" and len(texts)!=1:raise ValueError("Draft")
        rows=request.get("screenRows")
        if rows is not None:
            if cmd!="lookup" or request.get("screen") is not True or not isinstance(rows,list) or len(rows)!=len(texts):
                raise ValueError("Screen rows")
            for row in rows:
                if (not isinstance(row,list) or len(row)!=3 or
                        not all(type(n) is int and 0<=n<=80000000 for n in row) or not row[2]):
                    raise ValueError("Screen row")
        for s in texts:
            if not isinstance(s,str) or len(s)>8192:raise ValueError("Line")
            s.encode("utf-8")
    if cmd=="ocr" and (type(request.get("w")) is not int or type(request.get("h")) is not int):
        raise ValueError("Image size")
    return request

def process_one(stream,output):
    # End the scope of the last request before blocking on a new header.
    header=stream.readline(HEADER_LIMIT+1)
    if not header or len(header)>HEADER_LIMIT or not header.endswith(b"\n"):return False
    item=None
    keep_cast=False
    try:
        item=checked(json.loads(header.decode("utf-8-sig")))
        res=do(item,stream)
        res["ok"]=True
        res["gpuState"]=compute_state()
    except (EOFError,BrokenPipeError):
        return False
    except Exception as exc:
        # Never echo text, paths, samples or exception strings.
        res={"ok":False,"error":type(exc).__name__}
        # Only an entirely consumed text-only actor request is recoverable.
        # Binary, malformed, integrity and device failures still close the pipe.
        if item and item["cmd"]=="say" and item.get("practiceVoice") is True:
            cast=sys.modules.get("natural_zh")
            if cast and isinstance(exc,getattr(cast,"CastUtteranceError",())):
                keep_cast=True
                res.update(castLoaded=cast._current is not None,castDevice=cast._device)
    try:
        output.write(json.dumps(res,ensure_ascii=True,separators=(",",":"),allow_nan=False).encode("ascii")+b"\n")
        output.flush()
    except (BrokenPipeError,OSError):return False
    return res["ok"] or keep_cast

def serve():
    while process_one(sys.stdin.buffer,sys.stdout.buffer):
        pass

if __name__=="__main__":serve()
