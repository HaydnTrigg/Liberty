
namespace Liberty.Game.Common;
using static Liberty.Game.Common.XMLReader_cpp;

public partial class XMLReader
{
    public override bool read_buffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        RDLXParser parser = new(list);
        bool result = parser.create() && parser.parse(buffer, size);
        parser.Delete();
        return result;
    }

    public override bool read_file(RenderDisplayList list, string? file_name)
    {
        RDLXParser parser = new(list);
        bool result = parser.create() && parser.parse_file(file_name);
        parser.Delete();
        return result;
    }

    public override bool extract_text_from_buffer(ref string arg0, uint arg1, ref uint arg2, global::System.ReadOnlySpan<byte> arg3, uint arg4)
    {
        return false;
    }
}

public partial class XMLWriter
{
    public override bool write_buffer(RenderDisplayList arg0, global::System.Span<byte> arg1, uint arg2, ref uint arg3)
    {
        return false;
    }

    public override bool write_file(RenderDisplayList arg0, string? arg1)
    {
        return false;
    }
}

internal static partial class XMLReader_cpp
{
    internal const uint COLOR_BITS = 0xFFFFFF00;
    internal const uint FACE_BITS = 0xF8;
    internal const uint BOLD_BIT = 1;
    internal const uint ITALIC_BIT = 2;
    internal const uint UNDERLINE_BIT = 4;
    internal const AttribStackNode.Op PUSH_DEFAULTS = (AttribStackNode.Op)0;
    internal const AttribStackNode.Op POP_DEFAULTS = (AttribStackNode.Op)1;

    private const int S_OK = 0;
    private const int E_FAIL = unchecked((int)0x80004005);

    internal static bool @is(string? name, int length, string? literal)
    {
        return literal!.Length == length && string.CompareOrdinal(name, 0, literal, 0, length) == 0;
    }

    internal static uint hex_value(char c)
    {
        if (CRuntime.iswdigit(c))
        {
            return (uint)(c - '0');
        }
        if (c >= 'A' && c <= 'F')
        {
            return (uint)(c - 'A' + 10);
        }
        if (c >= 'a' && c <= 'f')
        {
            return (uint)(c - 'a' + 10);
        }
        return 0;
    }

    internal static uint get_int(string? value, int length)
    {
        string text = value!.Substring(0, length);
        if (length > 2 && text[0] == '0' && text[1] == 'x')
        {
            return CRuntime.strtoul(text, 16);
        }
        return (uint)CRuntime.strtol(text, 10);
    }

    internal static bool get_bool(string? value, int length)
    {
        if (@is(value, length, "true"))
        {
            return true;
        }
        if (!@is(value, length, "false"))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
                "Common/XMLReader.cpp", 101, "Invalid boolean in RDLX file. Assuming false.\n");
        }
        return false;
    }

    internal static uint get_hex_color(string? digits, int length)
    {
        if (length != 6)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
                "Common/XMLReader.cpp", 112, "Invalid color name in RDLX file. Assuming white.\n");
            return 0xFFFFFF;
        }
        uint r = (hex_value(digits![0]) + 16 * hex_value(digits[1])) & 0xFFFF;
        uint g = (hex_value(digits[2]) + 16 * hex_value(digits[3])) & 0xFFFF;
        uint b = (hex_value(digits[4]) + 16 * hex_value(digits[5])) & 0xFFFF;
        return r + (g << 8) + (b << 16);
    }

    public partial class get_color_NamedColor
    {
        public string? name;
        public uint color;
    }

    internal static readonly get_color_NamedColor[] get_color_COLORS =
    [
        new() { name = "gray", color = 0x808080 },
        new() { name = "blue", color = 0xE04848 },
        new() { name = "green", color = 0x1DBF3B },
        new() { name = "aqua", color = 0xE0C387 },
        new() { name = "red", color = 0x1D1DBF },
        new() { name = "fuchsia", color = 0xC20088 },
        new() { name = "yellow", color = 0x52EAF5 },
        new() { name = "white", color = 0xFFFFFF },
    ];

    internal static uint get_color(string? value, int length)
    {
        if (CRuntime.iswdigit(CRuntime.CharAt(value!, 0)))
        {
            return get_int(value, length) - 1;
        }
        foreach (get_color_NamedColor named in get_color_COLORS)
        {
            if (@is(value, length, named.name))
            {
                return named.color;
            }
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
            "Common/XMLReader.cpp", 154, "Invalid color name in RDLX file. Assuming white.\n");
        return 0xFFFFFF;
    }

    public partial class RDLXParser
    {
        public RDLXParser(RenderDisplayList list)
        {
            this.list = list;
        }

        protected virtual void Destruct()
        {
            if (reader != null)
            {
                reader.Dispose();
                reader = null;
            }
        }

        public void Delete() => Destruct();

        public bool create()
        {
            settings = new global::System.Xml.XmlReaderSettings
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

        public bool parse(global::System.ReadOnlySpan<byte> buffer, uint size)
        {
            string input = new(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(
                buffer.Slice(0, (int)(size / 2) * 2)));
            reader = global::System.Xml.XmlReader.Create(new global::System.IO.StringReader(input), settings);
            return run() == S_OK;
        }

        public bool parse_file(string? file_name)
        {
            string url = Text.Fit(file_name, 999);
            global::System.IO.FileStream stream;
            try
            {
                stream = new global::System.IO.FileStream(url, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read,
                    global::System.IO.FileShare.Read);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException
                or global::System.ArgumentException or global::System.NotSupportedException)
            {
                return false;
            }
            reader = global::System.Xml.XmlReader.Create(stream, settings);
            return run() == S_OK;
        }

        private int run()
        {
            global::System.Xml.XmlReader document = reader!;
            StdVector<StdVector<string>> open = new();
            try
            {
                startDocument();
                while (document.Read())
                {
                    switch (document.NodeType)
                    {
                        case global::System.Xml.XmlNodeType.Element:
                            {
                                string uri = document.NamespaceURI;
                                string local = document.LocalName;
                                string qualified = document.Name;
                                bool empty = document.IsEmptyElement;
                                StdVector<string> prefixes = new();
                                StdVector<StdPair<string, string>> attributes = new();
                                if (document.MoveToFirstAttribute())
                                {
                                    do
                                    {
                                        if (document.NamespaceURI == "http://www.w3.org/2000/xmlns/")
                                        {
                                            string prefix = document.Prefix == "xmlns" ? document.LocalName : "";
                                            string target = document.Value;
                                            startPrefixMapping(prefix, prefix.Length, target, target.Length);
                                            prefixes.push_back(prefix);
                                        }
                                        else
                                        {
                                            attributes.push_back(new StdPair<string, string>(document.LocalName, document.Value));
                                        }
                                    }
                                    while (document.MoveToNextAttribute());
                                    document.MoveToElement();
                                }
                                startElement(uri, uri.Length, local, local.Length, qualified, qualified.Length, attributes);
                                if (empty)
                                {
                                    endElement(uri, uri.Length, local, local.Length, qualified, qualified.Length);
                                    end_prefix_mappings(prefixes);
                                }
                                else
                                {
                                    open.push_back(prefixes);
                                }
                            }
                            break;

                        case global::System.Xml.XmlNodeType.EndElement:
                            {
                                string uri = document.NamespaceURI;
                                string local = document.LocalName;
                                string qualified = document.Name;
                                endElement(uri, uri.Length, local, local.Length, qualified, qualified.Length);
                                StdVector<string> prefixes = open.back();
                                open.pop_back();
                                end_prefix_mappings(prefixes);
                            }
                            break;

                        case global::System.Xml.XmlNodeType.Text:
                        case global::System.Xml.XmlNodeType.CDATA:
                        case global::System.Xml.XmlNodeType.Whitespace:
                        case global::System.Xml.XmlNodeType.SignificantWhitespace:
                            {
                                string chars = document.Value;
                                characters(chars, chars.Length);
                            }
                            break;

                        case global::System.Xml.XmlNodeType.ProcessingInstruction:
                            {
                                string target = document.Name;
                                string data = document.Value;
                                processingInstruction(target, target.Length, data, data.Length);
                            }
                            break;
                    }
                }
                endDocument();
                return S_OK;
            }
            catch (global::System.Exception exception) when (exception is global::System.Xml.XmlException or global::System.IO.IOException)
            {
                return E_FAIL;
            }
        }

        private void end_prefix_mappings(StdVector<string> prefixes)
        {
            foreach (string prefix in prefixes)
            {
                endPrefixMapping(prefix, prefix.Length);
            }
        }

        public virtual int startDocument()
        {
            return S_OK;
        }

        public virtual int endDocument()
        {
            return S_OK;
        }

        public virtual int startPrefixMapping(string? arg0, int arg1, string? arg2, int arg3)
        {
            return S_OK;
        }

        public virtual int endPrefixMapping(string? arg0, int arg1)
        {
            return S_OK;
        }

        public virtual int startElement(string? arg0, int arg1, string? name, int length, string? arg4, int arg5, StdVector<StdPair<string, string>> attributes)
        {
            if (@is(name, length, "RDL"))
            {
            }
            else if (@is(name, length, "TRA"))
            {
                add_attributes(attributes);
            }
            else if (@is(name, length, "TEXT"))
            {
                if (!in_text)
                {
                    list.nodes.push_back(new RDLNodePtr(new TextNode()));
                    in_text = true;
                }
            }
            else if (@is(name, length, "PARA"))
            {
                list.nodes.push_back(new RDLNodePtr(new ParagraphNode()));
            }
            else if (@is(name, length, "POS"))
            {
                PositionNode node = new();
                for_each_attribute(attributes, (attribute, attribute_length, value, value_length) =>
                {
                    if (@is(attribute, attribute_length, "v"))
                    {
                        node.set_pos_v((float)CRuntime.strtol(value, 10));
                    }
                    else if (@is(attribute, attribute_length, "h"))
                    {
                        node.set_pos_h((float)CRuntime.strtol(value, 10));
                    }
                    else if (@is(attribute, attribute_length, "relV"))
                    {
                        node.set_rel_v(get_bool(value, value_length));
                    }
                    else if (@is(attribute, attribute_length, "relH"))
                    {
                        node.set_rel_h(get_bool(value, value_length));
                    }
                });
                list.nodes.push_back(new RDLNodePtr(node));
            }
            else if (@is(name, length, "STYLE"))
            {
                StyleNode node = new();
                for_each_attribute(attributes, (attribute, attribute_length, value, value_length) =>
                {
                    if (@is(attribute, attribute_length, "id"))
                    {
                        node.set_style_id((ushort)get_int(value, value_length));
                    }
                });
                list.nodes.push_back(new RDLNodePtr(node));
            }
            else if (@is(name, length, "JUST"))
            {
                JustifyNode node = new();
                for_each_attribute(attributes, (attribute, attribute_length, value, _) =>
                {
                    if (@is(attribute, attribute_length, "loc"))
                    {
                        switch (CRuntime.CharAt(value, 0))
                        {
                            case 'R':
                            case 'r':
                                node.set_justify(JUSTIFY_RIGHT);
                                break;
                            case 'C':
                            case 'c':
                                node.set_justify(JUSTIFY_CENTER);
                                break;
                            default:
                                node.set_justify(JUSTIFY_LEFT);
                                break;
                        }
                    }
                });
                list.nodes.push_back(new RDLNodePtr(node));
            }
            else if (@is(name, length, "PUSH"))
            {
                list.nodes.push_back(new RDLNodePtr(new AttribStackNode(PUSH_DEFAULTS)));
            }
            else if (@is(name, length, "POP"))
            {
                list.nodes.push_back(new RDLNodePtr(new AttribStackNode(POP_DEFAULTS)));
            }
            return S_OK;
        }

        public virtual int endElement(string? arg0, int arg1, string? name, int length, string? arg4, int arg5)
        {
            if (!@is(name, length, "RDL") && !@is(name, length, "TRA") && @is(name, length, "TEXT"))
            {
                in_text = false;
            }
            return S_OK;
        }

        public virtual int characters(string? chars, int length)
        {
            if (!list.nodes.empty() && in_text)
            {
                TextNode? node = list.nodes.back().node!.ToTextNode();
                if (node != null)
                {
                    node.append_text(chars, length);
                }
            }
            return S_OK;
        }

        public virtual int ignorableWhitespace(string? arg0, int arg1)
        {
            return S_OK;
        }

        public virtual int processingInstruction(string? arg0, int arg1, string? arg2, int arg3)
        {
            return S_OK;
        }

        public virtual int skippedEntity(string? arg0, int arg1)
        {
            return S_OK;
        }

        private static void for_each_attribute(StdVector<StdPair<string, string>> attributes, global::System.Action<string, int, string, int> function)
        {
            int count = attributes.size();
            for (int i = 0; i < count; i++)
            {
                string attribute = attributes[i].first;
                string value = attributes[i].second;
                function(attribute, attribute.Length, value, value.Length);
            }
        }

        private void add_attributes(StdVector<StdPair<string, string>> attributes)
        {
            TextRenderAttributes data = new();
            data.value = 0;
            uint mask = 0;
            uint def = 0;

            for_each_attribute(attributes, (attribute, attribute_length, value, value_length) =>
            {
                if (@is(attribute, attribute_length, "mask"))
                {
                    mask = get_int(value, value_length);
                    return;
                }
                if (@is(attribute, attribute_length, "def"))
                {
                    def = get_int(value, value_length);
                    return;
                }
                if (@is(attribute, attribute_length, "data"))
                {
                    data.value = get_int(value, value_length);
                    return;
                }

                bool is_default = @is(value, value_length, "default");
                uint bits = 0;
                if (@is(attribute, attribute_length, "color"))
                {
                    bits = COLOR_BITS;
                    if (CRuntime.CharAt(value, 0) == '#')
                    {
                        data.color = get_hex_color(value.Substring(1), value_length - 1);
                        mask |= bits;
                        return;
                    }
                    if (!is_default)
                    {
                        data.color = get_color(value, value_length);
                    }
                }
                else if (@is(attribute, attribute_length, "font"))
                {
                    bits = FACE_BITS;
                    if (!is_default)
                    {
                        data.face = (byte)(get_int(value, value_length) - 1);
                    }
                }
                else if (@is(attribute, attribute_length, "bold"))
                {
                    bits = BOLD_BIT;
                    if (!is_default)
                    {
                        data.bold_ = (byte)(get_bool(value, value_length) ? 1 : 0);
                    }
                }
                else if (@is(attribute, attribute_length, "italic"))
                {
                    bits = ITALIC_BIT;
                    if (!is_default)
                    {
                        data.italic_ = (byte)(get_bool(value, value_length) ? 1 : 0);
                    }
                }
                else if (@is(attribute, attribute_length, "underline"))
                {
                    bits = UNDERLINE_BIT;
                    if (!is_default)
                    {
                        data.underline_ = (byte)(get_bool(value, value_length) ? 1 : 0);
                    }
                }
                mask |= bits;
                if (is_default)
                {
                    def |= bits;
                }
            });

            TRANode node = new();
            node.set_attributes(data, mask);
            node.set_default_mask(def);
            list.nodes.push_back(new RDLNodePtr(node));
        }

        private global::System.Xml.XmlReaderSettings? settings;
        private global::System.Xml.XmlReader? reader;
        private RenderDisplayList list;
        private bool in_text = false;
    }
}
