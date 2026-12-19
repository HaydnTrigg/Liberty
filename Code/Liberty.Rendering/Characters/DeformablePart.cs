using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DeformablePart
{
    private readonly DeformableComponent _component;
    private DeformableMesh[] _meshes = [];
    private SkeletonInstance? _skeleton;
    private PipelineVertexBuffer _vertexBuffer = PipelineVertexBuffer.None;
    private PipelineIndexBuffer _indexBuffer = PipelineIndexBuffer.None;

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

    internal MaterialVertexBuffer VertexBuffer => new(_vertexBuffer, 0);

    internal MaterialIndexBuffer IndexBuffer => new(_indexBuffer, 0);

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
        _vertexBuffer.Dispose();
        _vertexBuffer = PipelineVertexBuffer.None;
        _indexBuffer.Dispose();
        _indexBuffer = PipelineIndexBuffer.None;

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
        if (_vertexBuffer == PipelineVertexBuffer.None)
        {
            _vertexBuffer = _component.Pipeline.CreateVertexBuffer<DfmVertex>(DfmVertex.Format, Vertices);
        }
        else
        {
            _vertexBuffer.Update<DfmVertex>(Vertices.AsSpan(0, count));
        }
        return true;
    }

    internal ushort[]? LockIndices(int count) => Indices.Length != 0 && count <= Indices.Length ? Indices : null;

    internal bool UnlockIndices(int count)
    {
        if (_indexBuffer == PipelineIndexBuffer.None)
        {
            _indexBuffer = _component.Pipeline.CreateIndexBuffer(Indices);
        }
        else
        {
            _indexBuffer.Update(Indices.AsSpan(0, count));
        }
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

        bool all = _meshChanged || _vertexBuffer == PipelineVertexBuffer.None;
        if (_poseChanged || all)
        {
            if (!Mesh.FillVertices(Skeleton, this, all))
            {
                return;
            }

            if (_vertexBuffer == PipelineVertexBuffer.None)
            {
                return;
            }
        }

        if (_meshChanged || _indexBuffer == PipelineIndexBuffer.None)
        {
            if (!Mesh.FillIndices(this))
            {
                return;
            }

            if (_indexBuffer == PipelineIndexBuffer.None)
            {
                return;
            }
        }

        Mesh.Render(camera, this);

        _meshChanged = false;
        _poseChanged = false;
    }
}
