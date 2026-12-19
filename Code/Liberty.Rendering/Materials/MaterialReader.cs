using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Liberty.Files.Utf;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public readonly struct MaterialReader(UtfEntry directory)
{
    public bool Color(string name, ref Vector4 color)
    {
        Span<byte> data = stackalloc byte[12];
        if (!Read(name, data))
        {
            return false;
        }
        color = new Vector4(Single(data, 0), Single(data, 1), Single(data, 2), color.W);
        return true;
    }

    public bool Color4(string name, ref Vector4 color)
    {
        Span<byte> data = stackalloc byte[16];
        if (!Read(name, data))
        {
            return false;
        }
        color = new Vector4(Single(data, 0), Single(data, 1), Single(data, 2), Single(data, 3));
        return true;
    }

    public bool Float(string name, ref float value)
    {
        Span<byte> data = stackalloc byte[4];
        if (!Read(name, data))
        {
            return false;
        }
        value = Single(data, 0);
        return true;
    }

    public bool UInt(string name, ref uint value)
    {
        Span<byte> data = stackalloc byte[4];
        if (!Read(name, data))
        {
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(data);
        return true;
    }

    public void Texture(string name, MaterialTexture texture, bool readAddressV = true)
    {
        if (directory.ReadAll(name + "_name") is byte[] text)
        {
            int end = Array.IndexOf(text, (byte)0);
            texture.Name = Encoding.Latin1.GetString(text, 0, end < 0 ? text.Length : end);
        }
        Span<byte> data = stackalloc byte[4];
        if (!Read(name + "_flags", data))
        {
            return;
        }
        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(data);
        texture.WrapMode = (uint)data[0] >> 4;
        texture.AddressU = (TextureAddress)((flags & 3) + 1);
        if (readAddressV)
        {
            texture.AddressV = (TextureAddress)(((flags >> 2) & 3) + 1);
        }
    }

    private bool Read(string name, Span<byte> data) => directory.File(name) is UtfEntry file && file.Read(data) == data.Length;

    private static float Single(ReadOnlySpan<byte> data, int index) => BinaryPrimitives.ReadSingleLittleEndian(data[(index * 4)..]);
}
