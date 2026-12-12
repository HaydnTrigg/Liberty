using System.Collections.Generic;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class TradeEquipmentList
{
    protected virtual void Destruct()
    {
        Items.Delete();
        foreach (TradeEquipmentListLine line in Lines)
            line.Delete();
    }

    public void Delete() => Destruct();

    public int AddMoney(int amount)
    {
        return SetMoney(Money.Count + amount);
    }

    public void AddItem(EquipmentItem item)
    {
        EquipmentItem copy = item.Clone();
        copy.Selected = false;
        Items.AddEquipmentItem(copy, GoodList.IsCombinable(copy.ArchetypeId));
        CargoSpaceOccupied = Items.GetCargoSpaceOccupied();
        UpdateRange();
        Refresh();
    }

    public EquipmentItem? RemoveItem(ushort id, int count)
    {
        EquipmentItem? found = Items.FindEquipmentItem(id);
        Items.RemoveEquipmentItem(id, count);
        CargoSpaceOccupied = Items.GetCargoSpaceOccupied();
        EquipmentItem? remaining = Items.FindEquipmentItem(id);
        if (remaining == null && InfocardItem == found)
            InfocardItem = null;
        UpdateRange();
        Refresh();
        return remaining != null ? found : null;
    }

    public void Hide()
    {
        foreach (TradeEquipmentListLine line in Lines)
            line.Hide();
        ScrollBar!.Hide();
    }

    public void Show()
    {
        foreach (TradeEquipmentListLine line in Lines)
            line.Show();
        ScrollBar!.Show();
    }

    public EquipmentItem? GetInfocardItem()
    {
        return InfocardItem;
    }

    public void Deselect()
    {
        if (InfocardItem != null)
        {
            InfocardItem.Selected = false;
            InfocardItem = null;
        }
    }

    public ScrollControl? ScrollBar;
    public List<TradeEquipmentListLine> Lines = [];
    public EquipmentItemList Items = new();
    public int FirstShownItem;
    public const int LineCount = 5;
    public EquipmentItem Money = new();
    public EquipmentItem? InfocardItem;
    public bool HasInfocardButtons;
    public bool IconsOnly;
    public bool HighlightFrames;
    public double CargoSpaceOccupied;

    public TradeEquipmentList(WindowControl? parent, string? hardpoint, string? backHardpoint, string? previousHardpoint, string? nextHardpoint, string? thumbFirstHardpoint, string? thumbLastHardpoint, bool hasInfocardButtons, bool highlightFrames)
    {
        ScrollBar = null;
        FirstShownItem = 0;
        InfocardItem = null;
        this.HasInfocardButtons = hasInfocardButtons;
        IconsOnly = false;
        this.HighlightFrames = highlightFrames;
        CargoSpaceOccupied = 0.0;
        Money.SetCount(0);
        Transform hardpointTransform = Transform.Identity;
        parent!.GetHardpointTransform(hardpoint, ref hardpointTransform);
        Vector position = hardpointTransform.Translation;
        Lines.Add(new TradeEquipmentListLine(this, parent, position));
        float lineHeight = Lines[0].InfoFrame != null ? Lines[0].InfoFrame!.Size.Y * 2.0f : 0.0f;
        for (int lineIndex = 1; lineIndex < LineCount; lineIndex++)
        {
            position.Y -= lineHeight;
            Lines.Add(new TradeEquipmentListLine(this, parent, position));
        }
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        ScrollBar = parent.CreateScrollControl(new NeuroNetTrade.ControlName("ScrollBar").ToString(),
            "interface\\multiplayer\\trade\\TRADE_inventoryscrollbar.3db",
            zero, backHardpoint, new Vector(0.01f, 0.14f, 0.0f), true,
            "interface\\multiplayer\\trade\\TRADE_down_arrow.3db", zero, nextHardpoint, new Vector(0.012f, 0.009f, 0.0f), false,
            "interface\\multiplayer\\trade\\TRADE_up_arrow.3db", zero, previousHardpoint, new Vector(0.012f, 0.009f, 0.0f), false,
            "interface\\multiplayer\\trade\\TRADE_scrollhandle.3db", zero, zero, thumbFirstHardpoint, thumbLastHardpoint,
            new Vector(0.01f, 0.018f, 0.0f), false, 0, 0, LineCount, false);
        ScrollBar!.UserObject = this;
        Refresh();
    }

    public int SetMoney(int amount)
    {
        EquipmentItem? moneyItem = Items.NextOfArchetype(0, null);
        if (moneyItem != null && amount == 0)
        {
            if (InfocardItem == moneyItem)
                InfocardItem = null;
            Items.Equip.RemoveAll(item => item.Id == moneyItem.Id);
        }
        else
        {
            if (moneyItem == null && amount != 0)
            {
                Items.Equip.Add(Money.Clone());
                moneyItem = Items.NextOfArchetype(0, null);
            }
            if (amount != 0 && moneyItem != null)
                moneyItem.SetCount(amount);
        }
        Money.SetCount(amount);
        Refresh();
        return amount;
    }

    public void FillFromPlayer()
    {
        EquipmentItemList? equipment = Player.GetEquipment();
        Items.Equip.Clear();
        if (Player.GetCash() != 0)
        {
            Money.SetCount(Player.GetCash());
            Items.Equip.Add(Money.Clone());
        }
        foreach (EquipmentItem item in equipment!.Equip)
        {
            if (!item.Equipped && !item.Temporary)
                Items.Equip.Add(item.Clone());
        }
        Refresh();
        UpdateRange();
    }

    public void UpdateRange()
    {
        int range = Items.Equip.Count - LineCount;
        if (range < 0)
            range = 0;
        ScrollBar!.SetScrollRange(0, range);
    }

    public void Refresh()
    {
        int itemIndex = FirstShownItem;
        int lineIndex = 0;
        for (; lineIndex < Lines.Count && itemIndex < Items.Equip.Count; ++lineIndex, ++itemIndex)
        {
            Lines[lineIndex].SetItem(Items.Equip[itemIndex]);
            if (IconsOnly)
                Lines[lineIndex].ShowIcon();
            else
                Lines[lineIndex].Highlight(HighlightFrames);
        }
        for (; lineIndex < Lines.Count; ++lineIndex)
            Lines[lineIndex].Clear();
    }
}
