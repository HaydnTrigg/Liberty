using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshInstance : IMatHookUp
{
    private const int CubeFaces = 6;

    private const float CubeCorner = 0.57735026f;
    private const double CubeCornerLimit = 0.577350269;

    private static readonly Vector[] FaceNormals = [new(0, 0, 1), new(1, 0, 0), new(0, 0, -1), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)];

    private static readonly Vector[] CornerSigns = [new(1, 1, 1), new(1, 1, -1), new(-1, 1, -1), new(-1, 1, 1), new(1, -1, 1), new(1, -1, -1), new(-1, -1, -1), new(-1, -1, 1)];
    private static readonly int[][] FaceCorners = [[0, 3, 4, 7], [0, 1, 4, 5], [1, 2, 5, 6], [2, 3, 6, 7], [0, 1, 2, 3], [4, 5, 6, 7]];

    private static readonly Transform[] FaceRotations = MakeFaceRotations();

    private readonly SphereMeshArchetype archetype;
    private readonly nint instance;
    private readonly IMaterial?[] materials;
    private readonly bool hasAtmosphere;
    private readonly float radius;
    private readonly SphereMeshPatch patch = new();
    private float pixelError = 1.5f;
    private int maxLevel = 9;
    private int currentLevel = -1;
    private bool dirty;

    internal SphereMeshInstance(SphereMeshArchetype archetype, nint instance)
    {
        this.archetype = archetype;
        this.instance = instance;
        radius = archetype.Data.Radius;
        materials = (IMaterial?[])archetype.Materials.Clone();
        hasAtmosphere = materials.Length > CubeFaces;
    }

    public void SetPixelError(float error) => pixelError = error;

    public void SetMaxTessellationLevel(int level)
    {
        maxLevel = level;
        dirty = true;
    }

    public bool HookUp()
    {
        archetype.HookUp();
        Array.Copy(archetype.Materials, materials, Math.Min(materials.Length, archetype.Materials.Length));
        return true;
    }

    GraphicsResult IMatHookUp.HookUp() => HookUp() ? GraphicsResult.Ok : GraphicsResult.Failed;

    internal bool Render(RenderPipeline pipeline, IEngineServices engine, IRenderCamera camera, IMaterial? material)
    {
        if (materials.Length == 0)
        {
            return false;
        }
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = engine.GetTransform(instance);
        float planetRadius = archetype.Data.Radius;
        float atmosphereRadius = archetype.Data.AtmosphereScale * archetype.Data.Radius;

        Vector position = camera.Position;
        Vector toCamera = new(position.X - objectToWorld.Translation.X, position.Y - objectToWorld.Translation.Y, position.Z - objectToWorld.Translation.Z);
        float distance = MathF.Sqrt(toCamera.X * toCamera.X + toCamera.Z * toCamera.Z + toCamera.Y * toCamera.Y);
        float inverseDistance = 1.0f / distance;
        toCamera = new Vector(toCamera.X * inverseDistance, toCamera.Y * inverseDistance, toCamera.Z * inverseDistance);

        int nearestFace = -1;
        float nearestDot = -1.0f;
        for (int face = 0; face < CubeFaces; face++)
        {
            Vector normal = objectToWorld.Orientation * FaceNormals[face];
            float dot = toCamera.X * normal.X + toCamera.Z * normal.Z + toCamera.Y * normal.Y;
            if (dot > nearestDot)
            {
                nearestDot = dot;
                nearestFace = face;
            }
        }

        Span<Vector> corners = stackalloc Vector[8];
        Span<bool> visible = stackalloc bool[8];
        if (nearestFace >= 0)
        {
            foreach (int corner in FaceCorners[nearestFace])
            {
                corners[corner] = objectToWorld.Orientation * (CubeCorner * CornerSigns[corner]);
            }
            MarkVisible(nearestFace, corners, toCamera, Horizon(inverseDistance, planetRadius), visible);
        }

        UpdateTessellation(distance * pixelError / (camera.ZNear * camera.Hpc));
        VertexBufferDescription vertices = patch.Vertices;
        PipelineAccess.AcquireVertices(pipeline, vertices, 0, vertices.VertexCount, out VertexAcquire acquired);
        MaterialContext context = new()
        {
            Instance = instance,
            WorldToView = worldToView,
            Vertices = vertices,
            Indices = patch.Indices,
            VertexBuffer = new MaterialVertexBuffer(acquired.VertexBuffer, acquired.VertexFormat, acquired.Offset),
        };

        int side = 0;
        for (int face = 0; face < CubeFaces; face++)
        {
            IMaterial? drawn = materials[side];
            context.Material = null;
            if (material != null)
            {
                context.Material = drawn;
                drawn = material;
            }
            if (IsVisible(face, nearestFace, visible))
            {
                Transform faceToWorld = objectToWorld * FaceRotations[face];
                if (MaterialStates.ViewSpaceLights(pipeline))
                {
                    PipelineAccess.SetModelView(pipeline, worldToView * faceToWorld);
                }
                else
                {
                    PipelineAccess.SetWorld(pipeline, faceToWorld);
                }
                context.ObjectToWorld = faceToWorld;
                Draw(drawn, context);
            }
            side = (side + 1) % materials.Length;
        }

        if (hasAtmosphere && material == null)
        {
            IMaterial? atmosphere = materials[side];
            context.Material = null;
            if (nearestFace >= 0)
            {
                MarkVisible(nearestFace, corners, toCamera, Horizon(inverseDistance, atmosphereRadius), visible);
            }
            context.Extra = engine;
            for (int face = 0; face < CubeFaces; face++)
            {
                if (IsVisible(face, nearestFace, visible))
                {
                    context.ObjectToWorld = objectToWorld * FaceRotations[face];
                    Draw(atmosphere, context);
                }
            }
        }
        return true;
    }

    private void Draw(IMaterial? drawn, MaterialContext context)
    {
        if (drawn == null)
        {
            return;
        }
        drawn.Apply(context);
        drawn.Render(context, D3D8Values.PrimitiveTriangleList, 0, patch.Vertices.VertexCount, 0, patch.Indices.Length, 0);
        drawn.Unapply(context);
    }

    private void UpdateTessellation(float error)
    {
        double angle = Math.Acos(1.0f - error / radius);
        double exact = 2.0 * (Math.Log10(Math.PI * 0.5 / angle) / Math.Log10(2.0)) + 0.5;
        int level = double.IsFinite(exact) ? (int)exact : 0;
        level = Math.Min(Math.Max(level, 3), maxLevel);
        if (level == currentLevel && !dirty)
        {
            return;
        }
        currentLevel = level;
        patch.Tessellate(radius, level);
        dirty = false;
    }

    private static float Horizon(float inverseDistance, float sphereRadius)
    {
        float horizon = inverseDistance * sphereRadius;
        return horizon > CubeCornerLimit ? CubeCorner : horizon;
    }

    private static void MarkVisible(int face, ReadOnlySpan<Vector> corners, in Vector toCamera, float horizon, Span<bool> visible)
    {
        foreach (int corner in FaceCorners[face])
        {
            Vector direction = corners[corner];
            visible[corner] = toCamera.Z * direction.Z + toCamera.Y * direction.Y + toCamera.X * direction.X > horizon;
        }
    }

    private static bool IsVisible(int face, int nearestFace, ReadOnlySpan<bool> visible) =>
        face == nearestFace || visible[FaceCorners[face][0]] || visible[FaceCorners[face][1]] || visible[FaceCorners[face][2]] || visible[FaceCorners[face][3]];

    private static Transform[] MakeFaceRotations()
    {
        float pi = (float)3.141592653589793;
        float halfPi = (float)(3.141592653589793 * 0.5);
        return [Transform.Identity, AboutY(halfPi), AboutY(pi), AboutY(-halfPi), AboutX(-halfPi), AboutX(halfPi)];
    }

    private static Transform AboutX(float angle)
    {
        Transform rotation = Transform.Identity;
        (float c, float s) = ((float)Math.Cos(angle), (float)Math.Sin(angle));
        (rotation.Orientation.M11, rotation.Orientation.M12, rotation.Orientation.M21, rotation.Orientation.M22) = (c, -s, s, c);
        return rotation;
    }

    private static Transform AboutY(float angle)
    {
        Transform rotation = Transform.Identity;
        (float c, float s) = ((float)Math.Cos(angle), (float)Math.Sin(angle));
        (rotation.Orientation.M00, rotation.Orientation.M02, rotation.Orientation.M20, rotation.Orientation.M22) = (c, s, -s, c);
        return rotation;
    }
}
