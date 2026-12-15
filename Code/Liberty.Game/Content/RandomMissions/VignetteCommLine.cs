using Liberty.Game.Common;
using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteCommLine
{
    public VignetteCommLine()
    {
        Event = EncounterCommEvent.None;
        Audience = EncounterCommReceiver.Base;
        MinDelay = 0.0f;
        MaxDelay = 0.0f;
    }

    public EncounterCommEvent Event;

    public EncounterCommReceiver Audience;

    public float MinDelay;

    public float MaxDelay;

    public List<(EncounterCommReceiver Speaker, string Text)> Lines = new();

    public void Read(IniFileReader ini)
    {
        Archetype.FindName(EncounterCommEventNames.s_all.AsSpan(), ini.GetValueString(0), ref Event);
        Archetype.FindName(EncounterCommReceiverNames.s_all.AsSpan(), ini.GetValueString(1), ref Audience);
        MinDelay = ini.GetValueFloat(3);
        MaxDelay = ini.GetValueFloat(4);
        if ((Event == EncounterCommEvent.GlobalSuccess || Event == EncounterCommEvent.GlobalFailCombatRange ||
            Event == EncounterCommEvent.GlobalFailDestroyedCriticalLoot || Event == EncounterCommEvent.GlobalFailOther) && MaxDelay > 5.0f)
        {
            MaxDelay = 5.0f;
            MinDelay = 5.0f < MinDelay ? 5.0f : MinDelay;
        }
        uint valueIndex = 5;
        while (!ini.IsValueEmpty(valueIndex))
        {
            EncounterCommReceiver receiver = EncounterCommReceiver.Base;
            Archetype.FindName(EncounterCommReceiverNames.s_all.AsSpan(), ini.GetValueString(valueIndex++), ref receiver);
            Lines.Add((receiver, NameLimits.Cut(ini.GetValueString(valueIndex++), NameLimits.LongName)));
        }
    }
}
