// 새 버전 알림. GitHub에 올라온 마지막 릴리즈의 번호만 물어보고, 지금 것보다 새것이면 화면 구석에 알린다. 받거나 설치하지는 않는다
using System; using System.Net; using System.Threading.Tasks; using System.Diagnostics; using System.IO; using System.Text; using System.Text.RegularExpressions; using System.Windows.Forms;
partial class Full {
    const string PAGE = "https://github.com/szszszszsen/toneko/releases/latest"; const double EVERY = 6;   // 몇 시간마다 물어볼지
    static string LastRelease() {   // 못 물어봤으면 null
        try {
            var r = (HttpWebRequest)WebRequest.Create(Environment.GetEnvironmentVariable("TONEKO_RELEASE") ?? "https://api.github.com/repos/szszszszsen/toneko/releases/latest"); r.UserAgent = "Toneko"; r.Timeout = r.ReadWriteTimeout = 15000; r.KeepAlive = false;
            using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) { var j = J.Parse(s.ReadToEnd()) as J; var m = Regex.Match(j == null ? "" : j.S("tag_name"), @"^v?(\d{1,4}\.\d{1,4}(\.\d{1,4})?)$"); return m.Success ? m.Groups[1].Value : null; }
        } catch (Exception) { return null; }
    }
    static Version Num(string v) { return new Version(v.Split('.').Length < 3 ? v + ".0" : v); }
    // 받을 수 있는 새 버전. 없거나 알림을 껐으면 null
    string Newer { get { string v = Recall("newest"); try { return v != null && set.B("updates", true) && Num(v) > Num(VERSION) ? v : null; } catch (Exception) { return null; } } }
    async Task News() {
        await Task.Delay(8000);   // 켜는 일이 다 끝난 뒤에
        while (!closing) {
            if (set.B("updates", true)) {
                double now = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalHours, was; if (!double.TryParse(Recall("checked"), System.Globalization.NumberStyles.Float, inv, out was) || now - was >= EVERY || was > now) { string v = await Task.Run(() => LastRelease()); if (closing) return; if (v != null) { Remember("newest", v); Remember("checked", now.ToString("0.00", inv)); } }
                string n = Newer; if (n != null && Recall("told") != n) { offer = n; Wake(); }
            }
            await Task.Delay(600000);
        }
    }
    void OpenPage() { try { Process.Start(PAGE); } catch (Exception) { Toast("Couldn't open the browser."); } }
    // 오른쪽 아래에 뜨는 알림 판. 고를 때까지 떠 있지만, 한 번 뜬 버전은 다음에 켤 때 다시 뜨지 않는다. 창이 열려 있는 동안에는 비켜 있는다
    string offer, newsHeld; double newsGone = -1e9, nx, ny, nw, nh; /* newsGone: 판이 닫힌 때. 두 번 누르면 둘째 것이 그 아래로 가지 않게 */ bool NewsUp { get { return offer != null && dlg == null; } }
    bool OnNews { get { return NewsUp && MenuAt(ux, uy) < 0 && ux >= nx && ux < nx + nw && uy >= ny && uy < ny + nh; } }
    void Answer(bool open) { if (offer != null) newsGone = Ms(); offer = null; wids.Clear(); if (open) OpenPage(); Wake(); }
    void NewsUp_() { string id = newsHeld; newsHeld = null; if (OnNews) { var w = WidAt(ux, uy); if (w != null && w.id == id) w.act(); } Wake(); }
    void DrawNews() {
        if (!NewsUp) return; if (!set.B("updates", true)) { offer = null; return; } Remember("told", offer); wids.Clear(); int bold = BODYB[K]; double b = BorderOf(1), t0 = TopOf(1), pad = b + 16, h1 = LineOf(bold, 13), h2 = LineOf(MF, 12), bh = LineOf(BTNF[K], 13) + 14; string name = "Toneko " + offer + " is available", say = "You have " + VERSION + ".";
        Func<string, double> bw = s => Math.Ceiling(Wide(s, 13, false, 0, BTNF[K])) + 26; double c1 = bw("Download"), c0 = bw("Later"), w = Math.Ceiling(Math.Max(Math.Max(Wide(name, 13, false, 0, bold), Wide(say, 12, false, 0, MF)), c0 + 8 + c1) + 2 * pad), h = Math.Ceiling(t0 + (K == MUSE ? 0 : b) + 28 + h1 + 4 + h2 + 14 + bh), x = Math.Floor(UW - w - 20), y = Math.Floor(UH - h - 20);
        nx = x; ny = y; nw = w; nh = h; Card(x, y, w, h, 1); y += t0 + 14; Word(name, x + pad, y, h1, 13, bold, Ink("ink")); y += h1 + 4; Word(say, x + pad, y, h2, 12, MF, Ink("ink", 0.75)); y = Math.Floor(y + h2 + 14); Btn("news-later", "Later", x + w - pad - c1 - 8 - c0, y, c0, bh, false, () => Answer(false)); Btn("news-get", "Download", x + w - pad - c1, y, c1, bh, true, () => Answer(true));
    }
}
