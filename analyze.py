"""음원 하나를 분석해 화면이 쓰는 data.z, spec.z 를 만든다 (store.py).

사용: python analyze.py <음원> <출력 폴더>
"""
import base64
import json
import re
import struct
import sys
import threading
from concurrent.futures import ThreadPoolExecutor
from itertools import chain
from pathlib import Path

import av
import numpy as np
import soxr

import beats as beat_finder
import store
from engine import frames, load
from data_version import DATA_VERSION, TURNS

SR = 44100
HOP = 1024


class Stopped(Exception):
    """더 필요 없어져 도중에 그만두었다"""


here = threading.local()  # here.asked: 그만두라는 신호 (worker.py). 없으면 끝까지 한다


def listen(asked):
    here.asked = asked


def check():
    asked = getattr(here, "asked", None)
    if asked and asked.is_set():
        raise Stopped


def team(n):
    """일을 나눠 맡을 스레드들. 그만두라는 신호를 함께 듣는다"""
    return ThreadPoolExecutor(n, initializer=listen, initargs=(getattr(here, "asked", None),))


def gather(pieces):
    """[채널, 표본] 조각들을 이어 하나로. 옮긴 조각은 바로 놓아주어 곡 전체를 두 벌 들고 있지 않는다"""
    blocks, some = [], []
    for p in pieces:
        some.append(p)
        if len(some) == 500:
            blocks.append(np.concatenate(some, axis=1))
            some = []
    if some or not blocks:
        blocks.append(np.concatenate(some, axis=1))
    y, at = np.empty((len(blocks[0]), sum(b.shape[1] for b in blocks)), dtype=blocks[0].dtype), 0
    for i, b in enumerate(blocks):
        y[:, at:at + b.shape[1]] = b
        at += b.shape[1]
        blocks[i] = b = None
    return y


def decode(path):
    with load(path) as c:
        if not c.streams.audio:
            raise ValueError("This file has no audio.")
        rs = av.AudioResampler(format="fltp", layout="stereo", rate=SR)

        def pieces():
            for frame in frames(c, c.streams.audio[0]):
                check()
                yield from (f.to_ndarray() for f in rs.resample(frame))
            yield from (f.to_ndarray() for f in rs.resample(None))

        y = gather(pieces())
    if y.shape[1] < SR * 5:
        raise ValueError("Audio shorter than 5 seconds can't be analyzed.")
    return y


# ---------- TP, RMS MAX ----------
def levels(path):
    """0.02초마다의 [true peak, 평균 제곱] (float32, 1.0 = 0dB). 원본 샘플레이트 그대로, 자르지 않은 신호를 잰다.
    true peak은 foobar2000의 foo_vis_s1_loudness와 같은 계산: 4배로 촘촘히 이어(Blackman 창 sinc, 위상당 12탭) 좌우 가운데 큰 값
    평균 제곱은 foo_vis_s1_lhistory의 RMS max에 쓴다: 좌우 평균, 필터 없음. 다 차지 않은 마지막 칸은 NaN"""
    with load(path) as c:
        rs, rates = av.AudioResampler(format="fltp"), []

        def pieces():
            for frame in chain(frames(c, c.streams.audio[0]), [None]):
                check()
                for f in rs.resample(frame):
                    rates.append(f.sample_rate)
                    yield f.to_ndarray()[:2]

        y = gather(pieces())
    sr = rates[0]
    n = np.arange(48)
    h = np.sinc((n - 23.5) / 4) * (0.42 - 0.5 * np.cos(2 * np.pi * n / 47) + 0.08 * np.cos(4 * np.pi * n / 47))
    size = y.shape[1]
    at = np.ceil(np.arange(int(np.ceil(size / sr * 50))) * sr / 50).astype(int)
    at = at[at < size]
    out = np.empty((len(at), 2), dtype="<f4")
    for i in range(0, len(at), 500):  # 10초씩. 앞 11표본은 필터가 이어지는 부분
        check()
        now = at[i:i + 500]
        z = at[i + 500] if i + 500 < len(at) else size
        lead = min(now[0], 11)
        x = y[:, now[0] - lead:z].astype(np.float64)
        top = np.abs(x).max(axis=0)
        if sr < 176400:
            for p in range(4):
                taps = h[p::4] / h[p::4].sum()
                for ch in x:
                    np.maximum(top, np.abs(np.convolve(ch, taps)[:len(ch)]), out=top)
        now = now - now[0]
        out[i:i + 500, 0] = np.maximum.reduceat(top[lead:], now)
        x = x[:, lead:]
        out[i:i + 500, 1] = np.add.reduceat((x * x).mean(axis=0), now) / np.diff(now, append=x.shape[1])
    if size < len(at) * sr / 50:
        out[-1, 1] = np.nan
    return out


# ---------- 파일 정보 ----------
def fix_text(v):
    """v: 태그의 바이트를 latin-1로 읽은 것. UTF-8이 아니면 옛 한글 태그(CP949)로 보고, CP949가 UTF-8로 한 번 더 바뀌어 있어도 되돌린다."""
    raw = (v or "").replace("\0", " ").strip().encode("latin-1", "replace")
    for enc in ("utf-8", "cp949", "latin-1"):
        try:
            v = raw.decode(enc)
            break
        except UnicodeError:
            continue
    try:
        k = v.encode("latin-1").decode("cp949")
        return k if re.search("[가-힣]", k) else v
    except UnicodeError:
        return v


def mp3_header(path):
    """첫 프레임의 Xing/LAME 정보에서 (프로필, 인코더)를 읽는다."""
    with open(path, "rb") as f:
        h = f.read(10)
        skip = 0
        if h[:3] == b"ID3":
            skip = 10 + sum((b & 127) << s for b, s in zip(h[6:10], (21, 14, 7, 0)))
        f.seek(skip)
        d = f.read(8192)
    i = max(d.find(b"Xing"), d.find(b"Info"))
    if i < 0:
        return "", ""
    d += b"\0" * 128  # 정보가 읽은 부분의 끝에 걸렸다
    flags = struct.unpack(">I", d[i + 4:i + 8])[0]
    at = i + 8 + 4 * (flags & 1) + 4 * (flags >> 1 & 1) + 100 * (flags >> 2 & 1)
    quality = None
    if flags & 8:
        quality = struct.unpack(">I", d[at:at + 4])[0]
        at += 4
    tag = d[at:at + 10]
    tool = tag[:9].decode("ascii", "ignore").strip("\0 .U") if tag[:4] in (b"LAME", b"Lavc", b"Lavf", b"GOGO") else ""
    method = tag[9] & 15 if tool.startswith("LAME") else 0
    if d[i:i + 4] == b"Info" or method in (1, 8):
        return "CBR", tool
    if method in (2, 9):
        return "ABR", tool
    v = f" V{(100 - quality) // 10}" if tool.startswith("LAME") and quality is not None and 0 < quality <= 100 else ""
    return "VBR" + v, tool


def probe(path, name):
    """재생목록과 METADATA 패널에 쓰는 파일 정보. 태그가 없으면 빈 문자열."""
    path, ext = Path(path), Path(name).suffix.lower().lstrip(".")
    with load(path, metadata_encoding="latin-1") as c:
        if not c.streams.audio:
            raise ValueError("This file has no audio.")
        st = c.streams.audio[0]
        cc = st.codec_context
        tags = {k.lower(): fix_text(v) for k, v in {**st.metadata, **c.metadata}.items()}
        rate = cc.bit_rate if c.streams.video and cc.bit_rate else c.bit_rate or cc.bit_rate or 0
        codec, fmt, bits = cc.name, cc.format.name, cc.format.bits
        raw_bits = getattr(cc, "bits_per_coded_sample", 0) or bits
        info = dict(dur=round((c.duration or 0) / 1e6, 3), rate=cc.sample_rate, channels=cc.layout.nb_channels, kbps=round(rate / 1000))
        aac = str(cc.profile or "")
    profile, tool, lossless = "", "", False
    if codec.startswith("mp3"):
        codec = "MP3"
        profile, tool = mp3_header(path)
    elif codec.startswith("pcm"):
        m = re.search(r"([sfu])(\d+)", codec)
        codec, lossless = "PCM", True
        profile = f"{m[2]}-bit" + (" float" if m[1] == "f" else "") if m else ""
    elif codec in ("flac", "alac"):
        codec, lossless = codec.upper(), True
        profile = f"{24 if raw_bits == 32 and fmt.startswith('s32') else raw_bits}-bit"
    else:
        codec, profile = codec.upper(), aac
    tool = ("" if tool.startswith("Lav") else tool) or tags.get("encoder", "") or tags.get("encoded_by", "") or tags.get("software", "")
    return dict(title=tags.get("title") or Path(name).stem, artist=tags.get("artist", ""), album=tags.get("album", ""),
                albumArtist=tags.get("album_artist", ""), track=tags.get("track", "") or tags.get("tracknumber", ""), disc=tags.get("disc", ""), ext=ext, codec=codec,
                profile=profile, lossless=lossless, tool=tool, **info)


# ---------- 스펙트로그램 ----------
SPEC_BINS, SPEC_FPS = 160, 50


def stft_blocks(x, n_fft, hop):
    """(시작 프레임, 크기[프레임, 주파수])를 조금씩 내놓는다. 곡 전체를 한꺼번에 담지 않아 메모리를 적게 쓴다."""
    padded = np.pad(x, n_fft // 2)
    frames = np.lib.stride_tricks.sliding_window_view(padded, n_fft)[::hop]
    win = (0.5 - 0.5 * np.cos(2 * np.pi * np.arange(n_fft) / n_fft)).astype(np.float32)
    step = max(16, (1 << 20) // n_fft)
    for i in range(0, len(frames), step):
        check()
        yield i, np.abs(np.fft.rfft(frames[i:i + step] * win, axis=1))


def stft_mag(x, n_fft, hop, lo=0, hi=None):
    """[주파수 lo~hi칸, 프레임]"""
    out = np.empty((len(range(n_fft // 2 + 1)[lo:hi]), len(x) // hop + 1), dtype=np.float32)
    for i, m in stft_blocks(x, n_fft, hop):
        out[:, i:i + len(m)] = m[:, lo:hi].T
    return out


def write_spectrogram(out, x):
    """한 채널로 합친 신호 x -> spec.z (프레임마다 20Hz~20kHz 로그 간격 160칸, 0~255 = -85~-10dB)"""
    out = Path(out)
    edges = np.geomspace(20, 20000, SPEC_BINS + 1)
    centres = np.sqrt(edges[1:] * edges[:-1])
    hop = SR // SPEC_FPS
    res = np.zeros((len(x) // hop + 1, SPEC_BINS), dtype=np.uint8)

    def fill(n_fft, lo, hi):
        freqs = np.fft.rfftfreq(n_fft, 1 / SR)
        cells = [(i, *np.searchsorted(freqs, edges[i:i + 2])) for i in np.flatnonzero((centres >= lo) & (centres < hi))]
        for f, mag in stft_blocks(x, n_fft, hop):
            mag /= n_fft / 4
            for i, a, b in cells:
                if b > a:
                    v = mag[:, a:b].max(axis=1)
                else:
                    p = centres[i] / freqs[1]
                    k = int(p)
                    v = mag[:, k] * (1 - p + k) + mag[:, k + 1] * (p - k)
                # 고음일수록 약한 음악의 특성을 옥타브당 3dB 보정
                db = 20 * np.log10(v + 1e-7) + 3 * np.log2(centres[i] / 1000)
                res[f:f + len(mag), i] = 255 * np.clip((db + 85) / 75, 0, 1)

    # 저음은 긴 창(음높이가 또렷), 고음은 짧은 창(타격이 또렷). 먼저 보여 줄 것이라 셋을 동시에 계산한다
    with team(3) as ex:
        list(ex.map(fill, (8192, 4096, 2048), (0, 300, 1500), (300, 1500, 1e9)))
    store.write(out, "spec", res.tobytes())


def b64(a):
    return base64.b64encode(np.asarray(a, dtype=np.uint8).tobytes()).decode()


# ---------- 음량 (ITU-R BS.1770) ----------
def k_power(y, hop):
    """K 가중 필터를 거친 신호의 hop 표본마다의 에너지 (좌우 합). 필터는 주파수 영역에서 한꺼번에 곱한다.
    울림이 8192표본 안에 사라지므로(1e-12 아래) 그만큼 겹쳐 가며 토막으로 계산해도 결과가 같다"""
    def shelf(f0, g, q):
        k, vh = np.tan(np.pi * f0 / SR), 10 ** (g / 20)
        vb, a0 = vh ** 0.4996667741545416, 1 + k / q + k * k
        return ([(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0],
                [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0])

    def highpass(f0, q):
        k = np.tan(np.pi * f0 / SR)
        a0 = 1 + k / q + k * k
        return [1, -2, 1], [1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]

    step = hop * 27
    size = 1 << 17
    tail = size - step
    z = np.exp(-2j * np.pi * np.arange(size // 2 + 1) / size)
    response = 1
    for b, a in (shelf(1681.974450955533, 3.999843853973347, 0.7071752369554196), highpass(38.13547087602444, 0.5003270373238773)):
        response = response * np.polyval(b[::-1], z) / np.polyval(a[::-1], z)
    n = y.shape[1] // hop
    out = np.zeros(-(-n // 27) * 27)
    for i in range(0, n, 27):
        check()
        part = np.zeros((2, size))
        a = i * hop - tail
        x = y[:, max(a, 0):a + size]
        part[:, max(-a, 0):max(-a, 0) + x.shape[1]] = x
        v = np.fft.irfft(np.fft.rfft(part, axis=1) * response, size, axis=1)[:, tail:]
        out[i:i + 27] = (v * v).sum(axis=0).reshape(27, hop).sum(axis=1)
    return out[:n]


def loudness(y):
    hop = SR // 10
    p = np.concatenate([[0], np.cumsum(k_power(y, hop))])
    ends = np.arange(len(p))

    def window(sec):
        starts = np.maximum(0, ends - round(sec * 10))
        return np.maximum((p[ends] - p[starts]) / (sec * SR), 1e-10)

    lufs = lambda e: -0.691 + 10 * np.log10(e)
    m, s = window(0.4), window(3.0)
    blocks = m[4:]
    gated = blocks[lufs(blocks) > -70]
    integrated = -70.0
    if len(gated):
        gated = gated[lufs(gated) > lufs(gated.mean()) - 10]
        integrated = float(lufs(gated.mean()))
    return np.round(lufs(m), 1).tolist(), np.round(lufs(s), 1).tolist(), round(integrated, 1)


# ---------- 박자별로 묶기 ----------
def sync(feature, frame_times, edges):
    """edges 사이 구간마다 중앙값. feature: (차원, 프레임)"""
    idx = np.searchsorted(frame_times, edges)
    out = np.zeros((feature.shape[0], len(edges) - 1), dtype=np.float32)
    for i in range(len(edges) - 1):
        a, b = idx[i], max(idx[i + 1], idx[i] + 1)
        if a < feature.shape[1]:
            out[:, i] = np.median(feature[:, a:b], axis=1)
    return out


# ---------- 음 추출 ----------
def estimate_tuning(x):
    """곡 전체의 조율이 A440에서 벗어난 정도 (반음 단위). librosa.estimate_tuning과 같은 계산"""
    pitch, size = [], []
    for _, m in stft_blocks(x, 2048, 512):
        left, mid, right = m[:, 13:371], m[:, 14:372], m[:, 15:373]  # 150~4000Hz
        f, k = np.nonzero((mid > 0.1 * m.max(axis=1, keepdims=True)) & (mid > left) & (mid >= right))
        left, mid, right = left[f, k], mid[f, k], right[f, k]
        slope, curve = (right - left) / 2, (left + right) - 2.0 * mid.astype(np.float64)
        flat = np.abs(slope) >= np.abs(curve)
        shift = np.where(flat, 0, -slope / np.where(flat, 1, curve)).astype(np.float32)
        pitch.append(((k + 14 + shift) * 22050 / 2048).astype(np.float32))
        size.append(mid + 0.5 * slope * shift)
    pitch, size = np.concatenate(pitch), np.concatenate(size)
    if not len(pitch):
        return 0.0
    off = np.mod(12 * np.log2(pitch[size >= np.median(size)] / 27.5), 1.0)
    off[off >= 0.5] -= 1.0
    counts, edges = np.histogram(off, np.linspace(-0.5, 0.5, 101))
    return float(edges[np.argmax(counts)])


def pitch_map(mono22, tuning):
    """(84음 C1~B7, 프레임). 낮은 음은 긴 창, 높은 음은 짧은 창을 써서 옆 반음으로 새는 것을 막고
    주변 바닥값을 빼 소음(드럼)을 줄인다."""
    out = []
    for lo, hi, n_fft in ((24, 54, 16384), (54, 72, 8192), (72, 108, 4096)):
        bins = lambda m: np.round(440 * 2 ** ((np.asarray(m) + tuning - 69) / 12) * n_fft / 22050).astype(int)
        first = bins(lo - 0.55)
        mag = stft_mag(mono22, n_fft, 512, first, bins(hi - 0.45) + 1) / (n_fft / 2)
        at = lambda m: mag[bins(m) - first]
        for p in range(lo, hi):
            centre = at(p + np.linspace(-0.25, 0.25, 7)).max(axis=0)
            floor = (at(np.array([p - 0.55])) + at(np.array([p + 0.55])))[0] / 2
            out.append(np.maximum(centre - floor, 0))
    return np.array(out, dtype=np.float32)


# ---------- 키 ----------
def viterbi(score, stay):
    """score: (상태, 시간). 상태가 바뀔 때 stay 만큼 감점."""
    n, m = score.shape
    d, back = score[:, 0].copy(), np.zeros((n, m), dtype=int)
    for i in range(1, m):
        j = int(np.argmax(d))
        move = d[j] - stay
        back[:, i] = np.where(d >= move, np.arange(n), j)
        d = np.maximum(d, move) + score[:, i]
    path = np.zeros(m, dtype=int)
    path[-1] = int(np.argmax(d))
    for i in range(m - 1, 0, -1):
        path[i - 1] = back[path[i], i]
    return path


def detect_keys(chroma):
    major = np.array([6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88])
    minor = np.array([6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17])
    z = lambda v: (v - v.mean(axis=0)) / (v.std(axis=0) + 1e-6)
    c = np.lib.stride_tricks.sliding_window_view(np.pad(chroma, ((0, 0), (8, 7)), "symmetric"), 16, axis=1).mean(axis=2)  # 16박 평균
    c = z(c)
    maj = np.stack([z(np.roll(major, k)) @ c for k in range(12)]) / 12
    mnr = np.stack([z(np.roll(minor, (k + 9) % 12)) @ c for k in range(12)]) / 12
    path = viterbi(np.maximum(maj, mnr), 5.0)
    runs, start = [], 0
    for i in range(1, len(path) + 1):
        if i == len(path) or path[i] != path[start]:
            k = int(path[start])
            is_minor = bool(mnr[k, start:i].mean() > maj[k, start:i].mean())
            runs.append([start, k, is_minor])
            start = i
    return runs


def half(mono):
    """박자를 찾을 때 쓰는 22050Hz"""
    x, size = soxr.resample(mono, SR, 22050, quality="soxr_hq"), -(-len(mono) // 2)
    return np.pad(x[:size], (0, max(0, size - len(x))))


def recheck(src, out, title):
    """전에 분석한 곡에서 박자만 다시 본다. 변속이나 마디 첫 박이 달라졌을 때만 고치고 True"""
    out = Path(out)
    beats, constant, bpm, turned = beat_finder.track(half(decode(src).mean(axis=0)))
    check()
    old = json.loads(store.read(out, "data"))
    same = lambda k: abs(old["auto"]["bpm"] * k / bpm - 1) < (0.0001 if k == 1 else 0.005)   # 2/3: 셋잇단 곡을 1.5배로 세었던 것
    if "auto" in old and (same(1) or turned and same(2 / 3)) and (turned or constant and old["constant"] or old.get("turns") and not old["constant"]):  # 전에 찾았던 변속이 아니었던 것으로 밝혀지면 그것도 되돌린다
        new = np.round(beat_finder.refit(beats, old["dur"], (0, 0)), 4).tolist()
        fix = old.get("fix") or [0, 0]
        same_start = new[:32] == old["auto"]["beats"][:32]   # 보정은 박 번호로 적혀 있어, 앞부분이 같아야 그대로 얹을 수 있다
        if new != old["auto"]["beats"] and (fix == [0, 0] or same_start):
            analyze(src, out, title, keep=True, auto=(beats, constant and not turned, bpm), fix=fix)
            return True
    head = {k: old.pop(k) for k in ("version", "fix") if k in old}
    store.write(out, "data", json.dumps({**head, "turns": TURNS, **{k: v for k, v in old.items() if k != "turns"}}, ensure_ascii=False, separators=(",", ":")).encode())
    return False


# ---------- 킥 ----------
def analyze(src, out, title, progress=lambda pct, msg: None, playable=lambda **info: None, fix=(0, 0), keep=False, auto=None):
    """fix: 사용자의 박자 보정 (beats.refit). keep: 같은 버전의 결과가 있으니 스펙트로그램은 다시 만들지 않는다"""
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    progress(3, "Reading audio")
    y = decode(src)
    dur = y.shape[1] / SR
    mono = y.mean(axis=0)
    with team(1) as ex:
        loud = ex.submit(loudness, y)
        if not (keep and store.has(out, "spec")):
            write_spectrogram(out, mono)
    lufs_m, lufs_s, lufs_i = loud.result()
    peak = round(float(20 * np.log10(np.abs(y).max() + 1e-9)), 1)
    playable(dur=round(dur, 3), lufs=lufs_i, peak=peak)  # 여기까지면 스펙트로그램을 보여 줄 수 있다. 나머지 패널은 분석이 끝나면 채워진다

    progress(12, "Building waveform")
    chunks = [np.abs(c).max(axis=0) for c in np.array_split(y, 310, axis=1)]
    wavebars = np.array([np.sqrt((c ** 2).mean()) for c in chunks])
    wavebars = 255 * wavebars / (wavebars.max() + 1e-9)

    progress(22, "Finding beats")
    mono22 = half(mono)
    old = json.loads(store.read(out, "data")) if keep else {}
    if auto:  # 변속을 새로 찾은 경우
        base, constant, bpm = auto
    elif "auto" in old:  # 박자 보정만 바뀐 경우
        base, constant, bpm = old["auto"]["beats"], old["constant"], old["auto"]["bpm"]
    else:
        base, constant, bpm, _ = beat_finder.track(mono22)  # 0초 이전의 마디 첫 박부터
    base = np.round(beat_finder.refit(base, dur, (0, 0)), 4)
    beats = beat_finder.refit(base, dur, fix)

    progress(38, "Extracting harmony")
    cqt = pitch_map(mono22, estimate_tuning(mono22))
    for row in cqt:  # 이웃한 7프레임의 가운데 값
        row[:] = np.sort(np.lib.stride_tricks.sliding_window_view(np.pad(row, 3, "symmetric"), 7), axis=1)[:, 3]
    cqt_t = np.arange(cqt.shape[1]) * 512 / 22050
    fold = lambda m: np.stack([m[k::12].sum(axis=0) for k in range(12)])
    logc = np.sqrt(cqt / (np.percentile(cqt, 99.5) + 1e-9))

    progress(55, "Analyzing bands")
    freqs, edges = np.fft.rfftfreq(4096, 1 / SR), np.geomspace(35, 16000, 14)
    spans = [np.searchsorted(freqs, (a, max(b, a + 11))) for a, b in zip(edges, edges[1:])]
    bands = np.empty((2, 13, len(mono) // HOP + 1), dtype=np.float32)  # 13대역의 크기
    for ch, side in zip(y, bands):
        for i, m in stft_blocks(ch, 4096, HOP):
            m *= m
            for row, (a, b) in zip(side, spans):
                row[i:i + len(m)] = np.sqrt(m[:, a:b].sum(axis=1))
    st = np.arange(bands.shape[2]) * HOP / SR

    need = len(beats)
    n_beats = need - 1
    slots = np.interp(np.arange(n_beats * 4 + 1) / 4, np.arange(need), beats)

    progress(66, "Detecting key")
    chroma = sync(fold(logc[12:72]), cqt_t, beats)
    low = np.zeros((12, logc.shape[1]), dtype=np.float32)
    for p in range(4, 24):  # E1~B2
        low[p % 12] += logc[p]
    bass = sync(low, cqt_t, beats)
    key_runs = detect_keys(chroma + 0.5 * bass)

    progress(86, "Preparing panels")
    cells = np.stack([sync(b, st, slots) for b in bands])
    db = 20 * np.log10(cells / (np.percentile(cells, 99, axis=(0, 2), keepdims=True) + 1e-9) + 1e-6)
    dots = 255 * np.clip(1 + db / 30, 0, 1)
    power = cells ** 2
    total = power.sum(axis=(0, 1)) + 1e-9
    lr = power.sum(axis=1)[0] / total
    lows = power[:, :4].sum(axis=(0, 1)) / total
    amp = cells.sum(axis=(0, 1)) + 1e-9
    highs = cells[:, 9:].sum(axis=(0, 1)) / amp

    data = dict(
        version=DATA_VERSION, fix=[float(fix[0]), int(fix[1])], turns=old.get("turns", 0) if "auto" in old and not auto else TURNS, title=title, dur=round(dur, 3), bpm=round(bpm * 2.0 ** fix[1], 2), constant=constant,
        auto=dict(beats=base.tolist(), bpm=round(bpm, 3)),
        beats=np.round(beats, 4).tolist(), lufs=dict(m=lufs_m, s=lufs_s, i=lufs_i, peak=peak), wave=b64(wavebars),
        keys=key_runs,
        drums=[],  # 1.5.0까지는 여기에 킥이 있었다. 지금은 kicks.py가 따로 찾는다
        dots=b64(dots.transpose(2, 0, 1)), lr=b64(100 * lr), lows=b64(100 * lows), highs=b64(100 * highs),
    )
    store.write(out, "data", json.dumps(data, ensure_ascii=False, separators=(",", ":")).encode())
    progress(100, "Done")
    return data["dur"]


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    analyze(sys.argv[1], sys.argv[2], Path(sys.argv[1]).stem, progress=lambda p, m: print(f"{p:3d}% {m}", flush=True))
