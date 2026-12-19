using Liberty.Files.Ini;
using Liberty.Game.Common;
using System;
using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteOfferText
{
    public bool AppendMode;

    public List<VignetteOfferLine> Lines = new();

    public void Read(IniReader ini)
    {
        string? mode = ini.GetString(0);
        if (string.Equals(mode, "append", StringComparison.OrdinalIgnoreCase))
        {
            AppendMode = true;
        }
        else if (string.Equals(mode, "replace", StringComparison.OrdinalIgnoreCase))
        {
            AppendMode = false;
        }

        bool newLine = true;
        uint valueIndex = 1;
        while (!ini.IsEmpty(valueIndex))
        {
            if (newLine)
            {
                newLine = false;
                Lines.Add(new VignetteOfferLine());
            }
            VignetteOfferLine line = Lines[^1];

            string? value = ini.GetString(valueIndex);
            if (Numbers.ParseInt(value) != 0)
            {
                line.StringId = (StringId)ini.GetInt(valueIndex++);

                EncounterTextParameter parameter = EncounterTextParameter.None;
                while (!ini.IsEmpty(valueIndex) && Archetype.FindName(EncounterTextParameterNames.s_all.AsSpan(), ini.GetString(valueIndex), ref parameter))
                {
                    line.Parameters.Add(parameter);
                    valueIndex++;
                }
                newLine = true;
            }
            else
            {
                if (string.Equals(value, "singular", StringComparison.OrdinalIgnoreCase))
                {
                    line.GrammaticalNumber = GrammaticalNumber.Singular;
                }
                else if (string.Equals(value, "plural", StringComparison.OrdinalIgnoreCase))
                {
                    line.GrammaticalNumber = GrammaticalNumber.Plural;
                }
                valueIndex++;
            }
        }
    }

    public void Append(bool offerSingular, bool hostileSingular, FormattedText text, IEncounterTextParameters textParameters)
    {
        foreach (VignetteOfferLine line in Lines)
        {
            bool fits = false;
            switch (line.GrammaticalNumber)
            {
                case GrammaticalNumber.Singular:
                    fits = (line.HasParameter(EncounterTextParameter.OfferGroup) && offerSingular) || (line.HasParameter(EncounterTextParameter.HostileGroup) && hostileSingular);
                    break;
                case GrammaticalNumber.Plural:
                    fits = (line.HasParameter(EncounterTextParameter.OfferGroup) && !offerSingular) || (line.HasParameter(EncounterTextParameter.HostileGroup) && !hostileSingular);
                    break;
                case GrammaticalNumber.Any:
                    fits = true;
                    break;
            }
            if (!fits)
            {
                continue;
            }

            FormattedText part = new();
            part.BeginMadLib(line.StringId);
            foreach (EncounterTextParameter parameter in line.Parameters)
            {
                textParameters.AppendParameter(parameter, part);
            }
            text.AppendFormattedText(part);
        }
    }
}
