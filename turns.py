"""곡 중간에 바뀌는 템포를 따라간다.

beats.py가 찾은 박자를 먼저 두고, 여기서 뚜렷한 변속이 보일 때만 고친 박자를 돌려준다.
변속이 없으면 None을 돌려주므로 그런 곡의 결과는 달라지지 않는다.
"""
import numpy as np

import beats as B

FPS, WIN, HOP = B.FPS2 / 2, 8, 1.0
GRID = 60 * np.exp(np.arange(0, np.log(4), 0.003))   # 60~240 BPM, 0.3% 간격
ALIKE = 6           # 첫 박을 고를 때 앞 구간의 드럼 자리를 얼마나 따르는지
CARRY = 12          # 마디가 끊기지 않고 이어지는 자리를 얼마나 따르는지
CHORD = 0.3         # 베이스와 화음이 바뀌는 자리를 얼마나 따르는지
HUSH, REST, VAGUE = 0.5, 4, 1.5   # 박이 평소의 이만큼도 안 들리는 때가 이 시간(초)만큼 이어지면 조용한 곳. 거기서 마디 이어짐을 따지는 정도
CHANGE = 0.015      # 이보다 작은 차이는 같은 템포로 본다
SURE = 3            # 이미 나뉘어 있던 구간의 첫 박은 점수 차이가 이보다 클 때만 옮긴다
GAIN, LEAST = 0.12, 0.35   # 새 박이 이만큼은 더 잘 맞고, 이만큼은 맞아야 바꾼다


def moves():
    """템포를 옮기는 데 드는 값. 조금씩 옮기면 싸고, 건너뛰면 비싸다. 3:2나 4:3은 리듬만 달라진 것일 때가 많아 더 비싸다"""
    k = np.log2(GRID)
    far = np.abs(k[:, None] - k)
    cost = 1.5 + 2 * far
    for r in (1.5, 0.75):
        for q in (r, 1 / r, 2 * r, 0.5 / r):
            cost[np.abs(far - abs(np.log2(q))) < 0.012] += 5
    cost[np.abs(far - 1) < 0.012] = 99
    near = np.abs(np.arange(len(GRID))[:, None] - np.arange(len(GRID)))
    return np.where(near < 4, np.minimum(cost, 0.04 * near), cost).astype(np.float32)


def curve(snd):
    """1초마다 가장 그럴듯한 템포와 그 뚜렷함"""
    n = int(WIN * FPS)
    e = snd.fine[:len(snd.fine) // 2 * 2].reshape(-1, 2).sum(axis=1).astype(np.float32)
    pad, mids = np.pad(e, n // 2), np.arange(0, snd.dur, HOP)
    x = np.array([pad[int(m * FPS):int(m * FPS) + n] for m in mids if int(m * FPS) + n <= len(pad)]) * np.hanning(n).astype(np.float32)
    full, t = x.sum(axis=1), np.arange(n) / FPS
    if len(x) < 24 or not (full > 0).any():
        return None
    v = sum(np.abs(x @ np.exp(-2j * np.pi * h * np.outer(t, GRID) / 60).astype(np.complex64)) for h in (1, 2, 4)) / (full[:, None] + 1e-6)
    v *= np.minimum(full / np.median(full[full > 0]), 1)[:, None]
    cost, d, back = moves(), v[0].copy(), []
    for row in v[1:]:
        m = d - cost
        j = m.argmax(axis=1)
        back.append(j)
        d = m[np.arange(len(d)), j] + row
    p = [int(d.argmax())]
    for b in back[::-1]:
        p.append(int(b[p[-1]]))
    p = np.array(p[::-1])
    return p, v[np.arange(len(p)), p]


def flats(p):
    """템포가 머무는 구간들 [처음, 끝, BPM]. 끝도 들어간다"""
    out, i = [], 0
    while i < len(p):
        j = i
        while j + 1 < len(p) and abs(p[j + 1] - p[i]) <= 1:
            j += 1
        if j - i >= 5:
            out.append([i, j, float(GRID[int(np.median(p[i:j + 1]))])])
        i = j + 1
    out = merge(out)
    ends = [s[2] for s in out] + [float(GRID[p[-1]])]
    way = lambda i: (ends[i] / ends[i - 1] - 1, ends[i + 1] / ends[i] - 1)
    on_the_way = lambda i: out[i][1] - out[i][0] < 8 and min(map(abs, way(i))) > CHANGE and way(i)[0] * way(i)[1] > 0
    return merge([s for i, s in enumerate(out) if not i or not on_the_way(i)])   # 서서히 바뀌는 도중에 잠깐 멈춘 듯한 곳은 뺀다


def merge(out):
    """이웃한 구간의 템포가 같으면 하나로"""
    done = []
    for s in out:
        if done and abs(s[2] / done[-1][2] - 1) < CHANGE:
            if s[1] - s[0] > done[-1][1] - done[-1][0]:
                done[-1][2] = s[2]
            done[-1][1] = s[1]
        else:
            done.append(list(s))
    return done


def count_like(bpm, ref):
    """절반이나 두 배로 세어 ref에 가장 가깝게"""
    return min((bpm / 2, bpm, bpm * 2), key=lambda b: abs(np.log(b / ref)) + (0.3 if b > 230 > ref else 0))


def exact(snd, a, z, bpm):
    env = snd.env[int(a * B.FPS):int(z * B.FPS)]
    e, f = B.detrend(env, B.FPS), np.arange(bpm * 0.99, bpm * 1.01, 0.005)
    s = B.pulse(e, B.FPS, f)
    best = float(f[np.argmax(s)])
    whole = round(best)
    r = B.pulse(e, B.FPS, whole)[0] / (s.max() + 1e-9)
    return float(whole) if r > 0.985 or (abs(whole - best) < 0.06 * max(1, 40 / (z - a)) and r > 0.96) else round(best, 3)


def strike(snd, a, z, bpm):
    """a~z초를 bpm으로 셀 때 박마다의 타격이 가장 센 자리. (세기, 박 하나의 시각)"""
    F, i = B.FPS2, max(int(a * B.FPS2) - 3, 0)
    e = snd.fine[i:int(z * F) + 3]
    e, beat = np.max([np.roll(e, k) for k in range(-3, 4)], axis=0), 60 / bpm
    at = a + np.arange(0, beat, 0.006)
    v = e[np.minimum(((at[:, None] + np.arange(int((z - a) / beat) - 1) * beat) * F).astype(int) - i, len(e) - 1)].mean(axis=1)
    top = np.flatnonzero(v > 0.97 * v.max())
    top = top[abs(top - v.argmax()) < 6]
    return float(v.max()), float(at[top].mean())


def triplets(snd, bpm):
    """한 박이 셋으로 나뉘는 곡을 1.5배 빠른 템포로 센 것인가. 리듬이 네 박이 아니라 여섯 박의 간격으로 되풀이되고,
    2/3 템포의 박에 센 타격이 더 앉을 때만 그렇게 본다(보관함 448곡으로 정한 기준)"""
    if snd.dur < 45:
        return False
    unit, F, starts = 30 / bpm, B.FPS2, np.linspace(8, snd.dur - 34, 8)   # unit: 8분음표로 센 셋잇단음표
    seen = []
    for a in starts:
        e = np.convolve(snd.fine[int(a * F):int((a + 26) * F)], np.hanning(15), "same")
        e = e - e.mean()
        r = B.autocorr(e, int(20 * unit * F))
        r = r / (len(e) - np.arange(len(r))) / (r[0] / len(e) + 1e-9)
        seen.append([r[int(k * unit * F * 0.985):int(k * unit * F * 1.015) + 2].max() for k in (3, 4, 6, 8, 12, 16)])
    r3, r4, r6, r8, r12, r16 = np.median(seen, axis=0)
    if r3 - r4 < 0.02 or max(r6, r12) - max(r8, r16) < 0.02:
        return False
    on = lambda a, q: max(strike(snd, a, a + 20, q * k)[0] for k in (0.992, 0.995, 0.998, 1, 1.002, 1.005, 1.008))
    return bool(np.median([on(a, bpm * 2 / 3) / (on(a, bpm) + 1e-9) for a in starts]) > 1.2)


def recount(snd, a, z, bpm, near):
    """새로 찾은 구간의 템포가 실제의 3:2나 4:3으로 잘못 센 값이면 맞는 템포, 아니면 None. 박마다의 타격 세기로 견준다.
    느린 박자는 원래 센 타격에만 앉기 쉬워 더 크게 나아야 한다(템포를 아는 곡들로 잰 기준)"""
    if z - a < 12:
        return None
    on = lambda q: max(strike(snd, a, z, q * k)[0] for k in (0.998, 0.999, 1, 1.001, 1.002))
    was = on(bpm) + 1e-9
    gain, new = max((on(bpm * r) / was / need, bpm * r) for r, need in ((2 / 3, 1.4), (0.75, 1.4), (1.5, 1.15), (4 / 3, 1.15)))
    return count_like(new, near) if gain > 1 else None


def louder(snd, new, beats, a, z):
    """a~z초에서 새 박이 옛 박보다 센 타격에 뚜렷이 더 앉는가"""
    F, i = B.FPS2, int(a * B.FPS2)
    e = snd.fine[i:int(z * F)]
    e = np.max([np.roll(e, k) for k in range(-3, 4)], axis=0)
    on = lambda x: e[((x[(x > a) & (x < z)] - a) * F).astype(int).clip(0, len(e) - 1)].mean() / (e.mean() + 1e-9)
    return on(new) > max(2, 1.5 * on(beats))


def fit(beats, snd, step=2.0, a=0, z=1e9):
    """격자에 타격이 맞는 정도를 step초마다 (4초 창)"""
    fine, F = snd.fine, B.FPS2
    ph = np.interp(np.arange(len(fine)) / F, beats, np.arange(len(beats)))
    out = []
    for m in np.arange(max(a, 2), min(z, snd.dur - 2), step):
        i, j = int((m - 2) * F), int((m + 2) * F)
        e, q = fine[i:j], ph[i:j]
        c = lambda k: e @ np.exp(-2j * np.pi * k * q)
        out.append(((max(c(4).real, 0) + abs(c(2).real) + abs(c(1).real)), e.sum()))
    return np.array(out)


def pattern(snd, a, z, bpm, t0):
    """마디를 16칸으로 접은 대역마다의 타격 세기"""
    step = 15 / bpm
    first = int(np.ceil((a - t0) / step))
    n = np.arange(first, int((z - t0) / step))
    out = []
    for v, fps in snd.hits:
        i, w = np.round((t0 + n * step) * fps).astype(int), int(0.02 * fps) + 1
        h = np.max([v[np.clip(i + d, 0, len(v) - 1)] for d in range(-w, w + 1)], axis=0)
        h = np.minimum(h / (h.mean() + 1e-9), 6)
        q = np.array([h[n % 16 == k].mean() if (n % 16 == k).any() else 0 for k in range(16)])
        out.append((q - q.mean()) / (np.linalg.norm(q - q.mean()) + 1e-9))
    return np.array(out)


def carry(snd, lo, hi, bpm, t0, before):
    """앞 구간의 마디가 끊기지 않고 이어지려면 새 구간의 첫 박이 16칸 가운데 어디여야 하는지의 점수. 바뀌는 때가 타격과 어긋난 만큼 깎는다"""
    i, j = int(max(lo - 4, 0) * B.FPS2), int((hi + 4) * B.FPS2)
    t, e = np.arange(i, min(j, len(snd.fine))) / B.FPS2, snd.fine[i:j]
    on = lambda b, o: np.cumsum(e * (np.cos(8 * np.pi * (t - o) * b / 60) + np.cos(4 * np.pi * (t - o) * b / 60)))
    d = on(before[2], before[3]) - on(bpm, t0)
    bar, step = 240 / before[2], 15 / bpm
    count = np.arange(np.ceil((t[0] - before[3]) / bar * 4), (t[-1] - before[3]) / bar * 4).astype(int)
    cuts = before[3] + count * bar / 4   # 마디 첫 박에서 바뀔 때가 많지만, 마디 중간의 박에서 바뀌기도 한다
    loss = (d.max() - np.interp(cuts, t, d)) / (e.sum() / (t[-1] - t[0]) * bar + 1e-9)
    out = np.full(16, -2.0)
    for c, l, m in zip(cuts, loss, count % 4):
        k = (c - t0) / step
        n = int(round(k))
        out[(n - 4 * m) % 16] = max(out[(n - 4 * m) % 16], -l - 2 * abs(k - n) - 0.3 * (m > 0))
    return out


def hushed(snd, at, bpm, t0, before):
    """바뀌는 때를 끼고 어느 템포의 박도 한동안 들리지 않는가. 그동안은 어느 박에서 바뀌었는지 알 수 없다"""
    F, fine = B.FPS2, snd.fine

    def on(b, o, a, z):
        i, j = int(max(a, 0) * F), int(min(z, snd.dur) * F)
        e = fine[i:j]
        return abs(e @ np.exp(-8j * np.pi * (np.arange(i, i + len(e)) / F - o) * b / 60)) / (e.sum() + 1e-9)

    old, new = (before[2], before[3]), (bpm, t0)
    was, now = on(*old, max(before[0], at - 40), at) + 1e-9, on(*new, at, at + 40) + 1e-9
    still = lambda m: 2 < m < snd.dur - 2 and max(on(*old, m - 2, m + 2) / was, on(*new, m - 2, m + 2) / now) < HUSH
    mid = next((at + d for d in (0, -1, 1, -2, 2) if still(at + d)), None)
    if mid is None:
        return False
    side = lambda s: next((k for k in range(1, 2 * REST + 1) if not still(mid + s * k / 2)), 2 * REST + 1) - 1
    return side(-1) + side(1) >= 2 * REST


def follows(snd, lo, hi, bpm, t0, before, hush):
    """carry()에 무게를 준 값. 조용한 곳에서 바뀌었으면 박의 자리만 따르고, 그 가운데 어느 박이 마디 첫 박인지는 조금만 따른다"""
    v = np.maximum(CARRY * carry(snd, lo, hi, bpm, t0, before), -8)
    return np.maximum(v, np.tile(v.reshape(4, 4).max(axis=0), 4) - VAGUE) if hush else v


def seat(snd, a, z, bpm, got, at=None, rank=None):
    """템포가 바뀐 구간의 마디 첫 박. got: 앞의 구간들. 드럼 자리가 앞과 닮고, 마디가 끊기지 않는 자리를 고른다.
    at: 서서히 바뀌는 동안 이어서 센 마디 첫 박의 시각"""
    t0, step = B.place(snd, a, z, bpm, False), 15 / bpm
    score = bar_scores(snd, a, z, bpm, t0, got)
    if at is None:
        score = score + np.maximum(CARRY * carry(snd, got[-1][1], a, bpm, t0, got[-1]), -8)
    else:
        score = score - CARRY * np.abs(((t0 - at) / step + np.arange(16) + 8) % 16 - 8) / 4
    k = int(np.argmax(score))
    if rank is not None:
        rank.extend((float(score[(k + 4 * m) % 16]), t0 + (k + 4 * m) * step) for m in range(4))   # 같은 박에서 마디 첫 박만 다른 네 자리
    return t0 + k * step


def first_beats(snd, t0, bpm, z):
    """t0부터 16칸이 각각 마디 첫 박일 점수. 드럼과 화음에, 베이스와 화음이 앞뒤 두 박 사이에서 바뀌는 자리를 더해 본다"""
    s, beat, hop = B.bar_scores(snd, t0, 15 / bpm, z), 60 / bpm, 512 / B.SR
    s = np.zeros(16) if s is None else s.copy()
    for k in (0, 3):
        c = np.log1p(snd.changes[k][0])
        sums = np.concatenate([np.zeros((12, 1)), np.cumsum(c, axis=1)], axis=1)
        at = lambda q: np.clip(np.round(q / hop).astype(int), 0, c.shape[1])
        mean = lambda a, b: (sums[:, at(b)] - sums[:, at(a)]) / np.maximum(at(b) - at(a), 1)
        for m in range(4):
            q = t0 + m * beat / 4 + np.arange(int((z - t0) / beat - 0.25)) * beat
            if len(q) < 16:
                continue
            a, b = mean(q - 2 * beat, q - 0.05 * beat), mean(q + 0.1 * beat, q + 2 * beat)
            d = 1 - (a * b).sum(axis=0) / (np.linalg.norm(a, axis=0) * np.linalg.norm(b, axis=0) + 1e-9)
            d = np.minimum(d / (d.mean() + 1e-9), 6)
            v = np.array([d[i::4].mean() for i in range(4)])
            s[m::4] += CHORD * np.clip((v - v.mean()) / (d.std() / np.sqrt(len(d) / 4) + 1e-9), -3, 3)
    return s


def settle(snd, parts, spans, first=True):
    """구간들의 마디 첫 박을 한꺼번에 정한다. 드럼과 화음으로 본 첫 박의 점수, 이웃 구간끼리 드럼 자리가 닮은 정도,
    바뀌는 때에 마디가 끊기지 않고 이어지는 정도를 모두 더해 가장 큰 짝을 고른다. 지금 자리보다 뚜렷하게 나을 때만 옮긴다.
    spans: 이웃한 구간마다 바뀌는 때가 있을 [처음, 끝]"""
    alone = []
    for i, (a, z, bpm, t0) in enumerate(parts):
        if i:
            alone.append(first_beats(snd, t0, bpm, z))
        else:  # 곡의 시작에 맞는 자리까지 본다
            slot, s = B.place(snd, a, z, bpm, True, True)
            alone.append(np.roll(s, -int(round((t0 - slot[0]) * bpm / 15))) if first else np.where(np.arange(16) == 0, 0, -99.0))
    links = []
    for (a, z, b, t), (a1, z1, bpm, t0), (lo, hi) in zip(parts, parts[1:], spans):
        cut = border(snd, lo, hi, (b, t), (bpm, t0))
        was, now = pattern(snd, max(a, z - 40), z, b, t), pattern(snd, a1, min(z1, a1 + 40), bpm, t0)
        like = ALIKE * np.array([(was * np.roll(now, -k, axis=1)).sum() for k in range(16)]) / len(was)
        hush = hushed(snd, cut, bpm, t0, (a, z, b, t))
        links.append([np.roll(like, j) + follows(snd, cut, cut, bpm, t0, (a, z, b, t + j * 15 / b), hush) for j in range(16)])
    d, back = alone[0], []
    for s, c in zip(alone[1:], links):
        m = d[:, None] + np.array(c)
        back.append(m.argmax(axis=0))
        d = m.max(axis=0) + s
    now = sum(s[0] for s in alone) + sum(c[0][0] for c in links)
    if d.max() < now + SURE:
        return None
    k = [int(d.argmax())]
    for b in back[::-1]:
        k.append(int(b[k[-1]]))
    return [(a, z, b, t + ((j + 8) % 16 - 8) * 15 / b) for (a, z, b, t), j in zip(parts, k[::-1])]


def relay(snd, parts, spans):
    """구간들을 실제로 바뀌는 자리에서 이은 박"""
    out = B.lay_beats([parts[0]])
    for (_, _, b, t), (a, z, bpm, t0), (lo, hi) in zip(parts, parts[1:], spans):
        cut = border(snd, lo, hi, (b, t), (bpm, t0))
        long = np.concatenate([out[out <= cut + 1], np.arange(out[-1] + 60 / b, cut + 1, 60 / b)])
        out = sew(long, b, cut, z, bpm, t0)
    return out


def bar_scores(snd, a, z, bpm, t0, got):
    """t0부터 16칸이 각각 마디 첫 박일 점수. 앞의 구간들과 드럼 자리가 닮은 쪽을 높게 본다"""
    score = first_beats(snd, t0, bpm, z)
    like = max(got, key=lambda g: g[1] - g[0])
    was, now = pattern(snd, max(like[0], like[1] - 40), *like[1:]), pattern(snd, a, min(z, a + 40), bpm, t0)
    return score + ALIKE * np.array([(was * np.roll(now, -k, axis=1)).sum() for k in range(16)]) / len(was)


def keep(t0, bpm, hi, ref):
    """첫 구간의 템포를 다시 쟀을 때, 처음 찾은 격자 ref의 마디 첫 박에 가장 가까운 16분음표 자리. 템포만 다듬고 박 자리는 뒤집지 않는다"""
    if not ref:
        return t0
    step, bar = 15 / bpm, 240 / ref[2]
    mid = ref[3] + round((min(hi, ref[1]) / 2 - ref[3]) / bar) * bar   # 구간 가운데쯤의 마디 첫 박
    at = mid - round((mid - t0) / (240 / bpm)) * 240 / bpm
    return t0 + round((at - t0) / step) * step


def sits(snd, a, z, bpm, t0):
    """a~z초의 타격이 이 격자의 16분음표 자리에 앉는가. 앞뒤가 밀린 구간에 옛 기준 시각을 그대로 쓰지 않게 한다"""
    i, j = int(a * B.FPS2), int(z * B.FPS2)
    c = snd.fine[i:j] @ np.exp(-8j * np.pi * (np.arange(i, i + len(snd.fine[i:j])) / B.FPS2 - t0) * bpm / 60)
    return c.real > 0.8 * abs(c)


def border(snd, lo, hi, old, new):
    """old 격자에서 new 격자로 넘어가는 때. old, new는 (BPM, 기준 시각)"""
    i, j = int(max(lo, 0) * B.FPS2), int(hi * B.FPS2)
    t, e = np.arange(i, min(j, len(snd.fine))) / B.FPS2, snd.fine[i:j]
    on = lambda g: np.cumsum(e * (np.cos(8 * np.pi * (t - g[1]) * g[0] / 60) + np.cos(4 * np.pi * (t - g[1]) * g[0] / 60)))
    a, b = on(old), on(new)
    return float(t[np.argmax(a - b)])


def glide(snd, a, z, rate, start, before):
    """a초에 start박이던 것을 rate(BPM 곡선)로 이어 z초까지 센다. before(그 앞의 박 시각들)에서의 타격 버릇과 견주어 어긋남을 없앤 (시각, 박 번호)"""
    F, ks = B.FPS2, (1, 2, 4)
    t = np.arange(int(a * F), min(int(z * F), len(snd.fine))) / F
    e, w = snd.fine[int(a * F):int(a * F) + len(t)], int(4 * F)
    ph = start + np.concatenate([[0], np.cumsum(rate(t) / 60)[:-1]]) / F
    i, j = int(max(a - 24, before[0], 0) * F), int(a * F)
    was = np.interp(np.arange(i, j) / F, before, np.arange(len(before)))
    habit = [snd.fine[i:j] @ np.exp(-2j * np.pi * k * was) / (snd.fine[i:j].sum() + 1e-9) for k in ks]
    pad, wide, mids, h = np.pad(e, w // 2), np.pad(ph, w // 2, "edge"), np.arange(0, len(t), int(F / 2)), np.hanning(w)
    off = np.arange(-75, 76) * 0.02   # 어긋난 박
    good = np.zeros((len(mids), len(off)))
    for k, b in zip(ks, habit):
        u = np.exp(-2j * np.pi * k * wide)
        c = np.array([(pad[m:m + w] * h * u[m:m + w]).sum() / ((pad[m:m + w] * h).sum() + 1e-6) for m in mids])
        good += (c[:, None] * np.exp(-2j * np.pi * k * off) * np.conj(b)).real
    steps = np.arange(-3, 4)
    d, back = np.where(off == 0, 0, -1e9), []
    for g in good:
        m = np.array([np.concatenate([np.full(max(s, 0), -1e9), d[max(-s, 0):len(d) - max(s, 0)], np.full(max(-s, 0), -1e9)]) - 0.012 * s * s for s in steps])
        q = m.argmax(axis=0)
        back.append(q)
        d = m[q, np.arange(len(d))] + g
    q = [int(d.argmax())]
    for b in back[:0:-1]:
        q.append(q[-1] - int(steps[b[q[-1]]]))
    path = np.convolve(np.pad(off[q[::-1]], 3, "edge"), np.hanning(9)[1:-1] / np.hanning(9).sum(), "valid")
    ph = ph + np.interp(np.arange(len(t)), mids, path - path[0])
    return t, np.maximum.accumulate(ph)


def slide(snd, out, p, a, z, bpm):
    """박 out을 a초부터 템포 곡선 p를 따라 z초까지 이어 센다. (박 시각들, 시각, 박 번호)"""
    k = max(int(np.searchsorted(out, a)) - 1, 0)
    c = np.array([count_like(GRID[q], bpm) for q in p])
    beat = out[k + 1] - out[k] if k + 1 < len(out) else 60 / bpm
    smooth = np.convolve(np.pad(c, 2, "edge"), np.ones(5) / 5, "valid")
    t, ph = glide(snd, a, z, lambda x: np.interp(x, np.arange(len(c)), smooth), k + (a - out[k]) / beat, out[:k + 2])
    return np.concatenate([out[:k + 1], np.interp(np.arange(k + 1, int(ph[-1]) + 1), ph, t)]), t, ph


def build(snd, parts, old):
    """flats()의 구간들 사이를, 한 번에 바뀌는 것과 서서히 바뀌는 것 가운데 타격에 더 맞는 쪽으로 이어 박을 놓는다"""
    p, segs = parts["path"], parts["flats"]
    got, near, notes, known, ranks, swung = [], None, [], [], {}, []
    for i, (a, z, b) in enumerate(segs):
        lo, hi = a if i else 0, snd.dur if i == len(segs) - 1 and z >= len(p) - 4 else z
        ref = next((q for q in old if min(q[1], hi) - max(q[0], lo) > 0.5 * (hi - lo) and abs(count_like(b, q[2]) / q[2] - 1) < 0.004), None)
        other = None
        same = next((g for g in got if abs(count_like(b, g[2]) / g[2] - 1) < 0.004), None)
        if ref and ref[0] > lo - 8 and ref[1] < hi + 8:  # 이미 맞게 찾은 구간은 그 값을 그대로 쓴다
            bpm = ref[2]
        else:  # 다른 템포까지 섞어서 잰 값일 수 있어 이 구간만으로 다시 잰다
            bpm = ref[2] if ref else count_like(b, near or old[0][2])
            other = recount(snd, lo, hi, bpm, near) if i and not ref and not same else None
            bpm = exact(snd, lo, hi, other or bpm)
            if same and abs(bpm / same[2] - 1) < 0.002:  # 처음 템포로 돌아왔다
                bpm = same[2]
        if ref and (i == 0 or abs(ref[0] - lo) < 8) and sits(snd, lo, hi, bpm, ref[3]):
            t0 = ref[3]
            known.append(i)
        else:
            t0 = seat(snd, lo, hi, bpm, got, rank=ranks.setdefault(i, [])) if i else keep(B.place(snd, lo, hi, bpm, True), bpm, hi, ref)
        if other:  # 스윙이면 16분음표로 맞춘 자리가 밀리므로 박의 타격에 바로 맞춘다
            swung.append(i)
            at, beat = strike(snd, lo, hi, bpm)[1], 60 / bpm
            on_beat = lambda q: at + round((q - at) / beat) * beat
            t0, ranks[i] = on_beat(t0), [(s, on_beat(q)) for s, q in ranks[i]]
        got.append((lo, hi, bpm, t0))
        near = bpm
    out = B.lay_beats([(0, got[0][1], got[0][2], got[0][3])])
    for i in range(len(got) - 1):
        bpm, t0, (_, nz, nb, nt) = got[i][2], got[i][3], got[i + 1]
        j0, j1 = segs[i][1], segs[i + 1][0]
        cut = border(snd, j0 - 3, j1 + 3, (bpm, t0), (nb, nt))
        long = np.concatenate([out, np.arange(out[-1] + 60 / bpm, cut + 1, 60 / bpm)])
        tries = [(s, q, sew(long, bpm, cut, nz, nb, q)) for s, q in ranks.get(i + 1) or [(0, nt)]]
        _, nt, step = max(tries, key=lambda w: w[0] + 20 * near_fit(w[2], snd, cut - 5, cut + 5))   # 이음매에서 박이 가장 덜 눌리는 마디 첫 박
        pick, note = step, ("step", round(cut, 1), bpm, nb)
        if j1 - j0 >= 4:
            soft, t, ph = slide(snd, out, p, max(j0 - 2.0, 0), min(j1 + 2.0, snd.dur), bpm)
            bar = np.arange(int(np.ceil(ph[0] / 4)) * 4, ph[-1], 4)
            if len(bar):  # 이어서 센 마디에 다음 구간의 격자를 맞춘다
                at, beat = float(np.interp(bar[-1], ph, t)), 60 / nb
                fits, tries = near_fit(step, snd, j0 - 2, min(j1 + 8, nz)) + 0.06, [nt]
                if i + 1 in known:  # 이미 맞게 찾은 구간의 자리를 먼저 보고, 이어서 센 마디와 반 박씩 어긋나면 그쪽도 본다
                    tries.append(nt + round((at - nt) / (beat / 2)) * beat / 2)
                else:
                    tries = [seat(snd, segs[i + 1][0], nz, nb, got[:i + 1], at)]
                for on in tries:
                    on += round((at - on) / (4 * beat)) * 4 * beat
                    s = np.concatenate([soft[:int(bar[-1])], np.arange(on, nz + 1e-6, beat)])
                    v = near_fit(s, snd, j0 - 2, min(j1 + 8, nz))
                    if (np.diff(s) > 0.1).all() and v > fits:
                        pick, note, best, fits = s, ("glide", j0, j1, bpm, nb), on, v + 0.02
                if note[0] == "glide":
                    nt = best
        out = pick
        got[i + 1] = got[i + 1][:2] + (nb, nt)
        notes.append(note)
    bpm, end = got[-1][2], segs[-1][1]
    if parts["tail"]:  # 끝에서 점점 느려지거나 빨라진다
        out = slide(snd, out, p, max(end - 2.0, 0), snd.dur, bpm)[0]
        notes.append(("glide", end, len(p) - 1, bpm, None))
    if out[-1] < snd.dur:
        last = out[-1] - out[-2]
        out = np.concatenate([out, np.arange(out[-1] + last, snd.dur + 1e-6, last)])
    return out, notes, got, known, swung


def sew(beats, last, cut, z, bpm, t0):
    """박을 센 순서가 맞아떨어지면 바뀌는 그 자리에서 바로 새 템포로 넘어가고, 아니면 이음매의 마디를 늘이거나 줄여 잇는다"""
    beat, best = 60 / bpm, None
    for j in range(max(int(np.searchsorted(beats, cut)) - 3, 4), min(int(np.searchsorted(beats, cut)) + 2, len(beats))):
        want = beats[j - 1] + (60 / last + beat) / 2
        first = t0 + (j % 4 + 4 * round((want - t0 - j % 4 * beat) / (4 * beat))) * beat   # j번째 박이 될 새 격자의 자리
        gap = abs(first - want) / beat
        if gap < 0.2 and (best is None or gap + 0.05 * abs(first - cut) / beat < best[0]):
            best = gap + 0.05 * abs(first - cut) / beat, j, first
    if best is None:
        return B.join(beats, last, cut, z, bpm, t0)
    return np.concatenate([beats[:best[1]], np.arange(best[2], z + 1e-6, beat)])


def near_fit(beats, snd, a, z):
    v = fit(beats, snd, a=a, z=z)
    return v[:, 0].sum() / (v[:, 1].sum() + 1e-9) if len(v) else 0


def clear(v, bpm, near):
    """better()의 값 v로 보아 변속이 뚜렷한가. 옆 템포와 딱 3:2나 4:3이면 리듬만 바뀐 것일 때가 많아 훨씬 뚜렷해야 한다.
    5:4는 옛 박에도 타격이 여전히 잘 맞을 때만 그렇게 본다"""
    ratios = (1.5, 2 / 3, 0.75, 4 / 3) + ((1.25, 0.8) if v[0] > 0.35 else ())
    same = any(abs(bpm * k / (b * r) - 1) < 0.008 for b in near for r in ratios for k in (0.5, 1, 2))
    return v[1] >= max(LEAST, v[0] + (0.4 if same else GAIN)) or not same and v[1] > 0.33 and v[1] > v[0] + 0.18


def better(snd, x, new, a, z, beats, least=3):
    """a~z초에서 새 박이 옛 박보다 타격에 더 맞는 정도. 두 박이 같은 곳은 빼고 본다"""
    y = fit(new, snd)
    k = min(len(x), len(y))
    t = np.arange(2, snd.dur - 2, 2.0)[:k]
    gap = lambda b: 60 / np.diff(b)
    turn = (np.abs(np.interp(t, new[1:], gap(new)) / np.interp(t, beats[1:], gap(beats)) - 1) > 0.004) & (t >= a) & (t <= z)
    if turn.sum() < least:
        return None
    was, now = (float(v[:k][turn, 0].sum() / (v[:k][turn, 1].sum() + 1e-9)) for v in (x, y))
    return was, now, int(turn.sum() * 2)


def search(snd, old, beats, p):
    """템포 곡선 p에서 old에 없는 변속을 찾는다"""
    segs, x, open_end = flats(p), None, True
    while segs and len(segs) <= 14:
        tail = open_end and segs[-1][1] < len(p) - 7 and abs(p[-1] - p[segs[-1][1]]) * 0.003 > 0.03
        if len(segs) == 1 and not tail:
            return None
        x = fit(beats, snd) if x is None else x
        made = build(snd, dict(path=p, flats=segs, tail=tail), old)
        if made is None or (np.diff(made[0]) <= 0.1).any():
            return None
        new, notes, got, known, swung = made
        weak = []   # 새로 찾은 구간마다 따로 확인하고, 뚜렷하지 않은 것부터 하나씩 뺀다
        for i, (s, g) in enumerate(zip(segs, got)):
            if i in known:   # 새로 찾은 것이 아니다
                continue
            if i in swung and louder(snd, new, beats, g[0], g[1]):   # 16분음표에 앉지 않는 스윙은 아래의 점수로는 가릴 수 없다
                continue
            v = better(snd, x, new, g[0], g[1], beats, min(3, max(1, int((g[1] - g[0]) / 6))))
            side = got[max(i - 1, 0):i] + got[i + 1:i + 2]
            apart = min(((g[1] - q[1] if q[0] < g[0] else q[0] - g[0]) * abs(g[2] - count_like(q[2], g[2])) / 60 for q in side), default=9)   # 옆 템포로 셌을 때와 벌어지는 박 수
            if v and (apart < 1 and v[1] < v[0] + 0.25 or not clear(v, g[2], [q[2] for q in side])):   # 한 박도 벌어지지 않는 짧은 변속은 잠깐 흔들린 것과 가리기 어려워 더 뚜렷해야 한다
                weak.append((v[1] - v[0], s))
        if weak and len(segs) > 1:
            out = min(weak, key=lambda w: w[0])[1]
            if out is segs[-1] and any(abs(out[2] / segs[-2][2] / (q * k) - 1) < 0.012 for q in (1.5, 0.75, 1.25, 0.8) for k in (0.5, 1, 2)):
                open_end = False   # 리듬만 바뀐 끝을 서서히 바뀌는 끝으로 다시 잡지 않는다
            segs = merge([s for s in segs if s is not out])
            continue
        v = better(snd, x, new, 0, snd.dur, beats, 2)
        if v is None or not (clear(v, 1, ()) or swung):
            return None
        spans = [(segs[i][1] - 3, segs[i + 1][0] + 3) for i in range(len(segs) - 1)]
        return new, dict(was=v[0], now=v[1], secs=v[2], notes=notes, parts=got, spans=spans)
    return None

def follow(snd, old, beats):
    """old: beats.find_parts의 구간들, beats: 그것으로 놓은 박. 더 잘 맞는 박을 찾으면 (박 시각들, 설명)"""
    r = curve(snd)
    if r is None:
        return None
    found = search(snd, old, beats, r[0])
    if found and any(n[0] != "step" for n in found[1]["notes"]):
        return found   # 서서히 바뀌는 곳은 박을 이어서 세었다
    parts = found[1]["parts"] if found else [tuple(q) for q in old]
    if len(parts) < 2:
        return found
    if found:
        spans = found[1]["spans"]
    else:
        segs, spans = flats(r[0]), []
        for q in parts[1:]:  # 템포 곡선에서 같은 때에 바뀌는 곳을 찾아 자리를 좁힌다. 서서히 바뀌면 이렇게 이을 수 없다
            near = min(zip(segs, segs[1:]), key=lambda s: abs((s[0][1] + s[1][0]) / 2 - q[0]), default=None)
            if near is None or abs((near[0][1] + near[1][0]) / 2 - q[0]) > 8:
                spans.append((q[0] - 8, q[0] + 8))
            elif near[1][0] - near[0][1] >= 7:
                return None
            else:
                spans.append((near[0][1] - 3, near[1][0] + 3))
    moved = settle(snd, parts, spans)
    if moved is None:
        return found
    out = relay(snd, moved, spans)
    if (np.diff(out) <= 0.1).any():
        return found
    if out[-1] < snd.dur:
        out = np.concatenate([out, np.arange(2 * out[-1] - out[-2], snd.dur + 1e-6, out[-1] - out[-2])])
    return out, dict(parts=moved, notes=[("settle", parts)])
