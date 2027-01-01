# SPDX-License-Identifier: GPL-3.0-only
# Copyright (C) 2026 YiShi contributors
"""Local, single-utterance Supertonic 3 inference on the CPU.

The separate unmodified model is subject to BigScience Open RAIL-M.
Only this component requires the additional model terms.
"""
import json
import math
import re
import unicodedata
from functools import lru_cache

import numpy as np

from voice import LANGS, ROOT, network, render_pcm

POLICY = "supertonic-3-3cadd1ee"
EXTRA = LANGS - {"zh", "zt", "en"}
from translate import assets
PACK = assets("poly")
RATE = 44100
HOP = 512 * 6
STEPS = 8
PUNCTUATION = str.maketrans({"<": " ", ">": " ", "–": "-", "—": "-", "’": "'",
                             "‘": "'", "“": '"', "”": '"', "«": '"', "»": '"'})


@lru_cache(maxsize=1)
def indexer():
    return json.loads((PACK / "onnx" / "unicode_indexer.json").read_text(encoding="utf-8"))


@lru_cache(maxsize=2)
def style(speaker):
    path = PACK / "voice_styles" / ("M1.json" if speaker else "F1.json")
    data = json.loads(path.read_text(encoding="utf-8"))
    return {k: np.array(data[k]["data"], np.float32).reshape(data[k]["dims"])
            for k in ("style_dp", "style_ttl")}


@lru_cache(maxsize=4)
def model(name):
    return network(PACK / "onnx" / (name + ".onnx"), 4)


def prepare(lang, speaker, policy):
    # Only warm the selected bank and the four sessions shared by all languages.
    # No dummy speech, PCM, or extra set of weights.
    if policy != POLICY or lang not in EXTRA:
        raise PermissionError("Separate terms required for this voice model")
    if speaker not in (0, 1):
        raise ValueError("Invalid speech request")
    indexer()
    style(speaker)
    for name in ("duration_predictor", "text_encoder", "vector_estimator", "vocoder"):
        model(name)


def parts(text, lang):
    table = indexer()
    # Keep composed graphemes intact while finding pause positions. The model
    # expects decomposed Korean jamo and letters followed by their diacritics.
    text = unicodedata.normalize("NFKC", text).translate(PUNCTUATION)
    text = re.sub(r"\s+", " ", text).strip()
    width = 68 if lang in ("ja", "ko") else 172
    while text:
        cut = len(text)
        if cut > width:
            breaks = [m.end() for m in re.finditer(r"[.!?。,，、:;]\s*", text[:width])]
            word = text.rfind(" ", 0, width)
            cut = breaks[-1] if breaks and breaks[-1] > width // 4 else (word if word > 0 else width)
        part, text = text[:cut].strip(), text[cut:].strip()
        plain = unicodedata.normalize("NFKD", part)
        clean = "".join(c for c in plain if ord(c) < len(table) and table[ord(c)] >= 0)
        if not any(c.isalnum() for c in clean):
            continue
        if clean[-1] not in '.!?。"':
            clean += "。" if lang == "ja" else "."
        wrapped = "<" + lang + ">" + clean + "</" + lang + ">"
        ids = [table[ord(c)] for c in wrapped]
        if len(ids) > 480:
            raise ValueError("Speech segment is too long")
        yield np.array([ids], np.int64)


def speak(ids, bank, speed):
    mask = np.ones((1, 1, ids.size), np.float32)
    inputs = {"text_mask": mask, "text_ids": ids, "style_dp": bank["style_dp"]}
    seconds = float(model("duration_predictor").run(None, inputs)[0].item()) / speed
    if not math.isfinite(seconds) or seconds <= 0 or seconds > 35:
        raise ValueError("Invalid duration")
    length = int(max(0.18, seconds) * RATE)
    frames = (length + HOP - 1) // HOP
    inputs.pop("style_dp")
    inputs["style_ttl"] = bank["style_ttl"]
    encoded = model("text_encoder").run(None, inputs)[0]
    seed = int(ids.sum()) + 97 * frames
    latent = np.random.default_rng(seed).standard_normal((1, 24 * 6, frames), dtype=np.float32)
    stepper = model("vector_estimator")
    state = {"latent_mask": np.ones((1, 1, frames), np.float32),
             "style_ttl": bank["style_ttl"], "text_emb": encoded, "text_mask": mask,
             "total_step": np.array([STEPS], np.float32)}
    for i in range(STEPS):
        state["noisy_latent"] = latent
        state["current_step"] = np.array([i], np.float32)
        latent = stepper.run(None, state)[0]
    return model("vocoder").run(None, {"latent": latent})[0].reshape(-1)[:length]


def synthesize(text, lang, speaker, speed, policy):
    if policy != POLICY or lang not in EXTRA:
        raise PermissionError("Separate terms required for this voice model")
    if speaker not in (0, 1) or len(text) > 480 or not .65 <= speed <= 1.5:
        raise ValueError("Invalid speech request")
    output = []
    for ids in parts(text, lang):
        if output:
            output.append(np.zeros(RATE // 8, np.float32))
        output.append(speak(ids, style(speaker), speed))
        if sum(x.size for x in output) > RATE * 76:
            raise ValueError("Choose a shorter sentence")
    if not output:
        raise ValueError("No spoken text")
    samples = np.concatenate(output)
    if not np.isfinite(samples).all():
        raise ValueError("Invalid PCM")
    samples *= .87 / max(.36, float(np.abs(samples).max()))
    return render_pcm(samples, RATE)
