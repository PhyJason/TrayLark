using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

// Read .lnk files via the Unicode shell interface. Open read-only, never Resolve or Save the user's file.
internal sealed class ShellLink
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
    }

    internal string Target, Arguments, Directory;

    internal static ShellLink Read(string file)
    {
        var obj = new ShellLinkObject();
        try
        {
            ((IPersistFile)obj).Load(file, 0);
            var link = (IShellLinkW)obj;
            var buf = new StringBuilder(32768);
            const uint SLGP_RAWPATH = 4;
            int hr = link.GetPath(buf, buf.Capacity, IntPtr.Zero, SLGP_RAWPATH);
            if (hr != 0 || buf.Length == 0)
            {
                buf.Clear();
                Marshal.ThrowExceptionForHR(link.GetPath(buf, buf.Capacity, IntPtr.Zero, 0));
            }
            var entry = new ShellLink { Target = Environment.ExpandEnvironmentVariables(buf.ToString()) };
            if (string.IsNullOrWhiteSpace(entry.Target))
                entry.Target = LocalTarget(file);
            buf.Clear();
            link.GetArguments(buf, buf.Capacity);
            entry.Arguments = buf.ToString();
            buf.Clear();
            link.GetWorkingDirectory(buf, buf.Capacity);
            entry.Directory = Environment.ExpandEnvironmentVariables(buf.ToString());
            return entry;
        }
        finally
        {
            Marshal.FinalReleaseComObject(obj);
        }
    }

    // Some shell profiles cannot translate a user's PIDL. Read only the local path in
    // the LinkInfo block, never guess the executable from the icon or working folder.
    static string LocalTarget(string path)
    {
        using (var f = File.OpenRead(path))
        using (var r = new BinaryReader(f))
        {
            if (r.ReadUInt32() != 0x4c || new Guid(r.ReadBytes(16)) != typeof(ShellLinkObject).GUID)
                return "";
            uint flags = r.ReadUInt32();
            if ((flags & 2) == 0)
                return "";
            f.Position = 0x4c;
            if ((flags & 1) != 0)
            {
                int skip = r.ReadUInt16();
                f.Seek(skip, SeekOrigin.Current);
            }
            long start = f.Position;
            int size = r.ReadInt32(), header = r.ReadInt32();
            if (size < 28 || size > 1024 * 1024 || header < 28 || header > size ||
                size > f.Length - start || (r.ReadUInt32() & 1) == 0)
                return "";
            f.Position = start;
            byte[] b = r.ReadBytes(size);
            bool wide = header >= 36 && BitConverter.ToInt32(b, 28) != 0;
            int offset = BitConverter.ToInt32(b, wide ? 28 : 16);
            int suffix = BitConverter.ToInt32(b, wide ? 32 : 24);
            // Accept only a complete local path. Do not reconstruct network links.
            if (offset < header || offset >= size || suffix < header || suffix >= size ||
                b[suffix] != 0 || (wide && (suffix + 1 >= size || b[suffix + 1] != 0)))
                return "";
            int width = wide ? 2 : 1;
            for (int end = offset; end <= size - width; end += width)
                if (b[end] == 0 && (!wide || b[end + 1] == 0))
                    return (wide ? Encoding.Unicode : Encoding.Default).GetString(b, offset, end - offset);
            return "";
        }
    }
}
