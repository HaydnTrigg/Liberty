using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class CallThornAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Script { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public Vector Position;

    public uint Mode;

    public CallThornAction(MissionBase? mission) : base(mission)
    {
        Object = "";
        Script = "";
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Mode = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Script = ini.GetValueString(0);

        if (!ini.IsValueEmpty(2))
        {
            Object = PlayerShip.ScriptNickname;
            float z = (float)ini.GetValueInt(3);
            float y = (float)ini.GetValueInt(2);
            float x = (float)ini.GetValueInt(1);
            Position = new Vector(x, y, z);
            Mode = 2;
        }
        else
        {
            if (!ini.IsValueEmpty(1))
            {
                Object = ini.GetValueString(1);
            }
            else
            {
                Object = PlayerShip.ScriptNickname;
            }
            Mode = 1;
        }
    }

    public override void Execute()
    {
        uint id = Mission.FindObjectId(Object);
        if (NicknameId.IsNull(id))
        {
            return;
        }

        SpaceObjects.RequestSpaceScript(id, Position, (int)Mode, Mission.OwnerClient, Script);
        Mission.HoldPlayer();
    }
}
