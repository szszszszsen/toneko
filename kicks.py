"""킥(베이스 드럼)이 울리는 시각과 세기를 찾는다. 화면의 박자 효과가 쓴다.

짧은 구간의 대역별 크기 변화를 작은 신경망 몇 개(kicks_net.py)에 넣어, 프레임마다 킥이 시작되는 순간인지 점수를 매긴다.
신경망은 드럼 샘플을 베이스, 기타, 화음, 보컬 소리나 킥이 없는 음악 위에 무작위로 섞은 소리로 맞췄다.
"""
import base64

import numpy as np

from analyze import check, decode

SR, HOP, WIN, N = 44100, 256, 1024, 2048
EDGES = (25, 62, 95, 130, 175, 230, 310, 420, 600, 900, 1400, 2200, 3500, 6000, 12000)
FINE = (30, 45, 60, 78, 98, 125, 160)
SIDE = (25, 130, 310, 900, 3500, 12000)
SPANS = ((-10, -6), (-6, -3), (-3, -1), (-1, 0), (0, 1), (1, 2), (2, 3), (3, 5), (5, 8), (8, 12), (12, 18), (18, 26))  # 앞뒤로 보는 프레임들
SURE = 0.45


def powers(x, win, edges):
    """[프레임, 대역]의 에너지. win: 창의 길이"""
    n = N if win <= WIN else 2 * N
    w = np.hanning(win).astype(np.float32)
    fr = np.lib.stride_tricks.sliding_window_view(np.pad(x, n // 2), n)[::HOP, (n - win) // 2:(n + win) // 2]
    cut = np.searchsorted(np.arange(n // 2 + 1) * SR / n, edges)
    p = np.empty((len(fr), len(edges) - 1), np.float32)
    few = None
    if cut[-1] < 32:  # 필요한 주파수가 몇 개뿐이면 FFT보다 직접 곱하는 쪽이 빠르다
        turn = 2 * np.pi / n * np.arange(win)[:, None] * np.arange(cut[0], cut[-1])
        few = np.concatenate([np.cos(turn), np.sin(turn)], axis=1).astype(np.float32) * w[:, None]
    for i in range(0, len(fr), 512):
        check()
        if few is not None:
            s = (fr[i:i + 512] @ few) ** 2
            s = s[:, :len(few[0]) // 2] + s[:, len(few[0]) // 2:]
            p[i:i + 512] = np.add.reduceat(s, cut[:-1] - cut[0], axis=1)
        else:
            s = np.fft.rfft(fr[i:i + 512] * w, n, axis=1)[:, :cut[-1]]
            p[i:i + 512] = np.add.reduceat(s.real ** 2 + s.imag ** 2, cut[:-1], axis=1)
    return p * (WIN / win)


def levels(y):
    """좌우 신호 -> [프레임, 대역]의 크기(log2). 가운데(좌우 평균), 가운데의 저음을 촘촘히, 양옆(좌우 차이) 순서.
    주변 몇 초의 전체 크기를 기준으로 해서 곡의 음량과 상관없다"""
    mid = (y[0] + y[1]) / 2
    p = powers(mid, WIN, EDGES)
    total = p.sum(axis=1)
    blocks = np.array([v.max() for v in np.array_split(total, max(1, len(total) // 43))])  # 0.25초마다의 최댓값
    near = np.lib.stride_tricks.sliding_window_view(np.pad(blocks, 12, "edge"), 25).mean(axis=1)
    ref = np.interp(np.arange(len(total)), (np.arange(len(near)) + 0.5) * len(total) / len(near), near)
    ref = np.maximum(ref, blocks.max() * 1e-3) + 1e-9
    all_ = np.concatenate([p, powers(mid, 3072, FINE), powers((y[0] - y[1]) / 2, WIN, SIDE)], axis=1)
    return np.log2(all_ / ref[:, None] + 2 ** -14, dtype=np.float32), np.sqrt(p[:, :4].sum(axis=1) / ref)


def sums(v):
    """look()이 쓰는 누적합. 곡마다 한 번만 만든다"""
    return np.concatenate([np.zeros((1, v.shape[1])), np.cumsum(np.pad(v, ((10, 26), (0, 0)), "edge"), axis=0, dtype=np.float64)])


def look(c, at):
    """프레임 at마다 신경망에 넣을 값"""
    return np.concatenate([(c[at + 10 + b] - c[at + 10 + a]) / (b - a) for a, b in SPANS], axis=1).astype(np.float32)


def net():
    """신경망마다 (평균, 표준편차, [(가중치, 더하는 값), ...])"""
    from kicks_net import NETS, SIZES
    out = []
    for data in NETS:
        v = np.frombuffer(base64.b64decode(data), np.float16).astype(np.float32)
        d = SIZES[0]
        mu, sd, v, layers = v[:d], v[d:2 * d], v[2 * d:], []
        for a, b in zip(SIZES, SIZES[1:]):
            layers.append((v[:a * b].reshape(a, b), v[a * b:a * b + b]))
            v = v[a * b + b:]
        out.append((mu, sd, layers))
    return out


def score(c, nets):
    """프레임마다 킥이 시작될 가능성(0~1). 신경망들의 판단을 평균한다"""
    n = len(c) - 37  # 누적합의 앞뒤 덧댄 것을 뺀 프레임 수
    out = np.zeros(n, np.float32)
    for i in range(0, n, 8192):
        at = np.arange(i, min(i + 8192, n))
        seen = look(c, at)
        for mu, sd, layers in nets:
            x = (seen - mu) / sd
            for a, b in layers[:-1]:
                x = np.maximum(x @ a + b, 0)
            a, b = layers[-1]
            out[at] += np.clip((x @ a + b)[:, 0], -30, 30) / len(nets)
    return 1 / (1 + np.exp(-out))


def alike(c, at, s, w):
    """한 곡 안의 킥은 대개 같은 소리다. 점수가 높은 후보들과 얼마나 닮았는지(-1~1). 견줄 것이 모자라면 None"""
    good = np.argsort(-s)[:max(3, int((s > 0.5).sum() * 0.6))]
    good = good[s[good] > 0.5]
    if len(good) < 4:
        return None
    x = ((look(c, at) - w[0][0]) / w[0][1]).reshape(len(at), len(SPANS), -1)[:, 3:9, :9].reshape(len(at), -1)
    x -= x.mean(axis=1, keepdims=True)
    x /= np.linalg.norm(x, axis=1, keepdims=True) + 1e-9
    good = good[np.linspace(0, len(good) - 1, min(len(good), 200)).astype(int)]
    near = x @ x[good].T
    near[good, np.arange(len(good))] = -2  # 자기 자신은 뺀다
    half = max(1, len(good) // 2)
    return np.partition(near, -half, axis=1)[:, -half:].mean(axis=1)  # 가장 닮은 절반과의 평균


def pick(s, low, c, w):
    """점수의 봉우리 -> [[시각, 세기]]"""
    s = np.convolve(s, (0.25, 0.5, 0.25), "same")
    top = np.lib.stride_tricks.sliding_window_view(np.pad(s, 9), 19).max(axis=1)
    at = np.flatnonzero((s >= 0.12) & (s >= top))
    at = at[np.diff(at, prepend=-99) > 9]
    if len(at):
        p = np.log(s[at] / (1 - s[at] + 1e-6))
        same = alike(c, at, s[at], w)
        if same is not None:
            p = 1.74 * p + 5.0 * same - 2.0
        at = at[p > np.log(SURE / (1 - SURE))]
    if not len(at):
        return np.zeros((0, 2), np.float32)
    hit = np.array([low[i:i + 8].max() for i in at])
    return np.stack([at * HOP / SR, np.clip(hit / (np.percentile(hit, 90) + 1e-9), 0.4, 1)], axis=1).astype(np.float32)


def find(path):
    v, low = levels(decode(path))
    c, w = sums(v), net()
    return pick(score(c, w), low, c, w)
