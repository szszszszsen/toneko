// 키보드의 미디어 키와 Windows의 재생 컨트롤(음량 창에 뜨는 곡 이름과 단추). build.ps1이 output.cs와 함께 output.dll로 만들고 app.py가 쓴다.
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Media;

namespace TonekoNative {
[ComImport, Guid("DDB0472D-C911-4A1F-86D9-DC3D71A95F5A"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
interface IControlsOf { [return: MarshalAs(UnmanagedType.IInspectable)] object GetForWindow(IntPtr window, ref Guid iid); }

public class Controls {
    readonly SystemMediaTransportControls c; readonly Action<string> press;
    public Controls(long window, Action<string> press) {
        this.press = press;
        Guid iid = new Guid("99FA3FF4-1742-42A6-902E-087D41F965EC");
        c = (SystemMediaTransportControls)((IControlsOf)WindowsRuntimeMarshal.GetActivationFactory(typeof(SystemMediaTransportControls))).GetForWindow(new IntPtr(window), ref iid);
        c.IsPlayEnabled = c.IsPauseEnabled = c.IsStopEnabled = c.IsNextEnabled = c.IsPreviousEnabled = true;
        c.ButtonPressed += Pressed;
    }
    void Pressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs e) { press(e.Button.ToString()); }
    public void State(bool playing, bool stopped) { c.PlaybackStatus = playing ? MediaPlaybackStatus.Playing : stopped ? MediaPlaybackStatus.Stopped : MediaPlaybackStatus.Paused; }
    public void Title(string title, string artist) {
        SystemMediaTransportControlsDisplayUpdater d = c.DisplayUpdater;
        d.Type = MediaPlaybackType.Music; d.MusicProperties.Title = title; d.MusicProperties.Artist = artist; d.Update();
    }
}
}
