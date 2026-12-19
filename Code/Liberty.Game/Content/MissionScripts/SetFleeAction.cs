using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetFleeAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ScriptFleeKind Mode;

    public Vector Position;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Distance;

    public bool Dock;

    public SetFleeAction(MissionBase mission) : base(mission)
    {
        Mode = ScriptFleeKind.Clear;
    }

    public override void Read(IniReader ini)
    {
        string kind = ini.GetString(0);
        if (string.Equals(kind, "CLEAR", StringComparison.OrdinalIgnoreCase))
        {
            Mode = ScriptFleeKind.Clear;
        }
        else if (string.Equals(kind, "SET_POS", StringComparison.OrdinalIgnoreCase))
        {
            Mode = ScriptFleeKind.Position;
        }
        else if (string.Equals(kind, "SET_OBJ", StringComparison.OrdinalIgnoreCase))
        {
            Mode = ScriptFleeKind.Object;
        }

        Ship = ini.GetString(1);

        switch (Mode)
        {
            case ScriptFleeKind.Position:
            {
                float z = ini.GetFloat(4);
                float y = ini.GetFloat(3);
                float x = ini.GetFloat(2);
                Position = new Vector(x, y, z);
                Distance = ini.GetFloat(5);
                Dock = ini.GetBool(6);
                break;
            }

            case ScriptFleeKind.Object:
                Object = ini.GetString(2);
                Distance = ini.GetFloat(3);
                Dock = ini.GetBool(4);
                break;
        }
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc == null)
        {
            return;
        }

        switch (Mode)
        {
            case ScriptFleeKind.Position:
                npc.SetFleePosition(Position, Distance);
                break;

            case ScriptFleeKind.Object:
            {
                ObjectId id = Mission.FindObjectId(Object);
                if (id.IsValid)
                {
                    npc.SetFleeObject(id, Distance, Dock);
                }
                break;
            }

            case ScriptFleeKind.Clear:
                npc.ClearFlee();
                break;
        }
    }
}
