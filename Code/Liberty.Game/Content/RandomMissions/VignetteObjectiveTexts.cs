using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteObjectiveTexts : SortedDictionary<int, EncounterText>
{
    public EncounterText ForType(int type)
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
        int type = 0;
        NamedValue.Find(VignetteNode.s_objectiveNames, (uint)VignetteNode.s_objectiveNames.Length, ini.GetValueString(first++), ref type);
        EncounterText text = ForType(type);
        text.Parameters.Clear();
        text.Read(ini, first);
    }
}
