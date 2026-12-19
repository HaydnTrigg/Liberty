using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LightFuseAction : TriggerAction
{
    public string Fuse { get; set => field = NameLimits.Cut(value, NameLimits.LongName); } = "";

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Delay;

    public LightFuseAction(MissionBase mission) : base(mission)
    {
        Fuse = "";
        Object = "";
        Delay = 0.0f;
    }

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        Fuse = ini.GetString(1);
        if (!ini.IsEmpty(2))
        {
            Delay = ini.GetFloat(2);
        }
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Object);
        if (!id.IsValid)
        {
            return;
        }

        SpaceObjects.LightFuse(id, Fuse, Delay);
    }
}
