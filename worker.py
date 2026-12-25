"""음원을 읽고 분석하는 일은 따로 띄운 프로세스가 맡는다. 할 일이 없으면 꺼져서 쓰던 메모리를 모두 돌려준다.

프로그램 쪽은 ask(), 분석 프로세스 쪽은 run(). 둘은 한 줄에 JSON 하나씩 주고받는다.
"""
import json
import os
import queue
import subprocess
import sys
import threading
import traceback
from pathlib import Path

IDLE = 60  # 이만큼(초) 일이 없으면 끈다

lock = threading.Lock()
child = None   # 떠 있는 프로세스
waiting = {}   # 번호 -> (프로세스, 답을 받을 큐)
count = 0
timer = None


def start():
    own = [sys.executable] if getattr(sys, "frozen", False) else [sys.executable, str(Path(__file__).with_name("app.py"))]
    p = subprocess.Popen(own + ["--worker"], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                         creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), env={**os.environ, "PYTHONUTF8": "1", "OPENBLAS_NUM_THREADS": "1"})
    threading.Thread(target=listen, args=(p,), daemon=True).start()
    return p


def listen(p):
    global child
    for line in p.stdout:
        m = json.loads(line)
        with lock:
            box = waiting.get(m["n"])
        if box:
            box[1].put(m)
    with lock:  # 끝났다. 일하던 중이었다면 기다리는 쪽에 알린다
        if child is p:
            child = None
        for owner, box in waiting.values():
            if owner is p:
                box.put(dict(error="Analysis stopped unexpectedly."))
    p.wait()


def rest():
    global child
    with lock:
        if child and not waiting:
            child.stdin.close()
            child = None


def ask(do, on=None, **args):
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
        waiting[n] = child, box
    try:
        while True:
            m = box.get()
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
                timer = threading.Timer(IDLE, rest)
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
    inp, out, one = os.fdopen(0, "rb"), os.fdopen(1, "wb"), threading.Lock()
    import analyze as A

    def say(n, **m):
        with one:
            out.write((json.dumps(dict(m, n=n)) + "\n").encode())
            out.flush()

    def work(n, do, bg=False, src=None, to=None, title="", fix=(0, 0), keep=False, art=None):
        try:
            set_priority(bg)
            r = None
            if do == "probe":
                r = A.probe(src, Path(src).name)
            elif do == "devices":
                import engine
                r = engine.devices()
            elif do == "levels":
                Path(to).write_bytes(A.levels(src).tobytes())
            elif do == "cover":
                A.cover(src, art, to)
            elif do == "analyze":
                r = A.analyze(src, to, title, lambda pct, msg: say(n, pct=pct, msg=msg), lambda **info: say(n, playable=info), tuple(fix), keep)
            say(n, done=r)
        except Exception as e:
            say(n, error=str(e) or type(e).__name__, trace=traceback.format_exc())

    for line in inp:
        threading.Thread(target=work, kwargs=json.loads(line), daemon=True).start()
    os._exit(0)  # 프로그램이 닫혔거나 할 일이 없다
