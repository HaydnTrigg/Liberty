using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class AlchemyRenderer
{
    private const int QueueCount = 4;

    private readonly FxAppearance?[] _queueHeads = new FxAppearance?[QueueCount];
    private readonly FxAppearance?[] _queueTails = new FxAppearance?[QueueCount];
    private readonly StateValue[] _savedStates = new StateValue[6];
    private Transform _parentTransform = Transform.Identity;
    private bool _drawing;
    private readonly Func<TextureLibrary?> _textureSource;
    private TextureLibrary? _textures;

    public AlchemyRenderer(AlchemyOptions options, RenderPipeline pipeline, Func<TextureLibrary?> textures)
    {
        Pipeline = pipeline;
        _textureSource = textures;
        BasicPool = new FxPool<BasicParticle>(options.BasicPool);
        EffectParticlePool = new FxPool<EffectParticle>(options.ParticlePool);
        RectPool = new FxPool<RectParticle>(options.RectPool);
        PerpPool = new FxPool<PerpParticle>(options.PerpPool);
        MeshPool = new FxPool<MeshParticle>(options.MeshPool);
        OrientedPool = new FxPool<OrientedParticle>(options.OrientedPool);
        DustPool = new FxPool<DustParticle>(options.DustPool);
        BeamPool = new FxPool<BeamParticle>(options.BeamPool);
        MaxVertices = Math.Max(Math.Max(Math.Max(4 * options.BasicPool, 4 * options.RectPool), Math.Max(4 * options.PerpPool, 4 * options.OrientedPool)),
            Math.Max(4 * options.DustPool, FLBeamAppearance.VerticesPerParticle * options.BeamPool));
        MaxIndices = Math.Max(Math.Max(Math.Max(6 * options.BasicPool, 6 * options.RectPool), Math.Max(6 * options.PerpPool, 6 * options.OrientedPool)),
            Math.Max(6 * options.DustPool, FLBeamAppearance.IndicesPerParticle * options.BeamPool));
        BasicBatch = new FxDrawBatch(this);
        RectBatch = new FxDrawBatch(this);
        PerpBatch = new FxDrawBatch(this);
        OrientedBatch = new FxDrawBatch(this);
        DustBatch = new FxDrawBatch(this);
        BeamBatch = new FxDrawBatch(this);
        Nodes = new FxNodeLibrary(this);
        Runtime = new FxRuntime(Nodes, new FxEffectLibrary(this));
        Root = CreateNode();
        Root._lifeSpan = float.MaxValue;
    }

    public FxNodeLibrary Nodes { get; }

    public FxRuntime Runtime { get; }

    public FxNode Root { get; }

    public IFxCamera Camera
    {
        get => field ?? throw new InvalidOperationException("Nothing is being drawn.");
        private set;
    }

    public bool Batching { get; set; }

    public uint VertexBuffer { get; private set; }

    internal RenderPipeline Pipeline { get; }

    internal TextureLibrary Textures => _textures ??= _textureSource() ??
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
        VertexFormat format = VertexFormat.Xyz | VertexFormat.Diffuse | VertexFormat.Texture1;
        if (Pipeline.CreateVertexBuffer(format, (uint)MaxVertices, dynamic: true, out uint buffer) < 0)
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
        if (node._firstChild != null)
        {
            return node._firstChild;
        }
        if (node == root)
        {
            return null;
        }
        if (node._nextSibling != null)
        {
            return node._nextSibling;
        }
        for (FxNode? ancestor = node._parent; ancestor != null && ancestor != root; ancestor = ancestor._parent)
        {
            if (ancestor._nextSibling != null)
            {
                return ancestor._nextSibling;
            }
        }
        return null;
    }

    private void UpdateTransformChain(FxNode? first)
    {
        for (FxNode? node = first; node != null; node = node._nextSibling)
        {
            node.UpdateTransform(_parentTransform);
            FxNode? child = node._firstChild;
            if (child != null)
            {
                Transform saved = _parentTransform;
                _parentTransform = node._world;
                UpdateTransformChain(child);
                _parentTransform = saved;
            }
        }
    }

    public void UpdateTransforms(FxNode? root = null)
    {
        root ??= Root;
        _parentTransform = Transform.Identity;
        root.UpdateTransform(_parentTransform);
        _parentTransform = root._world;
        UpdateTransformChain(root._firstChild);
    }

    private void UpdateChain(float seconds, FxNode? first)
    {
        FxNode? node = first;
        while (node != null)
        {
            FxNode? next = node._nextSibling;
            node.Update(seconds);
            if (node._expired)
            {
                Retire(node);
            }
            else if (node._firstChild != null)
            {
                UpdateChain(seconds, node._firstChild);
            }
            node = next;
        }
    }

    public void Update(float seconds, FxNode? root = null)
    {
        root ??= Root;
        root.Update(seconds);
        if (root._expired)
        {
            Retire(root);
            return;
        }
        UpdateChain(seconds, root._firstChild);
    }

    public void Draw(IFxCamera camera, FxNode? root = null)
    {
        if (!_drawing)
        {
            Log.Warning("AlchemyRenderer.Begin must be called before Draw.");
            return;
        }
        Camera = camera;
        root ??= Root;
        for (FxNode? node = root; node != null; node = NextInWalk(node, root))
        {
            node.Draw();
        }
    }

    private static void AttachChild(FxNode parent, FxNode node)
    {
        node._parent = parent;
        if (parent._firstChild == null)
        {
            parent._firstChild = node;
            return;
        }
        int classId = node.ClassId;
        FxNode? previous = null;
        FxNode? next = parent._firstChild;
        while (next != null && next.ClassId <= classId)
        {
            previous = next;
            next = next._nextSibling;
        }
        if (previous != null)
        {
            previous._nextSibling = node;
        }
        else
        {
            parent._firstChild = node;
        }
        if (next != null)
        {
            next._previousSibling = node;
        }
        node._previousSibling = previous;
        node._nextSibling = next;
    }

    public void AddNode(FxNode? parent, FxNode node)
    {
        if (parent == null || node._parent != null)
        {
            return;
        }
        AttachChild(parent, node);
        parent.AddReference();
        node.AddReference();
    }

    public void RemoveNode(FxNode node)
    {
        FxNode? parent = node._parent;
        if (parent == null)
        {
            return;
        }
        FxNode? previous = node._previousSibling;
        FxNode? next = node._nextSibling;
        if (previous != null)
        {
            previous._nextSibling = next;
        }
        if (next != null)
        {
            next._previousSibling = previous;
        }
        if (parent._firstChild == node)
        {
            parent._firstChild = next;
        }
        node._parent = null;
        node._nextSibling = null;
        node._previousSibling = null;
        parent.Release();
        node.Release();
    }

    private void RetireOne(FxNode node)
    {
        node.Detach();
        RemoveNode(node);
    }

    private void RetireChain(FxNode? first)
    {
        FxNode? node = first;
        while (node != null)
        {
            FxNode? next = node._nextSibling;
            if (node._firstChild != null)
            {
                RetireChain(node._firstChild);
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

    public void RetireChildren(FxNode node) => RetireChain(node._firstChild);

    public bool Begin()
    {
        if (_drawing)
        {
            Log.Warning("AlchemyRenderer.End must be called before Begin.");
            return false;
        }
        if (Pipeline.SelectVertexBuffer(VertexBuffer) < 0 && !CreateVertexBuffer())
        {
            return false;
        }
        _drawing = true;
        if (Batching)
        {
            Array.Clear(_queueHeads);
            Array.Clear(_queueTails);
        }
        Pipeline.GetRenderState(RenderState.CullMode, out _savedStates[0]);
        Pipeline.GetRenderState(RenderState.Lighting, out _savedStates[4]);
        Pipeline.GetRenderState(RenderState.ZWriteEnable, out _savedStates[5]);
        Pipeline.GetRenderState(RenderState.AlphaBlendEnable, out _savedStates[1]);
        Pipeline.GetRenderState(RenderState.SourceBlend, out _savedStates[2]);
        Pipeline.GetRenderState(RenderState.DestinationBlend, out _savedStates[3]);
        SetDefaultRenderState();
        return true;
    }

    public void End()
    {
        if (!_drawing)
        {
            Log.Error("AlchemyRenderer.Begin must be called before End.");
            return;
        }
        _drawing = false;
        if (Batching)
        {
            FlushBatches();
        }
        Pipeline.SetRenderState(RenderState.CullMode, _savedStates[0]);
        Pipeline.SetRenderState(RenderState.Lighting, _savedStates[4]);
        Pipeline.SetRenderState(RenderState.ZWriteEnable, _savedStates[5]);
        Pipeline.SetRenderState(RenderState.AlphaBlendEnable, _savedStates[1]);
        Pipeline.SetRenderState(RenderState.SourceBlend, _savedStates[2]);
        Pipeline.SetRenderState(RenderState.DestinationBlend, _savedStates[3]);
    }

    private void SetDefaultRenderState()
    {
        Pipeline.SetLighting(false);
        Pipeline.SetZWriteEnable(false);
        Pipeline.SetAlphaBlendEnable(true);
        Pipeline.SetCullMode(CullMode.None);
        Pipeline.SetColorOperation(0, TextureOperation.Modulate);
        Pipeline.SetColorArgument1(0, TextureArgument.Texture);
        Pipeline.SetColorArgument2(0, TextureArgument.Diffuse);
        Pipeline.SetAlphaOperation(0, TextureOperation.Modulate);
        Pipeline.SetAlphaArgument1(0, TextureArgument.Texture);
        Pipeline.SetAlphaArgument2(0, TextureArgument.Diffuse);
        Pipeline.SetTextureCoordinateIndex(0, 0);
        Pipeline.SetTextureAddressU(0, TextureAddress.Clamp);
        Pipeline.SetTextureAddressV(0, TextureAddress.Clamp);
        Pipeline.SetColorOperation(1, TextureOperation.Disable);
        Pipeline.SetAlphaOperation(1, TextureOperation.Disable);
        Pipeline.SetTexture(1, 0);
    }

    internal void AddToBatch(FxBatchQueue queue, FxAppearance appearance)
    {
        FxAppearance? tail = _queueTails[(int)queue];
        _queueTails[(int)queue] = appearance;
        if (tail == null)
        {
            _queueHeads[(int)queue] = appearance;
        }
        else
        {
            tail._batchNext = appearance;
        }
        appearance._batchNext = null;
    }

    private void FlushBatches()
    {
        foreach (FxAppearance? head in _queueHeads)
        {
            if (head == null)
            {
                continue;
            }
            int vertices = 0;
            int indices = 0;
            for (FxAppearance? entry = head; entry != null; entry = entry._batchNext)
            {
                vertices += entry.VertexCount;
                indices += entry.IndexCount;
            }
            head.BeginBatch(vertices, indices);
            for (FxAppearance? entry = head; entry != null; entry = entry._batchNext)
            {
                entry.AppendToBatch();
            }
            head.SubmitBatch();
        }
    }
}
