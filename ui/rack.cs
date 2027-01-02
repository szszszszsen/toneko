// 이펙트 랙 창(다섯 칸), 설정 창의 플러그인 폴더, 플러그인을 고르는 창. 플러그인을 띄우고 돌리는 것은 엔진(rack.py, vst.cs)이 하고, 여기서는 어떤 것을 어떤 순서로 쓸지 고른다
using System; using System.Linq; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading.Tasks; using System.Windows.Forms;
partial class Full {
    const int SLOTS = 5;
    J rackNow = new J();   // 엔진이 알려 주는 상태: slots(칸마다 state, why), busy, done, total, pid
    class Plug { public string kind, path, uid, name, vendor, find; } List<Plug> plugs = new List<Plug>(); Dictionary<string, int> plugIn = new Dictionary<string, int>(); bool plugsAsked;
    bool RackOn { get { return set.B("rackOn"); } }
    J[] Slots { get { var r = new J[SLOTS]; var l = set.L("rack"); if (l != null) for (int i = 0; i < SLOTS && i < l.Count; i++) r[i] = l[i] as J; return r; } }
    void PutSlots(J[] s) { set["rack"] = s.Select(v => (object)v).ToList(); SaveSoon(); }
    J StateOf(J slot) { var s = rackNow.O("slots"); return (s == null ? null : s.O(slot.S("key"))) ?? new J(); }
    void RackOp(string op, J slot) { if (op == "edit") AllowSetForegroundWindow((int)rackNow.N("pid")); Forget(Ask("/api/rack", Obj("op", op, "key", slot == null ? 0.0 : slot.N("key")))); }
    bool rackBusy; void TakeRack(J r) { if (r == null) return; bool was = rackBusy; rackNow = r; rackBusy = r.B("busy"); if (was != rackBusy) Forget(LoadPlugs()); }
    async Task LoadPlugs() { J j; try { j = await Ask("/api/plugins"); } catch (Exception) { return; } var l = j.L("items"); if (l == null) return; plugs = l.Select(o => { var p = (J)o; return new Plug { kind = p.S("kind"), path = p.S("path"), uid = p.S("uid"), name = p.S("name"), vendor = p.S("vendor"), find = (p.S("name") + "\n" + p.S("vendor") + "\n" + p.S("kind")).ToLowerInvariant() }; }).ToList(); plugIn = j.L("folders").ToDictionary(o => ((J)o).S("path"), o => ((J)o).B("there") ? (int)((J)o).N("count") : -1); pickOf = null; Wake(); }

    // ---------- 작은 그림 ----------
    void Tick_(double cx, double cy, bool on) { if (on) { Round_(cx, cy, 18, 18, 2, Ink("pink")); Stroke(q => { q.M(cx + 3.8, cy + 10); q.L(cx + 7.6, cy + 13.2); q.L(cx + 14.2, cy + 4); }, Ink(dark ? "#3b3b3b" : "#ffffff"), 2.3, IntPtr.Zero); } else { Round_(cx, cy, 18, 18, 2, Ink(dark ? "#858585" : "#767676")); Round_(cx + 1, cy + 1, 16, 16, 1.5, Ink(dark ? "#3b3b3b" : "#ffffff")); } }
    void Cross_(double cx, double cy, string ink) { Stroke(q => { q.M(cx - 4, cy - 4); q.L(cx + 4, cy + 4); q.M(cx + 4, cy - 4); q.L(cx - 4, cy + 4); }, Ink(ink), 1.5, IntPtr.Zero); }
    void Box_(double x, double y, double w, double h, string edge) { double r = K == MUSE ? 0 : 5; Round_(x, y, w, h, r, Ink(edge)); Round_(x + 1, y + 1, w - 2, h - 2, Math.Max(0, r - 1), Ink("bg")); }
    void Kind_(string s, double x, double cy) { double r = K == MUSE ? 0 : 3; bool three = s == "VST3"; Round_(x, cy - 8, 38, 16, r, Ink(three ? "pink" : "gray")); Round_(x + 1, cy - 7, 36, 14, Math.Max(0, r - 1), Ink("bg")); Word(s, x + 19, cy - 8, 16, 10, MF, Ink(three ? "mark" : "gray"), 1); }
    string Cut(string s, double max, double px_) { if (Wide(s, px_, false, 0, MF) <= max) return s; int n = s.Length; while (n > 0 && Wide(s.Substring(0, n) + "…", px_, false, 0, MF) > max) n--; return s.Substring(0, n).TrimEnd() + "…"; }
    bool InPage { get { return uy >= pageY && uy < pageY + dlg.view; } }
    void CrossBtn(string id, double cx, double cy, Action act) { Cross_(cx, cy, Hot(cx - 11, cy - 11, 22, 22) && InPage ? "mark" : "gray"); Ringed(id, cx - 9, cy - 9, 18, 18, 4); wids.Add(new Wid { id = id, kind = 'b', x = cx - 11, y = cy - 11, w = 22, h = 22, page = true, act = act }); }

    // ---------- 랙 ----------
    int slotDrag = -1;   // 끌고 있는 칸
    void MoveSlot(int from, int to) { to = (int)Clamp(to, 0, SLOTS - 1); if (to == from) return; var s = Slots.ToList(); var v = s[from]; s.RemoveAt(from); s.Insert(to, v); PutSlots(s.ToArray()); }
    void DragSlot(int i, double top) { if (slotDrag < 0) slotDrag = i; int to = (int)Clamp(Math.Floor((uy - (pageY - dlg.scroll) - top) / 42), 0, SLOTS - 1); if (to != slotDrag) { MoveSlot(slotDrag, to); slotDrag = to; dlg.focus = "fx-move-" + to; } }
    void AskPlugs() { if (!plugsAsked) { plugsAsked = true; Forget(LoadPlugs()); } }
    void DrawRack() {   // 뒤를 막지 않고 떠 있는 창. 제목 줄의 왼쪽은 랙 전체를 켜고 끄는 칸, 오른쪽은 닫기
        var d = dlg; wids.Clear(); AskPlugs(); const double SH = 36; double rb = BorderOf(0), rt_ = TopOf(0), th = TitleH(false), bh = LineOf(0, 13) + 14, w = 472, h = 1 + th + 12 + SLOTS * (SH + 6) + 6 + bh + 14 + 1; Place(d, w, h, UW - w - 24);
        double x = d.x, y = d.y, l = x + 15, mid = y + 19 + LineOf(1, 14) / 2; d.head = 1 + th; d.scroll = 0; bool all = RackOn; Card(x, y, w, h, 0); Inside(x + rb, y + rt_, w - 2 * rb, th + 1 - rt_, () => Title(x + rb, y + rt_, w - 2 * rb, false, 24, 34)); nudge = 0; if (K == 0) Rect(x + rb, y + 1 + th, w - 2 * rb, 1, Ink("faint"));
        double tx = l + 2, ty = Math.Floor(mid - 9 + 0.5), cx = x + w - 25; Tick_(tx, ty, all); Ringed("set-rackOn", tx, ty, 18, 18, 2); wids.Add(new Wid { id = "set-rackOn", kind = 'c', x = tx - 4, y = ty - 5, w = 26, h = 28, act = () => Setting("rackOn", !all) });
        if (Hot(cx - 12, mid - 12, 24, 24)) Round_(cx - 12, mid - 12, 24, 24, 4, Ink(K == 0 ? "node" : TitleInk, K == 0 ? 1 : 0.2)); Cross_(cx, mid, K == 0 ? "ink" : TitleInk); Ringed("close", cx - 10, mid - 10, 20, 20, 4); wids.Add(new Wid { id = "close", kind = 'b', x = cx - 13, y = mid - 13, w = 26, h = 26, act = () => CloseDlg(null) });
        pageY = y + 1 + th + 12; d.view = d.all = SLOTS * (SH + 6); DrawSlots(pageY, l, w - 30); double foot = pageY + d.view + 6; Word("Runs from top to bottom, before Peak control.", l, foot, bh, 11.5, MF, Ink("gray")); Btn("rack-folders", "Folders", x + w - 15 - 78, foot, 78, bh, false, () => OpenPrefs("plug"));
    }
    void DrawSlots(double y, double l, double w) {
        const double SH = 36; var slots = Slots; bool on = RackOn; double top = 0, full = alpha;
        for (int i = 0; i < SLOTS; i++, y += SH + 6) {
            int n = i; var s = slots[i]; double cy = y + SH / 2; bool hot = s == null && Hot(l, y, w, SH) && InPage; Box_(l, y, w, SH, s != null || hot ? "line" : "faint"); Word((i + 1).ToString(), l + 30, y, SH, 11.5, MF, Ink("gray"), 1);
            if (s == null) { Word("+  Add plug-in", l + 74, y, SH, 13, MF, Ink(hot ? "ink" : "gray")); Ringed("fx-add-" + i, l, y, w, SH, 5); wids.Add(new Wid { id = "fx-add-" + i, kind = 'b', x = l, y = y, w = w, h = SH, page = true, act = () => OpenPick(n) }); continue; }
            var st = StateOf(s); string state = st.S("state"), why = !on ? "" : state == "dead" ? "Stopped working" : state == "failed" ? st.S("why") : state == "loading" ? "Loading…" : st.S("why") ?? ""; bool use = s.B("on", true), bad = on && (state == "dead" || state == "failed");
            for (int a = 0; a < 3; a++) for (int b = 0; b < 2; b++) Dot(l + 11 + b * 5, cy - 5 + a * 5, 1.1, Ink(slotDrag == i ? "pink" : "gray")); Ringed("fx-move-" + i, l + 6, cy - 10, 15, 20, 3); wids.Add(new Wid { id = "fx-move-" + i, kind = 'v', x = l, y = y, w = 40, h = SH, page = true, act = () => DragSlot(n, top) });
            Tick_(l + 44, cy - 9, use); Ringed("fx-on-" + i, l + 44, cy - 9, 18, 18, 2); wids.Add(new Wid { id = "fx-on-" + i, kind = 'c', x = l + 40, y = y, w = 26, h = SH, page = true, act = () => { var q = Slots; q[n] = Obj(q[n].SelectMany(p => new[] { p.Key, p.Value }).ToArray()); q[n]["on"] = !use; PutSlots(q); } });
            string name = Cut(s.S("name"), w - 74 - 100 - 60 - (why != "" ? 110 : 0), 13); double nx = l + 74 + Wide0(name, 13) + 12, room = l + w - 108 - nx - 48; if (!(use && on) && !bad) alpha = full * 0.5; Word(name, l + 74, y, SH, 13, MF, Ink("ink")); alpha = full; Kind_(s.S("kind"), nx, cy); if (!(use && on) && !bad) alpha = full * 0.5;
            if (room > 30) Word(Cut(why != "" ? why : s.S("vendor"), room, 11.5), nx + 48, y, SH, 11.5, MF, Ink(bad ? "mark" : "gray")); alpha = full;
            if (bad) Btn("fx-edit-" + i, "Reload", l + w - 100, cy - 13, 66, 26, false, () => RackOp("reload", s), false, true); else if (on && state == "ok") Btn("fx-edit-" + i, "Edit", l + w - 100, cy - 13, 66, 26, false, () => RackOp("edit", s), false, true);
            CrossBtn("fx-off-" + i, l + w - 17, cy, () => { var q = Slots; q[n] = null; PutSlots(q); });
        }
    }

    // ---------- 플러그인 폴더 ----------
    List<string> VstFolders { get { var l = set.L("vstFolders"); return l != null ? l.OfType<string>().ToList() : plugIn.Keys.ToList(); } }   // 고른 적이 없으면 엔진이 찾은 흔한 폴더들
    async Task SetFolders(List<string> f) { set["vstFolders"] = f.Select(v => (object)v).ToList(); Wake(); await SaveSettings(); await LoadPlugs(); }
    void AddFolder() {
        if (choosing) return; choosing = true; string got = null; try { Modal(() => { got = PickFolder(); }); } finally { choosing = false; }
        if (got != null) Forget(NewFolder(got));
    }
    async Task NewFolder(string got) { var f = VstFolders; if (f.Any(v => string.Equals(v.TrimEnd(System.IO.Path.DirectorySeparatorChar), got.TrimEnd(System.IO.Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))) { Toast("This folder is already in the list."); return; } f.Add(got); await SetFolders(f); RackOp("scan", null); }
    double FolderRows(double y, double l, double w, bool draw) {
        double from = y, bh = LineOf(0, 13) + 14; var folders = VstFolders; if (!draw) return 59 + 30 * Math.Max(1, folders.Count) + 4; AskPlugs(); bool busy = rackNow.B("busy"); y += 11;
        Word("Plug-in folders", l, y, 19.5, 13, MF, Ink("ink")); Word(busy ? "Scanning " + rackNow.N("done") + " / " + rackNow.N("total") : "64-bit VST and VST3, subfolders too", l, y + 19.5, 17.25, 11.5, MF, Ink(busy ? "mark" : "gray"));
        double full = alpha; if (busy) alpha *= 0.4; Btn("fx-scan", "Scan", l + w - 66, y + 4, 66, bh, false, () => { if (!rackNow.B("busy")) RackOp("scan", null); }, false, true); alpha = full; Btn("fx-folder", "Add folder", l + w - 180, y + 4, 106, bh, false, AddFolder, false, true); y += 48;
        if (folders.Count == 0) Word("No folders", l, y, 26, 13, MF, Ink("gray"));
        for (int i = 0; i < folders.Count; i++, y += 30) { string f = folders[i]; int c; string t = !plugIn.TryGetValue(f, out c) || c == 0 && plugs.Count == 0 ? "" : c < 0 ? "Not found" : c + (c == 1 ? " plug-in" : " plug-ins"); Word(t, l + w - 34, y, 26, 11.5, MF, Ink("gray"), 2); Word(Cut(f, w - 34 - 16 - Wide(t, 11.5, false, 0, MF), 13), l, y, 26, 13, MF, Ink("ink")); CrossBtn("fx-del-" + i, l + w - 17, y + 13, () => Forget(SetFolders(VstFolders.Where(v => v != f).ToList()))); Rect(l, y + 28, w, 1, Ink("faint")); }
        return y + 4 - from;
    }

    // ---------- 플러그인을 고르는 창 ----------
    int pickSlot, pickAt; string pickOf; List<Plug> picks = new List<Plug>(); double pickMs = -1e9; const double PR = 26;
    void OpenPick(int slot) {
        pickSlot = slot; pickAt = 0; pickOf = null; var f = new Edit { hint = "Search name or maker" }; f.Reset("", false); f.changed = () => { pickAt = 0; if (dlg != null) dlg.scroll = 0; }; OpenDlg(new Dlg { kind = "pick", title = "Add plug-in", field = f, focus = "field" }); dlg.ring = true; SyncIme();
        if (plugs.Count == 0 && !rackNow.B("busy")) RackOp("scan", null); else Forget(LoadPlugs());
    }
    void FindPicks() { string s = dlg.field.All.Trim().ToLowerInvariant(); if (pickOf == s) return; pickOf = s; var words = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); picks = plugs.FindAll(p => words.All(w => p.find.Contains(w))); pickAt = (int)Clamp(pickAt, 0, Math.Max(0, picks.Count - 1)); }
    void AddPick() {
        FindPicks(); if (pickAt >= picks.Count) return; var p = picks[pickAt]; var s = Slots; bool first = s.All(v => v == null); double key = dice.Next(1, int.MaxValue); s[pickSlot] = Obj("key", key, "kind", p.kind, "path", p.path, "uid", p.uid, "name", p.name, "vendor", p.vendor, "on", true); if (first) set["rackOn"] = true; PutSlots(s); CloseDlg(null);
    }
    void PickMove(int d) { FindPicks(); pickAt = (int)Clamp(pickAt + d, 0, Math.Max(0, picks.Count - 1)); dlg.scroll = Clamp(dlg.scroll, (pickAt + 1) * PR - dlg.view, pickAt * PR); Wake(); }
    bool PickKey(string c) { switch (c) { case "ArrowDown": PickMove(1); return true; case "ArrowUp": PickMove(-1); return true; case "PageDown": PickMove(8); return true; case "PageUp": PickMove(-8); return true; case "Enter": if (dlg.focus == "field") { AddPick(); Wake(); return true; } break; } return false; }
    void DrawPick() {
        var d = dlg; wids.Clear(); FindPicks();
        double b = 1, t0 = 1, bot = 1, rb = BorderOf(0), rt_ = TopOf(0), bh = LineOf(0, 13) + 14, th = TitleH(false), w = 470 + 2 * b, view = PR * 9, h = t0 + bot + th + 12 + 32 + 10 + view + 12 + bh + 18, x = Math.Floor((UW - w) / 2 + 0.5), y = Math.Floor((UH - h) / 2 + 0.5); d.x = x; d.y = y; d.w = w; d.h = h; Card(x, y, w, h, 0); nudge = (UW - w) / 2 - x; Inside(x + rb, y + rt_, w - 2 * rb, th + 1 - rt_, () => Title(x + rb, y + rt_, w - 2 * rb, false)); nudge = 0;
        double l = x + b + 22, iw = w - 2 * b - 44, at = y + t0 + th, r = K == MUSE ? 0 : 5; if (K == 0) Rect(x + b, at, w - 2 * b, 1, Ink("faint")); at += 12; bool typed = d.field.All != ""; Box_(l, at, iw, 32, "line"); DrawEdit(d.field, l + 13, at + 7, iw - 26 - (typed ? 20 : 0), 18, 13, MF, d.focus == "field"); Ringed("field", l, at, iw, 32, r); wids.Add(new Wid { id = "field", kind = 'i', x = l, y = at, w = iw - (typed ? 30 : 0), h = 32 });
        if (typed) { double cx = l + iw - 16, cy = at + 16; Cross_(cx, cy, Hot(cx - 11, cy - 11, 22, 22) ? "mark" : "gray"); wids.Add(new Wid { id = "clear", kind = 'b', x = cx - 11, y = cy - 11, w = 22, h = 22, act = () => { d.field.Reset("", false); d.field.changed(); d.focus = "field"; SyncIme(); } }); }
        at += 42; pageY = at; d.view = view; d.all = picks.Count * PR; d.scroll = Clamp(d.scroll, 0, Math.Max(0, d.all - view)); bool busy = rackNow.B("busy"); double x0 = x + b, x1 = x + w - b; string none = picks.Count > 0 ? "" : busy ? "Scanning plug-ins…" : plugs.Count == 0 ? "None found. Add a folder in Settings > Plug-ins." : "No matches"; if (none != "") Word(none, l + 10, at, PR, 13, MF, Ink("gray"));
        Clip(x0, at, x1 - x0, view, () => { for (int i = (int)(d.scroll / PR); i < picks.Count && i * PR - d.scroll < view; i++) { int n = i; var p = picks[i]; double ry = at + i * PR - d.scroll, rw = iw - 8; if (i == pickAt || Hot(l, ry, rw, PR) && InPage) { double was = alpha; if (i != pickAt) alpha *= 0.5; Rect(l, ry, rw, PR - 1, Ink("node")); alpha = was; } Word(Cut(p.name, 206, 13), l + 10, ry, PR - 1, 13, MF, Ink("ink")); Word(Cut(p.vendor, rw - 230 - 58, 11.5), l + 226, ry, PR - 1, 11.5, MF, Ink("gray")); Kind_(p.kind, l + rw - 48, ry + (PR - 1) / 2); wids.Add(new Wid { id = "pick-" + i, kind = 'r', x = l, y = ry, w = rw, h = PR, page = true, act = () => { bool twice = n == pickAt && Ms() - pickMs < 500; pickMs = Ms(); pickAt = n; if (twice) AddPick(); } }); } });
        if (d.all > view + 0.5) Scrolls(x1 - 15 - Math.Max(0, rb - 1), at, view, view, d.all, d.scroll); at += view + 12;
        string told = busy ? "Scanning " + rackNow.N("done") + " / " + rackNow.N("total") : picks.Count == plugs.Count ? plugs.Count + " found" : picks.Count + " of " + plugs.Count; Word(told, l, at, bh, 11.5, MF, Ink(busy ? "mark" : "gray")); Btn("cancel", "Cancel", l + iw - 62 - 8 - 82, at, 82, bh, false, () => CloseDlg(null)); double full = alpha; if (picks.Count == 0) alpha *= 0.4; Btn("ok", "Add", l + iw - 62, at, 62, bh, true, AddPick); alpha = full;
    }
}
