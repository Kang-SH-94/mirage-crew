#!/usr/bin/env python3
# =============================================================================
# generate_sounds.py
# 역할: Mirage Crew의 효과음·환경음·배경음악을 코드로 직접 만들어 OGG 파일로 저장한다.
# 쓰는 법:  python3 Tools/audio/generate_sounds.py   (numpy와 ffmpeg가 필요)
#           → Assets/_Project/Resources/Audio/{Sfx,Ambience,Music}/*.ogg 가 만들어진다.
#
# 왜 코드로 만드나:
#   - 저작권 걱정이 없다. 전부 우리가 만든 소리라 라이선스 표기가 필요 없다 (CREDITS.md에 적어 둠).
#   - 용량이 작다. 짧은 소리는 mono, 음악은 짧은 루프로 만들어 OGG(Vorbis)로 압축한다.
#   - 소리가 마음에 안 들면 이 파일의 숫자만 고쳐서 다시 돌리면 된다 (같은 seed = 같은 소리).
#   - 눈·귀가 피로하지 않게 전부 부드럽고 낮은 대비로 만들었다 (날카로운 고음, 갑작스런 큰 소리 없음).
# 루프(환경음·음악)는 FFT로 필터를 걸어 "처음과 끝이 정확히 이어지게" 만들어서 이음매 소리가 나지 않는다.
# =============================================================================
import os, subprocess, sys, wave
import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project", "Resources", "Audio")
rng = np.random.default_rng(20261212)  # 같은 seed → 매번 같은 소리


def t_axis(sec):
    return np.arange(int(SR * sec)) / SR


def noise(sec):
    return rng.standard_normal(int(SR * sec))


def band(x, lo=None, hi=None):
    """FFT로 lo~hi Hz만 남긴다 (부드러운 경사). 원형 필터라 루프 길이를 유지하면 이음매가 없다."""
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    f[0] = 1e-3
    if hi:
        spec *= 1 / (1 + (f / hi) ** 4)
    if lo:
        spec *= 1 / (1 + (lo / f) ** 4)
    return np.fft.irfft(spec, len(x))


def env_exp(sec, decay, attack=0.004):
    t = t_axis(sec)
    return np.minimum(t / max(attack, 1e-4), 1) * np.exp(-t / decay)


def env_swell(sec, peak=0.5):
    t = t_axis(sec) / sec
    return np.sin(np.pi * np.where(t < peak, 0.5 * t / peak, 0.5 + 0.5 * (t - peak) / (1 - peak))) ** 2


def sine(freq, sec, phase=0.0):
    return np.sin(2 * np.pi * freq * t_axis(sec) + phase)


def bell(freq, sec, decay=0.5, parts=((1, 1), (2.76, 0.35), (5.4, 0.12))):
    """종소리: 배음 몇 개가 각자 빨리 사라진다. 맑지만 날카롭지 않게 고음 배음은 작게."""
    out = np.zeros(int(SR * sec))
    for ratio, amp in parts:
        out += amp * sine(freq * ratio, sec) * env_exp(sec, decay / (ratio ** 0.6), 0.003)
    return out


def thud(freq, sec, decay=0.08):
    t = t_axis(sec)
    return np.sin(2 * np.pi * (freq * (1 + 1.2 * np.exp(-t / 0.03))) * t) * env_exp(sec, decay, 0.002)


def place(buf, clip, at_sec, gain=1.0):
    i = int(at_sec * SR)
    n = max(0, min(len(clip), len(buf) - i))
    buf[i:i + n] += clip[:n] * gain


def echo(x, delay=0.17, fb=0.35, taps=3):
    out = np.concatenate([x, np.zeros(int(SR * delay * taps) + 1)])
    for k in range(1, taps + 1):
        place(out, x, delay * k, fb ** k)
    return out


def fade(x, ms=6):
    n = int(SR * ms / 1000)
    x = x.copy()
    x[:n] *= np.linspace(0, 1, n)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def norm(x, peak=0.5):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def reverb_circular(x, sec=2.5, mix=0.35):
    """원형 합성곱 리버브: 길이가 같은 소리를 곱해서 루프가 이어진 채로 공간감만 더한다."""
    n = x.shape[-1]
    t = np.arange(n) / SR
    ir = rng.standard_normal(n) * np.exp(-t / (sec / 5)) * (t < sec)
    ir = band(ir, 200, 5000)
    ir /= np.sqrt(np.sum(ir ** 2))
    spec_ir = np.fft.rfft(ir)
    wet = np.fft.irfft(np.fft.rfft(x, axis=-1) * spec_ir, n, axis=-1)
    return x * (1 - mix) + wet * mix


# ------------------------------------------------------------------ 효과음
def soft_env(sec, attack, decay):
    """부드러운 시작(attack)과 빠른 감쇠. 시작이 너무 빠르면 '탁!' 하고 때리는 소리로 들린다."""
    t = t_axis(sec)
    return np.sin(np.minimum(t / attack, 1) * np.pi / 2) ** 2 * np.exp(-t / decay)


def grains(sec, count, lo, hi, spread, decay=0.004, jitter=0.5):
    """작은 알갱이 소리(자갈·흙이 으스러지는 소리)를 여러 개 흩뿌린다.
    매끈한 잡음 덩어리는 '슈~' 하는 바람 소리처럼 들려서, 짧은 알갱이 여러 개로 바꿨다.
    알갱이마다 시각·크기가 무작위라 걸음마다 소리가 조금씩 다르다."""
    out = np.zeros(int(SR * sec))
    for _ in range(count):
        at = abs(rng.normal(0, spread))
        at = min(at, sec * 0.8)
        g = band(noise(0.03), lo * rng.uniform(1 - jitter / 2, 1 + jitter / 2), hi) * env_exp(0.03, decay * rng.uniform(0.6, 1.4), 0.0008)
        place(out, g, at, rng.uniform(0.3, 1.0))
    return out


def body(sec, freq, decay, attack=0.012):
    """발이 땅을 누르는 낮고 둔한 울림. 소리 높이가 급히 변하지 않아 '쿵' 하고 때리는 느낌이 없다."""
    return sine(freq, sec) * soft_env(sec, attack, decay)


def mix2(a, b):
    """길이가 다른 두 소리를 더한다 (짧은 쪽 뒤를 0으로 채운다)."""
    n = max(len(a), len(b))
    out = np.zeros(n)
    out[:len(a)] += a
    out[:len(b)] += b
    return out


# 발소리 전용 난수: 발소리를 고쳐도 다른 소리의 무작위가 흔들리지 않게 따로 둔다
srng = np.random.default_rng(20261213)


def snoise(sec):
    return srng.standard_normal(int(SR * sec))


def sgrains(sec, count, lo, hi, spread, decay=0.002):
    """발소리용 알갱이: 신발 밑에서 흙·자갈이 하나씩 으스러지는 아주 짧은 소리 (크기·시각·높이가 모두 무작위)."""
    out = np.zeros(int(SR * sec))
    for _ in range(count):
        at = min(abs(srng.normal(0, spread)), sec * 0.85)
        f0 = lo * srng.uniform(0.7, 1.4)
        g = band(snoise(0.02), f0, hi) * env_exp(0.02, decay * srng.uniform(0.6, 1.5), 0.0004)
        place(out, g, at, srng.uniform(0.25, 1.0))
    return out


def pebble_clicks(sec, count, lo, hi):
    """자갈끼리 부딪히는 작고 단단한 "딱": 짧게 울리다 사라지는 높은 소리 (고음은 낮게 눌러 둔다)."""
    out = np.zeros(int(SR * sec))
    for _ in range(count):
        f = srng.uniform(lo, hi)
        c = sine(f, 0.012) * env_exp(0.012, 0.003, 0.0003)
        place(out, c, srng.uniform(0, sec * 0.7), srng.uniform(0.2, 0.6))
    return out


def impact(sec, lo, hi, decay, attack=0.004):
    """발이 땅에 닿는 충격: 음높이가 있는 사인파(북소리처럼 "둥" 하는 소리) 대신 낮은 대역의 잡음 덩어리.
    실제 발소리는 음정이 없는 둔탁한 소리라서, 잡음을 낮은 대역으로만 거르고 빠르게 줄인다."""
    return band(snoise(sec), lo, hi) * soft_env(sec, attack, decay)


def step(kind, i):
    """발걸음: 뒤꿈치 닿음(딱 하는 시작 + 둔탁한 충격 + 알갱이 으스러짐) → 앞꿈치가 내려앉음.
    예전에는 70~100Hz 사인파 울림을 깔아서 북소리처럼 들렸다 (2026-12-13 테스트 지적: "너무 북소리에 가까워").
    참고: Nordahl·Serafin·Turchet의 발소리 합성 연구는 걸음을 "신발 밑 작은 충돌 여러 개 + 마찰"로 보고,
    Cook의 걸음 분석은 뒤꿈치→앞꿈치 두 번의 닿음과 알갱이 밀도로 바닥 질감을 나눈다. 그 구조를 따랐다."""
    sec = 0.24
    x = np.zeros(int(SR * sec))
    gap = 0.075 + 0.008 * i
    if kind == "dirt":     # 마른 흙: 둔한 충격 + 부드러운 으스러짐
        heel = impact(0.09, 120, 700, 0.018) * 0.9
        tick = band(snoise(0.01), 1200, 3000) * env_exp(0.01, 0.0025, 0.0004) * 0.25
        crunch = sgrains(0.12, 16, 600, 2600, 0.035)
        toe = impact(0.07, 150, 900, 0.012) * 0.45
        toe_crunch = sgrains(0.09, 8, 600, 2600, 0.025)
        cg = 0.45
    elif kind == "stone":  # 돌바닥·자갈: 충격은 가볍고 단단한 "딱"과 알갱이가 많다
        heel = impact(0.07, 200, 1100, 0.012) * 0.65
        tick = band(snoise(0.01), 1800, 4200) * env_exp(0.01, 0.002, 0.0003) * 0.45
        crunch = sgrains(0.13, 26, 1000, 4000, 0.04, 0.0018) + pebble_clicks(0.13, 3, 1400, 2600)
        toe = impact(0.06, 250, 1200, 0.010) * 0.4
        toe_crunch = sgrains(0.1, 12, 1000, 4000, 0.03, 0.0018)
        cg = 0.5
    else:                  # 젖은 바닥: 눅눅하게 눌리는 소리 (낮고 길게 번진다)
        heel = impact(0.12, 90, 600, 0.03, 0.008) * 0.9
        tick = np.zeros(int(SR * 0.01))
        crunch = band(snoise(0.12), 250, 1400) * soft_env(0.12, 0.014, 0.03) * 0.35 + sgrains(0.12, 5, 400, 1600, 0.03, 0.003)
        toe = impact(0.09, 120, 700, 0.02, 0.008) * 0.45
        toe_crunch = sgrains(0.08, 3, 400, 1600, 0.025, 0.003)
        cg = 0.3
    place(x, heel, 0.0)
    place(x, tick, 0.0)
    place(x, crunch, 0.003, cg)
    place(x, toe, gap)
    place(x, toe_crunch, gap + 0.003, cg * 0.7)
    return fade(norm(x, 0.30), 10)


def water_step(i):
    # 물속 걸음: 첨벙 + 찰랑. 낮은 소리 위주라 귀가 편하다
    sec = 0.28
    x = band(noise(sec), 300, 2200) * env_exp(sec, 0.07) * 0.8
    x += band(noise(sec), 800, 3000) * env_swell(sec, 0.5) * 0.12
    x += thud(70 + 6 * i, sec, 0.06) * 0.35
    return fade(norm(x, 0.3))


def water_enter():
    # 물에 발을 들일 때: 조금 더 큰 첨벙과 번지는 물소리
    sec = 0.6
    x = band(noise(sec), 250, 2600) * env_exp(sec, 0.12)
    x += band(noise(sec), 600, 3200) * env_swell(sec, 0.45) * 0.15
    x += thud(60, sec, 0.09) * 0.5
    return fade(norm(x, 0.4), 12)


def water_exit():
    # 물에서 나올 때: 물이 흘러내리는 짧은 소리 (들어갈 때보다 작게)
    sec = 0.4
    x = band(noise(sec), 400, 2400) * env_exp(sec, 0.1) * 0.7
    x += thud(80, sec, 0.05) * 0.2
    return fade(norm(x, 0.25), 10)


def land(kind):
    """착지: 두 발이 거의 동시에 닿는다. 걸음보다 충격이 크고 알갱이가 많이 튄다 (여전히 음정 없는 소리)."""
    sec = 0.34
    x = np.zeros(int(SR * sec))
    lo, hi, d = {"dirt": (80, 600, 0.03), "stone": (140, 1000, 0.02), "wet": (70, 500, 0.045)}[kind]
    place(x, impact(0.16, lo, hi, d, 0.005), 0.0, 0.9)
    place(x, impact(0.14, lo * 1.2, hi, d * 0.8, 0.005), 0.03, 0.6)
    gl = 1000 if kind == "stone" else 600
    place(x, sgrains(0.18, 30, gl, 3200 if kind != "wet" else 1800, 0.05, 0.003), 0.004, 0.5)
    return fade(norm(x, 0.5), 12)


def make_sfx():
    s = {}
    for kind in ("dirt", "stone", "wet"):
        for i in range(1, 6):
            s["step_%s_%d" % (kind, i)] = step(kind, i)
        s["land_" + kind] = land(kind)
    for i in range(1, 4):
        s["step_water_%d" % i] = water_step(i)
    s["water_enter"] = water_enter()
    s["water_exit"] = water_exit()
    # 점프: 발로 땅을 미는 둔한 소리 (음정 있는 울림 없이 낮은 잡음 + 알갱이 몇 개)
    s["jump"] = fade(norm(mix2(impact(0.12, 100, 600, 0.035, 0.012) * 0.8, sgrains(0.12, 6, 700, 2400, 0.03) * 0.4), 0.18), 8)

    # 함정
    spike = band(noise(0.45), 1500, 7000) * env_exp(0.45, 0.025) * 0.4
    for f in (880, 1320, 2100):
        spike += 0.25 * sine(f, 0.45) * env_exp(0.45, 0.12)
    spike += thud(120, 0.45, 0.05)
    s["trap_spike"] = fade(norm(spike, 0.5))
    dart = band(noise(0.45), 500, 4500) * env_swell(0.45, 0.35) * 0.6
    dart = dart * np.linspace(0.6, 1, len(dart))
    place(dart, thud(150, 0.2, 0.04), 0.3, 0.9)
    s["trap_dart"] = fade(norm(dart, 0.5))
    t = t_axis(0.9)
    creak = np.sin(2 * np.pi * (130 + 25 * np.sin(2 * np.pi * 7 * t)) * t) * env_swell(0.9, 0.5) * 0.35
    creak += band(noise(0.9), 150, 1100) * env_swell(0.9, 0.7) * 0.7
    s["trap_log"] = fade(norm(creak, 0.5), 20)
    crumble = np.zeros(int(SR * 1.0))
    for k in range(40):
        at = rng.uniform(0, 0.7)
        place(crumble, band(noise(0.08), 200 + rng.uniform(0, 800), 3000) * env_exp(0.08, 0.02), at, rng.uniform(0.2, 0.9) * (1 - at))
    crumble += band(noise(1.0), 40, 220) * env_swell(1.0, 0.2) * 0.8
    s["trap_pitfall"] = fade(norm(crumble, 0.5), 20)
    snare = band(noise(0.4), 800, 5500) * env_exp(0.4, 0.05) * 0.5 + bell(520, 0.4, 0.08, ((1, 1), (2, 0.2))) * 0.3
    snare += band(noise(0.4), 300, 1800) * env_swell(0.4, 0.2) * 0.3
    s["trap_snare"] = fade(norm(snare, 0.45))
    s["trap_hit"] = fade(norm(thud(75, 0.3, 0.09) + band(noise(0.3), 100, 900) * env_exp(0.3, 0.05) * 0.5, 0.55))
    s.update(make_trap_sfx_v2())
    s.update(make_trap_hint_sfx())

    # 대원
    s["hurt"] = fade(norm(thud(95, 0.4, 0.1) + band(noise(0.4), 200, 1400) * env_exp(0.4, 0.07) * 0.4, 0.45))
    t = t_axis(1.4)
    death = np.sin(2 * np.pi * (220 * np.exp(-t * 1.0)) * t) * env_swell(1.4, 0.15)
    death += 0.4 * np.sin(2 * np.pi * (110 * np.exp(-t * 1.0)) * t) * env_swell(1.4, 0.15)
    s["death"] = fade(norm(death, 0.4), 30)
    rise = bell(523, 0.9, 0.35) + 0.8 * bell(659, 0.9, 0.35) * (t_axis(0.9) > 0.12)
    s["respawn"] = fade(norm(rise, 0.35))

    # 상자·보상
    c = band(noise(0.7), 120, 900) * env_swell(0.7, 0.4)
    c += 0.3 * np.sin(2 * np.pi * (180 + 40 * np.sin(2 * np.pi * 5 * t_axis(0.7))) * t_axis(0.7)) * env_swell(0.7, 0.5)
    s["chest_creak"] = fade(norm(c, 0.3), 30)
    o = thud(100, 0.6, 0.07) * 0.8 + band(noise(0.6), 100, 1200) * env_swell(0.6, 0.15) * 0.5
    place(o, band(noise(0.1), 800, 4000) * env_exp(0.1, 0.02), 0.3, 0.4)
    s["chest_open"] = fade(norm(o, 0.5))
    coin = bell(1318, 0.8, 0.28) * 0.7
    place(coin, bell(1760, 0.7, 0.28), 0.07, 0.8)
    s["coin"] = fade(norm(coin, 0.35))
    s["pickup"] = fade(norm(np.pad(band(noise(0.25), 400, 3000) * env_swell(0.25, 0.4) * 0.4, (0, int(SR * 0.45) + 1))[:int(SR * 0.7)] + bell(880, 0.7, 0.22) * 0.6, 0.35))
    s["relic_lift"] = fade(norm(thud(70, 0.4, 0.08) + band(noise(0.4), 80, 600) * env_swell(0.4, 0.3) * 0.5, 0.45))

    # 환각
    shimmer = np.zeros(int(SR * 1.2))
    for k, f in enumerate((1568, 1976, 2349, 2637)):
        place(shimmer, bell(f, 0.9, 0.3, ((1, 1),)) , k * 0.07, 0.5)
    s["phantom_vanish"] = fade(norm(echo(shimmer, 0.13, 0.4, 2), 0.28), 20)
    glass = np.zeros(int(SR * 0.8))
    for k in range(10):
        place(glass, bell(rng.choice([1319, 1568, 1760, 2093, 2349]), 0.3, 0.07, ((1, 1), (2.4, 0.2))), rng.uniform(0, 0.4), rng.uniform(0.3, 0.8))
    s["phantom_crumble"] = fade(norm(glass, 0.3))

    # 흐름·UI
    s["ui_click"] = fade(norm(bell(1046, 0.12, 0.03, ((1, 1), (2, 0.15))), 0.25), 3)
    s["lantern_toggle"] = fade(norm(thud(260, 0.1, 0.02) + band(noise(0.1), 1500, 5000) * env_exp(0.1, 0.01) * 0.3, 0.3), 3)
    s["passage_whoosh"] = fade(norm(band(noise(1.4), 100, 1400) * env_swell(1.4, 0.4), 0.35), 40)
    s["countdown_tick"] = fade(norm(thud(520, 0.12, 0.025) * 0.5 + bell(660, 0.12, 0.03, ((1, 1),)) * 0.5, 0.3), 3)
    chord = np.zeros(int(SR * 2.4))
    for k, f in enumerate((392, 494, 587, 784)):
        place(chord, bell(f, 2.0, 0.6, ((1, 1), (2, 0.2))), k * 0.12, 0.6)
    s["depart_chime"] = fade(norm(chord, 0.4), 30)
    esc = np.zeros(int(SR * 3.2))
    for k, f in enumerate((392, 494, 587, 784, 988, 1175)):
        place(esc, bell(f, 2.2, 0.7, ((1, 1), (2, 0.2))), k * 0.18, 0.55)
    s["escape"] = fade(norm(esc, 0.4), 30)

    # 퍼즐
    s["plate_click"] = fade(norm(thud(130, 0.3, 0.05) + band(noise(0.3), 400, 3000) * env_exp(0.3, 0.03) * 0.5, 0.5))
    grind = band(noise(2.6), 50, 700) * (0.6 + 0.4 * np.sin(2 * np.pi * 3 * t_axis(2.6))) * env_swell(2.6, 0.3)
    s["stone_slide"] = fade(norm(grind, 0.5), 60)
    s["dial_turn"] = fade(norm(thud(170, 0.15, 0.025) + band(noise(0.15), 600, 3500) * env_exp(0.15, 0.015) * 0.4, 0.4), 3)
    solved = np.zeros(int(SR * 2.0))
    for k, f in enumerate((523, 659, 784, 1046)):
        place(solved, bell(f, 1.4, 0.5), k * 0.13, 0.7)
    s["puzzle_solved"] = fade(norm(solved, 0.4), 20)
    wood = np.zeros(int(SR * 0.7))
    for k in range(3):
        place(wood, band(noise(0.12), 300, 3500) * env_exp(0.12, 0.02) + thud(210, 0.12, 0.02) * 0.6, k * 0.07, 1 - 0.2 * k)
    place(wood, band(noise(0.5), 100, 900) * env_exp(0.5, 0.12) * 0.6, 0.2, 1)
    s["fence_break"] = fade(norm(wood, 0.5))

    # 동굴 물방울
    for i, f in enumerate((1250, 1560, 980), 1):
        t = t_axis(0.5)
        d = np.sin(2 * np.pi * f * (1 + 0.5 * np.exp(-t / 0.02)) * t) * env_exp(0.5, 0.05, 0.002)
        s["drip_%d" % i] = fade(norm(echo(d, 0.19, 0.4, 3), 0.22))
    s.update(make_monster_sfx())
    return s


def make_trap_sfx_v2():
    """2차 함정 4종 (2026-12-13). 자기 난수(seed)를 따로 써서, 이 소리를 고쳐도 다른 소리가 바뀌지 않는다."""
    r = np.random.default_rng(20261213)

    def nz(sec):
        return r.standard_normal(int(SR * sec)) * 0.3

    s = {}
    # 이빨 덫: 낮은 쇠 "철컥" (높은 쇳소리는 귀가 피곤해서 2.5kHz 아래로) + 사슬 짤랑 조금
    jaw = band(nz(0.4), 400, 2500) * env_exp(0.4, 0.018) * 0.8
    jaw += bell(310, 0.4, 0.06, ((1, 1), (2.4, 0.25))) * 0.35 + thud(140, 0.4, 0.04)
    for k in range(3):
        place(jaw, band(nz(0.05), 900, 2600) * env_exp(0.05, 0.012), 0.12 + k * 0.07, 0.25)
    s["trap_jaw"] = fade(norm(jaw, 0.5))
    # 굴러오는 바위: 쐐기 "우지끈" + 낮게 굴러오는 우르릉 (점점 커진다)
    boulder = np.zeros(int(SR * 1.6))
    place(boulder, band(nz(0.25), 250, 2200) * env_exp(0.25, 0.05), 0.0, 0.8)
    t = t_axis(1.3)
    rumble = band(nz(1.3), 35, 260) * np.linspace(0.3, 1.0, len(t)) * env_swell(1.3, 0.85)
    rumble *= 1 + 0.35 * np.sin(2 * np.pi * 5.5 * t)  # 구를 때마다 쿵쿵 (반지름 0.65m, 초속 7m 근처)
    place(boulder, rumble, 0.25, 1.0)
    s["trap_boulder"] = fade(norm(boulder, 0.5), 30)
    # 포자 버섯: 부드러운 "푸슉" 바람 + 작은 기침 두 번 (위치가 드러나는 소리)
    puff = band(nz(1.1), 200, 1800) * env_exp(1.1, 0.25, 0.02) * 0.9
    for at in (0.45, 0.72):
        cough = band(nz(0.12), 300, 1500) * env_exp(0.12, 0.04) * 0.6 + thud(180, 0.12, 0.03) * 0.3
        place(puff, cough, at, 0.7)
    s["trap_spore"] = fade(norm(puff, 0.42), 20)
    # 벽 창: 돌 속 "딸깍" → 0.35초 뒤 나무 창이 바람을 가르는 "슉" + 둔탁한 끝
    spear = np.zeros(int(SR * 0.8))
    place(spear, band(nz(0.04), 700, 2600) * env_exp(0.04, 0.008), 0.0, 0.7)
    place(spear, thud(220, 0.08, 0.02), 0.0, 0.4)
    whoosh = band(nz(0.18), 300, 2400) * env_swell(0.18, 0.6)
    place(spear, whoosh, 0.33, 0.9)
    place(spear, thud(110, 0.25, 0.05), 0.46, 0.8)
    s["trap_spear"] = fade(norm(spear, 0.5))
    return s


def make_trap_hint_sfx():
    """함정 찾기 단서 소리 2종 (2026-12-13). 자기 난수를 따로 써서 다른 소리가 바뀌지 않는다.
    - stone_tap_hollow: 던진 돌이 덮개 위에 떨어질 때. 더 낮고 속이 빈 "텅" (덮개 밑이 비어 울림)
    - step_hollow: 발소리 밑에 아주 작게 깔리는 낮은 "텅" (귀 기울이면 알 정도)"""
    r = np.random.default_rng(20261214)

    def nz(sec):
        return r.standard_normal(int(SR * sec)) * 0.3

    s = {}
    hollow = thud(120, 0.4, 0.07) * 0.9 + band(nz(0.4), 150, 900) * env_exp(0.4, 0.05) * 0.5
    hollow += sine(170, 0.4) * env_exp(0.4, 0.09, 0.003) * 0.35  # 속이 비어 울리는 낮은 음
    place(hollow, band(nz(0.05), 1200, 3500) * env_exp(0.05, 0.01), 0.0, 0.25)  # 돌이 닿는 순간의 딱
    s["stone_tap_hollow"] = fade(norm(hollow, 0.45), 8)
    step_hollow = thud(105, 0.28, 0.06) * 0.8 + sine(150, 0.28) * env_exp(0.28, 0.07, 0.003) * 0.3
    s["step_hollow"] = fade(norm(step_hollow, 0.25), 8)
    return s


def make_monster_sfx():
    """몬스터·돌 소리. 따로 seed를 써서, 여기를 고쳐도 위의 다른 소리는 바뀌지 않는다."""
    r = np.random.default_rng(20261213)
    s = {}
    # 여우가 주머니를 낚아챔: 천 스치는 소리 + 동전 짤랑 + 종종걸음
    snatch = band(noise(0.9), 900, 5000) * env_exp(0.9, 0.06) * 0.5
    for k in range(4):
        place(snatch, bell(r.choice([1568, 1760, 2093]), 0.35, 0.09, ((1, 1), (2.7, 0.2))), 0.05 + k * 0.05, 0.45)
    for k in range(6):
        place(snatch, band(noise(0.05), 300, 2500) * env_exp(0.05, 0.012), 0.35 + k * 0.08, 0.5 - k * 0.06)
    s["monster_fox_snatch"] = fade(norm(snatch, 0.5))
    # 산양 발 구르기 (돌진 예고): 낮은 쿵 세 번
    stomp = np.zeros(int(SR * 1.0))
    for k in range(3):
        place(stomp, thud(85, 0.25, 0.05) + band(noise(0.25), 200, 1500) * env_exp(0.25, 0.03) * 0.4, k * 0.3, 0.9)
    s["monster_goat_stomp"] = fade(norm(stomp, 0.5))
    # 산양 들이받음 / 바위에 박힘: 둔탁한 충돌 + 낮은 울림
    ram = thud(60, 0.6, 0.12) + band(noise(0.6), 80, 1200) * env_exp(0.6, 0.08) * 0.7
    s["monster_goat_ram"] = fade(norm(ram, 0.6))
    # 빛먹이 떼: 날개 붕붕 + 불이 꺼지는 "푸슉"
    t = t_axis(1.0)
    buzz = np.sin(2 * np.pi * (180 + 30 * np.sin(2 * np.pi * 23 * t)) * t) * env_swell(1.0, 0.3) * 0.3
    buzz += band(noise(1.0), 2000, 6000) * env_exp(1.0, 0.25) * 0.15
    place(buzz, band(noise(0.4), 600, 4000) * env_exp(0.4, 0.08) * 0.8, 0.45, 1.0)
    s["monster_swarm_snuff"] = fade(norm(buzz, 0.45), 20)
    # 석상이 움직임: 짧은 돌 갈리는 소리
    grind = band(noise(0.7), 60, 600) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t_axis(0.7))) * env_swell(0.7, 0.4)
    s["monster_statue_grind"] = fade(norm(grind, 0.4), 30)
    # 흉내 상자가 덥석: 나무 딱 + 이빨 딸깍
    chomp = thud(140, 0.5, 0.05) + band(noise(0.5), 300, 3000) * env_exp(0.5, 0.03) * 0.6
    place(chomp, band(noise(0.06), 1500, 6000) * env_exp(0.06, 0.01), 0.04, 0.6)
    s["monster_mimic_chomp"] = fade(norm(chomp, 0.55))
    # 돌 던지기 휙 / 몬스터에 맞음 딱
    s["stone_throw"] = fade(norm(band(noise(0.3), 400, 2500) * env_swell(0.3, 0.3), 0.3), 10)
    s["stone_hit"] = fade(norm(thud(180, 0.25, 0.03) + band(noise(0.25), 800, 4000) * env_exp(0.25, 0.02) * 0.5, 0.45))
    # 화로에 불 붙음: 낮게 "훅" 번지는 불길 + 숯 톡톡 (2026-12-13 추가: 위의 소리가 바뀌지 않게 맨 끝에 둔다)
    whoomp = band(noise(1.2), 70, 700) * env_swell(1.2, 0.18) * 0.8
    place(whoomp, thud(70, 0.8, 0.2), 0.05, 0.5)
    for k in range(5):
        place(whoomp, band(noise(0.03), 900, 3500) * env_exp(0.03, 0.006), 0.35 + k * 0.15 + r.uniform(0, 0.06), 0.35)
    s["brazier_light"] = fade(norm(whoomp, 0.45), 40)
    # 빛먹이 무리가 불에 타 버림 (2026-12-13 개선): 부드럽게 커지는 "화르륵" + 점점 뜸해지는 타닥 + 낮아지며 잦아드는 날갯짓
    # 가장 마지막에 사라지는 한 마리의 가는 "치익". 날카로운 고음 없이 낮고 부드럽게.
    dur = 2.2
    tt = t_axis(dur)
    burn = band(noise(dur), 90, 800) * env_swell(dur, 0.2) * 0.55                       # 화르륵
    flutter_freq = 210 - 90 * (tt / dur)                                                # 날갯짓 소리가 낮아지며
    flutter = np.sin(2 * np.pi * np.cumsum(flutter_freq) / SR) * (0.6 + 0.4 * np.sin(2 * np.pi * 22 * tt))
    burn += flutter * np.exp(-tt / 0.7) * 0.22                                          # 잦아든다
    n_ticks = 14
    for k in range(n_ticks):                                                             # 타닥: 처음엔 촘촘, 갈수록 뜸하게
        at = 0.12 + (k / n_ticks) ** 1.6 * 1.6 + r.uniform(0, 0.04)
        place(burn, band(noise(0.025), 900, 3800) * env_exp(0.025, 0.005), at, 0.5 * (1 - 0.6 * k / n_ticks))
    place(burn, band(noise(0.5), 1500, 5000) * env_swell(0.5, 0.3) * 0.12, 1.55, 1.0)  # 마지막 가는 치익
    s["monster_swarm_burn"] = fade(norm(burn, 0.45), 60)
    return s


# ------------------------------------------------------------------ 환경음 (루프)
def periodic_lfo(n, cycles, depth):
    t = np.arange(n) / n
    return 1 + depth * np.sin(2 * np.pi * cycles * t + rng.uniform(0, 6.28))


def make_ambience():
    a = {}
    sec = 16.0
    n = int(SR * sec)
    # 협곡: 낮은 바람. 느린 세기 변화 + 가끔 높은 쪽으로 스치는 소리
    wind = band(rng.standard_normal(n), 60, 600) * periodic_lfo(n, 2, 0.5) * periodic_lfo(n, 5, 0.25)
    whistle = band(rng.standard_normal(n), 500, 900) * np.clip(periodic_lfo(n, 3, 1.0) - 0.7, 0, 2) * 0.35
    a["amb_canyon"] = norm(wind + whistle, 0.35)
    # 동굴: 낮은 웅웅거림 + 숨 쉬는 듯한 바람
    drone = sum(sine(f, sec) * amp for f, amp in ((55, 0.5), (82.5, 0.25), (110, 0.15)))
    breath = band(rng.standard_normal(n), 40, 260) * periodic_lfo(n, 3, 0.6)
    a["amb_cave"] = norm(drone + breath * 1.5, 0.3)
    # 던전: 더 차갑고 낮은 울림
    drone = sum(sine(f, sec) * amp for f, amp in ((49, 0.5), (73.5, 0.3), (98, 0.1)))
    air = band(rng.standard_normal(n), 300, 1500) * periodic_lfo(n, 4, 0.7) * 0.06
    a["amb_dungeon"] = norm(drone + band(rng.standard_normal(n), 30, 200) * 1.2 * periodic_lfo(n, 2, 0.4) + air, 0.3)
    # 유적: 부드러운 바람 + 잎 스치는 소리
    soft = band(rng.standard_normal(n), 120, 1100) * periodic_lfo(n, 3, 0.5)
    leaves = band(rng.standard_normal(n), 3000, 7000) * np.clip(periodic_lfo(n, 6, 1.0) - 0.8, 0, 2) * 0.05
    a["amb_ruins"] = norm(soft + leaves, 0.3)
    # 모닥불: 낮은 불길 소리 + 톡톡 튀는 소리
    sec = 10.0
    n = int(SR * sec)
    fire = band(rng.standard_normal(n), 80, 700) * periodic_lfo(n, 7, 0.4) * 0.35
    for _ in range(60):
        i = int(rng.uniform(0, n))
        pop = band(noise(0.05), 800 + rng.uniform(0, 2500), 7000) * env_exp(0.05, 0.008, 0.001) * rng.uniform(0.1, 0.6)
        idx = (np.arange(len(pop)) + i) % n  # 끝을 넘으면 처음으로 이어 붙여 루프를 유지
        fire[idx] += pop
    a["fire_loop"] = norm(fire, 0.4)
    return a


# ------------------------------------------------------------------ 배경음악 (루프, 스테레오)
def midi(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def make_music(name, bpm, chords, pad_gain, pluck_pattern, pluck_scale, pluck_decay, pluck_gain, seed, bars_per_chord=2):
    """코드 진행 위에 느린 패드와 드문 종/현 소리를 얹는다. 길이는 코드 수 × 마디라 루프 이음매가 없다."""
    local = np.random.default_rng(seed)
    beat = 60.0 / bpm
    chord_sec = beat * 4 * bars_per_chord
    total = chord_sec * len(chords)
    n = int(SR * total)
    t = np.arange(n) / SR
    out = np.zeros((2, n))
    for ci, chord in enumerate(chords):
        # 코드 하나의 소리가 서서히 커졌다 작아졌다 (사인 창문) → 코드가 바뀔 때 부드럽게 겹친다
        center = (ci + 0.5) * chord_sec
        phase = (t - center) / (chord_sec * 1.0)
        # 원형 거리: 루프 끝에서 처음으로 이어지게
        d = ((t - center + total / 2) % total) - total / 2
        w = np.where(np.abs(d) < chord_sec, np.cos(0.5 * np.pi * d / chord_sec) ** 2, 0.0)
        for ni, note in enumerate(chord):
            f0 = round(midi(note - 12) * total) / total  # 패드는 한 옥타브 낮게: 귀에 거슬리는 중음역 지속음을 없앤다  # 루프 길이에 정확히 맞는 주파수
            for ch, detune in ((0, 0.0), (1, 0.0)):  # 두 귀 주파수를 같게: 서로 어긋나 울렁이는(비팅) 소리가 귀를 괴롭히지 않게
                f = round(f0 * (1 + detune) * total) / total
                tone = np.sin(2 * np.pi * f * t) + 0.1 * np.sin(2 * np.pi * 2 * f * t + 1.0)  # 윗배음은 아주 작게 (날카로움 방지)
                out[ch] += tone * w * pad_gain / len(chord)
    # 드문 플럭(종/현): 정해진 박자에 음계에서 골라 친다
    for k, (beat_pos, deg) in enumerate(pluck_pattern):
        f = midi(pluck_scale[deg % len(pluck_scale) ] - 12)  # 한 옥타브 낮게: 날카로운 고음 금지
        # 종 대신 천천히 열리는 부드러운 사인파 (공격음 없음, 길게 사라짐)
        clip = sine(f, 3.2) * env_exp(3.2, pluck_decay * 1.4, 0.15)
        pan = 0.35 + 0.3 * ((k * 7) % 5) / 4
        idx = (np.arange(len(clip)) + int(beat_pos * beat * SR)) % n
        out[0][idx] += clip * pluck_gain * (1 - pan)
        out[1][idx] += clip * pluck_gain * pan
    out = reverb_circular(out, 3.0, 0.4)
    # 아주 낮은 소리를 조금 다듬어 스피커가 울리지 않게
    out = np.stack([band(out[0], 40, 1100), band(out[1], 40, 1100)])  # 1.1kHz 위는 잘라서 귀가 편하게
    return norm(out, 0.25)


def make_all_music():
    m = {}
    # 협곡(해 질 녘): 따뜻하고 열린 D장조 계열. 느린 패드 + 종 몇 개
    m["music_canyon"] = make_music("canyon", 60, [[50, 57, 62, 66], [47, 54, 59, 62], [43, 50, 55, 59], [45, 52, 57, 61]], 0.6,
                                   [(1, 4), (4.5, 2), (9, 5), (13, 3), (17, 4), (22, 1), (25, 2), (29, 6)], [62, 64, 66, 69, 71, 74, 76], 0.9, 0.05, 11)
    # 캠프: 포근한 F장조, 조금 더 느리고 가볍게
    m["music_camp"] = make_music("camp", 54, [[53, 57, 60, 64], [50, 57, 60, 62], [46, 53, 57, 62], [48, 55, 60, 64]], 0.5,
                                 [(2, 3), (6, 1), (10, 4), (14, 2), (18, 3), (22, 5), (26, 1), (30, 2)], [60, 62, 64, 67, 69, 72], 0.7, 0.06, 12)
    # 동굴: 낮고 어두운 A단조. 소리 사이를 길게 비운다
    m["music_cave"] = make_music("cave", 48, [[45, 52, 57], [41, 48, 53], [43, 50, 55], [40, 47, 52]], 0.55,
                                 [(3, 2), (13, 0), (21, 3), (29, 1)], [57, 60, 64, 67, 69], 1.2, 0.045, 13)
    # 던전: 더 차갑고 불안한 분위기이지만 크게 놀라게 하지 않는다
    m["music_dungeon"] = make_music("dungeon", 46, [[38, 45, 50], [39, 46, 51], [38, 45, 50], [36, 43, 48]], 0.55,
                                    [(5, 0), (17, 2), (27, 1)], [50, 51, 55, 57, 62], 1.2, 0.04, 14)
    # 유적: 신비로운 E도리안, 하프처럼 천천히 오르내리는 소리
    m["music_ruins"] = make_music("ruins", 52, [[52, 59, 64, 67], [50, 57, 62, 66], [48, 55, 60, 64], [47, 54, 59, 62]], 0.5,
                                  [(1, 0), (3, 2), (5, 4), (7, 6), (17, 5), (19, 3), (21, 2), (23, 0), (30, 4)], [64, 66, 67, 69, 71, 73, 74], 0.8, 0.05, 15)
    return m


# ------------------------------------------------------------------ 저장
def save(folder, name, data, quality):
    data = np.asarray(data)
    if folder == "Sfx":
        data = band(data, None, 7000)  # 효과음도 7kHz 위는 잘라 날카로움을 줄인다
    pcm = np.clip(data, -1, 1)
    pcm = (pcm.T if pcm.ndim == 2 else pcm) * 32767
    channels = 2 if data.ndim == 2 else 1
    tmp = "/tmp/_mc_%s.wav" % name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.astype("<i2").tobytes())
    os.makedirs(os.path.join(ROOT, folder), exist_ok=True)
    out = os.path.join(ROOT, folder, name + ".ogg")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", str(quality), out], check=True)
    os.remove(tmp)
    return os.path.getsize(out)


def main():
    # 사용법: 인자 없이 = 전부 만든다.  인자(이름 앞부분)를 주면 그 이름으로 시작하는 효과음만 저장한다
    # 예: python3 Tools/audio/generate_sounds.py step_ land_ jump  (발소리만 다시 만들 때: 다른 소리 파일은 건드리지 않는다)
    only = tuple(sys.argv[1:])
    total = 0
    for name, data in make_sfx().items():
        if only and not name.startswith(only):
            continue
        total += save("Sfx", name, data, 3)
    if only:
        print("OGG 합계: %.2f MB (일부만 저장)" % (total / 1e6))
        return
    for name, data in make_ambience().items():
        total += save("Ambience", name, data, 1)
    # 배경음악은 generate_music.py가 따로 만든다 (곡 길이가 길고 테마가 많아서 나눴다)
    print("OGG 합계: %.2f MB" % (total / 1e6))


if __name__ == "__main__":
    main()
