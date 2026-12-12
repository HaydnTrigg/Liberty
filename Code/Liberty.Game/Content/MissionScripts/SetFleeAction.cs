using System;

namespace Liberty.Game.Content.MissionScripts;

public class SetFleeAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int Mode;

    public Vector Position;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Distance;

    public bool Dock;

    public SetFleeAction(MissionBase? mission) : base(mission)
    {
        Mode = 2;
    }

    public override void Read(IniFileReader ini)
    {
        string? kind = ini.GetValueString(0);
        if (string.Equals(kind, "CLEAR", StringComparison.OrdinalIgnoreCase))
        {
            Mode = 2;
        }
        else if (string.Equals(kind, "SET_POS", StringComparison.OrdinalIgnoreCase))
        {
            Mode = 0;
        }
        else if (string.Equals(kind, "SET_OBJ", StringComparison.OrdinalIgnoreCase))
        {
            Mode = 1;
        }

        Ship = ini.GetValueString(1);

        switch (Mode)
        {
            case 0:
            {
                float z = ini.GetValueFloat(4);
                float y = ini.GetValueFloat(3);
                float x = ini.GetValueFloat(2);
                Position = new Vector(x, y, z);
                Distance = ini.GetValueFloat(5);
                Dock = ini.GetValueBool(6);
                break;
            }

            case 1:
                Object = ini.GetValueString(2);
                Distance = ini.GetValueFloat(3);
                Dock = ini.GetValueBool(4);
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
            case 0:
                npc.SetFleePosition(Position, Distance);
                break;

            case 1:
            {
                uint id = Mission.FindObjectId(Object);
                if (!NicknameId.IsNull(id))
                {
                    npc.SetFleeObject(id, Distance, Dock);
                }
                break;
            }

            case 2:
                npc.ClearFlee();
                break;
        }
    }
}
