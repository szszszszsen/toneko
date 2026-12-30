"""템포, 박자 위치, 마디 첫 박 찾기.

템포는 foobar2000 컴포넌트 foo_vis_s1_timebpm(s1tempo.h)의 전곡 분석을 옮긴 것이다:
타격 곡선의 자기상관으로 대략의 템포를 고르고 1~16박 간격으로 정밀하게 맞춘다.
컴포넌트에는 없는 부분(곡 전체 길이로 0.005 BPM까지 맞추기, 중간에 템포가 바뀌는 곡,
박자 위치와 마디 첫 박)은 여기서 새로 구한다.
"""
import numpy as np

SR = 22050
HOP, FPS = 128, SR / 128      # 템포용 타격 곡선 (1024점)
HOP2, FPS2 = 64, SR / 64      # 위치용 타격 곡선 (256점, 더 촘촘함)
BANDS = ((30, 150), (150, 1500), (1500, 5000), (5000, 11000))
RATIOS = (1, 2, 0.5, 1.5, 2 / 3, 0.75, 4 / 3)  # 같은 템포를 다르게 센 것으로 보는 비율
# 마디 첫 박 판정 가중치. 파일 길이로 첫 박을 확실히 알 수 있는 49곡으로 맞췄다.
# 대역마다 [첫 박, 2·4박, 3박, 엇박]의 타격 세기 4개씩 16개 + 변화량 8개
WEIGHTS = np.array([0.188, 0.433, -0.065, 0.018, 0.081, 0.216, 0.411, 0.12, 0.13, 0.164, 0.176, 0.368, 0.083, -0.101, 0.013, 0.094,
                    0.212, 0.044, 0.327, 0.117, 0.045, 0.506, 0.43, -0.183])


def stft_mag(x, n_fft, hop):
    from analyze import stft_mag as f
    return f(x, n_fft, hop)


def rise(mag):
    v = np.log1p(100 * mag)
    v = np.diff(v, axis=1)
    return np.concatenate([[0], np.maximum(v, 0, out=v).mean(axis=0)]).astype(np.float64)


def detrend(env, fps):
    w = int(0.15 * fps)
    pre, i = np.concatenate([[0], np.cumsum(env)]), np.arange(len(env))
    a, b = np.maximum(i - w, 0), np.minimum(len(env), i + w + 1)
    return np.maximum(env - (pre[b] - pre[a]) / (b - a), 0)


def autocorr(z, n):
    size = len(z) + n
    m = min(k << max(0, int(np.ceil(np.log2(size / k)))) for k in (1, 3, 5, 9, 15, 25, 27, 45, 75, 81, 125))  # 빨리 계산되는 길이
    return np.fft.irfft(np.abs(np.fft.rfft(z, m)) ** 2, m)[:n]


# ---------- 템포 ----------
def component_tempo(env):
    """s1tempo::tempoFromEnvelope"""
    at = lambda v, x: np.interp(x, np.arange(len(v)), v, right=0)
    e = detrend(env, FPS)
    n = min(len(e) // 2, int(4 * 60 * FPS / 90 + 3)) + 2
    r = autocorr(e, n) / (len(e) - np.arange(n))
    b = np.arange(90, 286.01, 0.25)
    lag = 60 * FPS / b
    comb = sum(at(r, lag * k) for k in (1, 2, 3, 4)) / 4 + 0.5 * at(r, lag / 2)
    coarse = b[np.argmax(comb * np.where(b < 120, 0.6, np.where(b > 240, 0.35, 1)))]
    ac = autocorr(env - env.mean(), min(len(env), int(16 * 60 * FPS / (coarse - 2)) + 3))
    t = coarse + np.arange(-200, 201) * 0.01
    return float(t[np.argmax(sum(at(ac, k * 60 / t * FPS) for k in (1, 2, 4, 8, 16)))])


def pulse(e, fps, bpms, ks=(1, 2, 4)):
    """각 템포의 격자에 타격이 모이는 정도 (0~3)"""
    t = np.arange(len(e)) / fps
    return np.array([sum(abs(e @ np.exp(-2j * np.pi * k * b / 60 * t)) for k in ks) for b in np.atleast_1d(bpms)]) / (e.sum() + 1e-9)


def fit_bpm(env):
    b, e = component_tempo(env), detrend(env, FPS)
    f = np.arange(b - 0.3, b + 0.3, 0.005)
    s = pulse(e, FPS, f)
    best = float(f[np.argmax(s)])
    whole = round(best)
    r = pulse(e, FPS, whole)[0] / (s.max() + 1e-9)
    return float(whole) if r > 0.985 or (abs(whole - best) < 0.06 and r > 0.96) else round(best, 3)


def tempo_parts(env):
    """[(시작 초, 끝 초)]. 템포가 오래 바뀌는 곳에서만 나눈다."""
    e, dur, win, hop = detrend(env, FPS), len(env) / FPS, 16, 4
    starts = np.arange(0, dur - win, hop)
    if len(starts) < 8:
        return [(0, dur)]
    cut = lambda v, a: v[int(a * FPS):int((a + win) * FPS)]
    found = [component_tempo(env)] + [component_tempo(cut(env, a)) for a in starts[::2] if cut(e, a).sum() > 0]
    cands = []
    for b in found:  # 비율만 다른 것은 같은 템포로 본다
        if not any(abs(b / (c * r) - 1) < 0.005 for c in cands for r in RATIOS):
            cands.append(b)
    if len(cands) == 1:
        return [(0, dur)]
    grid = np.array([[c * r for r in RATIOS] for c in cands])
    score = np.array([pulse(cut(e, a), FPS, grid.ravel()).reshape(grid.shape).max(axis=1) for a in starts]).T
    loud = np.array([cut(e, a).sum() for a in starts])
    score = score * np.minimum(loud / np.median(loud), 1)
    stay, n = 2.5, len(starts)
    d, back = score[:, 0].copy(), np.zeros(score.shape, dtype=int)
    for i in range(1, n):
        j = int(np.argmax(d))
        back[:, i] = np.where(d >= d[j] - stay, np.arange(len(d)), j)
        d = np.maximum(d, d[j] - stay) + score[:, i]
    path = [int(np.argmax(d))]
    for i in range(n - 1, 0, -1):
        path.append(back[path[-1], i])
    path = path[::-1]
    edges = [0] + [float(starts[i] + win / 2 - hop / 2) for i in range(1, n) if path[i] != path[i - 1]] + [dur]
    return list(zip(edges, edges[1:]))


# ---------- 박자 위치와 마디 첫 박 ----------
class Sound:
    """위치 판정에 쓰는 곡선들. 곡마다 한 번만 만든다."""

    def __init__(self, x):
        f1, f2, f3 = (np.fft.rfftfreq(n, 1 / SR) for n in (256, 1024, 4096))
        mid = stft_mag(x, 1024, HOP)
        self.env = rise(mid)
        self.hits = [(detrend(rise(mid[(f2 >= lo) & (f2 < hi)]), FPS), FPS) for lo, hi in BANDS[:1]]
        del mid
        small = stft_mag(x, 256, HOP2)
        self.fine = detrend(rise(small), FPS2)
        self.hits += [(detrend(rise(small[(f1 >= lo) & (f1 < hi)]), FPS2), FPS2) for lo, hi in BANDS[1:]]
        del small
        big = stft_mag(x, 4096, 512)
        self.big_t = np.arange(big.shape[1]) * 512 / SR
        chroma, bass = np.zeros((12, big.shape[1])), np.zeros((12, big.shape[1]))
        for k in range(np.searchsorted(f3, 45), np.searchsorted(f3, 2000)):
            (bass if f3[k] < 180 else chroma)[round(69 + 12 * np.log2(f3[k] / 440)) % 12] += np.sqrt(big[k])
        ed = np.geomspace(30, 10500, 17)
        bands = np.array([np.log1p(30 * big[(f3 >= a) & (f3 < max(b, a + 6))].mean(axis=0)) for a, b in zip(ed, ed[1:])])
        self.changes = [(chroma, 4, 1), (chroma, 8, 1), (chroma, 16, 1), (bass, 4, 1), (bass, 8, 1), (bands, 8, 0), (bands, 16, 0), (bands, 64, 0)]
        a = np.abs(x)
        self.first = float(np.argmax(a > 0.003 * max(1, np.percentile(a, 99) / 0.3))) / SR
        self.dur = len(x) / SR


def bar_scores(snd, t0, step, end):
    """t0부터 16분음표 간격(step) 칸 16개가 각각 마디 첫 박일 점수"""
    n = int((end - t0) / step)
    if n < 160:
        return None
    st = t0 + np.arange(n) * step
    fold = lambda v, size=16: np.array([v[k::size].mean() if len(v) > k else 0 for k in range(size)])
    rows = []
    for v, fps in snd.hits:
        i, w = np.round(st * fps).astype(int), int(0.02 * fps) + 1
        h = np.max([v[np.clip(i + d, 0, len(v) - 1)] for d in range(-w, w + 1)], axis=0)
        p = fold(np.minimum(h / (h.mean() + 1e-9), 6))
        g = lambda k: np.roll(p, -k)
        rows += [g(0), (g(4) + g(12)) / 2, g(8), (g(2) + g(6) + g(10) + g(14)) / 4]
    idx = np.searchsorted(snd.big_t, np.append(st, st[-1] + step))
    total = lambda m: np.concatenate([np.zeros((len(m), 1)), np.cumsum(m, axis=1)], axis=1)
    for m, w, cosine in snd.changes:  # 앞뒤 w칸의 화음·저음·음색 차이가 8마디 주기로 모이는 자리
        b = np.maximum(idx[1:], idx[:-1] + 1).clip(max=m.shape[1])
        a = np.minimum(idx[:-1], b - 1)
        c = total(m)
        c = total((c[:, b] - c[:, a]) / (b - a))
        v, j = np.zeros(n), np.arange(w, n - w)
        p, q = (c[:, j] - c[:, j - w]) / w, (c[:, j + w] - c[:, j]) / w
        v[j] = (1 - (p * q).sum(axis=0) / (np.linalg.norm(p, axis=0) * np.linalg.norm(q, axis=0) + 1e-6)) if cosine else np.sqrt(((p - q) ** 2).mean(axis=0))
        rows.append(fold(v, 128).reshape(8, 16).max(axis=0))
    X = np.array(rows)
    X = (X - X.mean(axis=1, keepdims=True)) / (X.std(axis=1, keepdims=True) + 1e-6)
    return WEIGHTS @ X


def fit_part(snd, a, z, opening, near_bpm=None):
    """a~z초 구간의 (박 길이, 마디 첫 박 시각)"""
    env = snd.env[int(a * FPS):int(z * FPS)]
    bpm = fit_bpm(env)
    if near_bpm:  # 뒤 구간은 앞 구간과 가까운 쪽으로 센다 (219 대신 109.5)
        bpm = min((bpm, bpm / 2), key=lambda b: abs(np.log(b / near_bpm)))
    return bpm, place(snd, a, z, bpm, opening)


# 마디 첫 박을 곡 전체에서 다시 볼 때의 무게. 손으로 고친 34곡과 고치지 않은 323곡으로 맞췄다
OPENING = (0.7, 0.9, 0.6)             # 0초, 첫 소리, 파일 끝
FAR, NEAR, LAID, PEAK = 0.72, 0.9, 0.75, 0.25  # 4마디 창의 경계, 2마디 창의 경계, 8마디 간격(평균), 8마디 간격(꼭대기)
MARGIN = 0.7                          # 이만큼은 더 나아야 자리를 옮긴다


def borders(snd, t0, step):
    """16분음표 칸마다 앞뒤 1·2·4마디의 소리가 얼마나 다른지. {(무엇, 마디 수): 값들}"""
    st = t0 + np.arange(int((snd.dur - t0) / step)) * step
    tint = snd.changes[5][0]
    tint = (tint - tint.mean(axis=1, keepdims=True)) / (tint.std(axis=1, keepdims=True) + 1e-3)
    out = {}
    for name, m in (("tint", tint), ("chroma", np.log1p(snd.changes[0][0])), ("bass", np.log1p(snd.changes[3][0]))):
        c = np.concatenate([np.zeros((len(m), 1)), np.cumsum(m, axis=1)], axis=1)
        at = lambda t: np.clip(np.round(t * SR / 512).astype(int), 0, m.shape[1])
        side = lambda a, b: (c[:, b] - c[:, a]) / np.maximum(b - a, 1)
        for w in (1, 2, 4):
            far = w * 16 * step
            p, q = side(at(st - far), at(st - 0.02)), side(at(st + 0.02), at(st + far))
            v = np.sqrt(((p - q) ** 2).mean(axis=0)) if name == "tint" else 1 - (p * q).sum(axis=0) / (np.linalg.norm(p, axis=0) * np.linalg.norm(q, axis=0) + 1e-6)
            out[name, w] = np.where((st - far > -4 * step) & (st + far < snd.dur + 4 * step), v, 0)
    return out


def votes(rows):
    """소리가 가장 크게 바뀌는 자리들(16곳까지)이 마디의 몇째 칸에 놓이는지. 칸마다 0~2"""
    v = sum(r / (r.max() + 1e-9) for r in rows)
    left, out = v.copy(), np.zeros(16)
    for _ in range(16):
        k = int(np.argmax(left))
        if left[k] < 0.35 * v.max():
            break
        a = max(0, k - 14)
        out[(a + int(np.argmax(v[a:k + 15]))) % 16] += 1
        left[max(0, k - 48):k + 49] = 0
    return np.minimum(out, 6) / 3


def eights(rows, off, tops):
    """박 자리의 경계 세기를 8마디(32박) 간격으로 모아, 마디 안 네 박 가운데 어디에서 큰지. tops: 앞뒤 두 마디에서 가장 큰 자리만"""
    x = np.zeros(32)
    for r in rows:
        v = r[off::4] / (r[off::4].std() + 1e-9)
        if tops:
            v = np.where([v[i] >= v[max(0, i - 8):i + 9].max() for i in range(len(v))], v, 0)
        x += [v[k::32].mean() if len(v) > k else 0 for k in range(32)]
    m = x.reshape(8, 4).max(axis=0)
    out = np.zeros(16)
    out[off::4] = (m - m.mean()) / (x.std() + 1e-9)
    return out


def reseat(snd, bpm, was):
    """템포가 한결같은 곡의 마디 첫 박(was)을, 소리가 크게 바뀌는 자리가 8마디마다 온다는 것까지 넣어 다시 고른다.
    곡의 시작과 끝에 맞는 자리는 조금 덜 믿는다. 뚜렷이 낫지 않으면 그대로 둔다"""
    step = 15 / bpm
    slot, old = place(snd, 0, snd.dur, bpm, True, True)
    base = bar_scores(snd, slot[0], step, snd.dur)
    if base is None or was != slot[int(np.argmax(old))]:
        return was
    near = lambda x: (slot - x + 8 * step) % (16 * step) - 8 * step
    zero, first, last = OPENING
    score = (base + zero * 4 * np.exp(-(near(0) / 0.01) ** 2) + first * (1.5 * np.exp(-(near(snd.first) / 0.015) ** 2) + np.exp(-(near(snd.first) / 0.035) ** 2))
             + last * 4 * np.exp(-(near(snd.dur) / 0.008) ** 2))
    b, pick = borders(snd, slot[0], step), int(np.argmax(old))
    score += FAR * votes([b["tint", 4], b["chroma", 4], b["bass", 4]]) + NEAR * votes([b["tint", 2], b["bass", 2]])
    score += LAID * eights([b["tint", 1], b["bass", 1]], pick % 4, False) + PEAK * eights([b["tint", 1]], pick % 4, True)
    new = int(np.argmax(score))
    return float(slot[new]) if score[new] - score[pick] > MARGIN else was


def place(snd, a, z, bpm, opening, every=False):
    """템포를 아는 구간의 마디 첫 박 시각. every: 16칸의 시각과 점수"""
    step = 15 / bpm
    e = snd.fine[int(a * FPS2):int(z * FPS2)]
    t = int(a * FPS2) / FPS2 + np.arange(len(e)) / FPS2
    ph = -np.angle(e @ np.exp(-2j * np.pi * t / step)) / (2 * np.pi) * step  # 16분음표 격자의 위치
    t0 = ph + np.ceil((a - 0.012 - ph) / step) * step
    slot = t0 + np.arange(16) * step
    score = bar_scores(snd, t0, step, z)
    if score is None:
        v = np.interp(np.arange(t0, z, step), t, e)
        score = np.tile([v[k::4].mean() if len(v) > k else 0 for k in range(4)], 4) / (v.mean() + 1e-9)
    if opening:  # 마디 첫 박이 0초이거나 첫 소리가 나는 순간인 곡이 많다
        bar = 16 * step
        near = lambda x: (slot - x + bar / 2) % bar - bar / 2
        score = score + 4 * np.exp(-(near(0) / 0.01) ** 2) + 1.5 * np.exp(-(near(snd.first) / 0.015) ** 2) + np.exp(-(near(snd.first) / 0.035) ** 2)
        if z == snd.dur:  # 작업 프로그램에서 마디에 맞춰 잘라 낸 파일은 끝도 마디 경계다
            score = score + 4 * np.exp(-(near(z) / 0.008) ** 2)
    return (slot, score) if every else float(slot[int(np.argmax(score))])


def steadiness(snd, parts):
    """고정된 격자에 실제 타격이 맞는 정도. 1에 가까우면 기계적인 박자, 낮으면 사람이 연주한 박자"""
    got = want = 0
    for a, z, bpm, t0 in parts:
        for s in np.arange(a, z - 8, 8):
            i, j = int(s * FPS2), int((s + 8) * FPS2)
            e = snd.fine[i:j]
            if e.sum() <= 0:
                continue
            t = np.arange(i, i + len(e)) / FPS2 - t0
            c = lambda b, k: e @ np.exp(-2j * np.pi * k * b / 60 * t)
            f = bpm * np.linspace(0.96, 1.04, 33)
            want += max(abs(c(b, 1)) + abs(c(b, 2)) + abs(c(b, 4)) for b in f)
            got += max(c(bpm, 4).real, 0) + abs(c(bpm, 2).real) + abs(c(bpm, 1).real)
    return got / (want + 1e-9)


def refit(base, dur, fix):
    """자동으로 찾은 박(base)에 사용자의 보정 [첫 박 위치, 템포 배율]을 적용한다.
    첫 박 위치는 base의 박 번호, 템포는 2의 거듭제곱(-1이면 절반, 1이면 두 배).
    0초 이전의 마디 첫 박에서 시작해 곡 끝을 덮는 마디까지 돌려준다."""
    first, power = fix
    base, step = np.asarray(base, dtype=float), 2.0 ** -power
    a, z = base[1] - base[0], base[-1] - base[-2]
    reach = int(np.ceil(max(base[0], 0) / a)) + 32  # 앞뒤로 넉넉히 늘려 두고 필요한 만큼 자른다
    after = int(np.ceil(max(dur - base[-1], 0) / z)) + 32
    wide = np.concatenate([base[0] - a * np.arange(reach, 0, -1), base, base[-1] + z * np.arange(1, after + 1)])
    n = np.arange(np.ceil((-reach - first) / (4 * step)) * 4, (len(base) - 1 + after - first) / step + 1e-9)
    beats = np.interp(first + n * step, np.arange(len(wide)) - reach, wide)
    bars = beats[::4]
    i = max(int(np.searchsorted(bars, 0, side="right")) - 1, 0)
    j = max(int(np.searchsorted(bars, dur)), i + 1)
    return beats[i * 4:j * 4 + 1]


def find_parts(snd):
    """[(시작, 끝, BPM, 마디 첫 박 시각)]"""
    parts = []
    for a, z in tempo_parts(snd.env):
        if not parts:
            parts.append((a, z, *fit_part(snd, a, z, True)))
            continue
        a0, _, bpm, t0 = parts[-1]
        new = (a, z, *fit_part(snd, a, z, False, bpm))
        if steadiness(snd, [new]) > max(0.7, steadiness(snd, [(a, z, bpm, t0)]) + 0.2):
            parts.append(new)
        else:  # 새 템포가 뚜렷하지 않으면 나누지 않는다
            parts[-1] = (a0, z, bpm, t0)
    if len(parts) == 1:
        parts = [(0, snd.dur, *fit_part(snd, 0, snd.dur, True))]
    return parts


def track(x):
    """x: 22050Hz 모노. (마디 첫 박에서 시작하는 박 시각들, 템포가 고정인지, 대표 BPM, turns.py가 고쳤는지)"""
    snd = Sound(x)
    parts = find_parts(snd)
    steady = steadiness(snd, parts)
    main = max(parts, key=lambda p: p[1] - p[0])[2]
    from turns import follow, triplets  # turns.py도 이 파일을 쓴다
    if len(parts) == 1 and triplets(snd, main):
        beats, bpm = lay_triplets(x, snd, main * 2 / 3)
        return beats, False, bpm, True
    # 연주처럼 템포가 조금씩 흔들리는지 본다. 정수 BPM에 딱 맞으면 기계 박자일 가능성이 높다
    if steady < (0.5 if main == round(main) else 0.66) and snd.dur > 24:
        real, flat = straighten(x, snd, main)
        snd2 = Sound(flat)
        part = (0, snd2.dur, *fit_part(snd2, 0, snd2.dur, True))
        if steadiness(snd2, [part]) > steady + 0.12:
            beats = lay_beats([part])
            return bend(beats, real), False, part[2], False
    beats = lay_beats(parts)
    turned = follow(snd, parts, beats)  # 구간 몇 개로 다 말할 수 없는 변속. 없으면 위의 결과 그대로다
    if turned:
        return turned[0], False, main, True
    if len(parts) == 1:
        a, z, bpm, t0 = parts[0]
        beats = lay_beats([(a, z, bpm, reseat(snd, bpm, t0))])
    return beats, len(parts) == 1, main, False


def lay_beats(parts):
    beats = np.array([])
    for i, (a, z, bpm, t0) in enumerate(parts):
        beat = 60 / bpm
        if i == 0:
            t0 -= np.ceil(max(t0, 0) / (4 * beat) - 1e-3) * 4 * beat  # 0초 이전의 마디 첫 박부터
            beats = np.arange(t0, z + 1e-6, beat)
            continue
        beats = join(beats, parts[i - 1][2], a, z, bpm, t0)
    return beats


def join(beats, last, a, z, bpm, t0):
    """last BPM으로 놓은 beats에 a초부터 새 템포를 잇는다"""
    beat = 60 / bpm
    t0 -= round((t0 - a) / (4 * beat)) * 4 * beat  # 경계에서 가장 가까운 새 템포의 마디 첫 박
    old = 60 / last
    beats = beats[beats < t0 - old / 2]
    keep = max((len(beats) - 1) // 4 * 4 - 4, 0)  # 이음매의 한두 마디만 살짝 늘이거나 줄인다
    n = max(round((t0 - beats[keep]) / old / 4), 1) * 4
    return np.concatenate([beats[:keep], np.linspace(beats[keep], t0, n, endpoint=False), np.arange(t0, z + 1e-6, beat)])


def lay_triplets(x, snd, bpm):
    """셋잇단 곡의 박 시각들과 BPM. 흔들리는 연주일 수 있어 일정하게 편 음원에서 박을 놓고 원래 시각으로 되돌린다"""
    from turns import strike
    real, flat = straighten(x, snd, bpm, (1, 3, 6), 3)
    even = Sound(flat)
    f = np.arange(bpm * 0.995, bpm * 1.005, 0.005)
    bpm = float(f[np.argmax(pulse(detrend(even.env, FPS), FPS, f, (1, 3, 6)))])
    beat = 60 / bpm
    t0 = strike(even, 2, even.dur - 8, bpm)[1] % beat
    score = bar_scores(even, t0, beat / 4, even.dur)
    t0 += (0 if score is None else int(np.argmax(score[::4]))) * beat
    return bend(lay_beats([(0, even.dur, bpm, t0)]), real), bpm


def bend(beats, real):
    """편 음원에서의 박을 원래 음원의 시각으로"""
    t = np.arange(len(real)) / SR
    out = np.interp(beats, t, real)
    for m, a, r in ((beats < 0, 0, real[0]), (beats > t[-1], t[-1], real[-1])):
        out[m] = r + beats[m] - a
    return out


def straighten(x, snd, bpm, ks=(1, 2, 4), unit=2):
    """흔들리는 템포를 일정하게 편 음원. (편 음원의 각 샘플이 원래 몇 초였는지, 편 음원)"""
    e, n, win = snd.fine, len(snd.fine), int(8 * FPS2)
    t = np.arange(n) / FPS2
    mids = np.arange(0, t[-1], 1.0)
    rates = np.linspace(0.92, 1.08, 65)
    hann = np.hanning(win)
    pad = np.pad(e, win // 2)
    cuts = np.array([pad[int(m * FPS2):int(m * FPS2) + win] for m in mids]) * hann
    tt = np.arange(win) / FPS2
    score = sum(np.abs(cuts @ np.exp(-2j * np.pi * k * bpm / 60 * np.outer(tt, rates))) for k in ks) / (cuts.sum(axis=1, keepdims=True) + 1e-9)
    # 이웃한 1초 사이에는 템포가 조금만 바뀐다고 보고 가장 그럴듯한 곡선을 고른다
    move = 0.12 * np.abs(np.arange(65)[:, None] - np.arange(65))
    d, back = score[0], []
    for row in score[1:]:
        v = d[None] - move
        back.append(v.argmax(axis=1))
        d = v.max(axis=1) + row
    path = [int(d.argmax())]
    for b in back[::-1]:
        path.append(int(b[path[-1]]))
    rate = np.convolve(np.pad(rates[path[::-1]], 2, "edge"), np.ones(5) / 5, "valid")
    flat = np.concatenate([[0], np.cumsum(np.interp(t, mids, rate))[:-1]]) / FPS2
    # 남은 어긋남은 8분음표(셋잇단 곡은 셋잇단음표) 위치를 이어서 따라가며 없앤다
    for _ in range(2):
        ph = np.exp(-2j * np.pi * unit * bpm / 60 * np.pad(flat, win // 2, "edge"))
        c = np.array([(cuts[i] * ph[int(m * FPS2):int(m * FPS2) + win]).sum() for i, m in enumerate(mids)])
        c = np.convolve(np.pad(c, 4, "edge"), np.hanning(11)[1:-1], "valid")
        flat = np.maximum.accumulate(flat + np.interp(t, mids, np.unwrap(np.angle(c)) / (2 * np.pi * unit * bpm / 60)))
    flat -= flat[0]
    grid = np.arange(int(flat[-1] * SR)) / SR
    real = np.interp(grid, flat, t)
    return real, np.interp(real, np.arange(len(x)) / SR, x).astype(np.float32)
