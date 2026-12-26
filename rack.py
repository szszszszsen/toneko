"""이펙트 랙 관리. 플러그인은 따로 띄운 Toneko Rack.exe(vst.cs)가 돌리고, 여기서는 띄우고, 시키고, 죽으면 되살린다.

settings["rack"]        다섯 칸. [{key, kind, path, uid, name, vendor, on} 또는 None]
settings["rackOn"]      랙을 켰는지
settings["vstFolders"]  플러그인을 찾을 폴더들. 없으면 흔히 쓰는 폴더
library/vst/<key>.state 플러그인마다의 설정값, plugins.json 찾아 둔 플러그인 목록
랙이 꺼져 있거나 비어 있으면 프로그램을 띄우지 않는다.
"""
import json
import os
import re
import struct
import subprocess
import threading
import time
import traceback
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
EXE = HERE / "Toneko Rack.exe"
SLOTS = 5
KINDS = {"VST", "VST3"}
QUIET = getattr(subprocess, "CREATE_NO_WINDOW", 0)

lock = threading.RLock()
native = told = lambda: None  # server.py가 채운다
folder = Path(".")               # library/vst
want = []       # 지금 있어야 할 칸들 (None 빼고, 순서대로)
running = False
host = None     # 떠 있는 프로세스
loaded = {}     # key -> 칸의 정보. 지금 host에 맡긴 것
waiting = set() # 여는 중인 key
sent = None     # 마지막으로 보낸 순서
status = {}     # key -> {state, why}
deaths = []     # 까닭을 모르게 죽은 시각들
found = {}      # 파일 -> {sig, items, bad}
scan = dict(busy=False, done=0, total=0)
folders = []
scanning = threading.Lock()
seen = dict(pid=0, slots={})  # 화면에 보일 상태의 사본
since = 0       # 마지막으로 플러그인을 열라고 시킨 시각


def changed():
    """서버는 자기 잠금을 쥔 채 view를 부른다. 거기서 이쪽 잠금을 기다리면 서로 물리므로, 바뀔 때마다 사본을 만들어 둔다"""
    global seen
    with lock:
        seen = dict(pid=host.pid if host else 0, slots={str(k): dict(v) for k, v in status.items()})
    told()


# ---------- 설정 ----------
def slots(settings):
    """설정의 칸들 중 쓸 수 있는 것. 손으로 고친 이상한 값은 버린다"""
    out, seen = [], set()
    for s in (settings.get("rack") if isinstance(settings.get("rack"), list) else [])[:SLOTS]:
        if isinstance(s, dict) and type(s.get("key")) in (int, float) and s.get("kind") in KINDS and all(isinstance(s.get(k), str) and not set(s[k]) & set("\t\r\n") for k in ("path", "uid", "name")):
            key = int(s["key"])
            if 0 < key < 1 << 31 and key not in seen:
                seen.add(key)
                out.append(dict(key=key, kind=s["kind"], path=s["path"], uid=s["uid"], name=s["name"], on=s.get("on") is not False))
    return out


def usual():
    """플러그인이 흔히 설치되는 폴더 중 있는 것"""
    a, b = os.environ.get("CommonProgramFiles", r"C:\Program Files\Common Files"), os.environ.get("ProgramFiles", r"C:\Program Files")
    return [str(p) for p in (Path(a, "VST3"), Path(a, "VST2"), Path(b, "VstPlugins"), Path(b, "Steinberg", "VstPlugins")) if p.is_dir()]


def sync(settings):
    """설정대로 맞춘다. 설정이 바뀔 때마다 불리므로 달라진 것만 시킨다"""
    global want, running, folders
    with lock:
        l = settings.get("vstFolders")
        folders = [f for f in l if isinstance(f, str)] if isinstance(l, list) else usual()
        want, running = slots(settings), settings.get("rackOn") is True
        for k in [k for k in status if k not in {s["key"] for s in want}]:
            del status[k]
        arrange()


def arrange():
    """lock을 쥐고 부른다"""
    global sent, since, host
    if not running or not want:
        return stop()
    if not host:
        if all(status.get(s["key"], {}).get("state") in ("dead", "failed") for s in want):
            return
        if not start():
            return
    keep = {s["key"]: s for s in want}
    if waiting - keep.keys() and time.monotonic() - since > 10:  # 여는 중에 멈춘 플러그인을 뺐다. 그 프로그램은 더 듣지 못하므로 새로 띄운다
        p, host = host, None
        p.kill()
        native().Rack.Close()
        if not start():
            return
    for k in [k for k, s in loaded.items() if k not in keep or keep[k]["path"] != s["path"] or keep[k]["uid"] != s["uid"]]:
        tell("drop", k)
        del loaded[k]
        waiting.discard(k)
    for k, s in keep.items():
        if k not in loaded and status.get(k, {}).get("state") not in ("dead", "failed"):
            loaded[k] = s
            waiting.add(k)
            status[k] = dict(state="loading")
            tell("load", k, s["kind"], s["path"], s["uid"], s["name"], folder / f"{k}.state")
            sent, since = None, time.monotonic()
    order = [s["key"] for s in want if s["on"] and s["key"] in loaded]
    if order != sent:
        sent = order
        tell("chain", *order)
    changed()


# ---------- 플러그인 프로그램 ----------
def tell(*words):
    try:
        host.stdin.write(("\t".join(map(str, words)) + "\n").encode())
        host.stdin.flush()
    except (OSError, ValueError, AttributeError):  # 방금 죽었다. hear가 알아서 한다
        pass


def start():
    global host, sent
    for p in old:
        try:
            p.wait(4)
        except subprocess.TimeoutExpired:
            p.kill()
    old.clear()
    name = "toneko-rack-" + os.urandom(8).hex()
    try:
        folder.mkdir(parents=True, exist_ok=True)
        native().Rack.Open(name)
        p = subprocess.Popen([str(EXE), name, str(os.getppid())], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=None if os.environ.get("TONEKO_PORT") else subprocess.DEVNULL, creationflags=QUIET)
    except Exception as e:
        traceback.print_exc()
        native().Rack.Close()
        for s in want:
            status[s["key"]] = dict(state="failed", why=getattr(e, "strerror", None) or "Couldn't start")
        changed()
        return False
    host, sent = p, None
    loaded.clear()
    waiting.clear()
    threading.Thread(target=hear, args=(p,), daemon=True).start()
    threading.Thread(target=watch, args=(p,), daemon=True).start()
    return True


def stop():
    """랙을 껐다. 표준 입력을 닫으면 설정값을 저장하고 스스로 끝난다"""
    global host, sent
    if host:
        p, host, sent = host, None, None
        native().Rack.Close()
        loaded.clear()
        waiting.clear()
        for k in [k for k, v in status.items() if v["state"] in ("ok", "loading")]:
            del status[k]
        try:
            p.stdin.close()
        except OSError:
            pass
        old.append(p)
        changed()


old = []  # 끝나는 중인 프로세스. 다시 띄우기 전에 기다려야 저장한 값을 읽는다


def hear(p):
    armed = False
    for line in p.stdout:
        if not line.startswith(b"\x01"):  # 플러그인이 제멋대로 찍은 글
            continue
        w = line[1:].decode("utf-8", "replace").rstrip("\r\n").split("\t")
        with lock:
            if host is not p:
                continue
            k = int(w[1]) if len(w) > 1 and w[1].isdigit() else 0
            if w[0] in ("loaded", "failed") and k in waiting:
                waiting.discard(k)
                status[k] = dict(state="ok", window=w[2] == "1") if w[0] == "loaded" else dict(state="failed", why=w[2])
                if w[0] == "failed":
                    loaded.pop(k, None)
                if not armed and not waiting:
                    armed = True
                    native().Rack.Arm(p.pid)
            elif w[0] == "note" and k in status:
                status[k]["why"] = w[2]
            changed()
    p.wait()
    with lock:
        if host is p:
            died()


def watch(p):
    """플러그인 하나가 소리를 붙들고 놓지 않으면 끝낸다"""
    while p.poll() is None:
        time.sleep(1)
        with lock:
            if host is not p:
                return
            hung = native().Rack.Hung()
        if hung:
            p.kill()


def died():
    """플러그인 프로그램이 죽었다. 그때 부르던 플러그인만 멈춘 것으로 두고 나머지는 다시 띄운다"""
    global host
    k, now = native().Rack.Culprit(), time.monotonic()
    host = None
    native().Rack.Close()
    loaded.clear()
    waiting.clear()
    if k in status:
        status[k] = dict(state="dead", why="Stopped working")
    else:
        deaths[:] = [t for t in deaths if now - t < 60] + [now]
        if len(deaths) > 2:  # 누구 탓인지 모른 채 자꾸 죽는다
            for v in status.values():
                v.update(state="dead", why="Stopped working")
    arrange()
    changed()


def order(op, key):
    with lock:
        if op == "edit":
            tell("edit", key)
        elif op == "reload" and key in status:
            del status[key]
            deaths.clear()
            arrange()


# ---------- 플러그인 찾기 ----------
def is64(f):
    """64비트 DLL인지. 32비트는 열어 볼 것도 없다"""
    try:
        with open(f, "rb") as h:
            if h.read(2) != b"MZ":
                return False
            h.seek(60)
            h.seek(struct.unpack("<I", h.read(4))[0])
            return h.read(6) == b"PE\0\0\x64\x86"
    except (OSError, struct.error):
        return False


def files(top):
    for d, dirs, names in os.walk(top):
        for l in dirs, names:  # FL Studio의 내장 플러그인은 FL Studio 밖에서 쓸 수 없고, 열면 안내 창을 띄운다
            l[:] = [n for n in l if not n.lower().startswith("fl studio")]
        for n in [n for n in dirs if n.lower().endswith(".vst3")]:  # 폴더 모양의 플러그인. 안쪽은 뒤지지 않는다
            dirs.remove(n)
            f = Path(d, n)
            if any((f / "Contents" / "x86_64-win").glob("*.vst3")):
                yield str(f)
        for n in names:
            if n.lower().endswith((".vst3", ".dll")) and is64(os.path.join(d, n)):
                yield os.path.join(d, n)


def sig(f):
    p = Path(f)
    if p.is_dir():
        p = next((p / "Contents" / "x86_64-win").glob("*.vst3"))
    s = p.stat()
    return [s.st_size, int(s.st_mtime)]


def look(f):
    """파일 하나를 따로 띄운 프로세스에서 열어 이름을 묻는다. 여기서 죽거나 멈춰도 그 파일만 빠진다"""
    items, bad = [], None
    p = subprocess.Popen([str(EXE), "--scan", f], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, creationflags=QUIET | getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0))
    try:
        out = p.communicate(timeout=40)[0]
    except subprocess.TimeoutExpired:
        p.kill()
        p.communicate()
        return dict(items=[], bad="Took too long")
    done = False
    for line in out.splitlines():
        w = line[1:].decode("utf-8", "replace").split("\t") if line.startswith(b"\x01") else [""]
        if w[0] == "fx" and len(w) > 4 and w[4] == "1" and w[2]:
            items.append(dict(uid=w[1], name=w[2], vendor=w[3]))
        elif w[0] == "bad":
            bad = w[1]
        done |= w[0] in ("end", "bad")
    return dict(items=items, bad=bad if done else "Stopped working")


def keep_found():
    folder.mkdir(parents=True, exist_ok=True)
    tmp = folder / "plugins.tmp"
    tmp.write_text(json.dumps(found, ensure_ascii=False), encoding="utf-8")
    tmp.replace(folder / "plugins.json")


def search():
    """폴더들을 뒤져 새로 생기거나 바뀐 파일만 열어 본다"""
    if not scanning.acquire(blocking=False):
        return
    try:
        scan.update(busy=True, done=0, total=0)
        changed()
        now = {}
        for top in list(folders):
            for f in files(top):
                try:
                    now[f] = sig(f)
                except (OSError, StopIteration):
                    pass
        with lock:
            for f in [f for f in found if f not in now and any(inside(f, t) for t in folders)]:
                del found[f]
            todo = [f for f, s in now.items() if found.get(f, {}).get("sig") != s or found[f].get("bad") == "Took too long"]  # 못 연 파일은 바뀌기 전까지 다시 열지 않는다. 열 때마다 창을 띄우는 것도 있다
        scan.update(total=len(todo))
        changed()

        def one(f):
            got = look(f)
            with lock:
                found[f] = dict(got, sig=now[f])
                scan["done"] += 1
            changed()

        with ThreadPoolExecutor(3) as ex:
            list(ex.map(one, todo))
        with lock:
            keep_found()
    except Exception:
        traceback.print_exc()
    finally:
        scan["busy"] = False
        scanning.release()
        changed()


def inside(f, top):
    return os.path.normcase(f).startswith(os.path.normcase(top).rstrip("\\") + "\\")


LAYOUT = re.compile(r" ((?:Mono|Stereo|Quad|LCR|LCRS|\d\.\d(?:\.\d)?)(?:/(?:Mono|Stereo|Quad|LCR|LCRS|\d\.\d(?:\.\d)?))?)$")
FIT = ["Stereo", "Mono/Stereo", "Mono"]


def fitting(items):
    """Waves는 한 플러그인을 채널 배치마다 따로 내놓는다(700개가 넘는다). 스테레오에 가장 맞는 것 하나씩만 남긴다"""
    best = {}
    for i in items:
        w = LAYOUT.search(i["name"]) if i["vendor"] == "Waves" else None
        if w and w[1] in FIT:
            base = i["name"][:w.start()]
            best[base] = min(best.get(base, 9), FIT.index(w[1]))
    for i in items:
        w = LAYOUT.search(i["name"]) if i["vendor"] == "Waves" else None
        if not w or w[1] in FIT and best[i["name"][:w.start()]] == FIT.index(w[1]):
            yield i


def plugins():
    """화면에 보일 목록. 여러 폴더에 똑같이 들어 있는 것은 하나만"""
    with lock:
        out, seen, count = [], set(), {t: 0 for t in folders}
        for f, v in found.items():
            tops = [t for t in folders if inside(f, t)]
            kind = "VST3" if f.lower().endswith(".vst3") else "VST"
            items = list(fitting(v["items"])) if tops else []
            for t in tops:
                count[t] += len(items)
            for i in items:
                mark = kind, i["uid"], i["name"], i["vendor"]
                if mark not in seen:
                    seen.add(mark)
                    out.append(dict(i, kind=kind, path=f))
        out.sort(key=lambda i: (i["name"].lower(), i["kind"], i["path"]))
        return dict(items=out, folders=[dict(path=t, count=c, there=os.path.isdir(t)) for t, c in count.items()])


def view():
    return dict(scan, **seen)


def begin(where, settings, ask, tick):
    """서버가 켜질 때 한 번"""
    global folder, native, told
    folder, native, told = where, ask, tick
    try:
        found.update(json.loads((folder / "plugins.json").read_text(encoding="utf-8")))
    except (OSError, ValueError):
        pass
    kept = {s["key"] for s in slots(settings)}
    for f in folder.glob("*.state"):  # 지난번에 랙에서 뺀 플러그인의 설정값
        if f.stem.isdigit() and int(f.stem) not in kept:
            f.unlink(missing_ok=True)
    sync(settings)
