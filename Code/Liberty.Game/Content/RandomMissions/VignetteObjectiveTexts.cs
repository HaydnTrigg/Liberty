using System.Collections.Generic;
using Liberty.Game.Common;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteObjectiveTexts : SortedDictionary<EncounterObjectiveKind, EncounterText>
{
    public EncounterText ForType(EncounterObjectiveKind type)
    {
        if (!TryGetValue(type, out EncounterText? text))
        {
            text = new EncounterText();
            Add(type, text);
        }
        return text;
    }

    public void Read(IniFileReader ini, uint first)
    {
        EncounterObjectiveKind type = EncounterObjectiveKind.None;
        Archetype.FindName(VignetteNode.s_objectiveNames.AsSpan(), ini.GetValueString(first++), ref type);
        EncounterText text = ForType(type);
        text.Parameters.Clear();
        text.Read(ini, first);
    }
}
