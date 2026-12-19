using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class RenderManager(RenderPipeline pipeline, IReadOnlyList<Func<UtfEntry, MeshPart?>> loaders) : IEngineComponent
{
    public const int BoxMaxZ = 4;

    public const int NoLevel = -1;

    private const string MultiLevelDirectory = "MultiLevel";
    private const string SwitchDistanceFile = "Switch2";
    private const string LevelDirectoryPrefix = "Level";

    private const float SimpleNearDistance = 0.0f;
    private const float SimpleFarDistance = 1000000.0f;

    private static readonly ComponentSlot<RenderArchetype> s_archetypes = new();

    public void CreateArchetype(EngineArchetype archetype, UtfEntry directory)
    {
        if (archetype.TryGet(s_archetypes, out _))
        {
            return;
        }
        RenderArchetype renderArchetype = new();
        if (CreateMultiLevelArchetype(renderArchetype, directory) || CreateSimpleArchetype(renderArchetype, directory))
        {
            archetype.Set(s_archetypes, renderArchetype);
        }
    }

    public void DestroyArchetype(EngineArchetype archetype)
    {
        if (archetype.TryGet(s_archetypes, out RenderArchetype? renderArchetype))
        {
            archetype.Clear(s_archetypes);
            foreach (MeshPart level in renderArchetype.Levels)
            {
                level.Destroy();
            }
        }
    }

    public MeshPart? Part(EngineArchetype? archetype) => Find(archetype)?.Current;

    public void CreateInstance(EngineInstance instance)
    {
        if (Find(instance.Archetype) is RenderArchetype renderArchetype)
        {
            foreach (MeshPart level in renderArchetype.Levels)
            {
                level.CreateInstance(instance);
            }
        }
    }

    public void DestroyInstance(EngineInstance instance)
    {
        if (InstanceArchetype(instance) is RenderArchetype renderArchetype)
        {
            foreach (MeshPart level in renderArchetype.Levels)
            {
                level.DestroyInstance(instance);
            }
        }
    }

    public void UpdateInstance(EngineInstance instance, float seconds) => TriangleMeshArchetype.UpdateInstance(instance, seconds);

    public IMesh? InstanceMesh(EngineInstance? instance) => InstancePart(instance) is (MeshPart part, EngineInstance live) ? part.InstanceMesh(live) : null;

    public void HookUp(EngineInstance? instance)
    {
        if (InstancePart(instance) is (MeshPart part, EngineInstance live))
        {
            part.HookUp(live);
        }
    }

    public bool GetBoundingBox(EngineArchetype? archetype, float lodFraction, Span<float> box)
    {
        if (Find(archetype)?.AtDistance(lodFraction) is not MeshPart level)
        {
            return false;
        }
        level.GetBoundingBox(box);
        return true;
    }

    public bool GetCentroid(EngineArchetype? archetype, float lodFraction, out Vector centroid)
    {
        MeshPart? level = Find(archetype)?.AtDistance(lodFraction);
        centroid = level?.Centroid ?? default;
        return level != null;
    }

    public Visibility RenderInstance(IRenderCamera camera, EngineInstance? instance, float lodFraction, RenderOptions options, Transform? modifier, MaterialBase? material)
    {
        if (lodFraction < 0.0f)
        {
            return Visibility.NotVisible;
        }

        EngineInstance? live = EngineInstance.Live(instance);
        Transform? worldAdjust = modifier;
        if (modifier is Transform adjust && options.LocalScale)
        {
            Transform instanceTransform = live?.Transform ?? Transform.Identity;
            adjust = new Transform(adjust.Orientation, adjust.Rotate(adjust.Translation));
            worldAdjust = instanceTransform * adjust * instanceTransform.Inverse();
        }
        return Draw(camera, live, lodFraction, options, modifier, worldAdjust, material);
    }

    private Visibility Draw(IRenderCamera camera, EngineInstance? instance, float lodFraction, RenderOptions options, Transform? scaling, Transform? worldAdjust, MaterialBase? material)
    {
        Transform instanceTransform = instance?.Transform ?? Transform.Identity;
        float maxScale = scaling is Transform scaled
            ? Max(Max(scaled.Orientation.GetI().Magnitude(), scaled.Orientation.GetJ().Magnitude()), scaled.Orientation.GetK().Magnitude())
            : 1.0f;

        float radius = -1.0f;
        Vector center = default;
        instance?.GetBoundingSphere(out radius, out center, recurse: false);
        if (radius < 0.001)
        {
            radius = 1.0f;
        }
        Vector worldPosition = instanceTransform * center;
        Vector viewPosition = camera.InverseTransform * worldPosition;
        float depth = viewPosition.Z < 0.0f ? -viewPosition.Z : viewPosition.Z;

        Visibility visibility = options.SkipCulling
            ? Visibility.FullyVisible
            : camera.ObjectVisibility(viewPosition, radius * maxScale);

        if (visibility >= Visibility.PartiallyVisible && instance != null && Find(instance.Archetype) is RenderArchetype renderArchetype)
        {
            int levelCount = renderArchetype.Levels.Length;
            int lod = -1;
            if (options.Lod == LodMode.Current)
            {
                if (renderArchetype.CurrentLod < levelCount)
                {
                    lod = renderArchetype.CurrentLod;
                }
            }
            else if (options.Lod == LodMode.Relative)
            {
                ViewPane pane = camera.Pane;
                float halfWidth = (pane.Right - pane.Left + 1) / 2;
                float horizontalProjectionConstant = camera.HorizontalProjectionConstant;
                float zNear = camera.ZNear;
                float zoomCorrectedDistance = halfWidth / (zNear * horizontalProjectionConstant) / maxScale * depth * lodFraction;
                lod = renderArchetype.LevelAt(zoomCorrectedDistance);
            }
            else if (levelCount > 0)
            {
                lod = 0;
            }

            if (lod >= 0)
            {
                MeshPart level = renderArchetype.Levels[lod];
                renderArchetype.CurrentLod = lod;
                level.Select(instance);
                level.Render(pipeline, camera, instance, options, worldAdjust, material);
            }
            else
            {
                renderArchetype.CurrentLod = levelCount;
                visibility = Visibility.NotVisible;
            }
        }

        if (!options.SkipChildren && instance != null)
        {
            foreach (EngineInstance child in instance.Children)
            {
                Visibility childVisibility = Draw(camera, child, lodFraction, options, worldAdjust, worldAdjust, material);
                if (visibility != childVisibility)
                {
                    visibility = (Visibility)Math.Min(Math.Max((int)visibility, (int)childVisibility), (int)Visibility.PartiallyVisible);
                }
            }
        }
        return visibility;
    }

    public int LodCount(EngineInstance? instance) => InstanceArchetype(instance)?.Levels.Length ?? 0;

    public int LodCount(EngineArchetype? archetype) => Find(archetype)?.Levels.Length ?? 0;

    public int InstanceLod(EngineInstance? instance) => InstanceArchetype(instance)?.CurrentLod ?? NoLevel;

    public void SetInstanceLod(EngineInstance? instance, int lod)
    {
        if (EngineInstance.Live(instance) is not EngineInstance live || Find(live.Archetype) is not RenderArchetype renderArchetype)
        {
            return;
        }
        if (lod >= 0 && lod < renderArchetype.Levels.Length)
        {
            if (renderArchetype.Levels[lod].Select(live))
            {
                renderArchetype.CurrentLod = lod;
            }
        }
        else if (lod == renderArchetype.Levels.Length)
        {
            renderArchetype.CurrentLod = lod;
        }
    }

    public void SetArchetypeLod(EngineArchetype? archetype, int lod)
    {
        if (Find(archetype) is not RenderArchetype renderArchetype || lod > renderArchetype.Levels.Length)
        {
            return;
        }
        renderArchetype.CurrentLod = lod;
    }

    public void SetArchetypeLodRange(EngineArchetype? archetype, int lod, float minimumDistance, float maximumDistance)
    {
        if (!(minimumDistance <= maximumDistance) || Find(archetype) is not RenderArchetype renderArchetype ||
            lod < 0 || lod >= renderArchetype.Levels.Length)
        {
            return;
        }
        renderArchetype.SwitchDistances[lod] = minimumDistance;
        renderArchetype.SwitchDistances[lod + 1] = maximumDistance;
    }

    private bool CreateMultiLevelArchetype(RenderArchetype renderArchetype, UtfEntry directory)
    {
        if (directory.Directory(MultiLevelDirectory) is not UtfEntry lodDirectory)
        {
            return false;
        }

        byte[]? switchFile = lodDirectory.ReadAll(SwitchDistanceFile);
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

        MeshPart[] levels = renderArchetype.Levels;
        for (int lod = 0; lod < levels.Length; lod++)
        {
            if (lodDirectory.Directory(LevelDirectoryPrefix + lod) is not UtfEntry levelDirectory || CreateLevel(levelDirectory) is not MeshPart level)
            {
                for (lod--; lod >= 0; lod--)
                {
                    levels[lod].Destroy();
                }
                renderArchetype.SetLevelCount(0);
                return false;
            }
            levels[lod] = level;
        }
        return true;
    }

    private bool CreateSimpleArchetype(RenderArchetype renderArchetype, UtfEntry directory)
    {
        if (CreateLevel(directory) is not MeshPart level)
        {
            return false;
        }
        renderArchetype.SetLevelCount(1);
        renderArchetype.SwitchDistances[0] = SimpleNearDistance;
        renderArchetype.SwitchDistances[1] = SimpleFarDistance;
        renderArchetype.Levels[0] = level;
        return true;
    }

    private MeshPart? CreateLevel(UtfEntry directory)
    {
        foreach (Func<UtfEntry, MeshPart?> loader in loaders)
        {
            if (loader(directory) is MeshPart part)
            {
                return part;
            }
        }
        return null;
    }

    private static RenderArchetype? Find(EngineArchetype? archetype) => archetype != null && archetype.TryGet(s_archetypes, out RenderArchetype? found) ? found : null;

    private static RenderArchetype? InstanceArchetype(EngineInstance? instance) => EngineInstance.Live(instance) is EngineInstance live ? Find(live.Archetype) : null;

    private static (MeshPart, EngineInstance)? InstancePart(EngineInstance? instance) =>
        EngineInstance.Live(instance) is EngineInstance live && Find(live.Archetype)?.Current is MeshPart part ? (part, live) : null;

    private static float Max(float first, float second) => first < second ? second : first;

    private sealed class RenderArchetype
    {
        public MeshPart[] Levels = [];

        public float[] SwitchDistances = [];

        public int CurrentLod;

        public MeshPart? Current => (uint)CurrentLod < (uint)Levels.Length ? Levels[CurrentLod] : null;

        public void SetLevelCount(int count)
        {
            Levels = new MeshPart[count];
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

        public MeshPart? AtDistance(float distance) => LevelAt(distance) is int lod and >= 0 ? Levels[lod] : null;
    }
}
