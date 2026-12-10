using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class ThornScene
{
    public Transform Transform = Transform.Identity;

    public Axis Up = Axis.X;

    public Axis Front = Axis.X;
}

internal abstract class ScriptEntity
{
    private static readonly Comparison<string> NoCaseOrder = (left, right) =>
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

    public IUserEventControl? UserEventControl { get; protected set; }

    public Vector InitialPosition { get; private set; }

    public Matrix3 InitialOrientation { get; private set; }

    public ThornState State { get; private set; }

    public bool Bound { get; protected set; }

    public SortedDictionary<string, string> UserStrings { get; } = new(Comparer<string>.Create(NoCaseOrder));

    public ThornEntityType Type => Data.EntityType;

    public abstract void SetData(ThornEntity entity);

    public abstract bool Bind(object component);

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
        ThornEntity data = Data;
        if (GeoControl != null)
        {
            GeoControl.GetPosition(ref data.Position);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                data.Position = inverse * data.Position;
            }
        }
        return data.Position;
    }

    public Matrix3 GetOrientation()
    {
        ThornEntity data = Data;
        if (GeoControl != null)
        {
            GeoControl.GetOrientation(ref data.Orientation);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                data.Orientation = inverse.Orientation * data.Orientation;
            }
        }
        return data.Orientation;
    }

    protected void SetCommonData(ThornEntity entity)
    {
        ThornEntity data = Data;
        data.EntityType = entity.EntityType;
        data.Orientation = entity.Orientation;
        data.Position = entity.Position;
        data.LightGroup = entity.LightGroup;
        data.SortGroup = entity.SortGroup;
        data.UserFlag = entity.UserFlag;
        data.Flags = entity.Flags;
        data.Label = entity.Label;
        data.TemplateName = entity.TemplateName;

        if (Scene != null)
        {
            Transform inverse = Scene.Transform.Inverse();
            data.Position = inverse * data.Position;
            data.Orientation = inverse.Orientation * data.Orientation;
        }

        InitialPosition = data.Position;
        InitialOrientation = data.Orientation;
    }

    protected bool FinishBind(bool found)
    {
        Bound = found;
        State = ThornState.Ready;
        return found;
    }

    protected static T? Query<T>(object component) where T : class => component as T;

    protected static bool HasProperties(ThornEntity entity, ThornEntityType type) =>
        (entity.Flags & ThornFlags.EntityReference) == 0 && entity.EntityType == type;

    private static int Fold(char character) => character is >= 'A' and <= 'Z' ? character + ('a' - 'A') : character;
}
