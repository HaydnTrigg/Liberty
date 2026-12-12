using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetArrivalText : WindowControl
{
    public TextControl? Text;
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

    public override bool Setup(Window3D? parent, object? argument)
    {
        Text = CreateText("ArrivalText", "PageHeader", new Vector(-0.45f, 0.24f, 0.0f), null, 0.95f, 0.06f, 0, 0, 0,
            true);
        Text!.SetCustomColor(InterfaceColors.LightGreen, true);
        Text.Hide();
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        ShowTimeLeft = 2.0f;
        Delay = 4.0f;
        return base.Setup(parent, argument);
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
                Text!.Hide();
                return;
            }
            if (Delay <= 0.0f)
            {
                Text!.Show();
            }
        }

        bool shown = Text!.Visible;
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
        uint baseName = LocationController.Instance.GetBaseName();
        uint systemName = GetSystemName();
        if (baseName == 0 || systemName == 0)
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
        uint systemName = GetSystemName();
        uint regionName = GetRegionName(systemName);
        if (systemName == 0)
        {
            return;
        }

        if (regionName != 0)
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
            Text!.ReplaceText(result);
            Delay = 2.0f;
        }

        if (delayed)
        {
            Delay = 2.0f;
        }
    }

    public void ShowLocation(uint name)
    {
        ShowsSystemName = false;
        uint systemName = GetSystemName();
        if (name == 0 || systemName == 0)
        {
            return;
        }

        SetTwoNames(Text, IdsArrivalPlace, name, systemName);
        Delay = 2.0f;
    }

    public bool IsShown()
    {
        return Text!.Visible;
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

    public static void ShowArrivalLocation(uint name)
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.ShowLocation(name);
        }
    }

    public static void ShowString(float time, int ids)
    {
        NeuroNetArrivalText? window = GetWindow();
        if (window != null)
        {
            window.Delay = time;
            window.ShowsSystemName = false;
            window.Text!.ReplaceTextIds((uint)ids);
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

    internal const uint IdsArrivalPlace = 1372;
    internal const uint IdsArrivalSystem = 1373;
    internal const uint IdsArrivalSystemRegion = 1374;
    internal const int TypeIntervalMilliseconds = 60;

    internal static uint GetRegionName(uint systemName)
    {
        if (systemName >= 0x30001 && systemName <= 0x30005)
        {
            return 1249;
        }
        if (systemName >= 0x30006 && systemName <= 0x3000B)
        {
            return 1250;
        }
        if (systemName >= 0x3000C && systemName <= 0x30011)
        {
            return 1252;
        }
        if (systemName >= 0x30012 && systemName <= 0x30018)
        {
            return 1251;
        }
        return 0;
    }

    internal static uint GetSystemName()
    {
        Universe.StarSystem? starSystem = Universe.GetSystem(Player.GetSystem());
        return starSystem != null ? starSystem.GetName() : 0;
    }

    internal static string SetTwoNames(TextControl? text, uint idsFormat, uint idsFirstName, uint idsSecondName)
    {
        string formatText = "";
        string firstName = "";
        string secondName = "";

        ResourceStrings.Load(idsFormat, ref formatText, 64);
        ResourceStrings.Load(idsFirstName, ref firstName, NeuroNet.BufferSize / 2);
        ResourceStrings.Load(idsSecondName, ref secondName, NeuroNet.BufferSize / 2);
        string result = ResourceFormat.FormatWide(formatText, firstName, secondName).ToUpperInvariant();
        text!.ReplaceText(result);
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
}
