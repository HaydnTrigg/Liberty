using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Rendering.Alchemy;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public interface IRenderComponent
{
    object? CreateArchetype(UtfArchive archive, UtfEntry directory);

    object? DuplicateArchetype(object archetype);

    void DestroyArchetype(object archetype);

    object? QueryArchetype(object archetype, Type type);

    bool CreateInstance(nint instance, object archetype);

    void DestroyInstance(nint instance, object archetype);

    void UpdateInstance(nint instance, float seconds);

    object? QueryInstance(nint instance, object archetype, Type type);

    bool GetBoundingBox(object archetype, float lod, Span<float> box);

    bool GetCentroid(object archetype, float lod, out Vector centroid);

    bool RenderInstance(IRenderCamera camera, object archetype, nint instance, uint flags, Transform? modifier, IMaterial? material);

    bool SetInstanceArchetype(nint instance, object archetype);
}
