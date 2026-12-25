"""Toneko 프로그램 진입점. 자체 창을 띄우고 내부 서버는 이 PC 안에서만 쓴다.

파일이나 폴더를 인자로 주면(연결 프로그램, exe 위로 끌어다 놓기) 목록에 추가하고 재생한다.
"""
import json
import os
import sys
import threading
import time
import traceback
import urllib.request
from http.client import HTTPException
from pathlib import Path

HOME = Path(sys.executable).parent if getattr(sys, "frozen", False) else Path(__file__).resolve().parent
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")  # 여기서는 짧은 계산만 하므로 계산용 스레드를 여러 개 띄우지 않는다
# 출력 장치 이름을 읽으려면 브라우저 엔진이 마이크 권한을 요구한다. 권한 창 없이 이름만 읽게 하며, 마이크를 켜는 코드는 없다
FLAGS = "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"
os.environ[FLAGS] = (os.environ.get(FLAGS, "") + " --use-fake-ui-for-media-stream").strip()


def post(url, **body):
    req = urllib.request.Request(url, json.dumps(body).encode(), {"Content-Type": "application/json"}, method="POST")
    urllib.request.urlopen(req, timeout=5).close()


def open_server(server, args):
    """내부 서버를 연다. 이미 실행 중이면 그 창에 곡을 넘기고 앞으로 가져온 뒤 None.
    방금 끈 Toneko가 아직 마무리 중이면 끝날 때까지 기다렸다가 새로 연다."""
    until = time.monotonic() + 30
    while True:
        try:
            return server.make_server()
        except OSError as e:
            if getattr(e, "winerror", None) not in (10013, 10048):  # 포트가 쓰이고 있는 것이 아닌 다른 문제
                raise
        try:
            if args:
                post(server.URL + "api/add", paths=args, play=True)
            post(server.URL + "api/focus")
            return None
        except (OSError, HTTPException):  # 끝나는 중이라 거절했거나 연결이 끊겼다
            if time.monotonic() > until:
                import ctypes
                ctypes.windll.user32.MessageBoxW(None, "The previous Toneko is still closing. Please try again in a moment.", "Toneko", 0x40)
                return None
            time.sleep(0.2)


def main():
    import server

    args = [str(Path(a).resolve()) for a in sys.argv[1:] if Path(a).exists()]
    httpd = open_server(server, args)
    if not httpd:
        return

    if sys.stdout is None:  # 콘솔 없는 exe에서는 출력을 로그 파일로 남긴다
        sys.stdout = sys.stderr = open(HOME / "log.txt", "w", encoding="utf-8", buffering=1)

    import webview
    from webview.dom import _dnd_state

    import splash

    threading.Thread(target=httpd.serve_forever, daemon=True).start()
    window = webview.create_window("Toneko", server.URL, width=1440, height=850, min_size=(800, 480),
                                   on_top=bool(server.settings.get("onTop")),
                                   background_color=splash.colors(server.settings.get("theme"))[0])

    def cover():  # 화면이 다 그려졌다는 소식(on_ready)이 오면 걷는다. 소식이 없어도 20초 뒤에는 걷는다
        hide = splash.show(window.native, server.settings.get("theme"))
        server.on_ready = hide
        late = threading.Timer(20, hide)
        late.daemon = True
        late.start()

    window.events.before_show += cover

    def focus():
        window.restore()
        window.on_top = True
        window.on_top = bool(server.settings.get("onTop"))

    def set_icon():
        # 기본값은 32px 하나를 줄여 써서 제목 표시줄에서 뭉개진다. 크기별 그림이 든 파일을 직접 준다
        from System import Func, Type
        from System.Drawing import Icon

        def apply():
            window.native.Icon = Icon(str(Path(__file__).resolve().parent / "icon.ico"))

        window.native.Invoke(Func[Type](apply))

    window.events.shown += set_icon

    def media_keys():
        """미디어 키와 Windows의 재생 컨트롤. 다음 곡이 무엇인지는 화면이 알아서, 누른 것을 화면에 전한다"""
        import engine
        from System import Action, String
        player, shown = server.player, []

        def press(name):
            playing = player.view().get("playing")
            what = {"Play": None if playing else "toggle", "Pause": "toggle" if playing else None, "Stop": "stop", "Next": "next", "Previous": "prev"}.get(name)
            if what:
                player.media(what)

        try:
            controls = engine.native().Controls(window.native.Handle.ToInt64(), Action[String](press))
        except Exception:  # 이 기능이 없는 Windows. 재생에는 문제가 없다
            traceback.print_exc()
            return

        def changed():
            v = player.view()
            if v["key"]:
                controls.State(v["playing"], v["ended"])
                if shown != [v["id"]]:
                    shown[:] = [v["id"]]
                    s = server.entries.get(v["id"], {})
                    controls.Title(s.get("title") or "Toneko", s.get("artist") or "")

        player.on_change = changed

    window.events.shown += media_keys

    def closing():
        server.closing = True  # 이제부터 새로 켠 Toneko의 부탁을 거절해, 이쪽이 끝나기를 기다리게 한다

    window.events.closing += closing
    window.events.closed += closing

    def choose(kind):
        D = webview.FileDialog
        if kind == "folder":
            return list(window.create_file_dialog(D.FOLDER) or [])
        if kind == "playlist":
            return list(window.create_file_dialog(D.OPEN, file_types=("Playlist (*.m3u8;*.m3u)",)) or [])
        kinds = ";".join("*" + e for e in sorted(server.AUDIO | server.LISTS | {".mp4"}))
        return list(window.create_file_dialog(D.OPEN, allow_multiple=True, file_types=(f"Music ({kinds})", "All files (*.*)")) or [])

    def save_as(name):
        r = window.create_file_dialog(webview.FileDialog.SAVE, save_filename=name, file_types=("Playlist (*.m3u8)",))
        return r if isinstance(r, str) or not r else r[0]

    def apply_settings(settings):
        if window.on_top != bool(settings.get("onTop")):
            window.on_top = bool(settings.get("onTop"))

    # 화면이 놓인 파일 객체를 넘기면 창이 실제 경로를 _dnd_state에 쌓는다 (웹 화면만으로는 경로를 알 수 없음)
    _dnd_state["num_listeners"] = 1

    def dropped(count):
        for _ in range(40):
            if len(_dnd_state["paths"]) >= count:
                break
            time.sleep(0.05)
        paths = [p for _, p in _dnd_state["paths"]]
        _dnd_state["paths"].clear()
        return paths

    def drag_out(paths):
        """끌던 곡을 Windows의 파일 끌기로 넘긴다. 복사만 허용해 원본이 옮겨지거나 지워지지 않게 한다."""
        import ctypes
        from System import Func, Object
        from System.Collections.Specialized import StringCollection
        from System.Windows.Forms import DataObject, DragDropEffects

        done = []

        def run():
            key = ctypes.windll.user32.GetAsyncKeyState
            if not (key(1) | key(2)) & 0x8000:  # 그 사이 단추를 놓았으면 그 자리에 바로 떨어지므로 시작하지 않는다
                return
            files = StringCollection()
            for p in paths:
                files.Add(p)
            data = DataObject()
            data.SetFileDropList(files)
            done.append(window.native.DoDragDrop(data, DragDropEffects.Copy) == DragDropEffects.Copy)

        window.native.Invoke(Func[Object](run))
        return bool(done and done[0])

    server.on_drag = drag_out
    server.on_focus, server.on_fullscreen = focus, window.toggle_fullscreen
    server.on_open, server.on_drop, server.on_save = choose, dropped, save_as
    server.on_settings, server.on_quit, server.on_title = apply_settings, window.destroy, window.set_title
    if args:
        def add_args():
            paths, args[:] = args[:], []
            if paths:
                post(server.URL + "api/add", paths=paths, play=True)

        window.events.loaded += add_args
    webview.start(private_mode=False, storage_path=str(HOME / "cache" / "webview"))
    server.player.shut()
    os._exit(0)  # 분석 중에 창을 닫아도 프로세스가 남지 않게 한다


if __name__ == "__main__":
    if sys.argv[1:] == ["--worker"]:  # 분석을 맡은 프로세스 (worker.py)
        import worker
        worker.run()
    try:
        main()
    except Exception:
        with open(HOME / "log.txt", "a", encoding="utf-8") as log:
            traceback.print_exc(file=log)
        raise
