
namespace Liberty.Client;
using static Liberty.Client.NN_ArrivalText_cpp;

public partial class NN_ArrivalText
{
    public NN_ArrivalText()
    {
        arrivalTextWindow = this;
        named = false;
    }

    protected override void Destruct()
    {
        arrivalTextWindow = null;
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        text = create_text("ArrivalText", "PageHeader", new Vector(-0.45f, 0.24f, 0.0f), null, 0.95f, 0.06f, 1.4f, 0, 0, 0,
            true);
        text!.handle_message(WIN_SET_COLOR, MsgArg.Of(colorLightGreen), 1);
        text.hide();
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        showTime = 2.0f;
        delay = 4.0f;
        return base.setup(parent, param);
    }

    public override void update()
    {
        if (NeuroNet_IsWindowOpen())
        {
            Win3D_Destroy(this);
            return;
        }

        if (named)
        {
            if (Letterbox_IsOn())
            {
                text!.hide();
                return;
            }
            if (delay <= 0.0f)
            {
                text!.show();
            }
        }

        bool shown = text!.visible;
        if (delay <= 0.0f && shown && (missionObjectiveWindow != null || HUD_Comm_IsSpeakerShown()))
        {
            Win3D_Destroy(this);
            return;
        }

        update_Own();

        if (!text.visible)
        {
            if (missionObjectiveWindow == null && !HUD_Comm_IsSpeakerShown())
            {
                delay = (float)(delay - Timing_GetDelta());
                if (delay < 0.0f)
                {
                    text.show();
                }
            }
        }
        else if (!text.typing)
        {
            showTime = (float)(showTime - Timing_GetDelta());
            if (showTime < 0.0f)
            {
                Win3D_Destroy(this);
                return;
            }
        }

        if (!shown && text.visible)
        {
            text.handle_message(TEXT_TYPE, 1, TYPE_INTERVAL);
        }
    }

    public void show_base(float time)
    {
        if (!Player_InBase())
        {
            return;
        }

        named = false;
        uint @base = locationController.get_base_name();
        uint system = GetSystemName();
        if (@base == 0 || system == 0)
        {
            return;
        }

        string result = SetTwoNames(text, IDS_ARRIVAL_PLACE, @base, system);

        int length = result.Length;
        if (time > 0.0f)
        {
            delay = time - (length * (TYPE_INTERVAL / 1000.0f) + showTime);
            if (delay < 0.0f)
            {
                delay = 0.0f;
            }
        }
    }

    public void show_system(bool delayed)
    {
        named = true;
        uint system = GetSystemName();
        uint region = GetRegion(system);
        if (system == 0)
        {
            return;
        }

        if (region != 0)
        {
            SetTwoNames(text, IDS_ARRIVAL_SYSTEM_REGION, system, region);
        }
        else
        {
            string format = "";
            string name = "";
            string result;
            LoadResourceString(IDS_ARRIVAL_SYSTEM, ref format, 64);
            LoadResourceString(system, ref name, neuroNetBufferSize / 2);
            result = Text.Fit(CFormat.Swprintf(format, name), neuroNetBufferSize - 1);
            result = result.ToUpperInvariant();
            text!.handle_message(TEXT_SET_TEXT, result, 0);
            delay = 2.0f;
        }

        if (delayed)
        {
            delay = 2.0f;
        }
    }

    public void show_location(uint name)
    {
        named = false;
        uint system = GetSystemName();
        if (name == 0 || system == 0)
        {
            return;
        }

        SetTwoNames(text, IDS_ARRIVAL_PLACE, name, system);
        delay = 2.0f;
    }

    public bool is_shown()
    {
        return text!.visible;
    }
}

public static partial class Globals
{
    public static void ArrivalText_Show(float time)
    {
        NN_ArrivalText? window = GetWindow();
        if (window != null)
        {
            window.show_base(time);
        }
    }

    public static void ArrivalText_ShowSystem()
    {
        NN_ArrivalText? window = GetWindow();
        if (window != null)
        {
            window.show_system(false);
        }
    }

    public static void ArrivalText_ShowSystemDelayed()
    {
        NN_ArrivalText? window = GetWindow();
        if (window != null)
        {
            window.show_system(true);
        }
    }

    public static void ArrivalText_ShowLocation(uint name)
    {
        NN_ArrivalText? window = GetWindow();
        if (window != null)
        {
            window.show_location(name);
        }
    }

    public static void ArrivalText_ShowString(float time, int ids)
    {
        NN_ArrivalText? window = GetWindow();
        if (window != null)
        {
            window.delay = time;
            window.named = false;
            window.text!.set_text_resource((uint)ids);
        }
    }

    public static void ArrivalText_Finish()
    {
        NN_ArrivalText? window = arrivalTextWindow;
        if (window != null)
        {
            if (window.delay > 0.0f)
            {
                if (window.delay > 1.0f)
                {
                    window.delay = 1.0f;
                }
            }
            else
            {
                Win3D_Destroy(window);
            }
        }
    }

    public static void ArrivalText_Close()
    {
        Win3D_Destroy(arrivalTextWindow);
    }
}

internal static partial class NN_ArrivalText_cpp
{
    internal static WINFACTORY<NN_ArrivalText> factory;
    internal const uint IDS_ARRIVAL_PLACE = 1372;
    internal const uint IDS_ARRIVAL_SYSTEM = 1373;
    internal const uint IDS_ARRIVAL_SYSTEM_REGION = 1374;
    internal const int TYPE_INTERVAL = 60;

    internal static uint GetRegion(uint system)
    {
        if (system >= 0x30001 && system <= 0x30005)
        {
            return 1249;
        }
        if (system >= 0x30006 && system <= 0x3000B)
        {
            return 1250;
        }
        if (system >= 0x3000C && system <= 0x30011)
        {
            return 1252;
        }
        if (system >= 0x30012 && system <= 0x30018)
        {
            return 1251;
        }
        return 0;
    }

    internal static uint GetSystemName()
    {
        Universe.ISystem? info = Universe.get_system(Player_GetSystem());
        return info != null ? info.get_name() : 0;
    }

    internal static string SetTwoNames(TextControl? text, uint format, uint name1, uint name2)
    {
        string formatText = "";
        string first = "";
        string second = "";
        string result;

        LoadResourceString(format, ref formatText, 64);
        LoadResourceString(name1, ref first, neuroNetBufferSize / 2);
        LoadResourceString(name2, ref second, neuroNetBufferSize / 2);
        result = Text.Fit(CFormat.Swprintf(formatText, first, second), neuroNetBufferSize - 1);
        result = result.ToUpperInvariant();
        text!.handle_message(TEXT_SET_TEXT, result, 0);
        return result;
    }

    internal static NN_ArrivalText? GetWindow()
    {
        if (arrivalTextWindow == null)
        {
            Win3D_CreateWindow("NN_ArrivalText", "NN_ArrivalText", null, 0);
        }
        return arrivalTextWindow;
    }
}
