namespace Liberty.Game.Common;

public class BinaryRdlReader : RdlReader
{
    public BinaryRdlReader()
    {
    }

    public override bool ReadBuffer(RenderDisplayList list, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        const uint ChunkSize = BinaryRdlFormat.Chunk.ChunkSize;
        bool result = true;
        int chunk = 0;
        while (size >= ChunkSize)
        {
            BinaryRdlFormat.Chunk header = BinaryRdlFormat.Chunk.Read(buffer, chunk);
            int data = chunk + (int)ChunkSize;
            if (header.Length > size - ChunkSize)
            {
                result = false;
                break;
            }
            if (header.Length != 0)
            {
                switch (header.Type)
                {
                    case (uint)BinaryRdlFormat.ChunkType.Attributes:
                        if (header.Length < 8)
                        {
                            result = false;
                            break;
                        }
                        {
                            TextRenderAttributes attributes = new();
                            attributes.Value = BinaryRdlFormat.ReadUint(buffer, data);
                            TextAttributesNode node = new(attributes, BinaryRdlFormat.ReadUint(buffer, data + 4), 0);
                            list.Nodes.Add(new RdlEntry(node));
                        }
                        break;

                    case (uint)BinaryRdlFormat.ChunkType.Text:
                        {
                            string source = BinaryRdlFormat.ReadText(buffer, data, (int)(header.Length / 2));
                            TextNode node = new(source, source.Length);
                            list.Nodes.Add(new RdlEntry(node));
                        }
                        break;

                    case (uint)BinaryRdlFormat.ChunkType.Position:
                        if (header.Length < 9)
                        {
                            result = false;
                            break;
                        }
                        {
                            byte flags = buffer[data];
                            PositionNode node = new();
                            node.SetPosition(BinaryRdlFormat.ReadFloat(buffer, data + 5), BinaryRdlFormat.ReadFloat(buffer, data + 1));
                            node.SetRelativeX((flags & 1) != 0);
                            node.SetRelativeY((flags & 2) != 0);
                            list.Nodes.Add(new RdlEntry(node));
                        }
                        break;

                    case (uint)BinaryRdlFormat.ChunkType.Paragraph:
                        {
                            ParagraphNode node = new();
                            list.Nodes.Add(new RdlEntry(node));
                        }
                        break;

                    case (uint)BinaryRdlFormat.ChunkType.Style:
                        if (header.Length < 2)
                        {
                            result = false;
                            break;
                        }
                        {
                            StyleNode node = new(BinaryRdlFormat.ReadUshort(buffer, data));
                            list.Nodes.Add(new RdlEntry(node));
                        }
                        break;

                    default:
                        result = false;
                        break;
                }
            }

            uint skip = header.Length + ChunkSize;
            chunk += (int)skip;
            size -= skip;
        }
        return result;
    }

    public override void ExtractTextFromBuffer(ref string text, uint maxLength, global::System.ReadOnlySpan<byte> buffer, uint size)
    {
        const uint ChunkSize = BinaryRdlFormat.Chunk.ChunkSize;
        uint count = 0;
        char[] output = new char[maxLength];
        int chunk = 0;
        while (size >= ChunkSize && count < maxLength)
        {
            BinaryRdlFormat.Chunk header = BinaryRdlFormat.Chunk.Read(buffer, chunk);
            if (header.Length > size - ChunkSize)
            {
                break;
            }
            if (header.Length != 0)
            {
                switch (header.Type)
                {
                    case (uint)BinaryRdlFormat.ChunkType.Attributes:
                    case 3:
                    case (uint)BinaryRdlFormat.ChunkType.Position:
                    case (uint)BinaryRdlFormat.ChunkType.Paragraph:
                        break;

                    case (uint)BinaryRdlFormat.ChunkType.Text:
                        {
                            string source = BinaryRdlFormat.ReadText(buffer, chunk + (int)ChunkSize, (int)(header.Length / 2));
                            uint length = (uint)source.Length;
                            if (length > maxLength - count - 1)
                            {
                                length = maxLength - count - 1;
                            }
                            global::System.MemoryExtensions.AsSpan(source, 0, (int)length).CopyTo(global::System.MemoryExtensions.AsSpan(output, (int)count));
                            count += length;
                        }
                        break;

                    default:
                        break;
                }
            }
            uint skip = header.Length + ChunkSize;
            chunk += (int)skip;
            size -= skip;
        }
        text = new string(output, 0, (int)count);
    }
}
