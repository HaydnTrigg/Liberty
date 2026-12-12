using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class LightFuseAction : TriggerAction
{
    public string Fuse { get; set => field = NameLimits.Cut(value, NameLimits.LongName); } = "";

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Delay;

    public LightFuseAction(MissionBase? mission) : base(mission)
    {
        Fuse = "";
        Object = "";
        Delay = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Fuse = ini.GetValueString(1);
        if (!ini.IsValueEmpty(2))
        {
            Delay = ini.GetValueFloat(2);
        }
    }

    public override void Execute()
    {
        uint id = Mission.FindObjectId(Object);
        if (NicknameId.IsNull(id))
        {
            return;
        }

        SpaceObjects.LightFuse(id, Fuse, Delay);
    }
}
