
namespace Liberty.Game.Server;
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.Immutable;
using static Liberty.Game.Server.PlayerFiles_cpp;

public static partial class Globals
{
    public static byte[]? ReadSaveGame(string? path)
    {
        byte[] bytes;
        try
        {
            bytes = global::System.IO.File.ReadAllBytes(path!);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException or
            global::System.ArgumentException or global::System.NotSupportedException)
        {
            return null;
        }

        global::System.ReadOnlySpan<byte> magic = global::System.MemoryExtensions.AsSpan(bytes, 0, global::System.Math.Min(bytes.Length, 4));
        if (global::System.MemoryExtensions.SequenceEqual(magic, "FLS1"u8))
        {
            byte[] text = bytes[4..];
            for (int i = 0; i < text.Length; i++)
            {
                text[i] ^= (byte)((i + SAVE_GAME_KEY[i & 3]) | 0x80);
            }
            return text;
        }
        if (global::System.MemoryExtensions.SequenceEqual(magic, "FLSG"u8))
        {
            return null;
        }

        return TextModeBytes(bytes);
    }

    public static byte[] TextModeBytes(byte[] bytes)
    {
        int end = global::System.Array.IndexOf(bytes, (byte)0x1A);
        if (end < 0)
        {
            end = bytes.Length;
        }
        global::System.Collections.Generic.List<byte> text = new(end);
        for (int i = 0; i < end; i++)
        {
            if (bytes[i] != '\r' || i + 1 >= end || bytes[i + 1] != '\n')
            {
                text.Add(bytes[i]);
            }
        }
        return text.ToArray();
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
        try
        {
            FileStream file = new(path!, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            stream = new StreamWriter(file, Encoding.Latin1, SAVE_BUFFER_SIZE) { NewLine = "\r\n" };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException)
        {
            return false;
        }
        error = false;
        return true;
    }

    public void close()
    {
        if (stream != null)
        {
            failed();
            try
            {
                stream.Dispose();
            }
            catch (IOException)
            {
            }
            stream = null;
        }
    }

    public bool failed()
    {
        if (stream == null)
        {
            return false;
        }
        try
        {
            stream.Flush();
        }
        catch (IOException)
        {
            error = true;
        }
        return error;
    }

    public void write_data(global::System.ReadOnlySpan<byte> data, int size)
    {
        stream!.Write(Encoding.Latin1.GetString(data[..size]).Replace("\n", "\r\n"));
    }

    public override object? get_handle()
    {
        return stream;
    }

    public override void write_header(string? name)
    {
        stream!.WriteLine();
        stream.WriteLine($"[{name}]");
    }

    public override void write_float(string? key, float value)
    {
        stream!.WriteLine($"{key} = {SaveNumber(value)}");
    }

    public override void write_uint(string? key, uint value)
    {
        stream!.WriteLine($"{key} = {value}");
    }

    public override void write_int(string? key, int value)
    {
        stream!.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{key} = {value}"));
    }

    public override void write_string(string? key, string? value)
    {
        stream!.WriteLine($"{key} = {value}");
    }

    public override void write_line(string? text)
    {
        stream!.WriteLine(text?.Replace("\n", "\r\n"));
    }
}

public static partial class Globals
{
    public static string MakePath(string? dir, string? name, string? ext)
    {
        return global::System.IO.Path.Join(dir, ext != null ? name + "." + ext : name);
    }

    public static global::System.Collections.Generic.List<string> ListFolder(string? folder, string? name, string? ext, ListKind kind)
    {
        global::System.Collections.Generic.List<string> names = new();
        string search = MakePath(folder, name, ext);
        string? directory = global::System.IO.Path.GetDirectoryName(search);
        if (!global::System.IO.Directory.Exists(directory))
        {
            return names;
        }
        foreach (string entry in global::System.IO.Directory.EnumerateFileSystemEntries(directory, global::System.IO.Path.GetFileName(search)))
        {
            string found_name = global::System.IO.Path.GetFileName(entry);
            bool isFolder = global::System.IO.Directory.Exists(entry);
            if (kind == LIST_ALL || (!found_name.StartsWith('.') && isFolder == (kind == LIST_FOLDERS)))
            {
                names.Add(found_name);
            }
        }
        return names;
    }

    public static string AsciiLower(string text)
    {
        return string.Create(text.Length, text, static (span, source) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = char.IsAsciiLetterUpper(source[i]) ? (char)(source[i] + ('a' - 'A')) : source[i];
            }
        });
    }

    public static void DeleteFile(string path)
    {
        try
        {
            global::System.IO.File.Delete(path);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
        }
    }

    public static string GetAccountsPath()
    {
        string userData = "";
        GetUserDataPath(ref userData);
        return MakePath(userData, IsMPServer() ? ACCOUNTS_FOLDER_MP : ACCOUNTS_FOLDER, null);
    }

    public static string EncodeName(string name)
    {
        string lower = AsciiLower(name);
        uint checksum = NameChecksum(global::Liberty.Game.Text.ToUtf16(lower));
        return $"{(uint)lower.Length:x2}-{checksum:x8}";
    }

    public static string GetAccountPath(string account)
    {
        return MakePath(GetAccountsPath(), IsMPServer() ? EncodeName(account) : account, null);
    }

    public static string GetCharacterFile(string folder, string character)
    {
        return MakePath(folder, EncodeName(character), FILE_EXTENSION);
    }

    public static string Scramble(string text, string key)
    {
        char mask = ScrambleMask(key);
        return string.Create(text.Length, text, (span, source) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = (char)(source[i] ^ mask);
            }
        });
    }

    public static string Unscramble(string scrambled, string key)
    {
        return Scramble(scrambled, key);
    }

    public static string? ReadAccountNameFile(string file)
    {
        byte[] bytes;
        try
        {
            bytes = global::System.IO.File.ReadAllBytes(file);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return null;
        }
        return Unscramble(global::Liberty.Game.Text.FromUtf16(bytes), NAME_KEY);
    }

    public static string SaveNumber(double value)
    {
        return global::Liberty.Files.Ini.CNumbers.FormatG(value);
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

    internal static ImmutableArray<uint> MakeCrcTable()
    {
        uint[] table = new uint[256];
        for (uint index = 0; index < 256; index++)
        {
            uint value = Reflect(index, 8) << (CRC_WIDTH - 8);
            for (int i = 0; i < 8; i++)
            {
                value = (value & CRC_TOP_BIT) != 0 ? (value << 1) ^ CRC_POLY : value << 1;
            }
            table[index] = Reflect(value, CRC_WIDTH) & CRC_MASK;
        }
        return [.. table];
    }

    internal static readonly ImmutableArray<uint> CRC_TABLE = MakeCrcTable();

    internal static uint NameChecksum(global::System.ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (byte value in data)
        {
            crc = (crc >> 8) ^ CRC_TABLE[(int)((crc & 0xFF) ^ value)];
        }
        return global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(crc & CRC_MASK);
    }

    internal static char ScrambleMask(string key)
    {
        return (char)NameChecksum(global::Liberty.Game.Text.ToUtf16(key));
    }

    internal const string SAVE_GAME_KEY = "Genesis - In the beginning Yahweh created the heavens and the earth.";
}
