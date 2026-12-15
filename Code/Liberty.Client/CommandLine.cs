using System;
using System.Collections.Generic;

namespace Liberty.Client;

public class CommandLine
{
    public const int MaxWords = 16;
    public const int MaxLineLength = 511;

    public uint Count => (uint)Words.Length;
    public string[] Words = [];

    public void Parse(string line)
    {
        List<string> words = [];
        char[] text = new char[MaxLineLength + 1];
        line.AsSpan(0, Math.Min(line.Length, MaxLineLength)).CopyTo(text);
        int position = 0;
        for (;;)
        {
            while (text[position] is ' ' or '\t')
            {
                position++;
            }
            int wordStart = position;
            int length = 0;
            char character = text[position];
            while (character != '\0')
            {
                position++;
                if (" \t".IndexOf(character) >= 0)
                {
                    break;
                }
                if (character == '"')
                {
                    char quoted;
                    while ((quoted = text[position]) != '\0')
                    {
                        position++;
                        if (quoted == '"')
                        {
                            break;
                        }
                        text[wordStart + length++] = quoted;
                    }
                    if (quoted == '\0')
                    {
                        break;
                    }
                }
                else
                {
                    text[wordStart + length++] = character;
                }
                character = text[position];
            }
            text[wordStart + length] = '\0';
            if (text[wordStart] == '\0' || words.Count == MaxWords)
            {
                break;
            }
            words.Add(new string(text, wordStart, length));
        }
        Words = [.. words];
    }
}
