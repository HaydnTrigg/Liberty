using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlaySoundEffectAction : TriggerAction
{
    public uint Sound;

    public PlaySoundEffectAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Sound = GameApi.GetNicknameId(ini.GetString(0));
    }

    public override void Execute()
    {
        ClientAudio.PlaySoundEffect(Mission.OwnerClient, Sound);
    }
}
