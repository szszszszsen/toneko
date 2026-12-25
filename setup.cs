// Toneko-Setup.exe. 다른 컴퓨터에 파일 하나로 설치한다 (build-setup.ps1이 만든다)
// 관리자 권한 없이 %LOCALAPPDATA%\Programs\Toneko에 풀고 시작 메뉴와 앱 목록에 등록한다. 이미 있으면 곡 목록과 설정은 그대로 둔다
// 시험용 인자: /S 묻지 않고 설치, /D=폴더, /N=이름
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Toneko Setup")]
[assembly: AssemblyProduct("Toneko")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
[assembly: AssemblyFileVersion("1.2.1.0")]

static class Setup
{
    const string WebView = @"\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    public static string Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Toneko");
    public static string Name = "Toneko";
    static readonly string[] Payload = { "_internal", "Toneko.exe", "uninstall.ps1" };

    [STAThread]
    static int Main(string[] args)
    {
        bool quiet = false;
        foreach (string a in args)
        {
            if (a.Equals("/S", StringComparison.OrdinalIgnoreCase)) quiet = true;
            else if (a.StartsWith("/D=")) Target = Path.GetFullPath(a.Substring(3));
            else if (a.StartsWith("/N=")) Name = a.Substring(3);
        }
        if (quiet)
        {
            try { Install(true, p => { }); return 0; }
            catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Toneko-Setup.log"), e.ToString()); return 1; }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Window());
        return 0;
    }

    public static bool HasWebView()
    {
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
            foreach (var path in new[] { @"SOFTWARE\WOW6432Node\Microsoft", @"SOFTWARE\Microsoft" })
                using (var k = root.OpenSubKey(path + WebView))
                {
                    var v = k == null ? null : k.GetValue("pv") as string;
                    if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return true;
                }
        return false;
    }

    static bool Running()
    {
        string exe = Path.Combine(Target, "Toneko.exe");
        foreach (var p in Process.GetProcessesByName("Toneko"))
        {
            try { if (p.MainModule.FileName.Equals(exe, StringComparison.OrdinalIgnoreCase)) return true; }
            catch (Exception) { }  // 다른 사용자의 프로세스
        }
        return false;
    }

    static void Remove(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, true);
        else if (File.Exists(path)) File.Delete(path);
    }

    public static void Install(bool desktop, Action<int> progress)
    {
        if (!Environment.Is64BitOperatingSystem) throw new InvalidOperationException("Toneko needs 64-bit Windows 10 or later.");
        if (Running()) throw new InvalidOperationException("Toneko is running. Please close it, then try again.");
        // 새 파일을 옆에 다 푼 뒤에 바꿔 끼운다. 중간에 실패해도 쓰던 프로그램은 남는다
        string part = Path.Combine(Target, "setup.part");
        Directory.CreateDirectory(Target);
        try
        {
            Remove(part);
            long size = 0, done = 0;
            using (var data = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var zip = new ZipArchive(data, ZipArchiveMode.Read))
            {
                size = zip.Entries.Sum(e => e.Length);
                long free = new DriveInfo(Path.GetPathRoot(Target)).AvailableFreeSpace;
                if (free < size + 200000000) throw new IOException("Not enough disk space. Toneko needs about " + (size + 200000000) / 1000000 + " MB.");
                foreach (var e in zip.Entries)
                {
                    string to = Path.Combine(part, e.FullName.Replace('/', '\\'));
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(to); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    e.ExtractToFile(to, true);
                    done += e.Length;
                    progress((int)(done * 95 / size));
                }
            }
            foreach (string n in Payload) Remove(Path.Combine(Target, n));
            foreach (string n in Payload) Directory.Move(Path.Combine(part, n), Path.Combine(Target, n));
            Register(size, desktop);
            progress(100);
        }
        finally
        {
            try { Remove(part); } catch (IOException) { }
        }
    }

    static void Register(long size, bool desktop)
    {
        var folders = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.Programs) };
        if (desktop) folders.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach (string f in folders)
        {
            Directory.CreateDirectory(f);
            dynamic link = shell.CreateShortcut(Path.Combine(f, Name + ".lnk"));
            link.TargetPath = Path.Combine(Target, "Toneko.exe");
            link.WorkingDirectory = Target;
            link.Description = "Music player";
            link.Save();
        }
        string run = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + Path.Combine(Target, "uninstall.ps1") + "\" -Name \"" + Name + "\"";
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name))
        {
            k.SetValue("DisplayName", Name);
            k.SetValue("DisplayVersion", "1.2.1");
            k.SetValue("Publisher", "Toneko");
            k.SetValue("DisplayIcon", Path.Combine(Target, "Toneko.exe"));
            k.SetValue("InstallLocation", Target);
            k.SetValue("UninstallString", run);
            k.SetValue("QuietUninstallString", run + " -Quiet");
            k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }
}

class Window : Form
{
    static readonly Color Back = ColorTranslator.FromHtml("#F6EEF4"), Ink = ColorTranslator.FromHtml("#1F1A24"), Pink = ColorTranslator.FromHtml("#FF3D94"), Gray = ColorTranslator.FromHtml("#6F6675");
    readonly Label title = new Label(), note = new Label();
    readonly CheckBox desktop = new CheckBox();
    readonly Panel track = new Panel(), bar = new Panel();
    readonly Button go = new Button(), close = new Button();
    bool busy, finished;

    public Window()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Toneko Setup";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(480, 250);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Back; ForeColor = Ink;
        Font = new Font("Segoe UI", 9.5f);

        var logo = new PictureBox { Bounds = new Rectangle(28, 28, 80, 80), SizeMode = PictureBoxSizeMode.Zoom };
        logo.Image = Logo();
        bool update = File.Exists(Path.Combine(Setup.Target, "Toneko.exe"));
        title.Text = update ? "Update Toneko" : "Install Toneko";
        title.Font = new Font("Segoe UI Semibold", 16f);
        title.Bounds = new Rectangle(128, 28, 330, 34);
        note.Text = update ? "Your playlists and settings will be kept." : "Music player for Windows. No administrator rights needed.";
        note.ForeColor = Gray;
        note.Bounds = new Rectangle(130, 64, 326, 58);
        desktop.Text = "Add a desktop shortcut"; desktop.Checked = true;
        desktop.Bounds = new Rectangle(132, 126, 320, 26);
        track.Bounds = new Rectangle(28, 168, 424, 6); track.BackColor = ColorTranslator.FromHtml("#E4D9E1"); track.Visible = false;
        bar.Bounds = new Rectangle(0, 0, 0, 6); bar.BackColor = Pink; track.Controls.Add(bar);
        go.Text = update ? "Update" : "Install";
        go.Bounds = new Rectangle(346, 196, 106, 34); go.FlatStyle = FlatStyle.Flat; go.FlatAppearance.BorderSize = 0; go.BackColor = Pink; go.ForeColor = Color.White;
        close.Text = "Cancel";
        close.Bounds = new Rectangle(232, 196, 106, 34); close.FlatStyle = FlatStyle.Flat; close.FlatAppearance.BorderColor = Gray;
        Controls.AddRange(new Control[] { logo, title, note, desktop, track, go, close });
        AcceptButton = go;
        go.Click += delegate { if (finished) Launch(); else Start(); };
        close.Click += delegate { Close(); };
        FormClosing += (s, e) => { if (busy) e.Cancel = true; };
        ResumeLayout(false);
    }

    static Image Logo()  // icon.ico 안의 256px 그림은 PNG라서 Icon.ToBitmap으로는 읽지 못한다
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
        {
            var d = new byte[s.Length];
            s.Read(d, 0, d.Length);
            for (int i = 6; i < 6 + 16 * BitConverter.ToUInt16(d, 4); i += 16)
                if (d[i] == 0) return Image.FromStream(new MemoryStream(d, BitConverter.ToInt32(d, i + 12), BitConverter.ToInt32(d, i + 8)));
        }
        return null;
    }

    void Launch()
    {
        Process.Start(new ProcessStartInfo(Path.Combine(Setup.Target, "Toneko.exe")) { WorkingDirectory = Setup.Target });
        Close();
    }

    void Start()
    {
        busy = true; go.Enabled = close.Enabled = desktop.Enabled = false; track.Visible = true;
        note.Text = "Installing...";
        bool add = desktop.Checked;
        var work = new Thread(() =>
        {
            Exception error = null;
            int last = -1;
            try { Setup.Install(add, p => { if (p != last) { last = p; BeginInvoke((Action)(() => { bar.Width = track.Width * p / 100; })); } }); }
            catch (Exception e) { error = e; }
            BeginInvoke((Action)(() => Done(error)));
        });
        work.SetApartmentState(ApartmentState.STA);  // 바로 가기를 만드는 셸 개체에 필요
        work.IsBackground = true;
        work.Start();
    }

    void Done(Exception error)
    {
        busy = false; go.Enabled = close.Enabled = true;
        if (error != null)
        {
            track.Visible = false; bar.Width = 0; desktop.Enabled = true;
            note.Text = error.Message; go.Text = "Try again";
            return;
        }
        finished = true; desktop.Visible = false;
        title.Text = "Toneko is ready"; note.Text = "You can also open it from the Start menu.";
        go.Text = "Open Toneko"; close.Text = "Close";
        if (Setup.HasWebView()) return;
        note.Text = "One more step: this PC does not have Microsoft Edge WebView2, which Toneko needs to show its window.";
        if (MessageBox.Show(this, "Toneko needs Microsoft Edge WebView2 Runtime (free, from Microsoft).\n\nOpen the Microsoft download page now?", "Toneko Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
    }
}
