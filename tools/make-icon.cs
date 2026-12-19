// Renders the crescent-moon icon (same geometry as assets/drift.svg) into a multi-size .ico.
// Usage, from the repo root:  dotnet run tools/make-icon.cs
#:property TargetFramework=net10.0-windows
#:property UseWindowsForms=true
#:property PublishAot=false
#:property PublishTrimmed=false

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
var output = Path.Combine("src", "Drift", "Assets", "drift.ico");
Directory.CreateDirectory(Path.GetDirectoryName(output)!);

var images = sizes.Select(size => (size, png: Render(size))).ToList();

using (var file = File.Create(output))
using (var writer = new BinaryWriter(file))
{
    // ICONDIR
    writer.Write((ushort)0);
    writer.Write((ushort)1);
    writer.Write((ushort)images.Count);

    // ICONDIRENTRY per image; PNG-compressed entries are valid since Windows Vista.
    var offset = 6 + 16 * images.Count;
    foreach (var (size, png) in images)
    {
        writer.Write((byte)(size >= 256 ? 0 : size));
        writer.Write((byte)(size >= 256 ? 0 : size));
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(png.Length);
        writer.Write(offset);
        offset += png.Length;
    }
    foreach (var (_, png) in images) writer.Write(png);
}

Console.WriteLine($"Wrote {output} ({string.Join(", ", sizes)} px)");

static byte[] Render(int size)
{
    using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(bitmap))
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        // Work in the SVG's 100x100 units.
        var scale = size / 100f;
        g.ScaleTransform(scale, scale);

        using var background = new SolidBrush(ColorTranslator.FromHtml("#1e2a4a"));
        g.FillEllipse(background, Circle(50, 50, 49));

        using var moon = new GraphicsPath();
        moon.AddEllipse(Circle(46, 53, 33));
        using var cutter = new GraphicsPath();
        cutter.AddEllipse(Circle(62, 40, 28));

        // Anti-aliased moon disc with the cutter disc clipped away leaves the crescent.
        using var gold = new SolidBrush(ColorTranslator.FromHtml("#f5d76e"));
        var state = g.Save();
        g.SetClip(cutter, CombineMode.Exclude);
        g.FillPath(gold, moon);
        g.Restore(state);
    }

    using var stream = new MemoryStream();
    bitmap.Save(stream, ImageFormat.Png);
    return stream.ToArray();

    static RectangleF Circle(float cx, float cy, float r) => new(cx - r, cy - r, 2 * r, 2 * r);
}
