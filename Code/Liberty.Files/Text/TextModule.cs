using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Liberty.Files.Text;

internal sealed class TextModule
{
    private const int BlockShift = 4;
    private const int IdStart = 2;
    private const char ByteOrderMark = '﻿';

    private readonly char[] _texts;
    private readonly Dictionary<ushort, (int Start, int Length)> _strings;
    private readonly Dictionary<ushort, (int Start, int Length)> _infocards;
    private readonly HashSet<int> _blocks;

    private TextModule(char[] texts, Dictionary<ushort, (int, int)> strings, Dictionary<ushort, (int, int)> infocards)
    {
        _texts = texts;
        _strings = strings;
        _infocards = infocards;
        _blocks = [];
        foreach (ushort id in strings.Keys)
        {
            _blocks.Add(id >> BlockShift);
        }
    }

    public static TextModule Empty { get; } = new([' '], [], []);

    public static TextModule Read(string path)
    {
        StringBuilder allText = new();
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
            int space = line.Length < 3 ? -1 : line.IndexOf(' ', IdStart);
            if (line.Length < 3 || line[1] != ' ' || line[0] is not ('S' or 'H') || space < 0 ||
                !ushort.TryParse(line.AsSpan(IdStart, space - IdStart), out ushort id))
            {
                throw new FormatException($"{path}({lineNumber}): not \"S <id> <text>\" or \"H <id> <text>\"");
            }
            int start = allText.Length;
            if (line[0] == 'H')
            {
                allText.Append(ByteOrderMark);
            }
            Unescape(line.AsSpan(space + 1), allText, path, lineNumber);
            (line[0] == 'S' ? strings : infocards)[id] = (start, allText.Length - start);
        }
        char[] texts = new char[Math.Max(allText.Length, 1)];
        allText.CopyTo(0, texts, allText.Length);
        return new TextModule(texts, strings, infocards);
    }

    public bool FindString(ushort id, out string text)
    {
        if (_strings.TryGetValue(id, out (int Start, int Length) entry))
        {
            text = new string(_texts, entry.Start, entry.Length);
            return true;
        }
        text = "";
        return _blocks.Contains(id >> BlockShift);
    }

    public bool FindInfocard(ushort id, out string text)
    {
        if (_infocards.TryGetValue(id, out (int Start, int Length) entry))
        {
            text = new string(_texts, entry.Start, entry.Length);
            return true;
        }
        text = "";
        return false;
    }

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
