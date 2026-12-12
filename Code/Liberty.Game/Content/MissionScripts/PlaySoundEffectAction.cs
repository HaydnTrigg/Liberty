namespace Liberty.Game.Content.MissionScripts;

public class PlaySoundEffectAction : TriggerAction
{
    public uint Sound;

    public PlaySoundEffectAction(MissionBase? mission) : base(mission)
    {
        Sound = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Sound = GameApi.GetNicknameId(ini.GetValueString(0));
    }

    public override void Execute()
    {
        ClientAudio.PlaySoundEffect(Mission.OwnerClient, Sound);
    }
}
