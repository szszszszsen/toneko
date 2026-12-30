"""로컬 전용 서버. 재생목록(원본 경로 + 태그)을 관리하고, 재생할 곡만 분석한다.

library/playlist.json      재생목록들
settings.json              설정
library/beats.json         사용자가 고친 박자. 곡 id -> [첫 박 위치, 템포 배율] (beats.refit)
library/<id>/data.z        분석 결과, spec.z 스펙트로그램, levels.z 음량 (store.py). data.z의 수정 시각이 마지막으로 들은 때
library/<id>/kicks1.bin    킥이 울리는 시각과 세기
library/<id>/cover.id      커버 그림의 이름(그림이 없는 곡은 빈 파일)
library/covers/<이름>.jpg  커버 그림. 같은 그림은 하나만 둔다
library/<id>/audio.wav     1.1까지 쓰던 재생용 파일. 원본이 없어진 곡의 것만 남아 있다
"""
import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import threading
import time
import traceback
import zlib
from concurrent.futures import ThreadPoolExecutor
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, unquote, urlparse

import engine
import rack
import store
import worker
from data_version import DATA_VERSION, KICKS, TURNS

# exe로 묶이면 화면 파일은 내부 폴더에, 분석한 곡은 exe 옆 library 폴더에 둔다
HOME = Path(sys.executable).parent if getattr(sys, "frozen", False) else Path(__file__).resolve().parent
WEB, LIB = Path(__file__).resolve().parent / "web", HOME / "library"
PORT = int(os.environ.get("TONEKO_PORT", 8765))  # 환경 변수는 시험용
URL = f"http://127.0.0.1:{PORT}/"
HOSTS = {f"127.0.0.1:{PORT}", f"localhost:{PORT}"}
AUDIO = {".mp3", ".wav", ".flac", ".ogg", ".oga", ".opus", ".m4a", ".m4b", ".aac", ".aif", ".aiff", ".wma", ".ape", ".wv", ".tta", ".mp2", ".mka"}
COVERS = [n + e for n in ("cover", "folder", "front") for e in (".jpg", ".jpeg", ".png")]
LISTS = {".m3u", ".m3u8"}
LIMIT = 500  # 분석 결과를 두는 용량(MB)의 기본값
ID = re.compile(r"^[0-9a-f]{16}$")

on_focus = on_fullscreen = on_quit = on_ready = lambda: None  # 프로그램 창이 있으면 app.py가 채운다
on_open = lambda kind: []
on_save = lambda name: None
on_settings = on_title = lambda value: None
on_drop = lambda count: []
on_drag = lambda paths: False

lock = threading.RLock()
news = threading.Condition(lock)  # 화면이 1초마다 되묻지 않고, 바뀐 것이 생기면 바로 답을 받게 한다
tick = 0
entries = {}  # id -> 곡 정보. 이번 실행에서 목록에서 뺀 곡도 남겨 두어 실행 취소가 된다
lists = []    # [{id, name, ids}]
settings = {}
fixes = {}    # id -> [첫 박 위치, 템포 배율]
rev = 1
marks = 1     # 곡의 키와 BPM이 바뀐 횟수. 목록 전체(rev)를 다시 받지 않게 따로 센다
jobs = {}     # id -> {pct, msg, playable, dur, error}
scan = {"seq": 0, "busy": False, "found": 0, "done": 0}
latest = None
closing = False  # 창이 닫히는 중
player = None    # 재생 엔진 (engine.py)
analyze_pool = ThreadPoolExecutor(2)  # 지금 고른 곡이 다음 곡 미리 분석에 막히지 않게 둘
scan_pool = ThreadPoolExecutor(1)
turn_pool = ThreadPoolExecutor(1)  # 전에 분석한 곡의 변속 확인
turning = set()


def touch():
    """작업, 목록, 검사 상태가 바뀌었음을 기다리는 화면에 알린다."""
    global tick
    with news:
        tick += 1
        news.notify_all()


def write(f, text):
    """다 쓴 뒤에 바꿔치기한다. 도중에 전원이 꺼지거나 여럿이 한꺼번에 저장해도 파일이 반만 남지 않는다"""
    with write_lock:
        tmp = f.with_suffix(".tmp")
        with open(tmp, "w", encoding="utf-8") as h:
            h.write(text)
            h.flush()
            os.fsync(h.fileno())
        store.place(tmp, f)


# ---------- 재생목록 ----------
def save(changed=True):
    """changed=False: 화면이 다시 받을 필요가 없는 변경(음량 측정값 등)"""
    global rev
    with lock:
        rev += changed
        LIB.mkdir(exist_ok=True)
        used = {i for l in lists for i in l["ids"]}
        write(LIB / "playlist.json", json.dumps(dict(lists=lists, songs=[s for i, s in entries.items() if i in used]), ensure_ascii=False))
        touch()


def on_cut(text):
    """소리가 끊긴 것을 dropouts.txt에 한 줄씩 남긴다. 켤 때마다 지워지는 log.txt와 달리 이어서 적고, 너무 길어지면 옛것부터 버린다"""
    f = HOME / "dropouts.txt"
    try:
        if f.exists() and f.stat().st_size > 200_000:
            write(f, "".join(f.read_text(encoding="utf-8", errors="replace").splitlines(True)[-500:]))
        with open(f, "a", encoding="utf-8") as h:
            h.write(time.strftime("%Y-%m-%d %H:%M:%S  ") + text + "\n")
    except OSError:
        traceback.print_exc()


def new_list(name=None, ids=()):
    names = {l["name"] for l in lists}
    base = (name or "").strip()[:60] or "Playlist"
    name = next(n for k in range(1, 10000) if (n := base if k == 1 else f"{base} {k}") not in names)
    lists.append(dict(id=os.urandom(4).hex(), name=name, ids=list(ids)))
    return lists[-1]


def get_list(lid):
    return next((l for l in lists if l["id"] == lid), lists[0])


def read_playlist(f):
    data = json.loads(f.read_text(encoding="utf-8"))
    if isinstance(data, list):  # 재생목록이 하나뿐이던 버전
        data = dict(songs=data, lists=[])
    if not isinstance(data, dict) or not isinstance(data.get("songs"), list) or not isinstance(data.get("lists"), list):
        raise ValueError("Damaged playlist file")
    return data


def load_playlist():
    f, spare, lost = LIB / "playlist.json", LIB / "playlist.bak", False
    if f.exists():
        try:
            data = read_playlist(f)
            shutil.copyfile(f, spare)
        except ValueError:  # 파일이 깨졌다. 지난번에 켰을 때의 목록으로 되돌린다. 깨진 것도 남겨 둔다
            traceback.print_exc()
            shutil.copyfile(f, LIB / "playlist.broken")
            try:
                data = read_playlist(spare)
            except (OSError, ValueError):
                data, lost = dict(songs=[], lists=[]), True
    else:  # 첫 버전: 곡마다 meta.json
        items = [dict(json.loads(m.read_text(encoding="utf-8")), id=m.parent.name) for m in LIB.glob("*/meta.json")]
        data = dict(songs=sorted(items, key=lambda s: s.get("added", 0)), lists=[])
    entries.update((s["id"], s) for s in data["songs"])
    lists[:] = data["lists"]
    for l in lists:
        l["ids"] = [i for i in l["ids"] if i in entries]
    if not lists:
        new_list("Default", entries)
    for d in LIB.glob("*"):  # 지난번에 목록에서 뺀 곡의 분석 결과 정리
        if d.is_dir() and ID.match(d.name) and d.name not in entries and not lost:
            shutil.rmtree(d, ignore_errors=True)
    for f in LIB.glob("*/audio.wav"):  # 이제 쓰지 않는 임시 재생 파일. 원본이 없어진 곡은 이것으로만 들을 수 있어 남긴다
        if Path(entries.get(f.parent.name, {}).get("path") or "-").is_file():
            try:
                f.unlink()
            except OSError:
                pass


def load_fixes():
    try:
        fixes.update(json.loads((LIB / "beats.json").read_text(encoding="utf-8")))
    except (OSError, ValueError, TypeError):
        pass


def load_settings():
    try:
        settings.update(json.loads((HOME / "settings.json").read_text(encoding="utf-8")))
    except (OSError, ValueError, TypeError):
        pass


natural = lambda s: [(0, int(p), "") if p.isdigit() else (1, 0, p.casefold()) for p in re.split(r"(\d+)", s) if p]


def read_m3u(f):
    raw = f.read_bytes()
    for enc in ("utf-8-sig", "cp949", "latin-1"):
        try:
            text = raw.decode(enc)
            break
        except UnicodeDecodeError:
            continue
    lines = [x.strip() for x in text.splitlines()]
    return [p for x in lines if x and x[0] != "#" and "://" not in x and (p := (f.parent / x)).is_file()]


def groups(paths):
    """(파일 목록, 정렬 여부)를 폴더 단위로 내놓는다. 폴더는 하위 폴더까지 이름순."""
    loose = []
    for p in map(Path, paths):
        if p.is_dir():
            for root, dirs, files in os.walk(p):
                dirs.sort(key=natural)
                found = [Path(root, f) for f in files if Path(f).suffix.lower() in AUDIO and not f.startswith("._")]
                if found:
                    yield found, True
        elif p.suffix.lower() in LISTS:
            yield read_m3u(p), False
        elif p.is_file():
            loose.append(p)
    if loose:
        yield loose, True


def track_key(s):
    n = re.match(r"\d+", s.get("track", ""))
    d = re.match(r"\d+", s.get("disc", ""))
    return (int(d[0]) if d else 1, int(n[0]) if n else 0)


def read_entry(p):
    try:
        st = p.stat()
        sid = hashlib.sha256(f"{os.path.normcase(p.resolve())}|{st.st_size}|{st.st_mtime_ns}".encode()).hexdigest()[:16]
        return entries.get(sid) or dict(worker.ask("probe", src=str(p)), id=sid, path=str(p.resolve()))
    except Exception:
        return None  # 손상됐거나 소리가 없는 파일


def run_scan(paths, at, play, lid, replace):
    seq, first, added, dup, failed = scan["seq"] + 1, None, 0, 0, 0
    scan.update(busy=True, found=0, done=0, error=None)
    try:
        todo = list(groups(paths))
        scan["found"] = sum(len(g) for g, _ in todo)
        with ThreadPoolExecutor(6) as ex:
            for files, tidy in todo:
                files = sorted(files, key=lambda p: natural(p.name)) if tidy else files
                got = []
                for s in ex.map(read_entry, files):
                    scan["done"] += 1
                    touch()
                    if s:
                        got.append(s)
                    else:
                        failed += 1
                # 한 앨범이면 트랙 번호순, 아니면 파일 이름순
                albums = {s.get("album") for s in got}
                if tidy and len(albums) == 1 and "" not in albums and all(track_key(s)[1] for s in got):
                    got.sort(key=track_key)
                with lock:
                    target = get_list(lid)
                    order = target["ids"]
                    if replace and got:
                        order.clear()
                        at, replace = None, False
                    have, new = set(order), []
                    for s in got:
                        first = first or s["id"]
                        if s["id"] in have:
                            dup += 1
                        else:
                            have.add(s["id"])
                            entries[s["id"]] = s
                            new.append(s["id"])
                    at = len(order) if at is None else min(at, len(order))
                    order[at:at] = new
                    at += len(new)
                    added += len(new)
                    if new:
                        save()
    except Exception as e:
        traceback.print_exc()
        scan["error"] = str(e)
    scan.update(busy=False, seq=seq, first=first, play=play, list=get_list(lid)["id"], added=added, dup=dup, failed=failed)
    touch()
    warm_up()


# ---------- 재생 ----------
def sound_of(sid):
    for f in (Path(entries.get(sid, {}).get("path") or "-"), LIB / str(sid) / "audio.wav"):
        if f.is_file():
            return f
    raise FileNotFoundError(f"Original file not found: {entries.get(sid, {}).get('path', '')}")


def gain_of(sid):
    """곡 사이 음량 맞추기: 목표 음량까지 올리거나 내리되, 최고점이 0dB를 넘지 않는 만큼만 올린다"""
    s, norm = entries.get(sid, {}), settings.get("norm", "off")
    if norm == "off" or s.get("lufs") is None or s["lufs"] <= -70:
        return 1
    up = 3.0 if s.get("channels") == 1 else 0  # 모노 곡은 양쪽에서 함께 나와, 한 채널로 잰 값보다 3dB 크게 들린다
    return 10 ** (min(float(norm) - s["lufs"] - up, max(0, -s["peak"] - up)) / 20)


def shape():
    """설정의 DSP 값을 엔진에. 손으로 고친 설정 파일의 이상한 값은 끈 것으로 본다"""
    num = lambda v: max(-12.0, min(12.0, float(v))) if type(v) in (int, float) and v == v else 0.0
    gains = settings.get("eqGains")
    gains = [num(v) for v in (gains if isinstance(gains, list) else [])[:7]]
    width = settings.get("width")
    width = max(0.0, min(150.0, float(width))) / 100 if type(width) in (int, float) and width == width else 1.0
    hard = settings.get("clipHard")
    hard = max(0.0, min(100.0, float(hard))) / 100 if type(hard) in (int, float) and hard == hard else 0.0
    player.set_dsp(settings.get("eq") is True, num(settings.get("eqPre")), gains + [0.0] * (7 - len(gains)), {"limiter": 1, "clipper": 2}.get(str(settings.get("peak")), 0),
                   {"light": 1, "strong": 2}.get(str(settings.get("crossfeed")), 0), width, settings.get("truePeak") is not False, hard)


def control(body):
    op = body.get("op")
    try:
        if op == "open":
            player.play(body.get("id"), float(body.get("pos") or 0), bool(body.get("play")))
        elif op == "seek":
            player.seek(float(body.get("pos") or 0))
        elif op == "volume":
            player.set_volume(float(body.get("value") or 0))
        elif op == "follow":
            player.follow(body.get("id"))
        elif op in ("resume", "pause"):
            getattr(player, op)()
    except OSError as e:
        return dict(player.view(), failed=str(e))
    return player.view()


# ---------- 분석 ----------
def made_with(d):
    """data.json을 만들 때 쓴 박자 보정. 옛 분석 방식의 결과면 None"""
    try:
        m = re.match(rb'\{"version":(\d+)(?:,"fix":\[([\d.]+),(-?\d+)\])?', store.head(d, 80))
    except (OSError, zlib.error):
        return None
    return [float(m[2] or 0), int(m[3] or 0)] if m and int(m[1]) >= DATA_VERSION else None


def correct(sid, op):
    """박자를 한 단계 고쳐 저장하고 새 박 시각을 돌려준다. 나머지 결과는 다음 prepare 때 다시 만든다."""
    with lock:
        d, s = LIB / str(sid), entries.get(sid)
        if not s or made_with(d) is None:
            return dict(error="This track has not been analyzed yet.")
        if not Path(s.get("path") or "-").is_file():
            return dict(error="Original file not found.")
        worker.stop(lambda do, song: do == "turns" and song == sid)  # 고치는 사이에 바탕이 되는 박이 바뀌지 않게 한다
        from beats import refit
        try:
            data = json.loads(store.read(d, "data"))
        except (OSError, ValueError):
            return dict(error="This track has not been analyzed yet.")
        auto = data.get("auto") or dict(beats=data["beats"], bpm=data["bpm"])  # 보정 기능이 없던 때의 결과는 그 자체가 자동값
        first, power = fixes.get(sid, [0, 0])
        move = {"later": 1, "earlier": -1, "later16": 0.25, "earlier16": -0.25}.get(op)  # 몇 박 옮길지. 16은 1/16마디
        if move:
            first = (first + move * 2.0 ** -power) % 16  # 가장 느린 배율의 한 마디가 16박
        elif op in ("half", "double"):
            power += 1 if op == "double" else -1
        elif op == "reset":
            first = power = 0
        else:
            return dict(error="bad request")
        if abs(power) > 2:
            return dict(error="Tempo can't be changed any further.")
        if power == 0 and first % 4 == 0:
            first = 0
        beats = refit(auto["beats"], data["dur"], (first, power))
        if len(beats) < 9:
            return dict(error="This track is too short for that tempo.")
        fixes[sid] = [float(first), power]
        if fixes[sid] == [0, 0]:
            del fixes[sid]
        write(LIB / "beats.json", json.dumps(fixes))
        if mark(sid):
            save(False)
        return dict(fix=[float(first), power], beats=[round(float(b), 4) for b in beats], bpm=round(auto["bpm"] * 2.0 ** power, 2))


def mark(sid):
    """분석 결과에서 곡 전체의 키(0~11 장조, 12~23 단조)와 BPM을 뽑아 곡 정보에 적는다. 재생목록이 보여 준다. 바뀌었으면 True"""
    global marks
    try:
        data = json.loads(store.read(LIB / sid, "data"))
        b, runs, total = data["beats"], data["keys"], [[0.0, 0.0] for _ in range(12)]
        at = lambda v: b[i := max(0, min(int(v), len(b) - 2))] + (b[i + 1] - b[i]) * (v - i)
        for (beat, key, minor), after in zip(runs, [r[0] for r in runs[1:]] + [len(b) - 1]):
            total[int(key)][bool(minor)] += at(after) - at(beat)
        top = max(range(12), key=lambda k: sum(total[k]))
        new = dict(key=top + 12 * (total[top][1] > total[top][0]), bpm=round((data.get("auto") or data)["bpm"] * 2.0 ** fixes.get(sid, [0, 0])[1], 2))
    except (OSError, ValueError, LookupError, TypeError):
        return False
    with lock:
        s = entries.get(sid)
        if not s or all(s.get(k) == v for k, v in new.items()):
            return False
        s.update(new)
        marks += 1
        return True


def is_current(d):
    """분석 결과가 있고, 지금 분석 방식으로 만든 것인지. 원본이 없어진 곡은 옛 결과라도 쓴다."""
    if not (store.has(d, "data") and store.has(d, "spec")):
        return False
    return made_with(d) == fixes.get(d.name, [0, 0]) or not Path(entries.get(d.name, {}).get("path") or "-").is_file()


def drop_others(sid):
    """sid를 듣기 시작했다. 지나친 곡의 일은 그만둔다. 거의 끝난 분석은 마저 해서 남긴다"""
    for i, j in jobs.items():
        if i != sid and not j.get("error") and j["pct"] < 55:
            j.update(stop=True, again=False)
    worker.stop(lambda do, song: song not in (None, sid) and (do in ("kicks", "levels", "turns") or do == "analyze" and jobs.get(song, {}).get("stop")))


def prepare(sid, start, background):
    global latest
    with lock:
        s = entries.get(sid)
        if not s:
            return dict(error="This track is not in the list.")
        if start and not background and latest != sid:
            latest = sid
            drop_others(sid)
        job = jobs.get(sid)
        if job and not (start and job.get("error")):
            if start and not background:
                job["bg"] = False
            if start and job.get("stop"):  # 그만두는 중인데 다시 필요해졌다
                job["again"] = True
            return job
        d = LIB / sid
        if is_current(d):
            if "lufs" not in s:  # 음량을 따로 적어 두지 않던 버전에서 분석한 곡
                m = json.loads(store.read(d, "data"))["lufs"]
                s.update(lufs=m["i"], peak=m["peak"])
            if start:
                heard(d)
                look_again(sid)
            return dict(ready=True, dur=s["dur"], lufs=s["lufs"], peak=s["peak"])
        if not start:
            return dict(cancelled=True)
        jobs[sid] = job = dict(pct=0, msg="Waiting", bg=background)
        touch()
        analyze_pool.submit(run_job, sid)
        return job


def look_again(sid):
    """변속을 따라가기 전에 분석한 곡이면 뒤에서 변속만 다시 본다. 바뀐 결과는 다음에 틀 때 보인다. 손으로 고친 박자는, 변속을 따라간 결과를 고친 것일 때만 그 보정을 그대로 얹어 다시 본다"""
    d, src = LIB / sid, entries[sid].get("path") or "-"
    try:
        m = re.search(rb'"turns":(\d+)', store.head(d, 80))
    except (OSError, zlib.error):
        return
    if m and int(m[1]) >= TURNS or sid in fixes and not (m and int(m[1])) or sid in turning or not Path(src).is_file():
        return
    turning.add(sid)

    def run():
        try:
            if sid in (latest, player.following):  # 기다리는 사이 지나친 곡은 다음에 본다
                if worker.ask("turns", song=sid, bg=True, src=src, to=str(d), title=entries[sid]["title"]) and mark(sid):
                    save(False)
        except worker.Stopped:
            pass
        except Exception:
            traceback.print_exc()
        finally:
            turning.discard(sid)
    turn_pool.submit(run)


def wait_for(sid, want):
    """작업이 want("playable" 또는 "ready")에 이르거나 끝날 때까지 최대 10초 기다린다."""
    with news:
        news.wait_for(lambda: not (j := jobs.get(sid)) or j.get("error") or want == "playable" and j.get("playable"), 10)
    return prepare(sid, False, False)


def run_job(sid):
    job, s, d = jobs[sid], entries[sid], LIB / sid
    with lock:
        if not job.get("again") and (job.get("stop") or not job["bg"] and latest != sid):  # 기다리는 사이 다른 곡을 골랐다
            jobs.pop(sid, None)
            touch()
            return
        job.update(stop=False, again=False)
    try:
        src = Path(s.get("path", ""))
        if not s.get("path") or not src.is_file():
            raise FileNotFoundError(f"Original file not found: {src}")

        def on(news):  # 진행률, 또는 이제 스펙트로그램을 보여 줄 수 있다는 소식
            info = news.get("playable")
            if info:
                with lock:
                    longer = abs(s["dur"] - info["dur"]) > 0.5
                    s.update(info)
                    save(longer)
                job.update(info, playable=True)
            else:
                job.update(pct=news["pct"], msg=news["msg"])
                if job.get("stop"):  # 일을 막 맡기던 참이라 신호가 닿지 않았을 수 있다
                    worker.stop(lambda do, song: do == "analyze" and song == sid)
            touch()

        keep = made_with(d) is not None  # 박자 보정만 바뀌었으면 스펙트로그램은 그대로 쓴다
        if keep and store.has(d, "spec") and "lufs" in s:
            job.update(dur=s["dur"], lufs=s["lufs"], peak=s["peak"], playable=True)
            touch()
        if not is_current(d):
            worker.ask("analyze", on, song=sid, bg=job["bg"], src=str(src), to=str(d), title=s["title"], fix=fixes.get(sid, (0, 0)), keep=keep)
        new = mark(sid)
        with lock:  # 화면에 보낼 상태를 만드는 중일 수 있다
            jobs.pop(sid, None)
        touch()  # 저장이 끝나길 기다리지 않고 화면을 먼저 채운다
        if new:
            save(False)
        tidy()
    except worker.Stopped:
        with lock:
            if job.get("again"):
                job.update(pct=0, msg="Waiting", playable=False)
                analyze_pool.submit(run_job, sid)
            else:
                jobs.pop(sid, None)
    except Exception as e:
        traceback.print_exc()
        job.update(error=str(e) or type(e).__name__)
    touch()


def levels_ready(sid):
    """0.02초마다의 true peak과 평균 제곱. 처음 물을 때 원본에서 재어 두고, 그 폴더를 돌려준다"""
    d, src = LIB / sid, Path(entries.get(sid, {}).get("path") or "-")
    with levels_lock:
        src = src if src.is_file() else d / "audio.wav"
        if not store.has(d, "levels") and src.is_file() and player.view().get("id") == sid:  # 기다리는 사이 다른 곡으로 넘어갔으면 재지 않는다
            try:
                d.mkdir(parents=True, exist_ok=True)  # 처음 듣는 곡은 분석이 폴더를 만들기 전에 물어 온다
                worker.ask("levels", song=sid, src=str(src), to=str(d))
            except worker.Stopped:
                pass
            except Exception:
                traceback.print_exc()
    return d


def cover_file(sid):
    """곡 커버. 처음 물을 때 만들어 둔다. 빈 파일은 곡 안에 그림이 없다는 뜻이라, 그때는 같은 폴더에 그림이 생겼는지만 본다"""
    f, src = LIB / sid / "cover.id", Path(entries.get(sid, {}).get("path") or "-")
    with cover_lock:
        share_cover(f.parent)
        picture = cover_of(f)
        if src.is_file() and not (picture and picture.is_file()):
            art = next((str(p) for n in COVERS if (p := src.with_name(n)).is_file()), None)
            if art or picture or not f.exists():
                try:
                    f.parent.mkdir(parents=True, exist_ok=True)
                    import cover  # av는 곡을 처음 틀 때 부른다
                    cover.make(str(src), art, f.with_name("cover.jpg"))
                    share_cover(f.parent)
                except Exception:
                    traceback.print_exc()
        return cover_of(f)


def cover_of(f):
    """cover.id가 가리키는 그림. 그림이 없는 곡이거나 아직 모르면 None"""
    try:
        name = f.read_text("ascii")
    except (OSError, ValueError):
        return None
    return LIB / "covers" / (name + ".jpg") if ID.match(name) else None


def share_cover(d):
    """곡 폴더의 cover.jpg를 covers로 옮긴다. 같은 그림이 이미 있으면 이름만 적는다. cover_lock을 잡고 부른다"""
    f, name = d / "cover.jpg", ""
    try:
        data = f.read_bytes()
        if data:
            name = hashlib.sha256(data).hexdigest()[:16]
            to = LIB / "covers" / (name + ".jpg")
            if not to.exists():
                to.parent.mkdir(exist_ok=True)
                tmp = to.with_suffix(".tmp")
                tmp.write_bytes(data)
                tmp.replace(to)
        tmp = d / "cover.new"
        tmp.write_text(name, "ascii")
        tmp.replace(d / "cover.id")
        f.unlink()
    except FileNotFoundError:
        pass
    except OSError:  # 다른 곳에서 읽는 중. 다음에 다시 한다
        traceback.print_exc()


kicks_for = None  # 화면이 마지막으로 킥을 물은 곡


def kicks_file(sid, ahead=False):
    """킥이 울리는 시각과 세기 (kicks.py). 처음 물을 때 원본에서 찾아 둔다. 찾는 방식이 바뀌면 이름의 번호를 올린다.
    ahead: 다음 곡 것을 미리 찾는다. 차례를 기다리는 사이 다른 곡으로 넘어갔으면 찾지 않는다"""
    global kicks_for
    if not ahead:
        kicks_for = sid
    now = kicks_for
    f, src = LIB / sid / f"kicks{KICKS}.bin", Path(entries.get(sid, {}).get("path") or "-")
    with kicks_lock:
        src = src if src.is_file() else f.parent / "audio.wav"
        if not f.exists() and src.is_file() and kicks_for == now:
            try:
                f.parent.mkdir(parents=True, exist_ok=True)
                tmp = f.with_suffix(".tmp")
                worker.ask("kicks", song=sid, bg=player.view().get("id") != sid, src=str(src), to=str(tmp))
                tmp.replace(f)
            except worker.Stopped:
                pass
            except Exception:
                traceback.print_exc()
    return f


# ---------- 분석 결과의 용량 ----------
def heard(d):
    """지금 들은 곡으로 적는다. 용량을 넘으면 오래 안 들은 곡의 분석 결과부터 지운다"""
    for name in ("data.z", store.OLD["data"]):
        try:
            return os.utime(d / name)
        except OSError:
            pass


def compress():
    """1.6까지 압축하지 않고 둔 분석 결과를 조금씩 압축한다. 다 한 뒤에야 용량을 잰다"""
    global packed
    worker.set_priority(True)
    for d in list(LIB.glob("*")):
        if d.is_dir() and ID.match(d.name):
            for name in store.OLD:
                if (d / store.OLD[name]).exists():
                    store.convert(d, name, lock)
                    time.sleep(0.02)
            if (d / "cover.jpg").exists():
                with cover_lock:
                    share_cover(d)
    packed = True
    tidy()


def sizes():
    """(곡 폴더마다 [마지막으로 들은 때, 크기, 커버], 커버마다 크기)"""
    songs, covers = {}, {}
    for d in os.scandir(LIB):
        if d.is_dir() and ID.match(d.name):
            at = size = 0
            for f in os.scandir(d.path):
                s = f.stat()
                size += s.st_size
                if f.name in ("data.z", store.OLD["data"]):
                    at = max(at, s.st_mtime)
            songs[d.name] = at, size, cover_of(Path(d.path, "cover.id"))
        elif d.name == "covers":
            covers = {Path(f.path): f.stat().st_size for f in os.scandir(d.path)}
    return songs, covers


def tidy():
    """분석 결과가 정한 용량을 넘으면 오래 안 들은 곡의 것부터 지운다. 다시 만들 수 없는, 원본이 없는 곡의 것은 남긴다"""
    limit = settings.get("cacheLimit", LIMIT)
    limit = float(limit) * 1048576 if type(limit) in (int, float) and limit >= 0 else LIMIT * 1048576  # 0은 제한 없음
    if not packed:
        return
    with tidy_lock:
        try:
            with cover_lock:  # 커버를 막 옮기는 중이면 그 그림이 남는 것으로 보일 수 있다
                songs, covers = sizes()
                uses = {}
                for _, _, c in songs.values():
                    uses[c] = uses.get(c, 0) + 1
                for c in covers.keys() - uses.keys():
                    c.unlink(missing_ok=True)
                    covers.pop(c)
            total = sum(s for _, s, _ in songs.values()) + sum(covers.values())
            for sid, (_, size, c) in sorted(songs.items(), key=lambda v: v[1][0]):
                if not limit or total <= limit:
                    break
                if not Path(entries.get(sid, {}).get("path") or "-").is_file():
                    continue
                with cover_lock, lock:  # 커버를 만드는 동안 목록까지 붙잡지 않게 이 순서로
                    if sid in jobs or sid == latest or sid in player.holding():
                        continue
                    shutil.rmtree(LIB / sid, ignore_errors=True)
                    total -= size
                    uses[c] -= 1
                    if c in covers and not uses[c]:
                        c.unlink(missing_ok=True)
                        total -= covers.pop(c)
        except OSError:
            traceback.print_exc()


packed = False  # 옛 분석 결과를 다 압축했는지
tidy_lock = threading.Lock()
levels_lock, cover_lock, write_lock, kicks_lock = threading.Lock(), threading.Lock(), threading.Lock(), threading.Lock()


class Handler(SimpleHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, ".js": "text/javascript", ".ttf": "font/ttf"}

    def log_message(self, *a):
        pass

    def handle(self):
        try:
            super().handle()
        except ConnectionError:  # 답을 기다리던 화면이 요청을 끊거나 창이 닫힌 것은 정상
            pass

    def reply(self, obj, code=200):
        body = obj if isinstance(obj, bytes) else json.dumps(obj, ensure_ascii=False).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def allowed(self):
        """다른 웹사이트가 이 서버를 몰래 호출하지 못하게 막는다."""
        origin = self.headers.get("Origin")
        ok = self.headers.get("Host") in HOSTS and (not origin or urlparse(origin).netloc in HOSTS)
        if not ok:
            self.close_connection = True
            self.reply(dict(error="forbidden"), 403)
        return ok

    def do_GET(self):
        if not self.allowed():
            return
        url = urlparse(self.path)
        path = unquote(url.path)
        if path == "/api/state":  # 목록은 바뀌었을 때만 보낸다
            query = parse_qs(url.query)
            seen = query.get("rev", ["0"])[0]
            with news:
                if "tick" in query:
                    news.wait_for(lambda: str(tick) != query["tick"][0], 25)
                out = dict(rev=rev, tick=tick, marks=marks, jobs={k: dict(v) for k, v in jobs.items()}, scan=dict(scan), rack=rack.view())
                if seen != str(rev):
                    used = {i for l in lists for i in l["ids"]}
                    out.update(lists=lists, songs=[s for i, s in entries.items() if i in used])
                elif query.get("marks", [str(marks)])[0] != str(marks):
                    out.update(tags={i: [s["key"], s["bpm"]] for i, s in entries.items() if "key" in s})
                out = json.dumps(out, ensure_ascii=False).encode()
            return self.reply(out)  # 보내는 동안에는 잠그지 않는다
        if path == "/api/player":  # 재생 상태. 바뀌거나, 재생 중이면 1초가 지나면 답한다
            return self.reply(player.wait(int(parse_qs(url.query).get("seq", ["-1"])[0]), 1))
        if path == "/api/wave":  # 미터가 쓸 소리. 앞 8바이트는 샘플레이트와 첫 표본의 번호
            query = parse_qs(url.query)
            rate, at, data = player.wave(int(query["key"][0]), int(query["from"][0]))
            return self.send_bytes(struct.pack("<ii", rate, at) + data)
        if path == "/api/dropouts":  # 켠 뒤로 끊긴 횟수와 길이(ms)
            return self.reply({name: player.cuts[2 * i:2 * i + 2] for i, name in enumerate(engine.CUTS)})
        if path == "/api/devices":
            return self.reply(worker.devices())
        if path == "/api/plugins":
            return self.reply(rack.plugins())
        if path == "/api/settings":
            return self.reply(settings)
        m = re.match(r"^/library/([0-9a-f]{16})/(data|spec|levels)\.(json|bin)$", path)
        if m:
            try:
                body = store.read(levels_ready(m[1]) if m[2] == "levels" else LIB / m[1], m[2])
            except (OSError, ValueError):
                return self.send_error(404)
            return self.send_bytes(body)
        m = re.match(r"^/library/([0-9a-f]{16})/kicks\.bin$", path)
        if m:
            return self.send_media(kicks_file(m[1], url.query == "ahead"), "no-store")
        m = re.match(r"^/library/([0-9a-f]{16})/cover\.jpg$", path)
        if m:
            f = cover_file(m[1])
            if f and f.is_file():
                return self.send_media(f, "no-store")
            self.send_response(204)  # 커버가 없는 곡
            return self.end_headers()
        name = "index.html" if path == "/" else path.lstrip("/")
        if "/" in name or "\\" in name or ":" in name or not (WEB / name).is_file():
            return self.send_error(404)
        self.send_media(WEB / name)

    def send_bytes(self, body):
        self.send_response(200)
        self.send_header("Content-Type", "application/octet-stream")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def send_media(self, f, cache="no-cache"):
        if not f.is_file():
            return self.send_error(404)
        size = f.stat().st_size
        a, z, code = 0, size - 1, 200
        m = re.match(r"^bytes=(\d+)-(\d*)$", self.headers.get("Range", ""))
        if m:
            a, z, code = int(m[1]), min(int(m[2] or size - 1), size - 1), 206
            if a > z:
                self.send_response(416)
                self.send_header("Content-Range", f"bytes */{size}")
                self.send_header("Content-Length", "0")
                return self.end_headers()
        self.send_response(code)
        self.send_header("Content-Type", self.guess_type(str(f)))
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Cache-Control", cache)
        self.send_header("Content-Length", str(z - a + 1))
        if code == 206:
            self.send_header("Content-Range", f"bytes {a}-{z}/{size}")
        self.end_headers()
        with f.open("rb") as h:
            h.seek(a)
            left = z - a + 1
            while left > 0 and (buf := h.read(min(left, 1 << 18))):
                self.wfile.write(buf)
                left -= len(buf)

    def do_POST(self):
        if not self.allowed():
            return
        size = int(self.headers.get("Content-Length") or 0)
        if size > 1 << 24:
            self.close_connection = True
            return self.reply(dict(error="too large"), 413)
        try:
            body = json.loads(self.rfile.read(size) or b"{}")
        except ValueError:
            return self.reply(dict(error="bad json"), 400)
        path = urlparse(self.path).path
        if path == "/api/prepare":
            if body.get("wait"):
                return self.reply(wait_for(body.get("id"), body["wait"]))
            return self.reply(prepare(body.get("id"), body.get("start", False), body.get("bg", False)))
        if path == "/api/player":
            return self.reply(control(body))
        if path == "/api/beats":
            return self.reply(correct(body.get("id"), body.get("op")))
        if closing and path in ("/api/focus", "/api/add"):
            return self.reply(dict(error="closing"), 503)
        if path == "/api/focus":
            on_focus()
        elif path == "/api/ready":  # 첫 화면이 다 그려졌다
            on_ready()
        elif path == "/api/title":
            on_title(" ".join(str(body.get("title") or "Toneko").split())[:300])
        elif path == "/api/fullscreen":
            on_fullscreen()
        elif path == "/api/quit":
            self.reply(dict(ok=True))
            return on_quit()
        elif path == "/api/settings":
            with lock:
                settings.update(body)  # 비웠다 채우면 그 사이 재생 중인 곡의 음량이 흔들린다
                for k in settings.keys() - body.keys():
                    del settings[k]
                write(HOME / "settings.json", json.dumps(settings, ensure_ascii=False, indent=1))
            on_settings(settings)
            shape()
            rack.sync(settings)
            player.set_device(settings.get("device", ""))
            threading.Thread(target=tidy, daemon=True).start()
        elif path == "/api/rack":
            if body.get("op") == "scan":
                threading.Thread(target=rack.search, daemon=True).start()
            else:
                rack.order(body.get("op"), int(body.get("key") or 0))
        elif path in ("/api/add", "/api/open", "/api/drop"):
            # add: 경로 직접, open: 파일/폴더 선택 창, drop: 창에 끌어다 놓은 것
            paths = body.get("paths", []) if path == "/api/add" else on_open(body.get("kind", "files")) if path == "/api/open" else on_drop(body.get("count", 1))
            lid = body.get("list")
            if paths and body.get("kind") == "playlist":  # 불러온 재생목록은 파일 이름으로 새 목록을 만든다
                with lock:
                    lid = new_list(Path(paths[0]).stem)["id"]
                    save()
            if paths:
                scan["busy"] = True
                scan_pool.submit(run_scan, paths, body.get("at"), body.get("play", False), lid, body.get("kind") == "replace")
            return self.reply(dict(ok=True, count=len(paths), list=lid))
        elif path == "/api/order":  # 순서 변경, 제거, 정렬, 실행 취소는 모두 "새 목록"을 보내는 것
            with lock:
                ids = list(dict.fromkeys(i for i in body.get("ids", []) if i in entries))
                if body.get("rev") != rev:
                    return self.reply(dict(error="stale"), 409)
                get_list(body.get("list"))["ids"][:] = ids
                save()
                return self.reply(dict(rev=rev))
        elif path == "/api/lists":
            with lock:
                target, op = get_list(body.get("list")), body.get("op")
                if op != "new" and target["id"] != body.get("list"):  # 이미 지운 목록. 다른 목록을 대신 지우거나 고치지 않는다
                    return self.reply(dict(list=target["id"]))
                if op == "new":
                    target = new_list(body.get("name"), [i for i in body.get("ids", []) if i in entries])
                elif op == "rename" and body.get("name", "").strip():
                    target["name"] = body["name"].strip()[:60]
                elif op == "delete" and len(lists) > 1:
                    lists.remove(target)
                    target = lists[0]
                save()
                return self.reply(dict(list=target["id"]))
        elif path == "/api/dead":
            with lock:
                items = [entries[i] for i in get_list(body.get("list"))["ids"]]
            return self.reply(dict(ids=[s["id"] for s in items if s.get("path") and not Path(s["path"]).is_file()]))
        elif path == "/api/export":
            target = get_list(body.get("list"))
            f = on_save(re.sub(r'[<>:"/\\|?*]', "_", target["name"]) + ".m3u8")
            if not f:
                return self.reply(dict(cancelled=True))
            items = [entries[i] for i in target["ids"] if entries[i].get("path")]
            rows = [f"#EXTINF:{round(s['dur'])},{s['artist'] + ' - ' if s.get('artist') else ''}{s['title']}\n{s['path']}" for s in items]
            try:
                Path(f).write_text("#EXTM3U\n" + "\n".join(rows) + "\n", encoding="utf-8")
            except OSError as e:
                return self.reply(dict(error=e.strerror or str(e)))
            return self.reply(dict(count=len(items), name=Path(f).name))
        elif path == "/api/dragout":  # 창 밖으로 끌어내기. 놓을 때까지 답을 미룬다
            with lock:
                paths = [entries[i].get("path") for i in body.get("ids", []) if i in entries]
            paths = [p for p in paths if p and Path(p).is_file()]
            if not paths:
                return self.reply(dict(error="Original file not found."))
            return self.reply(dict(copied=len(paths) if on_drag(paths) else 0))
        elif path == "/api/reveal":
            f = entries.get(body.get("id"), {}).get("path")
            if not f or not Path(f).exists():
                return self.reply(dict(error="Original file not found."), 404)
            subprocess.Popen(f'explorer /select,"{f}"')
        else:
            return self.reply(dict(error="not found"), 404)
        self.reply(dict(ok=True))


def warm_up():
    """분석할 곡이 있으면 분석 프로세스를 미리 띄워 첫 분석이 늦지 않게 한다."""
    if any(s.get("path") and not is_current(LIB / i) for i, s in list(entries.items())):
        worker.ask("ready")


def make_server():
    ThreadingHTTPServer.allow_reuse_address = False  # 이미 실행 중이면 OSError
    ThreadingHTTPServer.daemon_threads = True
    httpd = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
    load_settings()
    load_fixes()
    load_playlist()  # 포트를 잡은 뒤에만 library를 건드린다
    global player
    player = engine.Engine(sound_of, gain_of, on_cut=on_cut)
    shape()
    player.set_device(settings.get("device", ""))

    def soon():
        try:
            rack.begin(LIB / "vst", settings, lambda: engine.native(), touch)
        except Exception:
            traceback.print_exc()
        time.sleep(1)
        old = [i for i, s in list(entries.items()) if "key" not in s and store.has(LIB / i, "data")]  # 키와 BPM을 적어 두지 않던 버전에서 분석한 곡
        new = False
        for i in old:
            new |= mark(i)
            time.sleep(0.002)  # 재생 중인 소리를 막지 않게
        if new:
            save(False)
        warm_up()
        compress()

    threading.Thread(target=soon, daemon=True).start()
    return httpd


if __name__ == "__main__":  # 개발용: 창 없이 서버만
    print(URL, flush=True)
    make_server().serve_forever()
