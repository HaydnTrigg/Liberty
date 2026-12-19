using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Client.Flight;

[StructLayout(LayoutKind.Sequential)]
public struct FieldVertex
{
    public Vector Position;
    public Vector Normal;
    public uint Diffuse;
    public FieldVertex.UvArray Uvs;

    [InlineArray(2)]
    public struct UvArray
    {
        private FieldUv _element;
    }

    internal const VertexFormat Format = VertexFormat.Xyz | VertexFormat.Normal | VertexFormat.Diffuse | VertexFormat.Texture2;

    internal static void Describe(VertexBufferDescription description, FieldVertex[] vertices, ushort count)
    {
        int stride = Unsafe.SizeOf<FieldVertex>();
        description.IsArrayOfStructures = true;
        description.Positions = new VertexItem(vertices.Length != 0 ? VertexItem.Bytes(vertices, 0) : default,
            12, stride, default, count);
        description.Normals = new VertexItem(vertices.Length != 0 ? VertexItem.Bytes(vertices, 12) : default,
            12, stride, default, count);
        description.Colors = new VertexItem(vertices.Length != 0 ? VertexItem.Bytes(vertices, 24) : default,
            sizeof(uint), stride, default, count);
        for (int textureIndex = 0; textureIndex < 2; textureIndex++)
        {
            description.MapCoordinates[textureIndex] = new VertexItem(
                vertices.Length != 0 ? VertexItem.Bytes(vertices, 28 + 8 * textureIndex) : default,
                Unsafe.SizeOf<FieldUv>(), stride, default, count);
        }
        description.Format = Format;
        description.VertexCount = count;
    }
}
