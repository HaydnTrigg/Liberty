using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class BoneInstance : IInstanceHandler
{
    public EngineInstance? Instance { get; set; }

    [AllowNull]
    public BoneArchetype Archetype
    {
        get => field ?? throw new InvalidOperationException("The bone instance is attached to no bone.");
        set;
    }

    public Transform Transform;

    public bool Tracked { get; set; }

    public bool Changed { get; set; }

    public Transform Skin;

    public void Update(in Transform worldToRoot) => Skin = worldToRoot * (Transform * Archetype.BoneToRoot);

    public void InitializeInstance(EngineInstance instance) => Instance = instance;

    public void CreateInstance()
    {
    }

    public void DestroyInstance()
    {
    }

    public void SetPosition(in Vector position)
    {
        Transform.Translation = position;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public ref readonly Vector GetPosition() => ref Transform.Translation;

    public void SetOrientation(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public ref readonly Matrix3 GetOrientation() => ref Transform.Orientation;

    public void SetTransform(in Transform transform)
    {
        Transform = transform;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public ref readonly Transform GetTransform() => ref Transform;

    public BoundingSphere Bounds
    {
        get => default;
        set
        {
        }
    }

    public bool JointChanged()
    {
        if (Changed)
        {
            return false;
        }
        Changed = true;
        return !Tracked;
    }
}
