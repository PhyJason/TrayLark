// Test fixture only. Records arguments, the working directory and pass/fail bits.
// It does not start other programs or listen on any port.
using System;
using System.IO;
using System.Linq;
using System.Text;

class Receiver
{
    static void Main(string[] args)
    {
        string here = AppDomain.CurrentDomain.BaseDirectory;
        string[] result = {
            Environment.CurrentDirectory,
            Environment.GetEnvironmentVariable("HTTP_PROXY") == "http://127.0.0.1:17891" ? "http" : "other",
            Environment.GetEnvironmentVariable("ALL_PROXY") == "socks5://127.0.0.1:17891" ? "socks" : "other",
            Environment.GetEnvironmentVariable("TRAYLARK_AGY_LINK") == null ? "clean" : "leaked"
        };
        File.WriteAllLines(Path.Combine(here, args.Contains("--second") ? "second.txt" : "first.txt"),
                           result.Concat(args), new UTF8Encoding(true));
    }
}
