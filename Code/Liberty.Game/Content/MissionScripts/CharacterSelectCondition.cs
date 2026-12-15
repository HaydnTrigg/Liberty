using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class CharacterSelectCondition : TriggerCondition
{
    public CharacterSelectCondition(MissionBase mission) : base(mission)
    {
        Location = RoomId.None;
        Fixture = "";
        Base = BaseId.None;
    }

    public RoomId Location;

    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public BaseId Base;

    public override void Read(IniFileReader ini)
    {
        string fixture = Fixture;

        TriggerCondition.ReadCharacterPlace(ini, ref fixture, ref Base, ref Location);
        Fixture = fixture;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is GameflowObjectSelectedMessage selected && ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            BaseInfo? info = Mission.RequiredOwnerPlayer.GetBase();

            if (info != null && info.Base == Base && Location == Mission.RoomId)
            {
                RoomInfo? room = info.FindRoom(Mission.RoomId);
                Character? character = null;

                return room != null && room.FindCharacter(Fixture, Mission.OwnerClient, ref character) &&
                    character.Handle == selected.Object;
            }
        }
        return false;
    }
}
