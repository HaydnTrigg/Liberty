global using static Liberty.Client.TextControl_h;

namespace Liberty.Client;

public partial class TextControl : WinControl
{
    public void set_text_resource(uint ids)
    {
        handle_message(TEXT_SET_IDS, ids, 0);
    }

    public void get_half_size(ref Vector half)
    {
        half.X = width * 0.5f;
        half.Y = height * 0.5f;
        half.Z = 0.0f;
    }

    public float width;
    public float height;
    public TextBlock? block;
    public int lineCount;
    public int toolTipIds;
    public RGBA color = new();
    public float cutLeft;
    public float cutRight;
    public bool highlight;
    public int justification;
    public bool clickable;
    public bool customColor;
    public RGBA customRGBA = new();
    public bool typing;
    public int typedChars;
    public float typeTime;
    public float typeInterval;
    public WString fullText = new();
    public bool topLeft;
    public bool blinking;
    public bool blinkState;
    public float blinkTime;
    public bool mouseBlink;
    public RGBA blinkColor1 = new();
    public RGBA blinkColor2 = new();
    public bool typingSound;
    public ScreenPoint cachedPos;
    public bool cachedValid;
    public bool keepPlace;
    public int cachedWidth;
    public bool captured;
}

public static partial class Globals
{
    public static int textTypingCount = 0;
}

public static partial class TextControl_h
{
    public const int TEXT_SET_TEXT = 0x1D;
    public const int TEXT_SET_IDS = 0x1E;
    public const int TEXT_GET_LENGTH = 0x20;
    public const int TEXT_GET_LINES = 0x21;
    public const int TEXT_SET_CUT = 0x23;
    public const int TEXT_SET_CLICKABLE = 0x24;
    public const int TEXT_MOUSE_OVER = 0x46;
    public const int TEXT_TYPE = 0x50;
    public const int EDIT_SET_ACTIVE = 0x43;
    public const int EDIT_SET_DIGITS = 0x44;
    public const int EDIT_CHANGED = 0x45;
}
