# 엔진을 띄워 이펙트 랙을 처음부터 끝까지 써 본다: 찾기, 넣기, 소리, 창, 상태 저장, 죽었을 때, 빼기. try-rack.sh가 부른다. 이 PC(Windows)에서도 돈다
# try-rack.py <엔진> <시험용 플러그인이 든 폴더> <작업 폴더> [화면을 찍을 파일]
import json, math, os, signal, struct, subprocess, sys, time, urllib.request, wave
from pathlib import Path
exe, plugs, d = sys.argv[1], sys.argv[2], Path(sys.argv[3]); shot = sys.argv[4] if len(sys.argv) > 4 else None
d.mkdir(parents=True, exist_ok=True); port = int(os.environ.get("TRY_PORT", 8993)); log = d / "testfx.txt"; bad = 0
env = dict(os.environ, TONEKO_PORT=str(port), TONEKO_TESTFX=str(log))
def ok(what, good, more=""):
    global bad; bad += not good; print("ok  " if good else "FAIL", what, more, flush=True)
def ask(path, body=None):
    q = urllib.request.Request(f"http://127.0.0.1:{port}{path}", None if body is None else json.dumps(body).encode(), {"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(q, timeout=30))
def until(f, sec=15):
    end = time.time() + sec
    while time.time() < end:
        try:
            v = f()
            if v: return v
        except OSError: pass
        time.sleep(.1)
    return None
def notes(): return log.read_text().splitlines() if log.exists() else []
def last(k): return next((l for l in reversed(notes()) if l.startswith(k)), "")
def rack(): return ask("/api/state")["rack"]
def slot(k): return rack()["slots"].get(str(k), {})
def kill(pid): os.kill(pid, getattr(signal, "SIGKILL", signal.SIGTERM))
# 밖에서 죽인 순간에 플러그인이 소리를 처리하던 중이었으면 앱은 그 플러그인 탓으로 보고 멈춰 둔다(정해 둔 동작). 그러면 쓰는 사람처럼 다시 불러온다
def killed(pid):
    kill(pid); until(lambda: rack()["pid"] != pid and slot(11).get("state") in ("ok", "dead"))
    if slot(11).get("state") == "dead": print("     killed while it was at work: reload"); ask("/api/rack", {"op": "reload", "key": 11})
    return until(lambda: rack()["pid"] not in (0, pid) and slot(11).get("state") == "ok")
def alive(pid):
    if os.name == "nt": return str(pid) in subprocess.run(["tasklist", "/FI", f"PID eq {pid}", "/NH"], capture_output=True, text=True, errors="replace").stdout
    try: os.kill(pid, 0); return True
    except OSError: return False

r = 44100; a = bytearray()
for i in range(r * 60): v = int(6000 * math.sin(2 * math.pi * 220 * i / r)); a += struct.pack("<hh", v, v)
with wave.open(str(d / "song.wav"), "wb") as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(r); w.writeframes(bytes(a))
home = d / "home"; home.mkdir(exist_ok=True)
def begin(): return subprocess.Popen([exe, str(home)], env=env, stdin=subprocess.PIPE)
e = begin(); ok("engine", until(lambda: ask("/api/settings") is not None))
s = {"vstFolders": [plugs], "rack": [None] * 5, "rackOn": False}; ask("/api/settings", s); ask("/api/player", {"op": "volume", "value": 0})
ask("/api/rack", {"op": "scan"}); p = until(lambda: ask("/api/plugins")["items"] and not rack()["busy"] and ask("/api/plugins")["items"], 50) or []
ok("scan finds the plug-in", len(p) == 1 and p[0]["name"] == "Toneko Test" and p[0]["vendor"] == "senjou", p)
if not p: e.stdin.close(); sys.exit(1)
fx = dict(p[0], key=11, on=True); s.update(rack=[fx, None, None, None, None], rackOn=True); ask("/api/settings", s)
ok("plug-in loads", until(lambda: slot(11).get("state") == "ok"), slot(11)); ok("and has a window", slot(11).get("window") is True)
ask("/api/add", {"paths": [str(d / "song.wav")]}); song = until(lambda: ask("/api/state")["lists"][0]["ids"]); ok("song is in the list", song)

def play(op, **k): return ask("/api/player", dict(k, op=op))
play("open", id=song[0], pos=0, play=True)
going = until(lambda: ask("/api/player").get("pos", 0) > 1, 20); ok("song plays", going, ask("/api/player").get("error") or "")
n = int((last("blocks") or "x 0").split()[1]); time.sleep(2); m = int((last("blocks") or "x 0").split()[1])
ok("sound goes through the plug-in", m - n > 100, f"{m - n} blocks in 2 s"); print("     dropouts", ask("/api/dropouts"))
# 창. 플러그인이 스스로 배율과 크기를 바꾼다
if not os.environ.get("TRY_NOWINDOW"): # 창을 화면에 띄우지 않고 나머지만 볼 때
    ask("/api/rack", {"op": "edit", "key": 11}); ok("window opens", until(lambda: "attached" in notes())); ok("plug-in changed its size", until(lambda: last("size") == "size 320 x 200"), last("size"))
    ok("a turned knob reaches the sound", until(lambda: last("gain") == "gain 0.25"), last("gain")); time.sleep(1.5)
    if shot: subprocess.run(["screencapture", "-x", shot])
    f = home / "library" / "vst" / "11.state"; ok("its state is saved", until(f.exists)); b = f.read_bytes() if f.exists() else b""; ok("with the new value", b[12:20] == struct.pack("<d", .25))
# 랙 프로그램을 밖에서 죽인다: 다시 떠서 값을 되찾는다
ok("rack comes back after being killed", killed(rack()["pid"])); ok("with the saved value", os.environ.get("TRY_NOWINDOW") or last("state") == "state 0.25 0", last("state")); at = ask("/api/player")["pos"]; time.sleep(1); ok("the song went on", ask("/api/player")["pos"] > at)
# 죽었다 살아난 뒤에도 소리가 다시 플러그인을 지나는지. 1분에 세 번 죽으면 멈춰 두므로 한 번만 더 죽인다
def flowing(): # 새로 뜬 플러그인은 묶음을 처음부터 센다
    a = len([l for l in notes() if l.startswith("blocks")]); return until(lambda: len([l for l in notes() if l.startswith("blocks")]) > a + 1, 4)
back = [bool(flowing())]
for i in range(1):
    time.sleep(.3); killed(rack()["pid"]); back.append(bool(flowing()))
    if slot(11).get("state") != "ok": break
ok("sound goes through it again every time", all(back) and len(back) > 1, back)
# 소리를 처리하다 죽는 플러그인: 그것만 멈추고 노래와 나머지는 이어진다
(home / "library" / "vst" / "12.state").write_bytes(struct.pack("<IIi2di", 0x4B54564B, 3, 16, .5, 1, 0)); s["rack"][1] = dict(fx, key=12); ask("/api/settings", s)
ok("a crashing plug-in is stopped", until(lambda: slot(12).get("state") == "dead"), slot(12)); ok("and the other one runs again", until(lambda: slot(11).get("state") == "ok"), slot(11)); at = ask("/api/player")["pos"]; time.sleep(1); ok("the song still goes on", ask("/api/player")["pos"] > at)
s["rack"][1] = None; ask("/api/settings", s); pid = rack()["pid"]; print("     dropouts", ask("/api/dropouts"))
s["rackOn"] = False; ask("/api/settings", s); ok("turning the rack off ends its program", until(lambda: rack()["pid"] == 0 and not alive(pid)))
s["rackOn"] = True; ask("/api/settings", s); ok("and on again", until(lambda: slot(11).get("state") == "ok")); pid = rack()["pid"]
e.stdin.close(); ok("engine ends", until(lambda: e.poll() is not None)); ok("and the rack with it", until(lambda: not alive(pid)))
print("ALL OK" if not bad else f"{bad} FAILED"); sys.exit(bad != 0)
