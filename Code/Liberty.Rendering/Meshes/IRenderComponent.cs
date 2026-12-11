using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public interface IRenderComponent
{
    object? CreateArchetype(UtfEntry directory);

    void DestroyArchetype(object archetype);

    object? QueryArchetype(object archetype, Type type);

    bool CreateInstance(nint instance, object archetype);

    void DestroyInstance(nint instance, object archetype);

    void UpdateInstance(nint instance, float seconds);

    object? QueryInstance(nint instance, object archetype, Type type);

    bool GetBoundingBox(object archetype, Span<float> box);

    bool GetCentroid(object archetype, out Vector centroid);

    void RenderInstance(IRenderCamera camera, nint instance, RenderFlags flags, Transform? modifier, IMaterial? material);

    bool SetInstanceArchetype(nint instance, object archetype);
}
