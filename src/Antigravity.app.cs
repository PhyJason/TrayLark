using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class TrayLark
{
    string agyExtra = "";
    string AgySource { get { return string.IsNullOrEmpty(manual[0]) ? detected[0] : manual[0]; } }

    static bool IsLink(string file)
    {
        return !string.IsNullOrEmpty(file) && file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
    }

    static string ExpandPath(string value)
    {
        return Environment.ExpandEnvironmentVariables((value ?? "").Trim().Trim('"'));
    }

    static ShellLink ReadAgy(string file)
    {
        if (string.IsNullOrEmpty(file) || !Path.IsPathRooted(file) || !File.Exists(file))
            throw new IOException("找不到反重力启动项，请重新选择或点「自动」。");
        var entry = IsLink(file) ? ShellLink.Read(file) :
            new ShellLink { Target = file, Arguments = "", Directory = Path.GetDirectoryName(file) };
        if (string.IsNullOrEmpty(entry.Target) || !Path.IsPathRooted(entry.Target) ||
            !string.Equals(Path.GetFileName(entry.Target), "Antigravity.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择直接指向 Antigravity.exe 的快捷方式或该程序本身。");
        if (!File.Exists(entry.Target))
            throw new IOException("快捷方式目标已失效，请重新选择。");
        entry.Target = Path.GetFullPath(entry.Target);
        if (string.IsNullOrWhiteSpace(entry.Directory))
            entry.Directory = Path.GetDirectoryName(entry.Target);
        if (!Path.IsPathRooted(entry.Directory) || !Directory.Exists(entry.Directory))
            throw new IOException("快捷方式的起始位置无效，请检查属性。");
        return entry;
    }

    static string FindAgy()
    {
        string first = null, broken = null;
        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.Programs,
                Environment.SpecialFolder.CommonPrograms })
        {
            string dir = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(dir)) continue;
            foreach (string name in new[] { "Antigravity.lnk", @"Antigravity\Antigravity.lnk" })
            {
                string f = Join(dir, name);
                if (!File.Exists(f)) continue;
                try
                {
                    var entry = ReadAgy(f);
                    if (first == null) first = f;
                    if (Argv(entry.Arguments).Any(a => Flag(a, "--remote-debugging-port"))) return f;
                }
                catch { if (broken == null) broken = f; }
            }
        }
        return first ?? broken ?? First(RunningPath("Antigravity"), Join(local, @"Programs\antigravity\Antigravity.exe"),
            Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Antigravity\Antigravity.exe"));
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CommandLineToArgvW(string input, out int count);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr p);

    static string[] Argv(string args)
    {
        int count;
        IntPtr p = CommandLineToArgvW("Antigravity.exe " + args, out count);
        if (p == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var result = new string[count - 1];
            for (int i = 1; i < count; i++)
                result[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, i * IntPtr.Size));
            return result;
        }
        finally { LocalFree(p); }
    }

    static bool Flag(string arg, string name)
    {
        return arg.Equals(name, StringComparison.OrdinalIgnoreCase) ||
               arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase);
    }

    // Keep the original command line intact. Parse a copy to check conflicting options.
    static bool CheckArgs(ShellLink entry, string extra, bool via)
    {
        if (extra.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            throw new ArgumentException("追加参数必须写在同一行。");
        string combined = entry.Arguments + " " + extra;
        var args = Argv(combined);
        if ((via || extra.Length > 0) &&
            (Argv(entry.Arguments + " --traylark-end").LastOrDefault() != "--traylark-end" ||
             Argv(combined + " --traylark-end").LastOrDefault() != "--traylark-end"))
            throw new ArgumentException("参数中的双引号未闭合，请检查原有和追加参数。");
        if (via && args.Any(a => Flag(a, "--proxy-server") || Flag(a, "--proxy-bypass-list") ||
            Flag(a, "--no-proxy-server") || Flag(a, "--proxy-pac-url") || Flag(a, "--proxy-auto-detect")))
            throw new ArgumentException("已有代理参数。请移除冲突项，或关闭反重力的独立代理。");
        if (((via || extra.Length != 0) && Argv(entry.Arguments).Contains("--")) ||
            (via && Argv(extra).Contains("--")))
            throw new ArgumentException("参数中有独立的 -- 终止符，后面的启动选项不会生效。");
        var ports = args.Where(a => Flag(a, "--remote-debugging-port")).ToArray();
        var addresses = args.Where(a => Flag(a, "--remote-debugging-address")).ToArray();
        if (ports.Length > 1 || addresses.Length > 1)
            throw new ArgumentException("调试参数重复。若原参数已包含，请清空重复的追加项。");
        if (addresses.Any(a => !a.Equals("--remote-debugging-address=127.0.0.1", StringComparison.OrdinalIgnoreCase)
                            && !a.Equals("--remote-debugging-address=localhost", StringComparison.OrdinalIgnoreCase)
                            && !a.Equals("--remote-debugging-address=::1", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("调试地址仅支持本机回环地址，例如 127.0.0.1。");
        ushort value;
        if (ports.Length == 1 && (!ports[0].Contains("=") ||
            !ushort.TryParse(ports[0].Substring(ports[0].IndexOf('=') + 1), out value)))
            throw new ArgumentException("调试端口格式无效，请检查 --remote-debugging-port=数字。");
        return ports.Length == 1;
    }

    // ShellExecute opens the actual .lnk and appends flags after its own arguments.
    // Use a short-lived copy of TrayLark as the environment boundary. Never change
    // the environment of the UI thread, Windows, or another application.
    const string Helper = "--open-antigravity-link";
    const string SourceVar = "TRAYLARK_AGY_LINK", TargetVar = "TRAYLARK_AGY_TARGET", OptionsVar = "TRAYLARK_AGY_OPTIONS";
    static int OpenLink()
    {
        try
        {
            string file = Environment.GetEnvironmentVariable(SourceVar);
            string expected = Environment.GetEnvironmentVariable(TargetVar);
            string options = Environment.GetEnvironmentVariable(OptionsVar) ?? "";
            foreach (string key in new[] { SourceVar, TargetVar, OptionsVar })
                Environment.SetEnvironmentVariable(key, null);
            if (!IsLink(file)) return 87;
            var entry = ReadAgy(file);
            if (!string.Equals(entry.Target, expected, StringComparison.OrdinalIgnoreCase)) return 13;
            CheckArgs(entry, options, false);
            using (Process.Start(new ProcessStartInfo(file, options) {
                UseShellExecute = true, WorkingDirectory = entry.Directory, ErrorDialog = false
            })) { }
            return 0;
        }
        catch (Win32Exception ex) { return ex.NativeErrorCode == 0 ? 1 : ex.NativeErrorCode; }
        catch { return 13; }
    }

    async Task StartAgy(string source, ShellLink entry)
    {
        bool via = proxy[0];
        bool debug = CheckArgs(entry, agyExtra, via);
        bool shortcut = IsLink(source);
        var info = Prepare(shortcut ? self : entry.Target, via, true);
        string options = (agyExtra + " " + info.Arguments).Trim();
        info.WorkingDirectory = entry.Directory;
        if (shortcut)
        {
            info.Arguments = Helper;
            info.EnvironmentVariables[SourceVar] = source;
            info.EnvironmentVariables[TargetVar] = entry.Target;
            info.EnvironmentVariables[OptionsVar] = options;
            info.CreateNoWindow = true;
        }
        else info.Arguments = options;
        string route = (shortcut ? "Windows 快捷方式" : "指定程序") +
            (via ? " · 独立代理" : " · 系统网络") + (debug ? " · 含调试参数" : " · 无调试端口参数");
        using (var process = Process.Start(info))
        {
            if (shortcut)
            {
                if (!await Task.Run(() => process.WaitForExit(10000)))
                    throw new TimeoutException("快捷方式响应较慢，请先检查反重力窗口，避免重复启动。");
                if (process.ExitCode != 0) throw new Win32Exception(process.ExitCode);
            }
            await Observe(0, route, shortcut ? null : process, false);
        }
    }

    // The default profile's port file alone can be stale. Require a matching
    // loopback LISTEN socket owned by the target process. No CDP requests.
    static bool DebugListening(string target)
    {
        try
        {
            string file = Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                               @"Antigravity\DevToolsActivePort");
            int n;
            if (!File.Exists(file) || !int.TryParse(File.ReadLines(file).FirstOrDefault(), out n) ||
                n <= 0 || n > 65535) return false;
            return Connected(target, Connections(n, true));
        }
        catch { return false; }
    }

    void EntryText(string key, string value)
    {
        var t = Txt(key);
        t.Text = string.IsNullOrEmpty(value) ? "—" : value;
        t.ToolTip = t.Text;
    }

    void PreviewEntry()
    {
        if (fields[0] == null || filling) return;
        string file = automatic[0] ? autoAgyDraft : ExpandPath(fields[0].Text);
        var state = Txt("EntryState");
        state.ToolTip = null;
        state.Foreground = Paint("#A04B21");
        EntryText("EntryTarget", "");
        EntryText("EntryStart", "");
        EntryText("EntryArgs", "");
        if (string.IsNullOrEmpty(file))
        {
            state.Text = ready ? "可在上方粘贴或拖入 .lnk" : "正在查找桌面及开始菜单…";
            return;
        }
        try
        {
            var e = demo ? new ShellLink { Target = @"C:\Users\User\AppData\Local\Programs\antigravity\Antigravity.exe",
                Arguments = "--remote-debugging-port=0 --remote-debugging-address=127.0.0.1",
                Directory = @"C:\Users\User\AppData\Local\Programs\antigravity" } : ReadAgy(file);
            EntryText("EntryTarget", e.Target);
            EntryText("EntryStart", e.Directory);
            EntryText("EntryArgs", e.Arguments);
            bool has = CheckArgs(e, Get<TextBox>("AgyArgs").Text.Trim(), proxy[0]);
            state.Text = has ? "已含调试端口参数" : "未含调试端口参数";
            if (has) state.Foreground = Paint("#00795C");
            state.Text += IsLink(file) ? "  ·  快捷方式" : "  ·  EXE";
            if (demo || Alive(e.Target))
                state.Text += demo || DebugListening(e.Target) ? "  ·  当前本机端口已监听" : "  ·  未确认当前监听";
        }
        catch (Exception ex) { state.Text = ex.Message; }
        finally { state.ToolTip = state.Text; }
    }

    void ConfigureEntry()
    {
        Show();
        Panel(false);
        fields[0].Focus();
        fields[0].SelectAll();
    }

    void EnableDrop(TextBox field)
    {
        field.AllowDrop = true;
        DragEventHandler allowFile = (s, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        field.PreviewDragEnter += allowFile;
        field.PreviewDragOver += allowFile;
        field.PreviewDrop += (s, e) =>
        {
            e.Handled = true;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length != 1)
            {
                Txt("Warn").Text = "请只拖入一个反重力快捷方式或 EXE。";
                return;
            }
            Txt("Warn").Text = "";
            field.Text = files[0];
            field.CaretIndex = 0;
        };
    }
}
