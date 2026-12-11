
using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Files.Text;

namespace Liberty.Client;
using static Liberty.Client.NN_CommodityByBase_cpp;

public partial struct CommodityBase
{
    public uint id;
    public int price;
    public bool stocked;
}

public partial class NN_CommodityByBase : WinControl, Event.Handler
{
    public partial class Row
    {
        public WinControl? price;
        public WinControl? buySell;
        public WinControl? @base;
        public WinControl? system;
    }

    public const int ROW_COUNT = 13;
    public uint arch;
    public WinControl? closeButton;
    public WinControl?[] columns = new WinControl?[4];
    public UIScroll? scrollBar;
    public int order;
    public int first;
    public NN_CommodityByBase.Row[] rows = Arrays.New<NN_CommodityByBase.Row>(13);
}

public partial class NN_CommodityByBase
{
    public partial class setup_Column
    {
        public string? name;
        public float x;
        public float width;
        public uint ids;
    }

    private static setup_Column[] setup_COLUMNS = new setup_Column[]
    {
        new() { name = "CommodityByBasePriceTitle", x = -0.39f, width = 0.1f, ids = IDS_PRICE_TITLE },
        new() { name = "CommodityByBaseBaseTitle", x = -0.099f, width = 0.26f, ids = IDS_BASE_TITLE },
        new() { name = "CommodityByBaseSystemTitle", x = 0.176f, width = 0.2f, ids = IDS_SYSTEM_TITLE },
        new() { name = "CommodityByBaseBuySellTitle", x = -0.272f, width = 0.1f, ids = IDS_STOCK_TITLE }
    };

    public override bool setup(Win3D? owner, object? param)
    {
        arch = (uint)param!;
        first = 0;
        order = 0;
        set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        size.set(@object);

        TextControl? title = create_text("CommodityByBaseTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null,
            0.837f, 0.06f, 0, TextBox.ALIGN_CENTER, 0, true);
        string text = "";
        LoadResourceString(IDS_BASES_TITLE, ref text, neuroNetBufferSize);
        if (arch != 0)
        {
            Archetype.Equipment? equipment = Archetype.GetEquipment(arch);
            if (equipment != null)
            {
                text += " - ";
                string buffer = "";
                LoadResourceString(equipment.idsName, ref buffer, neuroNetBufferSize);
                text += buffer;
            }
        }
        text = text.ToUpperInvariant();
        title!.replace_text(text);

        closeButton = create_button_control("CommodityByBaseCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
            null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
            false, false, (int)IDS_CLOSE, 0, 0);

        for (int i = 0; i < 4; i++)
        {
            setup_Column column = setup_COLUMNS[i];
            columns[i] = create_text(column.name, "SubHeader", new Vector(column.x, 0.19f, 0.0f), null, column.width, 0.03f,
                (int)column.ids, TextBox.ALIGN_NEAR, 0, true);
            columns[i]!.set_clickable(true);
        }

        for (int i = 0; i < ROW_COUNT; i++)
        {
            string name;
            float y = 0.153f - i * 0.03f;
            name = $"CommodityByBasePrice{i}";
            rows[i].price = create_text(name, "ItemName", new Vector(-0.39f, y, 0.0f), null, 0.1f, 0.03f, 0,
                TextBox.ALIGN_NEAR, 0, true);
            rows[i].price!.set_clickable(true);
            name = $"CommodityByBuySellPrice{i}";
            rows[i].buySell = create_text(name, "ItemName", new Vector(-0.272f, y, 0.0f), null, 0.1f, 0.03f, 0,
                TextBox.ALIGN_NEAR, 0, true);
            rows[i].buySell!.set_clickable(true);
            name = $"CommodityByBaseBase{i}";
            rows[i].@base = create_text(name, "ItemName", new Vector(-0.099f, y, 0.0f), null, 0.26f, 0.03f, 0,
                TextBox.ALIGN_NEAR, 0, true);
            rows[i].@base!.set_clickable(true);
            name = $"CommodityByBaseSystem{i}";
            rows[i].system = create_text(name, "ItemName", new Vector(0.176f, y, 0.0f), null, 0.2f, 0.03f, 0,
                TextBox.ALIGN_NEAR, 0, true);
            rows[i].system!.set_clickable(true);
        }
        scrollBar = create_scroll("CommodityByBaseScroll", new Vector(0.391f, 0.232f, -1.288f), 0.019f, 0.406f, 0, 5, 3,
            false);

        ListBases(arch);
        sort_by(ORDER_PRICE);
        ((Event.Handler)this).add(USER_CANCEL);
        set_offset(new Vector(0.0f, 0.076f, -1.288f));
        move_to(transform.Translation);
        return base.setup(parent, 0);
    }

    public override void update()
    {
        if (IsBlocked())
        {
            Win3D_Destroy(this);
            return;
        }
        update_Own();

        Vector mouse = default;
        PixelDirection(ref mouse);

        for (int i = 0; i < 4; i++)
        {
            WinControl? title = columns[i];
            if (title == null || !title.visible)
                continue;
            RGBA color = colorLightBlue;
            if (order == i + 1)
                color = colorYellow;
            else if (title.hit_test(mouse))
                color = BlinkColor();
            SetColor(title, color);
        }

        foreach (Row row in rows)
        {
            if (row.@base == null || !row.@base.visible)
                continue;
            RGBA color = colorLightBlue;
            if (row.@base.hit_test(mouse) || row.buySell!.hit_test(mouse) || row.price!.hit_test(mouse) ||
                row.system!.hit_test(mouse))
                color = BlinkColor();
            SetColor(row.@base, color);
            SetColor(row.buySell, color);
            SetColor(row.price, color);
            SetColor(row.system, color);
        }
    }

    public override bool handle_message(uint message, WinControl? sender, int value)
    {
        switch (message)
        {
            case SCROLL_CHANGED:
                if (sender == scrollBar)
                {
                    first = value;
                    fill_rows();
                    return true;
                }
                return handle_click(sender);

            case WIN_CLICKED:
                return handle_click(sender);
        }
        return false;
    }

    private bool handle_click(WinControl? sender)
    {
        if (sender == closeButton)
        {
            Win3D_Destroy(this);
            KeyMap_SendEvent(USER_INVENTORY, false);
            return true;
        }
        for (int i = 0; i < 4; i++)
        {
            if (sender == columns[i])
            {
                sort_by(i + 1);
                return false;
            }
        }
        for (int i = 0; i < ROW_COUNT; i++)
        {
            Row row = rows[i];
            if (sender == row.@base || sender == row.price ||
                sender == row.system ||
                sender == row.buySell)
            {
                uint id = Bases().bases[first + i].id;
                Win3D_Destroy(this);
                NavMap_SetPendingSystem((int)id, false);
                return true;
            }
        }
        return false;
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable() || @event != USER_CANCEL)
            return false;
        Win3D_Destroy(this);
        return true;
    }

    public void fill_rows()
    {
        List<CommodityBase> bases = Bases().bases;
        int count = bases.Count;
        for (int i = 0; i < ROW_COUNT; i++)
        {
            Row row = rows[i];
            int index = first + i;
            if (index >= count)
            {
                row.@base!.hide();
                row.price!.hide();
                row.system!.hide();
                row.buySell!.hide();
                continue;
            }

            row.@base!.show();
            row.price!.show();
            row.system!.show();
            row.buySell!.show();
            CommodityBase @base = bases[index];
            string text = "";
            row.price.replace_text(FormatNumber(ref text, @base.price, -1));
            row.buySell.replace_text_ids(@base.stocked ? IDS_STOCKED : IDS_NOT_STOCKED);
            row.@base.replace_text(BaseName(@base.id));
            row.system.replace_text(SystemName(@base.id));
        }

        int rest = count - ROW_COUNT;
        if (rest <= 0)
        {
            scrollBar!.active = false;
            scrollBar.visible = false;
        }
        else
        {
            scrollBar!.active = true;
            scrollBar.visible = true;
            scrollBar.set_scroll_range(0, rest + 2);
        }
    }

    public void sort_by(int value)
    {
        if (order != value)
        {
            order = value;
            SortBases(value);
        }
        fill_rows();
    }

    protected override void Destruct()
    {
        Event.Handler.Destruct(this);
        base.Destruct();
    }
}

public static partial class Globals
{
    public static void NN_CommodityByBase_AppendBases(RenderDisplayList list, uint arch)
    {
        ListBases(arch);
        SortBases(ORDER_PRICE);

        List<CommodityBase> bases = Bases().bases;
        string buffer = "";
        for (int i = 0; i < bases.Count; i++)
        {
            CommodityBase @base = bases[i];
            string text;
            text = "\n";
            text += FormatNumber(ref buffer, @base.price, -1);
            text += " ";
            text += BaseName(@base.id);
            text += ", ";
            text += SystemName(@base.id);
            if (@base.stocked)
            {
                LoadResourceString(IDS_LINE_STOCKED, ref buffer, neuroNetBufferSize);
                text += buffer;
            }
            if (i == 0)
            {
                LoadResourceString(IDS_LINE_BEST, ref buffer, neuroNetBufferSize);
                text += buffer;
            }
            RichText_Read(text, (uint)text.Length, list, false);
        }
    }
}

internal static partial class NN_CommodityByBase_cpp
{
    public const int ORDER_PRICE = 1;
    public const int ORDER_BASE = 2;
    public const int ORDER_SYSTEM = 3;
    public const int ORDER_STOCK = 4;
    internal const uint IDS_BASES_TITLE = 0x3D5;
    internal const uint IDS_PRICE_TITLE = 0x3D6;
    internal const uint IDS_BASE_TITLE = 0x3CC;
    internal const uint IDS_SYSTEM_TITLE = 0x3CD;
    internal const uint IDS_STOCK_TITLE = 0x3D8;
    internal const uint IDS_STOCKED = 0x3D9;
    internal const uint IDS_NOT_STOCKED = 0x3DA;
    internal const uint IDS_LINE_STOCKED = 0x3E5;
    internal const uint IDS_LINE_BEST = 0x3DD;

    public partial class CommodityBases
    {
        public List<CommodityBase> bases = [];
        public Dictionary<uint, string> baseNames = [];
        public Dictionary<uint, string> systemNames = [];
    }

    internal static CommodityBases? Bases_bases;

    internal static CommodityBases Bases()
    {
        Bases_bases ??= new CommodityBases();
        return Bases_bases;
    }

    internal static string? FindName(Dictionary<uint, string> names, uint id)
    {
        return names.GetValueOrDefault(id, "???");
    }

    internal static string? BaseName(uint id)
    {
        return FindName(Bases().baseNames, id);
    }

    internal static string? SystemName(uint id)
    {
        return FindName(Bases().systemNames, id);
    }

    internal static void ListBases(uint arch)
    {
        CommodityBases list = Bases();
        list.bases.Clear();
        list.baseNames.Clear();
        list.systemNames.Clear();

        for (Universe.IBase? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            uint id = @base.get_space_object();
            Universe.ISystem? system = Universe.get_system(@base.get_system());
            if (system == null || id == 0)
                continue;
            if (!NavMap_IsListedName(@base.get_name()))
                continue;

            VisitFlags state = VisitFlags.NONE;
            Player_GetVisitedState(id, ref state);
            state |= @base.get_visit();
            if ((state & VisitFlags.COMMODITIES) == 0)
                continue;

            if (!list.systemNames.ContainsKey(id))
            {
                string text = "";
                LoadResourceString(system.get_name(), ref text, neuroNetBufferSize);
                list.systemNames.Add(id, text);
            }
            if (!list.baseNames.ContainsKey(id))
            {
                string text = "";
                LoadResourceString(@base.get_name(), ref text, neuroNetBufferSize);
                list.baseNames.Add(id, text);
            }

            BaseData? data = BaseDataList_get()!.get_base_data(@base.get_id());
            if (data == null)
                continue;

            CommodityBase entry = default;
            entry.id = id;
            entry.price = 0;
            entry.stocked = true;
            if (data.get_market().TryGetValue(Arch2Good(arch), out MarketGoodInfo? info))
            {
                entry.price = FloatToInt(info.price);
                if (info.stock == 0)
                    entry.stocked = false;
            }
            else
            {
                GoodInfo? good = GoodList.find_by_archetype(arch);
                if (good != null)
                {
                    entry.price = FloatToInt(good.price);
                    entry.stocked = false;
                }
            }
            list.bases.Add(entry);
        }
    }

    internal static int ComparePrice(in CommodityBase a, in CommodityBase b)
    {
        if (a.price > b.price)
            return -1;
        if (a.price < b.price)
            return 1;
        return 0;
    }

    internal static void SortBases(int order)
    {
        Comparison<CommodityBase> compare;
        switch (order)
        {
            case ORDER_PRICE:
                compare = (CommodityBase a, CommodityBase b) =>
                {
                    int c = ComparePrice(a, b);
                    return c != 0 ? c : AsciiLowerCaseComparer.Instance.Compare(BaseName(a.id), BaseName(b.id));
                };
                break;

            case ORDER_BASE:
                compare = (CommodityBase a, CommodityBase b) =>
                {
                    return AsciiLowerCaseComparer.Instance.Compare(BaseName(a.id), BaseName(b.id));
                };
                break;

            case ORDER_SYSTEM:
                compare = (CommodityBase a, CommodityBase b) =>
                {
                    int c = AsciiLowerCaseComparer.Instance.Compare(SystemName(a.id), SystemName(b.id));
                    if (c == 0)
                        c = ComparePrice(a, b);
                    return c != 0 ? c : AsciiLowerCaseComparer.Instance.Compare(BaseName(a.id), BaseName(b.id));
                };
                break;

            case ORDER_STOCK:
            default:
                compare = (CommodityBase a, CommodityBase b) =>
                {
                    if (a.stocked != b.stocked)
                        return a.stocked ? -1 : 1;
                    return ComparePrice(a, b);
                };
                break;
        }

        CommodityBases list = Bases();
        list.bases = [.. list.bases.Order(Comparer<CommodityBase>.Create(compare))];
    }

    internal static bool IsBlocked()
    {
        if (!Player_InBase())
        {
            if (Space_GetPlayer() == null)
                return true;
        }
        else if (NavBar_IsVendorOpen() || NavBar_IsAnimating())
            return true;

        return Win3D_Find("NeuroNetMissionMessage") != null || Win3D_Find("NN_Trade") != null ||
            Win3D_Find("NN_Scanner") != null || NeuroNet_IsWindowOpen() || neuroNetDialogOpen ||
            Timing_IsSuspended() || Letterbox_IsOn() || !Mouse_IsEnabled();
    }

    internal static void SetColor(WinControl? control, in RGBA color)
    {
        control!.set_custom_color(color, true);
    }
}
