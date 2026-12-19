using Liberty.Game.Common;
using System.Collections.Generic;
using Liberty.Game.Content.Encounters;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteCommLine
{
    public VignetteCommLine()
    {
        Audience = EncounterCommReceiver.Base;
    }

    public EncounterCommEvent Event;

    public EncounterCommReceiver Audience;

    public float MinDelay;

    public float MaxDelay;

    public List<(EncounterCommReceiver Speaker, string Text)> Lines = new();

    public void Read(IniReader ini)
    {
        Archetype.FindName(EncounterCommEventNames.s_all.AsSpan(), ini.GetString(0), ref Event);
        Archetype.FindName(EncounterCommReceiverNames.s_all.AsSpan(), ini.GetString(1), ref Audience);
        MinDelay = ini.GetFloat(3);
        MaxDelay = ini.GetFloat(4);
        if ((Event == EncounterCommEvent.GlobalSuccess || Event == EncounterCommEvent.GlobalFailCombatRange ||
            Event == EncounterCommEvent.GlobalFailDestroyedCriticalLoot || Event == EncounterCommEvent.GlobalFailOther) && MaxDelay > 5.0f)
        {
            MaxDelay = 5.0f;
            MinDelay = 5.0f < MinDelay ? 5.0f : MinDelay;
        }
        uint valueIndex = 5;
        while (!ini.IsEmpty(valueIndex))
        {
            EncounterCommReceiver receiver = EncounterCommReceiver.Base;
            Archetype.FindName(EncounterCommReceiverNames.s_all.AsSpan(), ini.GetString(valueIndex++), ref receiver);
            Lines.Add((receiver, NameLimits.Cut(ini.GetString(valueIndex++), NameLimits.LongName)));
        }
    }
}
