
namespace Liberty.Client;

public partial class PreferenceOption : IClone<PreferenceOption>
{
    public PreferenceOption()
    {
        ids = -1;
        toolTip = -1;
        percent = -1;
        detailFrom = -1;
        detailTo = -1;
        slider = false;
        greyInGame = false;
        single = false;
    }

    public int ids;
    public int toolTip;
    public int percent;
    public int detailFrom;
    public int detailTo;
    public bool slider;
    public bool greyInGame;
    public bool single;

    public PreferenceOption Clone()
    {
        PreferenceOption copy = new PreferenceOption();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PreferenceOption other)
    {
        ids = other.ids;
        toolTip = other.toolTip;
        percent = other.percent;
        detailFrom = other.detailFrom;
        detailTo = other.detailTo;
        slider = other.slider;
        greyInGame = other.greyInGame;
        single = other.single;
    }
}

public partial struct PreferenceResolution
{
    public uint width;
    public uint height;
    public int depth;
}

public partial class PreferenceKey : IClone<PreferenceKey>
{
    public KeyBinding first = new();
    public KeyBinding second = new();
    public int ids;
    public int info;
    public int id;
    public int kind;
    public bool changeable;

    public PreferenceKey Clone()
    {
        PreferenceKey copy = new PreferenceKey();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PreferenceKey other)
    {
        first.id = other.first.id;
        first.key = other.first.key;
        first.modifiers = other.first.modifiers;
        second.id = other.second.id;
        second.key = other.second.key;
        second.modifiers = other.second.modifiers;
        ids = other.ids;
        info = other.info;
        id = other.id;
        kind = other.kind;
        changeable = other.changeable;
    }
}

public partial class NN_Preferences : WinControl
{
    public new bool closed;
    public bool inGame;
    public bool apply;
    public uint chosenWidth;
    public bool chosenDeep;
    public StaticControl? box;
    public TextControl? screenTitle;
    public Win3D? closeButton;
    public ButtonControl? keymapButton;
    public ButtonControl? interfaceButton;
    public ButtonControl? videoButton;
    public ButtonControl? audioButton;
    public Win3D? creditsButton;
    public ButtonControl? mainMenuButton;
    public TextControl?[] tabs = new TextControl?[4];
    public TextControl? creditsText;
    public TextControl? mainMenuText;
    public TextControl?[] commandTexts = new TextControl?[13];
    public TextControl?[] keyTexts = new TextControl?[13];
    public TextControl?[] altKeyTexts = new TextControl?[13];
    public WireStaticControl?[] rowFrames = new WireStaticControl?[14];
    public WireButtonControl?[] keyButtons = new WireButtonControl?[13];
    public WireButtonControl?[] altKeyButtons = new WireButtonControl?[13];
    public UIScroll? keymapScroll;
    public Win3D? keymapColumn1;
    public Win3D? keymapColumn2;
    public WireButtonControl?[] groupButtons = new WireButtonControl?[3];
    public TextControl?[] groupTexts = new TextControl?[3];
    public Win3D? setKeyFrame;
    public TextControl? setKeyText1;
    public TextControl? setKeyText2;
    public TextControl? setKeyText3;
    public WireButtonControl? setKeyOverwriteButton;
    public WireButtonControl? setKeyCancelButton;
    public WinControl? setKeyOverwriteText;
    public WinControl? setKeyCancelText;
    public StdVector<PreferenceOption> interfaceOptions = new(() => new PreferenceOption());
    public StdVector<PreferenceOption> audioOptions = new(() => new PreferenceOption());
    public StdVector<PreferenceOption> videoOptions = new(() => new PreferenceOption());
    public WinControl?[] videoMode = new WinControl?[4];
    public TextControl?[] optTitleTexts = new TextControl?[14];
    public TextControl?[] optTexts = new TextControl?[14];
    public ButtonControl?[] optToggles = new ButtonControl?[14];
    public TextControl?[] optToggleTexts = new TextControl?[14];
    public UIScroll?[] optScrolls = new UIScroll?[14];
    public TextControl?[] optScrollTextsLeft = new TextControl?[14];
    public TextControl?[] optScrollTextsRight = new TextControl?[14];
    public TextControl?[] optSmallTexts = new TextControl?[14];
    public WireButtonControl?[] optSmallButtons = new WireButtonControl?[14];
    public TextControl?[] optSmallButtonTexts = new TextControl?[14];
    public Win3D? optStaticBar;
    public WireButtonControl? cancelButton;
    public TextControl? cancelText;
    public WireButtonControl? defaultsButton;
    public TextControl? defaultsText;
    public StdVector<float> rowValues = new();
    public UIScroll? optionsScroll;
    public int firstOption;
    public BaseRichTextWin? creditsMessage;
    public int page;
    public int button;
    public StdVector<PreferenceKey>[] keyGroups = Arrays.New(3, () => new StdVector<PreferenceKey>(() => new PreferenceKey()));
    public int[] groupNames = new int[3];
    public int group;
    public double slide;
    public bool pageChanged;
    public bool settingUp;
    public bool questionShown;
    public bool mouseShown;
    public bool awaitingKey;
    public bool confirmingDisplay;
    public PreferenceKey awaitedKey = new();
    public bool awaitingAltKey;
    public bool foundAltKey;
    public bool keyFound;
    public int foundRow;
    public int foundGroup;
    public int foundCommand;
    public double turn;
    public double turnSpeed;
    public bool pageChosen;
    public bool turnedOver;
    public bool slidingOut;
    public double creditsScroll;
    public double creditsSpeed;
    public uint displayWidth;
    public bool displayDeep;
    public double confirmTime;
    public bool spreadingDetail;
    public PreferenceResolution[] resolutions = new PreferenceResolution[10];
    public bool[] available = new bool[10];
    public int offered;
    public int[] offeredIndex = new int[10];
    public bool deepModes;
}
