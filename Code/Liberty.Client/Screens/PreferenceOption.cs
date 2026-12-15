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
        IsSlider = false;
        GrayInGame = false;
        NameOnly = false;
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

    public void Read(IniFileReader ini, bool apply)
    {
        int count = (int)ini.GetParameterCount();
        Ids = (StringId)ini.GetValueInt(0);
        if (count > 1)
        {
            ToolTipIds = (StringId)ini.GetValueInt(1);
            DefaultPercent = ini.GetValueInt(2);
            IsSlider = ini.GetValueBool(3);
            GrayInGame = ini.GetValueBool(4);
            if (count > 5)
            {
                DetailFrom = ini.GetValueInt(5);
                DetailTo = ini.GetValueInt(6);
            }
        }
        else
        {
            NameOnly = true;
        }

        if (apply)
        {
            PerformanceOptions.CallbackClass? option = PerformanceOptions.FindCallback(Ids);
            if (option != null)
            {
                option.SetValue((float)(DefaultPercent * 0.01));
            }
        }
    }
}
