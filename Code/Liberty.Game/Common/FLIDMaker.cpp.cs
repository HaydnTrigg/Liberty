using static Liberty.Game.Common.FLIDMaker_cpp;

namespace Liberty.Game.Common;

public partial class Crc
{
    public Crc()
    {
        for (uint index = 0; index < 256; index++)
        {
            uint value = Reflect(index, 8) << (CRC_WIDTH - 8);
            for (int i = 0; i < 8; i++)
            {
                value = (value & (1u << (CRC_WIDTH - 1))) != 0 ? (value << 1) ^ CRC_POLY : value << 1;
            }
            table[index] = Reflect(value, CRC_WIDTH) & CRC_MASK;
        }
    }

    public uint compute(string? text)
    {
        uint reg = 0;
        foreach (byte c in global::System.Text.Encoding.Latin1.GetBytes(text!))
        {
            reg = (reg >> 8) ^ table[(reg & 0xFF) ^ (uint)(c is >= (byte)'A' and <= (byte)'Z' ? c + 32 : c)];
        }
        return global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(reg & CRC_MASK);
    }

    private uint[] table = new uint[256];
}

public partial class CFLIDMaker
{
    public static CFLIDMaker? GetInstance()
    {
        if (m_pTheMaker == null)
        {
            m_pTheMaker = new CFLIDMaker();
        }
        return m_pTheMaker;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public static void Shutdown()
    {
        m_pTheMaker?.Delete();
        m_pTheMaker = null;
    }

    public void Initialize()
    {
        if (m_pCRC != null)
        {
            return;
        }

        m_pCRC = new Crc();
    }

    public uint CreateStaticID(string? name)
    {
        if (m_pCRC == null)
        {
            Initialize();
        }

        if (name == null)
        {
            return 0;
        }

        uint crc = m_pCRC!.compute(name);
        return (crc >> (32 - CRC_WIDTH)) | 0x80000000;
    }
}

public static partial class Globals
{
    public static uint CreateID(string? name)
    {
        CFLIDMaker? maker = CFLIDMaker.GetInstance();
        if (maker == null)
        {
            COMMON_ERROR("Common/FLIDMaker.cpp", 131, "Failed to get pointer to global ID maker instance.\n");
            return 0;
        }
        return maker.CreateStaticID(name);
    }
}

internal static partial class FLIDMaker_cpp
{
    internal const int CRC_WIDTH = 30;
    internal const uint CRC_POLY = 0x8005;
    internal const uint CRC_MASK = (1u << CRC_WIDTH) - 1;

    internal static uint Reflect(uint value, int count)
    {
        uint bits = value;
        for (int i = 0; i < count; i++)
        {
            uint bit = 1u << (count - 1 - i);
            if ((bits & 1) != 0)
            {
                value |= bit;
            }
            else
            {
                value &= ~bit;
            }
            bits >>= 1;
        }
        return value;
    }
}
