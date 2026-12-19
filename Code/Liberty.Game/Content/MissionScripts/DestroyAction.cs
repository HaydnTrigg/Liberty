using System;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        if (!ini.IsEmpty(1))
        {
            if (string.Equals(ini.GetString(1), "EXPLODE", StringComparison.OrdinalIgnoreCase))
            {
                Type = DestroyType.Fuse;
            }
            else if (string.Equals(ini.GetString(1), "SILENT", StringComparison.OrdinalIgnoreCase))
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
