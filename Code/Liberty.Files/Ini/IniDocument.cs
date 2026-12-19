using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Liberty.Files.Ini;

internal sealed record IniEntry(string Name, IniValue[] Values, string? Text, bool EndsFile)
{
    public static IniEntry None { get; } = new("", [], "", false);

    public string Value => Text ?? string.Join(", ", Array.ConvertAll(Values, value => value.String));
}

internal sealed class IniSection(string name, bool endsFile)
{
    public static IniSection None { get; } = new("", true);

    public string Name { get; } = name;

    public bool EndsFile { get; } = endsFile;

    public List<IniEntry> Entries { get; } = [];
}

internal sealed class IniDocument
{
    private const uint BiniSignature = 0x494E4942;
    private const int BiniHeaderSize = 12;
    private const int BiniStringTableField = 8;
    private const int BlockSize = 4;
    private const int ValueSize = 3;
    private const int ParameterSize = 5;
    private const int LineLength = 1023;

    public static IniDocument Empty { get; } = new("", false) { Sections = { IniSection.None } };

    private IniDocument(string fileName, bool isText)
    {
        FileName = fileName;
        IsText = isText;
    }

    public string FileName { get; }

    public bool IsText { get; }

    public List<IniSection> Sections { get; } = [];

    public static IniDocument Parse(ReadOnlySpan<byte> content, string fileName) =>
        content.Length >= BiniHeaderSize && BinaryPrimitives.ReadUInt32LittleEndian(content) == BiniSignature &&
        BinaryPrimitives.ReadUInt32LittleEndian(content[BiniStringTableField..]) < (uint)content.Length ?
            ParseBinary(content, fileName) : ParseText(content, fileName);

    private static IniDocument ParseBinary(ReadOnlySpan<byte> content, string fileName)
    {
        IniDocument document = new(fileName, false);
        int strings = (int)BinaryPrimitives.ReadUInt32LittleEndian(content[BiniStringTableField..]);
        ReadOnlySpan<byte> table = content[strings..];
        Dictionary<int, string> decoded = [];

        int position = BiniHeaderSize;
        IniSection section = new("", position >= strings);
        document.Sections.Add(section);
        while (position < strings && position + BlockSize <= content.Length)
        {
            int valueCount = BinaryPrimitives.ReadUInt16LittleEndian(content[(position + 2)..]);
            section = new IniSection(StringAt(table, decoded, BinaryPrimitives.ReadUInt16LittleEndian(content[position..])), position + BlockSize >= strings);
            document.Sections.Add(section);
            position += BlockSize;
            for (int value = 0; value < valueCount && position + ValueSize <= content.Length; value++)
            {
                int nameOffset = BinaryPrimitives.ReadUInt16LittleEndian(content[position..]);
                IniValue[] values = new IniValue[content[position + 2]];
                position += ValueSize;
                for (int index = 0; index < values.Length && position + ParameterSize <= content.Length; index++, position += ParameterSize)
                {
                    int bits = BinaryPrimitives.ReadInt32LittleEndian(content[(position + 1)..]);
                    values[index] = content[position] switch
                    {
                        (byte)IniValueKind.Byte => new IniValue(IniValueKind.Byte, (byte)bits, ""),
                        (byte)IniValueKind.Int => new IniValue(IniValueKind.Int, bits, ""),
                        (byte)IniValueKind.Float => new IniValue(IniValueKind.Float, bits, ""),
                        (byte)IniValueKind.String => new IniValue(IniValueKind.String, 0, StringAt(table, decoded, bits)),
                        _ => new IniValue(IniValueKind.None, 0, ""),
                    };
                }
                section.Entries.Add(new IniEntry(StringAt(table, decoded, nameOffset), values, null, position >= strings));
            }
        }
        return document;
    }

    private static string StringAt(ReadOnlySpan<byte> table, Dictionary<int, string> decoded, int offset)
    {
        if (!decoded.TryGetValue(offset, out string? text))
        {
            ReadOnlySpan<byte> rest = table[Math.Min(offset, table.Length)..];
            int end = rest.IndexOf((byte)0);
            decoded[offset] = text = Encoding.Latin1.GetString(end < 0 ? rest : rest[..end]);
        }
        return text;
    }

    public static IniDocument ParseText(ReadOnlySpan<byte> bytes, string fileName)
    {
        string content = Encoding.Latin1.GetString(bytes);
        IniDocument document = new(fileName, true);
        IniSection? section = new("", content.Length == 0);
        document.Sections.Add(section);
        int position = 0;
        while (position < content.Length)
        {
            ReadOnlySpan<char> line = NextLine(content, ref position);
            bool endsFile = position >= content.Length;
            line = line.TrimStart(" \t");
            if (line.Length == 0 || line[0] is '\0' or ';')
            {
                continue;
            }
            if (line[0] == '[')
            {
                string name = Trimmed(line[1..], "]");
                section = name.StartsWith(';') ? null : new IniSection(name, endsFile);
                if (section != null)
                {
                    document.Sections.Add(section);
                }
                continue;
            }
            int end = line.IndexOfAny('=', ';');
            string valueText = end >= 0 && line[end] == '=' ? Trimmed(line[(end + 1)..].TrimStart(" \t"), ";") : "";
            IniValue[] values = valueText.Length == 0 ? [] : new IniValue[valueText.AsSpan().Count(',') + 1];
            for (int index = 0; index < values.Length; index++)
            {
                values[index] = new IniValue(IniValueKind.Field, 0, Numbers.CommaSeparatedField(valueText, (uint)index).ToString());
            }
            section?.Entries.Add(new IniEntry(Trimmed(line, "=;"), values, valueText, endsFile));
        }
        return document;
    }

    private static ReadOnlySpan<char> NextLine(string content, ref int position)
    {
        ReadOnlySpan<char> text = content.AsSpan(position, Math.Min(LineLength, content.Length - position));
        int end = text.IndexOfAny('\r', '\n');
        if (end < 0)
        {
            position += text.Length;
            return text;
        }
        int next = end + 1;
        if (next < text.Length && text[next] == (text[end] == '\r' ? '\n' : '\r'))
        {
            next++;
        }
        position += next;
        return text[..end];
    }

    private static string Trimmed(ReadOnlySpan<char> text, string terminators)
    {
        int end = text.IndexOfAny(terminators);
        return Numbers.ZeroTerminated((end < 0 ? text : text[..end]).TrimEnd(" \t")).ToString();
    }
}
