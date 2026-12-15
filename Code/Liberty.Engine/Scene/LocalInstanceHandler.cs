using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class LocalInstanceHandler : IInstanceHandler
{
    public const int StorageLength = 16;

    private const int Radius = 12;
    private const int Center = 13;

    public float[] Storage { get; } = new float[StorageLength];

    public void InitializeInstance(int instance)
    {
        Transform.Identity.CopyTo(Storage);
        Storage[Radius] = 0.0f;
        new Vector(0, 0, 0).CopyTo(Storage.AsSpan(Center));
    }

    public void CreateInstance(int instance)
    {
    }

    public void DestroyInstance(int instance)
    {
    }

    public void SetPosition(int instance, in Vector position) => position.CopyTo(Storage.AsSpan(Matrix3.FloatCount));

    public Vector GetPosition(int instance) => Vector.From(Storage.AsSpan(Matrix3.FloatCount));

    public void SetOrientation(int instance, in Matrix3 orientation) => orientation.CopyTo(Storage);

    public Matrix3 GetOrientation(int instance) => Matrix3.From(Storage);

    public void SetTransform(int instance, in Transform transform) => transform.CopyTo(Storage);

    public Transform GetTransform(int instance) => Transform.From(Storage);

    public void GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = Storage[Radius];
        center = Vector.From(Storage.AsSpan(Center));
    }

    public void SetCenteredRadius(int instance, float radius, in Vector center)
    {
        Storage[Radius] = radius;
        center.CopyTo(Storage.AsSpan(Center));
    }

    public bool JointChanged(int instance) => false;
}
