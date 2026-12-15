using System.Collections.Generic;

namespace Liberty.Game.Common;

public class RdlxReader : RdlReader
{
    public RdlxReader()
    {
    }

    public override bool ReadBuffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        RdlxParser parser = new(list);
        bool result = parser.Create() && parser.Parse(buffer, size);
        parser.Delete();
        return result;
    }

    public override void ExtractTextFromBuffer(ref string text, uint maxLength, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
    }

    internal class RdlxParser
    {
        public RdlxParser(RenderDisplayList list)
        {
            _list = list;
        }

        protected virtual void Destruct()
        {
            if (_reader != null)
            {
                _reader.Dispose();
                _reader = null;
            }
        }

        public void Delete() => Destruct();

        public bool Create()
        {
            _settings = new global::System.Xml.XmlReaderSettings
            {
                DtdProcessing = global::System.Xml.DtdProcessing.Parse,
                XmlResolver = null,
                CloseInput = true,
                IgnoreComments = true,
                IgnoreProcessingInstructions = false,
                IgnoreWhitespace = false,
            };
            return true;
        }

        public bool Parse(global::System.ReadOnlySpan<byte> buffer, uint size)
        {
            char[] units = new char[size / 2];
            for (int unitIndex = 0; unitIndex < units.Length; unitIndex++)
            {
                units[unitIndex] = (char)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(unitIndex * 2, 2));
            }
            string input = new(units);
            _reader = global::System.Xml.XmlReader.Create(new global::System.IO.StringReader(input), _settings);
            return Run(_reader) == ParseSucceeded;
        }

        private int Run(global::System.Xml.XmlReader document)
        {
            Stack<List<string>> open = [];
            try
            {
                StartDocument();
                while (document.Read())
                {
                    switch (document.NodeType)
                    {
                        case global::System.Xml.XmlNodeType.Element:
                            {
                                string localName = document.LocalName;
                                bool empty = document.IsEmptyElement;
                                List<string> prefixes = [];
                                List<(string name, string value)> attributes = [];
                                if (document.MoveToFirstAttribute())
                                {
                                    do
                                    {
                                        if (document.NamespaceURI == "http://www.w3.org/2000/xmlns/")
                                        {
                                            string prefix = document.Prefix == "xmlns" ? document.LocalName : "";
                                            StartPrefixMapping();
                                            prefixes.Add(prefix);
                                        }
                                        else
                                        {
                                            attributes.Add((document.LocalName, document.Value));
                                        }
                                    }
                                    while (document.MoveToNextAttribute());
                                    document.MoveToElement();
                                }
                                StartElement(localName, localName.Length, attributes);
                                if (empty)
                                {
                                    EndElement(localName, localName.Length);
                                    EndPrefixMappings(prefixes);
                                }
                                else
                                {
                                    open.Push(prefixes);
                                }
                            }
                            break;

                        case global::System.Xml.XmlNodeType.EndElement:
                            {
                                string localName = document.LocalName;
                                EndElement(localName, localName.Length);
                                EndPrefixMappings(open.Pop());
                            }
                            break;

                        case global::System.Xml.XmlNodeType.Text:
                        case global::System.Xml.XmlNodeType.CDATA:
                        case global::System.Xml.XmlNodeType.Whitespace:
                        case global::System.Xml.XmlNodeType.SignificantWhitespace:
                            {
                                string chars = document.Value;
                                Characters(chars, chars.Length);
                            }
                            break;

                        case global::System.Xml.XmlNodeType.ProcessingInstruction:
                            {
                                ProcessingInstruction();
                            }
                            break;
                    }
                }
                EndDocument();
                return ParseSucceeded;
            }
            catch (global::System.Exception exception) when (exception is global::System.Xml.XmlException or global::System.IO.IOException)
            {
                return ParseFailed;
            }
        }

        private void EndPrefixMappings(List<string> prefixes)
        {
            foreach (string _ in prefixes)
            {
                EndPrefixMapping();
            }
        }

        public virtual void StartDocument()
        {
        }

        public virtual void EndDocument()
        {
        }

        public virtual void StartPrefixMapping()
        {
        }

        public virtual void EndPrefixMapping()
        {
        }

        public virtual void StartElement(string? name, int length, List<(string name, string value)> attributes)
        {
            if (Matches(name, length, "RDL"))
            {
            }
            else if (Matches(name, length, "TRA"))
            {
                AddAttributes(attributes);
            }
            else if (Matches(name, length, "TEXT"))
            {
                if (!_inText)
                {
                    _list.Nodes.Add(new RdlEntry(new TextNode()));
                    _inText = true;
                }
            }
            else if (Matches(name, length, "PARA"))
            {
                _list.Nodes.Add(new RdlEntry(new ParagraphNode()));
            }
            else if (Matches(name, length, "POS"))
            {
                PositionNode node = new();
                ForEachAttribute(attributes, (attribute, attributeLength, value, valueLength) =>
                {
                    if (Matches(attribute, attributeLength, "v"))
                    {
                        node.SetPositionY(LeadingNumber.Integer(value));
                    }
                    else if (Matches(attribute, attributeLength, "h"))
                    {
                        node.SetPositionX(LeadingNumber.Integer(value));
                    }
                    else if (Matches(attribute, attributeLength, "relV"))
                    {
                        node.SetRelativeY(ParseBool(value, valueLength));
                    }
                    else if (Matches(attribute, attributeLength, "relH"))
                    {
                        node.SetRelativeX(ParseBool(value, valueLength));
                    }
                });
                _list.Nodes.Add(new RdlEntry(node));
            }
            else if (Matches(name, length, "STYLE"))
            {
                StyleNode node = new();
                ForEachAttribute(attributes, (attribute, attributeLength, value, valueLength) =>
                {
                    if (Matches(attribute, attributeLength, "id"))
                    {
                        node.SetStyleId((TextStyle)ParseInteger(value, valueLength));
                    }
                });
                _list.Nodes.Add(new RdlEntry(node));
            }
            else if (Matches(name, length, "JUST"))
            {
                JustifyNode node = new();
                ForEachAttribute(attributes, (attribute, attributeLength, value, _) =>
                {
                    if (Matches(attribute, attributeLength, "loc"))
                    {
                        switch (value.Length != 0 ? value[0] : '\0')
                        {
                            case 'R':
                            case 'r':
                                node.SetJustify(TextJustify.Right);
                                break;
                            case 'C':
                            case 'c':
                                node.SetJustify(TextJustify.Center);
                                break;
                            default:
                                node.SetJustify(TextJustify.Left);
                                break;
                        }
                    }
                });
                _list.Nodes.Add(new RdlEntry(node));
            }
            else if (Matches(name, length, "PUSH"))
            {
                _list.Nodes.Add(new RdlEntry(new AttributeStackNode(AttributeStackNode.PushDefaults)));
            }
            else if (Matches(name, length, "POP"))
            {
                _list.Nodes.Add(new RdlEntry(new AttributeStackNode(AttributeStackNode.PopDefaults)));
            }
        }

        public virtual void EndElement(string? name, int length)
        {
            if (!Matches(name, length, "RDL") && !Matches(name, length, "TRA") && Matches(name, length, "TEXT"))
            {
                _inText = false;
            }
        }

        public virtual void Characters(string chars, int length)
        {
            if (_list.Nodes.Count != 0 && _inText)
            {
                TextNode? node = _list.Nodes[^1].RequiredNode.ToTextNode();
                if (node != null)
                {
                    node.AppendText(chars, length);
                }
            }
        }

        public virtual void ProcessingInstruction()
        {
        }

        private static void ForEachAttribute(List<(string name, string value)> attributes, global::System.Action<string, int, string, int> function)
        {
            foreach ((string attribute, string value) in attributes)
            {
                function(attribute, attribute.Length, value, value.Length);
            }
        }

        private void AddAttributes(List<(string name, string value)> attributes)
        {
            TextRenderAttributes data = new();
            data.Value = 0;
            uint mask = 0;
            uint defaultMask = 0;

            ForEachAttribute(attributes, (attribute, attributeLength, value, valueLength) =>
            {
                if (Matches(attribute, attributeLength, "mask"))
                {
                    mask = ParseInteger(value, valueLength);
                    return;
                }
                if (Matches(attribute, attributeLength, "def"))
                {
                    defaultMask = ParseInteger(value, valueLength);
                    return;
                }
                if (Matches(attribute, attributeLength, "data"))
                {
                    data.Value = ParseInteger(value, valueLength);
                    return;
                }

                bool isDefault = Matches(value, valueLength, "default");
                uint bits = 0;
                if (Matches(attribute, attributeLength, "color"))
                {
                    bits = TextRenderAttributes.ColorBits;
                    if (value.StartsWith('#'))
                    {
                        data.Color = ParseHexColor(value.Substring(1), valueLength - 1);
                        mask |= bits;
                        return;
                    }
                    if (!isDefault)
                    {
                        data.Color = ParseColor(value, valueLength);
                    }
                }
                else if (Matches(attribute, attributeLength, "font"))
                {
                    bits = TextRenderAttributes.FaceBits;
                    if (!isDefault)
                    {
                        data.Face = (byte)(ParseInteger(value, valueLength) - 1);
                    }
                }
                else if (Matches(attribute, attributeLength, "bold"))
                {
                    bits = TextRenderAttributes.BoldBit;
                    if (!isDefault)
                    {
                        data.Bold = (byte)(ParseBool(value, valueLength) ? 1 : 0);
                    }
                }
                else if (Matches(attribute, attributeLength, "italic"))
                {
                    bits = TextRenderAttributes.ItalicBit;
                    if (!isDefault)
                    {
                        data.Italic = (byte)(ParseBool(value, valueLength) ? 1 : 0);
                    }
                }
                else if (Matches(attribute, attributeLength, "underline"))
                {
                    bits = TextRenderAttributes.UnderlineBit;
                    if (!isDefault)
                    {
                        data.Underline = (byte)(ParseBool(value, valueLength) ? 1 : 0);
                    }
                }
                mask |= bits;
                if (isDefault)
                {
                    defaultMask |= bits;
                }
            });

            TextAttributesNode node = new();
            node.SetAttributes(data, mask);
            node.SetDefaultMask(defaultMask);
            _list.Nodes.Add(new RdlEntry(node));
        }

        private global::System.Xml.XmlReaderSettings? _settings;
        private global::System.Xml.XmlReader? _reader;
        private RenderDisplayList _list;
        private bool _inText = false;
    }

    internal static uint ParseColor(string value, int length)
    {
        if (value.Length != 0 && char.IsAsciiDigit(value[0]))
        {
            return ParseInteger(value, length) - 1;
        }
        foreach (NamedColor named in s_namedColors)
        {
            if (Matches(value, length, named.Name))
            {
                return named.Color;
            }
        }
        GameLog.Warning("Invalid color name in RDLX file. Assuming white.");
        return 0xFFFFFF;
    }

    internal static readonly NamedColor[] s_namedColors =
    [
        new() { Name = "gray", Color = 0x808080 },
        new() { Name = "blue", Color = 0xE04848 },
        new() { Name = "green", Color = 0x1DBF3B },
        new() { Name = "aqua", Color = 0xE0C387 },
        new() { Name = "red", Color = 0x1D1DBF },
        new() { Name = "fuchsia", Color = 0xC20088 },
        new() { Name = "yellow", Color = 0x52EAF5 },
        new() { Name = "white", Color = 0xFFFFFF },
    ];

    internal class NamedColor
    {
        public required string Name;
        public uint Color;
    }

    internal static uint ParseHexColor(string digits, int length)
    {
        if (length != 6)
        {
            GameLog.Warning("Invalid color name in RDLX file. Assuming white.");
            return 0xFFFFFF;
        }
        uint r = (HexValue(digits[0]) + 16 * HexValue(digits[1])) & 0xFFFF;
        uint g = (HexValue(digits[2]) + 16 * HexValue(digits[3])) & 0xFFFF;
        uint b = (HexValue(digits[4]) + 16 * HexValue(digits[5])) & 0xFFFF;
        return r + (g << 8) + (b << 16);
    }

    internal static bool ParseBool(string? value, int length)
    {
        if (Matches(value, length, "true"))
        {
            return true;
        }
        if (!Matches(value, length, "false"))
        {
            GameLog.Warning("Invalid boolean in RDLX file. Assuming false.");
        }
        return false;
    }

    internal static uint ParseInteger(string value, int length)
    {
        string text = value.Substring(0, length);
        if (length > 2 && text[0] == '0' && text[1] == 'x')
        {
            return LeadingNumber.Hexadecimal(text);
        }
        return (uint)LeadingNumber.Integer(text);
    }

    internal static uint HexValue(char digit)
    {
        if (char.IsAsciiDigit(digit))
        {
            return (uint)(digit - '0');
        }
        if (digit >= 'A' && digit <= 'F')
        {
            return (uint)(digit - 'A' + 10);
        }
        if (digit >= 'a' && digit <= 'f')
        {
            return (uint)(digit - 'a' + 10);
        }
        return 0;
    }

    internal static bool Matches(string? name, int length, string literal)
    {
        return literal.Length == length && string.CompareOrdinal(name, 0, literal, 0, length) == 0;
    }

    private const int ParseFailed = global::Liberty.Platform.Interop.HResult.Fail;

    private const int ParseSucceeded = 0;
}
