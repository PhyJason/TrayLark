using System;
using System.Diagnostics;
using System.IO;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Collections.Generic;
partial class TrayLark
{
    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    class ActivationManager
    {
    }
    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivation
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id,
                                [MarshalAs(UnmanagedType.LPWStr)] string args, uint options, out uint pid);
    }

    ProcessStartInfo Prepare(string file, bool via, bool flags)
    {
        var p = new ProcessStartInfo(file) { WorkingDirectory = local, UseShellExecute = false };
        if (!via)
            return p;
        if (flags)
            p.Arguments = "--proxy-server=" + ProxyUrl + " --proxy-bypass-list=localhost;127.0.0.1;[::1]";
        foreach (string k in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "WS_PROXY", "WSS_PROXY" })
            p.EnvironmentVariables[k] = ProxyUrl;
        if (mixed)
            p.EnvironmentVariables["ALL_PROXY"] = "socks5://" + Address;
        p.EnvironmentVariables["NO_PROXY"] = "localhost,127.0.0.1,::1";
        p.EnvironmentVariables["NODE_USE_ENV_PROXY"] = "1";
        return p;
    }
    static string Failure(Exception e)
    {
        var ex = e.GetBaseException();
        var win = ex as Win32Exception;
        return ex.Message + " (" +
               (win != null ? win.NativeErrorCode.ToString() : "0x" + ex.HResult.ToString("X8")) + ")";
    }

    static bool WindowOpen(string file)
    {
        if (string.IsNullOrEmpty(file))
            return false;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))
            using (p)
            try
            {
                if (p.MainWindowHandle != IntPtr.Zero &&
                    string.Equals(p.MainModule.FileName, file, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch
            {
            }
        return false;
    }
    async Task<bool> Observe(int i, string route, Process p, bool existing)
    {
        Log(names[i] + " · " + route + (p == null ? "" : " · PID " + p.Id));
        int? code = null;
        for (int n = 0; n < 40; n++)
        {
            await Task.Delay(300);
            if (p != null && p.HasExited)
                code = p.ExitCode;
            if (existing && n < 3)
                continue;
            if (existing && code.HasValue && code.Value != 0)
                break;
            if (i == 0 && !existing && Alive(paths[0]) && DebugListening(paths[0]))
            {
                Log("Antigravity · " + route + " · 本机调试端口已监听，插件状态请在应用内确认");
                return true;
            }
            if (WindowOpen(paths[i]))
            {
                Log(names[i] + " · " + route +
                    (existing ? " · 已有实例，需退出后才能更改代理" : " · 窗口已打开"));
                return true;
            }
            if (code.HasValue && code.Value != 0 && !Alive(paths[i]))
                break;
        }
        Log(names[i] + " · " + route + (code.HasValue ? " · 进程退出 " + code : " · 未检测到可见窗口"));
        return false;
    }

    async Task StartNative(int i, bool existing)
    {
        string file = paths[i];
        bool store =
            i == 1 && file.IndexOf(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) >= 0;
        if (store)
        {
            string alias = Join(local, @"Microsoft\WindowsApps\chatgpt-desktop.exe");
            var info = Prepare(alias, proxy[i], true);
            try
            {
                using (var child = Process.Start(info))
                {
                    if (await Observe(i, "商店执行别名", child, existing))
                        return;
                }
            }
            catch (Exception e)
            {
                Log("Codex · 别名启动失败 · " + Failure(e));
            }
            var manager = (IActivation) new ActivationManager();
            try
            {
                uint pid;
                int hr =
                    manager.ActivateApplication("OpenAI.Codex_2p2nqsd0c76g0!App", info.Arguments, 0, out pid);
                if (hr < 0)
                    Marshal.ThrowExceptionForHR(hr);
                await Observe(i, "Windows 应用激活 · PID " + pid + (proxy[i] ? " · 仅窗口参数" : ""), null,
                              existing);
            }
            finally
            {
                Marshal.ReleaseComObject(manager);
            }
            return;
        }
        var normal = Prepare(file, proxy[i], i != 2);
        normal.WorkingDirectory = Path.GetDirectoryName(file);
        using (var child = Process.Start(normal))
        {
            bool ok = await Observe(i,
                                    !proxy[i] ? "普通启动"
                                    : i == 2  ? "原生客户端 · 仅环境变量"
                                              : "进程代理",
                                    child, existing);
            if (!ok && i == 2)
                Log("Gemini 原生窗口未就绪，可选择「代理网页版」。");
        }
    }

    void WebGemini()
    {
        string browser = First(Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                    @"Microsoft\Edge\Application\msedge.exe"),
                               Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                    @"Microsoft\Edge\Application\msedge.exe"),
                               Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                    @"Google\Chrome\Application\chrome.exe"),
                               Join(local, @"Google\Chrome\Application\chrome.exe"));
        if (browser == null)
            throw new Exception("未找到 Edge 或 Chrome");
        var web = Prepare(browser, true, true);
        string profileKey = "GeminiWeb-" + (socks ? "socks" : "http") + port;
        string profile = Join(root, profileKey);
        if (!Directory.Exists(profile) && Directory.Exists(Join(legacyRoot, profileKey)))
            profile = Join(legacyRoot, profileKey);
        web.Arguments += " --no-first-run --no-default-browser-check --disable-quic --user-data-dir=\"" +
                         profile + "\" --app=https://gemini.google.com/app";
        using (var p = Process.Start(web))
            Log("Gemini · 已请求独立浏览器窗口 · " + ProxyUrl + " · 浏览器使用独立登录状态");
    }

    // IPv4 TCP table: remote proxy connections or a local loopback listener.
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass,
                                           int reserved);
    static HashSet<int> Connections(int port, bool listener = false)
    {
        int bytes = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref bytes, false, 2, 5, 0);
        var ids = new HashSet<int>();
        var memory = Marshal.AllocHGlobal(bytes + 4096);
        try
        {
            bytes += 4096;
            if (GetExtendedTcpTable(memory, ref bytes, false, 2, 5, 0) != 0)
                return null;
            int count = Marshal.ReadInt32(memory);
            for (int r = 0; r < count && 4 + (r + 1) * 24 <= bytes; r++)
            {
                int off = 4 + r * 24;
                int address = off + (listener ? 4 : 12);
                if (Marshal.ReadInt32(memory, off) == (listener ? 2 : 5) &&
                    Marshal.ReadInt32(memory, address) == 0x0100007F &&
                    (Marshal.ReadByte(memory, address + 4) * 256 + Marshal.ReadByte(memory, address + 5)) == port)
                    ids.Add(Marshal.ReadInt32(memory, off + 20));
            }
            return ids;
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }
    static bool Connected(string path, HashSet<int> ids)
    {
        if (ids == null || string.IsNullOrEmpty(path))
            return false;
        foreach (int id in ids)
            try
            {
                using (var p = Process.GetProcessById(id))
                {
                    if (string.Equals(p.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch
            {
            }
        return false;
    }
}
