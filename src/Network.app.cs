using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Linq;
using System.Globalization;

partial class TrayLark
{
    // Use the OS curl client with an explicit loopback proxy and no user curlrc.
    static Task<string> Request(string url, string proxyUrl, bool head)
    {
        return Task.Run(
            () =>
            {
                string exe = Path.Combine(Environment.SystemDirectory, "curl.exe");
                if (!File.Exists(exe))
                    throw new Exception("当前 Windows 缺少系统 curl.exe");
                var info = new ProcessStartInfo(exe) {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8,
                    Arguments =
                        "-q -sS --proxy " + proxyUrl.Replace("socks5://", "socks5h://") +
                        " --noproxy \"\" --connect-timeout 5 --max-time 9 --user-agent TrayLark/1.4 " +
                        (head ? "--head --output NUL --write-out \"%{http_code} %{time_starttransfer}\" "
                              : "--max-filesize 16384 ") +
                        url
                };
                using (var p = Process.Start(info))
                {
                    var output = p.StandardOutput.ReadToEndAsync();
                    var err = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(11500))
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch
                        {
                        }
                        throw new TimeoutException("超时");
                    }
                    if (p.ExitCode != 0)
                        throw new Exception("curl " + p.ExitCode + " · " + err.Result.Trim());
                    return output.Result.Trim();
                }
            });
    }
    static readonly string[] sites = { "GitHub", "Google", "OpenAI", "YouTube" };
    static readonly string[] targets = { "https://github.com/", "https://www.google.com/generate_204",
                                         "https://openai.com/", "https://www.youtube.com/" };
    async Task Latency()
    {
        var btn = Btn("Probe");
        btn.IsEnabled = false;
        btn.Content = "测量中…";
        string url = ProxyUrl;
        try
        {
            await Task.WhenAll(Enumerable.Range(0, 4).Select(
                async i =>
                {
                    var label = Txt("Time" + i);
                    label.Text = "…";
                    label.ToolTip = null;
                    try
                    {
                        var r = (await Request(targets[i], url, true)).Split(' ');
                        if (url != ProxyUrl)
                            return;
                        if (r.Length != 2 || r[0] == "000" || r[0] == "407")
                            throw new Exception("站点未响应");
                        var ms =
                            Math.Max(1, Math.Round(double.Parse(r[1], CultureInfo.InvariantCulture) * 1000));
                        label.Text = ms + " ms";
                        label.ToolTip = targets[i] + " · HTTP " + r[0];
                        Log(sites[i] + " · " + label.Text + " · HTTP " + r[0]);
                    }
                    catch (Exception ex)
                    {
                        if (url == ProxyUrl)
                        {
                            label.Text = "未响应";
                            label.ToolTip = ex.Message;
                            Log(sites[i] + " · " + ex.Message);
                        }
                    }
                }));
        }
        finally
        {
            btn.IsEnabled = true;
            btn.Content = "测延迟";
        }
    }
    static string Field(string s, string key)
    {
        return Regex.Match(s, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
    }
    async Task Lookup()
    {
        var btn = Btn("IpBtn");
        btn.IsEnabled = false;
        var addr = ProxyUrl;
        var t = Txt("Ip");
        t.Text = "正在查询…";
        t.ToolTip = null;
        try
        {
            string ip = "", area = "";
            try
            {
                var s = await Request("https://ipwho.is/?fields=ip,city,country,success", addr, false);
                ip = Field(s, "ip");
                area = (Field(s, "country") + " " + Field(s, "city")).Trim();
                if (string.IsNullOrEmpty(ip))
                    throw new Exception();
            }
            catch
            {
                ip = "";
            }
            if (string.IsNullOrEmpty(ip))
            {
                var s = await Request("https://www.cloudflare.com/cdn-cgi/trace", addr, false);
                ip = Regex.Match(s, @"(?m)^ip=(.+)$").Groups[1].Value.Trim();
                area = Regex.Match(s, @"(?m)^loc=(.+)$").Groups[1].Value.Trim();
            }
            IPAddress parsed;
            if (!IPAddress.TryParse(ip, out parsed))
                throw new Exception("返回的 IP 无效");
            if (addr == ProxyUrl)
            {
                t.Text = ip + "   ·   " + area;
                t.ToolTip = t.Text;
                Log("出口查询完成。地区由 IP 服务估算，分流规则可能让不同站点使用不同出口。");
            }
        }
        catch (Exception e)
        {
            if (addr == ProxyUrl)
            {
                t.Text = "查询失败，请检查代理";
                Log("查询 IP 失败 · " + e.Message);
            }
        }
        finally
        {
            btn.IsEnabled = true;
        }
    }
}
