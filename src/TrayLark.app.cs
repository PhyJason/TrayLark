using System.Windows.Controls.Primitives;
using System.Runtime.InteropServices;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Diagnostics;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;
using System.Windows.Shapes;
using Path = System.IO.Path;
partial class TrayLark
{
    Window w;
    Forms.NotifyIcon tray;
    bool demo, ready;
    Button[] end = new Button[3];
    TextBlock[] source = new TextBlock[3];
    bool[] automatic = new bool[3];
    bool filling;
    TextBlock[] status = new TextBlock[3], result = new TextBlock[3], mode = new TextBlock[3];
    Image[] icons = new Image[3];
    Button[] launch = new Button[3];
    CheckBox[] toggles = new CheckBox[3];
    TextBox[] fields = new TextBox[3];
    T Get<T>(string key)
        where T : FrameworkElement
    {
        return (T)w.FindName(key);
    }
    Button Btn(string key)
    {
        return Get<Button>(key);
    }
    TextBlock Txt(string key)
    {
        return Get<TextBlock>(key);
    }
    static Brush Paint(string hex)
    {
        return (Brush) new BrushConverter().ConvertFromString(hex);
    }
    static Stream Resource(string name)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }
    static TextBlock Label(string s, double size, string color)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = Paint(color),
                               VerticalAlignment = VerticalAlignment.Center };
    }
    void Artwork()
    {
        var canvas = Get<Canvas>("Art");
        for (int x = 385; x < 870; x += 23)
            for (int y = 17; y < 190; y += 23)
            {
                var dot = new Ellipse { Width = 2, Height = 2, Fill = Paint("#357065"), Opacity = .6 };
                Canvas.SetLeft(dot, x);
                Canvas.SetTop(dot, y);
                canvas.Children.Add(dot);
            }
        for (int j = 0; j < 52; j++)
        {
            double t = j / 51.0;
            var curve = new Polyline { StrokeThickness = j % 10 == 0 ? 1.5 : .85, Opacity = .95 };
            var ink = new LinearGradientBrush();
            ink.StartPoint = new Point(0, 0);
            ink.EndPoint = new Point(1, 0);
            ink.GradientStops.Add(new GradientStop(Color.FromArgb(0, 64, 189, 161), 0));
            ink.GradientStops.Add(new GradientStop(Color.FromRgb(64, 189, 161), .34));
            ink.GradientStops.Add(
                new GradientStop(Color.FromRgb((byte)(215 - 120 * t), 248, (byte)(124 + 75 * t)), .74));
            ink.GradientStops.Add(new GradientStop(Color.FromArgb(35, 148, 244, 181), 1));
            curve.Stroke = ink;
            for (int x = 300; x <= 888; x += 2)
            {
                double z = (x - 300) / 588.0;
                double y = 103 + Math.Sin(7 * z - 1.5 + 2 * t) * (22 + 38 * z) +
                           Math.Cos(11 * z + 1.6 * t) * 14 + (t - .5) * 63 * Math.Sin(6 * z);
                curve.Points.Add(new Point(x, y));
            }
            canvas.Children.Add(curve);
        }
        canvas.Clip = new RectangleGeometry(new Rect(0, 0, 888, 194), 21, 21);
    }
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr h, int cmd);
    void Switch(int i)
    {
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(paths[i])))
            using (p)
            try
            {
                if (!string.Equals(p.MainModule.FileName, paths[i], StringComparison.OrdinalIgnoreCase))
                    continue;
                var h = p.MainWindowHandle;
                if (h == IntPtr.Zero)
                    continue;
                if (IsIconic(h))
                    ShowWindowAsync(h, 9);
                if (SetForegroundWindow(h))
                    return;
            }
            catch
            {
            }
        Log(names[i] + " 已运行，请从任务栏或托盘打开。");
    }
    void Card(int i)
    {
        var body = new StackPanel();
        var card = new Border { Background = Brushes.White,
                                CornerRadius = new CornerRadius(17),
                                BorderBrush = Paint("#DFE5DE"),
                                BorderThickness = new Thickness(1),
                                Margin = new Thickness(8, 0, 8, 0),
                                Padding = new Thickness(20),
                                Child = body };
        Get<UniformGrid>("Cards").Children.Add(card);
        var top = new Grid { Height = 44 };
        icons[i] = new Image { Width = 42, Height = 42, HorizontalAlignment = HorizontalAlignment.Left,
                               Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(icons[i], BitmapScalingMode.HighQuality);
        top.Children.Add(icons[i]);
        status[i] = Label("定位中", 12, "#657C71");
        status[i].HorizontalAlignment = HorizontalAlignment.Right;
        top.Children.Add(status[i]);
        body.Children.Add(top);
        var title = Label(names[i], 21, "#142E29");
        title.FontFamily = new FontFamily("Segoe UI");
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(0, 9, 0, 3);
        body.Children.Add(title);
        result[i] = Label(hosts[i], 12, "#687C73");
        body.Children.Add(result[i]);
        var row = new Grid { Margin = new Thickness(0, 15, 0, 14) };
        mode[i] = Label("独立代理", 13, "#374F46");
        row.Children.Add(mode[i]);
        var toggle = toggles[i] =
            new CheckBox { IsChecked = proxy[i], HorizontalAlignment = HorizontalAlignment.Right,
                           ToolTip = "仅影响下次新启动的进程。关闭后沿用系统网络。" };
        toggle.Click += delegate
        {
            proxy[i] = toggle.IsChecked == true;

            result[i].Text = hosts[i];
            SaveSafe();
            RefreshCards();
            Log(names[i] + " 下次启动" + (proxy[i] ? "使用独立代理" : "沿用系统网络"));
        };
        row.Children.Add(toggle);
        body.Children.Add(row);
        launch[i] = new Button { Content = "启动   ↗", Height = 40, Background = Paint("#E8F3EB") };
        launch[i].Click += async delegate
        {
            await Run(i);
        };
        launch[i].Padding = new Thickness(6, 0, 6, 0);
        var actions = new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        actions.Children.Add(launch[i]);
        end[i] = new Button { Content = "结束进程",
                              Height = 40,
                              Margin = new Thickness(8, 0, 0, 0),
                              Padding = new Thickness(5, 0, 5, 0),
                              Background = Paint("#FBEEEA"),
                              Foreground = Paint("#A13F30"),
                              IsEnabled = false };
        Grid.SetColumn(end[i], 1);
        actions.Children.Add(end[i]);
        body.Children.Add(actions);
        var extra = new Button { Height = 30, Margin = new Thickness(0, 7, 0, 0),
                                 Background = Brushes.Transparent, FontSize = 12,
                                 Content = i == 2   ? "代理网页版   ↗"
                                           : i == 1 ? "诊断启动入口"
                                                    : "快捷方式与启动参数   ↗" };
        extra.Click += async delegate
        {
            if (i == 0)
            {
                ConfigureEntry();
                return;
            }
            if (i == 1)
            {
                await RetryEntry(1);
                return;
            }
            try
            {
                WebGemini();
            }
            catch (Exception ex)
            {
                Log(Failure(ex));
            }
        };
        body.Children.Add(extra);
        end[i].Click += async delegate
        {
            if (busy || !ready)
                return;
            busy = true;
            RefreshCards();
            try
            {
                string target = paths[i];
                int failed = 0;
                int count = await Task.Run(() => Matched(i, target, true, out failed));
                Log(names[i] + " · 已结束 " + count + " 个进程" +
                    (failed > 0 ? "，失败 " + failed + " 个" : ""));
            }
            catch (Exception ex)
            {
                Log(ex.Message);
            }
            finally
            {
                busy = false;
                RefreshCards();
            }
            await Update();
        };
    }
    async Task RetryEntry(int i)
    {
        if (busy || !ready)
            return;
        if (!File.Exists(paths[i]))
        {
            Panel(false);
            return;
        }
        busy = true;
        RefreshCards();
        try
        {
            await StartNative(i, WindowOpen(paths[i]));
        }
        catch (Exception ex)
        {
            Log(names[i] + " · " + Failure(ex));
        }
        finally
        {
            busy = false;
            RefreshCards();
        }
        await Update();
    }
    void Init()
    {
        w = (Window)XamlReader.Load(Resource("Main.xaml"));
        if (!demo)
        {
            double scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width - 12) / 960,
                                                (SystemParameters.WorkArea.Height - 12) / 734));
            w.Width = 960 * scale;
            w.Height = 734 * scale;
        }
        var logo = BitmapFrame.Create(Resource("logo"));
        w.Icon = logo;
        Get<Image>("Brand").Source = logo;
        Artwork();
        for (int i = 0; i < 3; i++)
            Card(i);
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 5) };
            var title = new StackPanel { Width = 103, VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(Label(names[i], 13, "#28443F"));
            source[i] = Label("自动", 11, "#008260");
            title.Children.Add(source[i]);
            row.Children.Add(title);
            var pick = new Button { Content = "浏览", Height = 36, Padding = new Thickness(12, 0, 12, 0),
                                    Margin = new Thickness(7, 0, 0, 0) };
            pick.Click += delegate
            {
                var dialog = new Microsoft.Win32.OpenFileDialog {
                    Filter = k == 0 ? "反重力启动项|*.lnk;*.exe|Windows 快捷方式|*.lnk|应用|*.exe" : "Windows 应用|*.exe",
                    DereferenceLinks = k != 0
                };
                if (k == 0) dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (dialog.ShowDialog(w) == true)
                {
                    fields[k].Text = dialog.FileName;
                    automatic[k] = false;
                    source[k].Text = IsLink(dialog.FileName) ? "手动 · 快捷方式" : "手动指定";
                    if (k == 0) PreviewEntry();
                }
            };
            DockPanel.SetDock(pick, Dock.Right);
            row.Children.Add(pick);
            var reset = new Button { Content = "自动", Height = 36, Padding = new Thickness(12, 0, 12, 0),
                                     Margin = new Thickness(7, 0, 0, 0) };
            reset.Click += async delegate
            {
                reset.IsEnabled = false;
                source[k].Text = "查找中";
                try
                {
                    var found = await Task.Run(() => Find(k));
                    Fill(k, null, found, true);
                }
                finally
                {
                    reset.IsEnabled = true;
                }
            };
            DockPanel.SetDock(reset, Dock.Right);
            row.Children.Add(reset);
            fields[i] = new TextBox { FontSize = 12, Height = 55, TextWrapping = TextWrapping.Wrap,
                                      VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            fields[i].TextChanged += delegate
            {
                if (filling)
                    return;
                automatic[k] = string.IsNullOrWhiteSpace(fields[k].Text);
                source[k].Text = automatic[k] ? "自动" : IsLink(ExpandPath(fields[k].Text)) ? "手动 · 快捷方式" : "手动指定";
                fields[k].ToolTip = fields[k].Text;
                if (k == 0)
                {
                    if (automatic[k]) autoAgyDraft = detected[0];
                    PreviewEntry();
                }
            };
            row.Children.Add(fields[i]);
            if (i == 0)
                EnableDrop(fields[i]);
            Get<StackPanel>(i == 0 ? "AgyFile" : "Files").Children.Add(row);
        }
        Get<TextBox>("AgyArgs").TextChanged += delegate { PreviewEntry(); };
        Btn("ClearArgs").Click += delegate { Get<TextBox>("AgyArgs").Clear(); };
        Btn("IpBtn").Click += async delegate
        {
            await Lookup();
        };
        Btn("Edit").Click += delegate
        {
            Panel(false);
        };
        Btn("Help").Click += delegate
        {
            Panel(true);
            Get<TextBox>("Logs").Visibility = Visibility.Collapsed;
            Get<StackPanel>("Guide").Visibility = Visibility.Visible;
            Txt("Heading").Text = "使用教程";
        };
        Btn("Min").Click += delegate
        {
            w.WindowState = WindowState.Minimized;
        };
        Btn("Hide").Click += delegate
        {
            w.Hide();
        };
        Get<Grid>("Bar").MouseLeftButtonDown += (s, e) =>
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                w.DragMove();
        };
        Btn("Probe").Click += async delegate
        {
            await Latency();
        };
        Btn("Prefs").Click += delegate
        {
            Panel(false);
        };
        Btn("History").Click += delegate
        {
            Panel(true);
        };
        Btn("Back").Click += delegate
        {
            Get<Grid>("Overlay").Visibility = Visibility.Collapsed;
        };
        w.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape)
                Get<Grid>("Overlay").Visibility = Visibility.Collapsed;
        };
        Btn("DesktopLink").Click += delegate
        {
            try
            {
                CreateDesktopLink(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                Btn("DesktopLink").Content = "桌面入口已就绪  ✓";
                Txt("Warn").Text = "";
                Log("桌面入口 TrayLark.lnk 已就绪。");
            }
            catch (Exception ex) { Txt("Warn").Text = ex.Message; }
        };
        Btn("Save").Click += async delegate
        {
            await Save();
        };
        Log("选择应用单独启动。代理开关在下次启动时生效。");
    }
    string autoAgyDraft;
    void Fill(int i, string custom, string found = null, bool rescanned = false)
    {
        filling = true;
        automatic[i] = string.IsNullOrEmpty(custom);
        string current = rescanned ? found : detected[i];
        string f = automatic[i] ? current : custom;
        if (i == 0) autoAgyDraft = current;
        source[i].Text = !automatic[i]             ? "手动指定"
                         : !ready                  ? "正在识别"
                         : string.IsNullOrEmpty(f) ? "未找到"
                                                   : "自动识别";
        if (i == 0 && IsLink(f))
            source[i].Text = automatic[i] ? "自动 · 快捷方式" : "手动 · 快捷方式";
        fields[i].Text = f ?? (ready ? "未安装或未找到，可点「浏览」指定" : "正在查找…");
        fields[i].ToolTip = fields[i].Text;
        fields[i].Select(0, 0);
        fields[i].ScrollToHome();
        filling = false;
        if (i == 0) PreviewEntry();
    }
    void Panel(bool logs)
    {
        Get<StackPanel>("Guide").Visibility = Visibility.Collapsed;
        Get<Grid>("Overlay").Visibility = Visibility.Visible;
        Get<StackPanel>("Settings").Visibility = logs ? Visibility.Collapsed : Visibility.Visible;
        Get<TextBox>("Logs").Visibility = logs ? Visibility.Visible : Visibility.Collapsed;
        Txt("Heading").Text = logs ? "活动记录 · 本次会话" : "启动设置";
        if (logs)
            return;
        Txt("Warn").Text = "";
        Btn("DesktopLink").Content = "创建 TrayLark 桌面快捷方式";
        Get<TextBox>("Port").Text = port.ToString();
        Get<ComboBox>("Scheme").SelectedIndex = socks ? 2 : mixed ? 0 : 1;
        Get<TextBox>("AgyArgs").Text = agyExtra;
        for (int i = 0; i < 3; i++)
            Fill(i, manual[i]);
        Get<CheckBox>("Boot").IsChecked = !demo && File.Exists(link);
    }
    void SaveSafe()
    {
        try
        {
            Persist();
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "无法保存配置");
        }
    }
    async Task Save()
    {
        try
        {
            int n;
            if (!int.TryParse(Get<TextBox>("Port").Text, out n) || n < 1 || n > 65535)
                throw new Exception("端口范围为 1 至 65535。");
            var list = fields.Select((f, i) => automatic[i] ? "" : ExpandPath(f.Text)).ToArray();
            string extra = Get<TextBox>("AgyArgs").Text.Trim();
            string agy = automatic[0] ? autoAgyDraft : list[0];
            if (!string.IsNullOrEmpty(agy) && (!automatic[0] || extra.Length > 0))
                CheckArgs(ReadAgy(agy), extra, proxy[0]);
            else if (string.IsNullOrEmpty(agy) && extra.Length > 0)
                throw new ArgumentException("请先选择反重力快捷方式，再填写追加参数。");
            for (int i = 0; i < 3; i++)
            {
                string f = list[i];
                if (f == "")
                    continue;
                if (!Path.IsPathRooted(f) || !File.Exists(f) ||
                    !(f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || (i == 0 && IsLink(f))))
                    throw new Exception(names[i] + " 路径无效，请重新选择或点击自动。");
                list[i] = Path.GetFullPath(f);
            }
            bool boot = Get<CheckBox>("Boot").IsChecked == true;
            if (boot || File.Exists(link))
                Startup(boot);
            int scheme = Get<ComboBox>("Scheme").SelectedIndex;
            bool useSocks = scheme == 2;
            mixed = scheme == 0;
            if (port != n || socks != useSocks)
            {
                Txt("Ip").Text = "点击查询出口地址与地区";
                Txt("Ip").ToolTip = null;
                for (int k = 0; k < 4; k++)
                {
                    Txt("Time" + k).Text = "— ms";
                    Txt("Time" + k).ToolTip = null;
                }
            }
            port = n;
            socks = useSocks;
            manual = list;
            agyExtra = extra;
            Persist();
            Get<Grid>("Overlay").Visibility = Visibility.Collapsed;
            await Resolve();
            Log("设置已保存。更改将在下次启动应用时生效。");
        }
        catch (Exception e)
        {
            Txt("Warn").Text = e.Message;
        }
    }
    void Log(string msg)
    {
        Txt("Note").Text = msg;
        Txt("Note").ToolTip = msg;
        var box = Get<TextBox>("Logs");
        box.Text = (DateTime.Now.ToString("HH:mm:ss") + "    " + msg + Environment.NewLine + box.Text);
        if (box.Text.Length > 16000)
            box.Text = box.Text.Substring(0, 15000);
    }

    async Task Resolve()
    {
        ready = false;
        RefreshCards();
        Txt("Endpoint").Text = Address;
        Txt("Protocol").Text = socks ? "  /  SOCKS5" : mixed ? "  /  MIXED" : "  /  HTTP";
        detected = await Task.Run(() => Enumerable.Range(0, 3).Select(Find).ToArray());
        paths = Enumerable.Range(0, 3)
                    .Select(i => string.IsNullOrEmpty(manual[i]) ? detected[i] : manual[i])
                    .ToArray();
        if (!string.IsNullOrEmpty(AgySource))
        {
            try { paths[0] = ReadAgy(AgySource).Target; }
            catch (Exception ex)
            {
                paths[0] = null;
                Log("Antigravity · " + ex.Message);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            icons[i].Source = w.Icon;
            if (File.Exists(paths[i]))
                try
                {
                    using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(paths[i])) icons[i].Source =
                        System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
                catch
                {
                }
            icons[i].ToolTip = i == 0 && IsLink(AgySource) ? AgySource : paths[i] ?? "请在设置中选择应用";
        }
        ready = true;
        if (Get<Grid>("Overlay").Visibility == Visibility.Visible &&
            Get<StackPanel>("Settings").Visibility == Visibility.Visible)
            for (int i = 0; i < 3; i++)
                if (automatic[i])
                    Fill(i, null);
        RefreshCards();
        await Update();
    }
    void RefreshCards()
    {

        Btn("Prefs").IsEnabled = true;
        Btn("Save").IsEnabled = ready && !busy;

        Txt("Count").Text = "独立代理已开启   " + proxy.Count(b => b) + " / 3";
        for (int i = 0; i < 3; i++)
        {
            mode[i].Text = proxy[i] ? "独立代理" : "系统网络";
            toggles[i].IsEnabled = !busy && ready;
            launch[i].IsEnabled = ready && !busy;
            if (busy || !ready)
                end[i].IsEnabled = false;
        }
    }
    bool updating;
    async Task Update()
    {
        if (updating)
            return;
        updating = true;
        try
        {
            bool ok = demo || await Listening(port);
            Txt("State").Text = ok ? "本地端口可用" : "本地端口未响应";
            Get<Ellipse>("Led").Fill = Paint(ok ? "#D6FB85" : "#FFB778");
            var established = demo ? null : Connections(port);
            for (int i = 0; i < 3; i++)
            {
                bool found = demo || File.Exists(paths[i]);
                bool running = demo ? i != 2 : Alive(paths[i]);
                if (!demo)
                {
                    bool seen = running && Connected(paths[i], established);
                    result[i].Text = !running              ? (i == 2 ? "原生版 · 仅环境变量" : hosts[i])
                                     : seen                ? "已连接本机代理 · " + port
                                     : established == null ? "连接状态不可读"
                                                           : "暂未观察到代理连接";
                    result[i].Foreground = Paint(seen ? "#007F5D" : "#687C73");
                    result[i].ToolTip = "仅统计桌面主程序及其同路径进程当前到所选端口的 TCP 连接";
                }
                int ignored;
                int count = demo ? (running ? 5 : 0) : Matched(i, paths[i], false, out ignored);
                end[i].IsEnabled = ready && !busy && count > 0;
                status[i].Text = running     ? "●  运行中 · " + count
                                 : count > 0 ? "后台 · " + count
                                 : found     ? "○  未启动"
                                             : "未找到应用";
                status[i].Foreground = Paint(running ? "#007F5D" : found ? "#657770" : "#AC5421");
                launch[i].Content = running ? "切换到窗口   ↗" : found ? "启动   ↗" : "定位应用   ↗";
                launch[i].IsEnabled = ready && !busy;
            }
        }
        finally
        {
            updating = false;
        }
    }
    async Task Run(int i)
    {
        if (!ready || busy)
            return;
        ShellLink agy = null;
        if (i == 0)
        {
            try
            {
                if (string.IsNullOrEmpty(manual[0]))
                {
                    string next = FindAgy();
                    if (IsLink(detected[0]) && !IsLink(next))
                        throw new IOException("原快捷方式已移除，请确认新启动项。");
                    detected[0] = next;
                }
                agy = ReadAgy(AgySource);
                paths[0] = agy.Target;
            }
            catch (Exception ex)
            {
                ConfigureEntry();
                Txt("Warn").Text = ex.Message;
                return;
            }
        }
        if (!File.Exists(paths[i]))
        {
            Show();
            Panel(false);
            fields[i].Focus();
            return;
        }
        if (Alive(paths[i]))
        {
            Switch(i);
            if (i == 0)
                Log(DebugListening(paths[0]) ? "反重力已运行 · 本机调试端口已监听 · 未重启" :
                    "反重力已运行 · 未确认本机调试端口。保存工作并完全退出反重力后，再从这里启动。");
            return;
        }
        busy = true;
        RefreshCards();
        try
        {
            if (i == 0)
                await StartAgy(AgySource, agy);
            else
                await StartNative(i, false);
        }
        catch (Exception e)
        {
            Log(names[i] + " · " + Failure(e));
        }
        finally
        {
            busy = false;
            RefreshCards();
        }
        await Update();
    }
    void Show()
    {
        w.Show();
        w.WindowState = WindowState.Normal;
        w.Activate();
    }
    bool exiting;
    void Tray()
    {
        tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(Resource("logo")),
                                      Text = "TrayLark · 应用启动器" };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开 TrayLark", null, delegate { Show(); });

        for (int i = 0; i < 3; i++)
        {
            int key = i;
            menu.Items.Add(names[i], null, async delegate { await Run(key); });
        }
        menu.Items.Add("退出 TrayLark", null, delegate {
            exiting = true;
            Application.Current.Shutdown();
        });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate
        {
            Show();
        };
        tray.Visible = true;
        Application.Current.Exit += delegate
        {
            tray.Dispose();
        };
    }
    async Task Start(bool boot)
    {
        await Resolve();
        var poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        poll.Tick += async delegate
        {
            await Update();
        };
        poll.Start();
    }
    void Poster(string output)
    {
        demo = true;
        ready = true;
        for (int i = 0; i < 3; i++)
        {
            paths[i] = null;
            detected[i] = new[] {
                @"C:\Users\User\Desktop\Antigravity.lnk",
                @"C:\Program " +
                    @"Files\WindowsApps\OpenAI.Codex_26.1212.4238.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe",
                @"C:\Users\User\AppData\Local\Google\Gemini\app-1.26.0\Gemini.exe"
            }[i];
            // Show the same preview on machines with or without the three clients installed.
            var tile = new Border {
                Width = 42, Height = 42, CornerRadius = new CornerRadius(12),
                Background = Paint(new[] { "#176DC9", "#123E36", "#6856CF" }[i]),
                Child = new TextBlock { Text = names[i].Substring(0, 1), FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 23, Foreground = Brushes.White, FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }
            };
            tile.Measure(new Size(42, 42));
            tile.Arrange(new Rect(0, 0, 42, 42));
            tile.UpdateLayout();
            var avatar = new RenderTargetBitmap(84, 84, 192, 192, PixelFormats.Pbgra32);
            avatar.Render(tile);
            icons[i].Source = avatar;
        }
        RefreshCards();
        Update().GetAwaiter().GetResult();
        if (output.EndsWith("settings.png"))
            Panel(false);
        else if (output.EndsWith("guide.png"))
            Btn("Help").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var v = (FrameworkElement)w.Content;
        v.Measure(new Size(960, 734));
        v.Arrange(new Rect(0, 0, 960, 734));
        v.UpdateLayout();
        var bmp = new RenderTargetBitmap(1440, 1101, 144, 144, PixelFormats.Pbgra32);
        bmp.Render(v);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(output)) png.Save(f);
    }
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == Helper)
            return OpenLink();
        bool art = args.Length == 2 && args[0] == "--poster";
        try
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var t = new TrayLark();
            if (art)
            {
                t.demo = true;
                t.Init();
                t.Poster(args[1]);
                return 0;
            }
            bool first;
            using (var gate =
                       new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset,
                                                            @"Local\TrayLark_Launcher_Window", out first))
            {
                if (!first)
                {
                    gate.Set();
                    return 0;
                }
                t.Load();
                t.Init();
                t.Tray();
                var watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
                watch.Tick += delegate
                {
                    if (gate.WaitOne(0))
                        t.Show();
                };
                watch.Start();
                t.w.Closing += (s, e) =>
                {
                    if (!app.Dispatcher.HasShutdownStarted && t.tray.Visible && !t.exiting)
                    {
                        e.Cancel = true;
                        t.w.Hide();
                    }
                };
                bool boot = args.Contains("--startup");
                app.Startup += async delegate
                {
                    if (!boot)
                        t.Show();
                    await t.Start(boot);
                };
                app.Run();
                return 0;
            }
        }
        catch (Exception ex)
        {
            if (art)
                File.WriteAllText(args[1] + ".error", ex.ToString());
            else
                MessageBox.Show(ex.Message, "TrayLark");
            return 1;
        }
    }
}
