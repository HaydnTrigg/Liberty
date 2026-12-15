using System;
using System.IO;
using Liberty.Game.Content.Players;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class TimerCondition : TriggerCondition
{
    public float Elapsed;

    public float Duration;

    public bool RunOnBase;

    public TimerCondition(MissionBase mission) : base(mission)
    {
        RunOnBase = true;
    }

    public override void Read(IniFileReader ini)
    {
        Duration = ini.GetValueFloat(0);

        if (!ini.IsValueEmpty(1))
        {
            float max = ini.GetValueFloat(1);
            float min = Duration;

            Duration = GameRandom.Between(min, max);
        }

        if (!ini.IsValueEmpty(2))
        {
            if (string.Equals(ini.GetValueString(2), "RUN_ON_BASE", StringComparison.OrdinalIgnoreCase))
            {
                RunOnBase = true;
            }
            else if (string.Equals(ini.GetValueString(2), "RUN_IN_SPACE_ONLY", StringComparison.OrdinalIgnoreCase))
            {
                RunOnBase = false;
            }
        }
    }

    public override void Activate()
    {
        Elapsed = 0.0f;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null && (Mission.RequiredOwnerPlayer.Ship != null || RunOnBase))
        {
            if (message is HeartbeatMessage heartbeat)
            {
                Elapsed += heartbeat.Seconds;
            }
            return Elapsed >= Duration;
        }
        return false;
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_Timer = {Elapsed:F6}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_Timer"))
            {
                Elapsed = ini.GetValueFloat(0);
            }
        }
    }
}
