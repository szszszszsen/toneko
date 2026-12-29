"""음원을 읽고 분석하는 일은 따로 띄운 프로세스가 맡는다. 할 일이 없으면 꺼져서 쓰던 메모리를 모두 돌려준다.

프로그램 쪽은 ask(), 분석 프로세스 쪽은 run(). 둘은 한 줄에 JSON 하나씩 주고받는다.
"""
import gc
import json
import os
import queue
import subprocess
import sys
import threading
import traceback
from pathlib import Path

IDLE, READY = 10, 60  # 이만큼(초) 일이 없으면 끈다. READY는 첫 분석을 위해 미리 띄워 두었을 때

lock = threading.Lock()
listing = threading.Lock()  # 장치 목록은 한 번에 하나씩
child = None   # 떠 있는 프로세스
waiting = {}   # 번호 -> (프로세스, 답을 받을 큐, 일의 종류, 곡)
count = 0
timer = None


class Stopped(Exception):
    """stop()으로 그만두게 한 일"""


def spawn():
    own = [sys.executable] if getattr(sys, "frozen", False) else [sys.executable, str(Path(__file__).with_name("host.py"))]
    return subprocess.Popen(own + ["--worker"], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), env={**os.environ, "PYTHONUTF8": "1", "OPENBLAS_NUM_THREADS": "1"})


def start():
    p = spawn()
    threading.Thread(target=listen, args=(p,), daemon=True).start()
    return p


def listen(p):
    global child
    for line in p.stdout:
        try:
            m = json.loads(line)
        except ValueError:  # 드라이버나 라이브러리가 제멋대로 찍은 글
            continue
        with lock:
            box = waiting.get(m["n"])
        if box:
            box[1].put(m)
    with lock:  # 끝났다. 일하던 중이었다면 기다리는 쪽에 알린다
        if child is p:
            child = None
        for owner, box, *_ in waiting.values():
            if owner is p:
                box.put(dict(error="Analysis stopped unexpectedly."))
    p.wait()


def rest():
    global child
    with lock:
        if child and not waiting:
            child.stdin.close()
            child = None


def devices():
    """출력 장치 목록. 띄웠다 내려도 자원을 다 돌려주지 않는 ASIO 드라이버가 있어, 한 번 쓰고 끝나는 프로세스에 맡긴다"""
    with listing:
        p = spawn()
        late = threading.Timer(40, p.kill)  # 대답하지 않는 ASIO 드라이버
        late.daemon = True
        late.start()
        try:
            p.stdin.write(b'{"n": 0, "do": "devices"}\n')
            p.stdin.flush()
            return json.loads(p.stdout.readline() or b"{}").get("done") or []
        finally:
            p.stdin.close()
            p.stdout.close()
            p.wait()
            late.cancel()


def stop(unwanted):
    """unwanted(일의 종류, 곡)이 참인 일을 그만두게 한다. 맡긴 쪽의 ask()에서는 Stopped가 난다"""
    with lock:
        for n, (owner, _, do, song) in waiting.items():
            if unwanted(do, song):
                try:
                    owner.stdin.write((json.dumps(dict(n=n, do="stop")) + "\n").encode())
                    owner.stdin.flush()
                except (OSError, ValueError):  # 이미 꺼졌다
                    pass


def ask(do, on=None, song=None, **args):
    """일을 맡기고 결과를 기다린다. 중간 소식은 on(소식)으로 전한다."""
    global child, count, timer
    box = queue.SimpleQueue()
    with lock:
        if timer:
            timer.cancel()
        count += 1
        n = count
        line = (json.dumps(dict(args, n=n, do=do)) + "\n").encode()
        child = child or start()
        try:
            child.stdin.write(line)
            child.stdin.flush()
        except OSError:  # 그 사이 꺼졌다
            child = start()
            child.stdin.write(line)
            child.stdin.flush()
        waiting[n] = child, box, do, song
    try:
        while True:
            m = box.get()
            if "stopped" in m:
                raise Stopped
            if "error" in m:
                if m.get("trace"):
                    print(m["trace"], file=sys.stderr)
                raise RuntimeError(m["error"])
            if "done" in m:
                return m["done"]
            if on:
                on(m)
    finally:
        with lock:
            del waiting[n]
            if not waiting:
                timer = threading.Timer(READY if do == "ready" else IDLE, rest)
                timer.daemon = True
                timer.start()


# ---------- 분석 프로세스 ----------
def set_priority(low):
    """미리 해 두는 분석은 재생과 화면에 양보한다."""
    try:
        import ctypes
        k = ctypes.windll.kernel32
        k.GetCurrentThread.restype = ctypes.c_void_p
        k.SetThreadPriority(ctypes.c_void_p(k.GetCurrentThread()), -1 if low else 0)
    except (AttributeError, OSError):
        pass


def run():
    inp, out, one = os.fdopen(0, "rb"), os.fdopen(os.dup(1), "wb"), threading.Lock()
    os.dup2(os.open(os.devnull, os.O_WRONLY), 1)  # 라이브러리나 드라이버가 찍는 글이 답에 섞이지 않게
    asked = {}  # 번호 -> 그만두라는 신호
    import analyze as A

    def say(n, **m):
        with one:
            out.write((json.dumps(dict(m, n=n)) + "\n").encode())
            out.flush()

    def work(n, do, bg=False, src=None, to=None, title="", fix=(0, 0), keep=False):
        try:
            set_priority(bg)
            A.listen(asked[n])
            r = None
            if do == "probe":
                r = A.probe(src, Path(src).name)
            elif do == "devices":
                import engine
                r = engine.devices()
            elif do == "levels":
                import store
                store.write(Path(to), "levels", A.levels(src).tobytes())
            elif do == "kicks":
                import kicks
                Path(to).write_bytes(kicks.find(src).tobytes())
            elif do == "turns":
                r = A.recheck(src, to, title)
            elif do == "analyze":
                r = A.analyze(src, to, title, lambda pct, msg: say(n, pct=pct, msg=msg), lambda **info: say(n, playable=info), tuple(fix), keep)
            say(n, done=r)
        except A.Stopped:
            say(n, stopped=True)
        except Exception as e:
            say(n, error=str(e) or type(e).__name__, trace=traceback.format_exc())
        finally:
            asked.pop(n, None)
            gc.collect()  # 풀어 낸 소리 조각은 서로를 가리키고 있어, 그냥 두면 곡마다 수십 MB씩 쌓인다

    for line in inp:
        m = json.loads(line)
        if m["do"] == "stop":
            if m["n"] in asked:
                asked[m["n"]].set()
            continue
        asked[m["n"]] = threading.Event()
        threading.Thread(target=work, kwargs=m, daemon=True).start()
    os._exit(0)  # 프로그램이 닫혔거나 할 일이 없다
