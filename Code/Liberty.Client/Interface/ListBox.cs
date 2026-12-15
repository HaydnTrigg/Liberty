using System;
using Liberty.Client.Common;
using Liberty.Game.Server;

namespace Liberty.Client.Interface;

public class ListBox : Window3D
{
    public const int MaxItems = 256;

    public void Reset()
    {
        Selected = -1;
        MouseOver = -1;
        BlinkLine = -1;
        Count = 0;
        Lines = 16;
        Top = 0;
        Frame = true;
        Grid = false;
        Selectable = true;
    }

    public void SetValue(int index, CharacterSet.CharacterInfo? value)
    {
        if (index < Count && index < MaxItems)
        {
            Values[index] = value;
        }
    }

    public string? GetText(int index)
    {
        if (index >= 0 && index < Count && index < MaxItems && Items[index].Value is { } line)
        {
            return line.GetText();
        }
        return null;
    }

    public void SetSelected(int index)
    {
        if (index >= -1 && index < Count)
        {
            Selected = index;
        }
    }

    public void SetBlinkLine(int index)
    {
        if (index >= -1 && index < Count)
        {
            BlinkLine = index;
        }
    }

    public int MouseOver;

    public int BlinkLine;

    public IFont? ListFont;

    private IFont RequiredListFont => ListFont ?? throw new InvalidOperationException("The list box has no font.");

    public CharacterSet.CharacterInfo?[] Values = new CharacterSet.CharacterInfo?[MaxItems];

    public StringReference[] Items = Arrays.New<StringReference>(MaxItems);

    public int Top;

    public float Width;

    public float Height;

    public bool Frame;

    public bool Grid;

    public bool Selectable;

    public int Count;

    public int Lines;

    public int Selected;

    public void SetText(int index, string? text)
    {
        if (index >= Count || index >= MaxItems)
        {
            return;
        }

        Font.String line = Items[index].Value ??= Font.CreateString();
        line.SetFont(ListFont);
        line.SetText(text);
    }

    public CharacterSet.CharacterInfo? GetValue(int index)
    {
        if (index != -1 && index < Count && index < MaxItems)
        {
            return Values[index];
        }
        return null;
    }

    public void Add(string? text, CharacterSet.CharacterInfo? value)
    {
        if (Count >= MaxItems)
        {
            return;
        }

        int index = Count++;
        SetText(index, text);
        SetValue(index, value);
    }

    protected override void Destruct()
    {
        for (int itemIndex = MaxItems - 1; itemIndex >= 0; itemIndex--)
        {
            Items[itemIndex].Delete();
        }
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Reset();
        return base.Setup(parent, setup);
    }

    public ListBox()
    {
        Reset();
        ListFont = Font.FindFont("ListText");
    }

    public override void Update()
    {
        base.Update();

        Vector origin = Transform.Translation;
        ScreenPoint screenOrigin = Font.ToScreen(origin);
        ScreenPoint extent = Font.SizeToScreen(Width, Height, origin.Z);
        MouseOver = -1;
        if (Mouse.Position.X >= screenOrigin.X && Mouse.Position.X <= screenOrigin.X + extent.X &&
            Mouse.Position.Y >= screenOrigin.Y && Mouse.Position.Y <= screenOrigin.Y + extent.Y)
        {
            int lineHeight = RequiredListFont.GetHeight();
            int line = FloatToInt((Mouse.Position.Y - screenOrigin.Y) / lineHeight);
            if (line >= 0 && line < Count)
            {
                MouseOver = Top + line;
            }
        }
    }

    public override void Draw()
    {
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.Texture2D);

        Vector origin = Transform.Translation;
        ScreenPoint screenOrigin = Font.ToScreen(origin);
        ScreenPoint linePosition = screenOrigin;
        ScreenPoint extent = Font.SizeToScreen(Width, Height, origin.Z);
        int maxWidth = DoubleToInt(global::System.Math.Floor(extent.X));

        global::System.Span<float> textPosition = stackalloc float[2];
        int last = Top + Lines;
        if (last > Count)
        {
            last = Count;
        }
        for (int itemIndex = Top; itemIndex < last; itemIndex++)
        {
            if (Selected == itemIndex)
            {
                Font.SetColor(InterfaceColors.Yellow);
            }
            else if (BlinkLine == itemIndex)
            {
                Font.SetColor(InterfaceColors.Blink());
            }
            else
            {
                Font.SetColor(InterfaceColors.LightBlueAlpha);
            }

            if (Items[itemIndex].Value is { } line)
            {
                string? text = line.GetText();
                if (text != null)
                {
                    TextSize size = RequiredListFont.GetSize(text, -1);
                    int cut = 0;
                    if ((int)size.Width > maxWidth)
                    {
                        cut = (int)(size.Width - (uint)maxWidth);
                    }
                    textPosition[0] = linePosition.X;
                    textPosition[1] = linePosition.Y;
                    line.Draw(textPosition, 0.0f, (float)cut);
                }
            }
            linePosition.Y += (uint)RequiredListFont.GetHeight();
        }

        OpenGl.PushProjection();
        OpenGl.OrthoScreen();

        float frameLeft = screenOrigin.X;
        float frameTop = screenOrigin.Y;
        float frameRight = screenOrigin.X + extent.X;
        float frameBottom = screenOrigin.Y + extent.Y;
        if (Frame)
        {
            OpenGl.Begin(PrimitiveMode.Lines);
            OpenGl.Color3ubv(stackalloc byte[] { s_listDark.R, s_listDark.G, s_listDark.B });
            OpenGl.Vertex3f(frameLeft, frameTop, 0.0f);
            OpenGl.Vertex3f(frameRight, frameTop, 0.0f);
            OpenGl.Vertex3f(frameLeft, frameTop, 0.0f);
            OpenGl.Vertex3f(frameLeft, frameBottom, 0.0f);
            OpenGl.Color3ubv(stackalloc byte[] { s_listLight.R, s_listLight.G, s_listLight.B });
            OpenGl.Vertex3f(frameRight, frameTop, 0.0f);
            OpenGl.Vertex3f(frameRight, frameBottom, 0.0f);
            OpenGl.Vertex3f(frameLeft, frameBottom, 0.0f);
            OpenGl.Vertex3f(frameRight, frameBottom, 0.0f);
            OpenGl.End();
        }
        if (Grid)
        {
            int step = RequiredListFont.GetHeight();
            OpenGl.Color3ubv(stackalloc byte[] { s_listLight.R, s_listLight.G, s_listLight.B });
            OpenGl.Begin(PrimitiveMode.Lines);
            for (int gridLine = 0; gridLine <= Lines; gridLine++)
            {
                float gridY = frameTop + gridLine * step;
                OpenGl.Vertex3f(frameLeft, gridY, 0.0f);
                OpenGl.Vertex3f(frameRight, gridY, 0.0f);
            }
            OpenGl.End();
        }
        OpenGl.PopProjection();

        base.Draw();
    }

    public override bool HitTest(in Vector mouse)
    {
        Vector hitPoint = mouse * (Transform.Translation.Z / mouse.Z);
        float deltaX = hitPoint.X - Transform.Translation.X;
        if (deltaX >= 0.0f && deltaX <= Width)
        {
            float deltaY = Transform.Translation.Y - hitPoint.Y;
            if (deltaY >= 0.0f && deltaY <= Height)
            {
                return true;
            }
        }
        return false;
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (!Selectable || mouseEvent.Type == WindowEventType.Released || mouseEvent.Key != KeyMap.KeyButton0)
        {
            return false;
        }

        Selected = MouseOver;
        if (Selected >= Count)
        {
            Selected = -1;
        }
        if (Parent == null)
        {
            return false;
        }

        if (mouseEvent.Type == WindowEventType.Pressed)
        {
            Parent.HandleCommand(WindowCommand.ItemClicked, null, Selected);
            return true;
        }
        if (mouseEvent.Type == WindowEventType.DoubleClicked)
        {
            Parent.HandleCommand(WindowCommand.ItemDoubleClicked, null, Selected);
            return true;
        }
        return false;
    }

    internal static readonly Rgba s_listDark = new(55, 73, 90, 255);

    internal static readonly Rgba s_listLight = new(155, 205, 255, 255);
}
