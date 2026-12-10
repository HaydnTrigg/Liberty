using System;
using System.Collections.Generic;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed unsafe partial class RenderPipeline
{
    private const uint ReadFlag = 1;
    private const uint ScratchIndexCount = 0x4000;
    private const uint ManagedGranularity = 1024;

    private readonly HandleTable<GeometryBuffer> vertexBuffers = new();
    private readonly HandleTable<GeometryBuffer> indexBuffers = new();
    private GeometryBuffer? scratchIndices;
    private uint copyVertexBuffer;

    private readonly Dictionary<uint, (uint Format, uint Count)> managedBuffers = [];
    private readonly List<uint> availableBuffers = [];

    private uint selectedVertexBuffer;
    private uint selectedIndexBuffer;
    private uint selectedBaseVertex;

    private GeometryBuffer? VertexBufferOf(uint id) => id == 0 || id == SpecialId ? null : vertexBuffers.Get(id);

    private GeometryBuffer? IndexBufferOf(uint id) => id == SpecialId ? scratchIndices : id == 0 ? null : indexBuffers.Get(id);

    private void StartResources()
    {
        scratchIndices = new GeometryBuffer(device!, isIndexBuffer: true, dynamic: true);
    }

    private void StopResources()
    {
        ReleaseBufferMemory();
        foreach (GeometryBuffer buffer in vertexBuffers.Values)
        {
            buffer.Dispose();
        }
        foreach (GeometryBuffer buffer in indexBuffers.Values)
        {
            buffer.Dispose();
        }
        vertexBuffers.Clear();
        indexBuffers.Clear();
        scratchIndices = null;
        copyVertexBuffer = 0;
        StopTextures();
        StopDrawing();
    }

    private void ReleaseBufferMemory()
    {
        Array.Clear(stageTextures);
        selectedVertexBuffer = 0;
        selectedIndexBuffer = 0;
        selectedBaseVertex = 0;
        foreach (GeometryBuffer buffer in vertexBuffers.Values)
        {
            buffer.Release();
        }
        foreach (GeometryBuffer buffer in indexBuffers.Values)
        {
            buffer.Release();
        }
        CleanupVertexBuffers();
        scratchIndices?.Release();
    }

    private void CreateBufferMemory() => scratchIndices!.Create(0, ScratchIndexCount);

    public GraphicsResult CreateVertexBuffer(uint vertexFormat, uint count, uint flags, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer buffer = new(device, isIndexBuffer: false, dynamic: (flags & ReadFlag) != 0);
        if (!buffer.Create(vertexFormat, count))
        {
            Log.Warning("ressize_vb: couldnt resize vb");
            return GraphicsResult.Failed;
        }
        id = vertexBuffers.Add(buffer);
        return GraphicsResult.Ok;
    }

    public void DestroyVertexBuffer(uint id)
    {
        if (device == null)
        {
            return;
        }
        GeometryBuffer? buffer = id == 0 || id == SpecialId ? null : vertexBuffers.Remove(id);
        if (buffer == null)
        {
            return;
        }
        if (selectedVertexBuffer == id)
        {
            SelectVertexBufferOrNone(0);
        }
        buffer.Dispose();
    }

    public GraphicsResult LockVertexBuffer(uint id, uint* start, uint count, out void* data)
    {
        data = null;
        GeometryBuffer? buffer = device != null ? VertexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        byte* locked = buffer.Lock(start != null ? *start : 0, count, out uint startAt);
        if (locked == null)
        {
            Log.Warning("vb_lock: the vertex buffer could not be locked");
            return GraphicsResult.Failed;
        }
        if (start != null)
        {
            *start = startAt;
        }
        data = locked;
        return GraphicsResult.Ok;
    }

    public void UnlockVertexBuffer(uint id)
    {
        GeometryBuffer? buffer = device != null ? VertexBufferOf(id) : null;
        if (buffer == null)
        {
            return;
        }
        if (Tracing)
        {
            buffer.KeepCopy();
        }
        buffer.Unlock();
    }

    public GraphicsResult SelectVertexBuffer(uint id)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (id == 0)
        {
            SelectVertexBufferOrNone(0);
            return GraphicsResult.Failed;
        }
        if (id == SpecialId)
        {
            id = selectedVertexBuffer;
        }
        GeometryBuffer? buffer = VertexBufferOf(id);
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Failed;
        }
        SelectVertexBufferOrNone(id);
        return GraphicsResult.Ok;
    }

    private void SelectVertexBufferOrNone(uint id) => selectedVertexBuffer = id;

    public GraphicsResult IsVertexBuffer(uint id) =>
        device != null && VertexBufferOf(id) is { HasMemory: true } ? GraphicsResult.Ok : GraphicsResult.Failed;

    public GraphicsResult GetVertexBuffer(uint id, out uint vertexFormat, out void* locked)
    {
        vertexFormat = 0;
        locked = null;
        GeometryBuffer? buffer = device != null ? VertexBufferOf(id) : null;
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Failed;
        }
        vertexFormat = buffer.VertexFormat;
        locked = buffer.Locked;
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetCopyVertexBuffer(uint vertexFormat, uint count, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (copyVertexBuffer == 0)
        {
            copyVertexBuffer = vertexBuffers.Add(new GeometryBuffer(device, isIndexBuffer: false, dynamic: true));
        }
        GeometryBuffer buffer = vertexBuffers.Get(copyVertexBuffer)!;
        if (!buffer.Create(vertexFormat, Math.Max(buffer.HasMemory ? buffer.Count : 0, count)))
        {
            return GraphicsResult.Failed;
        }
        id = copyVertexBuffer;
        SelectVertexBufferOrNone(id);
        return GraphicsResult.Ok;
    }

    public GraphicsResult AcquireVertexBuffer(uint vertexFormat, uint count, out VertexAcquire acquired)
    {
        acquired = default;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        uint items = vertexFormat & ~VertexFormat.TextureCountMask;
        uint sets = vertexFormat & VertexFormat.TextureCountMask;
        for (int index = 0; index < availableBuffers.Count; index++)
        {
            uint id = availableBuffers[index];
            (uint format, uint size) = managedBuffers[id];
            if ((format & ~VertexFormat.TextureCountMask & items) != items || (format & VertexFormat.TextureCountMask) != sets || size < count)
            {
                continue;
            }
            uint start = 0;
            if (LockVertexBuffer(id, &start, count, out void* data) != GraphicsResult.Ok)
            {
                continue;
            }
            acquired = new VertexAcquire { VertexBuffer = id, VertexFormat = format, Offset = start, Data = data };
            SelectVertexBufferOrNone(id);
            availableBuffers.RemoveAt(index);
            return GraphicsResult.Ok;
        }

        uint newCount = Math.Max(ManagedGranularity, (count + ManagedGranularity - 1) / ManagedGranularity * ManagedGranularity);
        if (CreateVertexBuffer(vertexFormat, newCount, ReadFlag, out uint created) != GraphicsResult.Ok)
        {
            Log.Warning("acquire_vertex_buffer: create_vb failed");
            return GraphicsResult.Failed;
        }
        uint offset = 0;
        if (LockVertexBuffer(created, &offset, count, out void* memory) != GraphicsResult.Ok)
        {
            Log.Warning("acquire_vertex_buffer: lock_vb failed");
            DestroyVertexBuffer(created);
            return GraphicsResult.Failed;
        }
        acquired = new VertexAcquire { VertexBuffer = created, VertexFormat = vertexFormat, Offset = offset, Data = memory };
        SelectVertexBufferOrNone(created);
        managedBuffers[created] = (vertexFormat, newCount);
        Log.Notice($"acquire_vertex_buffer: {managedBuffers.Count} managed vertex buffers");
        return GraphicsResult.Ok;
    }

    public void ReleaseVertexBuffer(uint id)
    {
        if (id == 0)
        {
            return;
        }
        GeometryBuffer? buffer = VertexBufferOf(id);
        if (Tracing)
        {
            buffer?.KeepCopy();
        }
        bool unlocked = buffer?.Unlock() == true;
        if (!unlocked)
        {
            Log.Warning("release_vertex_buffer: the vertex buffer was not locked");
        }
        if (managedBuffers.ContainsKey(id))
        {
            availableBuffers.Add(id);
        }
    }

    public void CleanupVertexBuffers()
    {
        if (device == null)
        {
            return;
        }
        if (copyVertexBuffer != 0)
        {
            vertexBuffers.Get(copyVertexBuffer)?.Release();
        }
        foreach (uint id in managedBuffers.Keys)
        {
            DestroyVertexBuffer(id);
        }
        managedBuffers.Clear();
        availableBuffers.Clear();
        selectedVertexBuffer = 0;
        selectedIndexBuffer = 0;
    }

    public GraphicsResult CreateIndexBuffer(uint count, uint flags, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        GeometryBuffer buffer = new(device, isIndexBuffer: true, dynamic: (flags & ReadFlag) != 0);
        if (!buffer.Create(0, count))
        {
            Log.Warning("create_ib: the index buffer could not be made");
            return GraphicsResult.Failed;
        }
        id = indexBuffers.Add(buffer);
        return GraphicsResult.Ok;
    }

    public void DestroyIndexBuffer(uint id)
    {
        if (device == null)
        {
            return;
        }
        GeometryBuffer? buffer = id == 0 || id == SpecialId ? null : indexBuffers.Remove(id);
        if (buffer == null)
        {
            return;
        }
        if (selectedIndexBuffer == id)
        {
            selectedIndexBuffer = 0;
        }
        buffer.Dispose();
    }

    public GraphicsResult LockIndexBuffer(uint id, uint* start, uint count, out void* data)
    {
        data = null;
        GeometryBuffer? buffer = device != null ? IndexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        byte* locked = buffer.Lock(start != null ? *start : 0, count, out uint startAt);
        if (locked == null)
        {
            Log.Warning("ib_lock: the index buffer could not be locked");
            return GraphicsResult.Failed;
        }
        if (start != null)
        {
            *start = startAt;
        }
        data = locked;
        return GraphicsResult.Ok;
    }

    public GraphicsResult UnlockIndexBuffer(uint id)
    {
        GeometryBuffer? buffer = device != null ? IndexBufferOf(id) : null;
        if (buffer == null)
        {
            return GraphicsResult.Invalid;
        }
        return buffer.Unlock() ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    public GraphicsResult SelectIndexBuffer(uint id, uint baseVertex)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (id == 0)
        {
            selectedIndexBuffer = 0;
            selectedBaseVertex = 0;
            return GraphicsResult.Failed;
        }
        GeometryBuffer? buffer = IndexBufferOf(id);
        if (buffer == null || !buffer.HasMemory)
        {
            return GraphicsResult.Failed;
        }
        selectedIndexBuffer = id;
        selectedBaseVertex = baseVertex;
        return GraphicsResult.Ok;
    }

    public GraphicsResult IsIndexBuffer(uint id) =>
        device != null && IndexBufferOf(id) is { HasMemory: true } ? GraphicsResult.Ok : GraphicsResult.Failed;
}
