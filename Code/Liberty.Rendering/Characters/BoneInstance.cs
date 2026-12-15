using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class BoneInstance : IInstanceHandler
{
    public int Index { get; set; } = SceneEngine.InvalidIndex;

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

    public void InitializeInstance(int instance) => Index = instance;

    public void CreateInstance(int instance)
    {
    }

    public void DestroyInstance(int instance)
    {
    }

    public void SetPosition(int instance, in Vector position)
    {
        Transform.Translation = position;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Vector GetPosition(int instance) => Transform.Translation;

    public void SetOrientation(int instance, in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Matrix3 GetOrientation(int instance) => Transform.Orientation;

    public void SetTransform(int instance, in Transform transform)
    {
        Transform = transform;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Transform GetTransform(int instance) => Transform;

    public void GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = 0;
        center = new Vector(0, 0, 0);
    }

    public void SetCenteredRadius(int instance, float radius, in Vector center)
    {
    }

    public bool JointChanged(int instance)
    {
        if (Changed)
        {
            return false;
        }
        Changed = true;
        return !Tracked;
    }
}
