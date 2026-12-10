using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Liberty.Files.Text;

internal sealed class TextModule
{
    private const char ByteOrderMark = '﻿';

    private readonly char[] texts;
    private readonly Dictionary<ushort, (int Start, int Length)> strings;
    private readonly Dictionary<ushort, (int Start, int Length)> infocards;
    private readonly HashSet<int> blocks;

    private TextModule(char[] texts, Dictionary<ushort, (int, int)> strings, Dictionary<ushort, (int, int)> infocards)
    {
        this.texts = texts;
        this.strings = strings;
        this.infocards = infocards;
        blocks = [];
        foreach (ushort id in strings.Keys)
        {
            blocks.Add(id >> 4);
        }
    }

    public static TextModule Empty { get; } = new([' '], [], []);

    public static TextModule Read(string path)
    {
        StringBuilder all = new();
        Dictionary<ushort, (int, int)> strings = [];
        Dictionary<ushort, (int, int)> infocards = [];
        int lineNumber = 0;
        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            lineNumber++;
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            int space = line.Length < 3 ? -1 : line.IndexOf(' ', 2);
            if (line.Length < 3 || line[1] != ' ' || line[0] is not ('S' or 'H') || space < 0 ||
                !ushort.TryParse(line.AsSpan(2, space - 2), out ushort id))
            {
                throw new FormatException($"{path}({lineNumber}): not \"S <id> <text>\" or \"H <id> <text>\"");
            }
            int start = all.Length;
            if (line[0] == 'H')
            {
                all.Append(ByteOrderMark);
            }
            Unescape(line.AsSpan(space + 1), all, path, lineNumber);
            (line[0] == 'S' ? strings : infocards)[id] = (start, all.Length - start);
        }
        char[] texts = new char[Math.Max(all.Length, 1)];
        all.CopyTo(0, texts, all.Length);
        return new TextModule(texts, strings, infocards);
    }

    public bool FindString(ushort id, out string text)
    {
        if (strings.TryGetValue(id, out (int Start, int Length) entry))
        {
            text = new string(texts, entry.Start, entry.Length);
            return true;
        }
        text = "";
        return blocks.Contains(id >> 4);
    }

    public bool FindInfocard(ushort id, out string text)
    {
        if (infocards.TryGetValue(id, out (int Start, int Length) entry))
        {
            text = new string(texts, entry.Start, entry.Length);
            return true;
        }
        text = "";
        return false;
    }

    public string? GetString(ushort id) =>
        strings.TryGetValue(id, out (int Start, int Length) entry) ? new string(texts, entry.Start, entry.Length) : null;

    public string? GetInfocard(ushort id) =>
        infocards.TryGetValue(id, out (int Start, int Length) entry) ? new string(texts, entry.Start + 1, entry.Length - 1) : null;

    private static void Unescape(ReadOnlySpan<char> text, StringBuilder output, string path, int lineNumber)
    {
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (character != '\\')
            {
                output.Append(character);
                continue;
            }
            char escape = ++index < text.Length ? text[index] : '\0';
            switch (escape)
            {
                case '\\':
                    output.Append('\\');
                    break;
                case 'n':
                    output.Append('\n');
                    break;
                case 'r':
                    output.Append('\r');
                    break;
                case 't':
                    output.Append('\t');
                    break;
                case '0':
                    output.Append('\0');
                    break;
                case 'u' when index + 4 < text.Length &&
                    ushort.TryParse(text.Slice(index + 1, 4), System.Globalization.NumberStyles.AllowHexSpecifier, null, out ushort code):
                    output.Append((char)code);
                    index += 4;
                    break;
                default:
                    throw new FormatException($"{path}({lineNumber}): an unknown escape \\{escape}");
            }
        }
    }
}
