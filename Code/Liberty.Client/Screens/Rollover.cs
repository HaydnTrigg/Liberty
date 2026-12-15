using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class Rollover : TextWindow
{
    public override bool HitTest(in Vector mouse)
    {
        return false;
    }

    public ToolTipInfo ShownTip = new();
    public SortedDictionary<StringId, StringId> RolloverTable = [];
    public float ShowTimeLeft;
    public Vector Position;
    public bool WasShown;
    public float QuickShowTimeLeft;
    public float HoverTime;
    public float PositionX;

    public static Rollover? Window;

    public Rollover()
    {
        Initialize();
        Visible = false;
        Window = this;
    }

    protected override void Destruct()
    {
        if (Window == this)
        {
            Window = null;
        }
        ShownTip.Delete();
        base.Destruct();
    }

    public new void Initialize()
    {
        ZOrder = 10;
        ShowTimeLeft = 0.0f;
        QuickShowTimeLeft = 0.0f;
        HoverTime = 0.0f;
        PositionX = -0.51f;
        WasShown = false;
        Text.SetFont(Font.FindFont("Rollover"));
        Text.MaxLines = 4;
        Text.SetWrap(true);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, setup);
        Visible = false;
        Layer = NeuroNet.TopLayer;
        Size = PopupTextSize;
        BackColor = s_backColor;
        Color = s_textColor;
        PlaceAtTop(this);
        Load();
        return true;
    }

    public void Tick(double deltaTime)
    {
        if (!Mouse.IsEnabled())
        {
            Visible = false;
            ShowTimeLeft = 0.0f;
            return;
        }

        if (!Visible)
        {
            Active = false;
            if (QuickShowTimeLeft > 0.0f)
            {
                QuickShowTimeLeft -= (float)deltaTime;
                if (QuickShowTimeLeft < 0.0f)
                {
                    QuickShowTimeLeft = 0.0f;
                }
            }
        }
        else
        {
            QuickShowTimeLeft = QuickShowTime;
        }

        WasShown = Visible;

        if (s_lastMousePosition.X == Mouse.Position.X && s_lastMousePosition.Y == Mouse.Position.Y)
        {
            HoverTime += (float)deltaTime;
        }
        else
        {
            s_lastMousePosition = Mouse.Position;
            HoverTime = 0.0f;
        }

        if (ShowTimeLeft > 0.0f)
        {
            ShowTimeLeft -= (float)deltaTime;
            if (ShowTimeLeft <= 0.0f)
            {
                ShowTimeLeft = 0.0f;
                Visible = false;
            }
        }
        else
        {
            Visible = false;
        }
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            Visible = false;
            return true;
        }
        return false;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !Visible || Letterbox.IsOn())
        {
            return;
        }

        OpenGl.DepthMask(false);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);

        Text.SetSize(TextWidth, Transform.Translation.Z);
        TextSize textSize = Text.GetSize();
        Width = (float)textSize.Width;
        Height = (float)textSize.Height;

        ScreenPoint screenPosition = Font.ToScreen(Transform.Translation);
        ToolTip.DrawBox(global::System.MathF.Floor(screenPosition.X), global::System.MathF.Floor(screenPosition.Y), Width + 3.0f, Height + 2.0f, BackColor);

        Font.SetColor(Color);
        TextBox box = new();
        box.X = screenPosition.X + 1.0f;
        box.Y = screenPosition.Y;
        box.Width = (float)textSize.Width;
        box.Height = (float)textSize.Height;
        box.HorizontalAlign = TextAlignment.Near;
        box.VerticalAlign = TextAlignment.Near;
        box.Draw(Text, 0.0f, 0.0f);

        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
    }

    public void Load()
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, "interface\\Rollover.ini", null);

        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("RolloverTable"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("map"))
                {
                    StringId tipIds = (StringId)FloatToInt(ini.GetValueFloat(0));
                    StringId rolloverIds = (StringId)FloatToInt(ini.GetValueFloat(1));
                    RolloverTable.TryAdd(tipIds, rolloverIds);
                }
            }
        }
    }

    public void Request(ToolTipInfo tip)
    {
        if (!CanShow(this, tip))
        {
            return;
        }
        if (ShowTimeLeft > 0.0f)
        {
            return;
        }
        if (!((ShownTip.Id == tip.Id && WasShown) || QuickShowTimeLeft > 0.0f || HoverTime >= HoverTimeToShow))
        {
            return;
        }

        if (!RolloverTable.TryGetValue(tip.TextId, out StringId rolloverIds))
        {
            return;
        }

        using ToolTipInfo rollover = new();
        rollover.TextId = rolloverIds;
        rollover.Id = tip.Id;
        rollover.Text.CopyFrom(tip.Text);

        Active = true;
        if (ShownTip.Id == rollover.Id)
        {
            Visible = true;
            return;
        }

        PlaceAtTop(this);
        ShownTip.Id = rollover.Id;
        Visible = true;
        ShownTip.TextId = rollover.TextId;
        if (rollover.TextId != StringId.None)
        {
            string loaded = "";
            ResourceStrings.Load(rollover.TextId, ref loaded, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, loaded);
            SetText(NeuroNet.Text());
        }
        else
        {
            SetText(rollover.Text.Value);
        }
        MoveTo(Position);
        KnowledgeMap.Learn(rollover.TextId);
    }

    public void Show(ToolTipInfo tip, float time)
    {
        if (!CanShow(this, tip))
        {
            return;
        }

        Active = true;
        if (ShownTip.Id == tip.Id && ShowTimeLeft > 0.0f)
        {
            Visible = true;
            return;
        }

        PlaceAtTop(this);
        ShowTimeLeft = time;
        Visible = true;
        ShownTip.Id = tip.Id;
        ShownTip.TextId = tip.TextId;
        if (ShownTip.TextId != StringId.None)
        {
            string loaded = "";
            ResourceStrings.Load(ShownTip.TextId, ref loaded, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, loaded);
            SetText(NeuroNet.Text());
        }
        else
        {
            SetText(tip.Text.Value);
        }
        MoveTo(Position);
        KnowledgeMap.Learn(tip.TextId);
    }

    public void Show(ToolTipInfo tip, float time, float positionX)
    {
        if (!CanShow(this, tip))
        {
            return;
        }

        Active = true;
        if (ShownTip.Id == tip.Id && ShowTimeLeft > 0.0f)
        {
            Visible = true;
            return;
        }

        Position = new Vector(positionX, TopY, -1.0f);
        ShowTimeLeft = time;
        Visible = true;
        ShownTip.Id = tip.Id;
        ShownTip.TextId = tip.TextId;
        if (ShownTip.TextId != StringId.None)
        {
            string loaded = "";
            ResourceStrings.Load(ShownTip.TextId, ref loaded, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, loaded);
            SetText(NeuroNet.Text());
        }
        else
        {
            SetText(tip.Text.Value);
        }
        MoveTo(Position);
        KnowledgeMap.Learn(tip.TextId);
    }

    public static void ShowAt(StringId ids, float time, float positionX)
    {
        if (Rollover.Window != null)
        {
            using ToolTipInfo tip = new();
            tip.Id = (int)ids;
            tip.TextId = ids;
            Rollover.Window.Show(tip, time, positionX);
        }
    }

    public static void Destroy()
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.OnClose();
            Rollover.Window.Delete();
        }
    }

    public static void HideWindow()
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.ShowTimeLeft = 0.0f;
            Rollover.Window.Visible = false;
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.rollover");
        census.Flag("rollover.window", Rollover.Window != null);
        if (Rollover.Window == null)
        {
            return;
        }
        foreach ((StringId tipIds, StringId rolloverIds) in Rollover.Window.RolloverTable)
        {
            census.Integer($"rollover {tipIds:d}", rolloverIds);
        }
        census.Integer("rollover.count", Rollover.Window.RolloverTable.Count);
    }

    public static void Update(double deltaTime)
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.Tick(deltaTime);
        }
    }

    public static void RequestTip(ToolTipInfo tip)
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.Request(tip);
        }
    }

    public static void ShowTip(ToolTipInfo tip, float time)
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.Show(tip, time);
        }
    }

    public static void Show(StringId ids, float time)
    {
        if (Rollover.Window != null)
        {
            using ToolTipInfo tip = new();
            tip.Id = (int)ids;
            tip.TextId = ids;
            Rollover.Window.Show(tip, time);
        }
    }

    public static void ShowTipAt(ToolTipInfo tip, float time, float positionX)
    {
        if (Rollover.Window != null)
        {
            Rollover.Window.Show(tip, time, positionX);
        }
    }

    internal static readonly Rgba s_backColor = new(0x43, 0x43, 0x43, 0xFF);
    internal static readonly Rgba s_textColor = new(0x87, 0xC3, 0xE0, 0xFF);
    internal const float TextWidth = 0.29f;
    internal const float TopY = 0.385f;
    internal const float HoverTimeToShow = 0.25f;
    internal const float QuickShowTime = 0.5f;
    internal const float IntroX = 0.2f;
    internal static global::Liberty.Platform.Interop.Point s_lastMousePosition = new global::Liberty.Platform.Interop.Point { X = 0, Y = 0 };

    internal static void PlaceAtTop(Rollover window)
    {
        float positionX = ClientMain.InIntro() ? IntroX : window.PositionX;
        window.Position = new Vector(positionX, TopY, -1.0f);
    }

    internal static bool CanShow(Rollover window, ToolTipInfo tip)
    {
        if (tip.TextId == StringId.None)
        {
            return false;
        }
        if (!Mouse.IsEnabled())
        {
            window.Visible = false;
            return false;
        }
        return PerformanceOptions.RequireCallback("enable_rollover").Applied >= 0.999;
    }
}
