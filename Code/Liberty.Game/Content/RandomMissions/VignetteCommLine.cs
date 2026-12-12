using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteCommLine
{
    public VignetteCommLine()
    {
        Event = 0;
        Audience = EncounterCommReceiver.Base;
        MinDelay = 0.0f;
        MaxDelay = 0.0f;
    }

    public int Event;

    public int Audience;

    public float MinDelay;

    public float MaxDelay;

    public List<SceneString> Lines = new();

    public void Read(IniFileReader ini)
    {
        NamedValue.Find(EncounterCommEvent.Names, 17, ini.GetValueString(0), ref Event);
        NamedValue.Find(EncounterCommReceiver.Names, 12, ini.GetValueString(1), ref Audience);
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
            SceneString line = new(EncounterCommReceiver.Base);
            Lines.Add(line);
            NamedValue.Find(EncounterCommReceiver.Names, 12, ini.GetValueString(valueIndex++), ref line.Id);
            line.Text = ini.GetValueString(valueIndex++)!;
        }
    }
}
