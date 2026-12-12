using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class CharacterSelectCondition : TriggerCondition
{
    public CharacterSelectCondition(MissionBase? mission) : base(mission)
    {
        Location = 0;
        Fixture = "";
        Base = 0;
    }

    public uint Location;

    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public uint Base;

    public override void Read(IniFileReader ini)
    {
        string fixture = Fixture;

        TriggerCondition.ReadCharacterPlace(ini, ref fixture, ref Base, ref Location);
        Fixture = fixture;
    }

    public override bool Test(int @event, object? data)
    {
        if (data != null && ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            BaseInfo? info = Mission.OwnerPlayer.GetBase();

            if (info != null && info.Base == Base && Location == Mission.RoomId)
            {
                RoomInfo? room = info.FindRoom(Mission.RoomId);
                Character? character = null;

                return room != null && room.FindCharacter(Fixture, Mission.OwnerClient, ref character) &&
                    character.Handle == ((ControllerArguments)data).Id;
            }
        }
        return false;
    }
}
