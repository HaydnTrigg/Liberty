using System;
using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshEntry
{
    private readonly VMeshLibrary _library;
    private int _references = 1;

    internal VMeshEntry(VMeshLibrary library, uint nameCrc, VMeshData data)
    {
        _library = library;
        NameCrc = nameCrc;
        Data = data;
        Materials = new IMaterial?[data.Groups.Length];
    }

    public uint NameCrc { get; }

    public VMeshData Data { get; }

    public IMaterial?[] Materials { get; }

    public MaterialVertexBuffer VertexBuffer { get; internal set; }

    public MaterialIndexBuffer IndexBuffer { get; internal set; }

    internal VMeshBufferGroup? Group { get; set; }

    internal void AddReference() => _references++;

    internal void Release()
    {
        if (--_references <= 0)
        {
            _library.Forget(NameCrc);
            Group?.Remove(this);
        }
    }

    public VertexBufferDescription Describe(int start, int count)
    {
        VertexBufferDescription description = new()
        {
            Flags = VertexDescriptionFlags.ArrayOfStructures,
            Format = (VertexFormat)Data.VertexFormat,
            VertexCount = count,
            Positions = Item(MeshElements.Points, start, count),
            Normals = Item(MeshElements.Normals, start, count),
            Colors = Item(MeshElements.Color0, start, count),
        };
        description.MapCoordinates[0] = Item(MeshElements.Uv0, start, count);
        description.MapCoordinates[1] = Item(MeshElements.Uv1, start, count);
        return description;
    }

    private VertexItem Item(uint element, int start, int count) =>
        Data.GetElement(element, start, out int offset, out int size, out int stride)
            ? new VertexItem(Data.Bytes.AsMemory(Math.Min(offset, Data.Bytes.Length)), size, stride, default, count)
            : default;
}
