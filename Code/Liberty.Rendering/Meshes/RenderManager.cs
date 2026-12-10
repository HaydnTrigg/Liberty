using Liberty.Engine.Cameras;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public static class RenderFlags
{
    public const uint RelativeLod = 0x0008;

    public const uint TranslateFirst = 0x0010;

    public const uint TransformLocal = 0x0020;

    public const uint DontRecurseTransform = 0x0040;

    public const uint SameLod = 0x0080;

    public const uint DontCullFaces = 0x0200;

    public const uint DontCullFrustum = 0x0100;

    public const uint DontClip = 0x1000;

    public const uint DontRenderChildren = 0x2000;

    public const uint DontSort = 0x4000;

    public const uint NoVertexBuffer = 0x8000;
}

public sealed class RenderManager(IEngineServices engine, IReadOnlyList<IRenderComponent> components)
{
    public const int BoxMaxZ = 4;

    public const uint ArchetypeFlagUnknown0 = 1;

    private const string MultiLevelDirectory = "MultiLevel";
    private const string SwitchDistanceFile = "Switch2";
    private const string LevelDirectoryPrefix = "Level";

    private const float SimpleNearDistance = 0.0f;
    private const float SimpleFarDistance = 1000000.0f;

    private readonly Dictionary<nint, RenderArchetype> archetypes = [];

    public IReadOnlyList<IRenderComponent> Components => components;

    public bool CreateArchetype(nint archetype, UtfArchive archive, UtfEntry directory)
    {
        RenderArchetype renderArchetype = new();
        if (!archetypes.TryAdd(archetype, renderArchetype))
        {
            return false;
        }
        if (CreateMultiLevelArchetype(renderArchetype, archive, directory) || CreateSimpleArchetype(renderArchetype, archive, directory))
        {
            return true;
        }
        archetypes.Remove(archetype);
        return false;
    }

    public void DestroyArchetype(nint archetype)
    {
        if (archetypes.Remove(archetype, out RenderArchetype? renderArchetype))
        {
            foreach (RenderLevel level in renderArchetype.Levels)
            {
                level.Component.DestroyArchetype(level.Archetype);
            }
        }
    }

    public object? QueryArchetype(nint archetype, Type type) =>
        Find(archetype) is RenderArchetype renderArchetype && renderArchetype.Current is RenderLevel level
            ? level.Component.QueryArchetype(level.Archetype, type) : null;

    public bool CreateInstance(nint instance, nint archetype)
    {
        if (Find(archetype) is not RenderArchetype renderArchetype)
        {
            return false;
        }
        RenderLevel[] levels = renderArchetype.Levels;
        for (int lod = 0; lod < levels.Length; lod++)
        {
            if (!levels[lod].Component.CreateInstance(instance, levels[lod].Archetype))
            {
                for (lod--; lod >= 0; lod--)
                {
                    levels[lod].Component.DestroyInstance(instance, levels[lod].Archetype);
                }
                return false;
            }
        }
        return true;
    }

    public void DestroyInstance(nint instance)
    {
        if (InstanceArchetype(instance) is RenderArchetype renderArchetype)
        {
            foreach (RenderLevel level in renderArchetype.Levels)
            {
                level.Component.DestroyInstance(instance, level.Archetype);
            }
        }
    }

    public void UpdateInstance(nint instance, float seconds)
    {
        foreach (IRenderComponent component in components)
        {
            component.UpdateInstance(instance, seconds);
        }
    }

    public object? QueryInstance(nint instance, Type type) =>
        InstanceArchetype(instance) is RenderArchetype renderArchetype && renderArchetype.Current is RenderLevel level
            ? level.Component.QueryInstance(instance, level.Archetype, type) : null;

    public bool GetBoundingBox(nint archetype, float lodFraction, Span<float> box) =>
        Find(archetype)?.AtDistance(lodFraction) is RenderLevel level && level.Component.GetBoundingBox(level.Archetype, lodFraction, box);

    public bool GetCentroid(nint archetype, float lodFraction, out Vector centroid)
    {
        centroid = default;
        return Find(archetype)?.AtDistance(lodFraction) is RenderLevel level && level.Component.GetCentroid(level.Archetype, lodFraction, out centroid);
    }

    public Visibility RenderInstance(IRenderCamera camera, nint instance, float lodFraction, uint flags, Transform? modifier, IMaterial? material)
    {
        if (lodFraction < 0.0f)
        {
            return Visibility.NotVisible;
        }

        Transform instanceTransform = engine.GetTransform(instance);
        float maxScale = modifier is Transform scaled
            ? Max(Max(scaled.Orientation.GetI().Magnitude(), scaled.Orientation.GetJ().Magnitude()), scaled.Orientation.GetK().Magnitude())
            : 1.0f;

        Transform? worldAdjust = modifier;
        if (modifier is Transform adjust && (flags & RenderFlags.DontRecurseTransform) == 0)
        {
            if ((flags & RenderFlags.TranslateFirst) != 0)
            {
                adjust = new Transform(adjust.Orientation, adjust.Rotate(adjust.Translation));
                flags &= ~RenderFlags.TranslateFirst;
            }
            if ((flags & RenderFlags.TransformLocal) != 0)
            {
                adjust = instanceTransform * adjust * instanceTransform.Inverse();
                flags &= ~RenderFlags.TransformLocal;
            }
            flags |= RenderFlags.DontRecurseTransform;
            worldAdjust = adjust;
        }

        engine.GetBoundingSphere(instance, EngineFlags.DontRecurse, out float radius, out Vector center);
        if (radius < 0.001)
        {
            radius = 1.0f;
        }
        Vector worldPosition = instanceTransform * center;
        Vector viewPosition = camera.InverseTransform * worldPosition;
        float depth = viewPosition.Z < 0.0f ? -viewPosition.Z : viewPosition.Z;

        Visibility visibility = (flags & RenderFlags.DontCullFrustum) != 0
            ? Visibility.FullyVisible
            : camera.ObjectVisibility(viewPosition, radius * maxScale);

        if (visibility >= Visibility.PartiallyVisible && InstanceArchetype(instance) is RenderArchetype renderArchetype)
        {
            int levelCount = renderArchetype.Levels.Length;
            int lod = -1;
            uint componentFlags = flags;
            if ((flags & RenderFlags.SameLod) != 0)
            {
                if (renderArchetype.CurrentLod < levelCount)
                {
                    lod = renderArchetype.CurrentLod;
                }
            }
            else if ((flags & RenderFlags.RelativeLod) != 0)
            {
                if (renderArchetype.Unknown0C)
                {
                    engine.GetRoot(instance);
                }
                _ = camera.FovX;

                ViewPane pane = camera.Pane;
                float halfWidth = (pane.X1 - pane.X0 + 1) / 2;
                float hpc = camera.Hpc;
                float zNear = camera.ZNear;
                componentFlags &= ~RenderFlags.RelativeLod;
                lod = renderArchetype.LevelAt(halfWidth / (zNear * hpc) / maxScale * depth * lodFraction);
            }
            else if (levelCount > 0)
            {
                lod = 0;
            }

            if (lod >= 0)
            {
                RenderLevel level = renderArchetype.Levels[lod];
                renderArchetype.CurrentLod = lod;
                level.Component.SetInstanceArchetype(instance, level.Archetype);
                level.Component.RenderInstance(camera, level.Archetype, instance, componentFlags, worldAdjust, material);
            }
            else
            {
                renderArchetype.CurrentLod = levelCount;
                visibility = Visibility.NotVisible;
            }
        }

        if ((flags & RenderFlags.DontRenderChildren) == 0)
        {
            nint child = -1;
            while ((child = engine.GetChildNext(instance, EngineFlags.DontRecurse, child)) != -1)
            {
                Visibility childVisibility = RenderInstance(camera, child, lodFraction, flags, worldAdjust, material);
                if (visibility != childVisibility)
                {
                    visibility = (Visibility)Math.Min(Math.Max((int)visibility, (int)childVisibility), (int)Visibility.PartiallyVisible);
                }
            }
        }
        return visibility;
    }

    public bool GetInstanceLodCount(nint instance, out int count) => GetArchetypeLodCount(engine.GetArchetype(instance), out count);

    public bool GetInstanceLod(nint instance, out int lod)
    {
        lod = 0;
        if (InstanceArchetype(instance) is not RenderArchetype renderArchetype)
        {
            return false;
        }
        lod = renderArchetype.CurrentLod;
        return true;
    }

    public bool SetInstanceLod(nint instance, int lod)
    {
        if (InstanceArchetype(instance) is not RenderArchetype renderArchetype)
        {
            return false;
        }
        bool result = false;
        if (lod >= 0 && lod < renderArchetype.Levels.Length)
        {
            RenderLevel level = renderArchetype.Levels[lod];
            result = level.Component.SetInstanceArchetype(instance, level.Archetype);
            if (result)
            {
                renderArchetype.CurrentLod = lod;
            }
        }
        else if (lod == renderArchetype.Levels.Length)
        {
            renderArchetype.CurrentLod = lod;
        }
        return result;
    }

    public bool GetArchetypeLodCount(nint archetype, out int count)
    {
        RenderArchetype? renderArchetype = Find(archetype);
        count = renderArchetype?.Levels.Length ?? 0;
        return renderArchetype != null;
    }

    public bool SetArchetypeLod(nint archetype, int lod)
    {
        if (Find(archetype) is not RenderArchetype renderArchetype || lod > renderArchetype.Levels.Length)
        {
            return false;
        }
        renderArchetype.CurrentLod = lod;
        return true;
    }

    public bool SetArchetypeLodRange(nint archetype, int lod, float minimumDistance, float maximumDistance)
    {
        if (!(minimumDistance <= maximumDistance) || Find(archetype) is not RenderArchetype renderArchetype ||
            lod < 0 || lod >= renderArchetype.Levels.Length)
        {
            return false;
        }
        renderArchetype.SwitchDistances[lod] = minimumDistance;
        renderArchetype.SwitchDistances[lod + 1] = maximumDistance;
        return true;
    }

    public bool SetArchetypeFlags(nint archetype, uint flags)
    {
        if (Find(archetype) is not RenderArchetype renderArchetype)
        {
            return false;
        }
        renderArchetype.Unknown0C = (flags & 1) != 0;
        return true;
    }

    private bool CreateMultiLevelArchetype(RenderArchetype renderArchetype, UtfArchive archive, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, MultiLevelDirectory) is not UtfEntry lodDirectory)
        {
            return false;
        }

        byte[]? switchFile = MeshFile.Read(lodDirectory, SwitchDistanceFile);
        float[] switchDistances = switchFile == null ? [] : MemoryMarshal.Cast<byte, float>(switchFile.AsSpan(0, switchFile.Length / 4 * 4)).ToArray();
        if (switchDistances.Length > 0)
        {
            renderArchetype.SetLevelCount(switchDistances.Length - 1);

            if (renderArchetype.Levels.Length > 0)
            {
                renderArchetype.SwitchDistances = switchDistances;
            }
        }
        else
        {
            renderArchetype.SetLevelCount(1);
        }

        RenderLevel[] levels = renderArchetype.Levels;
        for (int lod = 0; lod < levels.Length; lod++)
        {
            bool succeeded = false;
            if (MeshFile.Directory(lodDirectory, LevelDirectoryPrefix + lod) is UtfEntry levelDirectory)
            {
                foreach (IRenderComponent component in components)
                {
                    if (component.CreateArchetype(archive, levelDirectory) is object created)
                    {
                        levels[lod] = new RenderLevel(created, component);
                        succeeded = true;
                    }
                }
            }
            if (!succeeded)
            {
                for (lod--; lod >= 0; lod--)
                {
                    levels[lod].Component.DestroyArchetype(levels[lod].Archetype);
                }
                renderArchetype.SetLevelCount(0);
                return false;
            }
        }
        return true;
    }

    private bool CreateSimpleArchetype(RenderArchetype renderArchetype, UtfArchive archive, UtfEntry directory)
    {
        foreach (IRenderComponent component in components)
        {
            if (component.CreateArchetype(archive, directory) is object created)
            {
                renderArchetype.SetLevelCount(1);
                renderArchetype.SwitchDistances[0] = SimpleNearDistance;
                renderArchetype.SwitchDistances[1] = SimpleFarDistance;
                renderArchetype.Levels[0] = new RenderLevel(created, component);
                return true;
            }
        }
        return false;
    }

    private RenderArchetype? Find(nint archetype) => archetypes.GetValueOrDefault(archetype);

    private RenderArchetype? InstanceArchetype(nint instance)
    {
        nint archetype = engine.GetArchetype(instance);
        return archetype == -1 ? null : Find(archetype);
    }

    private static float Max(float a, float b) => a < b ? b : a;

    private readonly record struct RenderLevel(object Archetype, IRenderComponent Component);

    private sealed class RenderArchetype
    {
        public RenderLevel[] Levels = [];

        public float[] SwitchDistances = [];

        public int CurrentLod;

        public bool Unknown0C;

        public RenderLevel? Current => (uint)CurrentLod < (uint)Levels.Length ? Levels[CurrentLod] : null;

        public void SetLevelCount(int count)
        {
            Levels = new RenderLevel[count];
            SwitchDistances = count != 0 ? new float[count + 1] : [];
            CurrentLod = 0;
        }

        public int LevelAt(float distance)
        {
            if (distance < 0.0f)
            {
                return -1;
            }
            for (int lod = 0; lod < Levels.Length; lod++)
            {
                if (SwitchDistances[lod + 1] >= distance)
                {
                    return lod;
                }
            }
            return -1;
        }

        public RenderLevel? AtDistance(float distance) => LevelAt(distance) is int lod and >= 0 ? Levels[lod] : null;
    }
}
