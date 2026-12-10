
namespace Liberty.Client;

public partial class NN_MissionVendor : WinControl, Event.Handler
{
    public void clear_video()
    {
        videoName = "";
        video.reset();
    }

    public void release_video()
    {
        video.release();
        clear_video();
    }

    public new Vector position;
    public global::System.Action<object?, int>? callback;
    public object? user;
    public bool closing;
    public int materials;
    public string videoName = "";
    public SwappedMaterial video = new();
    public int firstRow;
    public int unknown374;
    public int selected;
    public FmtStr text = new();
    public MissionVendorProperties[]? missions;
    public int missionCount;
    public StdVector<string?> icons = new();
    public WireButtonControl? acceptButton;
    public ButtonControl? closeButton;
    public TextControl? title;
    public StaticControl?[] rowIcons = new StaticControl?[5];
    public WireButtonControl?[] rowIconFrames = new WireButtonControl?[5];
    public WireButtonControl?[] rowBoxes = new WireButtonControl?[5];
    public TextControl?[] rowDests = new TextControl?[5];
    public TextControl?[] rowTitles = new TextControl?[5];
    public TextControl?[] rowRewards = new TextControl?[5];
    public UIScroll? scroll;
    public TextControl? missionDest;
    public TextControl? missionTitle;
    public TextControl? missionReward;
    public RichTextWin? missionText;
    public uint unknown43C;
    public TextControl? reject;
    public uint unknown444;
    public int hoverRow;
    public int selectedRow;
    public StaticControl? icon;
    public StaticControl? background;
    public bool noMissions;
}

public static partial class Globals
{
    public static uint missionVendorWhyEmpty = 0;
}
