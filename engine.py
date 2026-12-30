"""재생 엔진. 원본 파일을 조금씩 풀어 바로 장치로 보낸다. 임시 파일은 만들지 않는다.

feed 스레드가 음원을 풀어(필요하면 샘플레이트를 바꿔) 2초쯤 앞서 blocks에 쌓고, play 스레드가 그것을 출력부(output.cs)로 넘긴다.
다음 곡(following)을 알고 있으면 이어서 풀기 때문에 곡 사이가 끊기지 않는다. 화면은 view()로 상태를, wave()로 미터에 쓸 소리를 받는다.
"""
import sys
import threading
import time
import traceback
from collections import deque
from pathlib import Path

import numpy as np

CUTS = "buffer empty", "device late", "effect rack late"  # output.cs의 Cuts가 세는 순서
HERE = Path(__file__).resolve().parent
AHEAD = 2.0   # 미리 풀어 두는 길이(초)
IDLE = 5      # 멈춘 뒤 이만큼(초) 지나면 장치를 놓아준다
RATES = [8000, 11025, 16000, 22050, 24000, 32000, 44100, 48000, 88200, 96000, 176400, 192000, 352800, 384000]
PART = 0.05   # 장치로 넘기는 한 조각(초)


def native():
    """output.dll의 클래스들. 처음 소리를 낼 때 읽는다"""
    global native
    import clr
    clr.AddReference(str(HERE / "output.dll"))
    import TonekoNative  # Toneko라고 하면 build.ps1이 만든 Toneko 폴더를 대신 읽을 수 있다
    native = lambda: TonekoNative
    return TonekoNative


def said(e):
    """오류에서 사람이 읽을 말만"""
    return getattr(e, "strerror", None) or getattr(e, "Message", None) or str(e) or type(e).__name__


def cpu_times():
    """컴퓨터 전체의 (쉰 시간, 모든 시간)"""
    import ctypes
    v = [ctypes.c_ulonglong() for _ in range(3)]
    ctypes.windll.kernel32.GetSystemTimes(*map(ctypes.byref, v))
    return v[0].value, v[1].value + v[2].value


class NoDevice(Exception):
    """소리 장치를 쓸 수 없다. 파일의 문제와 달리 다른 곡으로 넘어가도 소용없다"""


def devices():
    """[(설정 값, 이름)]. ASIO 채널 이름은 드라이버를 띄워 봐야 알 수 있어, 이 함수는 분석 프로세스에서 부른다"""
    T, out = native(), []
    items = list(T.Wasapi.List())
    pairs = list(zip(items[::2], items[1::2]))
    out += [(f"shared:{i}", n) for i, n in pairs] + [(f"exclusive:{i}", f"{n} [exclusive]") for i, n in pairs]
    for d in T.Asio.Drivers():
        try:
            names = list(T.Asio.Channels(d))
        except Exception:  # 연결되지 않은 장치의 드라이버
            continue
        for k in range(0, len(names) - 1, 2):
            a, b = names[k], names[k + 1]
            out.append((f"asio:{k}:{d}", f"ASIO: {d}, {a if a == b else a + ' / ' + b}"))
    return out


def load(path, **how):
    """음원 파일을 연다. 태그가 UTF-8이 아니라고 (옛 한글 태그) 못 여는 일이 없게 한다"""
    import av
    return av.open(str(path), **{"metadata_errors": "replace", **how})


def frames(box, stream):
    """음원의 프레임들. 깨진 조각만 건너뛴다 (box.decode()는 깨진 조각을 만나면 거기서 끝나 버린다)"""
    import av
    packets = box.demux(stream)
    while True:
        try:
            packet = next(packets, None)
        except av.error.InvalidDataError:  # 뒷부분을 더 읽을 수 없다
            return
        if packet is None:
            return
        try:
            got = packet.decode()
        except av.error.InvalidDataError:
            continue
        yield from got


class Source:
    """음원 하나를 pos초부터 푸는 것. 좌우 두 채널의 float32 [표본, 2] 조각을 내놓는다. 원본 값은 바꾸지 않는다"""

    def __init__(self, path, pos=0.0):
        import av
        self.path, self.box = str(path), load(path)
        if not self.box.streams.audio:
            raise ValueError("This file has no audio.")
        self.stream = self.box.streams.audio[0]
        self.frames = frames(self.box, self.stream)
        self.first = next(self.frames, None)
        if not self.first:
            raise ValueError("This file has no audio.")
        self.rate = self.first.sample_rate
        self.skip = round(pos * self.rate)
        self.resampler = av.AudioResampler(format="fltp", layout="mono" if self.first.layout.nb_channels == 1 else "stereo", rate=self.rate)
        self.held = [self.first]
        if self.skip > self.rate and self.first.pts is not None:
            self.jump(av)

    def index(self, frame):
        """이 프레임의 첫 표본이 곡의 몇 번째 표본인지"""
        return round(float((frame.pts - self.first.pts) * frame.time_base) * self.rate)

    def jump(self, av):
        """앞부분을 다 풀지 않고 건너뛴다. 압축 음원은 앞 프레임에 기대므로 조금 앞에서 풀기 시작해 버린다"""
        try:
            self.box.seek(int((self.skip / self.rate - 0.5) / self.stream.time_base) + (self.stream.start_time or 0), stream=self.stream)
            self.frames = frames(self.box, self.stream)
            next(self.frames)  # 건너뛴 직후의 첫 프레임은 값이 온전하지 않을 수 있다
            f = next(self.frames)
            at = self.index(f) if f.pts is not None else None
            if at is None or at > self.skip:
                raise ValueError
            self.held, self.skip = [f], self.skip - at
        except (av.FFmpegError, StopIteration, ValueError):  # 처음부터 풀면서 버린다
            self.box.close()
            self.box = load(self.path)
            self.stream = self.box.streams.audio[0]
            self.frames, self.held = frames(self.box, self.stream), []

    def __iter__(self):
        import av
        try:
            while True:
                try:
                    frame = self.held.pop() if self.held else next(self.frames)
                    parts = self.resampler.resample(frame)
                except StopIteration:
                    parts = None
                except av.error.InvalidDataError:  # 깨진 조각은 건너뛴다
                    continue
                for f in parts if parts is not None else self.resampler.resample(None):
                    a = f.to_ndarray()
                    a = np.repeat(a, 2, axis=0) if len(a) == 1 else a
                    if self.skip:
                        n = min(self.skip, a.shape[1])
                        self.skip -= n
                        a = a[:, n:]
                    if a.shape[1]:
                        yield np.ascontiguousarray(a.T, dtype=np.float32)
                if parts is None:
                    return
        finally:
            self.box.close()


class Track:
    """재생 한 번. 같은 곡을 다시 틀거나 건너뛰면 새로 만든다"""
    count = 0

    def __init__(self, id, path, pos=0.0, auto=False):
        Track.count += 1
        self.key, self.id, self.path, self.pos, self.auto = Track.count, id, path, pos, auto
        self.rate = 0
        self.tape = deque()  # (첫 표본 번호, 소리). 화면의 미터가 가져간다


class Engine:
    def __init__(self, path_of, gain_of=lambda id: 1.0, on_change=lambda: None, on_cut=print):
        self.path_of, self.gain_of, self.on_change, self.on_cut = path_of, gain_of, on_change, on_cut
        self.cuts, self.counted, self.counted_at, self.cpu = [0.0] * 6, [0.0] * 6, 0, None  # 끊긴 횟수와 ms를 원인마다: 켠 뒤로 모두, 지금 출력부에서 이미 센 것
        self.cv = threading.Condition(threading.RLock())
        self.device = self.wanted = ""  # wanted: 설정한 장치, device: 실제로 쓰는 장치
        self.volume, self.rates = 0.64, {}
        self.shape = "0,0" + ",0" * 7 + ",0,1"  # 소리 다듬기 (dsp.cs의 Parse)
        self.worked, self.stalls, self.stuck = None, 0, False  # 잘 열렸던 장치, 열렸지만 멈춘 횟수, 그래서 포기했는지
        self.track = None      # 지금 들리는 것
        self.playing = self.ended = self.broken = False
        self.live = False      # 소리가 실제로 들리고 있는지. 장치에 넘긴 뒤 들릴 때까지 조금 걸린다
        self.seq, self.error, self.note, self.unreadable = 0, None, None, False
        self.command = [0, ""]  # 키보드의 미디어 키. 다음 곡이 무엇인지는 화면이 안다
        self.out, self.out_key = None, None
        self.reset()
        self.following = None  # 다음 곡 id
        self.turn, self.request = 0, None  # 풀기를 새로 시작할 때마다 turn이 는다
        self.calls = deque()   # play 스레드에서 해야 하는 일
        self.level = None      # 곡 사이 음량 맞추기의 지금 배율
        self.default, self.default_at = "", 0
        self.quiet_at = time.monotonic()
        for f in (self.feed, self.run):
            threading.Thread(target=self.guard, args=(f,), daemon=True).start()

    def guard(self, f):
        while True:
            try:
                f()
            except Exception as e:
                traceback.print_exc()
                self.fail(said(e))

    def reset(self):
        self.blocks, self.ahead, self.eof = deque(), 0.0, True
        self.woke = 0          # 이 프레임이 지나면 다시 들리기 시작한 것
        self.marks = deque()   # (출력부의 프레임 번호, track, 곡의 표본 번호)
        self.tracks = {}       # key -> Track. 풀고 있거나 들리는 것들

    def changed(self):
        with self.cv:
            self.seq += 1
            self.cv.notify_all()
        self.on_change()

    def fail(self, message, unreadable=False):
        """unreadable: 파일이 없거나 깨졌다. 화면이 다른 곡으로 넘어간다"""
        with self.cv:
            self.playing, self.error, self.broken, self.unreadable = False, message, True, unreadable
            if self.track:
                self.track.pos = self.where()[1]
            self.reset()
            self.turn += 1
            self.request = None
            if self.out:
                self.out.Pause()
                self.out.Flush()
        self.changed()

    # ---------- 화면에서 부르는 것 ----------
    def play(self, id, pos=0.0, playing=True):
        path = self.path_of(id)
        with self.cv:
            self.error, self.ended = None, False
            if self.device != self.wanted and not self.stuck:  # 기본 출력으로 대신하던 중이면, 설정한 장치가 돌아왔는지 다시 본다
                self.device = self.wanted
            self.start(Track(id, path, max(0.0, pos)), playing)
        self.changed()

    def start(self, track, playing):
        with self.cv:
            if self.out:
                self.out.Flush()
            self.reset()
            self.track, self.playing, self.eof, self.error = track, playing, False, None
            self.tracks[track.key] = track
            self.turn += 1
            self.request = track
            self.level, self.broken, self.live = None, False, False
            self.following = None
            self.quiet_at = time.monotonic()
            self.cv.notify_all()

    def media(self, name):
        with self.cv:
            self.command = [self.command[0] + 1, name]
        self.changed()

    def seek(self, pos):
        with self.cv:
            if self.track:
                self.ended, was = False, self.following
                self.start(Track(self.track.id, self.track.path, max(0.0, pos)), self.playing)
                self.following = was
        self.changed()

    def pause(self):
        with self.cv:
            if not self.playing:
                return
            self.playing, self.live, self.quiet_at = False, False, time.monotonic()
            if self.out:
                self.out.Pause()
            self.cv.notify_all()
        self.changed()

    def resume(self):
        with self.cv:
            if not self.track or self.playing:
                return
            self.error = None
            if self.ended or self.broken:
                pos = 0.0 if self.ended else self.where()[1]
                self.ended = False
                self.start(Track(self.track.id, self.track.path, pos), True)
            else:
                self.playing = True
                self.woke = self.out.Heard + self.out.Rate * 0.001 if self.out else 0
                if self.out:
                    self.out.Resume()
            self.cv.notify_all()
        self.changed()

    def follow(self, id):
        """이 곡이 끝나면 이어질 곡. 이미 다른 곡을 이어 풀고 있었다면 그 부분을 버리고 바꾼다"""
        with self.cv:
            if not self.track:
                return
            extra = [t for t in self.tracks.values() if t.key > self.track.key]
            if extra and extra[0].id == id:
                return
            if any(m[1] is t for m in self.marks for t in extra):  # 벌써 장치로 넘어갔다. 곧 그 곡이 된다
                return
            self.following = id
            if extra or self.eof and not self.ended:
                for t in extra:
                    del self.tracks[t.key]
                while self.blocks and self.blocks[-1][0] is not self.track:
                    self.blocks.pop()
                self.ahead = sum(len(b[2]) / b[3] for b in self.blocks)
                self.turn += 1
                self.eof, self.request = id is None, "next" if id is not None else None
            self.cv.notify_all()

    def set_volume(self, v):
        with self.cv:
            self.volume = max(0.0, min(1.0, v))
            if self.out:
                self.out.Volume(self.volume, False)

    def set_dsp(self, on, pre, gains, peak, cross, width, truth=True, hard=0.0):
        """이퀄라이저를 켰는지, preamp와 밴드 일곱 개(dB), 피크 처리(0 끔, 1 리미터, 2 클리퍼), crossfeed(0 끔, 1 약하게, 2 강하게), 좌우 폭(1이 원래), 리미터가 true peak까지 막을지, 클리퍼의 단단함(0~1)"""
        shape = ",".join(map(str, [peak] + ([pre, *gains] if on else [0] * 8) + [cross, width, int(truth), hard]))
        with self.cv:
            if shape != self.shape:
                self.shape = shape
                if self.out:
                    self.out.Shape(shape)

    def set_device(self, device):
        with self.cv:
            if device == self.wanted:
                return
            self.device = self.wanted = device
            self.note, self.stalls, self.stuck = None, 0, False
            self.calls.append(self.reopen)
            self.cv.notify_all()

    def where(self):
        """(지금 들리는 Track, 곡 안의 위치 초)"""
        with self.cv:
            t, pos = self.track, self.track.pos if self.track else 0.0
            if self.out and self.marks:
                h = self.out.Heard
                for at, track, n in self.marks:
                    if at <= h:
                        t, pos = track, (n + h - at) / track.rate
            return t, pos

    def holding(self):
        """지금 곡과 이어질 곡의 id"""
        with self.cv:
            return {t.id for t in self.tracks.values()} | {self.following, self.track and self.track.id}

    def view(self):
        with self.cv:
            t, pos = self.where()
            if not t:
                return dict(seq=self.seq, key=0, command=self.command)
            return dict(seq=self.seq, key=t.key, id=t.id, pos=round(pos, 4), playing=self.playing, live=self.live, ended=self.ended, auto=t.auto, error=self.error, unreadable=bool(self.error) and self.unreadable, note=self.note, command=self.command)

    def wait(self, seq, seconds):
        with self.cv:
            self.cv.wait_for(lambda: self.seq != seq, seconds if self.playing else 25)
            return self.view()

    def wave(self, key, start):
        """key의 start번째 표본부터(음수면 지금 들리는 곳 조금 앞부터) 풀어 둔 소리: (샘플레이트, 첫 표본 번호, int16 좌우)"""
        with self.cv:
            t = self.tracks.get(key)
            if not t or not t.tape:
                return 0, 0, b""
            if start < 0:
                now, pos = self.where()
                start = max(0, int(((pos if now is t else t.pos) - 0.2) * t.rate))
            got = [(n, a) for n, a in t.tape if n + len(a) > start]
            rate = t.rate
        if not got:
            return rate, start, b""
        at = got[0][0]
        a = np.concatenate([a for _, a in got])[max(0, start - at):]
        return rate, max(start, at), np.clip(np.rint(a * 32768), -32768, 32767).astype("<i2").tobytes()

    def shut(self):
        """프로그램이 끝날 때. 장치를 놓지 않고 끝나면 드라이버가 계속 쓰는 중으로 여길 수 있다"""
        self.pause()
        self.closing = threading.Event()
        with self.cv:
            self.calls.clear()
            self.calls.append(self.leave)
            self.cv.notify_all()
        self.closing.wait(4)

    def leave(self):
        self.close()
        self.closing.set()
        threading.Event().wait()

    # ---------- feed 스레드 ----------
    def ask(self, f):
        """play 스레드에서 f를 하고 결과를 받는다. 장치를 다루는 일은 모두 그쪽에서 한다"""
        done, box = threading.Event(), []

        def job():
            try:
                box.append((f(), None))
            except Exception as e:
                box.append((None, e))
            done.set()

        with self.cv:
            self.calls.append(job)
            self.cv.notify_all()
        done.wait()
        if box[0][1]:
            raise box[0][1]
        return box[0][0]

    def feed(self):
        flow, mine, got = None, -1, False
        while True:
            with self.cv:
                self.cv.wait_for(lambda: self.turn != mine or flow and self.ahead < AHEAD)
                fresh = self.turn != mine
                mine, request = self.turn, self.request
            if fresh:
                if flow:
                    flow.close()
                flow, got = self.decode(request, mine) if request else None, False
                if not flow:
                    continue
            try:
                block = next(flow, None)
            except Exception as e:
                with self.cv:
                    if self.turn == mine:
                        flow = None
                        if got and not isinstance(e, NoDevice):  # 도중에 더 읽을 수 없게 됐다. 읽어 둔 데까지 틀고 곡이 끝난 것처럼 넘어간다
                            print("decode:", said(e), file=sys.stderr)
                            self.eof, self.request = True, None
                            self.cv.notify_all()
                        else:
                            self.fail(said(e), not isinstance(e, NoDevice))
                continue
            with self.cv:
                if self.turn != mine:
                    continue
                if block is None:
                    flow, self.eof, self.request = None, True, None
                else:
                    got, (track, at, a, rate) = True, block
                    self.blocks.append(block)
                    self.ahead += len(a) / rate
                    track.tape.append((at, a))
                    while len(track.tape) > 2 and track.tape[1][0] < at - 5 * rate:
                        track.tape.popleft()
                self.cv.notify_all()

    def decode(self, track, mine):
        """(Track, 곡의 표본 번호, 소리, 샘플레이트)를 내놓는다. 곡이 끝나면 following으로 이어 간다"""
        import soxr
        stream, was, fed, sent, starts = None, None, 0, 0, deque()

        def split(a):  # 샘플레이트 변환기는 곡 끝을 다음 곡의 앞과 함께 내놓으므로, 곡이 바뀌는 자리에서 나눈다
            nonlocal sent
            while len(a):
                while len(starts) > 1 and starts[1][0] <= sent:
                    starts.popleft()
                n = min(len(a), starts[1][0] - sent) if len(starts) > 1 else len(a)
                at, t, base = starts[0]
                yield t, base + sent - at, a[:n], t.rate
                sent += n
                a = a[n:]

        while True:
            if track == "next":
                with self.cv:
                    if self.turn != mine:
                        return
                    id, self.following = self.following, None
                    if id is None:
                        break
                try:
                    track = Track(id, self.path_of(id), 0.0, True)
                    src = Source(track.path)
                except Exception:  # 못 여는 곡. 지금 곡을 끝까지 튼 뒤 화면이 알아서 넘어간다
                    break
                with self.cv:
                    if self.turn != mine:
                        return
                    self.tracks[track.key] = track
            else:
                src = Source(track.path, track.pos)
            try:
                track.rate = self.ask(lambda: self.pick(src.rate))
            except Exception as e:
                raise NoDevice(said(e))
            if was != (src.rate, track.rate):
                if stream:
                    yield from split(stream.resample_chunk(np.empty((0, 2), np.float32), last=True))
                was, fed, sent = (src.rate, track.rate), 0, 0
                starts.clear()
                stream = soxr.ResampleStream(src.rate, track.rate, 2, dtype="float32", quality="VHQ") if src.rate != track.rate else None
            starts.append((round(fed * track.rate / src.rate), track, round(track.pos * track.rate)))
            for a in src:
                fed += len(a)
                yield from split(stream.resample_chunk(a) if stream else a)
            track = "next"
        if stream:
            yield from split(stream.resample_chunk(np.empty((0, 2), np.float32), last=True))

    # ---------- play 스레드 ----------
    def parts(self):
        kind, _, rest = self.device.partition(":")
        return (kind, rest) if kind in ("shared", "exclusive", "asio") and rest else ("shared", "")

    def pick(self, rate):
        """이 샘플레이트의 곡을 틀 때 장치가 돌 샘플레이트"""
        kind, name = self.parts()
        try:
            if kind == "shared":  # Windows에서 언제든 바뀔 수 있다
                return native().Wasapi.Pick(name, False, [rate])[0]
            if self.device not in self.rates:  # 장치를 쓰는 동안에는 물어볼 수 없어 한꺼번에 알아 둔다
                got = native().Asio.Pick(name.partition(":")[2], RATES) if kind == "asio" else native().Wasapi.Pick(name, True, RATES)
                self.rates[self.device] = dict(zip(RATES, got))
            known = self.rates[self.device]
            return known.get(rate, known[48000])
        except Exception as e:
            self.fall_back(e)
            return native().Wasapi.Pick("", False, [rate])[0]

    def fall_back(self, e):
        if not self.parts()[1]:
            raise e
        with self.cv:
            self.note, self.device = f"{said(e)} Using the Windows default output.", ""
        self.changed()

    def open(self, rate):
        """rate로 도는 출력부를 준비한다"""
        if self.out and self.out_key == (self.device, rate) and not self.out.Error:
            return
        self.close()
        patient = time.monotonic() + (3 if self.worked == self.device else 0)  # 샘플레이트를 바꾸는 동안 잠시 거절하는 드라이버가 있다
        while True:
            kind, name = self.parts()
            try:
                if kind == "asio":
                    k, _, driver = name.partition(":")
                    out = native().Asio(driver, int(k), rate)
                else:
                    if not name:
                        self.default = native().Wasapi.DefaultId()
                    out = native().Wasapi(name, kind == "exclusive", rate)
                break
            except Exception as e:
                if kind != "shared" and time.monotonic() < patient:
                    time.sleep(0.3)
                    continue
                self.fall_back(e)
                if native().Wasapi.Pick("", False, [rate])[0] != rate:
                    raise Restart
        with self.cv:
            out.Volume(self.volume, True)
            out.Shape(self.shape)
            self.out, self.out_key, self.counted = out, (self.device, rate), [0.0] * 6
            if self.device == self.wanted:
                self.worked = self.device
                self.note = None if not self.stalls else self.note
            self.marks.clear()

    def tally(self, now=False):
        """출력부가 센 끊김을 1초마다 보고, 새로 생겼으면 까닭을 짐작할 만한 것과 함께 적는다"""
        if not self.out or not now and time.monotonic() - self.counted_at < 1:
            return
        self.counted_at = time.monotonic()
        was, self.cpu = self.cpu, cpu_times()
        got = [float(v) for v in self.out.Cuts.split(",")]
        new, self.counted = [a - b for a, b in zip(got, self.counted)], got
        if not any(new):
            return
        self.cuts = [a + b for a, b in zip(self.cuts, new)]
        track, pos = self.where()
        total = self.cpu[1] - was[1] if was else 0
        self.on_cut("  ".join([
            ", ".join(f"{name} x{new[2 * i]:.0f} ({new[2 * i + 1]:.0f} ms)" for i, name in enumerate(CUTS) if new[2 * i]),
            f"{self.parts()[0]} {self.out.Rate} Hz {self.out.Format}",
            f"decoded ahead {self.ahead:.1f} s",
            f"CPU {100 - 100 * (self.cpu[0] - was[0]) / total:.0f}%" if total else "CPU ?",
            f"{int(pos) // 60}:{int(pos) % 60:02} {Path(track.path).name}" if track else ""]))

    def close(self):
        self.tally(True)
        with self.cv:
            out, self.out = self.out, None
        if out:
            until = time.monotonic() + 0.1
            while not out.Quiet and not out.Error and time.monotonic() < until:  # 줄어드는 꼬리가 장치에서 다 나갈 때까지
                time.sleep(0.005)
            time.sleep(0.05)
            out.Close()

    def reopen(self, pos=None):
        """장치가 바뀌었거나 사라졌을 때, 들리던 자리부터 다시"""
        with self.cv:
            track, at = self.where()
            if track and not self.broken:  # 틀 수 없던 곡은 재생을 누를 때 다시 열어 본다
                was = self.following
                self.start(Track(track.id, track.path, at if pos is None else pos), self.playing)
                self.following = was
        self.close()
        self.changed()

    def run(self):
        while True:
            with self.cv:
                busy = self.playing and (self.blocks or self.eof)
                if not self.calls and not busy:
                    self.cv.wait(0.05 if self.out and self.marks and self.playing else 1)
                job = self.calls.popleft() if self.calls else None
            if job:
                job()
                continue
            self.listen()
            self.tally()
            out = self.out
            if out and out.Error:
                print("output:", out.Error, file=sys.stderr)
                self.stalls = 0 if out.Taken > out.Rate * 2 else self.stalls + 1
                if self.stalls > 1:  # 다시 열어도 소리가 나가지 않는다
                    self.stuck, self.stalls = True, 0
                    self.fall_back(Exception(out.Error))
                self.reopen()
                continue
            if out and not self.playing and out.Quiet and time.monotonic() - self.quiet_at > IDLE:  # 오래 멈춰 있으면 장치를 놓아준다
                self.close() if self.ended else self.reopen()
                continue
            if out and not self.parts()[1] and time.monotonic() - self.default_at > 1:  # Windows 기본 장치가 바뀌면 따라간다
                self.default_at = time.monotonic()
                now = native().Wasapi.DefaultId()
                if now and now != self.default:
                    self.reopen()
                    continue
            try:
                self.push()
            except Restart:
                self.reopen()

    def push(self):
        """풀어 둔 소리 한 조각을 출력부에 넘긴다"""
        with self.cv:
            if not self.playing:
                return
            if not self.blocks:
                if self.eof and not self.ended and (not self.out or self.out.Heard >= self.out.Written - 1 and self.out.Quiet):
                    self.track.pos = self.where()[1]
                    self.playing, self.ended, self.quiet_at = False, True, time.monotonic()
                    self.marks.clear()
                    self.out and self.out.Pause()
                    self.changed()
                else:
                    self.cv.wait(PART)
                return
            track, at, a, rate = self.blocks[0]
            turn = self.turn
        if not self.out or self.out_key != (self.device, rate) or self.out.Error:
            if self.out and self.out.Taken < self.out.Written:  # 샘플레이트가 다른 곡으로 넘어간다. 앞 곡이 다 나간 뒤에 바꾼다
                time.sleep(0.02)
                return
            if self.out and self.marks and self.out.Heard < self.out.Written - 1:
                time.sleep(0.02)
                return
            self.open(rate)
        a = self.levelled(track, a[:max(1, round(rate * PART))], rate)
        with self.cv:
            if self.turn != turn and (not self.blocks or self.blocks[0][0] is not track) or not self.playing or not self.out:
                return
            last = self.marks[-1] if self.marks else None
            w = self.out.Written
            if not last or last[1] is not track:
                if not last:
                    self.out.Play(track.pos > 0)
                self.marks.append((w, track, at))
            n = self.out.Write(a.ctypes.data, len(a), 0)
            if n:
                block = self.blocks.popleft()
                if n < len(block[2]):
                    self.blocks.appendleft((track, at + n, block[2][n:], rate))
                self.ahead -= n / rate
                self.cv.notify_all()
            else:  # 출력부에 1초치가 찼다. 들리기 시작하거나 곡이 바뀌는 순간만 촘촘히 보고, 그 밖에는 푹 쉰다
                self.cv.wait(0.1 if self.live and len(self.marks) < 2 else 0.01)

    def levelled(self, track, a, rate):
        """곡 사이 음량 맞추기. 재생 중에 값이 바뀌면 0.1초에 걸쳐 따라간다"""
        want = self.gain_of(track.id)
        was = want if self.level is None or self.level[0] is not track else self.level[1]
        now = was + max(-len(a) / rate * 10, min(len(a) / rate * 10, want - was))
        self.level = track, now
        return a if was == now == 1 else a * np.linspace(was, now, len(a), dtype=np.float32)[:, None]

    def listen(self):
        """다음 곡의 소리가 실제로 들리기 시작했는지 본다"""
        with self.cv:
            if not self.out or not self.marks:
                return
            h, t = self.out.Heard, self.where()[0]
            began = self.playing and not self.live and h > max(self.marks[0][0], self.woke)
            self.live |= began
            if t is self.track and not began:
                return
            self.track = t
            while len(self.marks) > 1 and self.marks[0][1] is not t:
                self.marks.popleft()
            for k in [k for k in self.tracks if k < t.key]:
                del self.tracks[k]
        self.changed()


class Restart(Exception):
    """장치의 샘플레이트가 달라져 처음부터 다시 풀어야 한다"""
