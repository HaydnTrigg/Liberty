using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Characters;

public sealed class DeformablePart
{
    private readonly DeformableComponent component;
    private DeformableMesh[] meshes = [];

    internal DeformablePart(DeformableComponent component)
    {
        this.component = component;
    }

    public SkeletonInstance? Skeleton { get; private set; }

    public DeformableMesh? Mesh { get; private set; }

    public int NumMeshes => meshes.Length;

    public DeformableMesh GetMesh(int index) => meshes[index];

    public int MeshIndex { get; private set; }

    public DfmVertex[] Vertices { get; private set; } = [];

    public ushort[] Indices { get; private set; } = [];

    public object? GraphicsState { get; set; }

    private bool meshChanged = true;
    private bool poseChanged;

    internal bool Create(SkeletonInstance skeleton, DeformableMesh[] partMeshes)
    {
        Skeleton = skeleton;
        meshes = partMeshes;

        int maxVertices = 0;
        int maxIndices = 0;
        foreach (DeformableMesh mesh in meshes)
        {
            if (mesh.NumVertices > maxVertices)
            {
                maxVertices = mesh.NumVertices;
            }
            if (mesh.NumIndices > maxIndices)
            {
                maxIndices = mesh.NumIndices;
            }
        }

        Vertices = new DfmVertex[maxVertices];
        Indices = new ushort[maxIndices];
        return true;
    }

    internal void Destroy()
    {
        component.Graphics?.ReleaseBuffers(this);

        foreach (DeformableMesh mesh in meshes)
        {
            mesh.Release();
        }
        meshes = [];
        Mesh = null;
        Skeleton?.Release();
    }

    internal DfmVertex[]? LockVertices(int count) => Vertices.Length != 0 && count <= Vertices.Length ? Vertices : null;

    internal bool UnlockVertices(int count)
    {
        component.Graphics?.UpdateVertices(this, count);
        return true;
    }

    internal ushort[]? LockIndices(int count) => Indices.Length != 0 && count <= Indices.Length ? Indices : null;

    internal bool UnlockIndices(int count)
    {
        component.Graphics?.UpdateIndices(this, count);
        return true;
    }

    internal bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;

        if (meshes.Length == 0)
        {
            return false;
        }

        bool result = meshes[0].GetBoundingSphere(out radius, out center);
        if (result)
        {
            center = Skeleton!.Bones[0].Transform * center;
        }
        return result;
    }

    internal bool SetMesh(int index)
    {
        DeformableMesh? oldMesh = Mesh;

        if (index >= 0 && index < meshes.Length)
        {
            Mesh = meshes[index];
            meshChanged = meshChanged || oldMesh != Mesh;
        }
        else
        {
            Mesh = null;
        }

        MeshIndex = index;
        return oldMesh != Mesh;
    }

    internal bool Deform(float dt)
    {
        poseChanged = true;
        return true;
    }

    internal bool Render(IRenderCamera camera)
    {
        if (Mesh == null)
        {
            return true;
        }

        IDeformableGraphics? graphics = component.Graphics;

        bool selected = graphics?.SelectVertices(this) ?? true;
        bool all = meshChanged || !selected;
        if (poseChanged || all)
        {
            if (!Mesh.FillVertices(Skeleton!, this, all))
            {
                return false;
            }

            if (!(graphics?.SelectVertices(this) ?? true))
            {
                return false;
            }
        }

        selected = graphics?.SelectIndices(this) ?? true;
        if (meshChanged || !selected)
        {
            if (!Mesh.FillIndices(this))
            {
                return false;
            }

            if (!(graphics?.SelectIndices(this) ?? true))
            {
                return false;
            }
        }

        Mesh.Render(camera, this);

        meshChanged = false;
        poseChanged = false;
        return true;
    }
}
