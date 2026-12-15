using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshInstance : IMaterialHookUp
{
    private const int CubeFaces = 6;

    private const int MinLevel = 3;

    private const int DefaultMaxLevel = 9;

    private const float CubeCorner = 0.57735026f;

    private const double CubeCornerLimit = 0.577350269;

    private static readonly Vector[] s_faceNormals = [new(0, 0, 1), new(1, 0, 0), new(0, 0, -1), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)];

    private static readonly Vector[] s_cornerSigns = [new(1, 1, 1), new(1, 1, -1), new(-1, 1, -1), new(-1, 1, 1), new(1, -1, 1), new(1, -1, -1), new(-1, -1, -1), new(-1, -1, 1)];

    private static readonly int[][] s_faceCorners = [[0, 3, 4, 7], [0, 1, 4, 5], [1, 2, 5, 6], [2, 3, 6, 7], [0, 1, 2, 3], [4, 5, 6, 7]];

    private static readonly Transform[] s_faceRotations = MakeFaceRotations();

    private readonly SphereMeshArchetype _archetype;
    private readonly nint _instance;
    private readonly IMaterial?[] _materials;
    private readonly bool _hasAtmosphere;
    private readonly float _radius;
    private readonly SphereMeshPatch _patch = new();
    private float _pixelError = 1.5f;
    private int _maxLevel = DefaultMaxLevel;
    private int _currentLevel = -1;
    private bool _dirty;

    internal SphereMeshInstance(SphereMeshArchetype archetype, nint instance)
    {
        _archetype = archetype;
        _instance = instance;
        _radius = archetype.Data.Radius;
        _materials = (IMaterial?[])archetype.Materials.Clone();
        _hasAtmosphere = _materials.Length > CubeFaces;
    }

    public void SetPixelError(float error) => _pixelError = error;

    public void SetMaxTessellationLevel(int level)
    {
        _maxLevel = level;
        _dirty = true;
    }

    public bool HookUp()
    {
        _archetype.HookUp();
        Array.Copy(_archetype.Materials, _materials, Math.Min(_materials.Length, _archetype.Materials.Length));
        return true;
    }

    void IMaterialHookUp.HookUp()
    {
        HookUp();
    }

    internal bool Render(RenderPipeline pipeline, IEngineServices engine, IRenderCamera camera, IMaterial? material)
    {
        if (_materials.Length == 0)
        {
            return false;
        }
        Transform worldToView = camera.InverseTransform;
        Transform objectToWorld = engine.GetTransform(_instance);
        float planetRadius = _archetype.Data.Radius;
        float atmosphereRadius = _archetype.Data.AtmosphereScale * _archetype.Data.Radius;

        Vector position = camera.Position;
        Vector toCamera = new(position.X - objectToWorld.Translation.X, position.Y - objectToWorld.Translation.Y, position.Z - objectToWorld.Translation.Z);
        float distance = MathF.Sqrt(toCamera.X * toCamera.X + toCamera.Z * toCamera.Z + toCamera.Y * toCamera.Y);
        float inverseDistance = 1.0f / distance;
        toCamera = new Vector(toCamera.X * inverseDistance, toCamera.Y * inverseDistance, toCamera.Z * inverseDistance);

        int nearestFace = -1;
        float nearestDot = -1.0f;
        for (int face = 0; face < CubeFaces; face++)
        {
            Vector normal = objectToWorld.Orientation * s_faceNormals[face];
            float dot = toCamera.X * normal.X + toCamera.Z * normal.Z + toCamera.Y * normal.Y;
            if (dot > nearestDot)
            {
                nearestDot = dot;
                nearestFace = face;
            }
        }

        Span<Vector> corners = new Vector[8];
        Span<bool> visible = new bool[8];
        if (nearestFace >= 0)
        {
            foreach (int corner in s_faceCorners[nearestFace])
            {
                corners[corner] = objectToWorld.Orientation * (CubeCorner * s_cornerSigns[corner]);
            }
            MarkVisible(nearestFace, corners, toCamera, Horizon(inverseDistance, planetRadius), visible);
        }

        float allowedSurfaceError = distance * _pixelError / (camera.ZNear * camera.HorizontalProjectionConstant);
        UpdateTessellation(allowedSurfaceError);
        VertexBufferDescription vertices = _patch.Vertices;
        pipeline.AcquireVertices(vertices, 0, vertices.VertexCount, out VertexAcquire acquired);
        MaterialContext context = new()
        {
            Instance = _instance,
            WorldToView = worldToView,
            Vertices = vertices,
            Indices = _patch.Indices,
            VertexBuffer = new MaterialVertexBuffer(acquired.VertexBuffer, acquired.Offset),
        };

        int side = 0;
        for (int face = 0; face < CubeFaces; face++)
        {
            IMaterial? drawn = _materials[side];
            context.Material = null;
            if (material != null)
            {
                context.Material = drawn;
                drawn = material;
            }
            if (IsVisible(face, nearestFace, visible))
            {
                Transform faceToWorld = objectToWorld * s_faceRotations[face];
                if (MaterialStates.ViewSpaceLights(pipeline))
                {
                    pipeline.SetModelView(worldToView * faceToWorld);
                }
                else
                {
                    pipeline.SetWorld(faceToWorld);
                }
                context.ObjectToWorld = faceToWorld;
                Draw(drawn, context);
            }
            side = (side + 1) % _materials.Length;
        }

        if (_hasAtmosphere && material == null)
        {
            IMaterial? atmosphere = _materials[side];
            context.Material = null;
            if (nearestFace >= 0)
            {
                MarkVisible(nearestFace, corners, toCamera, Horizon(inverseDistance, atmosphereRadius), visible);
            }
            context.ComponentContext = engine;
            for (int face = 0; face < CubeFaces; face++)
            {
                if (IsVisible(face, nearestFace, visible))
                {
                    context.ObjectToWorld = objectToWorld * s_faceRotations[face];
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
        drawn.Render(context, PrimitiveType.TriangleList, 0, _patch.Vertices.VertexCount, 0, _patch.Indices.Length, default);
        drawn.Unapply(context);
    }

    private void UpdateTessellation(float error)
    {
        double angle = Math.Acos(1.0f - error / _radius);
        double exact = 2.0 * (Math.Log10(Math.PI * 0.5 / angle) / Math.Log10(2.0)) + 0.5;
        int level = double.IsFinite(exact) ? (int)exact : 0;
        level = Math.Min(Math.Max(level, MinLevel), _maxLevel);
        if (level == _currentLevel && !_dirty)
        {
            return;
        }
        _currentLevel = level;
        _patch.Tessellate(_radius, level);
        _dirty = false;
    }

    private static float Horizon(float inverseDistance, float sphereRadius)
    {
        float horizon = inverseDistance * sphereRadius;
        return horizon > CubeCornerLimit ? CubeCorner : horizon;
    }

    private static void MarkVisible(int face, ReadOnlySpan<Vector> corners, in Vector toCamera, float horizon, Span<bool> visible)
    {
        foreach (int corner in s_faceCorners[face])
        {
            Vector direction = corners[corner];
            visible[corner] = toCamera.Z * direction.Z + toCamera.Y * direction.Y + toCamera.X * direction.X > horizon;
        }
    }

    private static bool IsVisible(int face, int nearestFace, ReadOnlySpan<bool> visible) =>
        face == nearestFace || visible[s_faceCorners[face][0]] || visible[s_faceCorners[face][1]] || visible[s_faceCorners[face][2]] || visible[s_faceCorners[face][3]];

    private static Transform[] MakeFaceRotations()
    {
        float halfTurn = (float)3.141592653589793;
        float quarterTurn = (float)(3.141592653589793 * 0.5);
        return [Transform.Identity, AboutY(quarterTurn), AboutY(halfTurn), AboutY(-quarterTurn), AboutX(-quarterTurn), AboutX(quarterTurn)];
    }

    private static Transform AboutX(float angle)
    {
        Transform rotation = Transform.Identity;
        (float cosine, float sine) = ((float)Math.Cos(angle), (float)Math.Sin(angle));
        (rotation.Orientation.M11, rotation.Orientation.M12, rotation.Orientation.M21, rotation.Orientation.M22) = (cosine, -sine, sine, cosine);
        return rotation;
    }

    private static Transform AboutY(float angle)
    {
        Transform rotation = Transform.Identity;
        (float cosine, float sine) = ((float)Math.Cos(angle), (float)Math.Sin(angle));
        (rotation.Orientation.M00, rotation.Orientation.M02, rotation.Orientation.M20, rotation.Orientation.M22) = (cosine, sine, -sine, cosine);
        return rotation;
    }
}
