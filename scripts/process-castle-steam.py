#!/usr/bin/env python3
"""把一段连续的蒸汽/白噪声素材做成"低频 + 间歇排气"的 12s 无缝循环。

背景：ElevenLabs 生成的 castle-steam-loop 原文件是铺满 0–15kHz 的连续白噪声
（频谱上毫无间隙，峰值能量在 2–8kHz），进游戏后就是"又尖又从头响到尾"。
这里用同一素材重新塑形：

  1. ffmpeg 过 24dB/oct 低通（截止 1.1kHz）+ 55Hz 高通，砍掉刺耳的高频嘶声；
  2. 按 12s / 3 次排气做包络（升 0.14s、衰减 1.05s，其余时间静音），
     每次幅度略有差异，避免机械重复；
  3. 峰值归一到 -16dBFS 后以 128kbps 重编码。

循环边界天然无缝：每个周期从 0 起、回到 0，整个文件首尾都是静音。

用法：
  python3 scripts/process-castle-steam.py <源文件.mp3> [输出.mp3]
默认输出 assets/castle/castle-steam-loop.mp3。
需要 ffmpeg 与 numpy。
"""
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SR = 44100
LOWPASS_HZ = 1100
HIGHPASS_HZ = 55
VENTS = 3            # 12s 内排气几次
ATTACK, DECAY = 0.14, 1.05
ATTACK_CURVE, DECAY_CURVE = 1.4, 1.7
AMPLITUDES = [1.00, 0.92, 0.78]
TARGET_PEAK_DBFS = -16.0


def decode_lowpassed(src, dst):
    subprocess.run(
        ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", src,
         "-af", f"highpass=f={HIGHPASS_HZ}:poles=2,"
                f"lowpass=f={LOWPASS_HZ}:poles=2,lowpass=f={LOWPASS_HZ}:poles=2",
         "-c:a", "pcm_s16le", "-ar", str(SR), "-ac", "2", dst],
        check=True)


def read_wav(path):
    with wave.open(path, "rb") as w:
        return (w.getframerate(), w.getnchannels(), w.getnframes(),
                np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768.0)


def write_wav(path, sr, channels, samples):
    with wave.open(path, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes((np.clip(samples, -1, 1) * 32767).astype(np.int16).tobytes())


def vent_envelope(period_seconds):
    t = np.arange(int(round(period_seconds * SR))) / SR
    env = np.zeros_like(t)
    attack = t < ATTACK
    env[attack] = (t[attack] / ATTACK) ** ATTACK_CURVE
    decay = (t >= ATTACK) & (t < ATTACK + DECAY)
    env[decay] = np.maximum(0.0, 1 - (t[decay] - ATTACK) / DECAY) ** DECAY_CURVE
    return env


def main():
    if len(sys.argv) < 2:
        print(__doc__.strip().splitlines()[-1])
        return 2
    src = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "assets/castle/castle-steam-loop.mp3")
    with tempfile.TemporaryDirectory() as tmp:
        lp = os.path.join(tmp, "lowpassed.wav")
        decode_lowpassed(src, lp)
        sr, channels, frames, data = read_wav(lp)
        samples = data.reshape(-1, channels)
        duration = frames / sr
        period = duration / VENTS
        env = vent_envelope(period)
        gain = np.zeros(frames, dtype=np.float32)
        for i in range(VENTS):
            start = int(round(i * period * sr))
            seg = env * AMPLITUDES[i % len(AMPLITUDES)]
            gain[start:start + len(seg)] += seg[:frames - start]
        shaped = samples * gain[:, None]
        peak = float(np.max(np.abs(shaped))) or 1.0
        shaped *= (10 ** (TARGET_PEAK_DBFS / 20)) / peak
        gated = os.path.join(tmp, "gated.wav")
        write_wav(gated, sr, channels, shaped)
        subprocess.run(
            ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", gated,
             "-c:a", "libmp3lame", "-b:a", "128k", "-ar", str(sr), "-ac", "2",
             "-write_xing", "1", out],
            check=True)
    print(f"wrote {out} ({duration:.2f}s, {VENTS} vents, lowpass {LOWPASS_HZ}Hz)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
