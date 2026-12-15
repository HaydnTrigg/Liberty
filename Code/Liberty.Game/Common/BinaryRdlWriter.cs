namespace Liberty.Game.Common;

public class BinaryRdlWriter : RdlWriter
{
    public BinaryRdlWriter()
    {
    }

    public override bool WriteBuffer(RenderDisplayList list, global::System.Span<byte> buffer, uint size, ref uint written)
    {
        const uint ChunkSize = BinaryRdlFormat.Chunk.ChunkSize;
        uint offset = 0;
        foreach (RdlEntry entry in list.Nodes)
        {
            int chunk = (int)offset;
            int data = chunk + (int)ChunkSize;
            RdlNode node = entry.RequiredNode;
            TextAttributesNode? attributesNode = node.ToTextAttributesNode();
            PositionNode? position = node.ToPositionNode();
            TextNode? text = node.ToTextNode();
            RdlReferenceNode? reference = node.ToRdlReferenceNode();
            ParagraphNode? paragraph = node.ToParagraphNode();
            StyleNode? style = node.ToStyleNode();
            TextSpanNode? textSpan = node.ToTextSpanNode();

            BinaryRdlFormat.Chunk header = new() { Type = 0, Length = 0 };
            if (attributesNode != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Attributes, Length = 8 };
            }
            else if (position != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Position, Length = 9 };
            }
            else if (textSpan != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Text, Length = ((uint)textSpan.GetTextLength() + 1u) * 2u };
            }
            else if (text != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Text, Length = (uint)(text.Text.Length + 1) * 2u };
            }
            else if (paragraph != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Paragraph, Length = 0 };
            }
            else if (style != null)
            {
                header = new() { Type = BinaryRdlFormat.ChunkType.Style, Length = sizeof(ushort) };
            }
            else if (reference != null)
            {
                uint referenceWritten = 0;
                if (!WriteBuffer(reference.GetList(), buffer.Slice(chunk), size - offset, ref referenceWritten))
                {
                    written = offset + referenceWritten;
                    return false;
                }
                offset += referenceWritten;
                continue;
            }
            else
            {
                continue;
            }

            if ((ulong)offset + ChunkSize + header.Length > size)
            {
                written = offset;
                return false;
            }
            header.Write(buffer.Slice(chunk));
            switch (header.Type)
            {
                case BinaryRdlFormat.ChunkType.Attributes:
                    TextAttributesNode attributes = (TextAttributesNode)node;
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(data), attributes.Attributes.Value);
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(data + 4), attributes.Mask);
                    break;
                case BinaryRdlFormat.ChunkType.Position:
                    PositionNode placed = (PositionNode)node;
                    buffer[data] = (byte)((placed.IsRelativeY() ? 2 : 0) | (placed.IsRelativeX() ? 1 : 0));
                    global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(data + 1), placed.GetPositionY());
                    global::System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(data + 5), placed.GetPositionX());
                    break;
                case BinaryRdlFormat.ChunkType.Text:
                    if (textSpan != null)
                    {
                        BinaryRdlFormat.WriteText(buffer.Slice(data), global::System.MemoryExtensions.AsSpan(textSpan.GetText(), 0, (int)(header.Length - 2) / 2));
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data + (int)header.Length - 2), 0);
                    }
                    else
                    {
                        BinaryRdlFormat.WriteText(buffer.Slice(data), ((TextNode)node).Text);
                        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data + (int)header.Length - 2), 0);
                    }
                    break;
                case BinaryRdlFormat.ChunkType.Style:
                    global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(data), (ushort)((StyleNode)node).GetStyleId());
                    break;
            }
            offset += ChunkSize + header.Length;
        }
        written = offset;
        return true;
    }
}
