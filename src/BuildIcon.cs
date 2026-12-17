using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Render the paths in the project logo using WPF, so the taskbar icon and README share one source.
class Logo
{
    static byte[] Render(XElement svg, int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            var converter = new BrushConverter();
            foreach (var path in svg.Elements(svg.Name.Namespace + "path"))
                dc.DrawGeometry((Brush)converter.ConvertFromString((string)path.Attribute("fill")), null,
                                Geometry.Parse((string)path.Attribute("d")));
            dc.Pop();
        }
        var image = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var buffer = new MemoryStream())
        {
            encoder.Save(buffer);
            return buffer.ToArray();
        }
    }

    [STAThread]
    static void Main()
    {
        var svg = XElement.Load("docs/traylark.svg");
        int[] sizes = { 256, 128, 64, 48, 32, 24, 16 };
        var frames = sizes.Select(size => Render(svg, size)).ToArray();
        using (var w = new BinaryWriter(File.Create("build/TrayLark.ico")))
        {
            w.Write((ushort)0);
            w.Write((ushort)1);
            w.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte side = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                w.Write(new byte[] { side, side, 0, 0 });
                w.Write((ushort)1);
                w.Write((ushort)32);
                w.Write(frames[i].Length);
                w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames)
                w.Write(frame);
        }
    }
}
