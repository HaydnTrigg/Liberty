using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class AlchemyRenderer
{
    private const uint ReadFlag = 1;

    private readonly FxAppearance?[] queueHeads = new FxAppearance?[4];
    private readonly FxAppearance?[] queueTails = new FxAppearance?[4];
    private readonly uint[] savedStates = new uint[6];
    private Transform parentTransform = Transform.Identity;
    private bool drawing;
    private readonly Func<TextureLibrary?> textureSource;
    private TextureLibrary? textures;

    internal FxDrawStatistics statistics;

    public AlchemyRenderer(AlchemyOptions options, RenderPipeline pipeline, TextureLibrary textures)
        : this(options, pipeline, () => textures)
    {
    }

    public AlchemyRenderer(AlchemyOptions options, RenderPipeline pipeline, Func<TextureLibrary?> textures)
    {
        Pipeline = pipeline;
        textureSource = textures;
        BasicPool = new FxPool<BasicParticle>(options.BasicPool);
        EffectParticlePool = new FxPool<EffectParticle>(options.ParticlePool);
        RectPool = new FxPool<RectParticle>(options.RectPool);
        PerpPool = new FxPool<PerpParticle>(options.PerpPool);
        MeshPool = new FxPool<MeshParticle>(options.MeshPool);
        OrientedPool = new FxPool<OrientedParticle>(options.OrientedPool);
        DustPool = new FxPool<DustParticle>(options.DustPool);
        BeamPool = new FxPool<BeamParticle>(options.BeamPool);
        MaxVertices = Math.Max(Math.Max(Math.Max(4 * options.BasicPool, 4 * options.RectPool), Math.Max(4 * options.PerpPool, 4 * options.OrientedPool)),
            Math.Max(4 * options.DustPool, 5 * options.BeamPool));
        MaxIndices = Math.Max(Math.Max(Math.Max(6 * options.BasicPool, 6 * options.RectPool), Math.Max(6 * options.PerpPool, 6 * options.OrientedPool)),
            Math.Max(6 * options.DustPool, 24 * options.BeamPool));
        BasicBatch = new FxDrawBatch(this);
        RectBatch = new FxDrawBatch(this);
        PerpBatch = new FxDrawBatch(this);
        OrientedBatch = new FxDrawBatch(this);
        DustBatch = new FxDrawBatch(this);
        BeamBatch = new FxDrawBatch(this);
        Nodes = new FxNodeLibrary(this);
        Root = CreateNode();
        Root.LifeSpan = float.MaxValue;
    }

    public FxNodeLibrary Nodes { get; }

    public FxRuntime Runtime { get; } = new();

    public FxNode Root { get; }

    public Action<FxNode>? RetireCallback { get; set; }

    public Func<uint, FxNode, FxNode?>? ParentCallback { get; set; }

    public IFxCamera? Camera { get; private set; }

    public bool Batching { get; set; }

    public (bool UseDynamicVertexBuffer, bool CopyToDynamicVertexBuffer) Settings { get; set; } = (true, true);

    public FxDrawStatistics Statistics => statistics;

    public uint VertexBuffer { get; private set; }

    internal RenderPipeline Pipeline { get; }

    internal TextureLibrary Textures => textures ??= textureSource() ??
        throw new InvalidOperationException("Alchemy: the texture library is not there yet.");

    internal int MaxVertices { get; }

    internal int MaxIndices { get; }

    internal FxPool<BasicParticle> BasicPool { get; }

    internal FxPool<EffectParticle> EffectParticlePool { get; }

    internal FxPool<RectParticle> RectPool { get; }

    internal FxPool<PerpParticle> PerpPool { get; }

    internal FxPool<MeshParticle> MeshPool { get; }

    internal FxPool<OrientedParticle> OrientedPool { get; }

    internal FxPool<DustParticle> DustPool { get; }

    internal FxPool<BeamParticle> BeamPool { get; }

    internal FxDrawBatch BasicBatch { get; }

    internal FxDrawBatch RectBatch { get; }

    internal FxDrawBatch PerpBatch { get; }

    internal FxDrawBatch OrientedBatch { get; }

    internal FxDrawBatch DustBatch { get; }

    internal FxDrawBatch BeamBatch { get; }

    public FxNode CreateNode()
    {
        FxNode node = new();
        node.Initialize(this, "FxNode");
        return node;
    }

    public bool CreateVertexBuffer()
    {
        if (VertexBuffer != 0)
        {
            Pipeline.DestroyVertexBuffer(VertexBuffer);
            VertexBuffer = 0;
        }
        uint format = VertexFormat.Xyz | VertexFormat.Diffuse | (1u << VertexFormat.TextureCountShift);
        if (Pipeline.CreateVertexBuffer(format, (uint)MaxVertices, ReadFlag, out uint buffer) < 0)
        {
            Log.Error("Alchemy unable to create Vertex Buffer.  Effects will not work");
            ReleaseVertexBuffer();
            return false;
        }
        VertexBuffer = buffer;
        return true;
    }

    public void ReleaseVertexBuffer()
    {
        if (VertexBuffer != 0)
        {
            Pipeline.DestroyVertexBuffer(VertexBuffer);
        }
        VertexBuffer = 0;
    }

    private static FxNode? NextInWalk(FxNode node, FxNode root)
    {
        if (node.firstChild != null)
        {
            return node.firstChild;
        }
        if (node == root)
        {
            return null;
        }
        if (node.nextSibling != null)
        {
            return node.nextSibling;
        }
        FxNode? next = null;
        FxNode up = node.parent!;
        do
        {
            if (up == root)
            {
                break;
            }
            next = up.nextSibling;
            up = up.parent!;
        }
        while (next == null);
        return next;
    }

    private void UpdateTransformChain(float seconds, FxNode? first)
    {
        for (FxNode? node = first; node != null; node = node.nextSibling)
        {
            node.UpdateTransform(seconds, parentTransform);
            FxNode? child = node.firstChild;
            if (child != null)
            {
                Transform saved = parentTransform;
                parentTransform = node.world;
                UpdateTransformChain(seconds, child);
                parentTransform = saved;
            }
        }
    }

    public void UpdateTransforms(float seconds, FxNode? root = null)
    {
        root ??= Root;
        parentTransform = Transform.Identity;
        root.UpdateTransform(seconds, parentTransform);
        parentTransform = root.world;
        UpdateTransformChain(seconds, root.firstChild);
    }

    private void UpdateChain(float seconds, FxNode? first)
    {
        FxNode? node = first;
        while (node != null)
        {
            FxNode? next = node.nextSibling;
            node.Update(seconds);
            if ((node.flags & FxNodeFlags.Expired) != 0)
            {
                Retire(node);
            }
            else if (node.firstChild != null)
            {
                UpdateChain(seconds, node.firstChild);
            }
            node = next;
        }
    }

    public void Update(float seconds, FxNode? root = null)
    {
        root ??= Root;
        root.Update(seconds);
        if ((root.flags & FxNodeFlags.Expired) != 0)
        {
            Retire(root);
            return;
        }
        UpdateChain(seconds, root.firstChild);
    }

    public bool Draw(IFxCamera camera, FxNode? root = null)
    {
        if (!drawing)
        {
            Log.Warning("You must call begin_draw method before call any draw method of Alchemy.\n");
            return false;
        }
        Camera = camera;
        root ??= Root;
        for (FxNode? node = root; node != null; node = NextInWalk(node, root))
        {
            node.Draw();
        }
        return true;
    }

    private static void AttachChild(FxNode parent, FxNode node)
    {
        node.parent = parent;
        if (parent.firstChild == null)
        {
            parent.firstChild = node;
            return;
        }
        int classId = node.ClassId;
        FxNode? previous = null;
        FxNode? next = parent.firstChild;
        while (next != null && next.ClassId <= classId)
        {
            previous = next;
            next = next.nextSibling;
        }
        if (previous != null)
        {
            previous.nextSibling = node;
        }
        else
        {
            parent.firstChild = node;
        }
        if (next != null)
        {
            next.previousSibling = node;
        }
        node.previousSibling = previous;
        node.nextSibling = next;
    }

    public bool AddNode(FxNode? parent, FxNode node)
    {
        if (parent == null || node.parent != null)
        {
            return false;
        }
        AttachChild(parent, node);
        parent.AddReference();
        node.AddReference();
        return true;
    }

    public bool AttachThroughCallback(uint context, FxNode node) => AddNode(ParentCallback?.Invoke(context, node), node);

    public bool RemoveNode(FxNode node)
    {
        FxNode? parent = node.parent;
        if (parent == null)
        {
            return false;
        }
        FxNode? previous = node.previousSibling;
        FxNode? next = node.nextSibling;
        if (previous != null)
        {
            previous.nextSibling = next;
        }
        if (next != null)
        {
            next.previousSibling = previous;
        }
        if (parent.firstChild == node)
        {
            parent.firstChild = next;
        }
        node.parent = null;
        node.nextSibling = null;
        node.previousSibling = null;
        parent.Release();
        node.Release();
        return true;
    }

    private void RetireOne(FxNode node)
    {
        node.SetFlags(node.flags | FxNodeFlags.Detached);
        RetireCallback?.Invoke(node);
        RemoveNode(node);
    }

    private void RetireChain(FxNode? first)
    {
        FxNode? node = first;
        while (node != null)
        {
            FxNode? next = node.nextSibling;
            if (node.firstChild != null)
            {
                RetireChain(node.firstChild);
            }
            RetireOne(node);
            node = next;
        }
    }

    public void Retire(FxNode node)
    {
        RetireChildren(node);
        RetireOne(node);
    }

    public void RetireChildren(FxNode node) => RetireChain(node.firstChild);

    public FxNode? FindNode(uint nameHash, FxNode? root = null)
    {
        root ??= Root;
        for (FxNode? node = root; node != null; node = NextInWalk(node, root))
        {
            if (node.NameCrc == nameHash)
            {
                return node;
            }
        }
        return null;
    }

    public bool Begin()
    {
        if (drawing)
        {
            Log.Warning("You must call end_draw method before call beging_draw method.\n");
            return false;
        }
        if (Pipeline.SelectVertexBuffer(VertexBuffer) < 0 && !CreateVertexBuffer())
        {
            return false;
        }
        drawing = true;

        if (Batching)
        {
            Array.Clear(queueHeads);
            Array.Clear(queueTails);
        }
        Pipeline.GetRenderState(RenderState.CullMode, out savedStates[0]);
        Pipeline.GetRenderState(RenderState.Lighting, out savedStates[4]);
        Pipeline.GetRenderState(RenderState.ZWriteEnable, out savedStates[5]);
        Pipeline.GetRenderState(RenderState.AlphaBlendEnable, out savedStates[1]);
        Pipeline.GetRenderState(RenderState.SourceBlend, out savedStates[2]);
        Pipeline.GetRenderState(RenderState.DestinationBlend, out savedStates[3]);
        SetDefaultRenderState();
        statistics = default;
        return true;
    }

    public bool End()
    {
        if (!drawing)
        {
            Log.Error("You must call begin_draw method before call end_draw method.\n");
            return false;
        }
        drawing = false;
        if (Batching)
        {
            FlushBatches();
        }
        Pipeline.SetRenderState(RenderState.CullMode, savedStates[0]);
        Pipeline.SetRenderState(RenderState.Lighting, savedStates[4]);
        Pipeline.SetRenderState(RenderState.ZWriteEnable, savedStates[5]);
        Pipeline.SetRenderState(RenderState.AlphaBlendEnable, savedStates[1]);
        Pipeline.SetRenderState(RenderState.SourceBlend, savedStates[2]);
        Pipeline.SetRenderState(RenderState.DestinationBlend, savedStates[3]);
        return true;
    }

    private void SetDefaultRenderState()
    {
        Pipeline.SetRenderState(RenderState.Lighting, 0);
        Pipeline.SetRenderState(RenderState.ZWriteEnable, 0);
        Pipeline.SetRenderState(RenderState.AlphaBlendEnable, 1);
        Pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullNone);
        Pipeline.SetStageState(0, StageState.ColorOperation, (uint)TextureOperation.Modulate);
        Pipeline.SetStageState(0, StageState.ColorArgument1, D3D8Values.ArgumentTexture);
        Pipeline.SetStageState(0, StageState.ColorArgument2, D3D8Values.ArgumentDiffuse);
        Pipeline.SetStageState(0, StageState.AlphaOperation, (uint)TextureOperation.Modulate);
        Pipeline.SetStageState(0, StageState.AlphaArgument1, D3D8Values.ArgumentTexture);
        Pipeline.SetStageState(0, StageState.AlphaArgument2, D3D8Values.ArgumentDiffuse);
        Pipeline.SetStageState(0, StageState.TextureCoordinateIndex, 0);
        Pipeline.SetStageState(0, StageState.AddressU, D3D8Values.AddressClamp);
        Pipeline.SetStageState(0, StageState.AddressV, D3D8Values.AddressClamp);
        Pipeline.SetStageState(1, StageState.ColorOperation, (uint)TextureOperation.Disable);
        Pipeline.SetStageState(1, StageState.AlphaOperation, (uint)TextureOperation.Disable);
        Pipeline.SetTexture(1, 0);
    }

    internal void AddToBatch(int queue, FxAppearance appearance)
    {
        FxAppearance? tail = queueTails[queue];
        queueTails[queue] = appearance;
        if (tail == null)
        {
            queueHeads[queue] = appearance;
        }
        else
        {
            tail.batchNext = appearance;
        }
        appearance.batchNext = null;
    }

    private void FlushBatches()
    {
        foreach (FxAppearance? head in queueHeads)
        {
            if (head == null)
            {
                continue;
            }
            int vertices = 0;
            int indices = 0;
            for (FxAppearance? entry = head; entry != null; entry = entry.batchNext)
            {
                vertices += entry.VertexCount;
                indices += entry.IndexCount;
            }
            head.BeginBatch(vertices, indices);
            for (FxAppearance? entry = head; entry != null; entry = entry.batchNext)
            {
                entry.AppendToBatch();
            }
            head.SubmitBatch();
        }
    }
}
