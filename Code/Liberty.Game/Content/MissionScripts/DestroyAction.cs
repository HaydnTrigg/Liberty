using System;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DestroyAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public DestroyType Type;

    public DestroyAction(MissionBase mission) : base(mission)
    {
        Object = "";
        Type = DestroyType.Fuse;
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        if (!ini.IsValueEmpty(1))
        {
            if (string.Equals(ini.GetValueString(1), "EXPLODE", StringComparison.OrdinalIgnoreCase))
            {
                Type = DestroyType.Fuse;
            }
            else if (string.Equals(ini.GetValueString(1), "SILENT", StringComparison.OrdinalIgnoreCase))
            {
                Type = DestroyType.Vanish;
            }
        }
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Object);
        if (id.IsValid)
        {
            SpaceObjects.Destroy(id, Type);
        }
    }
}
