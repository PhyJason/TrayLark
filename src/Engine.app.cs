using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Xml.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows;
using System.Reflection;
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:AssemblyProduct("TrayLark")]
[assembly:AssemblyTitle("TrayLark")]
[assembly:AssemblyDescription("Per-app proxy launcher for Windows")]
[assembly:AssemblyFileVersion("1.4.0.0")]
partial class TrayLark
{
    static string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),

                  legacyRoot = Path.Combine(local, "TrioLauncher"),
                  startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                  root = Path.Combine(local, "TrayLark"), config = Path.Combine(root, "settings-v3.xml"),
                  self = Assembly.GetExecutingAssembly().Location;
    static string link = StartupPath(startup);
    static string StartupPath(string dir)
    {
        string current = Path.Combine(dir, "TrayLark.lnk");
        string old = Path.Combine(dir, "Trio Launcher.lnk");
        if (!File.Exists(current) && File.Exists(old))
        {
            try
            {
                var l = ShellLink.Read(old);
                string name = Path.GetFileName(l.Target);
                if (l.Arguments == "--startup" &&
                    (string.Equals(name, "Trio.exe", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(name, "TrayLark.exe", StringComparison.OrdinalIgnoreCase)))
                    return old;
            }
            catch { }
        }
        return current;
    }
    static string[] names = { "Antigravity", "Codex", "Gemini" };
    static string[] hosts = { "antigravity.google", "chatgpt.com", "gemini.google.com" };
    string[] paths = new string[3], manual = new string[3], detected = new string[3];
    bool[] proxy = { true, true, true };
    int port = 7890;
    bool socks, busy;
    bool mixed = true;
    string Address
    {
        get {
            return "127.0.0.1:" + port;
        }
    }
    string ProxyUrl
    {
        get {
            return (socks ? "socks5://" : "http://") + Address;
        }
    }
    void Load()
    {
        // The first save creates an independent TrayLark config, leaving the old file intact.
        string file = First(config, Join(root, "settings-v2.xml"), Join(root, "settings.xml"),
                            Join(legacyRoot, "settings-v3.xml"), Join(legacyRoot, "settings-v2.xml"),
                            Join(legacyRoot, "settings.xml"));
        if (!File.Exists(file))
            return;
        var x = XElement.Load(file);
        int n = (int?)x.Attribute("port") ?? 7890;
        if (n > 0 && n <= 65535)
            port = n;
        socks = (bool?)x.Attribute("socks5") ?? false;
        mixed = !socks && ((bool?)x.Attribute("mixed") ?? true);
        for (int i = 0; i < 3; i++)
        {
            var item = x.Element(names[i]);
            if (item == null)
                continue;
            if (i == 0)
                agyExtra = (string)item.Attribute("extra") ?? "";
            if (File.Exists(item.Value) || (i == 0 && IsLink(item.Value)))
                manual[i] = item.Value;
            proxy[i] = (bool?)item.Attribute("proxy") ?? true;
        }
    }
    void Persist()
    {
        Directory.CreateDirectory(root);
        var x = new XElement("TrayLark", new XAttribute("port", port), new XAttribute("socks5", socks),
                             new XAttribute("mixed", mixed));
        for (int i = 0; i < 3; i++)
            x.Add(new XElement(names[i], new XAttribute("proxy", proxy[i]), manual[i] ?? ""));
        x.Element(names[0]).SetAttributeValue("extra", agyExtra);
        x.Save(config + ".tmp");
        if (File.Exists(config))
            File.Replace(config + ".tmp", config, null);
        else
            File.Move(config + ".tmp", config);
    }
    void Startup(bool on)
    {
        if (!on)
        {
            if (File.Exists(link))
                File.Delete(link);
            return;
        }
        WriteLauncherLink(link, "--startup");
    }
    static void WriteLauncherLink(string file, string args)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut = shell.CreateShortcut(file);
        shortcut.TargetPath = self;
        shortcut.Arguments = args;
        shortcut.WorkingDirectory = Path.GetDirectoryName(self);
        shortcut.Save();
    }
    static void CreateDesktopLink(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) throw new IOException("未找到桌面目录。");
        string file = Join(dir, "TrayLark.lnk");
        if (File.Exists(file))
        {
            var current = ShellLink.Read(file);
            if (string.Equals(current.Target, self, StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrEmpty(current.Arguments)) return;
            throw new IOException("桌面有同名快捷方式，未覆盖。请先将旧快捷方式改名。");
        }
        WriteLauncherLink(file, "");
    }
    static string Join(string dir, string file)
    {
        return Path.Combine(dir, file);
    }
    static string First(params string[] list)
    {
        return list.FirstOrDefault(File.Exists);
    }
    static string RunningPath(string name)
    {
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
            try
            {
                string f = p.MainModule.FileName;
                if (name != "ChatGPT" || f.IndexOf("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) >= 0)
                    return f;
            }
            catch
            {
            }
        return null;
    }
    static string StoreApp()
    {
        string f = RunningPath("ChatGPT");
        if (f != null)
            return f;
        var info = new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -Command " +
                "\"[Console]::OutputEncoding=[Text.Encoding]::UTF8;(Get-AppxPackage -Name OpenAI.Codex | " +
                "Select-Object -First 1).InstallLocation\"") {
            UseShellExecute = false, RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8, CreateNoWindow = true
        };
        using (var p = Process.Start(info))
        {
            if (p.WaitForExit(8000))
            {
                var dir = p.StandardOutput.ReadToEnd().Trim();
                if (Path.IsPathRooted(dir))
                    return First(Join(dir, @"app\ChatGPT.exe"), Join(dir, @"app\Codex.exe"));
            }
        }
        return null;
    }
    static string Find(int i)
    {
        try
        {
            if (i == 0)
                return FindAgy();
            if (i == 1)
                return StoreApp();
            if (i == 2)
            {
                var live = RunningPath("Gemini");
                if (live != null)
                    return live;
                string dir = Join(local, @"Google\Gemini");
                return Directory.GetDirectories(dir, "app-*")
                           .OrderByDescending(d =>
                                              {
                                                  Version v;
                                                  return Version.TryParse(Path.GetFileName(d).Substring(4),
                                                                          out v)
                                                             ? v
                                                             : new Version();
                                              })
                           .Select(d => Join(d, "Gemini.exe"))
                           .FirstOrDefault(File.Exists) ??
                       First(Join(dir, "Gemini.exe"));
            }
            return null;
        }
        catch
        {
            return null;
        }
    }
    static bool Alive(string file)
    {
        if (string.IsNullOrEmpty(file))
            return false;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))
            using (p)
            try
            {
                if (string.Equals(p.MainModule.FileName, file, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch
            {
            }
        return false;
    }
    static async Task<bool> Listening(int n)
    {
        try
        {
            using (var c = new TcpClient())
            {
                var t = c.ConnectAsync("127.0.0.1", n);
                if (await Task.WhenAny(t, Task.Delay(900)) != t)
                    return false;
                await t;
                return c.Connected;
            }
        }
        catch
        {
            return false;
        }
    }
    // Scope shutdown to exact executable paths of this installation in the current session.
    static string[] AppFiles(int i, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new string[0];
        var files = new List<string> { path };
        var dir = Path.GetDirectoryName(path);
        if (i == 0)
            files.Add(Join(dir, @"resources\bin\language_server.exe"));
        if (i == 2)
        {
            files.Add(Join(dir, "GeminiAppLauncher.exe"));
            files.Add(Join(dir, "GeminiCrashpadHandler.exe"));
        }
        return files.ToArray();
    }
    static int Matched(int i, string path, bool stop, out int failed)
    {
        int count = 0;
        failed = 0;
        int session;
        using (var current = Process.GetCurrentProcess()) session = current.SessionId;
        foreach (string file in AppFiles(i, path))
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))
            {
                using (p)
                try
                {
                    if (p.SessionId != session ||
                        !string.Equals(p.MainModule.FileName, file, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (stop)
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch
                        {
                            if (!p.HasExited)
                                failed++;
                            continue;
                        }
                    }
                    count++;
                }
                catch
                {
                }
            }
        }
        return count;
    }
}
