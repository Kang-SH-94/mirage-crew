# -*- coding: utf-8 -*-
"""
generate_music.py — Mirage Crew 배경음악 생성기 (코드로 소리를 직접 만든다, 외부 파일·라이선스 없음)

사용법:  python3 Tools/audio/generate_music.py [테마이름 ...]   (이름을 안 쓰면 전부 만든다)
필요:    numpy, ffmpeg(libvorbis)
결과:    Assets/_Project/Resources/Audio/Music/music_<테마>_<번호>.ogg

왜 이전 방식(generate_sounds.py의 make_music)과 다른가:
  - 이전 곡은 30~40초 루프라 금방 반복이 들렸다. 이제 곡 하나가 2~3분이고, 테마마다 3곡이다.
  - 곡은 반복(loop)하지 않는다. 한 곡이 끝나기 전에 같은 테마의 다른 곡으로 크로스페이드한다
    (SoundscapeController가 맡는다). 그래서 곡 끝에 서서히 작아지는 구간을 직접 넣는다.
  - 코드 진행을 곡마다 무작위(seed 고정)로 걷듯이 정하고, 멜로디도 곡마다 다르게 만든다.
눈·귀가 피로하지 않게: 1.1kHz 위는 잘라내고(CLAUDE.md 11번)(고음 없음), 소리 시작은 천천히(날카로운 공격음 없음),
  패드는 좌우 같은 주파수(울렁이는 비팅 없음), 전체 크기는 낮게 맞춘다.
용량: 음악은 22.05kHz로 저장한다 (어차피 1.1kHz 위를 잘라서 소리 차이가 없고 용량이 절반이다).
"""
import os
import subprocess
import sys
import wave

import numpy as np

SR = 22050
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..",
                   "Assets", "_Project", "Resources", "Audio", "Music")

# 음계(자리 7개). 테마마다 다른 음계를 써서 분위기를 가른다.
LYDIAN = [0, 2, 4, 6, 7, 9, 11]
IONIAN = [0, 2, 4, 5, 7, 9, 11]
MIXOLYDIAN = [0, 2, 4, 5, 7, 9, 10]
AEOLIAN = [0, 2, 3, 5, 7, 8, 10]
DORIAN = [0, 2, 3, 5, 7, 9, 10]
PHRYGIAN = [0, 1, 3, 5, 7, 8, 10]

# 테마 설정. 숫자만 바꾸면 분위기가 바뀐다.
#   root: 으뜸음 MIDI 번호 / scale: 음계 / chord: 코드를 쌓는 음계 자리(0=으뜸음)
#   degrees: 코드 뿌리로 쓸 음계 자리 후보 / chord_sec: 코드 하나의 길이(초)
#   gap: 멜로디 음 사이 간격(초) 최소·최대 / rest: 문장 사이 쉬는 시간 최소·최대
#   notes: 한 문장의 음 개수 최소·최대 / timbre: 멜로디 소리 종류
#   mel: 멜로디 음 높이 범위(MIDI) / bass: 낮은 지속음 크기 / lp: 위쪽을 자르는 주파수(Hz)
THEMES = {
    # 메인화면: 따뜻하고 열린 리디안. 멜로디가 비교적 또렷하다
    "menu": dict(root=50, scale=LYDIAN, chord=[0, 2, 4], degrees=[0, 3, 4, 1, 5], chord_sec=10, length=(150, 175),
                 gap=(2.2, 3.6), rest=(3.0, 6.0), notes=(3, 5), timbre="soft", mel=(62, 76), bass=0.0, pad=0.6, lp=1100, rev=3.2),
    # 캠프: 포근한 장조, 모닥불 옆에서 퉁기는 부드러운 현
    "camp": dict(root=53, scale=IONIAN, chord=[0, 2, 4], degrees=[0, 3, 4, 5, 1], chord_sec=11, length=(150, 175),
                 gap=(1.6, 2.8), rest=(4.0, 8.0), notes=(3, 6), timbre="pluck", mel=(57, 74), bass=0.0, pad=0.5, lp=1100, rev=2.8),
    # 협곡: 노을 지는 열린 5도 화음. 넓고 느리다
    "canyon": dict(root=50, scale=MIXOLYDIAN, chord=[0, 4, 7], degrees=[0, 3, 6, 4, 1], chord_sec=11, length=(160, 185),
                   gap=(2.6, 4.4), rest=(5.0, 10.0), notes=(2, 4), timbre="soft", mel=(59, 74), bass=0.0, pad=0.6, lp=1100, rev=3.6),
    # 동굴: 낮고 어둡다. 소리 사이를 길게 비운다
    "cave": dict(root=45, scale=AEOLIAN, chord=[0, 2, 4], degrees=[0, 5, 3, 6, 4], chord_sec=13, length=(150, 175),
                 gap=(3.5, 6.0), rest=(8.0, 16.0), notes=(1, 3), timbre="soft", mel=(52, 67), bass=0.25, pad=0.55, lp=1100, rev=4.0),
    # 던전: 차갑고 불안하지만 놀라게 하지 않는다 (사스 코드 = 3도를 빼서 모호하게)
    "dungeon": dict(root=38, scale=PHRYGIAN, chord=[0, 3, 4], degrees=[0, 1, 0, 5, 4], chord_sec=14, length=(150, 175),
                    gap=(4.0, 7.0), rest=(9.0, 18.0), notes=(1, 3), timbre="hollow", mel=(50, 65), bass=0.3, pad=0.55, lp=1100, rev=4.2),
    # 유적: 신비로운 도리안, 하프처럼 오르내리는 소리
    "ruins": dict(root=52, scale=DORIAN, chord=[0, 2, 4], degrees=[0, 3, 4, 6, 1], chord_sec=11, length=(150, 175),
                  gap=(1.1, 2.0), rest=(5.0, 10.0), notes=(4, 8), timbre="pluck", mel=(57, 76), bass=0.0, pad=0.5, lp=1100, rev=3.6),
    # 소금 사막: 넓고 맑다. 유리처럼 울리는 소리가 멀리서 난다
    "salt": dict(root=55, scale=LYDIAN, chord=[0, 4, 8], degrees=[0, 4, 1, 3], chord_sec=12, length=(150, 175),
                 gap=(3.0, 5.0), rest=(6.0, 12.0), notes=(2, 4), timbre="glass", mel=(62, 78), bass=0.0, pad=0.5, lp=1100, rev=4.4),
    # 포자 늪: 눅눅하고 낮다. 방울이 올라오는 듯한 소리
    "bog": dict(root=43, scale=AEOLIAN, chord=[0, 2, 4], degrees=[0, 6, 3, 5, 2], chord_sec=12, length=(150, 175),
                gap=(2.4, 4.4), rest=(5.0, 11.0), notes=(2, 4), timbre="bubble", mel=(50, 66), bass=0.3, pad=0.55, lp=1100, rev=3.4),
    # 광산: 텅 빈 쇳소리가 은은하게. 5도만 쌓아 휑하다
    "mine": dict(root=41, scale=DORIAN, chord=[0, 4, 7], degrees=[0, 4, 3, 6], chord_sec=13, length=(150, 175),
                 gap=(4.0, 7.0), rest=(8.0, 16.0), notes=(1, 3), timbre="metal", mel=(53, 70), bass=0.25, pad=0.55, lp=1100, rev=3.8),
}

TRACKS_PER_THEME = 3


def midi(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def note_of(cfg, index):
    """음계 자리 번호(0부터, 7을 넘으면 한 옥타브 위) → MIDI 번호"""
    s = cfg["scale"]
    return cfg["root"] + s[index % 7] + 12 * (index // 7)


def lowpass(x, hi, lo=35):
    """FFT로 lo~hi Hz만 남긴다 (부드러운 경사). 위쪽을 잘라 날카로움을 없앤다."""
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    f[0] = 1e-3
    spec *= 1 / (1 + (f / hi) ** 4)
    spec *= 1 / (1 + (lo / f) ** 4)
    return np.fft.irfft(spec, len(x))


def reverb(x, rng, sec, mix):
    """잔향: 채널마다 다른 노이즈 꼬리를 FFT로 합성곱해 넓은 공간감을 만든다 (곡 끝에 꼬리가 남게 길이를 늘린다)."""
    n = x.shape[-1]
    tail = int(SR * sec)
    size = 1 << int(np.ceil(np.log2(n + tail)))
    t = np.arange(tail) / SR
    out = np.zeros((2, n + tail))
    for ch in range(2):
        ir = rng.standard_normal(tail) * np.exp(-t / (sec / 5))
        ir = lowpass(ir, 2500, 150)
        ir /= np.sqrt(np.sum(ir ** 2))
        wet = np.fft.irfft(np.fft.rfft(x[ch], size) * np.fft.rfft(ir, size), size)[:n + tail]
        dry = np.concatenate([x[ch], np.zeros(tail)])
        out[ch] = dry * (1 - mix) + wet * mix
    return out


def add(buf, clip, start_sec, gain_l, gain_r):
    i = int(start_sec * SR)
    n = max(0, min(len(clip), buf.shape[1] - i))
    if n > 0:
        buf[0, i:i + n] += clip[:n] * gain_l
        buf[1, i:i + n] += clip[:n] * gain_r


def melody_clip(timbre, f, rng):
    """멜로디 음 하나. 모두 부드럽게 시작해서 길게 사라진다."""
    if timbre == "pluck":
        sec, attack, decay = 3.4, 0.02, 0.9  # 퉁긴 현: 빨리 열리고 천천히 사라진다
    elif timbre == "glass":
        sec, attack, decay = 5.0, 0.35, 1.6
    elif timbre == "metal":
        sec, attack, decay = 5.0, 0.12, 1.5
    elif timbre == "bubble":
        sec, attack, decay = 2.4, 0.05, 0.7
    elif timbre == "hollow":
        sec, attack, decay = 5.5, 0.6, 1.8
    else:  # soft
        sec, attack, decay = 4.6, 0.3, 1.4
    t = np.arange(int(SR * sec)) / SR
    env = np.minimum(t / attack, 1.0) * np.exp(-t / decay)
    if timbre == "glass":
        # 유리: 기본음 + 2배음, 아주 느린 떨림
        w = np.sin(2 * np.pi * f * t) + 0.25 * np.sin(2 * np.pi * 2 * f * t) * (1 + 0.5 * np.sin(2 * np.pi * 0.7 * t))
    elif timbre == "metal":
        # 쇳소리: 맞지 않는 배음(2.76배)을 아주 작게 얹는다. 크면 귀에 거슬린다
        w = np.sin(2 * np.pi * f * t) + 0.12 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t / 0.8)
    elif timbre == "hollow":
        # 속 빈 소리: 홀수 배음만 (3배음)
        w = np.sin(2 * np.pi * f * t) + 0.18 * np.sin(2 * np.pi * 3 * f * t)
    elif timbre == "bubble":
        # 방울: 음 높이가 시작할 때 살짝 올라간다
        bend = 1 + 0.12 * np.exp(-t / 0.08)
        w = np.sin(2 * np.pi * f * bend * t)
    elif timbre == "pluck":
        w = np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * 2 * f * t) * np.exp(-t / 0.4)
    else:
        w = np.sin(2 * np.pi * f * t) + 0.12 * np.sin(2 * np.pi * 2 * f * t)
    return w * env


def make_track(theme, number):
    cfg = THEMES[theme]
    seed = (sum(ord(c) for c in theme) * 1000 + number * 77) % (2 ** 31)
    rng = np.random.default_rng(seed)

    total = float(rng.uniform(*cfg["length"]))
    n = int(SR * total)
    t = np.arange(n) / SR
    chord_sec = cfg["chord_sec"] * float(rng.uniform(0.9, 1.1))
    count = int(np.ceil(total / chord_sec)) + 1
    out = np.zeros((2, n))

    # 1) 코드 진행: 직전과 다른 뿌리를 골라 이어 간다. 곡마다 순서가 다르다.
    roots = []
    prev = -1
    for _ in range(count):
        choices = [d for d in cfg["degrees"] if d != prev]
        prev = int(rng.choice(choices))
        roots.append(prev)

    chord_tones = []  # 멜로디가 고를 코드음 (MIDI)
    for ci, root_degree in enumerate(roots):
        center = ci * chord_sec + chord_sec * 0.5
        lo = max(0, int((center - chord_sec) * SR))
        hi = min(n, int((center + chord_sec) * SR))
        if hi <= lo:
            chord_tones.append([])
            continue
        tt = t[lo:hi]
        # 코드 하나의 소리가 서서히 커졌다 작아진다 (겹쳐서 이어진다)
        w = np.cos(0.5 * np.pi * np.clip((tt - center) / chord_sec, -1, 1)) ** 2
        # 곡 맨 앞·맨 뒤는 아래에서 따로 부드럽게 처리한다
        tones = []
        for k, step in enumerate(cfg["chord"]):
            m = note_of(cfg, root_degree + step)
            tones.append(m)
            f = midi(m - 12)  # 패드는 한 옥타브 낮게: 귀에 거슬리는 중음역 지속음을 없앤다
            shimmer = 1 + 0.12 * np.sin(2 * np.pi * (0.05 + 0.03 * k) * tt + rng.uniform(0, 6.28))
            tone = (np.sin(2 * np.pi * f * tt) + 0.1 * np.sin(2 * np.pi * 2 * f * tt + 1.0)) * shimmer
            pan = 0.4 + 0.2 * k / max(1, len(cfg["chord"]) - 1)  # 음마다 좌우 위치만 다르게 (주파수는 같다)
            seg = tone * w * cfg["pad"] / len(cfg["chord"])
            out[0, lo:hi] += seg * (1 - pan) * 1.4
            out[1, lo:hi] += seg * pan * 1.4
        if cfg["bass"] > 0:
            f = midi(note_of(cfg, root_degree) - 24)
            seg = np.sin(2 * np.pi * f * tt) * w * cfg["bass"]
            out[0, lo:hi] += seg
            out[1, lo:hi] += seg
        chord_tones.append(tones)

    # 2) 멜로디: 문장(음 몇 개)을 치고 쉬기를 반복한다. 코드음을 우선하고 이전 음 근처로 움직인다.
    scale_pool = []
    for i in range(0, 28):
        m = note_of(cfg, i)
        if cfg["mel"][0] <= m <= cfg["mel"][1]:
            scale_pool.append(m)
    cursor = float(rng.uniform(4.0, 9.0))  # 곡이 시작하고 한참 뒤에 첫 음
    prev_note = scale_pool[len(scale_pool) // 2]
    while cursor < total - 12:
        phrase_len = int(rng.integers(cfg["notes"][0], cfg["notes"][1] + 1))
        direction = int(rng.choice([-1, 1]))
        for _ in range(phrase_len):
            ci = min(int(cursor / chord_sec), len(chord_tones) - 1)
            tones = [m for m in chord_tones[ci]] if chord_tones[ci] else []
            tone_set = {m % 12 for m in tones}
            weights = []
            for m in scale_pool:
                dist = abs(m - prev_note)
                wgt = np.exp(-dist / 4.0)
                if m % 12 in tone_set:
                    wgt *= 3.0  # 코드음이면 더 잘 어울린다
                if dist == 0:
                    wgt *= 0.3
                if (m - prev_note) * direction < 0:
                    wgt *= 0.6  # 문장은 한 방향으로 흐르는 편
                weights.append(wgt)
            weights = np.array(weights)
            prev_note = int(rng.choice(scale_pool, p=weights / weights.sum()))
            clip = melody_clip(cfg["timbre"], midi(prev_note), rng)
            pan = float(rng.uniform(0.3, 0.7))
            add(out, clip, cursor, (1 - pan) * 0.5, pan * 0.5)
            cursor += float(rng.uniform(*cfg["gap"]))
        cursor += float(rng.uniform(*cfg["rest"]))

    # 3) 잔향 → 위쪽 자르기 → 곡 앞뒤 서서히 (크로스페이드가 어색하지 않게)
    out = reverb(out, rng, cfg["rev"], 0.4)
    out = np.stack([lowpass(out[0], cfg["lp"]), lowpass(out[1], cfg["lp"])])
    m = out.shape[1]
    fade_in = int(SR * 3.0)
    fade_out = int(SR * 6.0)
    out[:, :fade_in] *= np.linspace(0, 1, fade_in)
    out[:, -fade_out:] *= np.linspace(1, 0, fade_out)
    peak = np.max(np.abs(out))
    return out * (0.25 / peak)  # 곡마다 크기를 맞춘다 (재생 크기는 SoundscapeController가 정한다)


def save(name, data):
    pcm = (np.clip(data, -1, 1).T * 32767).astype("<i2")
    tmp = "/tmp/_mc_music_%s.wav" % name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".ogg")
    # -q:a 0 = 가장 작은 품질. 위쪽을 잘라 둔 부드러운 소리라 차이가 거의 안 들린다.
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "0", path], check=True)
    os.remove(tmp)
    return os.path.getsize(path)


def main():
    themes = sys.argv[1:] or list(THEMES.keys())
    total = 0
    for theme in themes:
        for number in range(1, TRACKS_PER_THEME + 1):
            name = "music_%s_%d" % (theme, number)
            size = save(name, make_track(theme, number))
            total += size
            print("%s  %.0f KB" % (name, size / 1000), flush=True)
    print("합계: %.2f MB" % (total / 1e6))


if __name__ == "__main__":
    main()
