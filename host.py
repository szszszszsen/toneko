"""소리와 분석을 맡는 엔진. 창은 Toneko.exe(ui\\*.cs)가 띄우고, 이쪽은 창 없이 그 뒤에서 돈다.

host.py <프로그램 폴더>    목록, 설정, 분석 결과를 그 폴더에 둔다
host.py --worker          분석 프로세스 (worker.py)
표준 입력이 닫히면(창이 닫히거나 꺼지면) 끝난다.
"""
import os
import sys
import threading
import traceback
from pathlib import Path

if not getattr(sys, "frozen", False):
    sys.path.insert(0, str(Path(__file__).resolve().parent))
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")  # 여기서는 짧은 계산만 하므로 계산용 스레드를 여러 개 띄우지 않는다


def main():
    home = Path(sys.argv[1])
    sys.stdout = sys.stderr = open(home / "log.txt", "w", encoding="utf-8", buffering=1)
    import server
    server.HOME, server.LIB = home, home / "library"
    httpd = server.make_server()
    threading.Thread(target=httpd.serve_forever, daemon=True).start()
    try:
        while os.read(0, 1024):
            pass
    except OSError:
        pass
    server.closing = True
    server.player.shut()
    os._exit(0)  # 분석 중에 창을 닫아도 프로세스가 남지 않게 한다


if __name__ == "__main__":
    if sys.argv[1:] == ["--worker"]:
        import worker
        worker.run()
    try:
        main()
    except Exception:
        traceback.print_exc()
        os._exit(1)
