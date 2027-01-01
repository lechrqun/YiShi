# SPDX-License-Identifier: GPL-3.0-only
"""Verify the actual English front end and optionally render to offline WAV files."""
import argparse
import base64
from pathlib import Path
import sys
import wave

SRC = Path(__file__).resolve().parents[1] / "src"
sys.path.insert(0, str(SRC))
import say


def samples():
    for fname, sep, col in (("listening-room.txt", "|", 1), ("lessons.tsv", "\t", 2),
                            ("phrases.tsv", "\t", 3)):
        rows = []
        for line in (SRC / fname).read_text(encoding="utf-8-sig").splitlines():
            if not line or line.startswith("#"):
                continue
            if sep == "|" and not line.startswith(("A|", "B|")):
                continue
            rows.append(line.split(sep)[col])
        print(fname, len(rows))
        yield from rows


def verify():
    rows = list(samples())
    sentence = next(row for row in rows if "released two seats" in row)
    original = say.english
    unexpected, allowed = set(), set()

    def trace(word, *args, **kwargs):
        value = original(word, *args, **kwargs)
        letters = [say.NAMES[ord(c)-97] for c in word.lower() if "a" <= c <= "z"]
        if len(letters) >= 2 and value == " ".join(letters):
            (allowed if word == "ID" else unexpected).add(word)
        return value

    say.english = trace
    try:
        for line in rows:
            assert say.phonemes(line, "en"), line
    finally:
        say.english = original
    print("examples", len(rows), "unexpected spelling", sorted(unexpected), "allowed", sorted(allowed))
    print(sentence)
    print(say.phonemes(sentence, "en"))
    for term in "released arrived created promised lived realised noticed families memories café".split():
        print(term, say.phonemes(term, "en"))
    assert not unexpected and len(rows) >= 450
    for term in ("released", "Released", "RELEASED"):
        assert say.phonemes(term, "en") == "ɹəlˈist"
    assert " ɹəlˈist tˈu " in say.phonemes(sentence, "en")
    return sentence


def render(folder, sentence):
    folder.mkdir(exist_ok=True, parents=True)
    for speaker in (1, 0):
        for text, name in (("released", "released"), (sentence, "sentence")):
            result = say.synthesize(text, "en", speaker, 1.0)
            pcm = base64.b64decode(result["audio"], validate=True)
            rate = result["rate"]
            seconds = len(pcm) / rate / 2
            print(say.SPEAKERS["en"][speaker], name, rate, round(seconds, 3), "seconds", flush=True)
            assert rate == 24000 and len(pcm) % 2 == 0 and any(pcm)
            assert (.18 < seconds < 2.4 if name == "released" else 3 < seconds < 15)
            if speaker == 1:
                with wave.open(str(folder / (name + ".wav")), "wb") as out:
                    out.setparams((1, 2, rate, 0, "NONE", "NONE"))
                    out.writeframes(pcm)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--render", type=Path)
    options = parser.parse_args()
    example = verify()
    if options.render:
        render(options.render, example)
    print("PASS", "phonemes + synthetic offline audio" if options.render else "phonemes")
