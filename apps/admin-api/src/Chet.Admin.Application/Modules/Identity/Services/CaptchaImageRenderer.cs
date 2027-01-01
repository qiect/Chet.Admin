using System.IO.Compression;
using System.Security.Cryptography;

namespace Chet.Admin.Application.Modules.Identity.Services;

/// <summary>
/// 服务端像素级渲染 PNG 验证码位图：字符经位图字体放大绘制并叠加噪点/干扰线，
/// 答案不会出现在响应体中（SVG text 方案可被客户端直接正则提取）。
/// </summary>
public static class CaptchaPngRenderer
{
    private const int Width = 128;
    private const int Height = 40;
    private const int Scale = 4;
    private const int GlyphWidth = 5 * Scale;
    private const int GlyphHeight = 7 * Scale;
    private const int CharSpacing = 8;

    private static readonly IReadOnlyDictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        ['A'] = [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['B'] = ["####.", "#...#", "#...#", "####.", "#...#", "#...#", "####."],
        ['C'] = [".###.", "#...#", "#....", "#....", "#....", "#...#", ".###."],
        ['D'] = ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
        ['E'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
        ['F'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#...."],
        ['G'] = [".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###."],
        ['H'] = ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
        ['J'] = ["..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.."],
        ['K'] = ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
        ['L'] = ["#....", "#....", "#....", "#....", "#....", "#....", "#####"],
        ['M'] = ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
        ['N'] = ["#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#"],
        ['P'] = ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
        ['Q'] = [".###.", "#...#", "#...#", "#...#", "#.#.#", ".###.", "....#"],
        ['R'] = ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
        ['S'] = [".###.", "#...#", "#....", ".###.", "....#", "#...#", ".###."],
        ['T'] = ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
        ['U'] = ["#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
        ['V'] = ["#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.."],
        ['W'] = ["#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#"],
        ['X'] = ["#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#"],
        ['Y'] = ["#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.."],
        ['Z'] = ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#####"],
        ['2'] = [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
        ['3'] = [".###.", "#...#", "....#", ".##..", "....#", "#...#", ".###."],
        ['4'] = ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
        ['5'] = ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."],
        ['6'] = [".###.", "#....", "#....", "####.", "#...#", "#...#", ".###."],
        ['7'] = ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#...."],
        ['8'] = [".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###."],
        ['9'] = [".###.", "#...#", "#...#", ".####", "....#", "...#.", ".###."],
    };

    /// <summary>
    /// 将验证码文本渲染为 PNG 位图字节数组。
    /// </summary>
    public static byte[] Render(string code)
    {
        var pixels = new byte[Width * Height * 3];
        FillBackground(pixels);
        DrawNoiseLines(pixels);

        var totalCharWidth = code.Length * GlyphWidth + Math.Max(0, code.Length - 1) * CharSpacing;
        var x = Math.Max(4, (Width - totalCharWidth) / 2);
        foreach (var ch in code)
        {
            var color = (
                (byte)RandomNumberGenerator.GetInt32(20, 130),
                (byte)RandomNumberGenerator.GetInt32(20, 130),
                (byte)RandomNumberGenerator.GetInt32(20, 130));
            var yOffset = RandomNumberGenerator.GetInt32(-2, 3);
            DrawGlyph(pixels, ch, x, 6 + yOffset, color);
            x += GlyphWidth + CharSpacing;
        }

        DrawNoiseDots(pixels);
        return Encode(Width, Height, pixels);
    }

    private static void FillBackground(byte[] pixels)
    {
        for (var i = 0; i < Width * Height; i++)
        {
            var shade = (byte)RandomNumberGenerator.GetInt32(232, 256);
            pixels[i * 3] = shade;
            pixels[(i * 3) + 1] = shade;
            pixels[(i * 3) + 2] = shade;
        }
    }

    private static void DrawNoiseLines(byte[] pixels)
    {
        for (var line = 0; line < 3; line++)
        {
            var x0 = RandomNumberGenerator.GetInt32(0, Width);
            var y0 = RandomNumberGenerator.GetInt32(0, Height);
            var x1 = RandomNumberGenerator.GetInt32(0, Width);
            var y1 = RandomNumberGenerator.GetInt32(0, Height);
            var shade = (byte)RandomNumberGenerator.GetInt32(150, 210);
            DrawLine(pixels, x0, y0, x1, y1, shade, shade, shade);
        }
    }

    private static void DrawNoiseDots(byte[] pixels)
    {
        for (var i = 0; i < 120; i++)
        {
            var x = RandomNumberGenerator.GetInt32(0, Width);
            var y = RandomNumberGenerator.GetInt32(0, Height);
            var shade = (byte)RandomNumberGenerator.GetInt32(140, 220);
            SetPixel(pixels, x, y, shade, shade, shade);
        }
    }

    private static void DrawGlyph(byte[] pixels, char ch, int originX, int originY, (byte R, byte G, byte B) color)
    {
        if (!Glyphs.TryGetValue(ch, out var rows))
        {
            return;
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var col = 0; col < rows[row].Length; col++)
            {
                if (rows[row][col] != '#')
                {
                    continue;
                }

                for (var dy = 0; dy < Scale; dy++)
                {
                    for (var dx = 0; dx < Scale; dx++)
                    {
                        SetPixel(pixels, originX + (col * Scale) + dx, originY + (row * Scale) + dy, color.R, color.G, color.B);
                    }
                }
            }
        }
    }

    private static void DrawLine(byte[] pixels, int x0, int y0, int x1, int y1, byte r, byte g, byte b)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;
        while (true)
        {
            SetPixel(pixels, x0, y0, r, g, b);
            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            var doubledError = 2 * err;
            if (doubledError > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (doubledError < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void SetPixel(byte[] pixels, int x, int y, byte r, byte g, byte b)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }

        var offset = ((y * Width) + x) * 3;
        pixels[offset] = r;
        pixels[offset + 1] = g;
        pixels[offset + 2] = b;
    }

    private static byte[] Encode(int width, int height, byte[] rgb)
    {
        using var output = new MemoryStream();
        output.Write((ReadOnlySpan<byte>)new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        Span<byte> header = stackalloc byte[13];
        WriteInt32BigEndian(header[..4], width);
        WriteInt32BigEndian(header.Slice(4, 4), height);
        header[8] = 8;
        header[9] = 2;
        header[10] = 0;
        header[11] = 0;
        header[12] = 0;
        WriteChunk(output, "IHDR"u8, header);

        var stride = 1 + (width * 3);
        var raw = new byte[height * stride];
        for (var y = 0; y < height; y++)
        {
            raw[y * stride] = 0;
            Buffer.BlockCopy(rgb, y * width * 3, raw, (y * stride) + 1, width * 3);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        WriteChunk(output, "IDAT"u8, compressed.ToArray());
        WriteChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return output.ToArray();
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        WriteInt32BigEndian(length, data.Length);
        stream.Write(length);

        uint crc = 0xFFFF_FFFF;
        foreach (var value in type)
        {
            stream.WriteByte(value);
            crc = UpdateCrc(crc, value);
        }

        foreach (var value in data)
        {
            stream.WriteByte(value);
            crc = UpdateCrc(crc, value);
        }

        crc ^= 0xFFFF_FFFF;
        Span<byte> crcBytes = stackalloc byte[4];
        WriteInt32BigEndian(crcBytes, (int)crc);
        stream.Write(crcBytes);
    }

    private static uint UpdateCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB8_8320 : crc >> 1;
        }

        return crc;
    }

    private static void WriteInt32BigEndian(Span<byte> target, int value)
    {
        target[0] = (byte)(value >> 24);
        target[1] = (byte)(value >> 16);
        target[2] = (byte)(value >> 8);
        target[3] = (byte)value;
    }
}

/// <summary>
/// 将 PNG 位图包装为内嵌 data-URI 的 SVG，保持既有响应契约（前端 v-html 渲染）不变。
/// </summary>
public static class CaptchaSvg
{
    /// <summary>
    /// 将验证码文本渲染为内嵌 PNG 位图的 SVG 字符串。
    /// </summary>
    public static string Render(string code)
    {
        var png = Convert.ToBase64String(CaptchaPngRenderer.Render(code));
        return $"<svg xmlns='http://www.w3.org/2000/svg' width='128' height='40'><image href='data:image/png;base64,{png}' width='128' height='40'/></svg>";
    }
}
