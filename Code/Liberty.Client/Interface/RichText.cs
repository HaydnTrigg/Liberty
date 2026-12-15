using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Interface;

public static class RichText
{
    public const string Paragraph = "<RDL><TEXT><PARA/></TEXT></RDL>";

    public static void AddTextModule(string path)
    {
        global::Liberty.Files.Text.TextLibrary.AddModule(path);
    }

    public static bool FindString(StringId ids, [NotNullWhen(true)] ref string? text, ref uint length)
    {
        return global::Liberty.Files.Text.TextLibrary.FindString((uint)ids, out text, out length);
    }

    public static bool FindInfocard(StringId ids, [NotNullWhen(true)] ref string? text, ref uint length)
    {
        return global::Liberty.Files.Text.TextLibrary.FindInfocard((uint)ids, out text, out length);
    }

    public static bool ReadInfocard(StringId ids, RenderDisplayList list)
    {
        string? text = null;
        uint length = 0;
        if (FindInfocard(ids, ref text, ref length))
        {
            if (text.Length != 0 && text[0] == 0xFEFF)
            {
                length--;
                text = text.Substring(1);
            }
        }
        else if (!FindString(ids, ref text, ref length))
        {
            return false;
        }

        RdlxReader reader = new();
        if (!reader.ReadBuffer(list, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(text, 0, (int)length)), length * 2))
        {
            ReadText(text, length, list, true);
        }
        return true;
    }

    public static bool ReadText(string text, uint length, RenderDisplayList list, bool pointers)
    {
        int start = 0;
        int position = 0;
        int end = (int)length;
        while (position < end)
        {
            char character = text[position];
            if (character != '\r' && character != '\n' && character != '\v')
            {
                position++;
                continue;
            }

            if (start != position)
            {
                AddLine(list, text, start, position, pointers);
            }
            else if (character != '\r')
            {
                list.Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
            }
            list.Nodes.Add(new RdlEntry(new ParagraphNode()));
            position++;
            if (character == '\r' && position < end && text[position] == '\n')
            {
                position++;
            }
            else if (character == '\n' && position < end && text[position] == '\r')
            {
                position++;
            }
            start = position;
        }
        if (start < position)
        {
            AddLine(list, text, start, position, pointers);
        }
        return true;
    }

    public static void Read(string text, uint length, RenderDisplayList list, bool pointers)
    {
        RdlxReader reader = new();
        if (reader.ReadBuffer(list, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(text, 0, (int)length)), length * 2))
        {
            return;
        }
        ReadText(text, length, list, pointers);
    }

    public static void LoadFonts(string? name, global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, name, fileSystem);
        IniFileReader reader = new();
        if (!reader.Open(path))
        {
            return;
        }

        while (reader.ReadHeader())
        {
            if (reader.IsHeader("TrueType"))
            {
                string face = "";
                while (reader.ReadValue())
                {
                    if (reader.IsValue("font"))
                    {
                        uint index = (uint)reader.GetValueInt(0);
                        face = reader.GetIndexedValue(1);
                        TextRenderContext.FontDescription fontDescription = new();
                        fontDescription.Name = face;
                        fontDescription.Height = reader.GetValueInt(2);
                        fontDescription.Bold = false;
                        fontDescription.Italic = false;
                        fontDescription.Underline = false;
                        if (index < 32)
                        {
                            Game.Common.RichTextLayout.SetStandardFont((int)index, fontDescription);
                        }
                    }
                }
            }
            else if (reader.IsHeader("Style"))
            {
                TextRenderAttributes attributes = new(0, 0xFFFFFF);
                uint mask = 0;
                RenderDisplayList list = new();
                TextStyle id = TextStyle.None;
                while (reader.ReadValue())
                {
                    if (reader.IsValue("name"))
                    {
                        id = StyleId(reader.GetValueText());
                    }
                    else if (reader.IsValue("font"))
                    {
                        attributes.Face = (byte)reader.GetValueInt(0);
                        mask |= 0xF8;
                    }
                    else if (reader.IsValue("bold"))
                    {
                        attributes.SetBold(reader.GetBool(0));
                        mask |= 1;
                    }
                    else if (reader.IsValue("italic"))
                    {
                        attributes.SetItalic(reader.GetBool(0));
                        mask |= 2;
                    }
                    else if (reader.IsValue("underline"))
                    {
                        attributes.SetUnderline(reader.GetBool(0));
                        mask |= 4;
                    }
                    else if (reader.IsValue("color"))
                    {
                        attributes.R = (byte)reader.GetValueInt(0);
                        attributes.G = (byte)reader.GetValueInt(1);
                        attributes.B = (byte)reader.GetValueInt(2);
                        mask |= 0xFFFFFF00;
                    }
                    else if (reader.IsValue("justify"))
                    {
                        string? value = reader.GetValueText();
                        if (string.Equals(value, "left", StringComparison.OrdinalIgnoreCase))
                        {
                            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Left)));
                        }
                        else if (string.Equals(value, "center", StringComparison.OrdinalIgnoreCase))
                        {
                            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
                        }
                        else if (string.Equals(value, "right", StringComparison.OrdinalIgnoreCase))
                        {
                            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Right)));
                        }
                    }
                }
                list.Nodes.Add(new RdlEntry(new TextAttributesNode(attributes, mask, 0)));
                StyleCollection.SetStyle(id, list);
                list.Delete();
            }
        }
    }

    public static void RemoveLastParagraph(RenderDisplayList list)
    {
        int index = list.Nodes.FindLastIndex(entry => entry.RequiredNode.ToParagraphNode() != null);
        if (index != -1)
        {
            list.Nodes.RemoveAt(index);
        }
    }

    internal static void AddLine(RenderDisplayList list, string text, int start, int end, bool pointers)
    {
        int length = end - start;
        string line = text.Substring(start, length);
        if (pointers)
        {
            list.Nodes.Add(new RdlEntry(new TextSpanNode(line, length)));
        }
        else
        {
            list.Nodes.Add(new RdlEntry(new TextNode(line, length)));
        }
    }

    internal static TextStyle StyleId(string name)
    {
        ushort crc = 0xFFFF;
        for (int characterIndex = 0; characterIndex < name.Length && name[characterIndex] != 0; characterIndex++)
        {
            crc = (ushort)((byte)(crc >> 8) | (crc << 8));
            crc ^= (byte)name[characterIndex];
            crc ^= (ushort)((byte)(crc & 0xFF) >> 4);
            crc ^= (ushort)((crc << 8) << 4);
            crc ^= (ushort)(((crc & 0xFF) << 4) << 1);
        }
        return (TextStyle)crc;
    }
}
