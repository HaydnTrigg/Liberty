using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public class ThornEntity
{
    public const int InvalidIndex = -1;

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

    public ThornEntityType EntityType;

    public bool IsReference;

    public bool LitAmbient;

    public bool LitDynamic;

    public bool Is3DSound;

    public Vector Position;

    public Matrix3 Orientation = Matrix3.Identity;

    public string? Label;

    public string? TemplateName;

    public byte LightGroup;

    public sbyte SortGroup;

    public bool IsStarSphere;

    public bool IsBackdrop;

    public int Index { get; internal set; } = InvalidIndex;

    internal SortedDictionary<string, string> UserStrings { get; } = new(Comparer<string>.Create(s_noCaseOrder));

    internal ThornScene? Scene { get; set; }

    internal ThornControl? Control { get; private set; }

    public string? UserString(string name) => UserStrings.GetValueOrDefault(name);

    public virtual void Bind(ThornControl control) => Control = control;

    public virtual void Release() => Control = null;

    internal virtual void Initialize()
    {
    }

    internal virtual void SetPosition(in Vector position)
    {
        Position = position;
        if (Control != null)
        {
            Vector converted = position;
            if (Scene != null)
            {
                converted = Scene.Transform * position;
            }
            Control.SetPosition(converted);
        }
    }

    internal virtual void SetOrientation(in Matrix3 orientation)
    {
        Orientation = orientation;
        if (Control != null)
        {
            Matrix3 converted = orientation;
            if (Scene != null)
            {
                converted = Scene.Transform.Orientation * orientation;
            }
            Control.SetOrientation(converted);
        }
    }

    internal Vector GetPosition()
    {
        if (Control != null)
        {
            Position = Control.GetPosition(Position);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                Position = inverse * Position;
            }
        }
        return Position;
    }

    internal Matrix3 GetOrientation()
    {
        if (Control != null)
        {
            Orientation = Control.GetOrientation(Orientation);
            if (Scene != null)
            {
                Transform inverse = Scene.Transform.Inverse();
                Orientation = inverse.Orientation * Orientation;
            }
        }
        return Orientation;
    }

    private static int Fold(char character) => character is >= 'A' and <= 'Z' ? character + ('a' - 'A') : character;
}
