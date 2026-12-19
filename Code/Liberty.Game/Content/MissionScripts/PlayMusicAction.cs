using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayMusicAction : TriggerAction
{
    public ClientAudio.MusicSet Music = new();

    public bool Cancel;

    public PlayMusicAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        if (ini.IsEmpty(0) || string.Equals(ini.GetString(0), "no_params", StringComparison.OrdinalIgnoreCase))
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
            if (!ini.IsEmpty(valueIndex) && !string.Equals(ini.GetString(valueIndex), "none", StringComparison.OrdinalIgnoreCase))
            {
                Tracks(valueIndex) = GameApi.GetNicknameId(ini.GetString(valueIndex));
            }
        }

        if (!ini.IsEmpty(4) && !string.Equals(ini.GetString(4), "none", StringComparison.OrdinalIgnoreCase))
        {
            Music.CrossFadeDuration = ini.GetFloat(4);
        }
        if (!ini.IsEmpty(5) && !string.Equals(ini.GetString(5), "none", StringComparison.OrdinalIgnoreCase))
        {
            Music.PlayOnce = ini.GetBool(5);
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
