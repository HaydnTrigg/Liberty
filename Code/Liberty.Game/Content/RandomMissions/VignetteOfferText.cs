using System;
using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteOfferText
{
    public VignetteOfferText()
    {
        AppendMode = false;
    }

    public bool AppendMode;

    public List<VignetteOfferLine> Lines = new();

    public void Read(IniFileReader ini)
    {
        string? mode = ini.GetValueString(0);
        if (string.Equals(mode, "append", StringComparison.OrdinalIgnoreCase))
        {
            AppendMode = true;
        }
        else if (string.Equals(mode, "replace", StringComparison.OrdinalIgnoreCase))
        {
            AppendMode = false;
        }

        bool newLine = true;
        VignetteOfferLine? line = null;
        uint valueIndex = 1;
        while (!ini.IsValueEmpty(valueIndex))
        {
            if (newLine)
            {
                newLine = false;
                line = new VignetteOfferLine();
                Lines.Add(line);
            }

            string? value = ini.GetValueString(valueIndex);
            if (LeadingNumber.WrappingInteger(value) != 0)
            {
                line!.StringId = (uint)ini.GetValueInt(valueIndex++);

                int parameter = 0;
                while (!ini.IsValueEmpty(valueIndex) && NamedValue.Find(EncounterTextParameter.Names, 15, ini.GetValueString(valueIndex), ref parameter))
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
                    line!.GrammaticalNumber = 1;
                }
                else if (string.Equals(value, "plural", StringComparison.OrdinalIgnoreCase))
                {
                    line!.GrammaticalNumber = 2;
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
                case 1:
                    fits = (line.HasParameter(1) && offerSingular) || (line.HasParameter(2) && hostileSingular);
                    break;
                case 2:
                    fits = (line.HasParameter(1) && !offerSingular) || (line.HasParameter(2) && !hostileSingular);
                    break;
                case 3:
                    fits = true;
                    break;
            }
            if (!fits)
            {
                continue;
            }

            FormattedText part = new();
            part.BeginMadLib(line.StringId);
            foreach (int parameter in line.Parameters)
            {
                textParameters.AppendParameter(parameter, part);
            }
            text.AppendFormattedText(part);
        }
    }
}
