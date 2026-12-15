using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class TradeEquipmentListLine : IControlOwner
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        IconMesh.SetModel("interface\\multiplayer\\trade\\TRADE_item_view.3db", null);
        ItemName.ReplaceTextIds(StringId.None);
        ItemCount.ReplaceTextIds(StringId.None);
        Shown = false;
        Hide();
    }

    public void ShowIcon()
    {
        Hide();
        IconFrame.Show();
        IconMesh.Show();
        CargoBar.Show();
        if (Item != null && Item.ArchetypeId == ArchetypeId.None)
        {
            IconFrame.Active = false;
            IconMesh.Active = false;
        }
        Highlight(true);
    }

    public readonly TradeEquipmentList? Owner;
    public readonly ButtonControl IconFrame;
    public readonly ButtonControl InfoFrame;
    public readonly ButtonControl? InfocardButton;
    public readonly StaticControl IconMesh;
    public readonly TextControl ItemName;
    public readonly TextControl ItemCount;
    public readonly CargoBarControl CargoBar;
    public EquipmentItem? Item;
    public bool Shown;

    public TradeEquipmentListLine(TradeEquipmentList? owner, WindowControl parent, in Vector position)
    {
        this.Owner = owner;
        Item = null;
        Shown = false;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Vector infoFramePosition = new Vector(position.X + 0.029f, position.Y, position.Z);
        if (owner != null && owner.HasInfocardButtons)
        {
            InfocardButton = parent.CreateButtonControl(new NeuroNetTrade.ControlName("InfoCard").ToString(),
                "interface\\multiplayer\\trade\\TRADE_question.3db", "interface\\multiplayer\\trade\\TRADE_question.3db",
                null, null, infoFramePosition + new Vector(0.119f, 0.021f, 0.0f), null, zero, false, false, StringId.None, StringId.None, UserCommand.None);
            InfocardButton.UserObject = this;
            InfocardButton.Size.Set(InfocardButton.Object);
            InfocardButton.PickOrder = 1000;
            InfocardButton.Hide();
        }
        else
            InfocardButton = null;
        InfoFrame = parent.CreateButtonControl(new NeuroNetTrade.ControlName("InfoFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db",
            "interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db", null, null, infoFramePosition, null, zero, true, false, StringId.None, StringId.None, UserCommand.None);
        InfoFrame.UserObject = this;
        InfoFrame.Size.Set(InfoFrame.Object);
        IconFrame = parent.CreateButtonControl(new NeuroNetTrade.ControlName("IconFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_item_view.3db", "interface\\multiplayer\\trade\\TRADE_item_view.3db",
            null, null, infoFramePosition - new Vector(0.175f, 0.0f, 0.0f), null, zero, true, false, StringId.None, StringId.None, UserCommand.None);
        IconFrame.UserObject = this;
        IconFrame.DrawWire = true;
        IconFrame.Size.Set(IconFrame.Object);
        IconMesh = parent.CreateStatic(new NeuroNetTrade.ControlName("IconMesh").ToString(), "interface\\multiplayer\\trade\\TRADE_item_view.3db",
            infoFramePosition - new Vector(0.175f, 0.0f, 0.0f), null, zero, false, false, false, true, false, true, 100);
        IconMesh.UserObject = this;
        IconMesh.Size.Set(IconMesh.Object);
        ItemName = parent.CreateText(new NeuroNetTrade.ControlName("ItemName").ToString(), "ItemName", infoFramePosition - new Vector(0.01f, 0.0f, 0.0f), null,
            0.23f, 0.066f, StringId.None, TextAlignment.Near, StringId.None, false);
        ItemCount = parent.CreateText(new NeuroNetTrade.ControlName("ItemCount").ToString(), "ItemName", infoFramePosition + new Vector(0.03f, -0.01f, 0.0f), null,
            0.19f, 0.025f, StringId.None, TextAlignment.Far, StringId.None, false);
        CargoBar = parent.MakeChild<CargoBarControl>(new NeuroNetTrade.ControlName("CargoBar").ToString(), "CargoBarControl");
        CargoBar.Size = new Vector(0.0264f, 0.0032f, 0.0f);
        CargoBar.Offset = infoFramePosition - new Vector(0.176f, 0.0272f, 0.0f);
        CargoBar.Capacity = 100.0f;
        CargoBar.Used = 100.0f;
        CargoBar.Color = new Rgba(0, 200, 0, 255);
        CargoBar.Frame = false;
    }

    public void Hide()
    {
        IconFrame.Hide();
        IconMesh.Hide();
        InfoFrame.Hide();
        CargoBar.Hide();
        ItemName.Hide();
        ItemCount.Hide();
        if (InfocardButton != null)
            InfocardButton.Hide();
    }

    public void Show()
    {
        IconFrame.Show();
        IconFrame.Active = true;
        IconMesh.Show();
        IconMesh.Active = true;
        InfoFrame.Show();
        CargoBar.Show();
        ItemName.Show();
        ItemCount.Show();
        if (InfocardButton != null)
            InfocardButton.Hide();
    }

    public void Highlight(bool enabled)
    {
        IconFrame.PressHighlight = enabled;
        IconFrame.HoverBlink = enabled;
        InfoFrame.PressHighlight = enabled;
        InfoFrame.HoverBlink = enabled;
    }

    public void SetZOrder(uint order)
    {
        IconFrame.ZOrder = order;
        IconMesh.ZOrder = order;
        InfoFrame.ZOrder = order;
        CargoBar.ZOrder = order;
        ItemCount.ZOrder = order;
        if (InfocardButton != null)
            InfocardButton.ZOrder = order;
    }

    public void SetItem(EquipmentItem item)
    {
        Show();
        if (item.ArchetypeId == ArchetypeId.None)
        {
            IconMesh.SetModel("equipment\\models\\commodities\\nn_icons\\COMMOD_credits.3db", null);
            ItemName.ReplaceTextIds(ResourceStrings.IdsCreditsPrefix);
            if (InfocardButton != null)
                InfocardButton.Hide();
            CargoBar.Used = 0.0f;
        }
        else
        {
            CacheString model = new();
            CacheString material = new();
            StringId idsName = StringId.None;
            StringId idsInfo = StringId.None;
            NeuroNetTrade.GetItemArt(item, ref model, ref material, ref idsName, ref idsInfo, false);
            IconMesh.SetModel(model.Value, material.Value);
            ItemName.ReplaceTextIds(idsName);
            CargoBar.Used = (float)DoubleToInt(item.Status * 100.0);
        }
        ItemCount.ReplaceText(item.Count.ToString(CultureInfo.InvariantCulture));
        Item = item;
        bool selected = item.Selected;
        IconFrame.Selected = selected;
        InfoFrame.Selected = selected;
        if (selected)
            SetZOrder(2);
        else if (IconFrame.Hover)
            SetZOrder(1);
        else
            SetZOrder(0);
        Shown = true;
    }
}
