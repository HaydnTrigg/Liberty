using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterText
{
    public EncounterText()
    {
        StringId = 0;
    }

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();

    public FormattedText Text = new();
    public uint StringId;
    public List<int> Parameters = new();

    public void CopyFrom(EncounterText other)
    {
        Text.CopyFrom(other.Text);
        StringId = other.StringId;
        Parameters.Clear();
        Parameters.AddRange(other.Parameters);
    }

    public virtual void Read(IniFileReader ini, uint firstValue)
    {
        StringId = (uint)ini.GetValueInt(firstValue++);

        int parameter = 0;
        while (!ini.IsValueEmpty(firstValue))
        {
            NamedValue.Find(EncounterTextParameter.Names, 15, ini.GetValueString(firstValue++), ref parameter);
            Parameters.Add(parameter);
        }
    }

    public virtual FormattedText? GetText(IEncounterTextParameters? textParameters)
    {
        return GetTextOwn(textParameters);
    }

    protected FormattedText? GetTextOwn(IEncounterTextParameters? textParameters)
    {
        if (Text.StringId == 0)
        {
            Text.BeginMadLib(StringId);
            foreach (int parameter in this.Parameters)
            {
                textParameters!.AppendParameter(parameter, Text);
            }
        }
        return Text;
    }

    public virtual bool IsEmpty()
    {
        return StringId == 0;
    }
}
