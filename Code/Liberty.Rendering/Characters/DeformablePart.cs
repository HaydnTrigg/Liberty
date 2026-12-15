using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Characters;

public sealed class DeformablePart
{
    private readonly DeformableComponent _component;
    private DeformableMesh[] _meshes = [];
    private SkeletonInstance? _skeleton;

    internal DeformablePart(DeformableComponent component)
    {
        _component = component;
    }

    public SkeletonInstance Skeleton => _skeleton ?? throw new InvalidOperationException("The part has no skeleton.");

    internal bool HasSkeleton => _skeleton != null;

    public DeformableMesh? Mesh { get; private set; }

    public int MeshCount => _meshes.Length;

    public DeformableMesh GetMesh(int index) => _meshes[index];

    public DfmVertex[] Vertices { get; private set; } = [];

    public ushort[] Indices { get; private set; } = [];

    public object? GraphicsState { get; set; }

    private bool _meshChanged = true;

    private bool _poseChanged;

    internal bool Create(SkeletonInstance skeleton, DeformableMesh[] partMeshes)
    {
        _skeleton = skeleton;
        _meshes = partMeshes;

        int maxVertices = 0;
        int maxIndices = 0;
        foreach (DeformableMesh mesh in _meshes)
        {
            if (mesh.VertexCount > maxVertices)
            {
                maxVertices = mesh.VertexCount;
            }
            if (mesh.IndexCount > maxIndices)
            {
                maxIndices = mesh.IndexCount;
            }
        }

        Vertices = new DfmVertex[maxVertices];
        Indices = new ushort[maxIndices];
        return true;
    }

    internal void Destroy()
    {
        _component.Graphics?.ReleaseBuffers(this);

        foreach (DeformableMesh mesh in _meshes)
        {
            mesh.Release();
        }
        _meshes = [];
        Mesh = null;
        _skeleton?.Release();
    }

    internal DfmVertex[]? LockVertices(int count) => Vertices.Length != 0 && count <= Vertices.Length ? Vertices : null;

    internal bool UnlockVertices(int count)
    {
        _component.Graphics?.UpdateVertices(this, count);
        return true;
    }

    internal ushort[]? LockIndices(int count) => Indices.Length != 0 && count <= Indices.Length ? Indices : null;

    internal bool UnlockIndices(int count)
    {
        _component.Graphics?.UpdateIndices(this, count);
        return true;
    }

    internal bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;

        if (_meshes.Length == 0)
        {
            return false;
        }

        bool result = _meshes[0].GetBoundingSphere(out radius, out center);
        if (result)
        {
            center = Skeleton.Bones[0].Transform * center;
        }
        return result;
    }

    internal bool SetMesh(int index)
    {
        DeformableMesh? oldMesh = Mesh;

        if (index >= 0 && index < _meshes.Length)
        {
            Mesh = _meshes[index];
            _meshChanged = _meshChanged || oldMesh != Mesh;
        }
        else
        {
            Mesh = null;
        }

        return oldMesh != Mesh;
    }

    internal void Deform()
    {
        _poseChanged = true;
    }

    internal void Render(IRenderCamera camera)
    {
        if (Mesh == null)
        {
            return;
        }

        IDeformableGraphics? graphics = _component.Graphics;

        bool selected = graphics?.SelectVertices(this) ?? true;
        bool all = _meshChanged || !selected;
        if (_poseChanged || all)
        {
            if (!Mesh.FillVertices(Skeleton, this, all))
            {
                return;
            }

            if (!(graphics?.SelectVertices(this) ?? true))
            {
                return;
            }
        }

        selected = graphics?.SelectIndices(this) ?? true;
        if (_meshChanged || !selected)
        {
            if (!Mesh.FillIndices(this))
            {
                return;
            }

            if (!(graphics?.SelectIndices(this) ?? true))
            {
                return;
            }
        }

        Mesh.Render(camera, this);

        _meshChanged = false;
        _poseChanged = false;
    }
}
