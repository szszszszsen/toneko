#if !MAC   // 맥은 가려졌는지를 창에 바로 물을 수 있다 (mac\ui\window.cs)
using System; using System.Drawing; using System.Runtime.InteropServices; using System.Windows.Forms;

// 창이 다른 창들에 완전히 가려졌는지. 비치는 창일 수 있으면 가리지 않는 것으로 본다
partial class Full {
    [StructLayout(LayoutKind.Sequential)] struct Box4 { public int l, t, r, b; }
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int how); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint how); [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out Box4 r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out Box4 r, int size); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int v, int size);
    static bool Solid(IntPtr h, out Rectangle r) {
        r = Rectangle.Empty; if (!IsWindowVisible(h) || IsIconic(h)) return false; int ex = GetWindowLong(h, -20), v; Box4 b;
        if ((ex & (0x20 | 0x200000)) != 0) return false;   // 클릭이 통과하는 창, 스스로 합성하는(비칠 수 있는) 창
        if ((ex & 0x80000) != 0) { uint key, how; byte alpha; if (!GetLayeredWindowAttributes(h, out key, out alpha, out how) || (how & 1) != 0 || (how & 2) != 0 && alpha < 255) return false; }
        if (DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0) return false;   // 다른 가상 데스크톱에 있거나 숨은 앱
        if (GetWindowRgnBox(h, out b) != 0) return false; if (DwmGetWindowAttribute(h, 9, out b, 16) != 0) return false; r = Rectangle.FromLTRB(b.l, b.t, b.r, b.b); return r.Width > 0 && r.Height > 0;
    }
    double lookAt; bool hidden; bool Hidden_(double t) { if (!hidden && t < lookAt) return false; lookAt = t + 200; return hidden = Covered(); }   // 보이는 동안에는 0.2초마다, 가려진 동안에는 매번 본다
    bool Covered() {
        Box4 b; if (DwmGetWindowAttribute(Handle, 9, out b, 16) != 0) return false; var me = Rectangle.Intersect(Rectangle.FromLTRB(b.l, b.t, b.r, b.b), SystemInformation.VirtualScreen); if (me.Width <= 0 || me.Height <= 0) return false;
        Region left = null; try {
            int n = 0; for (var h = GetWindow(Handle, 3); h != IntPtr.Zero && n < 500; h = GetWindow(h, 3), n++) {
                Rectangle r; if (!Solid(h, out r) || !r.IntersectsWith(me)) continue; if (r.Contains(me)) return true;
                if (left == null) left = new Region(me); left.Exclude(r);
            }
            return left != null && left.GetRegionScans(one).Length == 0;
        } finally { if (left != null) left.Dispose(); }
    }
    static readonly System.Drawing.Drawing2D.Matrix one = new System.Drawing.Drawing2D.Matrix();
}
#endif
