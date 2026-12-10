
namespace Liberty.Client;

public partial class StaticText : TextWin
{
}

public partial class UIStaticText : StaticText
{
    public float boxWidth = 0.0f;
    public float boxHeight = 0.0f;
}

public partial class UITextMsgButton : RichTextWin
{
    public bool enabled;
    public float boxWidth;
    public float boxHeight;
    public int message;
    public RenderDisplayList text = new();
    public TextRenderAttributes attributes = new();

    protected override void Destruct()
    {
        text.Delete();
        base.Destruct();
    }
}

public partial class UITextEdit : RichTextEditWin
{
}

public partial class UIListBox : ListBox
{
    public float boxWidth = 0.0f;
    public float boxHeight = 0.0f;
}

public partial class UIWinObject : WinObject
{
    public float boxWidth;
    public float boxHeight;
    public float distance;
}

public partial class UIWinDeform : Win3D
{
    public void release_character()
    {
        if (character.is_valid())
        {
            character.destroy();
        }
    }

    public void place_character()
    {
        Transform t = Transform.Identity;
        t.Orientation.SetOrientation(0.0f, 0.0f, 180.0f);
        character.set_floor_height(floorHeight);
        t.Translation = new Vector(0.0f, 0.0f, distance);
        character.set_position(t.Translation);
        character.set_orientation(t.Orientation);
    }

    public EngineCharacter character = new();
    public EngineCamera camera = new();
    public float boxWidth;
    public float boxHeight;
    public float distance;
    public float floorHeight;
}

public partial class UIRichTextWin : RichTextWin
{
}

public partial class UIShipViewControl : ShipViewControl
{
    public Vector half = new(0.0f, 0.0f, 0.0f);
}
