using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Profile;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials;

public interface IMaterialBatcherCallback
{
    void BeginPrimitive(object? clientObject, object? clientRoom);
}

public class MaterialBatcher : MaterialLibrary
{
    public const uint BatchMapByType = 1;

    public const uint BatchMapByName = 2;

    public const int BinCount = 2;

    public const uint SortByState = 1;

    public const uint SortDepthAscending = 2;

    public const uint SortDepthDescending = 3;

    public const uint SortTrianglesAscending = 4;

    public const uint SortTrianglesDescending = 5;

    public const uint SortBackToFront = 6;

    public const uint SortFrontToBack = 7;

    private sealed class Record
    {
        public required MaterialContext Context;
        public Transform ObjectToView;
        public uint Type;
        public int StartVertex;
        public int VertexCount;
        public int StartIndex;
        public int IndexCount;
        public MaterialRenderFlags Flags;
        public object? ClientObject;
        public object? ClientRoom;
        public float Depth;
        public bool OwnsIndices;
    }

    private sealed class Bin(int priority, uint sortOrder)
    {
        public int Priority = priority;
        public uint SortOrder = sortOrder;
        public readonly SortedDictionary<long, (BatchedMaterial Material, List<Record> Records)> Batches = [];
        public int Count;

        public void Clear()
        {
            Count = 0;
            Batches.Clear();
        }
    }

    private readonly record struct BatchMap(uint Type, MaterialPattern Pattern);

    private readonly record struct SortEntry(MaterialFlags MaterialFlags, float Depth, Record Record, BatchedMaterial Batched);

    private readonly record struct SortTriangle(float Depth, ushort Index0, ushort Index1, ushort Index2);

    private readonly List<BatchMap> batchMaps = [];
    private readonly int[] binOrder = [0, 1];
    private readonly Bin[] bins = [new(-1, SortByState), new(1, SortDepthAscending)];
    private Bin currentBin;

    public MaterialBatcher(Func<RenderPipeline> pipeline, Func<TextureLibrary?> textures)
        : base(pipeline, textures)
    {
        currentBin = bins[0];
    }

    public IMaterialBatcherCallback? Callback { get; set; }

    public object? ClientObject { get; set; }

    public object? ClientRoom { get; set; }

    public override void Initialize()
    {
        base.Initialize();
        foreach (string line in ProfileFile.Dacom?.Section("BatchedMaterials")?.Lines ?? [])
        {
            int equals = line.IndexOf('=');
            if (equals < 0)
            {
                continue;
            }
            string keyword = TrimEnd(SkipBlanks(line[..(equals + 1)]), "=; \t");
            string pattern = TrimEnd(SkipBlanks(line[(equals + 1)..]), "; \t");
            if (string.Equals(keyword, "type", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchMap(BatchMapByType, pattern);
            }
            else if (string.Equals(keyword, "name", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchMap(BatchMapByName, pattern);
            }
        }
        uint sortOrder = ProfileFile.Dacom?.Section("MaterialBatcher")?.GetUnsigned("Bin1SortOrder", SortDepthAscending) ?? SortDepthAscending;
        binOrder[0] = 0;
        binOrder[1] = 1;
        bins[0] = new Bin(-1, SortByState);
        bins[1] = new Bin(1, sortOrder);
        currentBin = bins[0];
    }

    public bool IsBatched(string materialName, string materialType)
    {
        foreach (BatchMap map in batchMaps)
        {
            string? subject = map.Type == BatchMapByType ? materialType : map.Type == BatchMapByName ? materialName : null;
            if (map.Pattern.Match(subject))
            {
                return true;
            }
        }
        return false;
    }

    protected override IMaterial? CreateMaterialEntry(string materialName, string typeName, bool useMaps)
    {
        uint crc = Engine.Components.DacomCrc.Compute(materialName);
        string name = LowerName(materialName);
        string type = CutName(typeName);
        string resolved = (useMaps ? MatchMaterialMap(name, type) : null) ?? type;
        if (!IsBatched(name, resolved))
        {
            return base.CreateMaterialEntry(name, resolved, false);
        }
        BatchedMaterial batched = new();
        batched.SetSuperType(resolved);
        return AddEntry(crc, name, batched);
    }

    public void AddBatchMap(uint mapType, string pattern)
    {
        batchMaps.Add(new BatchMap(mapType, new MaterialPattern(pattern)));
    }

    public void SetCurrentBin(uint bin)
    {
        if (bin >= BinCount)
        {
            return;
        }
        currentBin = bins[bin];
    }

    public void SetBinSortOrder(uint bin, uint sortOrder)
    {
        if (bin >= BinCount)
        {
            return;
        }
        bins[bin].SortOrder = sortOrder;
    }

    public void SetBinPriority(uint bin, int priority)
    {
        if (bin >= BinCount)
        {
            return;
        }
        bins[bin].Priority = priority;
        binOrder[0] = -1;
        binOrder[1] = -1;
        int count = 0;
        int append = 0;
        for (int placed = 0; placed < BinCount; placed++)
        {
            if (bins[placed].Priority < 0)
            {
                continue;
            }
            int position = 0;
            if (count != 0)
            {
                int key = bins[bin].Priority;
                while (true)
                {
                    int ordered = binOrder[position];
                    if (key < bins[ordered].Priority)
                    {
                        if (ordered == 0)
                        {
                            binOrder[0] = binOrder[1];
                        }
                        binOrder[ordered] = placed;
                        break;
                    }
                    if (++position >= count)
                    {
                        break;
                    }
                }
            }
            if (position == count)
            {
                binOrder[append++] = placed;
                count++;
            }
        }
    }

    public void Flush(bool clear)
    {
        foreach (int order in binOrder)
        {
            if ((uint)order >= BinCount || bins[order].Count == 0)
            {
                continue;
            }
            RenderBin(bins[order]);
            if (clear)
            {
                bins[order].Clear();
            }
        }
    }

    public bool QueuePrimitive(BatchedMaterial material, MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, float depth, MaterialRenderFlags flags)
    {
        Bin bin = currentBin;
        if (bin.Priority < 0)
        {
            material.SuperApply(context);
            material.SuperRender(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
            return material.SuperUnapply(context);
        }

        bin.Count++;
        if (!bin.Batches.TryGetValue(material.Serial, out (BatchedMaterial Material, List<Record> Records) batch))
        {
            batch = (material, []);
            bin.Batches[material.Serial] = batch;
        }

        bool prebound = (flags & MaterialRenderFlags.Prebound) != 0;
        bool persistentIndices = (flags & MaterialRenderFlags.PersistentIndices) != 0;
        MaterialContext copy = new()
        {
            Instance = context.Instance,
            Material = context.Material,
            ComponentContext = context.ComponentContext,
            ObjectToWorld = context.ObjectToWorld,
            WorldToView = context.WorldToView,
            VertexBuffer = prebound ? context.VertexBuffer ?? default(MaterialVertexBuffer) : null,
            IndexBuffer = prebound ? context.IndexBuffer ?? default(MaterialIndexBuffer) : null,
            Vertices = (flags & MaterialRenderFlags.PersistentVertices) != 0 ? context.Vertices : CopyVertices(context.Vertices!),
            Indices = persistentIndices ? context.Indices : context.Indices.Slice(startIndex, indexCount).ToArray(),
        };
        batch.Records.Add(new Record
        {
            Context = copy,
            ObjectToView = context.WorldToView * context.ObjectToWorld,
            Type = primitiveType,
            StartVertex = startVertex,
            VertexCount = vertexCount,
            StartIndex = persistentIndices ? startIndex : 0,
            IndexCount = indexCount,
            Flags = flags,
            Depth = depth,
            ClientObject = ClientObject,
            ClientRoom = ClientRoom,
            OwnsIndices = !persistentIndices,
        });
        return true;
    }

    private static VertexBufferDescription CopyVertices(VertexBufferDescription vertices)
    {
        VertexBufferDescription copy = new() { Flags = vertices.Flags, Format = vertices.Format, VertexCount = vertices.VertexCount };
        copy.Positions = CopyItem(vertices.Positions, vertices.VertexCount);
        copy.Normals = CopyItem(vertices.Normals, vertices.VertexCount);
        copy.Colors = CopyItem(vertices.Colors, vertices.VertexCount);
        for (int set = 0; set < VertexBufferDescription.MapChannels; set++)
        {
            copy.MapCoordinates[set] = CopyItem(vertices.MapCoordinates[set], vertices.VertexCount);
        }
        return copy;
    }

    private static VertexItem CopyItem(VertexItem stream, int vertexCount) => stream with
    {
        Data = stream.Data.IsEmpty ? default : stream.Data[..(stream.Stride * stream.Count)].ToArray(),
        Indices = stream.Indices.IsEmpty ? default : stream.Indices[..vertexCount].ToArray(),
    };

    private void RenderBin(Bin bin)
    {
        switch (bin.SortOrder)
        {
            case SortByState:
                Log.Warning("MaterialBatcher: sort statte not well implemented, contact stravis\n");
                break;
            case SortDepthAscending:
            case SortDepthDescending:
            case SortTrianglesAscending:
            case SortTrianglesDescending:
                RenderSorted(bin);
                break;
            case SortBackToFront:
            case SortFrontToBack:
                Log.Notice("IMB_SO_PRIM_BACK_TO_FRONT/FRONT_TO_BACK sort order unimplemented, contact pbleisch\n");
                break;
        }
    }

    private static (float X, float Y, float Z, float T) DepthRow(in Transform objectToView) =>
        (objectToView.Orientation.M02, objectToView.Orientation.M12, objectToView.Orientation.M22, objectToView.Translation.Z);

    private static List<SortEntry> BuildSortEntries(Bin bin)
    {
        List<SortEntry> entries = [];
        foreach ((BatchedMaterial batched, List<Record> records) in bin.Batches.Values)
        {
            MaterialFlags materialFlags = batched.Inner?.Flags ?? MaterialFlags.None;
            foreach (Record record in records)
            {
                float depth;
                if ((record.Flags & MaterialRenderFlags.HasDepth) != 0)
                {
                    depth = -record.Depth;
                }
                else
                {
                    (float zx, float zy, float zz, float zt) = DepthRow(record.ObjectToView);
                    VertexItem positions = record.Context.Vertices!.Positions;
                    ReadOnlySpan<byte> data = positions.Data.Span;
                    float sum = 0.0f;
                    for (int offset = 0; offset < positions.Stride * positions.Count; offset += positions.Stride)
                    {
                        float x = BitConverter.ToSingle(data[offset..]);
                        float y = BitConverter.ToSingle(data[(offset + 4)..]);
                        float z = BitConverter.ToSingle(data[(offset + 8)..]);
                        sum = sum + (zz * z + zy * y) + zx * x + zt;
                    }
                    depth = sum / positions.Count;
                }
                entries.Add(new SortEntry(materialFlags, depth, record, batched));
            }
        }
        return entries;
    }

    private static int CompareAscending(float a, float b) => a < b ? -1 : a != b ? 1 : 0;

    private static int CompareDescending(float a, float b) => a > b ? -1 : a != b ? 1 : 0;

    private static void SortTriangles(Bin bin, Record record)
    {
        (float zx, float zy, float zz, float zt) = DepthRow(record.ObjectToView);
        VertexItem positionItem = record.Context.Vertices!.Positions;
        ReadOnlySpan<byte> positions = positionItem.Data.Span;
        ReadOnlySpan<uint> positionIndices = positionItem.Indices.Span;
        ReadOnlySpan<ushort> indices = record.Context.Indices.Span[record.StartIndex..];
        int triangleCount = record.IndexCount / 3;
        SortTriangle[] triangles = new SortTriangle[triangleCount];
        Span<ushort> corners = new ushort[3];
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            indices.Slice(triangle * 3, 3).CopyTo(corners);
            float sum = 0.0f;
            foreach (int corner in (ReadOnlySpan<int>)[1, 2, 0])
            {
                int position = (int)(positionIndices.IsEmpty ? corners[corner] : positionIndices[corners[corner]]) * 12;
                float x = BitConverter.ToSingle(positions[position..]);
                float y = BitConverter.ToSingle(positions[(position + 4)..]);
                float z = BitConverter.ToSingle(positions[(position + 8)..]);
                sum = sum + zz * z + zy * y + zx * x + zt;
            }
            triangles[triangle] = new SortTriangle(sum * 0.33333334f, corners[0], corners[1], corners[2]);
        }
        if (bin.SortOrder == SortTrianglesAscending)
        {
            CSort.QuickSort<SortTriangle>(triangles, (a, b) => CompareAscending(a.Depth, b.Depth));
        }
        else if (bin.SortOrder == SortTrianglesDescending)
        {
            CSort.QuickSort<SortTriangle>(triangles, (a, b) => CompareDescending(a.Depth, b.Depth));
        }
        ushort[] sorted = record.OwnsIndices ? (ushort[])record.Context.Indices.ToArray() : new ushort[triangleCount * 3];
        if (!record.OwnsIndices)
        {
            record.StartIndex = 0;
        }
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            sorted[record.StartIndex + triangle * 3] = triangles[triangle].Index0;
            sorted[record.StartIndex + triangle * 3 + 1] = triangles[triangle].Index1;
            sorted[record.StartIndex + triangle * 3 + 2] = triangles[triangle].Index2;
        }
        record.Context.Indices = sorted;
        record.OwnsIndices = true;
    }

    private void RenderSorted(Bin bin)
    {
        List<SortEntry> list = BuildSortEntries(bin);
        SortEntry[] entries = [.. list];
        bool triangleSort = bin.SortOrder is SortTrianglesAscending or SortTrianglesDescending;
        if (bin.SortOrder is SortDepthAscending or SortTrianglesAscending)
        {
            CSort.QuickSort<SortEntry>(entries, (a, b) => CompareAscending(a.Depth, b.Depth));
        }
        else
        {
            CSort.QuickSort<SortEntry>(entries, (a, b) => CompareDescending(a.Depth, b.Depth));
        }

        RenderPipeline pipeline = Services.Pipeline;
        BatchedMaterial? applied = null;
        MaterialContext? appliedContext = null;
        object? lastObject = null;
        foreach (SortEntry entry in entries)
        {
            Record record = entry.Record;
            if (triangleSort)
            {
                SortTriangles(bin, record);
            }

            if ((record.Flags & MaterialRenderFlags.Prebound) != 0)
            {
                MaterialVertexBuffer vertexBuffer = record.Context.VertexBuffer!.Value;
                MaterialIndexBuffer indexBuffer = record.Context.IndexBuffer!.Value;
                if (pipeline.SelectVertexBuffer(vertexBuffer.Handle) < GraphicsResult.Ok || pipeline.SelectIndexBuffer(indexBuffer.Handle, vertexBuffer.BaseVertex) < GraphicsResult.Ok)
                {
                    record.Flags &= ~MaterialRenderFlags.Prebound;
                }
            }

            if (MaterialStates.ViewSpaceLights(pipeline))
            {
                pipeline.SetModelView(record.ObjectToView);
            }
            else
            {
                pipeline.SetWorld(record.Context.ObjectToWorld);
                pipeline.SetView(record.Context.WorldToView);
            }

            if (applied != entry.Batched || (entry.MaterialFlags & MaterialFlags.ApplyPerPrimitive) != 0)
            {
                applied?.SuperUnapply(appliedContext);
                applied = entry.Batched;
                applied.SuperApply(record.Context);
            }

            if (Callback != null && (record.ClientObject == null || !Equals(lastObject, record.ClientObject)))
            {
                Callback.BeginPrimitive(record.ClientObject, record.ClientRoom);
                lastObject = record.ClientObject;
            }

            appliedContext = record.Context;
            applied.SuperRender(record.Context, record.Type, record.StartVertex, record.VertexCount, record.StartIndex, record.IndexCount, record.Flags);
        }

        if (appliedContext != null)
        {
            applied!.SuperUnapply(appliedContext);
        }
    }
}
