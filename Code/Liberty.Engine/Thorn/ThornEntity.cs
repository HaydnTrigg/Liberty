using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public class ThornEntity
{
    public const int InvalidIndex = -1;

    public ThornEntityType EntityType;

    public ThornEntityFlags Flags;

    public Vector Position;

    public Matrix3 Orientation;

    public string? Label;

    public string? TemplateName;

    public byte LightGroup;

    public sbyte SortGroup;

    public byte UserFlag;

    public void CopyFrom(ThornEntity other)
    {
        EntityType = other.EntityType;
        Flags = other.Flags;
        Position = other.Position;
        Orientation = other.Orientation;
        Label = other.Label;
        TemplateName = other.TemplateName;
        LightGroup = other.LightGroup;
        SortGroup = other.SortGroup;
        UserFlag = other.UserFlag;
    }
}

public sealed class ThornCompoundEntity : ThornEntity
{
    public float FloorHeight;
}

public sealed class ThornCameraEntity : ThornEntity
{
    public ThornCameraProperties Props;
}

public sealed class ThornLightEntity : ThornEntity
{
    public ThornLightProperties Props;
}

public sealed class ThornSoundEntity : ThornEntity
{
    public ThornAudioProperties Props;
}

public sealed class ThornSceneEntity : ThornEntity
{
    public SceneEntityProperties Props;
}

public sealed class ThornMotionPathEntity : ThornEntity
{
    public MotionPathProps Props;
}

public sealed class ThornPSysEntity : ThornEntity
{
    public float SParam;
}
