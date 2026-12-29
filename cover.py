"""곡 커버. 처음 트는 곡도 바로 보이게, 분석 프로세스를 기다리지 않고 재생하는 쪽에서 만든다."""
from fractions import Fraction
from pathlib import Path

import av
import numpy as np

from engine import load

COVER = 640  # 커버 그림의 한 변


def make(path, art, to):
    """곡 안에 든 그림(없으면 같은 폴더의 그림 art)을 가운데 정사각형 jpg로 줄여 to에 쓴다. 그림이 없으면 빈 파일"""
    image, data = None, b""
    for p in filter(None, (path, art)):
        try:
            with load(p) as c:
                image = next(c.decode(c.streams.video[0])).to_ndarray(format="rgb24") if c.streams.video else None
        except (av.FFmpegError, OSError, StopIteration):  # 그림이 깨졌다
            image = None
        if image is not None:
            break
    if image is not None:
        h, w = image.shape[:2]
        n = min(h, w)
        y, x = (h - n) // 2, (w - n) // 2
        size = min(n, COVER) // 2 * 2
        f = av.VideoFrame.from_ndarray(np.ascontiguousarray(image[y:y + n, x:x + n]), format="rgb24")
        f = f.reformat(size, size, "yuvj444p", interpolation="AREA", dst_colorspace="ITU601")
        enc = av.CodecContext.create("mjpeg", "w")
        enc.width = enc.height = size
        enc.pix_fmt, enc.time_base = "yuvj444p", Fraction(1, 25)
        enc.options = dict(qmin="3", qmax="3")
        data = b"".join(bytes(p) for p in enc.encode(f) + enc.encode(None))
    tmp = Path(to).with_suffix(".cover")
    tmp.write_bytes(data)
    tmp.replace(to)
