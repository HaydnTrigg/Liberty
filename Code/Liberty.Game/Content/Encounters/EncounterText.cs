using Liberty.Game.Common;
using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterText
{
    public EncounterText()
    {
        StringId = StringId.None;
    }

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();

    public FormattedText Text = new();
    public StringId StringId;
    public List<EncounterTextParameter> Parameters = new();

    public void CopyFrom(EncounterText other)
    {
        Text.CopyFrom(other.Text);
        StringId = other.StringId;
        Parameters.Clear();
        Parameters.AddRange(other.Parameters);
    }

    public virtual void Read(IniFileReader ini, uint firstValue)
    {
        StringId = (StringId)ini.GetValueInt(firstValue++);

        EncounterTextParameter parameter = EncounterTextParameter.None;
        while (!ini.IsValueEmpty(firstValue))
        {
            Archetype.FindName(EncounterTextParameterNames.s_all.AsSpan(), ini.GetValueString(firstValue++), ref parameter);
            Parameters.Add(parameter);
        }
    }

    public virtual FormattedText GetText(IEncounterTextParameters textParameters)
    {
        return GetTextOwn(textParameters);
    }

    protected FormattedText GetTextOwn(IEncounterTextParameters textParameters)
    {
        if (Text.StringId == StringId.None)
        {
            Text.BeginMadLib(StringId);
            foreach (EncounterTextParameter parameter in this.Parameters)
            {
                textParameters.AppendParameter(parameter, Text);
            }
        }
        return Text;
    }

    public virtual bool IsEmpty()
    {
        return StringId == StringId.None;
    }
}
