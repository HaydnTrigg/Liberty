using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal abstract class ScriptEntity
{
    private static readonly Comparison<string> s_noCaseOrder = (left, right) =>
    {
        int length = Math.Min(left.Length, right.Length);
        for (int index = 0; index < length; index++)
        {
            int order = Fold(left[index]) - Fold(right[index]);
            if (order != 0)
            {
                return order;
            }
        }
        return left.Length.CompareTo(right.Length);
    };

    protected ScriptEntity(ThornEntity entity)
    {
        InitialPosition = entity.Position;
        InitialOrientation = entity.Orientation;
    }

    public abstract ThornEntity Data { get; }

    public ThornScene? Scene { get; set; }

    public IGeoTransformControl? GeoControl { get; protected set; }

    public Vector InitialPosition { get; private set; }

    public Matrix3 InitialOrientation { get; private set; }

    public SortedDictionary<string, string> UserStrings { get; } = new(Comparer<string>.Create(s_noCaseOrder));

    public ThornEntityType Type => Data.EntityType;

    public abstract void SetData(ThornEntity entity);

    public abstract void Bind(IThornComponent component);

    public abstract void Release();

    public virtual void SetPosition(in Vector position)
    {
        Data.Position = position;
        if (GeoControl != null)
        {
            Vector converted = position;
            if (Scene != null)
            {
                converted = Scene.Transform * position;
            }
            GeoControl.SetPosition(converted);
        }
    }

    public virtual void SetOrientation(in Matrix3 orientation)
    {
        Data.Orientation = orientation;
        if (GeoControl != null)
        {
            Matrix3 converted = orientation;
            if (Scene != null)
            {
                converted = Scene.Transform.Orientation * orientation;
            }
            GeoControl.SetOrientation(converted);
        }
    }

    public Vector GetPosition()
    {
        ThornEntity entityData = Data;
        if (GeoControl != null)
        {
            GeoControl.GetPosition(ref entityData.Position);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                entityData.Position = inverse * entityData.Position;
            }
        }
        return entityData.Position;
    }

    public Matrix3 GetOrientation()
    {
        ThornEntity entityData = Data;
        if (GeoControl != null)
        {
            GeoControl.GetOrientation(ref entityData.Orientation);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                entityData.Orientation = inverse.Orientation * entityData.Orientation;
            }
        }
        return entityData.Orientation;
    }

    protected void SetCommonData(ThornEntity entity)
    {
        ThornEntity entityData = Data;
        entityData.EntityType = entity.EntityType;
        entityData.Orientation = entity.Orientation;
        entityData.Position = entity.Position;
        entityData.LightGroup = entity.LightGroup;
        entityData.SortGroup = entity.SortGroup;
        entityData.IsStarSphere = entity.IsStarSphere;
        entityData.IsBackdrop = entity.IsBackdrop;
        entityData.IsReference = entity.IsReference;
        entityData.LitAmbient = entity.LitAmbient;
        entityData.LitDynamic = entity.LitDynamic;
        entityData.Is3DSound = entity.Is3DSound;
        entityData.Label = entity.Label;
        entityData.TemplateName = entity.TemplateName;

        if (Scene != null)
        {
            Transform inverse = Scene.Transform.Inverse();
            entityData.Position = inverse * entityData.Position;
            entityData.Orientation = inverse.Orientation * entityData.Orientation;
        }

        InitialPosition = entityData.Position;
        InitialOrientation = entityData.Orientation;
    }

    protected static T? Query<T>(IThornComponent component) where T : class, IThornComponent => component as T;

    protected static bool HasProperties(ThornEntity entity, ThornEntityType type) =>
        !entity.IsReference && entity.EntityType == type;

    private static int Fold(char character) => character is >= 'A' and <= 'Z' ? character + ('a' - 'A') : character;
}
