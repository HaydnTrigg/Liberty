using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class CallThornAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Script { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public Vector Position;

    public SpaceScriptKind Mode;

    public CallThornAction(MissionBase mission) : base(mission)
    {
        Object = "";
        Script = "";
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Mode = SpaceScriptKind.None;
    }

    public override void Read(IniReader ini)
    {
        Script = ini.GetString(0);

        if (!ini.IsEmpty(2))
        {
            Object = PlayerShip.ScriptNickname;
            float z = (float)ini.GetInt(3);
            float y = (float)ini.GetInt(2);
            float x = (float)ini.GetInt(1);
            Position = new Vector(x, y, z);
            Mode = SpaceScriptKind.Offset;
        }
        else
        {
            if (!ini.IsEmpty(1))
            {
                Object = ini.GetString(1);
            }
            else
            {
                Object = PlayerShip.ScriptNickname;
            }
            Mode = SpaceScriptKind.AtObject;
        }
    }

    public override void Execute()
    {
        ObjectId id = Mission.FindObjectId(Object);
        if (!id.IsValid)
        {
            return;
        }

        SpaceObjects.RequestSpaceScript(id, Position, Mode, Mission.OwnerClient, Script);
        Mission.HoldPlayer();
    }
}
