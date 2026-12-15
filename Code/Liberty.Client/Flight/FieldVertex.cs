using System;

namespace Liberty.Client.Flight;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct FieldVertex
{
    public Vector Position;
    public Vector Normal;
    public uint Diffuse;
    public FieldVertex.UvArray Uvs;

    [global::System.Runtime.CompilerServices.InlineArray(2)]
    public struct UvArray
    {
        private FieldUv _element;
    }

    internal const global::Liberty.Platform.VertexFormat Format = global::Liberty.Platform.VertexFormat.Xyz | global::Liberty.Platform.VertexFormat.Normal | global::Liberty.Platform.VertexFormat.Diffuse | global::Liberty.Platform.VertexFormat.Texture2;

    internal static void Describe(global::Liberty.Graphics.VertexBufferDescription description, FieldVertex[] vertices, ushort count)
    {
        int stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<FieldVertex>();
        description.IsArrayOfStructures = true;
        description.Positions = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 0) : default,
            12, stride, default, count);
        description.Normals = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 12) : default,
            12, stride, default, count);
        description.Colors = new global::Liberty.Graphics.VertexItem(vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 24) : default,
            sizeof(uint), stride, default, count);
        for (int textureIndex = 0; textureIndex < 2; textureIndex++)
        {
            description.MapCoordinates[textureIndex] = new global::Liberty.Graphics.VertexItem(
                vertices.Length != 0 ? global::Liberty.Graphics.VertexItem.Bytes(vertices, 28 + 8 * textureIndex) : default,
                global::System.Runtime.CompilerServices.Unsafe.SizeOf<FieldUv>(), stride, default, count);
        }
        description.Format = Format;
        description.VertexCount = count;
    }
}
