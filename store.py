"""분석 결과를 압축해 저장하고 되돌린다. 값은 하나도 달라지지 않는다.

<이름>.z 하나가 분석 결과 하나. 1.6까지는 같은 내용을 압축하지 않은 파일(OLD)로 두었고, 있으면 그대로 읽는다.
"""
import os
import time
import zlib

import numpy as np

BINS = 160  # 스펙트로그램 한 프레임의 칸 수 (analyze.SPEC_BINS)
OLD = dict(spec="spec.bin", data="data.json", levels="levels.bin")


def pack(name, raw):
    a = np.frombuffer(raw, np.uint8)
    if name == "spec":  # 칸마다 바로 앞 프레임과의 차이만 적는다
        a = np.diff(a.reshape(-1, BINS).T, axis=1, prepend=np.zeros((BINS, 1), np.uint8))
    elif name == "levels":  # float32의 같은 자리 바이트끼리 모은다
        a = a.reshape(-1, 4).T
    return zlib.compress(a.tobytes(), 6)


def unpack(name, body):
    raw = zlib.decompress(body)
    if name == "spec":
        return np.cumsum(np.frombuffer(raw, np.uint8).reshape(BINS, -1), axis=1, dtype=np.uint8).T.tobytes()
    if name == "levels":
        return np.frombuffer(raw, np.uint8).reshape(4, -1).T.tobytes()
    return raw


def has(d, name):
    return (d / (name + ".z")).exists() or (d / OLD[name]).exists()


def read(d, name):
    """압축을 푼 내용. 없으면 FileNotFoundError, 깨졌으면 그 파일을 지우고 ValueError"""
    f = d / (name + ".z")
    for last in (False, True):  # 두 파일을 보는 사이에 옛 파일이 압축되었을 수 있다
        try:
            body = f.read_bytes()
        except FileNotFoundError:
            try:
                return (d / OLD[name]).read_bytes()
            except FileNotFoundError:
                if last:
                    raise
                continue
        try:
            return unpack(name, body)
        except (zlib.error, ValueError):
            f.unlink(missing_ok=True)  # 다음에 다시 만든다
            raise ValueError(f"Damaged file: {f}") from None


def head(d, size):
    """분석 데이터의 앞부분만"""
    try:
        with open(d / "data.z", "rb") as h:
            return zlib.decompressobj().decompress(h.read(1024), size)
    except FileNotFoundError:
        with open(d / OLD["data"], "rb") as h:
            return h.read(size)


def place(tmp, f):
    for wait in (0.05,) * 40 + (None,):  # 화면이 이전 결과를 읽는 중이면 잠깐 기다린다
        try:
            return tmp.replace(f)
        except PermissionError:
            if wait is None:
                raise
            time.sleep(wait)


def write(d, name, raw):
    tmp = d / (name + ".tmp")
    tmp.write_bytes(pack(name, raw))
    place(tmp, d / (name + ".z"))
    try:
        (d / OLD[name]).unlink(missing_ok=True)
    except OSError:  # 읽는 중. 새 파일을 먼저 보므로 남아 있어도 된다
        pass


def convert(d, name, guard):
    """옛 파일 하나를 압축한다. 되돌려 같은지 확인한 뒤에만 옛 파일을 지운다. guard: 바꿔치기하는 동안 잡을 락"""
    old, f = d / OLD[name], d / (name + ".z")
    try:
        was = old.stat()
        if not f.exists():
            raw = old.read_bytes()
            body = pack(name, raw)
            if unpack(name, body) != raw:
                return
            tmp = d / (name + ".part")
            tmp.write_bytes(body)
            os.utime(tmp, ns=(was.st_atime_ns, was.st_mtime_ns))  # 언제 들은 곡인지 남긴다
            with guard:
                if f.exists() or old.stat().st_mtime_ns != was.st_mtime_ns:  # 그 사이 새로 분석했다
                    return tmp.unlink()
                tmp.replace(f)
        old.unlink()
    except (OSError, ValueError):  # 없거나, 읽는 중이거나, 반만 쓰인 파일. 다음에 켤 때 다시 본다
        pass
