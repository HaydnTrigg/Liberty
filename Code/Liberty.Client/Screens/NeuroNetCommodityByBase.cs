using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Files.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetCommodityByBase : WindowControl, Event.IHandler
{
    public class Row
    {
        public WindowControl? Price;
        public WindowControl? Stock;
        public WindowControl? Base;
        public WindowControl? System;
    }

    public const int RowCount = 13;
    public uint ArchetypeId;
    public WindowControl? CloseButton;
    public WindowControl?[] ColumnTitles = new WindowControl?[4];
    public UIScroll? ScrollBar;
    public int SortOrder;
    public int FirstShownBase;
    public NeuroNetCommodityByBase.Row[] Rows = Arrays.New<NeuroNetCommodityByBase.Row>(13);

    public class SetupColumn
    {
        public string? Name;
        public float X;
        public float Width;
        public uint Ids;
    }

    private static SetupColumn[] s_setupColumns = new SetupColumn[]
    {
        new() { Name = "CommodityByBasePriceTitle", X = -0.39f, Width = 0.1f, Ids = IdsPriceTitle },
        new() { Name = "CommodityByBaseBaseTitle", X = -0.099f, Width = 0.26f, Ids = IdsBaseTitle },
        new() { Name = "CommodityByBaseSystemTitle", X = 0.176f, Width = 0.2f, Ids = IdsSystemTitle },
        new() { Name = "CommodityByBaseBuySellTitle", X = -0.272f, Width = 0.1f, Ids = IdsStockTitle }
    };

    public override bool Setup(Window3D? owner, object? argument)
    {
        ArchetypeId = (uint)argument!;
        FirstShownBase = 0;
        SortOrder = 0;
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);

        TextControl? title = CreateText("CommodityByBaseTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null,
            0.837f, 0.06f, 0, TextBox.AlignCenter, 0, true);
        string text = "";
        ResourceStrings.Load(IdsBasesTitle, ref text, NeuroNet.BufferSize);
        if (ArchetypeId != 0)
        {
            Archetype.Equipment? equipment = Archetype.GetEquipment(ArchetypeId);
            if (equipment != null)
            {
                text += " - ";
                string commodityName = "";
                ResourceStrings.Load(equipment.IdsName, ref commodityName, NeuroNet.BufferSize);
                text += commodityName;
            }
        }
        text = text.ToUpperInvariant();
        title!.ReplaceText(text);

        CloseButton = CreateButtonControl("CommodityByBaseCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
            null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
            false, false, (int)ResourceStrings.IdsClose, 0, 0);

        for (int columnIndex = 0; columnIndex < 4; columnIndex++)
        {
            SetupColumn column = s_setupColumns[columnIndex];
            ColumnTitles[columnIndex] = CreateText(column.Name, "SubHeader", new Vector(column.X, 0.19f, 0.0f), null, column.Width, 0.03f,
                (int)column.Ids, TextBox.AlignNear, 0, true);
            ColumnTitles[columnIndex]!.SetClickable(true);
        }

        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            string name;
            float rowTop = 0.153f - rowIndex * 0.03f;
            name = $"CommodityByBasePrice{rowIndex}";
            Rows[rowIndex].Price = CreateText(name, "ItemName", new Vector(-0.39f, rowTop, 0.0f), null, 0.1f, 0.03f, 0,
                TextBox.AlignNear, 0, true);
            Rows[rowIndex].Price!.SetClickable(true);
            name = $"CommodityByBuySellPrice{rowIndex}";
            Rows[rowIndex].Stock = CreateText(name, "ItemName", new Vector(-0.272f, rowTop, 0.0f), null, 0.1f, 0.03f, 0,
                TextBox.AlignNear, 0, true);
            Rows[rowIndex].Stock!.SetClickable(true);
            name = $"CommodityByBaseBase{rowIndex}";
            Rows[rowIndex].Base = CreateText(name, "ItemName", new Vector(-0.099f, rowTop, 0.0f), null, 0.26f, 0.03f, 0,
                TextBox.AlignNear, 0, true);
            Rows[rowIndex].Base!.SetClickable(true);
            name = $"CommodityByBaseSystem{rowIndex}";
            Rows[rowIndex].System = CreateText(name, "ItemName", new Vector(0.176f, rowTop, 0.0f), null, 0.2f, 0.03f, 0,
                TextBox.AlignNear, 0, true);
            Rows[rowIndex].System!.SetClickable(true);
        }
        ScrollBar = CreateScroll("CommodityByBaseScroll", new Vector(0.391f, 0.232f, -1.288f), 0.019f, 0.406f, 0, 5, 3,
            false);

        ListBases(ArchetypeId);
        SortBy(OrderPrice);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        SetOffset(new Vector(0.0f, 0.076f, -1.288f));
        MoveTo(Transform.Translation);
        return base.Setup(Parent, 0);
    }

    public override void Update()
    {
        if (IsBlocked())
        {
            WindowManager.Destroy(this);
            return;
        }
        UpdateOwn();

        Vector mouseDirection = default;
        MouseRay.PixelDirection(ref mouseDirection);

        for (int columnIndex = 0; columnIndex < 4; columnIndex++)
        {
            WindowControl? title = ColumnTitles[columnIndex];
            if (title == null || !title.Visible)
                continue;
            Rgba color = InterfaceColors.LightBlue;
            if (SortOrder == columnIndex + 1)
                color = InterfaceColors.Yellow;
            else if (title.HitTest(mouseDirection))
                color = InterfaceColors.Blink();
            SetColor(title, color);
        }

        foreach (Row row in Rows)
        {
            if (row.Base == null || !row.Base.Visible)
                continue;
            Rgba color = InterfaceColors.LightBlue;
            if (row.Base.HitTest(mouseDirection) || row.Stock!.HitTest(mouseDirection) || row.Price!.HitTest(mouseDirection) ||
                row.System!.HitTest(mouseDirection))
                color = InterfaceColors.Blink();
            SetColor(row.Base, color);
            SetColor(row.Stock, color);
            SetColor(row.Price, color);
            SetColor(row.System, color);
        }
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == ScrollBar)
                {
                    FirstShownBase = value;
                    FillRows();
                    return true;
                }
                return HandleClick(sender);

            case ControlNotification.Clicked:
                return HandleClick(sender);
        }
        return false;
    }

    private bool HandleClick(WindowControl? sender)
    {
        if (sender == CloseButton)
        {
            WindowManager.Destroy(this);
            KeyMap.SendEvent(UserCommand.Inventory, false);
            return true;
        }
        for (int columnIndex = 0; columnIndex < 4; columnIndex++)
        {
            if (sender == ColumnTitles[columnIndex])
            {
                SortBy(columnIndex + 1);
                return false;
            }
        }
        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            Row row = Rows[rowIndex];
            if (sender == row.Base || sender == row.Price ||
                sender == row.System ||
                sender == row.Stock)
            {
                uint spaceObjectId = Bases().Bases[FirstShownBase + rowIndex].SpaceObjectId;
                WindowManager.Destroy(this);
                NeuroNetNavMap.SetPendingSystem((int)spaceObjectId, false);
                return true;
            }
        }
        return false;
    }

    public virtual bool Handle(int @event)
    {
        if (NeuroNet.IsUnavailable() || @event != UserCommand.Cancel)
            return false;
        WindowManager.Destroy(this);
        return true;
    }

    public void FillRows()
    {
        List<CommodityBase> bases = Bases().Bases;
        int baseCount = bases.Count;
        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            Row row = Rows[rowIndex];
            int baseIndex = FirstShownBase + rowIndex;
            if (baseIndex >= baseCount)
            {
                row.Base!.Hide();
                row.Price!.Hide();
                row.System!.Hide();
                row.Stock!.Hide();
                continue;
            }

            row.Base!.Show();
            row.Price!.Show();
            row.System!.Show();
            row.Stock!.Show();
            CommodityBase @base = bases[baseIndex];
            string text = "";
            row.Price.ReplaceText(NeuroNetInventory.FormatNumber(ref text, @base.Price, -1));
            row.Stock.ReplaceTextIds(@base.Stocked ? IdsStocked : IdsNotStocked);
            row.Base.ReplaceText(BaseName(@base.SpaceObjectId));
            row.System.ReplaceText(SystemName(@base.SpaceObjectId));
        }

        int hiddenBaseCount = baseCount - RowCount;
        if (hiddenBaseCount <= 0)
        {
            ScrollBar!.Active = false;
            ScrollBar.Visible = false;
        }
        else
        {
            ScrollBar!.Active = true;
            ScrollBar.Visible = true;
            ScrollBar.SetScrollRange(0, hiddenBaseCount + 2);
        }
    }

    public void SortBy(int order)
    {
        if (SortOrder != order)
        {
            SortOrder = order;
            SortBases(order);
        }
        FillRows();
    }

    protected override void Destruct()
    {
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public static void AppendBases(RenderDisplayList list, uint archetypeId)
    {
        ListBases(archetypeId);
        SortBases(OrderPrice);

        List<CommodityBase> bases = Bases().Bases;
        string buffer = "";
        for (int baseIndex = 0; baseIndex < bases.Count; baseIndex++)
        {
            CommodityBase @base = bases[baseIndex];
            string text;
            text = "\n";
            text += NeuroNetInventory.FormatNumber(ref buffer, @base.Price, -1);
            text += " ";
            text += BaseName(@base.SpaceObjectId);
            text += ", ";
            text += SystemName(@base.SpaceObjectId);
            if (@base.Stocked)
            {
                ResourceStrings.Load(IdsLineStocked, ref buffer, NeuroNet.BufferSize);
                text += buffer;
            }
            if (baseIndex == 0)
            {
                ResourceStrings.Load(IdsLineBest, ref buffer, NeuroNet.BufferSize);
                text += buffer;
            }
            RichText.Read(text, (uint)text.Length, list, false);
        }
    }

    internal static CommodityBases? s_bases;
    public const int OrderPrice = 1;
    public const int OrderBase = 2;
    public const int OrderSystem = 3;
    public const int OrderStock = 4;
    internal const uint IdsBasesTitle = 0x3D5;
    internal const uint IdsPriceTitle = 0x3D6;
    internal const uint IdsBaseTitle = 0x3CC;
    internal const uint IdsSystemTitle = 0x3CD;
    internal const uint IdsStockTitle = 0x3D8;
    internal const uint IdsStocked = 0x3D9;
    internal const uint IdsNotStocked = 0x3DA;
    internal const uint IdsLineStocked = 0x3E5;
    internal const uint IdsLineBest = 0x3DD;

    public class CommodityBases
    {
        public List<CommodityBase> Bases = [];
        public Dictionary<uint, string> BaseNames = [];
        public Dictionary<uint, string> SystemNames = [];
    }

    internal static CommodityBases Bases()
    {
        s_bases ??= new CommodityBases();
        return s_bases;
    }

    internal static string? FindName(Dictionary<uint, string> names, uint id)
    {
        return names.GetValueOrDefault(id, "???");
    }

    internal static string? BaseName(uint id)
    {
        return FindName(Bases().BaseNames, id);
    }

    internal static string? SystemName(uint id)
    {
        return FindName(Bases().SystemNames, id);
    }

    internal static void ListBases(uint archetypeId)
    {
        CommodityBases list = Bases();
        list.Bases.Clear();
        list.BaseNames.Clear();
        list.SystemNames.Clear();

        for (Universe.Base? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            uint spaceObjectId = @base.GetSpaceObject();
            Universe.StarSystem? system = Universe.GetSystem(@base.GetSystem());
            if (system == null || spaceObjectId == 0)
                continue;
            if (!NeuroNetNavMap.IsListedName(@base.GetName()))
                continue;

            VisitFlags visitFlags = VisitFlags.None;
            Player.GetVisitedState(spaceObjectId, ref visitFlags);
            visitFlags |= @base.GetVisit();
            if ((visitFlags & VisitFlags.Commodities) == 0)
                continue;

            if (!list.SystemNames.ContainsKey(spaceObjectId))
            {
                string text = "";
                ResourceStrings.Load(system.GetName(), ref text, NeuroNet.BufferSize);
                list.SystemNames.Add(spaceObjectId, text);
            }
            if (!list.BaseNames.ContainsKey(spaceObjectId))
            {
                string text = "";
                ResourceStrings.Load(@base.GetName(), ref text, NeuroNet.BufferSize);
                list.BaseNames.Add(spaceObjectId, text);
            }

            BaseData? baseData = BaseDataList.Get()!.GetBaseData(@base.GetId());
            if (baseData == null)
                continue;

            CommodityBase entry = default;
            entry.SpaceObjectId = spaceObjectId;
            entry.Price = 0;
            entry.Stocked = true;
            if (baseData.GetMarket().TryGetValue(GoodList.GetGoodId(archetypeId), out MarketGoodInfo? marketGood))
            {
                entry.Price = FloatToInt(marketGood.Price);
                if (marketGood.Stock == 0)
                    entry.Stocked = false;
            }
            else
            {
                GoodInfo? good = GoodList.FindByArchetype(archetypeId);
                if (good != null)
                {
                    entry.Price = FloatToInt(good.Price);
                    entry.Stocked = false;
                }
            }
            list.Bases.Add(entry);
        }
    }

    internal static int ComparePrice(in CommodityBase left, in CommodityBase right)
    {
        if (left.Price > right.Price)
            return -1;
        if (left.Price < right.Price)
            return 1;
        return 0;
    }

    internal static void SortBases(int order)
    {
        Comparison<CommodityBase> compare;
        switch (order)
        {
            case OrderPrice:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    int comparison = ComparePrice(left, right);
                    return comparison != 0 ? comparison : AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case OrderBase:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    return AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case OrderSystem:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    int comparison = AsciiLowerCaseComparer.Instance.Compare(SystemName(left.SpaceObjectId), SystemName(right.SpaceObjectId));
                    if (comparison == 0)
                        comparison = ComparePrice(left, right);
                    return comparison != 0 ? comparison : AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case OrderStock:
            default:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    if (left.Stocked != right.Stocked)
                        return left.Stocked ? -1 : 1;
                    return ComparePrice(left, right);
                };
                break;
        }

        CommodityBases list = Bases();
        list.Bases = [.. list.Bases.Order(Comparer<CommodityBase>.Create(compare))];
    }

    internal static bool IsBlocked()
    {
        if (!Player.IsDocked())
        {
            if (Space.GetPlayer() == null)
                return true;
        }
        else if (NavBar.IsVendorOpen() || NavBar.IsAnimating())
            return true;

        return WindowManager.Find("NeuroNetMissionMessage") != null || WindowManager.Find("NN_Trade") != null ||
            WindowManager.Find("NN_Scanner") != null || NeuroNet.IsWindowOpen() || WindowManager.NeuroNetDialogOpen ||
            FrameTiming.IsSuspended() || Letterbox.IsOn() || !Mouse.IsEnabled();
    }

    internal static void SetColor(WindowControl? control, in Rgba color)
    {
        control!.SetCustomColor(color, true);
    }
}
