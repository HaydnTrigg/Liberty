global using static Liberty.Client.HUD_Target_h;

namespace Liberty.Client;

public partial class HUD_Target : HUD_Target_Base, ButtonScaler
{
    public ushort part_id(StdMap<ushort, int> list, int index)
    {
        list_parts(list);
        int i = 0;
        for (var it = list.begin(); it != list.end(); ++it, ++i)
        {
            if (index == i)
            {
                return it.Value.first;
            }
        }
        return SUBOBJ_ID_NONE;
    }

    public TextControl? nameText;
    public TextControl? subTargetText;
    public ButtonControl? scanButton;
    public ButtonControl? tractorButton;
    public WinControl? tradeButton;
    public WinControl? previousButton;
    public WinControl? nextButton;
    public ButtonControl? commButton;
    public ButtonControl? requestGroupButton;
    public WinControl? closeButton;
    public RenderDisplayList title = new();
    public SubObjectFlash flash = new();
    public float detailsTimer;
    public bool hadObject;
    public StdMap<ushort, int> parts = new();
    public int partIndex;
    public int partCount;
    public StdVector<string> hardpoints = new();
    public int scanPoints;
    public int scanNext;
    public bool scannerOpen;
    public Vector scanFrom;
    public Vector scanTo;
    public float scanTime;
    public bool scanRestart;
    public Vector[] scanTrail = new Vector[10];
    public int scanCount;
    public StaticControl? minimizedFrame;
    public ButtonControl? contactListButton;
    public ButtonControl? targetButton;
    public ButtonControl? nextEnemyButton;
    public ButtonControl? formationList;
    public int mode;
    public int shownMode;
    public bool formationShown;
    public WinControl? rankText;
    public float rankShown;
    public float rank;
    public bool hostile;
    public IFont? smallFont;
    public IFont? playerNameFont;
    public bool firstUpdate;

    public ButtonScaler_State ButtonScaler_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_Target? hudTarget;
    public static bool tradeRequestSent = false;
}

public static partial class HUD_Target_h
{
    public const int TARGET_MODE_CONTACT_LIST = 0;
    public const int TARGET_MODE_TARGET = 1;
    public const int TARGET_MODE_FORMATION = 2;
    public const int TARGET_MODE_BUSY = 3;
}
