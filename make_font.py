"""Muse 테마의 각진 글꼴을 만든다. 0~4 x 0~6 칸에 꺾은선으로 직접 그린 글자. python make_font.py <저장 폴더>"""
import sys, math, struct
G = {
"0": "1,0 3,0 4,1 4,5 3,6 1,6 0,5 0,1 1,0", "1": "1,5 2,6 2,0", "2": "0,5 1,6 3,6 4,5 4,4 0,0 4,0", "3": "0,6 4,6 2,3.5 3,3.5 4,2.5 4,1 3,0 1,0 0,1",
"4": "3,0 3,6 0,2 4,2", "5": "4,6 0,6 0,3.5 3,3.5 4,2.5 4,1 3,0 0,0", "6": "3,6 0,3 0,1 1,0 3,0 4,1 4,2.4 3,3.4 0.4,3.4", "7": "0,6 4,6 1.5,0",
"8": "1,3.3 0,4.3 0,5 1,6 3,6 4,5 4,4.3 3,3.3 1,3.3 0,2.3 0,1 1,0 3,0 4,1 4,2.3 3,3.3", "9": "1,0 4,3 4,5 3,6 1,6 0,5 0,3.6 1,2.6 3.6,2.6",
"A": "0,0 0,4 2,6 4,4 4,0|0,2 4,2", "B": "0,0 0,6 3,6 4,5 4,4.2 3,3.2 0,3.2|3,3.2 4,2.2 4,1 3,0 0,0", "C": "4,6 1.5,6 0,4.5 0,1.5 1.5,0 4,0", "D": "0,0 0,6 2.5,6 4,4.5 4,1.5 2.5,0 0,0",
"E": "4,6 0,6 0,0 4,0|0,3 3,3", "F": "4,6 0,6 0,0|0,3 3,3", "G": "4,6 1.5,6 0,4.5 0,1.5 1.5,0 4,0 4,3 2.2,3", "H": "0,0 0,6|4,0 4,6|0,3 4,3", "I": "0,0 0,6", "J": "3,6 3,1 2,0 0,0",
"K": "0,0 0,6|4,6 1,3 4,0|0,3 1,3", "L": "0,6 0,0 3.6,0", "M": "0,0 0,6 2.3,3.4 4.6,6 4.6,0", "N": "0,0 0,6 4,0 4,6", "O": "1.5,0 3,0 4.5,1.5 4.5,4.5 3,6 1.5,6 0,4.5 0,1.5 1.5,0", "P": "0,0 0,6 3,6 4,5 4,3.6 3,2.6 0,2.6",
"Q": "1.5,0 3,0 4.5,1.5 4.5,4.5 3,6 1.5,6 0,4.5 0,1.5 1.5,0|2.8,1.7 4.6,-0.1", "R": "0,0 0,6 3,6 4,5 4,3.8 3,2.8 0,2.8|1.4,2.8 4,0", "S": "4,6 1,6 0,5 0,4.2 1,3.2 3,3.2 4,2.2 4,1 3,0 0,0", "T": "0,6 4,6|2,6 2,0",
"U": "0,6 0,1.2 1.2,0 2.8,0 4,1.2 4,6", "V": "0,6 2,0 4,6", "W": "0,6 1.3,0 2.6,4 3.9,0 5.2,6", "X": "0,0 4,6|0,6 4,0", "Y": "0,6 2,3 4,6|2,3 2,0", "Z": "0,6 4,6 0,0 4,0",
"a": "0,4 2.4,4 3.4,3 3.4,0 1,0 0,1 0,1.4 0.9,2.3 3.4,2.3", "b": "0,6 0,0 2.4,0 3.4,1 3.4,3 2.4,4 0,4", "c": "3.2,4 1,4 0,3 0,1 1,0 3.2,0", "d": "3.4,6 3.4,0 1,0 0,1 0,3 1,4 3.4,4", "e": "0,2 3.4,2 3.4,3 2.4,4 1,4 0,3 0,1 1,0 3.2,0",
"f": "2.6,6 1.8,6 0.8,5 0.8,0|0,4 2.4,4", "g": "3.4,0 1,0 0,1 0,3 1,4 3.4,4 3.4,-1 2.4,-2 0.2,-2", "h": "0,6 0,0|0,4 2.4,4 3.4,3 3.4,0", "i": "0,4 0,0|0,5.6 0,5.8", "j": "1,4 1,-1 0,-2|1,5.6 1,5.8", "k": "0,6 0,0|3.2,4 1,2 3.2,0|0,2 1,2",
"l": "0,6 0,0", "m": "0,0 0,4 4,4 5,3 5,0|2.5,4 2.5,0", "n": "0,0 0,4 2.4,4 3.4,3 3.4,0", "o": "1,0 2.4,0 3.4,1 3.4,3 2.4,4 1,4 0,3 0,1 1,0", "p": "0,-2 0,4 2.4,4 3.4,3 3.4,1 2.4,0 0,0", "q": "3.4,-2 3.4,4 1,4 0,3 0,1 1,0 3.4,0",
"r": "0,0 0,4|0,2.6 1.4,4 2.4,4", "s": "3.2,4 0.8,4 0,3.2 0.8,2.2 2.4,2.2 3.2,1.2 2.4,0 0,0", "t": "0.8,5.6 0.8,1 1.8,0 2.6,0|0,4 2.4,4", "u": "0,4 0,1 1,0 3.4,0|3.4,4 3.4,0", "v": "0,4 1.7,0 3.4,4", "w": "0,4 1.2,0 2.4,3 3.6,0 4.8,4",
"x": "0,0 3.2,4|0,4 3.2,0", "y": "0,4 1.7,0|3.4,4 1.7,0 0.7,-2", "z": "0,4 3.2,4 0,0 3.2,0",
".": "0,0 0,0.2", ",": "0.4,0.2 0,-1", ":": "0,1 0,1.2|0,3.8 0,4", "/": "0,-0.4 2.8,6.4", "%": "4.4,6 0,0|0,4.4 1,5.4|1,5.4 0.5,6 0,5.4 0.5,4.6 1,5.4|3.4,0.6 3.9,0 4.4,0.6 3.9,1.4 3.4,0.6", "#": "1,0 1.8,6|2.8,0 3.6,6|0,2 4.2,2|0.4,4 4.6,4",
"-": "0,3 2,3", "\u2013": "0,3 3,3", "\u2014": "0,3 4,3", "\u2212": "0,3 3,3", "+": "0,3 3.2,3|1.6,1.4 1.6,4.6", "\u00b7": "0,2.9 0,3.1", "(": "1.4,6.6 0,5 0,1 1.4,-0.6", ")": "0,6.6 1.4,5 1.4,1 0,-0.6", "\u221e": "1.2,1.8 0,3 1.2,4.2 4,1.8 5.2,3 4,4.2 1.2,1.8", "\u00d7": "0,1.4 3,4.6|0,4.6 3,1.4", " ": "",
}
U, SIDE = 112, 76
def contours(path, w):
    out, h = [], w / 2
    for part in filter(None, path.split("|")):
        p = [tuple(float(v) * U for v in q.split(",")) for q in part.split()]
        shut = p[0] == p[-1]
        for i, ((ax, ay), (bx, by)) in enumerate(zip(p, p[1:])):
            n = math.hypot(bx - ax, by - ay); dx, dy = (bx - ax) / n * h, (by - ay) / n * h
            a = 0 if i or shut else 1; z = 0 if i < len(p) - 2 or shut else 1  # 끝은 반 굵기만큼 늘인다
            ax, ay, bx, by = ax - dx * a, ay - dy * a, bx + dx * z, by + dy * z
            out.append([(ax - dy, ay + dx), (bx - dy, by + dx), (bx + dy, by - dx), (ax + dy, ay - dx)])
        for x, y in (p if shut else p[1:-1]): out.append([(x + h * math.sin(k * math.pi / 4 + math.pi / 8), y + h * math.cos(k * math.pi / 4 + math.pi / 8)) for k in range(8)])
    return [[(round(x) + SIDE, round(y)) for x, y in c] for c in out]
def build(name, w, bold):
    chars = sorted(G, key=ord); glyf, loca, hmtx, boxes, most = b"", [0], [], [], [0, 0]
    items = [("", contours("0,0 0,6 4,6 4,0 0,0", w), 4 * U + 2 * SIDE)]
    for c in chars:
        xs = [float(q.split(",")[0]) for part in G[c].split("|") for q in part.split()] or [2.0]
        items.append((c, contours(G[c], w), 4 * U + 2 * SIDE if c.isdigit() else round((max(xs) if c != " " else 1.3) * U) + 2 * SIDE))
    for c, cs, adv in items:
        pts = [p for q in cs for p in q]
        if pts:
            X, Y = [p[0] for p in pts], [p[1] for p in pts]; box = (min(X), min(Y), max(X), max(Y)); boxes.append(box); most = [max(most[0], len(pts)), max(most[1], len(cs))]
            d = struct.pack(">h4h", len(cs), *box); n = -1
            for q in cs: n += len(q); d += struct.pack(">H", n)
            d += struct.pack(">H", 0) + b"\x01" * len(pts)
            for v in (X, Y): d += b"".join(struct.pack(">h", b - a) for a, b in zip([0] + v, v))
            glyf += d + b"\0" * (-len(d) % 4)
        hmtx.append((adv, box[0] if pts else 0)); loca.append(len(glyf))
    n = len(items); x0, y0, x1, y1 = min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes); wide = max(a for a, _ in hmtx); s = len(chars) + 1
    seg = [(ord(c), ord(c), (i + 1 - ord(c)) % 65536) for i, c in enumerate(chars)] + [(65535, 65535, 1)]; e = int(math.log2(s)); r = 2 * 2 ** e
    cm = struct.pack(">HHHHHHH", 4, 16 + 8 * s, 0, 2 * s, r, e, 2 * s - r) + b"".join(struct.pack(">H", b) for _, b, _ in seg) + b"\0\0" + b"".join(struct.pack(">H", a) for a, _, _ in seg) + b"".join(struct.pack(">H", d) for *_, d in seg) + b"\0\0" * s
    style = "Bold" if bold else "Regular"; names = [(1, "Toneko Angle"), (2, style), (3, f"Toneko Angle {style} 1"), (4, f"Toneko Angle {style}"), (5, "Version 1.0"), (6, f"TonekoAngle-{style}")]
    data, recs = b"", b""
    for i, v in names: v = v.encode("utf-16-be"); recs += struct.pack(">6H", 3, 1, 0x409, i, len(v), len(data)); data += v
    T = {"head": struct.pack(">IIIIHHqqhhhhHHhhh", 0x10000, 0x10000, 0, 0x5F0F3CF5, 3, 1000, 0, 0, x0, y0, x1, y1, bold, 8, 2, 1, 0),
         "hhea": struct.pack(">IhhhHhhhhhhhhhhhH", 0x10000, 900, -260, 0, wide, 0, 0, x1, 1, 0, 0, 0, 0, 0, 0, 0, n), "maxp": struct.pack(">I14H", 0x10000, n, *most, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0),
         "OS/2": struct.pack(">HhHHH10hh10sIIII4sHHHhhhHHIIhhHHH", 4, 550, 700 if bold else 400, 5, 0, 650, 600, 0, 75, 650, 600, 0, 350, 50, 300, 0, bytes(10), 1, 0, 0, 0, b"TNKO", 0x20 if bold else 0x40, 32, 0x2212, 900, -260, 0, 900, 260, 1, 0, 4 * U, 6 * U, 0, 32, 1),
         "hmtx": b"".join(struct.pack(">Hh", *v) for v in hmtx), "cmap": struct.pack(">HHHHI", 0, 1, 3, 1, 12) + cm, "loca": b"".join(struct.pack(">I", v) for v in loca), "glyf": glyf,
         "name": struct.pack(">HHH", 0, len(names), 6 + len(recs)) + recs + data, "post": struct.pack(">IIhhIIIII", 0x30000, 0, -100, 50, 0, 0, 0, 0, 0)}
    total = lambda b: sum(struct.unpack(f">{(len(b) + 3) // 4}I", b + b"\0" * (-len(b) % 4))) % 2 ** 32
    k = int(math.log2(len(T))); out = struct.pack(">IHHHH", 0x10000, len(T), 16 * 2 ** k, k, 16 * (len(T) - 2 ** k)); at = 12 + 16 * len(T); body = b""
    for t in sorted(T): out += struct.pack(">4sIII", t.encode(), total(T[t]), at + len(body), len(T[t])); body += T[t] + b"\0" * (-len(T[t]) % 4)
    f = bytearray(out + body); at = f.index(struct.pack(">I", 0x5F0F3CF5)) - 4; f[at:at + 4] = struct.pack(">I", (0xB1B0AFBA - total(bytes(f))) % 2 ** 32)
    open(f"{sys.argv[1]}/{name}", "wb").write(f); print(name, len(f), "glyphs", n)
build("Angle-Regular.ttf", 72, 0); build("Angle-Bold.ttf", 104, 1)