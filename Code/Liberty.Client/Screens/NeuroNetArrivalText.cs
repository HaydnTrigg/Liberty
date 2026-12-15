using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetArrivalText : WindowControl
{
    public TextControl Text { get => field ?? throw new InvalidOperationException("The arrival text window has no text."); private set; }
    public float ShowTimeLeft;
    public float Delay;
    public bool ShowsSystemName;

    public static NeuroNetArrivalText? Window;

    public NeuroNetArrivalText()
    {
        Window = this;
        ShowsSystemName = false;
    }

    protected override void Destruct()
    {
        Window = null;
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Text = CreateText("ArrivalText", "PageHeader", new Vector(-0.45f, 0.24f, 0.0f), null, 0.95f, 0.06f, StringId.None, TextAlignment.Near, StringId.None,
            true);
        Text.SetCustomColor(InterfaceColors.LightGreen, true);
        Text.Hide();
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        ShowTimeLeft = 2.0f;
        Delay = 4.0f;
        return base.Setup(parent, setup);
    }

    public override void Update()
    {
        if (NeuroNet.IsWindowOpen())
        {
            WindowManager.Destroy(this);
            return;
        }

        if (ShowsSystemName)
        {
            if (Letterbox.IsOn())
            {
                Text.Hide();
                return;
            }
            if (Delay <= 0.0f)
            {
                Text.Show();
            }
        }

        bool shown = Text.Visible;
        if (Delay <= 0.0f && shown && (MissionObjectiveWindow.Instance != null || HudReceiver.IsSpeakerShown()))
        {
            WindowManager.Destroy(this);
            return;
        }

        UpdateOwn();

        if (!Text.Visible)
        {
            if (MissionObjectiveWindow.Instance == null && !HudReceiver.IsSpeakerShown())
            {
                Delay = (float)(Delay - FrameTiming.GetDelta());
                if (Delay < 0.0f)
                {
                    Text.Show();
                }
            }
        }
        else if (!Text.Typing)
        {
            ShowTimeLeft = (float)(ShowTimeLeft - FrameTiming.GetDelta());
            if (ShowTimeLeft < 0.0f)
            {
                WindowManager.Destroy(this);
                return;
            }
        }

        if (!shown && Text.Visible)
        {
            Text.TypeOut((uint)TypeIntervalMilliseconds);
        }
    }

    public void ShowBase(float time)
    {
        if (!Player.IsDocked())
        {
            return;
        }

        ShowsSystemName = false;
        StringId baseName = LocationController.Instance.GetBaseName();
        StringId systemName = GetSystemName();
        if (baseName == StringId.None || systemName == StringId.None)
        {
            return;
        }

        string result = SetTwoNames(Text, IdsArrivalPlace, baseName, systemName);

        int length = result.Length;
        if (time > 0.0f)
        {
            Delay = time - (length * (TypeIntervalMilliseconds / 1000.0f) + ShowTimeLeft);
            if (Delay < 0.0f)
            {
                Delay = 0.0f;
            }
        }
    }

    public void ShowSystem(bool delayed)
    {
        ShowsSystemName = true;
        StringId systemName = GetSystemName();
        StringId regionName = GetRegionName(systemName);
        if (systemName == StringId.None)
        {
            return;
        }

        if (regionName != StringId.None)
        {
            SetTwoNames(Text, IdsArrivalSystemRegion, systemName, regionName);
        }
        else
        {
            string formatText = "";
            string systemNameText = "";
            ResourceStrings.Load(IdsArrivalSystem, ref formatText, 64);
            ResourceStrings.Load(systemName, ref systemNameText, NeuroNet.BufferSize / 2);
            string result = ResourceFormat.FormatWide(formatText, systemNameText).ToUpperInvariant();
            Text.ReplaceText(result);
            Delay = 2.0f;
        }

        if (delayed)
        {
            Delay = 2.0f;
        }
    }

    public void ShowLocation(StringId name)
    {
        ShowsSystemName = false;
        StringId systemName = GetSystemName();
        if (name == StringId.None || systemName == StringId.None)
        {
            return;
        }

        SetTwoNames(Text, IdsArrivalPlace, name, systemName);
        Delay = 2.0f;
    }

    public bool IsShown()
    {
        return Text.Visible;
    }

    public static void ShowBaseArrival(float time)
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.ShowBase(time);
        }
    }

    public static void ShowSystem()
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.ShowSystem(false);
        }
    }

    public static void ShowSystemDelayed()
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.ShowSystem(true);
        }
    }

    public static void ShowArrivalLocation(StringId name)
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.ShowLocation(name);
        }
    }

    public static void ShowString(float time, StringId ids)
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.Delay = time;
            window.ShowsSystemName = false;
            window.Text.ReplaceTextIds(ids);
        }
    }

    public static void Finish()
    {
        NeuroNetArrivalText? window = Window;
        if (window != null)
        {
            if (window.Delay > 0.0f)
            {
                if (window.Delay > 1.0f)
                {
                    window.Delay = 1.0f;
                }
            }
            else
            {
                WindowManager.Destroy(window);
            }
        }
    }

    public static void CloseWindow()
    {
        WindowManager.Destroy(Window);
    }

    internal const StringId IdsArrivalPlace = (StringId)1372;
    internal const StringId IdsArrivalSystem = (StringId)1373;
    internal const StringId IdsArrivalSystemRegion = (StringId)1374;
    internal const int TypeIntervalMilliseconds = 60;

    internal static StringId GetRegionName(StringId systemName)
    {
        if (systemName >= IdsFirstLibertySystem && systemName <= IdsLastLibertySystem)
        {
            return IdsLiberty;
        }
        if (systemName >= IdsFirstBretoniaSystem && systemName <= IdsLastBretoniaSystem)
        {
            return IdsBretonia;
        }
        if (systemName >= IdsFirstRheinlandSystem && systemName <= IdsLastRheinlandSystem)
        {
            return IdsRheinland;
        }
        if (systemName >= IdsFirstKusariSystem && systemName <= IdsLastKusariSystem)
        {
            return IdsKusari;
        }
        return StringId.None;
    }

    internal static StringId GetSystemName()
    {
        Universe.StarSystem? starSystem = Universe.GetSystem(Player.GetSystem());
        return starSystem != null ? starSystem.GetName() : StringId.None;
    }

    internal static string SetTwoNames(TextControl text, StringId idsFormat, StringId idsFirstName, StringId idsSecondName)
    {
        string formatText = "";
        string firstName = "";
        string secondName = "";

        ResourceStrings.Load(idsFormat, ref formatText, 64);
        ResourceStrings.Load(idsFirstName, ref firstName, NeuroNet.BufferSize / 2);
        ResourceStrings.Load(idsSecondName, ref secondName, NeuroNet.BufferSize / 2);
        string result = ResourceFormat.FormatWide(formatText, firstName, secondName).ToUpperInvariant();
        text.ReplaceText(result);
        return result;
    }

    internal static NeuroNetArrivalText? GetWindow()
    {
        if (Window == null)
        {
            WindowManager.CreateWindow("NN_ArrivalText", "NN_ArrivalText", null, null);
        }
        return Window;
    }

    internal const StringId IdsFirstLibertySystem = (StringId)0x30001;
    internal const StringId IdsLastLibertySystem = (StringId)0x30005;
    internal const StringId IdsFirstBretoniaSystem = (StringId)0x30006;
    internal const StringId IdsLastBretoniaSystem = (StringId)0x3000B;
    internal const StringId IdsFirstRheinlandSystem = (StringId)0x3000C;
    internal const StringId IdsLastRheinlandSystem = (StringId)0x30011;
    internal const StringId IdsFirstKusariSystem = (StringId)0x30012;
    internal const StringId IdsLastKusariSystem = (StringId)0x30018;
    internal const StringId IdsLiberty = (StringId)1249;
    internal const StringId IdsBretonia = (StringId)1250;
    internal const StringId IdsKusari = (StringId)1251;
    internal const StringId IdsRheinland = (StringId)1252;
}
