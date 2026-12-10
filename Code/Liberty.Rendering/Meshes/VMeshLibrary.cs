using System;
using System.Collections.Generic;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshLibrary(RenderPipeline pipeline)
{
    private const string DirectoryName = "VMeshLibrary";
    private const string LodTag = ".lod";

    private readonly Dictionary<uint, VMeshEntry> meshes = [];

    internal RenderPipeline Pipeline { get; } = pipeline;

    public IReadOnlyList<VMeshEntry>? LoadLibrary(FileSystem? files, int minimumLod) =>
        files is UtfFileSystem utf ? LoadLibrary(utf.CurrentEntry, minimumLod) : null;

    public IReadOnlyList<VMeshEntry>? LoadLibrary(UtfEntry directory, int minimumLod)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry library)
        {
            return null;
        }

        List<VMeshEntry>? loaded = null;
        VMeshBufferGroup? group = null;
        foreach (UtfEntry entry in library.Archive.Children(library))
        {
            string name = entry.Name;
            if (!entry.IsDirectory || name.StartsWith('.'))
            {
                continue;
            }
            if (minimumLod >= 0)
            {
                int lod = name.IndexOf(LodTag, StringComparison.Ordinal);
                if (lod >= 0 && (lod + LodTag.Length < name.Length ? name[lod + LodTag.Length] : '\0') - '0' < minimumLod)
                {
                    continue;
                }
            }

            VMeshEntry? mesh = Load(entry, name);
            if (mesh == null)
            {
                Log.Warning($"couldnt load {name}");
                continue;
            }

            (loaded ??= []).Add(mesh);
            mesh.AddReference();
            group ??= new VMeshBufferGroup(Pipeline);
            if (!group.Add(mesh))
            {
                if (group.IsEmpty)
                {
                    group.FreeBuffers();
                }
                group = new VMeshBufferGroup(Pipeline);
                if (!group.Add(mesh))
                {
                    Log.Warning($"couldnt add vmesh to vmeshlibrary? {name}");
                }
            }

            mesh.Release();
        }

        if (group != null && group.IsEmpty)
        {
            group.FreeBuffers();
        }
        return loaded;
    }

    public void FreeLibrary(IReadOnlyList<VMeshEntry>? library)
    {
        if (library == null)
        {
            return;
        }
        foreach (VMeshEntry mesh in library)
        {
            mesh.Release();
        }
    }

    public VMeshEntry? Find(uint nameCrc) => meshes.GetValueOrDefault(nameCrc);

    internal void Forget(uint nameCrc) => meshes.Remove(nameCrc);

    private VMeshEntry? Load(UtfEntry directory, string name)
    {
        uint crc = DacomCrc.Compute(name);
        if (Find(crc) is VMeshEntry shared)
        {
            shared.AddReference();
            return shared;
        }
        VMeshData? data = VMeshData.Read(directory);
        if (data == null)
        {
            Log.Error("couldnt load vmesh persistant data; bad version?");
            return null;
        }
        if ((data.Flags & VMeshData.GroupIndices) == 0)
        {
            Log.Warning($"mesh in old format: {name}");
            return null;
        }
        VMeshEntry mesh = new(this, name, crc, data);
        meshes[crc] = mesh;
        return mesh;
    }
}

public sealed class VMeshEntry
{
    private readonly VMeshLibrary library;
    private int references = 1;

    internal VMeshEntry(VMeshLibrary library, string name, uint nameCrc, VMeshData data)
    {
        this.library = library;
        Name = name;
        NameCrc = nameCrc;
        Data = data;
        Materials = new IMaterial?[data.Groups.Length];
    }

    public string Name { get; }

    public uint NameCrc { get; }

    public VMeshData Data { get; }

    public IMaterial?[] Materials { get; }

    public MaterialVertexBuffer VertexBuffer { get; internal set; }

    public MaterialIndexBuffer IndexBuffer { get; internal set; }

    internal VMeshBufferGroup? Group { get; set; }

    internal void AddReference() => references++;

    internal void Release()
    {
        if (--references <= 0)
        {
            library.Forget(NameCrc);
            Group?.Remove(this);
        }
    }

    public VertexBufferDescription Describe(int start, int count)
    {
        VertexBufferDescription description = new()
        {
            Flags = VertexBufferDescription.ArrayOfStructures,
            Format = Data.VertexFormat,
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

internal sealed class VMeshBufferGroup(RenderPipeline pipeline)
{
    private readonly List<VMeshEntry> meshes = [];
    private uint vertexCount;
    private uint indexCount;
    private uint vertexFormat;
    private uint vertexBuffer;
    private uint indexBuffer;

    public bool IsEmpty => meshes.Count == 0;

    public bool Add(VMeshEntry mesh)
    {
        if (mesh.Group == this)
        {
            return true;
        }
        VMeshData data = mesh.Data;
        if (vertexFormat == 0)
        {
            vertexFormat = data.VertexFormat;
        }
        if (vertexFormat != data.VertexFormat)
        {
            return false;
        }
        vertexCount += (uint)data.VertexCount;
        indexCount += (uint)data.Indices.Length;
        mesh.Group?.Remove(mesh);
        mesh.Group = this;
        meshes.Add(mesh);
        return true;
    }

    public int Remove(VMeshEntry mesh)
    {
        if (mesh.Group != this)
        {
            return -1;
        }
        vertexCount -= (uint)mesh.Data.VertexCount;
        indexCount -= (uint)mesh.Data.Indices.Length;
        if (!meshes.Remove(mesh))
        {
            return -1;
        }
        mesh.Group = null;
        if (meshes.Count == 0)
        {
            FreeBuffers();
        }
        return meshes.Count;
    }

    public void FreeBuffers()
    {
        vertexFormat = 0;
        DestroyVertexBuffer();
        DestroyIndexBuffer();
    }

    public void DestroyVertexBuffer()
    {
        pipeline.DestroyVertexBuffer(vertexBuffer);
        vertexBuffer = 0;
    }

    public void DestroyIndexBuffer()
    {
        pipeline.DestroyIndexBuffer(indexBuffer);
        indexBuffer = 0;
    }

    public GraphicsResult SelectVertexBuffer()
    {
        GraphicsResult result = pipeline.SelectVertexBuffer(vertexBuffer);
        if (result >= 0)
        {
            return result;
        }

        DestroyVertexBuffer();
        result = pipeline.CreateVertexBuffer(vertexFormat, vertexCount, 0, out vertexBuffer);
        if (result < 0)
        {
            return result;
        }
        uint start = 0;
        if (PipelineAccess.LockVertices(pipeline, vertexBuffer, vertexCount, ref start, out nint memory) >= 0)
        {
            int stride = VertexFormat.Size(vertexFormat);
            Span<byte> locked = PipelineAccess.Locked<byte>(memory, (int)vertexCount * stride);
            uint offset = 0;
            foreach (VMeshEntry mesh in meshes)
            {
                int count = mesh.Data.VertexCount;
                mesh.Describe(0, count).Copy(locked[((int)offset * stride)..], vertexFormat, 0, count);
                mesh.VertexBuffer = new MaterialVertexBuffer(vertexBuffer, vertexFormat, offset);
                offset += (uint)count;
            }
            pipeline.UnlockVertexBuffer(vertexBuffer);
        }
        return pipeline.SelectVertexBuffer(vertexBuffer);
    }

    public GraphicsResult SelectIndexBuffer(uint baseVertex)
    {
        GraphicsResult result = pipeline.SelectIndexBuffer(indexBuffer, baseVertex);
        if (result >= 0)
        {
            return result;
        }

        DestroyIndexBuffer();
        result = pipeline.CreateIndexBuffer(indexCount, 0, out indexBuffer);
        if (result < 0)
        {
            return result;
        }
        uint start = 0;
        if (PipelineAccess.LockIndices(pipeline, indexBuffer, indexCount, ref start, out nint memory) >= 0)
        {
            Span<ushort> destination = PipelineAccess.Locked<ushort>(memory, (int)indexCount);
            int written = 0;
            uint baseIndex = 0;
            foreach (VMeshEntry mesh in meshes)
            {
                VMeshData data = mesh.Data;
                if ((data.Flags & VMeshData.GroupIndices) != 0)
                {
                    int source = 0;
                    foreach (VMeshGroup group in data.Groups)
                    {
                        for (int index = 0; index < group.IndexCount; index++)
                        {
                            destination[written++] = (ushort)(data.Indices[source++] + group.StartVertex);
                        }
                    }
                }
                else
                {
                    data.Indices.CopyTo(destination[written..]);
                    written += data.Indices.Length;
                }
                mesh.IndexBuffer = new MaterialIndexBuffer(indexBuffer, baseIndex);
                baseIndex += (uint)data.Indices.Length;
            }
            pipeline.UnlockIndexBuffer(indexBuffer);
        }
        return pipeline.SelectIndexBuffer(indexBuffer, baseVertex);
    }
}
