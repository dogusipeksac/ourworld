"""Pre-render voice clips for NpcDialogueBrain lines that have no clip yet.

Usage (lines.tsv = topic<TAB>tr<TAB>en, dumped from NpcDialogueBrain pools):
  <yazgi_venv>/bin/python generate_npc_brain_voices.py tr lines.tsv [--limit N]
  <piper_venv>/bin/python generate_npc_brain_voices.py en lines.tsv [--limit N]

Only appends to voice_manifest.json; never removes existing clips or entries.
Each line gets a female and a male clip (clip ids from a text hash, so they are stable).
TR: yazgi-tts-1 / ema-lightning / antalia-mini (Apache-2.0).
EN: Piper with Public Domain / CC0 voices.
"""
import hashlib
import io
import json
import os
import re
import sys
import time
import wave

import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
VOICE_DIR = os.path.join(REPO_ROOT, "Assets/GRIDROAM/Resources/Audio/Voice")
PIPER_MODEL_DIR = os.path.expanduser(
    "~/.gemini/antigravity/brain/2dd72233-235e-4c47-8c3c-78844f1a7f7f/scratch/piper_models_en")
TARGET_SR = 24000

ELDER_TOPICS = {"RoleElder", "RoleElderNight", "LateNightConcern"}
CHILD_TOPICS = {"RoleChild", "RoleChildNight"}

# (engine, voice, speed, pitch_ratio)
TR_FEMALE = [("yazgi", "female-01", 1.0, 1.0), ("yazgi", "female-04", 1.0, 1.0),
             ("yazgi", "female-03", 1.0, 1.0), ("ema", "default", 1.02, 1.0), ("yazgi", "female-02", 1.0, 1.0)]
TR_MALE = [("yazgi", "male-02", 1.0, 1.0), ("yazgi", "male-01", 1.0, 1.0), ("antalia", "default", 1.0, 1.0),
           ("yazgi", "male-03", 1.0, 1.0), ("yazgi", "male-04", 1.0, 1.0)]
TR_ELDER_F = [("yazgi", "female-02", 1.0, 1.0), ("yazgi", "female-03", 1.0, 1.0)]
TR_ELDER_M = [("yazgi", "male-03", 1.0, 1.0), ("yazgi", "male-04", 1.0, 1.0)]
TR_CHILD_F = [("ema", "child", 1.07, 1.07)]
TR_CHILD_M = [("yazgi", "male-02", 1.0, 1.08)]

# (model, length_scale, pitch_ratio)
EN_FEMALE = [("en_US-ljspeech-medium", 0.98, 1.0), ("en_US-kristin-medium", 0.98, 1.0)]
EN_MALE = [("en_US-bryce-medium", 0.98, 1.0), ("en_US-joe-medium", 0.98, 1.0), ("en_US-john-medium", 1.0, 1.0)]
EN_ELDER_F = [("en_US-kristin-medium", 1.04, 1.0)]
EN_ELDER_M = [("en_US-john-medium", 1.04, 1.0), ("en_US-norman-medium", 1.02, 1.0)]
EN_CHILD_F = [("en_US-ljspeech-medium", 0.90, 1.12)]
EN_CHILD_M = [("en_US-bryce-medium", 0.92, 1.10)]


def clean_for_tr_tts(text):
    s = text.strip()
    for a, b in [("No:48'deki", "kırk sekiz numaradaki"), ("No:48", "kırk sekiz numara"),
                 ("AVM'nin", "a ve em'nin"), ("AVM'de", "a ve em'de"), ("AVM", "a ve em"),
                 ("—", ", "), ("·", ", "), ("…", "..."), ("!!", "!"), ("?!", "?"), ('"', "")]:
        s = s.replace(a, b)

    def fix_caps(m):
        w = m.group(0)
        low = w.replace("İ", "i").replace("I", "ı").lower()
        return low[0].upper() + low[1:]

    s = re.sub(r"\b[A-ZÇĞİÖŞÜ]{3,}\b", fix_caps, s)
    return re.sub(r"\s+", " ", s).strip()


def clean_for_en_tts(text):
    s = text.strip()
    for a, b in [("No:48", "number forty eight"), ("—", ", "), ("·", ", "), ("…", "..."),
                 ("!!", "!"), ("?!", "?"), ('"', "")]:
        s = s.replace(a, b)
    return re.sub(r"\s+", " ", s).strip()


def postprocess(x, sr, pitch_ratio=1.0, target_rms=0.165, out_sr=TARGET_SR):
    """Same chain as the original voice pack: pitch, resample, trim, RMS normalise, fades."""
    x = np.asarray(x, dtype=np.float32).flatten()
    if x.size == 0:
        return np.zeros(int(out_sr * 0.2), dtype=np.int16)
    if abs(pitch_ratio - 1.0) > 0.005:
        n_out = max(1, int(round(x.size / pitch_ratio)))
        x = np.interp(np.linspace(0.0, x.size - 1, n_out, dtype=np.float32),
                      np.arange(x.size, dtype=np.float32), x).astype(np.float32)
    if sr != out_sr:
        from scipy.signal import resample_poly
        from math import gcd
        g = gcd(sr, out_sr)
        x = resample_poly(x, out_sr // g, sr // g).astype(np.float32)
    x = x - float(np.mean(x))
    idx = np.where(np.abs(x) > 0.008)[0]
    if idx.size > 0:
        x = x[max(0, int(idx[0]) - int(out_sr * 0.025)):min(x.size, int(idx[-1]) + int(out_sr * 0.045))]
    rms = float(np.sqrt(np.mean(x * x)))
    if rms > 1e-4:
        x = x * min(target_rms / rms, 3.2)
    if float(np.max(np.abs(x))) > 0.92:
        x = np.tanh(x / 0.92) * 0.92
    fi = min(int(out_sr * 0.006), x.size // 4)
    fo = min(int(out_sr * 0.014), x.size // 4)
    if fi > 0:
        x[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    if fo > 0:
        x[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)
    return np.clip(x * 32767.0, -32767.0, 32767.0).astype(np.int16)


def clip_base(lang, text):
    return f"amb_nb_{hashlib.md5((lang + '|' + text).encode('utf-8')).hexdigest()[:10]}"


def pick(pool, h):
    return pool[h % len(pool)]


def main():
    lang, tsv = sys.argv[1], sys.argv[2]
    limit = int(sys.argv[sys.argv.index("--limit") + 1]) if "--limit" in sys.argv else None
    out_dir = os.path.join(VOICE_DIR, lang)
    manifest_path = os.path.join(out_dir, "voice_manifest.json")
    with open(manifest_path, encoding="utf-8") as f:
        manifest = json.load(f)
    have = {e["text"].strip() for e in manifest["ambientEntries"]}

    col = 1 if lang == "tr" else 2
    lines, seen = [], set()
    with open(tsv, encoding="utf-8") as f:
        for row in f:
            parts = row.rstrip("\n").split("\t")
            topic, text = parts[0], parts[col].strip()
            if not text or text in have or text in seen:
                continue
            seen.add(text)
            lines.append((topic, text))
    if limit:
        lines = lines[:limit]
    print(f"[{lang}] {len(lines)} lines -> {len(lines) * 2} clips", flush=True)

    if lang == "tr":
        from yazgi_tts import YazgiTTS, RATE as YAZGI_RATE
        from ema_lightning import EMA
        from antalia_mini import Antalia
        yazgi = YazgiTTS(pronunciations={"Hamidiye": "hamidiye", "Sultanbeyli": "sultanbeyli",
                                         "Aydos": "aydos", "Selman": "selman"})
        ema = EMA()
        antalia = Antalia(sample_rate=TARGET_SR)

        def synth(text, prof, seed):
            engine, voice, speed, pitch = prof
            spoken = clean_for_tr_tts(text)
            if engine == "yazgi":
                return postprocess(yazgi.say(spoken, voice=voice, seed=seed, temperature=0.72,
                                             pred_temperature=0.28), YAZGI_RATE, pitch), TARGET_SR
            if engine == "ema":
                r = ema.say(spoken, speed=speed, seed=seed, sample_rate=48000)
                return postprocess(r.audio, r.sample_rate, pitch), TARGET_SR
            r = antalia.say(spoken, seed=seed)
            return postprocess(r.audio, r.sample_rate, pitch), TARGET_SR

        pools = (TR_FEMALE, TR_MALE, TR_ELDER_F, TR_ELDER_M, TR_CHILD_F, TR_CHILD_M)
    else:
        from piper import PiperVoice, SynthesisConfig
        loaded = {}

        def synth(text, prof, seed):
            model, lscale, pitch = prof
            if model not in loaded:
                loaded[model] = PiperVoice.load(os.path.join(PIPER_MODEL_DIR, f"{model}.onnx"))
            cfg = SynthesisConfig(length_scale=lscale, noise_scale=0.60, noise_w_scale=0.76, normalize_audio=True)
            buf = io.BytesIO()
            with wave.open(buf, "wb") as wf:
                loaded[model].synthesize_wav(clean_for_en_tts(text), wf, syn_config=cfg)
            buf.seek(0)
            with wave.open(buf, "rb") as rf:
                sr = rf.getframerate()
                pcm = np.frombuffer(rf.readframes(rf.getnframes()), dtype=np.int16)
            return postprocess(pcm.astype(np.float32) / 32768.0, sr, pitch, out_sr=sr), sr

        pools = (EN_FEMALE, EN_MALE, EN_ELDER_F, EN_ELDER_M, EN_CHILD_F, EN_CHILD_M)

    fem, mal, efem, emal, cfem, cmal = pools
    t0, total_sec, new_entries = time.time(), 0.0, []

    def save():
        manifest["ambientEntries"].extend(new_entries)
        tmp = manifest_path + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(manifest, f, ensure_ascii=False, indent=2)
        os.replace(tmp, manifest_path)
        new_entries.clear()

    for i, (topic, text) in enumerate(lines, 1):
        base = clip_base(lang, text)
        h = int(base[-6:], 16)
        if topic in ELDER_TOPICS:
            pf, pm = pick(efem, h), pick(emal, h)
        elif topic in CHILD_TOPICS:
            pf, pm = pick(cfem, h), pick(cmal, h)
        else:
            pf, pm = pick(fem, h), pick(mal, h)
        for suffix, prof in (("_f", pf), ("_m", pm)):
            path = os.path.join(out_dir, base + suffix + ".wav")
            if os.path.exists(path):
                continue
            pcm, sr = synth(text, prof, 700 + (h + len(suffix)) % 97)
            total_sec += pcm.size / float(sr)
            with wave.open(path, "wb") as wf:
                wf.setnchannels(1)
                wf.setsampwidth(2)
                wf.setframerate(sr)
                wf.writeframes(pcm.tobytes())
        new_entries.append({"text": text, "clipId": base + ("_m" if h % 2 else "_f"),
                            "femaleClipId": base + "_f", "elderFemaleClipId": base + "_f",
                            "maleClipId": base + "_m", "elderMaleClipId": base + "_m"})
        if i % 20 == 0 or i == len(lines):
            save()
            print(f"  [{lang} {i}/{len(lines)}] {time.time() - t0:.0f}s audio={total_sec:.0f}s", flush=True)
    print(f"[{lang}] DONE in {time.time() - t0:.0f}s, {total_sec:.0f}s of new audio", flush=True)


if __name__ == "__main__":
    main()
