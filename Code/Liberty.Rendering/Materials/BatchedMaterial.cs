using System;
using Liberty.Engine.Meshes;
using Liberty.Files;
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

    public bool SuperRender(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) =>
        Inner != null && Inner.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);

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
            Bin = Inner.IsTranslucent ? 1u : 0u;
        }
        return result;
    }

    public bool Update(float seconds) => Inner != null && Inner.Update(seconds);

    public bool Apply(MaterialContext? context) => true;

    public bool Unapply(MaterialContext? context) => true;

    public bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (Inner == null)
        {
            return false;
        }
        MaterialBatcher batcher = Batcher;
        batcher.SetCurrentBin(Bin);
        float depth = 0.0f;
        if (options.Sorted)
        {
            options = options with { HasDepth = true };
            depth = -(context.WorldToView * context.ObjectToWorld.Translation).Z;
        }
        return batcher.QueuePrimitive(this, context, primitiveType, startVertex, vertexCount, startIndex, indexCount, depth, options);
    }

    private MaterialBatcher Batcher => _batcher ?? throw new InvalidOperationException("The material has no batcher.");

    public string Name => Inner?.Name ?? "";

    public void SetName(string name) => Inner?.SetName(name);

    public string TypeName => Inner?.TypeName ?? "BatchedMaterial";

    public uint PassCount => Inner?.PassCount ?? 0;

    public bool IsTranslucent => Inner?.IsTranslucent ?? false;

    public bool DrawsOpacityPass => Inner?.DrawsOpacityPass ?? false;

    public bool IsTwoSided => Inner?.IsTwoSided ?? false;

    public bool AppliesPerPrimitive => Inner?.AppliesPerPrimitive ?? false;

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
