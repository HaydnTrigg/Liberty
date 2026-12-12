using System;

namespace Liberty.Game.Content.MissionScripts;

public class PlayMusicAction : TriggerAction
{
    public ClientAudio.MusicSet Music = new();

    public bool Cancel;

    public PlayMusicAction(MissionBase? mission) : base(mission)
    {
        Cancel = false;
    }

    public override void Read(IniFileReader ini)
    {
        if (ini.IsValueEmpty(0) || string.Equals(ini.GetValueString(0), "no_params", StringComparison.OrdinalIgnoreCase))
        {
            Cancel = true;
            return;
        }

        ref uint Tracks(uint index)
        {
            switch (index)
            {
                case 0:
                    return ref Music.SpaceMusic;
                case 1:
                    return ref Music.DangerMusic;
                case 2:
                    return ref Music.BattleMusic;
                default:
                    return ref Music.OverrideMusic;
            }
        }
        for (uint valueIndex = 0; valueIndex < 4; valueIndex++)
        {
            if (!ini.IsValueEmpty(valueIndex) && !string.Equals(ini.GetValueString(valueIndex), "none", StringComparison.OrdinalIgnoreCase))
            {
                Tracks(valueIndex) = GameApi.GetNicknameId(ini.GetValueString(valueIndex));
            }
        }

        if (!ini.IsValueEmpty(4) && !string.Equals(ini.GetValueString(4), "none", StringComparison.OrdinalIgnoreCase))
        {
            Music.CrossFadeDuration = ini.GetValueFloat(4);
        }
        if (!ini.IsValueEmpty(5) && !string.Equals(ini.GetValueString(5), "none", StringComparison.OrdinalIgnoreCase))
        {
            Music.PlayOnce = ini.GetValueBool(5);
        }
    }

    public override void Execute()
    {
        if (Cancel)
        {
            ClientAudio.CancelMusic(Mission.OwnerClient);
        }
        else
        {
            ClientAudio.SetMusic(Mission.OwnerClient, Music);
        }
    }
}
