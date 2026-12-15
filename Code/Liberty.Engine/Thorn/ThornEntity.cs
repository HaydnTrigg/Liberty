using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public class ThornEntity
{
    public const int InvalidIndex = -1;

    public ThornEntityType EntityType;

    public bool IsReference;

    public bool LitAmbient;

    public bool LitDynamic;

    public bool Is3DSound;

    public Vector Position;

    public Matrix3 Orientation;

    public string? Label;

    public string? TemplateName;

    public byte LightGroup;

    public sbyte SortGroup;

    public bool IsStarSphere;

    public bool IsBackdrop;

    public void CopyFrom(ThornEntity other)
    {
        EntityType = other.EntityType;
        IsReference = other.IsReference;
        LitAmbient = other.LitAmbient;
        LitDynamic = other.LitDynamic;
        Is3DSound = other.Is3DSound;
        Position = other.Position;
        Orientation = other.Orientation;
        Label = other.Label;
        TemplateName = other.TemplateName;
        LightGroup = other.LightGroup;
        SortGroup = other.SortGroup;
        IsStarSphere = other.IsStarSphere;
        IsBackdrop = other.IsBackdrop;
    }
}
