using Liberty.Files.Ini;

namespace Liberty.Client.Screens;

public class PreferenceOption
{
    public PreferenceOption()
    {
        Ids = StringId.Invalid;
        ToolTipIds = StringId.Invalid;
        DefaultPercent = -1;
        DetailFrom = -1;
        DetailTo = -1;
    }

    public StringId Ids;
    public StringId ToolTipIds;
    public int DefaultPercent;
    public int DetailFrom;
    public int DetailTo;
    public bool IsSlider;
    public bool GrayInGame;
    public bool NameOnly;

    public PreferenceOption Clone()
    {
        PreferenceOption copy = new PreferenceOption();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PreferenceOption other)
    {
        Ids = other.Ids;
        ToolTipIds = other.ToolTipIds;
        DefaultPercent = other.DefaultPercent;
        DetailFrom = other.DetailFrom;
        DetailTo = other.DetailTo;
        IsSlider = other.IsSlider;
        GrayInGame = other.GrayInGame;
        NameOnly = other.NameOnly;
    }

    public void Read(IniReader ini, bool apply)
    {
        int count = (int)ini.ParameterCount;
        Ids = (StringId)ini.GetInt(0);
        if (count > 1)
        {
            ToolTipIds = (StringId)ini.GetInt(1);
            DefaultPercent = ini.GetInt(2);
            IsSlider = ini.GetBool(3);
            GrayInGame = ini.GetBool(4);
            if (count > 5)
            {
                DetailFrom = ini.GetInt(5);
                DetailTo = ini.GetInt(6);
            }
        }
        else
        {
            NameOnly = true;
        }

        if (apply)
        {
            PerformanceOptions.FindCallback(Ids)?.Value = (float)(DefaultPercent * 0.01);
        }
    }
}
