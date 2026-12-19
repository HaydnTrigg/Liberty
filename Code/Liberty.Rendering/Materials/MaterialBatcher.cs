using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files;
using Liberty.Files.Profile;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public sealed class MaterialBatcher(RenderPipeline pipeline)
{
    private sealed class Record
    {
        public required MaterialContext Context;
        public Transform ObjectToView;
        public PrimitiveType Type;
        public int StartVertex;
        public int VertexCount;
        public int StartIndex;
        public int IndexCount;
        public DrawOptions Options;
        public IBatchClient? Client;
        public float Depth;
    }

    private readonly record struct BatchMap(BatchMapType Type, MaterialPattern Pattern);

    private readonly record struct SortEntry(bool AppliesPerPrimitive, float Depth, Record Record, MaterialBase Material);

    private readonly List<BatchMap> _batchMaps = [];
    private readonly SortedDictionary<long, (MaterialBase Material, List<Record> Records)> _batches = [];
    private MaterialBin _currentBin = MaterialBin.Immediate;
    private long _serial;

    public bool Sorting { get; set; } = true;

    public IMaterialBatcherCallback? Callback { get; set; }

    public IBatchClient? Client { get; set; }

    public void Initialize()
    {
        foreach (string line in ProfileFile.Dacom.Section("BatchedMaterials").Lines)
        {
            int equals = line.IndexOf('=');
            if (equals < 0)
            {
                continue;
            }
            string keyword = MaterialLibrary.TrimEnd(MaterialLibrary.SkipBlanks(line[..(equals + 1)]), "=; \t");
            string pattern = MaterialLibrary.TrimEnd(MaterialLibrary.SkipBlanks(line[(equals + 1)..]), "; \t");
            if (string.Equals(keyword, "type", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchMap(BatchMapType.Type, pattern);
            }
            else if (string.Equals(keyword, "name", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchMap(BatchMapType.Name, pattern);
            }
        }
        _batches.Clear();
        Sorting = true;
        _currentBin = MaterialBin.Immediate;
    }

    public bool IsBatched(string materialName, string materialType)
    {
        foreach (BatchMap map in _batchMaps)
        {
            string? subject = map.Type == BatchMapType.Type ? materialType : map.Type == BatchMapType.Name ? materialName : null;
            if (map.Pattern.Match(subject))
            {
                return true;
            }
        }
        return false;
    }

    internal void Batch(MaterialBase material)
    {
        material.Batcher = this;
        material.Serial = ++_serial;
    }

    public void AddBatchMap(BatchMapType mapType, string pattern)
    {
        _batchMaps.Add(new BatchMap(mapType, new MaterialPattern(pattern)));
    }

    public void Flush(bool clear)
    {
        if (!Sorting || _batches.Count == 0)
        {
            return;
        }
        RenderSorted();
        if (clear)
        {
            _batches.Clear();
        }
    }

    internal void QueuePrimitive(MaterialBase material, MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, float depth, DrawOptions options)
    {
        if (material.Bin is MaterialBin.Immediate or MaterialBin.Sorted)
        {
            _currentBin = material.Bin;
        }
        if (_currentBin == MaterialBin.Immediate || !Sorting)
        {
            material.Apply(context);
            material.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            material.Unapply(context);
            return;
        }

        if (!_batches.TryGetValue(material.Serial, out (MaterialBase Material, List<Record> Records) batch))
        {
            batch = (material, []);
            _batches[material.Serial] = batch;
        }

        bool prebound = options.Prebound;
        bool persistentIndices = options.PersistentIndices;
        MaterialContext copy = new()
        {
            Instance = context.Instance,
            Material = context.Material,
            ComponentContext = context.ComponentContext,
            ObjectToWorld = context.ObjectToWorld,
            WorldToView = context.WorldToView,
            VertexBuffer = prebound ? context.VertexBuffer ?? default(MaterialVertexBuffer) : null,
            IndexBuffer = prebound ? context.IndexBuffer ?? default(MaterialIndexBuffer) : null,
            Vertices = options.PersistentVertices ? context.Vertices : CopyVertices(context.RequiredVertices),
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
            Options = options,
            Depth = depth,
            Client = Client,
        });
    }

    private static VertexBufferDescription CopyVertices(VertexBufferDescription vertices)
    {
        VertexBufferDescription copy = new()
        {
            IsArrayOfStructures = vertices.IsArrayOfStructures,
            IsIndexed = vertices.IsIndexed,
            Format = vertices.Format,
            VertexCount = vertices.VertexCount,
        };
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

    private static (float X, float Y, float Z, float T) DepthRow(in Transform objectToView) =>
        (objectToView.Orientation.M02, objectToView.Orientation.M12, objectToView.Orientation.M22, objectToView.Translation.Z);

    private List<SortEntry> BuildSortEntries()
    {
        List<SortEntry> entries = [];
        foreach ((MaterialBase material, List<Record> records) in _batches.Values)
        {
            bool appliesPerPrimitive = material.AppliesPerPrimitive;
            foreach (Record record in records)
            {
                float depth;
                if (record.Options.HasDepth)
                {
                    depth = -record.Depth;
                }
                else
                {
                    (float depthX, float depthY, float depthZ, float depthOffset) = DepthRow(record.ObjectToView);
                    VertexItem positions = record.Context.RequiredVertices.Positions;
                    ReadOnlySpan<byte> positionBytes = positions.Data.Span;
                    float sum = 0.0f;
                    for (int offset = 0; offset < positions.Stride * positions.Count; offset += positions.Stride)
                    {
                        float x = BitConverter.ToSingle(positionBytes[offset..]);
                        float y = BitConverter.ToSingle(positionBytes[(offset + 4)..]);
                        float z = BitConverter.ToSingle(positionBytes[(offset + 8)..]);
                        sum = sum + (depthZ * z + depthY * y) + depthX * x + depthOffset;
                    }
                    depth = sum / positions.Count;
                }
                entries.Add(new SortEntry(appliesPerPrimitive, depth, record, material));
            }
        }
        return entries;
    }

    private void RenderSorted()
    {
        List<SortEntry> entries = BuildSortEntries();
        entries.Sort((first, second) => first.Depth.CompareTo(second.Depth));

        MaterialBase? applied = null;
        MaterialContext? appliedContext = null;
        IBatchClient? lastClient = null;
        foreach (SortEntry entry in entries)
        {
            Record record = entry.Record;
            pipeline.SetObjectTransform(record.Context.WorldToView, record.Context.ObjectToWorld, true);

            if (applied != entry.Material || entry.AppliesPerPrimitive)
            {
                applied?.Unapply(appliedContext);
                applied = entry.Material;
                applied.Apply(record.Context);
            }

            if (Callback != null && (record.Client == null || !Equals(lastClient, record.Client)))
            {
                Callback.BeginPrimitive(record.Client);
                lastClient = record.Client;
            }

            appliedContext = record.Context;
            applied.Render(record.Context, record.Type, record.StartVertex, record.VertexCount, record.StartIndex, record.IndexCount, record.Options);
        }

        applied?.Unapply(appliedContext);
    }
}
