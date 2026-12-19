using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Liberty.Files.Ini;

namespace Liberty.Game.Server.Players;

public static class PlayerFiles
{
    internal const string AccountsFolder = "Accts";
    internal const string AccountsFolderMultiplayer = "Accts\\MultiPlayer";

    internal const int CrcWidth = 31;
    internal const uint CrcPolynomial = 0x8005;
    internal const uint CrcTopBit = 1073741824;
    internal const uint CrcMask = 2147483647;

    internal static uint Reflect(uint value, int count)
    {
        uint bits = value;
        for (int bitIndex = 0; bitIndex < count; bitIndex++)
        {
            uint bit = 1u << (count - 1 - bitIndex);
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
            uint value = Reflect(index, 8) << (CrcWidth - 8);
            for (int bitIndex = 0; bitIndex < 8; bitIndex++)
            {
                value = (value & CrcTopBit) != 0 ? (value << 1) ^ CrcPolynomial : value << 1;
            }
            table[index] = Reflect(value, CrcWidth) & CrcMask;
        }
        return [.. table];
    }

    internal static readonly ImmutableArray<uint> s_crcTable = MakeCrcTable();

    internal static uint NameChecksum(ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (byte value in data)
        {
            crc = (crc >> 8) ^ s_crcTable[(int)((crc & 0xFF) ^ value)];
        }
        return BinaryPrimitives.ReverseEndianness(crc & CrcMask);
    }

    internal static char ScrambleMask(string key)
    {
        return (char)NameChecksum(Text.ToUtf16(key));
    }

    private const int TagSize = 4;

    private const byte EndOfFileByte = 0x1A;

    internal const string SaveGameKey = "Genesis - In the beginning Yahweh created the heavens and the earth.";

    public static string MakePath(string? directory, string? name, string? extension)
    {
        return Path.Join(directory, extension != null ? name + "." + extension : name);
    }

    public static List<string> ListFolder(string? folder, string? name, string? extension, ListKind kind)
    {
        List<string> names = new();
        string search = MakePath(folder, name, extension);
        string? directory = Path.GetDirectoryName(search);
        if (!Directory.Exists(directory))
        {
            return names;
        }
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory, Path.GetFileName(search)))
        {
            string foundName = Path.GetFileName(entry);
            bool isFolder = Directory.Exists(entry);
            if (kind == ListKind.All || (!foundName.StartsWith('.') && isFolder == (kind == ListKind.Folders)))
            {
                names.Add(foundName);
            }
        }
        return names;
    }

    public static string AsciiLower(string text)
    {
        return string.Create(text.Length, text, static (span, source) =>
        {
            for (int characterIndex = 0; characterIndex < span.Length; characterIndex++)
            {
                span[characterIndex] = char.IsAsciiLetterUpper(source[characterIndex]) ? (char)(source[characterIndex] + ('a' - 'A')) : source[characterIndex];
            }
        });
    }

    public static void DeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static string GetAccountsPath()
    {
        string userData = "";
        GamePaths.GetUserDataPath(ref userData);
        return MakePath(userData, GameMode.IsMultiplayerServer() ? AccountsFolderMultiplayer : AccountsFolder, null);
    }

    public static string EncodeName(string name)
    {
        string lower = AsciiLower(name);
        uint checksum = NameChecksum(Text.ToUtf16(lower));
        return $"{(uint)lower.Length:x2}-{checksum:x8}";
    }

    public static byte[]? ReadSaveGame(string path)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException)
        {
            return null;
        }

        ReadOnlySpan<byte> magic = MemoryExtensions.AsSpan(bytes, 0, Math.Min(bytes.Length, TagSize));
        if (MemoryExtensions.SequenceEqual(magic, "FLS1"u8))
        {
            byte[] text = bytes[TagSize..];
            for (int byteIndex = 0; byteIndex < text.Length; byteIndex++)
            {
                text[byteIndex] ^= (byte)((byteIndex + SaveGameKey[byteIndex & 3]) | 0x80);
            }
            return text;
        }
        if (MemoryExtensions.SequenceEqual(magic, "FLSG"u8))
        {
            return null;
        }

        return TextModeBytes(bytes);
    }

    public static string GetAccountPath(string account)
    {
        return MakePath(GetAccountsPath(), GameMode.IsMultiplayerServer() ? EncodeName(account) : account, null);
    }

    public static string GetCharacterFile(string folder, string character)
    {
        return MakePath(folder, EncodeName(character), FileExtension);
    }

    public static string Scramble(string text, string key)
    {
        char mask = ScrambleMask(key);
        return string.Create(text.Length, text, (span, source) =>
        {
            for (int characterIndex = 0; characterIndex < span.Length; characterIndex++)
            {
                span[characterIndex] = (char)(source[characterIndex] ^ mask);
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
            bytes = File.ReadAllBytes(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        return Unscramble(Text.FromUtf16(bytes), NameKey);
    }

    public static string SaveNumber(double value)
    {
        return Numbers.FormatG(value);
    }

    public static string TextToHex(string text)
    {
        string hex = "";
        TextConversions.ToHex(text, ref hex);
        return hex;
    }

    public static string HexToText(string hex)
    {
        string buffer = "";
        TextConversions.FromHex(hex, ref buffer);
        return buffer;
    }

    public static byte[] TextModeBytes(byte[] bytes)
    {
        int end = Array.IndexOf(bytes, EndOfFileByte);
        if (end < 0)
        {
            end = bytes.Length;
        }
        List<byte> text = new(end);
        for (int byteIndex = 0; byteIndex < end; byteIndex++)
        {
            if (bytes[byteIndex] != '\r' || byteIndex + 1 >= end || bytes[byteIndex + 1] != '\n')
            {
                text.Add(bytes[byteIndex]);
            }
        }
        return text.ToArray();
    }

    public const string RestartName = "Restart";

    public const string AutosaveName = "AutoSave";

    public const string FileExtension = "fl";

    public const StringId AutosaveStringId = (StringId)1628;

    public const string NameKey = "AKL!8167fGBA0712";
}
