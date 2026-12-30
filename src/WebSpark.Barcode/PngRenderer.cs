using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace WebSpark.Barcode;

internal static class PngRenderer
{
    internal static byte[] Render(int width, int height, Func<int, int, BarcodeColor> pixel)
    {
        using var output = new MemoryStream();
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
        header[8] = 8; // Eight bits per channel.
        header[9] = 2; // RGB, opaque, no palette.
        Chunk(output, "IHDR", header);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            var row = new byte[1 + width * 3]; // Filter byte 0: each row is stored as-is.
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var color = pixel(x, y);
                    row[1 + 3 * x] = color.R; row[2 + 3 * x] = color.G; row[3 + 3 * x] = color.B;
                }
                zlib.Write(row);
            }
        }
        Chunk(output, "IDAT", compressed.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void Chunk(Stream output, string type, byte[] data)
    {
        Span<byte> integer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(integer, data.Length);
        output.Write(integer);
        var name = Encoding.ASCII.GetBytes(type);
        output.Write(name); output.Write(data);
        var crc = uint.MaxValue;
        foreach (var value in name) crc = Update(crc, value);
        foreach (var value in data) crc = Update(crc, value);
        BinaryPrimitives.WriteUInt32BigEndian(integer, ~crc);
        output.Write(integer);
    }

    private static uint Update(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xEDB88320u : 0);
        return crc;
    }
}
