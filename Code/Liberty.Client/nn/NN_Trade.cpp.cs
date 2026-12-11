
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Liberty.Client;
using static Liberty.Client.NN_Trade_cpp;

public partial class CTradeEquipListLine
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void clear()
    {
        iconMesh!.set_model("interface\\multiplayer\\trade\\TRADE_item_view.3db", null);
        itemName!.replace_text_ids(0);
        itemCount!.replace_text_ids(0);
        shown = false;
        hide();
    }

    public void show_icon()
    {
        hide();
        iconFrame!.show();
        iconMesh!.show();
        cargoBar!.show();
        if (item != null && item.archID == 0)
        {
            iconFrame.active = false;
            iconMesh.active = false;
        }
        highlight(true);
    }

    public CTradeEquipList? owner;
    public ButtonControl? iconFrame;
    public ButtonControl? infoFrame;
    public ButtonControl? infocard;
    public StaticControl? iconMesh;
    public TextControl? itemName;
    public TextControl? itemCount;
    public CargoBarControl? cargoBar;
    public EquipDesc? item;
    public bool shown;
}

public partial class CTradeEquipList
{
    protected virtual void Destruct()
    {
        items.Delete();
        foreach (CTradeEquipListLine line in lines)
            line.Delete();
    }

    public void Delete() => Destruct();

    public int add_money(int amount)
    {
        return set_money(money.count + amount);
    }

    public void add_item(EquipDesc item)
    {
        EquipDesc desc = item.Clone();
        desc.selected = false;
        items.add_equipment_item(desc, arch_is_combinable(desc.archID));
        cargo = items.get_cargo_space_occupied();
        update_range();
        refresh();
    }

    public EquipDesc? remove_item(ushort id, int count)
    {
        EquipDesc? found = items.find_equipment_item(id);
        items.remove_equipment_item(id, count);
        cargo = items.get_cargo_space_occupied();
        EquipDesc? left = items.find_equipment_item(id);
        if (left == null && selected == found)
            selected = null;
        update_range();
        refresh();
        return left != null ? found : null;
    }

    public void hide()
    {
        foreach (CTradeEquipListLine line in lines)
            line.hide();
        scrollBar!.hide();
    }

    public void show()
    {
        foreach (CTradeEquipListLine line in lines)
            line.show();
        scrollBar!.show();
    }

    public EquipDesc? get_selected()
    {
        return selected;
    }

    public void deselect()
    {
        if (selected != null)
        {
            selected.selected = false;
            selected = null;
        }
    }

    public ScrollControl? scrollBar;
    public List<CTradeEquipListLine> lines = [];
    public EquipDescList items = new();
    public int firstLine;
    public const int LINE_COUNT = 5;
    public EquipDesc money = new();
    public EquipDesc? selected;
    public bool infocards;
    public bool iconsOnly;
    public bool highlightFrames;
    public double cargo;
}

public partial class CTradeEquipListLine
{
    public CTradeEquipListLine(CTradeEquipList? owner, WinControl? parent, in Vector position)
    {
        this.owner = owner;
        item = null;
        shown = false;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Vector @base = new Vector(position.X + 0.029f, position.Y, position.Z);
        if (owner != null && owner.infocards)
        {
            infocard = parent!.create_button_control(new ControlName("InfoCard").ToString(),
                "interface\\multiplayer\\trade\\TRADE_question.3db", "interface\\multiplayer\\trade\\TRADE_question.3db",
                null, null, @base + new Vector(0.119f, 0.021f, 0.0f), null, zero, false, false, 0, 0, 0);
            infocard!.userObject = this;
            infocard.size.set(infocard.@object);
            infocard.pickOrder = 1000;
            infocard.hide();
        }
        else
            infocard = null;
        infoFrame = parent!.create_button_control(new ControlName("InfoFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db",
            "interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db", null, null, @base, null, zero, true, false, 0, 0, 0);
        infoFrame!.userObject = this;
        infoFrame.size.set(infoFrame.@object);
        iconFrame = parent.create_button_control(new ControlName("IconFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_item_view.3db", "interface\\multiplayer\\trade\\TRADE_item_view.3db",
            null, null, @base - new Vector(0.175f, 0.0f, 0.0f), null, zero, true, false, 0, 0, 0);
        iconFrame!.userObject = this;
        iconFrame.drawWire = true;
        iconFrame.size.set(iconFrame.@object);
        iconMesh = parent.create_static(new ControlName("IconMesh").ToString(), "interface\\multiplayer\\trade\\TRADE_item_view.3db",
            @base - new Vector(0.175f, 0.0f, 0.0f), null, zero, false, false, false, true, false, true, 100);
        iconMesh!.userObject = this;
        iconMesh.size.set(iconMesh.@object);
        itemName = parent.create_text(new ControlName("ItemName").ToString(), "ItemName", @base - new Vector(0.01f, 0.0f, 0.0f), null,
            0.23f, 0.066f, 0, 0, 0, false);
        itemCount = parent.create_text(new ControlName("ItemCount").ToString(), "ItemName", @base + new Vector(0.03f, -0.01f, 0.0f), null,
            0.19f, 0.025f, 0, 2, 0, false);
        cargoBar = (CargoBarControl?)Win3D_CreateWindow(new ControlName("CargoBar").ToString(), "CargoBarControl", parent,
            null);
        cargoBar!.size = new Vector(0.0264f, 0.0032f, 0.0f);
        cargoBar.offset = @base - new Vector(0.176f, 0.0272f, 0.0f);
        cargoBar.capacity = 100.0f;
        cargoBar.used = 100.0f;
        cargoBar.color = new RGBA(0, 200, 0, 255);
        cargoBar.frame = false;
    }

    public void hide()
    {
        iconFrame!.hide();
        iconMesh!.hide();
        infoFrame!.hide();
        cargoBar!.hide();
        itemName!.hide();
        itemCount!.hide();
        if (infocard != null)
            infocard.hide();
    }

    public void show()
    {
        iconFrame!.show();
        iconFrame.active = true;
        iconMesh!.show();
        iconMesh.active = true;
        infoFrame!.show();
        cargoBar!.show();
        itemName!.show();
        itemCount!.show();
        if (infocard != null)
            infocard.hide();
    }

    public void highlight(bool on)
    {
        iconFrame!.pressHighlight = on;
        iconFrame.hoverBlink = on;
        infoFrame!.pressHighlight = on;
        infoFrame.hoverBlink = on;
    }

    public void set_order(uint order)
    {
        iconFrame!.zOrder = order;
        iconMesh!.zOrder = order;
        infoFrame!.zOrder = order;
        cargoBar!.zOrder = order;
        itemCount!.zOrder = order;
        if (infocard != null)
            infocard.zOrder = order;
    }

    public void set_item(EquipDesc? desc)
    {
        show();
        if (desc!.archID == 0)
        {
            iconMesh!.set_model("equipment\\models\\commodities\\nn_icons\\COMMOD_credits.3db", null);
            itemName!.replace_text_ids(IDS_CREDITS_PREFIX);
            if (infocard != null)
                infocard.hide();
            cargoBar!.used = 0.0f;
        }
        else
        {
            CacheString model = new();
            CacheString material = new();
            uint idsName = 0;
            uint idsInfo = 0;
            GetItemArt(desc, ref model, ref material, ref idsName, ref idsInfo, false);
            iconMesh!.set_model(model.value, material.value);
            itemName!.replace_text_ids(idsName);
            cargoBar!.used = (float)DoubleToInt(desc.status * 100.0);
        }
        itemCount!.replace_text(desc.count.ToString(CultureInfo.InvariantCulture));
        item = desc;
        bool selected = desc.selected;
        iconFrame!.selected = selected;
        infoFrame!.selected = selected;
        if (selected)
            set_order(2);
        else if (iconFrame.hover)
            set_order(1);
        else
            set_order(0);
        shown = true;
    }
}

public partial class CTradeEquipList
{
    public CTradeEquipList(WinControl? parent, string? hardpoint, string? backHp, string? prevHp, string? nextHp, string? thumbHp0, string? thumbHp1, bool infocards, bool highlightFrames)
    {
        scrollBar = null;
        firstLine = 0;
        selected = null;
        this.infocards = infocards;
        iconsOnly = false;
        this.highlightFrames = highlightFrames;
        cargo = 0.0;
        money.set_count(0);
        Transform transform = Transform.Identity;
        parent!.get_hardpoint_transform(hardpoint, ref transform);
        Vector position = transform.Translation;
        lines.Add(new CTradeEquipListLine(this, parent, position));
        float step = lines[0].infoFrame != null ? lines[0].infoFrame!.size.y * 2.0f : 0.0f;
        for (int i = 1; i < LINE_COUNT; i++)
        {
            position.Y -= step;
            lines.Add(new CTradeEquipListLine(this, parent, position));
        }
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        scrollBar = parent.create_scroll_control(new ControlName("ScrollBar").ToString(),
            "interface\\multiplayer\\trade\\TRADE_inventoryscrollbar.3db",
            zero, backHp, new Vector(0.01f, 0.14f, 0.0f), true,
            "interface\\multiplayer\\trade\\TRADE_down_arrow.3db", zero, nextHp, new Vector(0.012f, 0.009f, 0.0f), false,
            "interface\\multiplayer\\trade\\TRADE_up_arrow.3db", zero, prevHp, new Vector(0.012f, 0.009f, 0.0f), false,
            "interface\\multiplayer\\trade\\TRADE_scrollhandle.3db", zero, zero, thumbHp0, thumbHp1,
            new Vector(0.01f, 0.018f, 0.0f), false, 0, 0, LINE_COUNT, false);
        scrollBar!.userObject = this;
        refresh();
    }

    public int set_money(int amount)
    {
        EquipDesc? desc = items.traverse_equipment_type(0, null);
        if (desc != null && amount == 0)
        {
            if (selected == desc)
                selected = null;
            items.equip.RemoveAll(item => item.id == desc.id);
        }
        else
        {
            if (desc == null && amount != 0)
            {
                items.equip.Add(money.Clone());
                desc = items.traverse_equipment_type(0, null);
            }
            if (amount != 0 && desc != null)
                desc.set_count(amount);
        }
        money.set_count(amount);
        refresh();
        return amount;
    }

    public void fill_from_player()
    {
        EquipDescList? equipment = Player_GetEquipment();
        items.equip.Clear();
        if (Player_GetCash() != 0)
        {
            money.set_count(Player_GetCash());
            items.equip.Add(money.Clone());
        }
        foreach (EquipDesc desc in equipment!.equip)
        {
            if (!desc.equipped && !desc.temporary)
                items.equip.Add(desc.Clone());
        }
        refresh();
        update_range();
    }

    public void update_range()
    {
        int range = items.equip.Count - LINE_COUNT;
        if (range < 0)
            range = 0;
        scrollBar!.set_scroll_range(0, range);
    }

    public void refresh()
    {
        int item = firstLine;
        int line = 0;
        for (; line < lines.Count && item < items.equip.Count; ++line, ++item)
        {
            lines[line].set_item(items.equip[item]);
            if (iconsOnly)
                lines[line].show_icon();
            else
                lines[line].highlight(highlightFrames);
        }
        for (; line < lines.Count; ++line)
            lines[line].clear();
    }
}

public partial class NN_Trade
{
    public NN_Trade()
    {
        otherShipID = -1;
        tradeWindow = this;
    }

    protected override void Destruct()
    {
        middleLine?.Delete();
        middleLine = null;
        otherSide?.Delete();
        otherSide = null;
        middle?.Delete();
        middle = null;
        playerSide?.Delete();
        playerSide = null;
        tradeWindow = null;
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override bool get_hardpoint_transform(string? hardpoint, ref Transform transform)
    {
        if (@object.is_valid())
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(@object.instance);
            EngineHost.Engine.ReleaseArchetype(archetype);
            if (EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(hardpoint), out global::Liberty.Engine.Scene.HardpointInfo info))
            {
                transform = new Transform(info.Orientation, info.Point);
                transform.Translation += offset;
                transform.Translation.Z = 0.0f;
                return true;
            }
        }
        transform = Transform.Identity;
        return false;
    }

    public override void draw()
    {
        NeuroNet_FlushControls();
        BlinkCursor(quantityText);
        base.draw();
        if (playerCargoFull != null)
            DrawCargoFill(playerCargoFull, playerCargo > 0.00001 ? playerCargo / Player_GetCargoCapacity() : 0.0);
        if (otherCargoFull != null)
            DrawCargoFill(otherCargoFull, otherCargo > 0.00001 ? otherCargo / otherHoldSize : 0.0);
    }

    public override bool setup(Win3D? parent, object? param)
    {
        if (!base.setup(parent, param))
            return false;
        CShip? ship = CShip.cast(Space_GetPlayer());
        ownShip = ship;
        playerCargo = Player_GetCargoSpaceOccupied();
        offset = new Vector(0.0f, -0.257f, 0.0f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        set_model("interface\\multiplayer\\trade\\TRADE_background.cmp", null);
        size.set(@object);

        titleFrame = create_static(new ControlName("TitleFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_tradetitlebox.3db",
            zero, "hp_title_frame", zero, true, true, true, false, false, false, 0);
        titleFrame!.hide();
        titleArrow = create_static(new ControlName("TitleArrow").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_transactiondirection.3db", zero, "hp_title_arrow", zero, true, true,
            false, true, false, false, 0);
        titleText = create_text(new ControlName("TitleText").ToString(), "PageHeader", zero, "hp_title_text", 0.172f, 0.051f, (int)IDS_TRADE_TITLE, 1, 0, false);
        playerNameText = create_text(new ControlName("PlayerName").ToString(), "TradePlayerName", zero, "hp_player_name", 0.415f, 0.039f,
            0, 1, 0, false);
        otherNameText = create_text(new ControlName("TargetName").ToString(), "TradePlayerName", zero, "hp_target_name", 0.415f, 0.039f,
            0, 1, 0, false);
        playerNameText!.replace_text(playerName);
        otherNameText!.replace_text("Target Name");
        playerAcceptText = create_text(new ControlName("PlayerAcceptedText").ToString(), "SubHeader", zero, "hp_player_accepted", 0.415f,
            0.029f, 0, 1, 0, false);
        otherAcceptText = create_text(new ControlName("TargetAcceptedText").ToString(), "SubHeader", zero, "hp_target_accepted", 0.415f,
            0.029f, 0, 1, 0, false);
        show_own_acceptance(false);
        show_other_acceptance(false);

        playerCargoFull = create_static(new ControlName("PlayerCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_player_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        playerCargoFull!.size.set(playerCargoFull.@object);
        playerCargoFull.meshColor = new RGBA(255, 0, 0, 192);
        playerCargoFull.wireColor = new RGBA(255, 0, 0, 192);
        create_text(new ControlName("PlayerCargoText").ToString(), "SubHeader", zero, "hp_player_cargo_text",
            playerCargoFull.size.x * 2.0f, 0.051f, (int)IDS_CARGO, 1, 0, false);
        create_static(new ControlName("PlayerCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_player_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        playerCargoFull.hide();
        otherCargoFull = create_static(new ControlName("TargetCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargofull.3db", zero, "hp_target_cargo_capacity", zero, true, true,
            false, true, false, false, 0);
        otherCargoFull!.size.set(otherCargoFull.@object);
        otherCargoFull.meshColor = new RGBA(255, 0, 0, 192);
        otherCargoFull.wireColor = new RGBA(255, 0, 0, 192);
        otherCargoFull.hide();
        create_text(new ControlName("TargetCargoText").ToString(), "SubHeader", zero, "hp_traget_cargo_text",
            otherCargoFull.size.x * 2.0f, 0.051f, (int)IDS_CARGO, 1, 0, false);
        create_static(new ControlName("TargetCargoBarFull").ToString(),
            "Interface\\multiplayer\\trade\\TRADE_cargoempty.3db", zero, "hp_target_cargo_capacity", zero, true, true,
            false, true, false, false, 0);

        Transform transform = Transform.Identity;
        get_hardpoint_transform("hp_center_inventory_list", ref transform);
        middleLine = new CTradeEquipListLine(null, this, transform.Translation + new Vector(0.015f, -0.032f, 0.0f));
        quantityTitle = create_text(new ControlName("QuantTitTxt").ToString(), "ItemName", zero, "hp_quantity_title", 0.415f, 0.051f,
            0, 1, 0, false);
        quantityFrame = create_static(new ControlName("QuantFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_quantitybox.3db",
            zero, "hp_quantity_number_frame", zero, true, true, true, false, false, false, 0);
        quantityFrame!.size.set(quantityFrame.@object);
        quantityText = create_text(new ControlName("QuantText").ToString(), "ItemName", new Vector(0.0f, 0.01f, 0.0f),
            "hp_quantity_number_frame", quantityFrame.size.x * 2.0f, quantityFrame.size.y, 0, 1, 0, false);
        set_money(0);
        quantityAccept = create_button_control(new ControlName("QuantAccept").ToString(),
            "interface\\multiplayer\\trade\\TRADE_executetransaction.3db",
            "interface\\multiplayer\\trade\\TRADE_executetransaction.3db", null, null, zero, "hp_center_add_accept",
            zero, false, false, 0, 0, 0);
        quantityAccept!.size.set(quantityAccept.@object);
        quantityReject = create_button_control(new ControlName("QuantReject").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_center_add_cancel",
            zero, false, false, 0, 0, 0);
        quantityReject!.size.set(quantityReject.@object);
        quantitySlider = create_scroll_control(new ControlName("QuantScrollBar").ToString(),
            "interface\\multiplayer\\trade\\TRADE_quantityscrollbar.3db", zero, "hp_center_quantity_bar", zero, true,
            "interface\\multiplayer\\trade\\TRADE_rightarrow.3db", zero, "hp_center_quantity_right", zero, false,
            "interface\\multiplayer\\trade\\TRADE_leftarrow.3db", zero, "hp_center_quantity_left", zero, false,
            "interface\\multiplayer\\trade\\TRADE_quantityscrollhandle.3db", zero, zero, "hp_center_quantity_thumb_left",
            "hp_center_quantity_thumb_right", zero, false, 0, 100, 1, false);
        quantitySlider!.backMouse.set(quantitySlider.backMesh);
        quantitySlider.nextbMouse.set(quantitySlider.nextbMesh);
        quantitySlider.prevbMouse.set(quantitySlider.prevbMesh);
        quantitySlider.thumbMouse.set(quantitySlider.thumbMesh);
        acceptTradeButton = create_button_control(new ControlName("AcceptTradeFrame").ToString(),
            "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db",
            "interface\\multiplayer\\trade\\TRADE_accepttradebox.3db", null, null, zero, "hp_center_trade_accept",
            zero, true, false, 0, 0, 0);
        acceptTradeButton!.size.set(acceptTradeButton.@object);
        acceptTradeText = create_text(new ControlName("AcceptTradeText").ToString(), "ButtonText", zero, "hp_center_trade_accept",
            acceptTradeButton.size.x * 2.0f, acceptTradeButton.size.y * 2.0f, (int)IDS_ACCEPT_TRADE, 1, 0, false);

        playerInfoFrame = create_static(new ControlName("PICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
            new Vector(0.002f, -0.007f, 0.0f), "hp_player_infocard_center", zero, false, true, true, false, false, false, 0);
        playerInfoFrame!.hide();
        playerInfoClose = create_button_control(new ControlName("PICClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_player_infocard_close",
            zero, false, false, 0, 0, 0);
        playerInfoClose!.size.set(playerInfoClose.@object);
        playerInfoClose.hide();
        playerInfoModel = create_ship_view(new ControlName("PICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), zero,
            new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_player_infocard_model", new RGBA(0, 0, 0, 0), new RGBA(0, 0, 0, 0));
        playerInfoModel!.hide();
        playerInfoTitle = create_text(new ControlName("PICTitle").ToString(), "SubHeader", new Vector(0.095f, 0.0125f, 0.0f),
            "hp_player_infocard_itemname", 0.255f, 0.01f, 0, 0, 0, false);
        playerInfoTitle!.hide();
        playerInfoText = (RichTextWin?)Win3D_CreateWindow(new ControlName("PICInfo").ToString(), "RichTextWin",
            playerInfoFrame, null);
        playerInfoText!.set_size(0.23f, 0.205f);
        playerInfoText.set_position(new Vector(-0.124f, 0.0325f, 0.0f));
        playerInfoText.hide();

        otherInfoFrame = create_static(new ControlName("TICFrame").ToString(), "Interface\\multiplayer\\trade\\TRADE_infoframe.3db",
            new Vector(0.01f, -0.007f, 0.0f), "hp_target_infocard_center", zero, false, true, true, false, false, false, 0);
        otherInfoFrame!.hide();
        otherInfoClose = create_button_control(new ControlName("TICClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, new Vector(0.01f, 0.0f, 0.0f),
            "hp_target_infocard_close", zero, false, false, 0, 0, 0);
        otherInfoClose!.size.set(otherInfoClose.@object);
        otherInfoClose.hide();
        otherInfoModel = create_ship_view(new ControlName("TICModel").ToString(), new Vector(0.0f, 0.0f, 30.0f), new Vector(0.01f, 0.0f, 0.0f),
            new Vector(0.0f, 270.0f, 0.0f), new Vector(0.13f, -0.047f, 0.0f), "hp_target_infocard_model", new RGBA(0, 0, 0, 0), new RGBA(0, 0, 0, 0));
        otherInfoModel!.hide();
        otherInfoTitle = create_text(new ControlName("TICTitle").ToString(), "SubHeader", new Vector(0.105f, 0.0125f, 0.0f),
            "hp_target_infocard_itemname", 0.255f, 0.01f, 0, 0, 0, false);
        otherInfoTitle!.hide();
        otherInfoText = (RichTextWin?)Win3D_CreateWindow(new ControlName("TICInfo").ToString(), "RichTextWin",
            otherInfoFrame, null);
        otherInfoText!.set_size(0.23f, 0.205f);
        otherInfoText.set_position(new Vector(-0.117f, 0.0325f, 0.0f));
        otherInfoText.hide();

        closeButton = create_button_control(new ControlName("TradeClose").ToString(),
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db",
            "interface\\multiplayer\\trade\\TRADE_closeinterfacex.3db", null, null, zero, "hp_tradecancel", zero,
            false, false, 0, 0, 0);
        closeButton!.size.set(closeButton.@object);
        otherSide = new CTradeEquipList(this, "hp_target_inventory_list", "hp_target_scroll_bar", "hp_target_scroll_up",
            "hp_target_scroll_down", "hp_target_thumb_top", "hp_target_thumb_bottom", true, false);
        playerSide = new CTradeEquipList(this, "hp_player_inventory_list", "hp_player_scroll_bar", "hp_player_scroll_up",
            "hp_player_scroll_down", "hp_player_scroll_thumb_top", "hp_player_scroll_thumb_bottom", true, true);
        playerSide.fill_from_player();
        middle = new CTradeEquipList(this, "hp_center_inventory_list", "hp_center_scroll_bar", "hp_center_scroll_up",
            "hp_center_scroll_down", "hp_center_thumb_top", "hp_center_thumb_down", false, true);
        set_mode(TRADE_MODE_NONE);
        set_mode(TRADE_MODE_OFFERS);
        zOrder = 1;
        if (hudStatus != null)
        {
            statusWasOpen = hudStatus.shown;
            if (statusWasOpen)
                hudStatus.toggle();
        }
        if (hudTarget != null)
        {
            targetWasOpen = hudTarget.shown;
            if (targetWasOpen)
                hudTarget.toggle();
        }
        Chat_SetMessageWindowLayout(1);
        return true;
    }

    public void set_money(int money)
    {
        if (quantitySlider != null)
        {
            if (money > quantitySlider.maxRange)
                money = quantitySlider.maxRange;
            else if (money < quantitySlider.minRange)
                money = quantitySlider.minRange;
        }
        string digits = money.ToString(CultureInfo.InvariantCulture);
        StringBuilder text = new();
        for (int index = digits.Length - 1, count = 0; index >= 0; index--)
        {
            text.Insert(0, digits[index]);
            if (++count == 3 && index != 0)
            {
                text.Insert(0, ',');
                count = 0;
            }
        }
        quantityText!.replace_text(text.ToString());
        quantity = money;
    }

    public void set_mode(int mode)
    {
        bool typed = mode == TRADE_MODE_QUANTITY_TYPED;
        if (typed)
            mode = TRADE_MODE_QUANTITY;
        middleMode = mode;
        switch (mode)
        {
            case TRADE_MODE_NONE:
                titleFrame!.hide();
                titleArrow!.hide();
                titleText!.hide();
                middleLine!.hide();
                quantityTitle!.hide();
                quantityFrame!.hide();
                quantityAccept!.hide();
                quantityReject!.hide();
                quantityText!.hide();
                quantitySlider!.hide();
                middle!.hide();
                acceptTradeButton!.hide();
                acceptTradeText!.hide();
                break;

            case TRADE_MODE_OFFERS:
                titleFrame!.hide();
                titleArrow!.show();
                titleText!.show();
                middleLine!.hide();
                quantityTitle!.hide();
                quantityFrame!.hide();
                quantityAccept!.hide();
                quantityReject!.hide();
                quantityText!.hide();
                quantitySlider!.hide();
                middle!.show();
                middle.refresh();
                acceptTradeButton!.show();
                acceptTradeText!.show();
                break;

            case TRADE_MODE_QUANTITY:
            {
                middle!.hide();
                acceptTradeButton!.hide();
                acceptTradeText!.hide();
                titleFrame!.hide();
                titleArrow!.show();
                titleText!.show();
                middleLine!.set_item(pickedItem);
                middleLine.show();
                quantityTitle!.show();
                quantityFrame!.show();
                quantityAccept!.show();
                quantityReject!.show();
                quantityText!.show();
                quantitySlider!.show();
                bool fromPlayer = pickedLine!.owner == playerSide;
                int count;
                if (fromPlayer)
                {
                    EquipDesc item = pickedItem!.Clone();
                    item.set_count(1);
                    double volume = item.get_cargo_space_occupied();
                    double room = otherHoldSize != 0.0 ? otherHoldSize - otherCargo : 1000.0;
                    uint arch = item.get_arch_id();
                    if (arch == batteriesID)
                        count = otherBatteryLimit - otherBatteries - batteriesOffered;
                    else if (arch == nanobotsID)
                        count = otherNanobotLimit - otherNanobots - nanobotsOffered;
                    else if (ownShip != null && ownShip.get_ammo_capacity_remaining(arch) > -1)
                    {
                        int offered = 0;
                        EquipDesc? found = middle.items.find_matching_cargo(arch, 1, 1.0f);
                        if (found != null)
                            offered = found.get_count();
                        count = otherShip != null ? otherShip.get_ammo_capacity_remaining(arch) - offered :
                            pickedItem.get_count();
                    }
                    else
                        count = volume != 0.0 ? DoubleToInt(room / volume) : pickedItem.get_count();
                    if (count < 0)
                        count = 0;
                }
                else
                    count = pickedItem!.get_count();
                quantitySlider.minRange = 0;
                quantitySlider.maxRange = pickedItem.get_count() < count ? pickedItem.get_count() : count;
                if (fromPlayer && pickedItem.get_count() == 1)
                    quantitySlider.hide();
                if (typed)
                {
                    if (quantitySlider.scrollPosition > count)
                        Messaging_Say(InsufficientCargoSpaceLine());
                }
                else
                    digitTyped = false;
                quantitySlider.set_scroll_pos(count);
                set_money(count);
                quantityTitle.replace_text_ids(fromPlayer ? IDS_GIVE : IDS_TAKE);
                if (count < 1)
                {
                    Messaging_Say(InsufficientCargoSpaceLine());
                    drop_pick(pickedItem);
                }
                break;
            }
        }
    }

    private void drop_pick(EquipDesc? item)
    {
        CTradeEquipList? side = pickedLine!.owner;
        if (item != null)
            item.selected = false;
        pickedLine = null;
        pickedItem = null;
        side!.refresh();
        set_mode(TRADE_MODE_OFFERS);
    }

    private void update_cargo()
    {
        GameObject? @object = ObjDB_FindByID((uint)otherShipID, (int)OBJDB_SHIP);
        if (@object != null)
        {
            CShip? ship = ((Ship)@object).get_cship();
            otherCargo = otherHoldSize - ship!.get_cargo_hold_remaining() - otherSide!.cargo + middle!.cargo;
        }
        playerCargo = Player_GetCargoSpaceOccupied() - middle!.cargo + otherSide!.cargo;
    }

    public void add_other_item(EquipDesc item)
    {
        if (otherSide != null)
        {
            otherSide.add_item(item);
            update_cargo();
        }
        if (middleMode == TRADE_MODE_QUANTITY)
            set_mode(TRADE_MODE_QUANTITY_TYPED);
    }

    public void remove_other_item(EquipDesc item)
    {
        if (otherSide != null)
        {
            EquipDesc? found = otherSide.remove_item(item.get_id(), item.get_count());
            update_cargo();
            if (found == otherSide.get_selected())
            {
                show_infocard(otherSide, false);
                otherSide.deselect();
                otherSide.refresh();
            }
        }
        if (middleMode == TRADE_MODE_QUANTITY)
            set_mode(TRADE_MODE_QUANTITY_TYPED);
    }

    public void set_other_ship(uint target)
    {
        GameObject? @object = ObjDB_FindByID(target, (int)OBJDB_SHIP);
        otherShipID = (int)target;
        if (@object != null)
        {
            CShip? ship = ((Ship)@object).get_cship();
            otherShip = ship;
            otherHoldSize = ship!.shiparch()!.holdSize;
            otherCargo = otherHoldSize - ship.get_cargo_hold_remaining();
            otherNameText!.replace_text(ship.get_pilot_name());
            otherNanobotLimit = ship.shiparch()!.nanobotLimit;
            if (otherNanobotLimit == -1)
                otherNanobotLimit = NO_LIMIT;
            otherNanobots = ship.shiparch()!.nanobotLimit - ship.get_repair_kit_capacity_remaining();
            otherBatteryLimit = ship.shiparch()!.shieldBatteryLimit;
            if (otherBatteryLimit == -1)
                otherBatteryLimit = NO_LIMIT;
            otherBatteries = ship.shiparch()!.shieldBatteryLimit - ship.get_shield_battery_capacity_remaining();
        }
    }

    public void show_other_acceptance(bool accept)
    {
        otherAcceptText!.replace_text_ids(accept ? IDS_ACCEPTED : IDS_NOT_ACCEPTED);
        otherAcceptText.color = accept ? new RGBA(0, 255, 0, 192) : new RGBA(255, 0, 0, 192);
    }

    public void show_own_acceptance(bool accept)
    {
        playerAcceptText!.replace_text_ids(accept ? IDS_ACCEPTED : IDS_NOT_ACCEPTED);
        playerAcceptText.color = accept ? new RGBA(0, 255, 0, 192) : new RGBA(255, 0, 0, 192);
    }

    public void set_other_money(uint money)
    {
        otherSide!.set_money((int)money);
    }

    public void show_infocard(CTradeEquipList? side, bool show)
    {
        CacheString model = new();
        CacheString material = new();
        uint idsName = 0;
        uint idsInfo = 0;
        if (show)
            GetItemArt(side!.get_selected()!, ref model, ref material, ref idsName, ref idsInfo, true);
        if (side == playerSide || side == otherSide)
        {
            bool player = side == playerSide;
            StaticControl? frame = player ? playerInfoFrame : otherInfoFrame;
            ButtonControl? close = player ? playerInfoClose : otherInfoClose;
            ShipViewControl? view = player ? playerInfoModel : otherInfoModel;
            TextControl? title = player ? playerInfoTitle : otherInfoTitle;
            RichTextWin? text = player ? playerInfoText : otherInfoText;
            side!.iconsOnly = show;
            side.refresh();
            frame!.set_shown(show);
            close!.set_shown(show);
            view!.set_shown(show);
            title!.set_shown(show);
            if (show)
            {
                view.load(model, material, false, false);
                title.replace_text_ids(idsName);
                RenderDisplayList infocard = new();
                infocard.nodes.Add(new RDLNodePtr(new StyleNode(RICHTEXT_SYSTEM_STYLE)));
                RichText_ReadInfocard(idsInfo, infocard);
                text!.clear();
                text.append(infocard);
                text.show();
                text.show_scroll_bar(true);
                infocard.Delete();
            }
            else
            {
                text!.hide();
                text.show_scroll_bar(false);
            }
        }
        if (pickedLine != null && pickedLine.owner == side)
            pickedItem!.selected = show;
    }

    public override bool on_key(int key, in WinKey state)
    {
        bool handled = false;
        if (middleMode == TRADE_MODE_QUANTITY && (state.up || state.down))
        {
            if (key == VK_BACK)
            {
                if (state.up)
                    quantity /= 10;
                handled = true;
            }
            else if (key >= '0' && key <= '9')
            {
                handled = true;
                if (state.up)
                {
                    if (!digitTyped)
                        quantity = 0;
                    int amount = quantity * 10 + key - '0';
                    if (amount >= quantitySlider!.minRange && amount <= quantitySlider.maxRange)
                        quantity = amount;
                }
            }
            digitTyped = true;
            if (handled)
            {
                quantitySlider!.set_scroll_pos(quantity);
                set_money(quantity);
            }
        }
        return handled;
    }

    public void close_trade()
    {
        if (statusWasOpen && hudStatus != null && !hudStatus.shown)
            hudStatus.toggle();
        if (targetWasOpen && hudTarget != null && !hudTarget.shown)
            hudTarget.toggle();
        Chat_SetMessageWindowLayout(0);
        Win3D_SetParent(this, null);
        Win3D_Destroy(this);
    }

    public override bool handle_message(uint message, WinControl? sender, int value)
    {
        switch (message)
        {
            case WIN_CLICKED:
            {
                WinControl? control = sender;
                if (control == closeButton)
                {
                    Globals.g_pServer!.TerminateTrade(clientID, TradeResult.STOPPED);
                    closeButton!.active = false;
                }
                else if (control == playerInfoClose)
                {
                    show_infocard(playerSide, false);
                    playerSide!.deselect();
                    playerSide.refresh();
                }
                else if (control == otherInfoClose)
                {
                    show_infocard(otherSide, false);
                    otherSide!.deselect();
                    otherSide.refresh();
                }
                else if (control == quantityAccept)
                {
                    EquipDesc? item = pickedItem;
                    int amount = quantitySlider!.scrollPosition;
                    if (item!.archID == 0)
                    {
                        if (pickedLine!.owner == middle)
                        {
                            if (amount < item.count)
                            {
                                int back = item.count - amount;
                                if (middle!.add_money(-back) == 0)
                                    item = null;
                                playerSide!.add_money(back);
                                Globals.g_pServer!.SetTradeMoney(clientID, (uint)middle.money.count);
                            }
                        }
                        else if (amount != 0)
                        {
                            Globals.g_pServer!.SetTradeMoney(clientID, (uint)(middle!.money.count + amount));
                            middle.add_money(amount);
                            if (playerSide!.add_money(-amount) == 0)
                                item = null;
                        }
                    }
                    else if (pickedLine!.owner == middle)
                    {
                        if (amount < item.count)
                        {
                            EquipDesc desc = pickedItem!.Clone();
                            int back = desc.count - amount;
                            if (desc.archID == batteriesID)
                                batteriesOffered = amount;
                            else if (desc.archID == nanobotsID)
                                nanobotsOffered = amount;
                            if (back > 0)
                            {
                                desc.set_count(back);
                                Globals.g_pServer!.DelTradeEquip(clientID, desc);
                                item = middle!.remove_item(desc.id, desc.count);
                                playerSide!.add_item(desc);
                                update_cargo();
                            }
                        }
                    }
                    else if (amount != 0)
                    {
                        EquipDesc desc = pickedItem!.Clone();
                        desc.set_count(amount);
                        Globals.g_pServer!.AddTradeEquip(clientID, desc);
                        if (desc.archID == batteriesID)
                            batteriesOffered += amount;
                        else if (desc.archID == nanobotsID)
                            nanobotsOffered += amount;
                        middle!.add_item(desc);
                        item = playerSide!.remove_item(desc.id, desc.count);
                        update_cargo();
                    }
                    drop_pick(item);
                }
                else if (control == quantityReject)
                    drop_pick(pickedItem);
                else if (control == acceptTradeButton)
                {
                    show_own_acceptance(true);
                    Globals.g_pServer!.AcceptTrade(clientID, true);
                }
                else
                {
                    CTradeEquipListLine? line = (CTradeEquipListLine?)control!.userObject;
                    if (line != null && line.shown)
                    {
                        CTradeEquipList? side = line.owner;
                        if (control == line.infocard || (side != null && side.iconsOnly))
                        {
                            EquipDesc? desc = line.item;
                            side!.deselect();
                            if (desc != null)
                            {
                                side.selected = desc;
                                desc.selected = true;
                            }
                            show_infocard(side, true);
                            side.refresh();
                        }
                        else if (side != null && side != otherSide && line.item != pickedItem)
                        {
                            if (pickedItem != null)
                                pickedItem.selected = false;
                            pickedLine = line;
                            pickedItem = line.item;
                            pickedItem!.selected = true;
                            side.refresh();
                            set_mode(TRADE_MODE_QUANTITY);
                        }
                    }
                }
                break;
            }

            case WIN_MOUSE_ENTER:
            case WIN_MOUSE_LEAVE:
            {
                WinControl? control = sender;
                CTradeEquipListLine? line = (CTradeEquipListLine?)control!.userObject;
                if (line != null && control != line.infocard)
                {
                    bool enter = message == WIN_MOUSE_ENTER;
                    bool inside = ((ButtonControl)control).inside;
                    line.iconFrame!.inside = inside;
                    line.infoFrame!.inside = inside;
                    line.iconFrame.hover = enter;
                    line.infoFrame.hover = enter;
                    if (line.iconFrame.selected)
                        line.set_order(2);
                    else
                        line.set_order(enter ? 1u : 0u);
                }
                break;
            }

            case SCROLL_CHANGED:
                if (sender == quantitySlider)
                {
                    if (quantity != value)
                        set_money(value);
                }
                else
                {
                    CTradeEquipList? side = (CTradeEquipList?)sender!.userObject;
                    if (side != null && side.firstLine != value)
                    {
                        side.firstLine = value;
                        side.refresh();
                    }
                }
                break;
        }
        return false;
    }

    public virtual bool handle(int @event)
    {
        return true;
    }
}

internal static partial class NN_Trade_cpp
{
    internal const int NO_LIMIT = 50000000;
    internal const uint IDS_TRADE_TITLE = 0x754;
    internal const uint IDS_CARGO = 0x755;
    internal const uint IDS_ACCEPT_TRADE = 0x756;
    internal const uint IDS_GIVE = 0x757;
    internal const uint IDS_TAKE = 0x758;
    internal const uint IDS_ACCEPTED = 0x759;
    internal const uint IDS_NOT_ACCEPTED = 0x75A;

    internal static uint InsufficientCargoSpaceLine_line;
    internal static bool InsufficientCargoSpaceLine_line_guard;

    internal static uint InsufficientCargoSpaceLine()
    {
        if (!InsufficientCargoSpaceLine_line_guard)
        {
            InsufficientCargoSpaceLine_line = CreateID("insufficient_cargo_space");
            InsufficientCargoSpaceLine_line_guard = true;
        }
        return InsufficientCargoSpaceLine_line;
    }

    internal static bool cursorShown = true;
    internal static float cursorTime = 0.0f;
    internal static int controlCount = 0;

    public partial class ControlName
    {
        public ControlName(string? kind)
        {
            text = $"{kind}-{controlCount:D6}";
            controlCount++;
        }

        public new string? ToString()
        {
            return text;
        }

        public string text = "";
    }

    internal static void GetItemArt(EquipDesc item, ref CacheString model, ref CacheString material, ref uint idsName, ref uint idsInfo, bool shop)
    {
        GoodInfo? good = GoodList.find_by_archetype(item.get_arch_id());
        model.clear();
        material.clear();
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
        if (good != null)
        {
            if (good.itemIcon.value != null && !shop)
                model = good.itemIcon;
            else
            {
                model = good.shopArchetype;
                if (good.materialLibrary.value != null)
                    material = good.materialLibrary;
                else if (equipment != null)
                {
                    Archetype_Client.CliRoot? cli = (Archetype_Client.CliRoot?)equipment.cliObj;
                    if (cli != null && cli.materialLibs.Count != 0)
                        material = cli.materialLibs[0].file;
                }
            }
            idsName = (uint)good.idsName;
            idsInfo = (uint)good.idsInfo;
        }
        else if (equipment != null)
        {
            model = equipment.archName;
            Archetype_Client.CliRoot? cli = (Archetype_Client.CliRoot?)equipment.cliObj;
            if (cli != null && cli.materialLibs.Count != 0)
                material = cli.materialLibs[0].file;
            idsName = equipment.idsName;
            idsInfo = equipment.idsInfo;
        }
    }

    internal static void BlinkCursor(TextControl? text)
    {
        cursorTime += (float)Timing_GetDelta();
        if (cursorTime > 0.5f)
        {
            cursorTime = 0.0f;
            cursorShown = !cursorShown;
        }
        string? str = text!.get_text();
        int last = str!.Length - 1;
        if (last >= 0 && (str[last] == '|') != cursorShown)
        {
            WString s = new();
            if (cursorShown)
            {
                s.CopyFrom(str);
                s.append("|");
            }
            else
                s.assign(str, (uint)last);
            text.set_text(s.ToString());
            s.Delete();
        }
    }

    internal static void DrawCargoFill(StaticControl? bar, double fill)
    {
        if (fill > 1.0)
            fill = 1.0;
        bar!.customColors = true;
        ref readonly WinSize size = ref bar.size;
        float x = (float)(size.x * fill * 2.0 - size.x);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        Transform transform = EngineHost.Engine.GetTransform(bar.@object.instance);
        glWorldTransform(null, transform);
        glDisable(GL_TEXTURE_2D);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        glColor4ub(0, 0, 0, 10);
        glBegin(GL_QUADS);
        glVertex3f(size.x, size.y, 0.0f);
        glVertex3f(size.x, -size.y, 0.0f);
        glVertex3f(x, -size.y, 0.0f);
        glVertex3f(x, size.y, 0.0f);
        glEnd();
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        RenderHost.Renderer.RenderInstance(interfaceCamera, bar.@object.instance, 1.0f, 0, null, null);
        glDisable(GL_BLEND);
    }
}
