// Compile this partial class into a separate smoke-test runner, never into the distributed EXE.
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

class Smoke
{
    [STAThread]
    public static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async delegate
        {
            try { await TrayLark.SmokeTest(); app.Shutdown(0); }
            catch (Exception e) { Console.Error.WriteLine(e); app.Shutdown(1); }
        };
        return app.Run();
    }
}

partial class TrayLark
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLinkObject { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        [PreserveSig]
        int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity,
                    IntPtr findData, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int capacity);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int capacity);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int cmd);
        void SetShowCmd(int cmd);
        void GetIconLocation(IntPtr path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    static void Verify(bool ok, string note)
    {
        if (!ok) throw new Exception("FAIL: " + note);
        Console.WriteLine("PASS: " + note);
    }
    static void ExpectFailure(Action a, string note)
    {
        try { a(); }
        catch (ArgumentException) { Verify(true, note); return; }
        catch (IOException) { Verify(true, note); return; }
        throw new Exception("FAIL: " + note);
    }
    static void Click(Button b)
    {
        Verify(b.IsEnabled, "button enabled: " + b.Content);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    internal static async Task SmokeTest()
    {
        self = Path.GetFullPath(@"build\TrayLark.exe");
        root = Path.GetFullPath(@"build\tests\fixture " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        config = Join(root, "settings-v3.xml");
        link = Join(root, "Test startup.lnk");
        legacyRoot = Directory.CreateDirectory(Join(root, "legacy")).FullName;
        string oldConfig = Join(legacyRoot, "settings-v3.xml");
        string oldXml = "<Trio port='19321'><Antigravity proxy='false' extra='--example'/></Trio>";
        File.WriteAllText(oldConfig, oldXml);
        var migrated = new TrayLark();
        migrated.Load();
        Verify(migrated.port == 19321 && !migrated.proxy[0] && migrated.agyExtra == "--example",
               "Trio settings are read without modifying the original");
        Verify(!File.Exists(config), "read-only migration until first save");
        CreateDesktopLink(root);
        CreateDesktopLink(root);
        Verify(ShellLink.Read(Join(root, "TrayLark.lnk")).Target == self, "desktop shortcut in temporary folder");
        string sampleFile = Join(legacyRoot, "Trio Launcher.lnk");
        string originalSelf = self;
        self = Join(legacyRoot, "Trio.exe");
        File.Copy(originalSelf, self);
        WriteLauncherLink(sampleFile, "--startup");
        self = originalSelf;
        Verify(StartupPath(legacyRoot) == sampleFile, "recognize existing startup shortcut");
        Verify(StartupPath(root) == Join(root, "TrayLark.lnk"), "fresh TrayLark startup shortcut");
        string receiver = Join(root, "Antigravity.exe");
        File.Copy(@"build\tests\Receiver.exe", receiver);
        string dir = Directory.CreateDirectory(Join(root, "起始 位置")).FullName;
        string test = Join(root, "反重力 sample.lnk");
        // WScript.Shell loses Unicode paths on non-Chinese Windows runners.
        var lnk = (IShellLinkW)new ShellLinkObject();
        lnk.SetPath(receiver);
        lnk.SetWorkingDirectory(dir);
        lnk.SetArguments("--remote-debugging-port=0 --remote-debugging-address=127.0.0.1 \"two words\"");
        ((IPersistFile)lnk).Save(test, true);
        byte[] before = File.ReadAllBytes(test);
        var entry = ReadAgy(test);
        Verify(entry.Target == receiver && entry.Directory == dir, "Unicode link target and Start in");
        Verify(CheckArgs(entry, "", true), "original capsule argument");
        ExpectFailure(() => CheckArgs(entry, "--remote-debugging-port=0", true), "duplicate debug port blocked");
        ExpectFailure(() => CheckArgs(entry, "--no-proxy-server", true), "proxy conflict blocked");
        ExpectFailure(() => CheckArgs(entry, "--title=\"broken", true), "unclosed quote blocked");
        ExpectFailure(() => ReadAgy(self), "wrong target blocked");
        ExpectFailure(() => ReadAgy(Join(root,"missing.lnk")), "missing manual link blocked");
        var t = new TrayLark();
        t.Init();
        await t.Resolve();
        Click(t.Btn("Prefs"));
        var v = (FrameworkElement)t.w.Content;
        v.Measure(new Size(960,734));
        v.Arrange(new Rect(0,0,960,734));
        v.UpdateLayout();
        Console.WriteLine("Auto: " + t.source[0].Text + " / " + t.Txt("EntryState").Text);
        Verify(t.fields[0].AllowDrop && t.fields[0].ActualHeight > 0, "shortcut path accepts drop");
        Verify(t.Get<TextBox>("AgyArgs").ActualWidth > 200, "argument box visible");
        t.fields[0].Text = "\"" + test + "\"";
        Verify(t.Txt("EntryArgs").Text == entry.Arguments, "settings show original arguments");
        t.Get<TextBox>("AgyArgs").Text = "--remote-debugging-port=0";
        await t.Save();
        Verify(t.Txt("Warn").Text.Contains("重复") && !File.Exists(config), "duplicate prevents save");
        Click(t.Btn("ClearArgs"));
        Verify(t.Get<TextBox>("AgyArgs").Text == "", "clear additional arguments only");
        t.Get<TextBox>("AgyArgs").Text = "--title=\"中文 空格\"";
        t.Get<TextBox>("Port").Text = "17891";
        await t.Save();
        Verify(t.manual[0] == test && t.paths[0] == receiver && File.Exists(config), "save link; watch real target");
        Verify(File.ReadAllText(oldConfig) == oldXml, "legacy settings retained after saving");
        var copy = new TrayLark();
        copy.Load();
        Verify(copy.manual[0] == test && copy.agyExtra == t.agyExtra && copy.port == 17891, "settings roundtrip");
        Verify(t.AgySource == test && t.paths[0] == receiver, "only use test executable");
        string inherited = Environment.GetEnvironmentVariable("HTTP_PROXY");
        await t.Run(0);
        if (!File.Exists(Join(root,"first.txt"))) throw new Exception(t.Get<TextBox>("Logs").Text);
        var result = File.ReadAllLines(Join(root, "first.txt"));
        Verify(result[0] == dir && result[1] == "http" && result[2] == "socks" && result[3] == "clean",
               "shortcut working directory, isolated mixed proxy, no helper variables");
        Verify(result.Skip(4).SequenceEqual(new[] { "--remote-debugging-port=0",
            "--remote-debugging-address=127.0.0.1", "two words", "--title=中文 空格",
            "--proxy-server=http://127.0.0.1:17891", "--proxy-bypass-list=localhost;127.0.0.1;[::1]" }),
            "original + extra + proxy arguments in order, no duplicates");
        Verify(inherited == Environment.GetEnvironmentVariable("HTTP_PROXY"), "parent environment unchanged");
        Verify(File.ReadAllBytes(test).SequenceEqual(before), "source .lnk byte-for-byte unchanged");
        t.proxy[0] = false;
        t.agyExtra = "--second";
        lnk.SetArguments("--changed");
        ((IPersistFile)lnk).Save(test, true);
        Marshal.FinalReleaseComObject(lnk);
        await t.Run(0);
        if (!File.Exists(Join(root,"second.txt"))) throw new Exception(t.Get<TextBox>("Logs").Text);
        result = File.ReadAllLines(Join(root, "second.txt"));
        Verify(result.Skip(4).SequenceEqual(new[] { "--changed", "--second" }),
               "reread link on launch and omit proxy flags when off");
        Click(t.Btn("Help"));
        Verify(t.Get<StackPanel>("Guide").Visibility == Visibility.Visible, "guide opens");
        Click(t.Btn("Back"));
        Verify(t.Get<Grid>("Overlay").Visibility == Visibility.Collapsed, "back closes overlay");
    }
}
