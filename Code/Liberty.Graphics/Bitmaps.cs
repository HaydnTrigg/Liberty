using System;
using System.Buffers.Binary;
using System.IO;
using Liberty.Graphics.Textures;

namespace Liberty.Graphics;

public static class Bitmaps
{
    private const int FileHeaderSize = 14;

    private const int InfoHeaderSize = 40;

    public static bool Write(string path, ReadOnlySpan<byte> pixels, int width, int height, int pitch)
    {
        string extension = Path.GetExtension(path);
        bool isBitmap = extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
        bool isTarga = extension.Equals(".tga", StringComparison.OrdinalIgnoreCase);
        if ((!isBitmap && !isTarga) || width <= 0 || height <= 0)
        {
            return false;
        }

        int bytesPerPixel = isBitmap ? 3 : 4;
        int rowBytes = isBitmap ? (width * 3 + 3) & ~3 : width * 4;
        int headerSize = isBitmap ? FileHeaderSize + InfoHeaderSize : Targa.HeaderSize;
        byte[] file = new byte[headerSize + rowBytes * height];
        Span<byte> header = file.AsSpan(0, headerSize);
        if (isBitmap)
        {
            header[0] = (byte)'B';
            header[1] = (byte)'M';
            BinaryPrimitives.WriteInt32LittleEndian(header[2..], file.Length);
            BinaryPrimitives.WriteInt32LittleEndian(header[10..], headerSize);
            BinaryPrimitives.WriteInt32LittleEndian(header[14..], InfoHeaderSize);
            BinaryPrimitives.WriteInt32LittleEndian(header[18..], width);
            BinaryPrimitives.WriteInt32LittleEndian(header[22..], height);
            BinaryPrimitives.WriteInt16LittleEndian(header[26..], 1);
            BinaryPrimitives.WriteInt16LittleEndian(header[28..], 24);
            BinaryPrimitives.WriteInt32LittleEndian(header[34..], rowBytes * height);
        }
        else
        {
            header[2] = Targa.TrueColorType;
            BinaryPrimitives.WriteInt16LittleEndian(header[12..], (short)width);
            BinaryPrimitives.WriteInt16LittleEndian(header[14..], (short)height);
            header[16] = 32;
            header[17] = 8;
        }

        for (int row = 0; row < height; row++)
        {
            ReadOnlySpan<byte> source = pixels.Slice((height - 1 - row) * pitch, width * 4);
            Span<byte> destination = file.AsSpan(headerSize + row * rowBytes, rowBytes);
            for (int column = 0; column < width; column++)
            {
                source.Slice(column * 4, bytesPerPixel).CopyTo(destination[(column * bytesPerPixel)..]);
            }
        }

        try
        {
            File.WriteAllBytes(path, file);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
