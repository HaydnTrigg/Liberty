
namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerFiles_cpp;

public partial class SaveGameReader
{
    public bool open(string? path)
    {
        data = "";

        CFile? file = CFile.fopen(path, "rt");
        if (file == null)
        {
            return false;
        }

        byte[] magic = new byte[4];
        CFile.fread(magic, 1, magic.Length, file);
        if (global::System.MemoryExtensions.SequenceEqual(new global::System.ReadOnlySpan<byte>(magic), "FLS1"u8))
        {
            CFile.fclose(file);
            file = CFile.fopen(path, "rb");
            if (file == null)
            {
                return false;
            }
            ReadRest(file, magic.Length, ref data);
            char[] bytes = data.ToCharArray();
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (char)(byte)(bytes[i] ^ (byte)((i + SAVE_GAME_KEY[i & 3]) | 0x80));
            }
            data = new string(bytes);
        }
        else if (global::System.MemoryExtensions.SequenceEqual(new global::System.ReadOnlySpan<byte>(magic), "FLSG"u8))
        {
            CFile.fclose(file);
            return false;
        }
        else
        {
            ReadRest(file, 0, ref data);
        }

        CFile.fclose(file);
        return true;
    }
}

public partial class SaveGameWriter
{
    protected virtual void Destruct()
    {
        close();
    }

    public void Delete() => Destruct();

    public bool open(string? path)
    {
        close();
        stream = CFile.fopen(path, "w+t");
        return stream != null;
    }

    public void close()
    {
        if (stream != null)
        {
            CFile.fclose(stream);
            stream = null;
        }
    }

    public bool failed()
    {
        return stream != null && CFile.ferror(stream) != 0;
    }

    public void write_text(string? text)
    {
        CFile.fputs(text, stream);
    }

    public void write_data(global::System.ReadOnlySpan<byte> data, int size)
    {
        CFile.fwrite(data, 1, size, stream);
    }

    public override object? get_handle()
    {
        return stream;
    }

    public override void write_header(string? name)
    {
        CFile.fprintf(stream, "\n[%s]\n", name);
    }

    public override void write_float(string? key, float value)
    {
        string text = Text.Fit(CRuntime.LegacyFormatG(value), 32 - 1);
        CFile.fprintf(stream, "%s = %s\n", key, text);
    }

    public override void write_uint(string? key, uint value)
    {
        CFile.fprintf(stream, "%s = %u\n", key, value);
    }

    public override void write_int(string? key, int value)
    {
        CFile.fprintf(stream, "%s = %d\n", key, value);
    }

    public override void write_string(string? key, string? value)
    {
        CFile.fprintf(stream, "%s = %s\n", key, value);
    }

    public override void write_line(string? text)
    {
        if (text != null)
        {
            CFile.fputs(text, stream);
        }
        CFile.fputs("\n", stream);
    }
}

public static partial class Globals
{
    public static void MakePath(ref string path, string? dir, string? name, string? ext)
    {
        string folder = "";
        CopyTruncated(ref folder, CRuntime.MAX_PATH, dir != null ? dir : "");
        path = CRuntime._makepath(null, folder, name, ext);
    }

    public static StdVector<string> ListFolder(string? folder, string? name, string? ext, ListKind kind)
    {
        StdVector<string> names = new();
        string search = "";
        MakePath(ref search, folder, name, ext);

        string directory = global::System.IO.Path.GetDirectoryName(search);
        if (!global::System.IO.Directory.Exists(directory))
        {
            return names;
        }
        foreach (string entry in global::System.IO.Directory.EnumerateFileSystemEntries(directory, global::System.IO.Path.GetFileName(search)))
        {
            string found_name = global::System.IO.Path.GetFileName(entry);
            bool isFolder = global::System.IO.Directory.Exists(entry);
            if (kind == LIST_ALL || (CRuntime.CharAt(found_name, 0) != '.' && isFolder == (kind == LIST_FOLDERS)))
            {
                names.push_back(found_name);
            }
        }
        return names;
    }

    public static string? GetAccountsPath()
    {
        string userData = "";
        GetUserDataPath(ref userData);
        string path = "";
        MakePath(ref path, userData, IsMPServer() ? ACCOUNTS_FOLDER_MP : ACCOUNTS_FOLDER, null);
        accountsPath = path;
        return accountsPath;
    }

    public static void EncodeName(ref string encoded, string? name)
    {
        string lower = name;
        lower = CRuntime._wcslwr(lower);
        uint checksum = NameChecksum(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(lower)), lower.Length * sizeof(char));
        encoded = CFormat.Sprintf("%02x-%08x", (uint)lower.Length, checksum);
    }

    public static void GetAccountPath(ref string path, string? account)
    {
        string folder = "";
        if (IsMPServer())
        {
            EncodeName(ref folder, account);
        }
        else
        {
            folder = Text.Fit(CRuntime.FromAnsi(CRuntime.Ansi(account)), CRuntime.MAX_PATH);
            folder = Text.Fit(folder, CRuntime.MAX_PATH - 1);
        }
        MakePath(ref path, GetAccountsPath(), folder, null);
    }

    public static void GetCharacterFile(ref string file, string? character)
    {
        string encoded = "";
        EncodeName(ref encoded, character);
        MakePath(ref file, file, encoded, FILE_EXTENSION);
    }

    public static int Scramble(ref string scrambled, string? text, string? key)
    {
        char mask = ScrambleMask(key);
        int count = 0;
        char[] buffer = new char[text.Length];
        for (; CRuntime.CharAt(text, count) != 0; )
        {
            buffer[count] = (char)(text[count] ^ mask);
            count++;
        }
        scrambled = new string(buffer, 0, count);
        return count;
    }

    public static void Unscramble(ref string text, string? scrambled, int count, string? key)
    {
        char mask = ScrambleMask(key);
        char[] buffer = new char[count];
        int i = 0;
        while (count-- != 0)
        {
            buffer[i] = (char)(scrambled[i] ^ mask);
            i++;
        }
        text = new string(buffer);
    }

    public static string TextToHex(string? text)
    {
        string hex = "";
        WideToHex(text, ref hex);
        return hex;
    }

    public static string HexToText(string? hex)
    {
        string buffer = "";
        HexToWide(hex, ref buffer);
        return buffer;
    }
}

internal static partial class PlayerFiles_cpp
{
    internal const string ACCOUNTS_FOLDER = "Accts";
    internal const string ACCOUNTS_FOLDER_MP = "Accts\\MultiPlayer";

    internal static string accountsPath { get; set => field = Text.Fit(value, 259); } = "";
    internal const int CRC_WIDTH = 31;
    internal const uint CRC_POLY = 0x8005;
    internal const uint CRC_TOP_BIT = 1073741824;
    internal const uint CRC_MASK = 2147483647;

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

    public partial class CrcTable
    {
        public uint[] entry = new uint[256];
    }

    internal static CrcTable MakeCrcTable()
    {
        CrcTable table = new();
        for (uint index = 0; index < 256; index++)
        {
            uint value = Reflect(index, 8) << (CRC_WIDTH - 8);
            for (int i = 0; i < 8; i++)
            {
                value = (value & CRC_TOP_BIT) != 0 ? (value << 1) ^ CRC_POLY : value << 1;
            }
            table.entry[index] = Reflect(value, CRC_WIDTH) & CRC_MASK;
        }
        return table;
    }

    internal static CrcTable CRC_TABLE = MakeCrcTable();

    internal static uint NameChecksum(global::System.ReadOnlySpan<byte> data, int size)
    {
        uint crc = 0;
        for (int i = 0; i < size; i++)
        {
            crc = (crc >> 8) ^ CRC_TABLE.entry[(crc & 0xFF) ^ data[i]];
        }
        return global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(crc & CRC_MASK);
    }

    internal static char ScrambleMask(string? key)
    {
        return (char)NameChecksum(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(key)), key.Length * sizeof(char));
    }

    internal const string SAVE_GAME_KEY = "Genesis - In the beginning Yahweh created the heavens and the earth.";

    internal static void ReadRest(CFile? file, int offset, ref string data)
    {
        CFile.fseek(file, 0, CFile.SEEK_END);
        int size = CFile.ftell(file) - offset;
        CFile.fseek(file, offset, CFile.SEEK_SET);
        byte[] bytes = new byte[size > 0 ? size : 0];
        int read = bytes.Length == 0 ? 0 : CFile.fread(bytes, 1, bytes.Length, file);
        data = global::System.Text.Encoding.Latin1.GetString(bytes, 0, read);
    }
}
