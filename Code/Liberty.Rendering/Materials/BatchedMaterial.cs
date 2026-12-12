using Liberty.Engine.Meshes;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public sealed class BatchedMaterial : IMaterial
{
    public const uint NoBin = 0xFFFFFFFF;

    private static long s_created;
    private MaterialBatcher? _batcher;

    internal long Serial { get; } = System.Threading.Interlocked.Increment(ref s_created);

    public IMaterial? Inner { get; private set; }

    public uint Bin { get; set; } = NoBin;

    public void SetSuperType(string typeName)
    {
        Inner = MaterialTypes.Create(typeName);
        if (Inner == null)
        {
            Log.Notice($"Batched material references invalid super type ({typeName})\n");
        }
    }

    public void SuperApply(MaterialContext? context)
    {
        if (Inner != null)
        {
            Inner.Apply(context);
        }
    }

    public bool SuperUnapply(MaterialContext? context) => Inner != null && Inner.Unapply(context);

    public bool SuperRender(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        Inner != null && Inner.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);

    public bool Initialize(MaterialServices services)
    {
        _batcher = services.Batcher;
        if (_batcher == null)
        {
            Log.Error("BatchedMaterial: initialize: unable to acquire IID_IMaterialBatcher");
            return false;
        }
        return Inner != null && Inner.Initialize(services);
    }

    public bool Load(UtfArchive archive, UtfEntry directory)
    {
        if (Inner == null)
        {
            return false;
        }
        Bin = MeshFile.Read(directory, "Bin") is byte[] { Length: >= 4 } bin ? System.BitConverter.ToUInt32(bin) : NoBin;
        return Inner.Load(archive, directory);
    }

    public bool Verify(uint maxPasses, float maxDetailLevel)
    {
        if (Inner == null)
        {
            return false;
        }
        bool result = Inner.Verify(maxPasses, maxDetailLevel);
        if (Bin == NoBin && result)
        {
            Bin = (Inner.Flags & MaterialFlags.Translucent) != 0 ? 1u : 0u;
        }
        return result;
    }

    public bool Update(float seconds) => Inner != null && Inner.Update(seconds);

    public bool Apply(MaterialContext? context) => true;

    public bool Unapply(MaterialContext? context) => true;

    public bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (Inner == null)
        {
            return false;
        }
        _batcher!.SetCurrentBin(Bin);
        float depth = 0.0f;
        if ((flags & MaterialRenderFlags.Sorted) != 0)
        {
            flags |= MaterialRenderFlags.HasDepth;
            depth = -(context.WorldToView * context.ObjectToWorld.Translation).Z;
        }
        return _batcher.QueuePrimitive(this, context, primitiveType, startVertex, vertexCount, startIndex, indexCount, depth, flags);
    }

    public string Name => Inner?.Name ?? "";

    public void SetName(string name) => Inner?.SetName(name);

    public string TypeName => Inner?.TypeName ?? "BatchedMaterial";

    public uint PassCount => Inner?.PassCount ?? 0;

    public MaterialFlags Flags => Inner != null ? Inner.Flags | MaterialFlags.Batched : 0;

    public int OptionCount => Inner?.OptionCount ?? 0;

    public bool GetOption(int index, out MaterialOption option)
    {
        option = default;
        return Inner != null && Inner.GetOption(index, out option);
    }

    public bool GetOptionValue(int index, out MaterialOptionValue value)
    {
        value = default;
        return Inner != null && Inner.GetOptionValue(index, out value);
    }

    public bool SetOptionValue(int index, in MaterialOptionValue value) => Inner != null && Inner.SetOptionValue(index, value);
}
