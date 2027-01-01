# soak-songs.py <폴더>: 커버가 든 2분 30초 곡 여덟 개를 만든다. 커버는 곡마다 다르고 1200 x 1200이다. 바꿀 수 있는 그림 도구가 없으면(맥이 아니면) 폴더의 cover.jpg를 쓴다
import math, os, struct, subprocess, sys, zlib
to = sys.argv[1]; r = 44100
def cover(n):
    f = f"{to}/cover{n}"; w = 1200
    if sys.platform == "darwin":
        rows = b"".join(b"\0" + bytes(c for x in range(w) for c in ((x * (n + 1) // 5 + y // 7) & 255, (y * (n + 2) // 6) & 255, ((x ^ y) + n * 31) & 255)) for y in range(w))
        part = lambda k, b: struct.pack(">I", len(b)) + k + b + struct.pack(">I", zlib.crc32(k + b)); open(f + ".png", "wb").write(b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", w, w, 8, 2, 0, 0, 0)) + part(b"IDAT", zlib.compress(rows, 1)) + part(b"IEND", b""))
        subprocess.run(["sips", "-s", "format", "jpeg", f + ".png", "--out", f + ".jpg"], check=True, capture_output=True); b = open(f + ".jpg", "rb").read(); os.remove(f + ".png"); os.remove(f + ".jpg"); return b
    return open(f"{to}/cover.jpg", "rb").read()
def tag(title, pic):   # ID3v2.3
    frame = lambda k, b: k + struct.pack(">IH", len(b), 0) + b; b = frame(b"TIT2", b"\0" + title.encode()) + frame(b"TPE1", b"\0Toneko") + frame(b"APIC", b"\0image/jpeg\0\x03\0" + pic); n = len(b)
    return b"ID3\x03\0\0" + bytes([n >> 21 & 127, n >> 14 & 127, n >> 7 & 127, n & 127]) + b
for n in range(8):
    bpm = 100 + n * 10; beats = 8; m = round(r * 60 / bpm * beats); bar = bytearray()
    for i in range(m):
        t = i / r; b = (t * bpm / 60) % 1; k = 0.45 * math.exp(-b * 18) * math.sin(2 * math.pi * 55 * t)
        bar += struct.pack("<hh", *[int((k + 0.1 * math.sin(2 * math.pi * f * t)) * 24000) for f in (200 + n * 23, 311 + n * 17)])
    z = r * 150 * 4; data = (bytes(bar) * (z // len(bar) + 1))[:z]; id3 = tag(f"Long Test {n + 1}", cover(n)); id3 += b"\0" * (len(id3) & 1)
    body = b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 2, r, r * 4, 4, 16) + b"data" + struct.pack("<I", z) + data + b"id3 " + struct.pack("<I", len(id3)) + id3
    open(f"{to}/{n + 1:02} Long Test.wav", "wb").write(b"RIFF" + struct.pack("<I", len(body)) + body)
