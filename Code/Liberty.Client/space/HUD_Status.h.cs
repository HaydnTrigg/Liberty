
using System.Collections.Generic;
namespace Liberty.Client;

public partial class WeaponEntry
{
    public WeaponEntry(ushort subObj, int ammo, uint idsName, bool active, string? hardpoint, int group)
    {
        this.subObj = subObj;
        this.ammo = ammo;
        this.idsName = idsName;
        this.active = active;
        this.hardpoint = hardpoint ?? "";
        this.group = group;
    }

    public ushort subObj;
    public int ammo;
    public uint idsName;
    public bool active;
    public string hardpoint = "";
    public int group;
}

public partial class HardpointGroup
{
    public HardpointGroup(string? hardpoint, int group)
    {
        this.hardpoint = hardpoint!;
        this.group = group;
    }

    public string hardpoint = "";
    public int group;
}

public partial class HUD_Status : HUD_Target_Base, ButtonScaler, HUDItem
{
    public bool groupsPending;
    public int fireAllGroup;
    public WinControl?[] nameTexts = new WinControl?[10];
    public WinControl?[] numberTexts = new WinControl?[10];
    public WinControl?[] ammoTexts = new WinControl?[10];
    public WinControl? closeButton;
    public float refreshTimer;
    public List<WeaponEntry> weapons = [];
    public WinControl? minimizedFrame;
    public bool weaponListShown;
    public bool weaponListState;
    public WinControl? repairButton;
    public WinControl? repairCount;
    public WinControl? batteryButton;
    public WinControl? batteryCount;
    public bool turretView;
    public bool rearView;
    public WinControl? modeText;
    public WinControl? cancelText;
    public WinControl? weaponScroll;
    public uint firstWeapon;
    public bool firstUpdate;
    public bool modeTextShown;
    public WString cancelName = new();
    public WinControl? lootButton;
    public List<HardpointGroup> groups = [];

    public ButtonScaler_State ButtonScaler_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_Status? hudStatus;
    public static uint nanobotsID = CreateID("ge_s_repair_01");
    public static uint batteriesID = CreateID("ge_s_battery_01");
}
