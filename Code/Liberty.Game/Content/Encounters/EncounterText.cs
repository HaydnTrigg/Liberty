using Liberty.Game.Common;
using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Encounters;

public class EncounterText
{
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

    public virtual void Read(IniReader ini, uint firstValue)
    {
        StringId = (StringId)ini.GetInt(firstValue++);

        EncounterTextParameter parameter = EncounterTextParameter.None;
        while (!ini.IsEmpty(firstValue))
        {
            Archetype.FindName(EncounterTextParameterNames.s_all.AsSpan(), ini.GetString(firstValue++), ref parameter);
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
