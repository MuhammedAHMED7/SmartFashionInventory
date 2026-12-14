using System.Buffers.Binary;
using System.IO.Compression;
using SmartFashionInventory.Api.Identity;

namespace SmartFashionInventory.Api.Inventory;

internal static class CatalogPng
{
    internal const int MaxBytes = 1024 * 1024;
    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    internal static byte[] Clean(byte[]? png)
    {
        if (png is null || png.Length is < 45 or > MaxBytes || !png.AsSpan().StartsWith(Signature)) throw InvalidImage();
        using var canonical = new MemoryStream(png.Length);
        using var compressed = new MemoryStream();
        canonical.Write(Signature);
        var row = 0;
        var height = 0;
        var seenData = false;
        var endedData = false;
        var offset = Signature.Length;
        while (offset <= png.Length - 12)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            if (length < 0 || length > png.Length - offset - 12) throw InvalidImage();
            var type = png.AsSpan(offset + 4, 4);
            var content = png.AsSpan(offset + 8, length);
            var chunkLength = length + 12;
            if (Crc(png.AsSpan(offset + 4, length + 4)) != BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + length + 8, 4)))
                throw InvalidImage();
            var isData = type.SequenceEqual("IDAT"u8);
            if (offset == Signature.Length)
            {
                if (!type.SequenceEqual("IHDR"u8) || length != 13) throw InvalidImage();
                var width = BinaryPrimitives.ReadInt32BigEndian(content[..4]);
                height = BinaryPrimitives.ReadInt32BigEndian(content[4..8]);
                if (width is < 1 or > 1024 || height is < 1 or > 1024 || content[8] != 8 ||
                    content[9] is not (2 or 6) || content[10] != 0 || content[11] != 0 || content[12] != 0)
                    throw InvalidImage();
                row = 1 + width * (content[9] == 2 ? 3 : 4);
                canonical.Write(png.AsSpan(offset, chunkLength));
            }
            else if (isData)
            {
                if (endedData) throw InvalidImage();
                seenData = true;
                compressed.Write(content);
                canonical.Write(png.AsSpan(offset, chunkLength));
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                if (!seenData || length != 0 || offset + chunkLength != png.Length) throw InvalidImage();
                ValidateRows(compressed, row, height);
                canonical.Write(png.AsSpan(offset, chunkLength));
                return canonical.ToArray();
            }
            else
            {
                // Strip ancillary metadata; reject unknown critical chunks and animation.
                if ((type[0] & 32) == 0 || type.SequenceEqual("acTL"u8) || type.SequenceEqual("tRNS"u8))
                    throw InvalidImage();
                endedData = seenData;
            }
            offset += chunkLength;
        }
        throw InvalidImage();
    }

    private static void ValidateRows(MemoryStream compressed, int row, int height)
    {
        compressed.Position = 0;
        using var decoded = new ZLibStream(compressed, CompressionMode.Decompress);
        var buffer = new byte[row];
        try
        {
            for (var y = 0; y < height; y++)
            {
                decoded.ReadExactly(buffer);
                if (buffer[0] > 4) throw InvalidImage();
            }
            if (decoded.ReadByte() != -1) throw InvalidImage();
        }
        catch (IOException) { throw InvalidImage(); }
        catch (InvalidDataException) { throw InvalidImage(); }
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var value = uint.MaxValue;
        foreach (var b in bytes)
        {
            value ^= b;
            for (var n = 0; n < 8; n++) value = (value >> 1) ^ ((value & 1) * 0xedb88320u);
        }
        return ~value;
    }

    private static StaffFailure InvalidImage() =>
        StaffFailure.Invalid("Görsel sıkıştırılmamış renk modeline uygun PNG olmalı; sınır 1024×1024 ve 1 MB.");
}
