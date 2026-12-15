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
        public required WindowControl Price;
        public required WindowControl Stock;
        public required WindowControl Base;
        public required WindowControl System;
    }

    public const int RowCount = 13;
    public ArchetypeId ArchetypeId;
    public CommoditySortOrder SortOrder;
    public int FirstShownBase;

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The commodity window has no controls."); set; }

    public class SetupColumn
    {
        public required string Name;
        public float X;
        public float Width;
        public StringId Ids;
    }

    private static SetupColumn[] s_setupColumns = new SetupColumn[]
    {
        new() { Name = "CommodityByBasePriceTitle", X = -0.39f, Width = 0.1f, Ids = IdsPriceTitle },
        new() { Name = "CommodityByBaseBaseTitle", X = -0.099f, Width = 0.26f, Ids = IdsBaseTitle },
        new() { Name = "CommodityByBaseSystemTitle", X = 0.176f, Width = 0.2f, Ids = IdsSystemTitle },
        new() { Name = "CommodityByBaseBuySellTitle", X = -0.272f, Width = 0.1f, Ids = IdsStockTitle }
    };

    public override bool Setup(Window3D? owner, IWindowSetup? setup)
    {
        ArchetypeId = RequireSetup<CommoditySetup>(setup).ArchetypeId;
        FirstShownBase = 0;
        SortOrder = CommoditySortOrder.None;
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);

        TextControl title = CreateText("CommodityByBaseTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null,
            0.837f, 0.06f, StringId.None, TextAlignment.Center, StringId.None, true);
        string text = "";
        ResourceStrings.Load(IdsBasesTitle, ref text, NeuroNet.BufferSize);
        if (ArchetypeId != ArchetypeId.None)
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
        title.ReplaceText(text);

        Controls = new ControlSet(this);

        ListBases(ArchetypeId);
        SortBy(CommoditySortOrder.Price);
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        SetOffset(new Vector(0.0f, 0.076f, -1.288f));
        MoveTo(Transform.Translation);
        return base.Setup(Parent, null);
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

        for (int columnIndex = 0; columnIndex < ColumnCount; columnIndex++)
        {
            WindowControl title = Controls.ColumnTitles[columnIndex];
            if (!title.Visible)
                continue;
            Rgba color = InterfaceColors.LightBlue;
            if (SortOrder == (CommoditySortOrder)(columnIndex + 1))
                color = InterfaceColors.Yellow;
            else if (title.HitTest(mouseDirection))
                color = InterfaceColors.Blink();
            SetColor(title, color);
        }

        foreach (Row row in Controls.Rows)
        {
            if (!row.Base.Visible)
                continue;
            Rgba color = InterfaceColors.LightBlue;
            if (row.Base.HitTest(mouseDirection) || row.Stock.HitTest(mouseDirection) || row.Price.HitTest(mouseDirection) ||
                row.System.HitTest(mouseDirection))
                color = InterfaceColors.Blink();
            SetColor(row.Base, color);
            SetColor(row.Stock, color);
            SetColor(row.Price, color);
            SetColor(row.System, color);
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == Controls.ScrollBar)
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
        if (sender == Controls.CloseButton)
        {
            WindowManager.Destroy(this);
            KeyMap.SendEvent(UserCommand.Inventory, false);
            return true;
        }
        for (int columnIndex = 0; columnIndex < ColumnCount; columnIndex++)
        {
            if (sender == Controls.ColumnTitles[columnIndex])
            {
                SortBy((CommoditySortOrder)(columnIndex + 1));
                return false;
            }
        }
        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            Row row = Controls.Rows[rowIndex];
            if (sender == row.Base || sender == row.Price ||
                sender == row.System ||
                sender == row.Stock)
            {
                ObjectId spaceObjectId = Bases().Bases[FirstShownBase + rowIndex].SpaceObjectId;
                WindowManager.Destroy(this);
                NeuroNetNavMap.SetPendingSystem(spaceObjectId);
                return true;
            }
        }
        return false;
    }

    public virtual bool Handle(UserCommand @event)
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
            Row row = Controls.Rows[rowIndex];
            int baseIndex = FirstShownBase + rowIndex;
            if (baseIndex >= baseCount)
            {
                row.Base.Hide();
                row.Price.Hide();
                row.System.Hide();
                row.Stock.Hide();
                continue;
            }

            row.Base.Show();
            row.Price.Show();
            row.System.Show();
            row.Stock.Show();
            CommodityBase @base = bases[baseIndex];
            string text = "";
            row.Price.ReplaceText(NeuroNetInventory.FormatNumber(ref text, @base.Price, NeuroNetInventory.IdsCurrencySymbol));
            row.Stock.ReplaceTextIds(@base.Stocked ? IdsStocked : IdsNotStocked);
            row.Base.ReplaceText(BaseName(@base.SpaceObjectId));
            row.System.ReplaceText(SystemName(@base.SpaceObjectId));
        }

        int hiddenBaseCount = baseCount - RowCount;
        if (hiddenBaseCount <= 0)
        {
            Controls.ScrollBar.Active = false;
            Controls.ScrollBar.Visible = false;
        }
        else
        {
            Controls.ScrollBar.Active = true;
            Controls.ScrollBar.Visible = true;
            Controls.ScrollBar.SetScrollRange(0, hiddenBaseCount + 2);
        }
    }

    public void SortBy(CommoditySortOrder order)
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

    public static void AppendBases(RenderDisplayList list, ArchetypeId archetypeId)
    {
        ListBases(archetypeId);
        SortBases(CommoditySortOrder.Price);

        List<CommodityBase> bases = Bases().Bases;
        string buffer = "";
        for (int baseIndex = 0; baseIndex < bases.Count; baseIndex++)
        {
            CommodityBase @base = bases[baseIndex];
            string text;
            text = "\n";
            text += NeuroNetInventory.FormatNumber(ref buffer, @base.Price, NeuroNetInventory.IdsCurrencySymbol);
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
    internal const StringId IdsBasesTitle = (StringId)0x3D5;
    internal const StringId IdsPriceTitle = (StringId)0x3D6;
    internal const StringId IdsBaseTitle = (StringId)0x3CC;
    internal const StringId IdsSystemTitle = (StringId)0x3CD;
    internal const StringId IdsStockTitle = (StringId)0x3D8;
    internal const StringId IdsStocked = (StringId)0x3D9;
    internal const StringId IdsNotStocked = (StringId)0x3DA;
    internal const StringId IdsLineStocked = (StringId)0x3E5;
    internal const StringId IdsLineBest = (StringId)0x3DD;

    public class CommodityBases
    {
        public List<CommodityBase> Bases = [];
        public Dictionary<ObjectId, string> BaseNames = [];
        public Dictionary<ObjectId, string> SystemNames = [];
    }

    internal static CommodityBases Bases()
    {
        s_bases ??= new CommodityBases();
        return s_bases;
    }

    internal static string FindName(Dictionary<ObjectId, string> names, ObjectId id)
    {
        return names.GetValueOrDefault(id, "???");
    }

    internal static string BaseName(ObjectId id)
    {
        return FindName(Bases().BaseNames, id);
    }

    internal static string SystemName(ObjectId id)
    {
        return FindName(Bases().SystemNames, id);
    }

    internal static void ListBases(ArchetypeId archetypeId)
    {
        CommodityBases list = Bases();
        list.Bases.Clear();
        list.BaseNames.Clear();
        list.SystemNames.Clear();

        for (Universe.Base? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            ObjectId spaceObjectId = @base.GetSpaceObject();
            Universe.StarSystem? system = Universe.GetSystem(@base.GetSystem());
            if (system == null || spaceObjectId == ObjectId.None)
                continue;
            if (!NeuroNetNavMap.IsListedName(@base.GetName()))
                continue;

            VisitState visit = default;
            Player.GetVisitedState(spaceObjectId.Value, ref visit);
            visit |= @base.GetVisit();
            if (!visit.HasFlag(VisitState.Commodities))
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

            BaseData? baseData = BaseDataList.Required.GetBaseData(@base.GetId());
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

    internal static void SortBases(CommoditySortOrder order)
    {
        Comparison<CommodityBase> compare;
        switch (order)
        {
            case CommoditySortOrder.Price:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    int comparison = ComparePrice(left, right);
                    return comparison != 0 ? comparison : AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case CommoditySortOrder.Base:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    return AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case CommoditySortOrder.System:
                compare = (CommodityBase left, CommodityBase right) =>
                {
                    int comparison = AsciiLowerCaseComparer.Instance.Compare(SystemName(left.SpaceObjectId), SystemName(right.SpaceObjectId));
                    if (comparison == 0)
                        comparison = ComparePrice(left, right);
                    return comparison != 0 ? comparison : AsciiLowerCaseComparer.Instance.Compare(BaseName(left.SpaceObjectId), BaseName(right.SpaceObjectId));
                };
                break;

            case CommoditySortOrder.Stock:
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

    internal static void SetColor(WindowControl control, in Rgba color)
    {
        control.SetCustomColor(color, true);
    }

    internal const int ColumnCount = 4;

    private sealed class ControlSet
    {
        public readonly ButtonControl CloseButton;
        public readonly TextControl[] ColumnTitles = new TextControl[ColumnCount];
        public readonly Row[] Rows = new Row[RowCount];
        public readonly UIScroll ScrollBar;

        public ControlSet(NeuroNetCommodityByBase window)
        {
            CloseButton = window.CreateButtonControl("CommodityByBaseCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
                null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
                false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);

            for (int columnIndex = 0; columnIndex < ColumnCount; columnIndex++)
            {
                SetupColumn column = s_setupColumns[columnIndex];
                ColumnTitles[columnIndex] = window.CreateText(column.Name, "SubHeader", new Vector(column.X, 0.19f, 0.0f), null, column.Width, 0.03f,
                    column.Ids, TextAlignment.Near, StringId.None, true);
                ColumnTitles[columnIndex].SetClickable(true);
            }

            for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
            {
                string name;
                float rowTop = 0.153f - rowIndex * 0.03f;
                name = $"CommodityByBasePrice{rowIndex}";
                TextControl price = window.CreateText(name, "ItemName", new Vector(-0.39f, rowTop, 0.0f), null, 0.1f, 0.03f, StringId.None,
                    TextAlignment.Near, StringId.None, true);
                price.SetClickable(true);
                name = $"CommodityByBuySellPrice{rowIndex}";
                TextControl stock = window.CreateText(name, "ItemName", new Vector(-0.272f, rowTop, 0.0f), null, 0.1f, 0.03f, StringId.None,
                    TextAlignment.Near, StringId.None, true);
                stock.SetClickable(true);
                name = $"CommodityByBaseBase{rowIndex}";
                TextControl baseName = window.CreateText(name, "ItemName", new Vector(-0.099f, rowTop, 0.0f), null, 0.26f, 0.03f, StringId.None,
                    TextAlignment.Near, StringId.None, true);
                baseName.SetClickable(true);
                name = $"CommodityByBaseSystem{rowIndex}";
                TextControl systemName = window.CreateText(name, "ItemName", new Vector(0.176f, rowTop, 0.0f), null, 0.2f, 0.03f, StringId.None,
                    TextAlignment.Near, StringId.None, true);
                systemName.SetClickable(true);
                Rows[rowIndex] = new Row { Price = price, Stock = stock, Base = baseName, System = systemName };
            }
            ScrollBar = window.CreateScroll("CommodityByBaseScroll", new Vector(0.391f, 0.232f, -1.288f), 0.019f, 0.406f, 0, 5, 3,
                false);
        }
    }
}
