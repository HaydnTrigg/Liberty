
namespace Liberty.Client;
using static Liberty.Client.NN_Inventory_cpp;

public partial class NN_Dealer : NN_Inventory
{
    public NN_Inventory? partner;
    public int mode;
    public uint package;
    public int unknown980;
    public bool unknown984;
    public int quantity;
    public bool tradeInPending;
    public float reputation;
    public WinControl? welcomeText;
    public WinControl? welcomeLine;
    public WinControl? welcomeHelp;
    public WinControl? buyText;
    public WinControl? buyArrow;
    public WinControl? sellText;
    public WinControl? sellArrow;
    public WinControl? tradeButton;
    public WinControl? quantityPrompt;
    public WinControl? quantitySlider;
    public WinControl? quantityText;
    public WinControl? quantityPrice;
    public WinControl? quantityTotal;
    public WinControl? quantityTotalText;
    public WinControl? quantityEdit;
    public WinControl? transferQuantity;
    public WinControl? messageText;
    public WinControl? plusMinus;
    public WinControl? continueButton;
    public WinControl? continueText;
    public WinControl? shipBuyProblem;
    public WinControl? backButton;
    public WinControl? shipPrice;
    public bool noneChosen;
    public int hullPrice;
    public int tradeInValue;
}

public partial class NN_Inventory
{
    public NN_Inventory()
    {
        reset();
    }

    protected override void Destruct()
    {
        if (dealer != null)
        {
            Win3D_SetParent(dealer, null);
            Win3D_Destroy(dealer);
            dealer = null;
            NavBar_RestoreEntries();
        }
        NeuroNet_SetWindowPosition(USER_INVENTORY, new Vector(0.0f, 0.076f, -1.288f));
        openingEquipment.Delete();
        items.Delete();
        base.Destruct();
    }

    public void reset()
    {
        first = 0;
        count = unchecked((uint)(-1));
        selected = -1;
        hoverRow = -1;
        selectedItem = null;
        scrollBar = null;
        cash = null;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i] = null;
        }
        jettisonButton = null;
        infoBackground = null;
        infoName = null;
        info = null;
        for (int i = 0; i < infoCard.Length; i++)
        {
            infoCard[i] = null;
        }
        emptyCargoBar = null;
        selectedCargoBar = null;
        fullCargoBar = null;
        closeButton = null;
        for (int i = 0; i < ROWS; i++)
        {
            rowNames[i] = null;
            rowViews[i] = null;
            rowPrices[i] = null;
            rowCounts[i] = null;
            rowButtons[i] = null;
            rowMeshes[i] = null;
            rowDeals[i] = null;
            rowMissionTexts[i] = null;
            rowDamage[i] = null;
            rowMountToggles[i] = null;
        }
        equipmentVersion = -1;
        collisionGroupsVersion = -1;
        unknown4E1 = false;
        unknown4E2 = false;
        unknown4E3 = false;
        unknown4E4 = false;
        nothingTraded = false;
        showShip = false;
        chosenTradable = false;
        refresh = false;
        isDealer = false;
        unknown4F0 = 0;
        dealer = null;
        unknown904 = 0;
        onClose = null;
        for (int i = 0; i < transfer.Length; i++)
        {
            transfer[i] = null;
        }
        chosenPrice = 0;
        chosenCount = 0;
        pendingVolume = 0;
        chosenArch = 0;
        cargoLabel = null;
        jettisonTimer = 0.0f;
        unknown918 = 0;
        facts = null;
        stats = null;
        values = null;
        for (int i = 0; i < jettisonDialog.Length; i++)
        {
            jettisonDialog[i] = null;
        }
        jettisonCount = 1;
        jettisonMax = 1;
        infoTitle = null;
        chooseID = SUBOBJ_ID_NONE;
        boughtMountable = false;
        traded = false;
        boughtCargo = false;
        boughtCargoListed = false;
        shownArch = 0;
        shownIds = 0;
        tradeRouteButton = null;
        tradeRouteText = null;
    }

    public virtual void create_controls()
    {
        string name;
        bool showTabs = true;
        bool commodityTab = true;
        Vector origin = new Vector(0.0f, 0.0f, 0.0f);
        Vector tabOrigin = new Vector(0.0f, 0.0f, 0.0f);
        bool alone = false;
        float priceOffset = 0.025f;
        if (dealer != null)
        {
            set_model("Interface\\NeuroNet\\Inventory\\INV_biginforcard.cmp", null);
            size = new WinSize(0.66f, 0.397f, 0.0f);
            mouseAreaOffset = new Vector(0.64f, -0.398f, 0.0f);
            if (dealer.mode == DEALER_COMMODITIES)
            {
                commodityTab = showTabs = false;
                priceOffset = 0.0f;
            }
            else if (dealer.mode == DEALER_EQUIPMENT)
                commodityTab = false;
        }
        else if (!isDealer)
        {
            set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
            closeButton = create_button_control("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, true,
                false, false, (int)IDS_CLOSE, 0, 0);
            size.set(@object);
            origin = new Vector(-0.43f, 0.258f, 0.0f);
            tabOrigin = new Vector(-0.43f, 0.244f, 0.0f);
            alone = true;
        }
        if (Player_GetShipArch() == 0 && dealer == null)
            commodityTab = showTabs = false;

        if (alone)
            create_text("PlayerTitle", "PageHeader", new Vector(-0.42f, 0.261f, 0.0f), null, 0.839f, 0.03f, 1.65f, 0x213F, 1,
                0, true);
        else
            create_text("PlayerTitle", "PageHeader", origin + new Vector(0.219f, -0.039f, 0.0f), null, 0.394f, 0.03f, 1.65f,
                0x213F, 1, 0, false);
        create_text("PlayerCash", "SubHeader", origin + new Vector(0.219f, -0.072f, 0.0f), null, 0.394f, 0.03f, 1.4f, 0, 1,
            0, false);

        for (int i = 0; i < ROWS; i++)
        {
            int row = i + 1;
            float y = i * -0.068f;
            name = CFormat.Sprintf("ItemButton%d", row);
            create_button(name, "ui_item_select", origin + new Vector(0.067f, y - 0.131f, 0.0f), new Vector(0.035f, 0.0335f, 0.0f),
                false, false, 0, 0, 0);
            name = CFormat.Sprintf("ItemView0%d", row);
            create_button(name, "ui_item_select", origin + new Vector(0.248f, y - 0.131f, 0.0f), new Vector(0.138f, 0.034f, 0.0f),
                false, false, 0, 0, 0);
            name = CFormat.Sprintf("ItemMesh%d", row);
            create_static(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", origin + new Vector(0.067f, y - 0.131f, 0.0f),
                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, true, 0x50, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            name = CFormat.Sprintf("ItemName0%d", row);
            create_text(name, "ItemName", origin + new Vector(0.256f, y - 0.118f, 0.0f), null, 0.27f, 0.04f, 1.5f, 0, 0, 0,
                false);
            name = CFormat.Sprintf("ItemQuantity0%d", row);
            create_text(name, "ItemName", origin + new Vector(0.171f, y - 0.148f, 0.0f), null, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF,
                false);
            name = CFormat.Sprintf("EquipToggle%d", row);
            create_toggle_button(name, "Interface\\neuronet\\inventory\\unmount.3db",
                "Interface\\neuronet\\inventory\\mount.3db", null, null, origin + new Vector(0.047f, y - 0.11f, 0.001f),
                null, new Vector(0.012f, 0.012f, 0.0f), false, false, false, false, 0x426, 0x425);
            name = CFormat.Sprintf("ItemDamage%d", row);
            create_cargobar(name, "", origin + new Vector(0.067f, y - 0.158f, 0.001f), null, new Vector(0.03f, 0.003f, 0.0f),
                true, 0x43C, colorGreen, colorGreen);
            name = CFormat.Sprintf("ItemPrice0%d", row);
            create_text(name, "ItemName", origin + new Vector(priceOffset + 0.293f, y - 0.152f, 0.0f), null, 0.12f, 0.04f,
                1.5f, 0xBD4, 2, 0xBD4, false);
            if (dealer != null && dealer.mode == DEALER_COMMODITIES)
            {
                name = CFormat.Sprintf("ItemGoodDeal0%d", row);
                create_static(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                    origin + new Vector(0.365f, y - 0.148f, 0.001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                    true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
            }
            name = CFormat.Sprintf("CargoMissionText%d", row);
            rowMissionTexts[i] = create_text(name, "ItemName", origin + new Vector(0.183f, y - 0.131f, 0.0f), null, 0.17f,
                0.04f, 1.5f, 0, 2, 0, true);
        }
        if (alone)
            create_rich_text("InfoCard_Info", 0.36f, 0.31f, new Vector(0.027f, 0.151f, 0.0f), true);
        create_scroll("Inventory_Scroll", origin + new Vector(0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, ROWS, ROWS, false);

        if (showTabs)
        {
            create_button_control("Filter_Weapons", "Interface\\NeuroNet\\Inventory\\weaponsicon.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.226f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, true, false, false, 0x2135, 0, 0);
            create_button_control("Filter_Ammo", "Interface\\NeuroNet\\Inventory\\ammo.3db", null, "ui_filter_select",
                null, tabOrigin + new Vector(0.26f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f), false, true, false,
                false, 0x214A, 0, 0);
            create_button_control("Filter_Equipment", "Interface\\NeuroNet\\Inventory\\equipmenticon.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.294f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, true, false, false, 0x2142, 0, 0);
            create_button_control("Filter_CargoBay", "Interface\\NeuroNet\\Inventory\\cargobay.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.33f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, true, false, false, 0x2141, 0, 0);
        }
        if (commodityTab)
            create_button_control("Filter_Commodity", "Interface\\NeuroNet\\Inventory\\commodities.3db", null,
                "ui_filter_select", null, tabOrigin + new Vector(0.364f, -0.463f, 0.0f), null, new Vector(0.017f, 0.017f, 0.0f),
                false, true, false, false, 0x2138, 0, 0);
        if (alone)
        {
            tradeRouteButton = create_button("TradeRouteButton", "ui_item_select", origin + new Vector(0.641f, -0.455f, 0.0f),
                new Vector(0.146f, 0.026f, 0.0f), false, false, 0x3D4, 0, 0);
            tradeRouteText = create_text("TradeRouteText", "ButtonText", origin + new Vector(0.54f, -0.433f, 0.0f), null,
                0.201f, 0.06f, 1.6f, 0x3DC, 1, 0, true);
        }

        if (Player_GetShipArch() != 0)
        {
            Vector barPosition = tabOrigin + new Vector(0.0984f, -0.453f, 0.0f);
            fullCargoBar = create_static("Full_Cargobar", "Interface\\NeuroNet\\Inventory\\cargofull.3db", barPosition,
                null, new Vector(0.06f, 0.014f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            fullCargoBar!.toolTip = 0x43B;
            emptyCargoBar = create_static("Empty_Cargobar", "Interface\\NeuroNet\\Inventory\\cargoempty.3db", barPosition,
                null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            emptyCargoBar!.handle_message(WIN_HIDE, 1, 0);
            selectedCargoBar = create_static("SelectedCargobar", "Interface\\NeuroNet\\Inventory\\cargoselected.3db",
                barPosition, null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            selectedCargoBar!.handle_message(WIN_HIDE, 1, 0);
            cargoLabel = create_text("CargoLabel", "Normal", tabOrigin + new Vector(0.166f, -0.489f, 0.0f), null, 0.26f, 0.06f,
                1.5f, 0x43B, 0, 0, false);
        }
        create_ship_view("ShipView_Control", new Vector(0.0f, 0.0f, 0.0f), origin + new Vector(0.25f, -0.245f, 0.0f),
            new Vector(0.0f, 0.0f, 0.0f), new Vector(0.13f, -0.147f, 0.0f), null, false, false, colorLightBlueAlpha,
            new RGBA(0xFF, 0xFF, 0xFF, 0xFF))!.hide();
        if (Player_GetShipArch() != 0)
        {
            if (alone)
                infoTitle = create_text("Infocard_Title", "SubHeader", new Vector(0.027f, 0.202f, 0.0f), null, 0.364f, 0.016f,
                    1.4f, 0x387, 1, 0, true);
            else if (dealer != null && dealer.mode != DEALER_COMMODITIES)
                create_button_control("ShipView_Info", "Interface\\NeuroNet\\Inventory\\question.3db", null,
                    "ui_open_infocard", null, new Vector(0.478f, -0.424f, 0.388f), null, new Vector(0.012f, 0.012f, 0.0f), false,
                    true, false, false, 0xBC4, 0, 0);
        }
        if (locationController.@base != 0)
            return;

        create_button_control("JettisonButton", "Interface\\NeuroNet\\Inventory\\INV_dump.3db", null, "ui_item_select",
            null, origin + new Vector(0.42f, -0.076f, 0.0f), null, new Vector(0.014f, 0.014f, 0.0f), false, true, false, false,
            0xBC6, 0, 0);
        jettisonDialog[0] = create_text("Inv_Jettison_Title", "SubHeader", origin + new Vector(0.62f, -0.121f, 0.0f), null,
            0.26f, 0.016f, 1.4f, 0x638, 1, 0, false);
        UIScroll? slider = create_scroll("JettisonQuantitySlider", origin + new Vector(0.494f, -0.182f, 0.0f), 0.253f, 0.019f,
            0, ROWS, 1, true);
        jettisonDialog[1] = slider;
        slider!.discrete = true;
        slider.page = 1.0f;
        jettisonDialog[2] = create_text("JettisonQuantityText", "Normal", origin + new Vector(0.706f, -0.258f, 0.0f), null,
            0.384f, 0.06f, 1.6f, 0x47A, 0, 0, false);
        jettisonDialog[3] = create_edit("JettisonQuantityEdit", "Normal", origin + new Vector(0.864f, -0.258f, 0.0f), null,
            0.384f, 0.06f, 1.6f, 0, 0, 0);
        jettisonDialog[3]!.handle_message(EDIT_SET_ACTIVE, 1, 8);
        jettisonDialog[3]!.handle_message(EDIT_SET_DIGITS, 1, 0);
        jettisonDialog[4] = create_button("JettisonCancelButton", "ui_item_select", origin + new Vector(0.621f, -0.319f, 0.0f),
            new Vector(0.104f, 0.026f, 0.0f), false, false, 0x639, 0, 0);
        jettisonDialog[5] = create_text("JettisonCancelText", "ButtonText", origin + new Vector(0.52f, -0.297f, 0.0f), null,
            0.201f, 0.06f, 1.6f, (int)IDS_CANCEL, 1, 0, true);
        jettisonDialog[6] = create_button("JettisonAcceptButton", "ui_item_select", origin + new Vector(0.621f, -0.391f, 0.0f),
            new Vector(0.104f, 0.026f, 0.0f), false, false, 0x63A, 0, 0);
        jettisonDialog[7] = create_text("JettisonAcceptText", "ButtonText", origin + new Vector(0.52f, -0.369f, 0.0f), null,
            0.201f, 0.06f, 1.6f, 0x2146, 1, 0, true);
        jettisonCount = 1;
        jettisonMax = 100;
        show_jettison_dialog(false);
    }

    public void deselect()
    {
        selected = -1;
        selectedItem = null;
        items.show(null, false, INVENTORY_NOT_TRADED);
        show_jettison_dialog(false);
        if (dealer != null)
        {
            dealer.shownArch = 0;
            dealer.shownIds = 0;
        }
    }

    public void show_jettison_dialog(bool show)
    {
        if (jettisonDialog[0] == null)
            return;

        foreach (WinControl? control in jettisonDialog)
        {
            if (show)
                control!.show();
            else
                control!.hide();
        }
        if (info != null && infoTitle != null)
        {
            if (show)
            {
                info.hide();
                infoTitle.hide();
            }
            else
            {
                info.show();
                infoTitle.show();
            }
        }
    }

    public virtual bool is_scanner()
    {
        return false;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_HUD) == 0 || refresh)
            return;

        int hover = -1;
        if (hoverRow >= 0)
        {
            hover = (int)((uint)hoverRow - first);
            if (hover < 0 || hover >= ROWS)
                hover = -1;
        }
        int shown = -1;
        if (selected >= 0)
        {
            shown = (int)((uint)selected - first);
            if (shown < 0 || shown >= ROWS)
                shown = -1;
        }
        for (Win3D? window = child; window != null; window = window.next)
        {
            window.zOrder = 0;
            if (hover >= 0)
            {
                WinControl? control = window.as_control();
                if (control == rowButtons[hover] || control == rowViews[hover] || control == rowDamage[hover] ||
                    control == rowMountToggles[hover] || control == rowMeshes[hover])
                    window.zOrder = 1;
            }
            if (shown >= 0)
            {
                WinControl? control = window.as_control();
                if (control == rowButtons[shown] || control == rowViews[shown] || control == rowDamage[shown] ||
                    control == rowMountToggles[shown] || control == rowMeshes[shown])
                    window.zOrder = 2;
            }
        }
        WireButtonControl?[] wires = new WireButtonControl?[ROWS];
        for (int i = 0; i < ROWS; i++)
            wires[i] = (WireButtonControl?)rowButtons[i];
        WireControls_ShareSides(wires, ROWS);
        for (int i = 0; i < ROWS; i++)
            wires[i] = (WireButtonControl?)rowViews[i];
        WireControls_ShareSides(wires, ROWS);
        base.draw();

        if (emptyCargoBar == null || fullCargoBar == null || selectedCargoBar == null)
            return;

        int freed = 0;
        if (pendingVolume == 0 && dealer != null && dealer.chosenArch != 0)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(dealer.chosenArch);
            if (arch != null)
            {
                if (selected != -1)
                {
                    pendingVolume = FloatToInt(dealer.quantity * arch.volume);
                    if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
                    {
                        EquipDesc? item = get_selected_item();
                        if (isDealer || (item != null && item.is_equipped()))
                            pendingVolume = 0;
                    }
                }
                else
                {
                    pendingVolume = 0;
                    if (freeHardpoint.value.Length == 0)
                        freed = FloatToInt(dealer.quantity * arch.volume);
                    if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
                        freed = 0;
                }
            }
        }

        float capacity = 0.0f, used = 0.0f;
        items.get_cargo(ref capacity, ref used);
        float freeShare = 0.0f;
        float taken = 0.0f;
        float given = 0.0f;
        if (capacity > 0.0f)
        {
            float scale = 1.0f / capacity;
            freeShare = (capacity - used) * scale;
            taken = pendingVolume * scale;
            given = freed * scale;
        }

        WinControl bar = fullCargoBar;
        WinSize size = bar.size;
        float width = size.x + size.x;
        float x = size.x - width * freeShare;
        if (pendingVolume > 0 || freed > 0)
        {
            float end;
            if (pendingVolume > 0)
            {
                if (taken < 0.025f)
                    taken = 0.025f;
                end = x - width * taken;
            }
            else
            {
                end = x;
                x = width * given + x;
            }
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
            glWorldTransform(null, new Transform(bar.transform.Orientation, bar.transform.Translation + bar.offset));
            glDisable(GL_TEXTURE_2D);
            glEnable(GL_BLEND);
            glBlendFunc(GL_ONE, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
            glColor4ub(0, 0, 0, 10);
            glBegin(GL_QUADS);
            glVertex3f(end, size.y, 0.001f);
            glVertex3f(end, -size.y, 0.001f);
            glVertex3f(-size.x, -size.y, 0.001f);
            glVertex3f(-size.x, size.y, 0.001f);
            glEnd();
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            bar = selectedCargoBar;
            ClientDALib.Renderer!.RenderInstance(interfaceCamera, bar.@object.instance, 1.0f, 0, null, null);
        }

        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        glWorldTransform(null, new Transform(bar.transform.Orientation, bar.transform.Translation + bar.offset));
        glDisable(GL_TEXTURE_2D);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        glColor4ub(0, 0, 0, 10);
        glBegin(GL_QUADS);
        glVertex3f(x, size.y, 0.001f);
        glVertex3f(x, -size.y, 0.001f);
        glVertex3f(-size.x, -size.y, 0.001f);
        glVertex3f(-size.x, size.y, 0.001f);
        glEnd();
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        ClientDALib.Renderer!.RenderInstance(interfaceCamera, emptyCargoBar.@object.instance, 1.0f, 0, null, null);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_HANDLES_TOOLTIP:
            {
                WinControl? control = arg1.Ref as WinControl;
                if (control == fullCargoBar)
                {
                    float capacity = 0.0f, used = 0.0f;
                    items.get_cargo(ref capacity, ref used);
                    string text = format;
                    LoadResourceString(0x49B, ref text, 255);
                    format = text;
                    buffer = CFormat.Swprintf(format, FloatToInt(capacity - used), FloatToInt(capacity));
                    using ToolTipInfo tip = new();
                    tip.text.assign(buffer);
                    tip.id = 0x43B;
                    tip.ids = 0x43B;
                    tip.pos = DALib.Engine.GetTransform(fullCargoBar!.@object.instance).Translation;
                    tip.offset = fullCargoBar.size;
                    tip.hasPos = true;
                    ToolTip_Request(tip);
                    return 1;
                }
                for (int i = 0; i < ROWS; i++)
                {
                    if (control != rowButtons[i])
                        continue;
                    if (rowMountToggles[i] == null || !rowMountToggles[i]!.visible || control!.toolTip == 0)
                        return 0;

                    global::System.Runtime.CompilerServices.StrongBox<int> state = new global::System.Runtime.CompilerServices.StrongBox<int>(0);
                    rowMountToggles[i]!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                    string neuroText = "";
                    string neuroBuffer = "";
                    LoadResourceString((uint)control.toolTip, ref neuroText, neuroNetBufferSize);
                    LoadResourceString(state.Value != 0 ? 0x52Au : 0x52Bu, ref neuroBuffer, neuroNetBufferSize);
                    neuroText += neuroBuffer;
                    using ToolTipInfo tip = new();
                    tip.text.assign(neuroText);
                    tip.ids = (uint)ToolTip_ObjectId(control);
                    tip.id = 0;
                    tip.pos = ((WireButtonControl)control).center.Translation;
                    tip.offset = rowButtons[i]!.size;
                    tip.hasPos = true;
                    ToolTip_Request(tip);
                    return 1;
                }
                return 0;
            }

            case WIN_MOUSE_LEAVE:
            case WIN_MOUSE_ENTER:
            {
                WinControl? control = arg1.Ref as WinControl;
                for (int i = 0; i < ROWS; i++)
                {
                    if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i] ||
                        control == rowDamage[i] || control == rowMountToggles[i])
                    {
                        if (message == WIN_MOUSE_ENTER)
                            hoverRow = (int)(first + (uint)i);
                        else if (hoverRow == (int)first + i)
                            hoverRow = -1;
                        if (control != rowButtons[i])
                            rowButtons[i]!.handle_message(message, 0, 0);
                        if (control != rowViews[i])
                            rowViews[i]!.handle_message(message, 0, 0);
                        break;
                    }
                }
                break;
            }

            case INVENTORY_HARDPOINT_CHOSEN:
                select_hardpoint(items.view!.find_hardpoint(arg1.AsInt()));
                if (dealer != null)
                    dealer.deselect();
                break;

            case INVENTORY_HARDPOINT_DROPPED:
            {
                if (!Player_InBase())
                    break;
                CacheString hardpoint = new CacheString(arg1.AsObject<string>());
                if (dealer != null && dealer.get_selected_item() != null)
                {
                    EquipDesc? item2 = dealer.get_selected_item();
                    if (!ItemFitsHardpoint(items.view, hardpoint, item2))
                        break;
                    if (items.install(item2, hardpoint, 0, true))
                        dealer.items.remove(item2, 0);
                    deselect();
                    dealer.deselect();
                    break;
                }
                EquipDesc? item = get_selected_item();
                if (item == null || !ItemFitsHardpoint(items.view, hardpoint, item))
                    break;
                items.mount(item, hardpoint);
                if (dealer == null || dealer.mode != DEALER_SHIPS)
                    SendEquipment(items.equipment);
                deselect();
                break;
            }

            case INVENTORY_SHOW_PACKAGE:
                if (dealer != null)
                    dealer.show_package(arg1.AsUInt());
                break;

            case INVENTORY_SET_DEALER_MODE:
                if (dealer != null)
                {
                    dealer.mode = arg1.AsInt();
                    dealer.unknown980 = 1;
                }
                break;

            case INVENTORY_OPEN:
            {
                int mode = dealer != null ? dealer.mode : DEALER_NONE;
                if (dealer != null)
                {
                    unknown4E4 = true;
                    dealer.handle_command(WIN_COMMAND_SHOW, 0, 0);
                }
                nothingTraded = true;
                onCloseData = arg1;
                onClose = arg2.AsObject<InventoryCloseCallback>();
                switch (mode)
                {
                    case DEALER_COMMODITIES:
                        select_category(INVENTORY_COMMODITIES, true);
                        break;
                    case DEALER_SHIPS:
                    case DEALER_EQUIPMENT:
                        select_category(INVENTORY_WEAPONS, true);
                        break;
                }
                openingEquipment.CopyFrom(Player_GetEquipment()!);
                items.archID = Player_GetShipArch();
                items.set_ship(Player_GetEquipment(), true);
                if (dealer != null)
                {
                    for (int i = 0; i < 7; i++)
                        transfer[i] = dealer.transfer[i];
                }
                fill_list(items.equipment, true);
                if (parent != null)
                    KeyMap_SendEvent(USER_INVENTORY, false);
                break;
            }

            case EDIT_CHANGED:
            {
                string? text = arg1.AsObject<string>();
                if (text == null)
                {
                    jettisonDialog[1]!.handle_message(SCROLL_SET_POS, 1, 0);
                    break;
                }
                int number = 0;
                CFormat.Swscanf(text, "%d", out ScanValues scanned);
                scanned.Assign(0, ref number);
                if (number >= 1 && number <= jettisonMax)
                    jettisonCount = number;
                else if (number < 1)
                    jettisonCount = 1;
                else
                    jettisonCount = jettisonMax;
                buffer = CFormat.Swprintf("%d", jettisonCount);
                if (CRuntime.WcsICmp(text, buffer) != 0)
                    jettisonDialog[3]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                jettisonDialog[1]!.handle_message(SCROLL_SET_POS, jettisonCount, 0);
                break;
            }

            case SCROLL_CHANGED:
                if (arg1 == AsArg(scrollBar))
                {
                    first = arg2.AsUInt();
                    break;
                }
                if (arg1 != AsArg(jettisonDialog[1]))
                    break;
                jettisonCount = arg2.AsInt();
                if (jettisonCount < 0)
                    jettisonCount = 0;
                buffer = CFormat.Swprintf("%d", jettisonCount);
                jettisonDialog[3]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                break;

            case STATIC_CLICKED:
            case WIN_CLICKED:
            {
                WinControl? control = arg1.Ref as WinControl;
                if (control == closeButton)
                {
                    NeuroNet_CloseWindow();
                    return 1;
                }
                if (control == tradeRouteButton)
                {
                    if (tab == INVENTORY_COMMODITIES && selected != -1)
                    {
                        EquipDesc? item = get_selected_item();
                        if (item != null)
                        {
                            uint archID = item.get_arch_id();
                            NeuroNet_CloseWindow();
                            Win3D_CreateWindow("NN_CommodityByBase", "NN_CommodityByBase", null, archID);
                        }
                    }
                    return 1;
                }
                if (control == jettisonDialog[4])
                {
                    show_jettison_dialog(false);
                    return 1;
                }
                if (control == jettisonDialog[6])
                {
                    show_jettison_dialog(false);
                    JettisonChosen(this);
                    return 1;
                }

                for (int i = 0; i < ROWS; i++)
                {
                    if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i])
                    {
                        select_row(i);
                        showShip = false;
                        if (dealer != null)
                            dealer.deselect();
                        break;
                    }
                    if (control == rowMountToggles[i])
                    {
                        select_row(i);
                        global::System.Runtime.CompilerServices.StrongBox<int> state = new global::System.Runtime.CompilerServices.StrongBox<int>(0);
                        rowMountToggles[i]!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                        EquipDesc? item = get_selected_item();
                        if (item != null)
                            mount_item(item, state.Value);
                        break;
                    }
                }
                if (control == tabs[1])
                    select_category(INVENTORY_INTERNAL, true);
                else if (control == tabs[0])
                    select_category(INVENTORY_WEAPONS, true);
                else if (control == tabs[2])
                    select_category(INVENTORY_EQUIPMENT, true);
                else if (control == tabs[3])
                    select_category(INVENTORY_COMMODITIES, true);
                else if (control == tabs[4])
                    select_category(INVENTORY_AMMO, true);
                else if (control == jettisonButton)
                    jettison();
                else if (control == items.info)
                {
                    select_row(-1);
                    showShip = true;
                }
                break;
            }
        }

        if (dealer != null && dealer.mode == DEALER_SHIPS && dealer.items.view != null &&
            get_selected_item() != null)
        {
            EquipDesc? item = get_selected_item();
            dealer.deselect();
            dealer.items.view.set_type(item, true);
            dealer.items.view.select(items.view!.selected, false, item!.get_arch_id());
        }
        return 0;
    }

    public void close()
    {
        if (dealer != null && dealer.visible)
        {
            dealer.hide();
            dealer.mode = DEALER_NONE;
        }
        items.set_ship(Player_GetEquipment(), true);
        unknown4E3 = false;
        if (onClose != null)
        {
            onClose(nothingTraded, onCloseData);
            onClose = null;
        }
        Win3D_SetParent(this, null);
        Win3D_Destroy(this);
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            close();
            return true;
        }
        if (command == WIN_COMMAND_SHOW)
        {
            base.handle_command(command, arg1, arg2);
            if (dealer != null)
                dealer.show();
            update();
            if (dealer != null)
            {
                dealer.update();
                if (dealer.mode == DEALER_SHIPS)
                {
                    dealer.reset_trade_in();
                    update();
                    dealer.update();
                }
            }
            return true;
        }
        return base.handle_command(command, arg1, arg2);
    }

    public void transfer_equipment()
    {
        if (dealer == null)
            return;
        Archetype.Ship? ship = Archetype.GetShip(items.archID);
        if (ship == null)
            return;

        dealer.items.set_ship(Player_GetEquipment(), false);
        EquipDescList old = dealer.items.equipment;
        LocationMarket? market = null;
        if (locationController.@base > 0)
            market = locationController.get_market(locationController.@base);
        StdVector<PricedItem> priced = new();
        priced.reserve(old.equip.size());
        foreach (EquipDesc item in old.equip)
        {
            PricedItem entry = new() { id = item.id, price = 1e8f };
            if (market != null)
            {
                uint good = Arch2Good(item.get_arch_id());
                Archetype.AClassType type = Archetype.GetEquipment(item.get_arch_id())!.get_class_type();
                if (good == 0 || type == Archetype.AClassType.ENGINE || type == Archetype.AClassType.SCANNER || type == Archetype.AClassType.TRACTOR ||
                    type == Archetype.AClassType.POWER)
                {
                    entry.id = 0;
                    entry.price = 0.0f;
                }
                else
                {
                    entry.price = market.get_price(good);
                    if (entry.price == 0.0f)
                        entry.price = 1e8f;
                }
            }
            priced.push_back(entry);
        }
        Std.stable_sort(priced.begin(), priced.end(),
            (PricedItem a, PricedItem b) => a.price > b.price);

        foreach (PricedItem entry in priced)
        {
            if (entry.id == 0)
                continue;
            EquipDesc? item = old.find_equipment_item(entry.id);
            if (item == null)
                continue;

            CacheString hardpoint = new CacheString(items.view!.find_free_hardpoint(item, false));
            if (hardpoint.value.Length == 0)
                hardpoint = EquipDesc.CARGO_BAY_HP_NAME;
            int number = item.count;
            if (item.get_arch_id() == nanobotsID)
            {
                if (number > ship.nanobotLimit && ship.nanobotLimit >= 0)
                    number = ship.nanobotLimit;
            }
            else if (item.get_arch_id() == batteriesID)
            {
                if (number > ship.shieldBatteryLimit && ship.shieldBatteryLimit >= 0)
                    number = ship.shieldBatteryLimit;
            }
            if (items.install(item, hardpoint, number, false))
                dealer.items.remove(item, number);
            else if (item.count > 1)
            {
                float capacity = 0.0f, used = 0.0f;
                items.get_cargo(ref capacity, ref used);
                float volume = item.get_arch_id() != 0 ? GetArchVolume(item.get_arch_id()) : 0.0f;
                if (volume > 0.0f)
                {
                    int fit = FloatToInt((capacity - used) / volume);
                    if (fit > number)
                        fit = number;
                    if (fit > 0 && items.install(item, hardpoint, fit, false))
                        dealer.items.remove(item, fit);
                }
            }
        }
        dealer.selectedItem = null;
        deselect();
        dealer.deselect();
    }

    public override void update()
    {
        base.update();
        if (refresh)
        {
            find_controls();
            openMainButton!.destroy_background();
        }
        fill_list(items.equipment, true);
        if (Player_GetShipArch() == 0 && scrollBar != null)
            scrollBar.handle_message(SCROLL_SET_RANGE, 0, 0);
        if (jettisonTimer > 0.0f)
        {
            jettisonTimer -= (float)Timing_GetDelta();
            if (jettisonTimer < 0.0f)
                jettisonTimer = 0.0f;
        }
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        Win3D_SetParent(this, parent);
        Win3D_Open(this);
        closed = false;
        active = false;
        visible = false;
        refresh = true;
        return true;
    }

    public void find_controls()
    {
        refresh = false;
        create_controls();
        scrollBar = find_child("Inventory_Scroll");
        cash = find_child("PlayerCash");

        string name;
        for (int i = 0; i < ROWS; i++)
        {
            int row = i + 1;
            name = CFormat.Sprintf("ItemName0%d", row);
            rowNames[i] = find_child(name);
            name = CFormat.Sprintf("ItemView0%d", row);
            rowViews[i] = find_child(name);
            name = CFormat.Sprintf("ItemPrice0%d", row);
            rowPrices[i] = find_child(name);
            name = CFormat.Sprintf("ItemQuantity0%d", row);
            rowCounts[i] = find_child(name);
            name = CFormat.Sprintf("ItemButton%d", row);
            rowButtons[i] = find_child(name);
            name = CFormat.Sprintf("ItemMesh%d", row);
            rowMeshes[i] = find_child(name);
            name = CFormat.Sprintf("ItemGoodDeal0%d", row);
            rowDeals[i] = find_child(name);
            name = CFormat.Sprintf("ItemDamage%d", row);
            rowDamage[i] = find_child(name);
            name = CFormat.Sprintf("EquipToggle%d", row);
            rowMountToggles[i] = find_child(name);
        }
        for (int i = 0; i < ROWS; i++)
        {
            if (rowDeals[i] != null)
                rowDeals[i]!.pickOrder = 100;
            if (rowMissionTexts[i] != null)
                rowMissionTexts[i]!.pickOrder = 100;
            if (rowDamage[i] != null)
                rowDamage[i]!.handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
            if (rowMountToggles[i] != null)
            {
                rowMountToggles[i]!.pickOrder = 100;
                rowMountToggles[i]!.handle_message(WIN_SET_DRAW_DISABLED, 1, 0);
            }
            if (rowButtons[i] != null)
                rowButtons[i]!.handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);
        }

        infoBackground = find_child("InfoCard_Background");
        infoName = find_child("InfoCard_Name");
        info = (RichTextWin?)find_child("InfoCard_Info");
        infoCard[0] = find_child("InfoCard_Close");
        infoCard[1] = find_child("InfoCard_View");
        infoCard[2] = find_child("InfoCard_Scroll");
        if (infoCard[0] != null)
            infoCard[0]!.pickOrder = 100;
        if (infoCard[1] != null)
            ((ShipViewControl)infoCard[1]!).unknown518_7 = false;

        tabs[0] = find_child("Filter_Weapons");
        tabs[1] = find_child("Filter_CargoBay");
        tabs[2] = find_child("Filter_Equipment");
        tabs[3] = find_child("Filter_Commodity");
        tabs[4] = find_child("Filter_Ammo");

        items.info = find_child("ShipView_Info");
        items.toggle = find_child("ShipView_Toggle");
        items.hull = find_child("ShipView_DamageBar");
        items.name = (TextControl?)find_child("ShipView_Name");
        items.frame = find_child("Shipview_Frame");
        items.view = (ShipViewControl?)find_child("ShipView_Control");
        select_category(inventoryTab, true);
        jettisonButton = find_child("JettisonButton");

        items.archID = Player_GetShipArch();
        items.set_ship(Player_GetEquipment(), true);
        if (!isDealer)
            items.view!.list_hardpoints();
        fill_list(items.equipment, true);
        title = (TextControl?)find_child("PlayerTitle");
        if (!isDealer && dealer == null)
            showShip = true;
    }

    public void show_info(uint archID, int ids)
    {
        if (jettisonDialog[0] != null && jettisonDialog[0]!.visible)
            return;
        if (info == null && dealer != null)
            info = dealer.info;

        if (archID == 0)
        {
            shownArch = 0;
            unknown4E1 = false;
            if (ids == 0)
            {
                shownIds = 0;
                ForgetOtherInfo(this);
                return;
            }
            ForgetOtherInfo(this);
            if (shownIds == ids)
                return;
            shownIds = ids;
            RenderDisplayList list2 = InfocardText((uint)shownIds);
            if (facts != null)
            {
                facts.hide();
                stats!.hide();
                values!.hide();
                info!.show();
            }
            else if (infoTitle != null)
                infoTitle.handle_message(TEXT_SET_IDS, 0x388, 0);
            SetRichText(info, list2);
            return;
        }

        if (shownArch == archID)
            return;
        shownArch = archID;
        shownIds = 0;
        ForgetOtherInfo(this);

        uint titleIds = 0;
        uint textIds = 0;
        uint moreIds = 0;
        bool cargo = false;
        if (showShip)
        {
            Archetype.Ship? ship = Archetype.GetShip(archID);
            if (ship != null)
            {
                titleIds = ship.idsName;
                textIds = ship.idsInfo1;
                moreIds = ship.idsInfo;
                if ((isDealer || dealer != null) && facts != null)
                {
                    facts.show();
                    stats!.show();
                    values!.show();
                    info!.hide();
                    SetRichText(facts, InfocardText(ship.idsInfo1));
                    SetRichText(stats, InfocardText(ship.idsInfo2));
                    SetRichText(values, InfocardText(ship.idsInfo3));
                    return;
                }
            }
        }
        else
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(archID);
            GoodInfo? good = GoodList.find_by_archetype(archID);
            if (good != null)
            {
                Archetype.Gun? gun = null;
                Archetype.ShieldGenerator? shield = null;
                cargo = GetEquipmentHardpointType(archID, ref gun, ref shield) == (int)HP_CARGO;
                titleIds = (uint)good.idsName;
                textIds = (uint)good.idsInfo;
            }
            else if (arch != null)
            {
                titleIds = arch.idsName;
                textIds = arch.idsInfo;
            }
        }
        if (infoName != null)
            infoName.handle_message(TEXT_SET_IDS, titleIds, 0);
        if (info == null)
            return;

        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        if (textIds != 0)
            RichText_ReadInfocard(textIds, list);
        if (moreIds != 0)
            RichText_ReadInfocard(moreIds, list);

        bool panes = false;
        if (!showShip && facts != null)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(archID);
            if (arch != null)
            {
                switch (arch.get_class_type())
                {
                    case Archetype.AClassType.SHIELD_GENERATOR:
                    case Archetype.AClassType.THRUSTER:
                    case Archetype.AClassType.GUN:
                    case Archetype.AClassType.MINE_DROPPER:
                    case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
                    case Archetype.AClassType.REPAIR_KIT:
                    case Archetype.AClassType.SHIELD_BATTERY:
                    case Archetype.AClassType.MUNITION:
                    case Archetype.AClassType.MINE:
                    case Archetype.AClassType.COUNTER_MEASURE:
                        panes = true;
                        break;
                    default:
                        break;
                }
            }
        }

        if (panes)
        {
            facts!.show();
            stats!.show();
            values!.show();
            info.hide();
            SetRichText(facts, list);

            RenderDisplayList names = new();
            names.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_HEADING_STYLE)));
            RichText_ReadInfocard(0x6E1, names);
            RichText_Read("\n", 1, names, false);
            names.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
            AppendEquipmentStats(names, archID, true, false);
            SetRichText(stats, names);

            RenderDisplayList numbers = new();
            numbers.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
            RichText_Read("\n", 1, numbers, false);
            AppendEquipmentStats(numbers, archID, false, true);
            SetRichText(values, numbers);
        }
        else
        {
            if (facts != null)
            {
                facts.hide();
                stats!.hide();
                values!.hide();
                info.show();
            }
            else if (showShip)
                infoTitle?.handle_message(TEXT_SET_IDS, 0x387, 0);
            else
                infoTitle?.handle_message(TEXT_SET_IDS, 0x388, 0);
            if (cargo && (isDealer || dealer != null))
                NN_CommodityByBase_AppendBases(list, archID);
            else if (!showShip)
                AppendEquipmentStats(list, archID, true, true);
            SetRichText(info, list);
        }
    }

    public bool add_row(ref uint rows, uint archID, int category, int itemCount, int price, int health, bool mountable, bool mounted, bool noPrice, byte highlighted, int ids, int unused, bool showCount)
    {
        if (archID == 0 && ids == 0)
            return false;

        bool panel = (isDealer || dealer != null) && transfer[2] != null && transfer[3] != null &&
            transfer[4] != null && transfer[5] != null && transfer[6] != null;
        bool chosen = false;
        if (category != tab && category != -1)
            return chosen;

        chosen = rows == (uint)selected;
        if (!chosen)
            panel = false;
        if (archID == 0)
        {
            panel = false;
            if (chosen)
            {
                if (dealer == null)
                    chosenArch = 0;
                else
                    dealer.chosenArch = 0;
            }
        }
        else if (panel)
        {
            NN_Inventory keeper = dealer != null ? dealer : this;
            keeper.chosenCount = itemCount;
            keeper.chosenArch = archID;
            keeper.chosenPrice = price;
        }

        GoodInfo? good = null;
        if (archID != 0)
            good = GoodList.find_by_archetype(archID);
        if (good == null && ids == 0)
            return false;

        uint row = rows - first;
        if (row < (uint)ROWS)
        {
            if (rowNames[row] != null)
            {
                if (archID == 0)
                {
                    if (ids != 0)
                        rowNames[row]!.handle_message(TEXT_SET_IDS, 0x38A, 0);
                }
                else
                {
                    Archetype.Equipment? arch = Archetype.GetEquipment(archID);
                    if (arch != null)
                    {
                        int number = 0;
                        if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
                            number = GetHardpointClass(GetBestHardpointType(arch));
                        if (number == 0)
                        {
                            rowNames[row]!.handle_message(TEXT_SET_IDS, arch.idsName, 0);
                            if (panel)
                                transfer[3]!.handle_message(TEXT_SET_IDS, arch.idsName, 0);
                        }
                        else
                        {
                            string neuroText = "";
                            string neuroBuffer = "";
                            LoadResourceString(arch.idsName, ref neuroText, neuroNetBufferSize);
                            LoadResourceString(0x3DF, ref neuroBuffer, neuroNetBufferSize);
                            neuroText += neuroBuffer;
                            neuroBuffer = Text.Fit(CFormat.Swprintf("%d", number), neuroNetBufferSize - 1);
                            neuroText += neuroBuffer;
                            LoadResourceString(0x3E0, ref neuroBuffer, neuroNetBufferSize);
                            neuroText += neuroBuffer;
                            rowNames[row]!.handle_message(TEXT_SET_TEXT, AsArg(neuroText), 0);
                            if (panel)
                                transfer[3]!.handle_message(TEXT_SET_TEXT, AsArg(neuroText), 0);
                        }
                    }
                    else
                        rowNames[row]!.handle_message(TEXT_SET_IDS, 0, 0);
                }
                rowNames[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);
            }

            if (rowCounts[row] != null)
            {
                if (isDealer)
                {
                    if (((NN_Dealer)this).mode != DEALER_SHIPS)
                        itemCount = 0;
                    else if (good != null && !good.multiCount)
                        itemCount = 0;
                }
                if (itemCount > 0 || showCount)
                {
                    buffer = CFormat.Swprintf("%d", itemCount);
                    rowCounts[row]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                    rowCounts[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);
                    rowCounts[row]!.handle_message(WIN_HIDE, 0, 0);
                }
                else
                    rowCounts[row]!.handle_message(TEXT_SET_TEXT, AsArg(""), 0);
                if (tab == INVENTORY_INTERNAL)
                {
                    bool hideCount = !(archID == nanobotsID || archID == batteriesID || isDealer);
                    rowCounts[row]!.handle_message(WIN_HIDE, hideCount, 0);
                }
                if (ids != 0)
                {
                    rowCounts[row]!.handle_message(TEXT_SET_IDS, ids, 0);
                    rowCounts[row]!.handle_message(WIN_HIDE, 0, 0);
                    rowCounts[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);
                }
                else if (!isDealer && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
                    rowCounts[row]!.handle_message(WIN_HIDE, 1, 0);
            }

            if (rowPrices[row] != null)
            {
                if (price > 0 && !noPrice)
                {
                    string text = buffer;
                    FormatNumber(ref text, price, -1);
                    buffer = text;
                    rowPrices[row]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                    rowPrices[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);
                    if (panel)
                    {
                        transfer[5]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                        bool otherDealer;
                        if (isDealer)
                            otherDealer = ((NN_Dealer)this).mode != DEALER_COMMODITIES;
                        else
                            otherDealer = dealer != null && dealer.mode != DEALER_COMMODITIES;
                        if (otherDealer)
                            transfer[6]!.hide();
                        else
                            transfer[6]!.show();
                    }
                    if (rowDeals[row] != null)
                        rowDeals[row]!.handle_message(WIN_DISABLE, 0, 0);
                }
                else
                {
                    rowPrices[row]!.handle_message(TEXT_SET_TEXT, AsArg(""), 0);
                    if (rowDeals[row] != null)
                        rowDeals[row]!.handle_message(WIN_DISABLE, 1, 0);
                    if (panel)
                    {
                        transfer[5]!.handle_message(TEXT_SET_TEXT, AsArg(""), 0);
                        transfer[6]!.handle_message(WIN_DISABLE, 1, 0);
                    }
                }
            }
            if (rowMissionTexts[row] != null)
            {
                if (noPrice)
                    rowMissionTexts[row]!.handle_message(TEXT_SET_IDS, 0x576, 0);
                else
                    rowMissionTexts[row]!.handle_message(TEXT_SET_TEXT, AsArg(""), 0);
            }

            if (rowDamage[row] != null)
            {
                rowDamage[row]!.handle_message(CARGOBAR_SET_AMOUNT, 100, health);
                RGBA color = new RGBA();
                if (health >= 70)
                    color.set_rgba(0x4B, 0xC2, 0x30, 0xFF);
                else if (health >= 30)
                    color.set_rgba(0xF5, 0xEA, 0x26, 0xFF);
                else
                    color.set_rgba(0xFF, 0x26, 0x26, 0xFF);
                uint bits = (uint)(color.r | color.g << 8 | color.b << 16 | color.a << 24);
                rowDamage[row]!.handle_message(CARGOBAR_SET_COLOR, bits, 0);
                if (panel)
                {
                    transfer[4]!.handle_message(CARGOBAR_SET_AMOUNT, 100, health);
                    transfer[4]!.handle_message(CARGOBAR_SET_COLOR, bits, 0);
                }
            }

            if (rowMountToggles[row] != null)
            {
                if (archID == nanobotsID || archID == batteriesID)
                    mountable = false;
                else if (!mounted && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
                {
                    if (good == null || items.view!.find_free_hardpoint(good.goodID, false) == null)
                        mountable = false;
                }
                rowMountToggles[row]!.handle_message(WIN_HIDE, !mountable, 0);
                if (mountable)
                    rowMountToggles[row]!.handle_message(TOGGLE_SET_STATE, mounted ? 0 : 1, 0);
            }

            if (rowDeals[row] != null && good != null)
            {
                int deal = 0;
                int tip = 0;
                if (locationController.@base > 0)
                {
                    LocationMarket? market = locationController.get_market(locationController.@base);
                    if (dealer != null)
                    {
                        float value = market!.get_price(good.goodID);
                        if (value >= good.goodSellPrice)
                        {
                            tip = 0x41A;
                            deal = 0;
                        }
                        else if (value > good.badSellPrice)
                        {
                            tip = 0x41C;
                            deal = 2;
                        }
                        else
                        {
                            tip = 0x41B;
                            deal = 1;
                        }
                    }
                    else
                    {
                        float value = market!.get_price(Arch2Good(archID));
                        if (value <= good.goodBuyPrice)
                        {
                            tip = 0x417;
                            deal = 3;
                        }
                        else if (value < good.badBuyPrice)
                        {
                            tip = 0x419;
                            deal = 5;
                        }
                        else
                        {
                            tip = 0x418;
                            deal = 4;
                        }
                    }
                }
                rowDeals[row]!.handle_message(WIN_SET_MODEL, AsArg(dealIcons[deal]), 0);
                rowDeals[row]!.handle_message(WIN_SET_TOOLTIP, tip, 0);
                if (panel)
                {
                    transfer[6]!.handle_message(WIN_SET_TOOLTIP, tip, 0);
                    transfer[6]!.handle_message(WIN_SET_MODEL, AsArg(dealIcons[deal]), 0);
                }
            }
            if (rowViews[row] != null)
                rowViews[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);

            WinControl? mesh = rowMeshes[row];
            if (mesh != null && rowButtons[row] != null)
            {
                int tip = 0;
                if (good != null)
                {
                    mesh.userData1 = row;
                    string? icon = good.itemIcon.value;
                    if (icon != null)
                    {
                        mesh.handle_message(WIN_SET_MODEL, AsArg(icon), 0);
                        if (panel)
                            transfer[2]!.handle_message(WIN_SET_MODEL, AsArg(icon), 0);
                    }
                    tip = good.idsName;
                }
                else
                    mesh.handle_message(STATIC_SET_INSTANCE, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex, 0);
                mesh.handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0x10000);
                if (infoCard[1] != null)
                    infoCard[1]!.handle_message(WIN_SET_RENDER_FLAGS, 0, 0);
                mesh.handle_message(WIN_SET_SELECTED, chosen, 0);
                rowButtons[row]!.handle_message(WIN_SET_SELECTED, chosen, 0);
                rowButtons[row]!.handle_message(WIN_SET_TOOLTIP, tip, 0);
            }

            if (rowButtons[row] != null && rowViews[row] != null && rowNames[row] != null &&
                rowPrices[row] != null && rowCounts[row] != null)
            {
                bool grey = highlighted == 0 && !chosen;
                RGBA gray = new RGBA(0x80, 0x80, 0x80, 0xFF);
                rowButtons[row]!.handle_message(WIN_SET_COLOR, AsArg(gray), grey);
                rowViews[row]!.handle_message(WIN_SET_COLOR, AsArg(gray), grey);
                RGBA light = new RGBA(0xC0, 0xC0, 0xC0, 0xFF);
                rowPrices[row]!.handle_message(WIN_SET_COLOR, AsArg(light), grey);
                if (archID == 0)
                    grey = true;
                rowNames[row]!.handle_message(WIN_SET_COLOR, AsArg(light), grey);
                if (ids != 0)
                    grey = true;
                rowCounts[row]!.handle_message(WIN_SET_COLOR, AsArg(light), grey);
            }
        }
        ++rows;
        return chosen;
    }

    public void fill_list(EquipDescList? list, bool ownShip)
    {
        int mode = dealer != null ? dealer.mode : DEALER_NONE;
        if (ownShip && Player_GetShipArch() != 0)
        {
            if (equipmentVersion != Player_GetEquipmentVersion())
            {
                traded = false;
                equipmentVersion = Player_GetEquipmentVersion();
                if (items.view != null)
                    items.view.set_equipment(Player_GetEquipment());
                items.sort(Player_GetEquipment());
                selectedItem = null;
                if (dealer != null && dealer.mode == DEALER_EQUIPMENT && dealer.partner != null)
                    dealer.update_free_hardpoint();
                if (boughtMountable)
                {
                    boughtMountable = false;
                    if (items.view!.find_free_hardpoint(lastBought, false) == null && dealer != null)
                        dealer.deselect();
                }
                if (boughtCargo)
                {
                    boughtCargo = false;
                    boughtCargoListed = true;
                }
            }
            if (collisionGroupsVersion != Player_GetCollisionGroupsVersion())
            {
                collisionGroupsVersion = Player_GetCollisionGroupsVersion();
                Archetype.Ship? ship = Archetype.GetShip(items.archID);
                if (ship != null && items.view != null)
                {
                    items.view.set_equipment(null);
                    items.view.set_instance(-1, true);
                    items.view.set_ship(ship.archID.get_id(), true, true);
                }
                if (items.view != null)
                    items.view.set_equipment(Player_GetEquipment());
                items.sort(Player_GetEquipment());
                if (mode == DEALER_EQUIPMENT)
                {
                    ShipObject? @object = ShipObject_GetPlayer();
                    if (@object != null)
                    {
                        @object.set_equipment(items.equipment);
                        @object.load();
                    }
                }
            }
        }
        if (cash != null)
        {
            string number = buffer;
            FormatNumber(ref number, Player_GetCash(), (int)IDS_CREDITS_PREFIX);
            buffer = number;
            cash.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
        }

        uint rows = 0;
        EquipDesc? chosen = null;
        GoodInfo? chosenGood = null;
        EquipDesc? shown = null;
        LocationMarket? market = null;
        if (locationController.@base > 0)
            market = locationController.get_market(locationController.@base);
        bool shipMode = isDealer && ((NN_Dealer)this).mode == DEALER_SHIPS;
        int chosenRow = -1;
        int emptyGroup = -1;

        if (!isDealer)
        {
            int hardpoints = items.view!.get_hardpoint_count();
            for (int i = 0; i < hardpoints; i++)
            {
                ShipViewHardpoint? hardpoint = items.view.get_hardpoint(i);
                if (hardpoint == null)
                    continue;

                uint archID = 0;
                int price = 0;
                int health = 0;
                bool mountable = false;
                bool mounted = false;
                bool temporary = false;
                int category = hardpoint.kind == HARDPOINT_KIND_EQUIPMENT ? INVENTORY_EQUIPMENT : INVENTORY_WEAPONS;
                EquipDesc? item = list!.find_equipment_item((CacheString)hardpoint.name);
                GoodInfo? good = null;
                if (item != null)
                {
                    archID = item.get_arch_id();
                    temporary = item.get_temporary();
                    mountable = true;
                    mounted = true;
                    health = FloatToInt(item.status * 100.0f);
                    good = GoodList.find_by_archetype(archID);
                    if ((category == tab || shipMode) && rows == (uint)hoverRow && shown == null)
                        shown = item;
                    if (good != null && market != null)
                    {
                        int type = market.get_transaction_type(good.goodID);
                        if (type == 0 || type == 1)
                        {
                            price = FloatToInt(market.get_price(good.goodID) * item.get_status());
                            if (type == 0 && !good.multiCount && openingEquipment.find_equipment_item(item.get_id()) != null)
                                price = UsedPrice(price);
                        }
                    }
                    if (chooseID != SUBOBJ_ID_NONE && item.get_id() == chooseID)
                        chosenRow = (int)rows;
                }
                bool added = add_row(ref rows, archID, category, 1, price, health, mountable, mounted, temporary, 1,
                    hardpoint.ids, hardpoint.group, false);
                if (chosen == null && added)
                {
                    chosen = item;
                    chosenGood = good;
                    if (archID == 0)
                        emptyGroup = hardpoint.group;
                }
            }
        }

        foreach (EquipDesc item in list!.equip)
        {
            GoodInfo? good = GoodList.find_by_archetype(item.get_arch_id());
            int category = NN_Inventory_GetCategory(item.get_arch_id());
            int price = 0;
            if (good != null && market != null)
            {
                int type = market.get_transaction_type(good.goodID);
                if (type == 0 || type == 1)
                {
                    if (category == INVENTORY_COMMODITIES)
                        price = FloatToInt(market.get_price(good.goodID));
                    else
                        price = FloatToInt(market.get_price(good.goodID) * item.get_status());
                    if (type == 0 && category != INVENTORY_COMMODITIES && !good.multiCount &&
                        openingEquipment.find_equipment_item(item.get_id()) != null)
                        price = UsedPrice(price);
                    else if (shipMode && category != INVENTORY_COMMODITIES && !good.multiCount)
                    {
                        NN_Inventory? partner = ((NN_Dealer)this).partner;
                        if (partner != null && partner.openingEquipment.find_equipment_item(item.get_id()) != null)
                            price = UsedPrice(price);
                    }
                }
            }
            int health = FloatToInt(item.status * 100.0f);
            bool mountable = false;
            bool mounted = false;
            if (good != null && category != INVENTORY_AMMO && category != INVENTORY_COMMODITIES)
            {
                mountable = true;
                mounted = item.is_equipped();
            }
            if (shipMode)
                category = -1;

            bool added = false;
            if ((category != INVENTORY_WEAPONS && category != INVENTORY_EQUIPMENT) || !mounted)
            {
                if (chooseID != SUBOBJ_ID_NONE && item.get_id() == chooseID)
                    chosenRow = (int)rows;
                bool unusable = false;
                if (!mounted && !isDealer && good != null && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
                {
                    if (items.view!.find_free_hardpoint(good.goodID, true) == null)
                        unusable = true;
                }
                else if (tab == INVENTORY_AMMO)
                    unusable = !NN_Inventory_HasLauncherFor(list, item.get_arch_id());
                if ((category == tab || shipMode) && rows == (uint)hoverRow && shown == null)
                    shown = item;
                added = add_row(ref rows, item.get_arch_id(), category, item.get_count(), price, health, mountable, mounted,
                    item.get_temporary(), (byte)(!unusable ? 1 : 0), 0, 0, false);
            }
            if (chosen == null && added)
            {
                chosen = item;
                chosenGood = good;
            }
        }

        StdVector<uint> ammunition = new();
        foreach (EquipDesc item in list.equip)
        {
            uint ammo = GetLauncherAmmo(item.get_arch_id());
            if (ammo == 0 || list.find_matching_cargo(ammo, 0, 1.0f) != null)
                continue;
            if (Std.find<uint>(ammunition.data(), ammo) != ammunition.size())
                continue;
            if ((tab == INVENTORY_AMMO || shipMode) && rows == (uint)hoverRow && shown == null)
                shown = item;
            bool added = add_row(ref rows, ammo, INVENTORY_AMMO, 0, 0, 100, false, false, false, 0, 0, 0, true);
            ammunition.push_back(ammo);
            if (chosen == null && added)
            {
                ammoItem.set_arch_id(ammo);
                chosen = ammoItem;
                chosenGood = GoodList.find_by_archetype(ammo);
            }
        }

        chosenTradable = false;
        if (chosen != null && !chosen.is_equipped() && market != null)
        {
            int type = market.get_transaction_type(chosenGood!.goodID);
            if (type == 0 || type == 1)
                chosenTradable = true;
        }
        pendingVolume = 0;
        if (shown != null)
        {
            pendingVolume = FloatToInt(shown.get_cargo_space_occupied());
            if ((tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT) && (isDealer || shown.is_equipped()))
                pendingVolume = 0;
        }
        update_rows(rows);

        if (jettisonButton != null)
        {
            bool mounted = false;
            bool temporary = false;
            bool lootable = false;
            if (chosen != null)
            {
                mounted = chosen.is_equipped();
                temporary = chosen.get_temporary();
                Archetype.Equipment? arch = Archetype.GetEquipment(chosen.get_arch_id());
                if (arch != null)
                    lootable = arch.lootable;
            }
            jettisonButton.handle_message(WIN_DISABLE, selected == -1 || mounted || jettisonTimer > 0.0f || temporary ||
                !lootable || chosen == ammoItem, 0);
        }
        if (items.hull != null)
            items.hull.handle_message(CARGOBAR_SET_AMOUNT, 100, FloatToInt(Player_GetHullStatus() * 100.0f));

        if (rows != count)
        {
            selected = chosenRow;
            if (scrollBar != null)
                scrollBar.handle_message(SCROLL_SET_RANGE, 0, rows - 1);
            if (chosenRow != -1)
            {
                uint row = (uint)chosenRow;
                if (row > first + ROWS - 1)
                    first = row - (ROWS - 1);
                if (first > row)
                    first = row;
                if (scrollBar != null)
                    scrollBar.handle_message(SCROLL_SET_POS, first, 0);
            }
            if (first != 0 && first + ROWS > rows)
            {
                first = rows > (uint)ROWS ? rows - ROWS : 0;
                if (scrollBar != null)
                    scrollBar.handle_message(SCROLL_SET_POS, first, 0);
            }
            count = rows;
            fill_list(list, ownShip);
        }

        if (selected != -1 || (dealer != null && dealer.selected != -1))
        {
            showShip = false;
            if (dealer != null)
                dealer.showShip = false;
            if (isDealer)
                ((NN_Dealer)this).partner!.showShip = false;
        }
        if (!isDealer && dealer == null && selected == -1)
            showShip = true;
        if (showShip)
            show_info(items.archID, 0);
        else if (!shipMode && selected != -1)
        {
            if (emptyGroup != -1)
                show_info(0, emptyHardpointIds[emptyGroup]);
            else
                show_info(chosen != null ? chosen.get_arch_id() : 0, 0);
        }
        else if (selected == -1 && dealer != null && dealer.selected == -1)
        {
            if (dealer.mode == DEALER_SHIPS)
                show_info(0, 0x487);
            else
                clear_info();
        }
        chooseID = SUBOBJ_ID_NONE;
    }

    public void select_row(int row)
    {
        show_jettison_dialog(false);
        if (row == -1)
        {
            first = 0;
            if (scrollBar != null)
                scrollBar.handle_message(SCROLL_SET_POS, 0, 0);
        }
        bool bought = dealer == null || dealer.mode == DEALER_SHIPS || dealer.mode == DEALER_EQUIPMENT;
        selectedItem = null;
        selected = (int)first + row;
        if (dealer != null)
        {
            int number = 1;
            EquipDesc? item1 = get_selected_item();
            if (item1 != null)
                number = item1.count;
            if (number > 1)
                dealer.quantitySlider!.handle_message(SCROLL_SET_RANGE, 1, number);
            dealer.quantity = number;
            dealer.quantitySlider!.handle_message(SCROLL_SET_POS, number, 0);
            dealer.buffer = CFormat.Swprintf("%d", dealer.quantity);
            dealer.quantityEdit!.handle_message(TEXT_SET_TEXT, AsArg(dealer.buffer), 0);
        }
        EquipDesc? item = get_selected_item();
        items.show(item, bought, item != null ? NN_Inventory_GetCategory(item.get_arch_id()) : INVENTORY_NOT_TRADED);
        if (dealer != null)
        {
            dealer.deselect();
            dealer.shownArch = 0;
            dealer.shownIds = 0;
        }
    }

    public void select_hardpoint(string? name)
    {
        if (name == null)
            return;
        if (dealer != null && dealer.mode == DEALER_COMMODITIES)
            return;

        selected = 0;
        selectedItem = null;
        show_jettison_dialog(false);
        EquipDesc? item = get_selected_item();
        if (item != null && CRuntime.StrICmp(item.hardpoint, name) == 0)
        {
            bool bought = dealer == null || dealer.mode == DEALER_SHIPS || dealer.mode == DEALER_EQUIPMENT;
            items.show(item, bought, NN_Inventory_GetCategory(item.get_arch_id()));
            return;
        }

        uint oldFirst = first;
        EquipDesc? oldItem = item;
        int oldSelected = selected;
        int oldTab = tab;
        items.view!.get_types(name);
        if (items.view.has_kind(HARDPOINT_KIND_WEAPON))
            select_category(INVENTORY_WEAPONS, true);
        else if (items.view.has_kind(HARDPOINT_KIND_EQUIPMENT))
            select_category(INVENTORY_EQUIPMENT, true);
        else if (items.view.has_type((int)HP_CARGO))
            select_category(INVENTORY_INTERNAL, true);
        select_row(-1);
        first = 0;
        do
        {
            for (int i = 0; i < ROWS; i++)
            {
                select_row(i);
                item = get_selected_item();
                if (item != null && CRuntime.StrICmp(item.hardpoint, name) == 0)
                {
                    if (scrollBar != null)
                        scrollBar.handle_message(SCROLL_SET_POS, first, 0);
                    return;
                }
            }
            first++;
        }
        while (item != null);
        first = oldFirst;
        selected = oldSelected;
        selectedItem = oldItem;
        tab = oldTab;
    }

    public int get_category(EquipDesc? item)
    {
        if (item == null)
            return INVENTORY_NOT_TRADED;
        return NN_Inventory_GetCategory(item.get_arch_id());
    }

    public void update_tabs()
    {
        if (tabs[1] != null)
            tabs[1]!.handle_message(WIN_SET_SELECTED, tab == INVENTORY_INTERNAL, 0);
        if (tabs[0] != null)
            tabs[0]!.handle_message(WIN_SET_SELECTED, tab == INVENTORY_WEAPONS, 0);
        if (tabs[2] != null)
            tabs[2]!.handle_message(WIN_SET_SELECTED, tab == INVENTORY_EQUIPMENT, 0);
        if (tabs[3] != null)
            tabs[3]!.handle_message(WIN_SET_SELECTED, tab == INVENTORY_COMMODITIES, 0);
        if (tabs[4] != null)
            tabs[4]!.handle_message(WIN_SET_SELECTED, tab == INVENTORY_AMMO, 0);
    }

    public void jettison()
    {
        if (selected == -1 || unknown4E3)
            return;
        EquipDesc? item = get_selected_item();
        if (item == null || item.is_equipped())
            return;

        jettisonCount = 1;
        jettisonMax = item.count;
        if (jettisonMax == 1)
        {
            show_jettison_dialog(false);
            JettisonChosen(this);
        }
        else
        {
            show_jettison_dialog(true);
            jettisonDialog[1]!.handle_message(SCROLL_SET_RANGE, 1, jettisonMax);
            jettisonDialog[1]!.handle_message(SCROLL_SET_POS, jettisonCount, 0);
            buffer = CFormat.Swprintf("%d", jettisonCount);
            jettisonDialog[3]!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
        }
    }

    public EquipDesc? get_selected_item()
    {
        if (selected == -1)
        {
            selectedItem = null;
            return null;
        }
        if (selectedItem != null)
        {
            foreach (EquipDesc item in items.equipment.equip)
            {
                if (item == selectedItem)
                    return selectedItem;
            }
            selectedItem = null;
        }

        bool all = isDealer && ((NN_Dealer)this).mode == DEALER_SHIPS;
        int row = 0;
        if (!isDealer)
        {
            int hardpoints = items.view!.get_hardpoint_count();
            for (int i = 0; i < hardpoints; i++)
            {
                ShipViewHardpoint? hardpoint = items.view.get_hardpoint(i);
                if (hardpoint == null)
                    continue;
                int category = hardpoint.kind == HARDPOINT_KIND_EQUIPMENT ? INVENTORY_EQUIPMENT : INVENTORY_WEAPONS;
                if (all || category == tab)
                {
                    EquipDesc? item = items.equipment.find_equipment_item((CacheString)hardpoint.name);
                    if (row == selected)
                        return selectedItem = item;
                    row++;
                }
            }
        }
        foreach (EquipDesc item in items.equipment.equip)
        {
            int category = get_category(item);
            if (category == INVENTORY_NOT_TRADED || (!all && category != tab))
                continue;
            if (!item.is_equipped() || (tab != INVENTORY_WEAPONS && tab != INVENTORY_EQUIPMENT))
            {
                if (row == selected)
                    return selectedItem = item;
                row++;
            }
        }
        return selectedItem;
    }

    public void take_dealer_item()
    {
        if (dealer == null)
            return;
        EquipDesc? item = dealer.get_selected_item();
        if (item == null)
            return;
        int number = dealer.quantity;
        if (number == 0)
            return;

        item.make_internal();
        item.set_equipped(false);
        string? hardpoint = items.view!.find_free_hardpoint(item, false);
        if (hardpoint == null)
            hardpoint = EquipDesc.CARGO_BAY_HP_NAME.value;
        if (items.install(item, (CacheString)hardpoint, number, true))
            dealer.items.remove(item, number);
        selectedItem = null;
        dealer.selectedItem = null;
    }

    public void clear_info()
    {
        if (info != null && isDealer)
            ClearRichText(info);
        if (dealer != null && dealer.info != null)
            ClearRichText(dealer.info);
        if (facts != null)
        {
            ClearRichText(facts);
            ClearRichText(stats);
            ClearRichText(values);
        }
        shownArch = 0;
        if (dealer != null)
            dealer.shownArch = 0;
    }

    public void buy(uint amount)
    {
        if (amount == 0 || dealer == null)
            return;
        uint good = dealer.get_chosen_good();
        GoodInfo? goodInfo = GoodList.find_by_id(good);
        if (goodInfo == null)
            return;

        LocationMarket? market = locationController.get_market(locationController.@base);
        LocationMarketGood? stock = market!.find_good(good);
        if (stock != null && stock.count > 0)
        {
            if ((uint)stock.count < amount)
                amount = (uint)stock.count;
            stock.count -= (int)amount;
            market.buy(locationController.@base, good, amount);
            if (stock.count == 0 && facts != null)
                clear_info();

            uint arch = goodInfo.archID;
            bool carried = true;
            if (dealer.mode == DEALER_EQUIPMENT)
            {
                if (freeHardpoint.value.Length != 0)
                {
                    Player_ReqMountItem(arch, freeHardpoint, 1.0f);
                    carried = false;
                    if (FiresWithoutAmmo(arch))
                        weaponGroups.add_weapon(0, freeHardpoint.value);
                    Messaging_Say(VoiceLine("mounted"), false);
                    items.play_sound(arch);
                }
                else if (NN_Inventory_GetCategory(arch) != INVENTORY_INTERNAL || amount != 1 || arch == nanobotsID ||
                    arch == batteriesID || is_class_mounted(arch))
                {
                    Player_ReqAddCargo(arch, (int)amount, 1.0f);
                    Messaging_Say(VoiceLine("loaded_into_cargo_hold"), false);
                }
                else
                {
                    Player_ReqAddInternalItem(arch, 1.0f);
                    Messaging_Say(VoiceLine("mounted"), false);
                }
            }
            else
                Player_ReqAddCargo(arch, (int)amount, 1.0f);
            Player_ReqRemoveCash((int)((uint)get_price_with_ammo(stock.info.goodID) * amount));
            nothingTraded = false;
            traded = true;

            if (goodInfo.freeAmmoArchetype != 0 && goodInfo.freeAmmoCount > 0)
            {
                float volume = carried ? GetArchVolume(arch) : 0.0f;
                float ammoVolume = 0.0f;
                Archetype.Equipment? ammoArch = Archetype.GetEquipment(goodInfo.freeAmmoArchetype);
                int ammo = goodInfo.freeAmmoCount;
                uint ammoGood = Arch2Good(goodInfo.freeAmmoArchetype);
                LocationMarketGood? ammoStock = null;
                if (ammoArch != null)
                {
                    ammoVolume = ammoArch.volume;
                    ammoStock = market.find_good(ammoGood);
                    if (ammoStock == null || ammoStock.count <= 0)
                        ammo = 0;
                    else if (ammoStock.count < ammo)
                        ammo = ammoStock.count;
                }
                float space = Player_GetCargoCapacity() - Player_GetCargoSpaceOccupied() - amount * volume;
                int fit = ammo;
                if (ammoVolume != 0.0f)
                {
                    fit = FloatToInt(space / ammoVolume);
                    if (fit > ammo)
                        fit = ammo;
                }
                int room = MAX_PLAYER_AMMO;
                EquipDesc? held = items.equipment.find_matching_cargo(goodInfo.freeAmmoArchetype, 0, 1.0f);
                if (held != null)
                    room -= held.count;
                if (fit > room)
                    fit = room;
                if (fit > 0)
                {
                    if (ammoStock != null)
                    {
                        ammoStock.count -= fit;
                        market.buy(locationController.@base, ammoGood, (uint)fit);
                    }
                    Player_ReqAddCargo(goodInfo.freeAmmoArchetype, fit, 1.0f);
                }
            }
        }
        if (dealer.mode != DEALER_SHIPS)
        {
            lastBought = good;
            if (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT)
                boughtMountable = true;
            else
                boughtCargo = true;
        }
    }

    public void sell(uint amount)
    {
        if (amount == 0)
            return;
        EquipDesc? item = get_selected_item();
        if (item == null)
            return;

        if (tab == INVENTORY_WEAPONS)
            weaponGroups.remove_weapon(item.hardpoint.value);
        LocationMarket? market = locationController.get_market(locationController.@base);
        uint good = Arch2Good(item.get_arch_id());
        LocationMarketGood? marketGood = market!.find_good(good);
        if (marketGood != null)
        {
            uint held = (uint)item.count;
            if (held < amount)
                amount = held;
            marketGood.count += (int)amount;
            int paid;
            if (NN_Inventory_GetCategory(item.get_arch_id()) != INVENTORY_COMMODITIES &&
                !arch_is_combinable(item.get_arch_id()) && openingEquipment.find_equipment_item(item.get_id()) != null)
            {
                paid = (int)((uint)UsedPrice(FloatToInt(market.get_price(marketGood.info.goodID) * item.get_status())) * amount);
            }
            else
                paid = FloatToInt(market.get_price(marketGood.info.goodID) * amount);
            Player_ReqAddCash(paid);
            traded = true;
            market.sell(locationController.@base, good, amount);
            Player_ReqRemoveItem(item.get_id(), (int)amount);
            items.set_ship(Player_GetEquipment(), true);
            nothingTraded = false;
            if (amount == held && facts != null)
                clear_info();
        }
        NavBar_SetRepairDisabled(false);
    }

    public int get_price_with_ammo(uint good)
    {
        LocationMarket? market = locationController.get_market(locationController.@base);
        if (market == null)
            return 0;

        int price = FloatToInt(market.get_price(good));
        GoodInfo? goodInfo = GoodList.find_by_id(good);
        if (goodInfo != null && goodInfo.freeAmmoArchetype != 0 && goodInfo.freeAmmoCount > 0)
        {
            uint ammo = Arch2Good(goodInfo.freeAmmoArchetype);
            int ammoPrice = FloatToInt(market.get_price(ammo));
            int number = goodInfo.freeAmmoCount;
            LocationMarketGood? stock = market.find_good(ammo);
            if (stock == null || stock.count <= 0)
                number = 0;
            else if (stock.count < number)
                number = stock.count;

            InventoryItems ship = isDealer ? ((NN_Dealer)this).partner!.items : items;
            float volume = GetGoodVolume(good);
            float ammoVolume = GetGoodVolume(ammo);
            if (volume > 0.0f && ammoVolume > 0.0f)
            {
                float capacity = 0, used = 0;
                ship.get_cargo(ref capacity, ref used);
                int fit = FloatToInt((capacity - used - volume) / ammoVolume);
                if (fit < 0)
                    fit = 0;
                if (number > fit)
                    number = fit;
            }
            int room = MAX_PLAYER_AMMO;
            EquipDesc? held = ship.equipment.find_matching_cargo(goodInfo.freeAmmoArchetype, 0, 1.0f);
            if (held != null)
                room -= held.count;
            if (number > room)
                number = room;
            price += number * ammoPrice;
        }
        return price;
    }

    public void select_category(int category, bool dealerToo)
    {
        tab = category;
        if (dealer == null && !isDealer)
            inventoryTab = category;
        first = 0;
        selected = -1;
        update_tabs();
        show_jettison_dialog(false);
        deselect();
        if (scrollBar != null)
            scrollBar.handle_message(SCROLL_SET_POS, 0, 0);
        if (dealer != null && dealerToo && dealer.mode != DEALER_COMMODITIES)
        {
            dealer.select_category(tab, true);
            dealer.deselect();
        }
        if (items.view != null)
        {
            switch (category)
            {
                case INVENTORY_WEAPONS:
                    items.view.handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_WEAPON, 0);
                    break;
                case INVENTORY_EQUIPMENT:
                    items.view.handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_EQUIPMENT, 0);
                    break;
                case INVENTORY_AMMO:
                case INVENTORY_INTERNAL:
                case INVENTORY_COMMODITIES:
                case INVENTORY_NOT_TRADED:
                    items.view.handle_message(SHIPVIEW_SET_HARDPOINT_KIND, HARDPOINT_KIND_OTHER, 0);
                    break;
            }
        }
    }

    public void update_rows(uint rows)
    {
        bool tradeIn = isDealer && ((NN_Dealer)this).tradeInPending;
        for (int i = 0; i < ROWS; i++)
        {
            bool empty = first + (uint)i >= rows || tradeIn;
            bool noDealer = empty || (dealer != null && !dealer.visible);
            bool noTrade = true;
            if (dealer != null)
            {
                if (dealer.mode == DEALER_EQUIPMENT)
                {
                    if (tab != INVENTORY_COMMODITIES)
                        noTrade = false;
                }
                else if (dealer.mode == DEALER_COMMODITIES && tab == INVENTORY_COMMODITIES)
                    noTrade = false;
                if (dealer.mode == DEALER_SHIPS)
                    noTrade = false;
            }
            if (isDealer)
                noTrade = false;

            if (rowNames[i] != null)
                rowNames[i]!.handle_message(WIN_HIDE, empty, 0);
            if (rowPrices[i] != null)
                rowPrices[i]!.handle_message(WIN_HIDE, noDealer || noTrade, 0);
            if (rowCounts[i] != null && empty)
                rowCounts[i]!.handle_message(WIN_HIDE, 1, 0);
            if (rowDeals[i] != null)
                rowDeals[i]!.handle_message(WIN_HIDE, noDealer || noTrade, 0);
            if (rowDamage[i] != null)
                rowDamage[i]!.handle_message(WIN_HIDE, empty, 0);
            if (rowMissionTexts[i] != null)
                rowMissionTexts[i]!.handle_message(WIN_HIDE, empty, 0);
            if (rowMountToggles[i] != null)
            {
                if (empty || tab == INVENTORY_COMMODITIES || tab == INVENTORY_AMMO)
                    rowMountToggles[i]!.handle_message(WIN_HIDE, 1, 0);
                if (isDealer)
                {
                    if (((NN_Dealer)this).mode != DEALER_SHIPS)
                        rowMountToggles[i]!.handle_message(WIN_DISABLE, 1, 0);
                }
                else if (!Player_InBase())
                    rowMountToggles[i]!.handle_message(WIN_DISABLE, 1, 0);
            }
            if (rowViews[i] != null && rowButtons[i] != null && rowMeshes[i] != null)
            {
                rowButtons[i]!.handle_message(WIN_HIDE, 0, 0);
                rowMeshes[i]!.handle_message(WIN_HIDE, empty, 0);
                rowViews[i]!.handle_message(WIN_HIDE, 0, 0);
                rowViews[i]!.handle_message(WIN_DISABLE, empty, 0);
                rowButtons[i]!.handle_message(WIN_DISABLE, empty, 0);
                if (empty)
                {
                    rowViews[i]!.handle_message(WIN_SET_TOOLTIP, 0, 0);
                    rowButtons[i]!.handle_message(WIN_SET_TOOLTIP, 0, 0);
                }
            }
        }

        if (tradeRouteButton != null && tradeRouteText != null)
        {
            EquipDesc? item = get_selected_item();
            bool temporary = item != null && item.get_temporary();
            if (tab == INVENTORY_COMMODITIES && selected != -1 && !temporary && !is_scanner() &&
                (jettisonDialog[0] == null || !jettisonDialog[0]!.visible))
            {
                tradeRouteButton.show();
                tradeRouteText.show();
                return;
            }
            tradeRouteButton.hide();
            tradeRouteText.hide();
        }
    }

    public void mount_item(EquipDesc? item, int unmount)
    {
        int category = get_category(item);
        if (category != INVENTORY_WEAPONS && category != INVENTORY_EQUIPMENT)
        {
            bool request = dealer != null && dealer.mode == DEALER_EQUIPMENT;
            if (unmount == 0)
            {
                Archetype.Equipment? arch = Archetype.GetEquipment(item!.get_arch_id());
                if (arch != null)
                {
                    Archetype.AClassType type = arch.get_class_type();
                    foreach (EquipDesc other in items.equipment.equip)
                    {
                        if (other == item)
                            continue;
                        Archetype.Equipment? otherArch = Archetype.GetEquipment(other.get_arch_id());
                        if (otherArch == null || otherArch.get_class_type() != type)
                            continue;
                        if (request)
                            Player_ReqModifyItem(other.id, other.hardpoint, other.count, other.get_status(), false);
                        else
                            other.set_equipped(false);
                    }
                }
                if (request)
                    Player_ReqModifyItem(item.id, item.hardpoint, item.count, item.get_status(), true);
                else
                    item.set_equipped(true);
            }
            else if (request)
                Player_ReqModifyItem(item!.id, item.hardpoint, item.count, item.get_status(), false);
            else
                item!.set_equipped(false);
            return;
        }

        chooseID = item!.id;
        if (unmount != 0)
        {
            float volume = item.get_arch_id() != 0 ? GetArchVolume(item.get_arch_id()) : 0.0f;
            int number = item.count;
            if (number < 1)
                number = 1;
            float capacity = 0, used = 0;
            items.get_cargo(ref capacity, ref used);
            int need = FloatToInt(number * volume);
            if (need > 0 && need > FloatToInt(capacity - used))
            {
                Messaging_Say(VoiceLine("insufficient_cargo_space"), false);
                return;
            }
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_DETACH);
            if (category == INVENTORY_WEAPONS)
                weaponGroups.remove_weapon(item.hardpoint.value);
            item.make_internal();
            item.set_equipped(false);
        }
        else
        {
            string? hardpoint = items.view!.find_free_hardpoint(item, false);
            if (hardpoint == null)
            {
                Messaging_Say(VoiceLine("no_place_to_mount"), false);
                return;
            }
            item.set_hardpoint((CacheString)hardpoint);
            item.set_equipped(true);
            Messaging_Say(VoiceLine("mounted"), false);
            items.play_sound(item.get_arch_id());
            if (FiresWithoutAmmo(item.get_arch_id()))
                weaponGroups.add_weapon(0, hardpoint);
        }

        bool bought = dealer == null || dealer.mode == DEALER_SHIPS || dealer.mode == DEALER_EQUIPMENT;
        items.show(item, bought, NN_Inventory_GetCategory(item.get_arch_id()));
        if (dealer != null)
        {
            if (dealer.mode != DEALER_EQUIPMENT)
                items.update_view();
            else
                SendEquipment(items.equipment);
        }
        else if (unmount != 0 && isDealer)
        {
            if (((NN_Dealer)this).mode == DEALER_SHIPS)
                items.update_view();
        }
        else
            SendEquipment(items.equipment);
    }

    public bool is_class_mounted(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null)
            return false;

        Archetype.AClassType type = arch.get_class_type();
        foreach (EquipDesc item in items.equipment.equip)
        {
            Archetype.Equipment? other = Archetype.GetEquipment(item.get_arch_id());
            if (other != null && other.get_class_type() == type && item.is_equipped())
                return true;
        }
        return false;
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);
        if (dealer != null)
            dealer.move_to(position);
    }
}

public partial class NN_Dealer
{
    public NN_Dealer()
    {
        partner = null;
        mode = DEALER_COMMODITIES;
        package = 0;
        unknown980 = 1;
        unknown984 = false;
        quantity = 1;
        tradeInPending = false;
        welcomeText = null;
        welcomeLine = null;
        welcomeHelp = null;
        buyText = null;
        buyArrow = null;
        sellText = null;
        sellArrow = null;
        tradeButton = null;
        quantityPrompt = null;
        quantitySlider = null;
        quantityText = null;
        quantityPrice = null;
        quantityTotal = null;
        quantityTotalText = null;
        quantityEdit = null;
        transferQuantity = null;
        messageText = null;
        plusMinus = null;
        continueButton = null;
        continueText = null;
        shipBuyProblem = null;
        backButton = null;
        shipPrice = null;
        noneChosen = true;
        hullPrice = 0;
        tradeInValue = 0;
        isDealer = true;
        reputation = NN_Inventory_GetBaseFeeling();
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
            Player_ReqRankLevel();
        else
            Globals.g_pServer!.RequestPlayerStats(clientID);
    }

    public void show_message(uint ids, int value)
    {
        messageText!.handle_message(WIN_HIDE, 0, 0);
        buyText!.handle_message(WIN_HIDE, 1, 0);
        buyArrow!.handle_message(WIN_HIDE, 1, 0);
        sellText!.handle_message(WIN_HIDE, 1, 0);
        sellArrow!.handle_message(WIN_HIDE, 1, 0);
        tradeButton!.handle_message(WIN_HIDE, 1, 0);
        quantityPrompt!.handle_message(WIN_HIDE, 1, 0);
        quantitySlider!.handle_message(WIN_HIDE, 1, 0);
        quantityText!.handle_message(WIN_HIDE, 1, 0);
        quantityPrice!.handle_message(WIN_HIDE, 1, 0);
        quantityTotal!.handle_message(WIN_HIDE, 1, 0);
        transferPrice!.handle_message(WIN_HIDE, 1, 0);
        quantityTotalText!.handle_message(WIN_HIDE, 1, 0);
        quantityEdit!.handle_message(WIN_HIDE, 1, 0);
        plusMinus!.handle_message(WIN_HIDE, 1, 0);
        if (value == 0)
            messageText.handle_message(TEXT_SET_IDS, ids, 0);
        else
        {
            string pattern = "";
            LoadResourceString(ids, ref pattern, neuroNetBufferSize);
            string text = Text.Fit(CFormat.Swprintf(pattern, value), neuroNetBufferSize - 1);
            messageText.handle_message(TEXT_SET_TEXT, AsArg(text), 0);
        }
    }

    public override void update()
    {
        if (partner != null)
        {
            visible = partner.visible;
            if (partner.facts == null)
            {
                partner.facts = facts;
                partner.stats = stats;
                partner.values = values;
            }
        }
        update_Own();
        if (!active)
            return;

        switch (mode)
        {
            case DEALER_COMMODITIES:
            case DEALER_EQUIPMENT:
                list_goods();
                break;
            case DEALER_SHIPS:
            {
                fill_list(items.equipment, false);
                EquipDesc? item = get_selected_item();
                if (item != null)
                    show_info(item.get_arch_id(), 0);
                break;
            }
        }
        unknown4E2 = false;
        messageText!.handle_message(WIN_HIDE, 1, 0);

        bool chosen = selected != -1;
        bool partnerChosen = partner!.get_selected_item() != null;
        bool any = chosen || partnerChosen;
        if (tradeInPending)
        {
            any = false;
            partnerChosen = false;
        }
        welcomeText!.handle_message(WIN_HIDE, any, 0);
        welcomeLine!.handle_message(WIN_HIDE, any, 0);
        welcomeHelp!.handle_message(WIN_HIDE, any, 0);
        buyText!.handle_message(WIN_HIDE, !chosen, 0);
        buyArrow!.handle_message(WIN_HIDE, !chosen, 0);
        sellText!.handle_message(WIN_HIDE, !partnerChosen, 0);
        sellArrow!.handle_message(WIN_HIDE, !partnerChosen, 0);
        tradeButton!.handle_message(WIN_HIDE, !any, 0);
        transfer[0]!.handle_message(WIN_HIDE, !any, 0);
        transfer[1]!.handle_message(WIN_HIDE, !any, 0);
        transfer[2]!.handle_message(WIN_HIDE, !any, 0);
        transfer[3]!.handle_message(WIN_HIDE, !any, 0);
        transferQuantity!.handle_message(WIN_HIDE, !any, 0);
        transfer[4]!.handle_message(WIN_HIDE, !partnerChosen, 0);
        transfer[5]!.handle_message(WIN_HIDE, !any, 0);
        if (mode != DEALER_COMMODITIES)
            transfer[6]!.hide();
        else
        {
            transfer[6]!.handle_message(WIN_HIDE, !any, 0);
            ((WireButtonControl)tradeButton).sound =
                chosen ? INTERFACE_SOUND_BUY_COMMODITY : INTERFACE_SOUND_SELECT_ITEM;
        }
        quantityPrompt!.handle_message(WIN_HIDE, !any, 0);
        quantitySlider!.handle_message(WIN_HIDE, !any, 0);
        quantityText!.handle_message(WIN_HIDE, !any, 0);
        quantityPrice!.handle_message(WIN_HIDE, !any, 0);
        quantityTotal!.handle_message(WIN_HIDE, !any, 0);
        transferPrice!.handle_message(WIN_HIDE, !any, 0);
        quantityTotalText!.handle_message(WIN_HIDE, !any, 0);
        quantityEdit!.handle_message(WIN_HIDE, !any, 0);
        plusMinus!.handle_message(WIN_HIDE, !any, 0);
        if (mode == DEALER_SHIPS)
            tradeButton.handle_message(WIN_SET_TOOLTIP, 0x32D, 0);
        else if (chosen)
            tradeButton.handle_message(WIN_SET_TOOLTIP, 0x32E, 0);
        else
            tradeButton.handle_message(WIN_SET_TOOLTIP, 0x32F, 0);
        plusMinus.handle_message(TEXT_SET_IDS, chosen ? 0x482 : 0x481, 0);

        if (noneChosen != !any)
        {
            noneChosen = !any;
            quantity = 1;
            EquipDesc? item = partner.get_selected_item();
            if (item != null)
                quantity = item.count;
            quantitySlider.handle_message(SCROLL_SET_POS, quantity, 0);
            buffer = CFormat.Swprintf("%d", quantity);
            quantityEdit.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
        }

        int number = 0;
        if (any)
        {
            string formatted = buffer;
            FormatNumber(ref formatted, chosenPrice, -1);
            buffer = formatted;
            transferPrice.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
            if (quantity == 0)
            {
                quantity = 1;
                buffer = CFormat.Swprintf("%d", 1);
                quantityEdit.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
            }
            if (selected != -1)
            {
                float requiredLevel = 0.0f;
                number = chosenCount;
                int reason = (int)BuyLimit.BUY_OK;
                if (mode != DEALER_SHIPS)
                {
                    uint good = get_chosen_good();
                    number = get_buy_count(good, ref reason);
                    if ((reason == (int)BuyLimit.BUY_OK || reason == (int)BuyLimit.BUY_NO_MONEY) && locationController.@base > 0)
                    {
                        LocationMarket? market = locationController.get_market(locationController.@base);
                        if (market != null)
                        {
                            requiredLevel = market.get_rep(good);
                            int level = (int)Player_GetRankLevel();
                            float requiredReputation = market.get_rank(good);
                            if (global::Liberty.Game.Common.Globals.SinglePlayer() && level >= 0 && level < 999 && level < requiredLevel)
                            {
                                reason = (int)BuyLimit.BUY_LOW_RANK;
                                number = 0;
                            }
                            else if (reputation < requiredReputation)
                            {
                                reason = (int)BuyLimit.BUY_LOW_REPUTATION;
                                number = 0;
                            }
                            if (partner.tab == INVENTORY_WEAPONS || partner.tab == INVENTORY_EQUIPMENT)
                            {
                                if (partner.items.view!.find_free_hardpoint(good, true) == null)
                                {
                                    reason = (int)BuyLimit.BUY_NO_HARDPOINT;
                                    number = 0;
                                }
                                else if (number > 0 && partner.items.view.find_free_hardpoint(good, false) == null)
                                {
                                    reason = (int)BuyLimit.BUY_NO_FREE_HARDPOINT;
                                    number = 0;
                                }
                            }
                        }
                    }
                }
                else
                {
                    EquipDesc? item = get_selected_item();
                    if (item != null && partner != null)
                    {
                        if (item.get_arch_id() != 0)
                        {
                            float volume = GetArchVolume(item.get_arch_id());
                            if (volume > 0.0f)
                            {
                                float capacity = 0, used = 0;
                                partner.items.get_cargo(ref capacity, ref used);
                                int room = FloatToInt((capacity - used) / volume);
                                if (number >= room)
                                    number = room;
                                if (number == 0)
                                    reason = (int)BuyLimit.BUY_HOLD_FULL;
                            }
                        }
                        uint archID = item.get_arch_id();
                        if (archID == nanobotsID || archID == batteriesID)
                        {
                            Archetype.Ship? ship = Archetype.GetShip(partner.items.archID);
                            if (ship != null)
                            {
                                if (archID == nanobotsID)
                                {
                                    number = LimitToShip(number, ship.nanobotLimit, partner.items.equipment, nanobotsID);
                                    if (number <= 0)
                                    {
                                        number = 0;
                                        reason = (int)BuyLimit.BUY_NANOBOT_LIMIT;
                                    }
                                }
                                else
                                {
                                    number = LimitToShip(number, ship.shieldBatteryLimit, partner.items.equipment,
                                        batteriesID);
                                    if (number <= 0)
                                    {
                                        number = 0;
                                        reason = (int)BuyLimit.BUY_BATTERY_LIMIT;
                                    }
                                }
                            }
                        }
                    }
                }

                if (number == 0)
                {
                    switch (reason)
                    {
                        case (int)BuyLimit.BUY_HOLD_FULL:
                            show_message(0x490, 0);
                            break;
                        case (int)BuyLimit.BUY_NO_ROOM:
                            show_message(0x47E, 0);
                            break;
                        case (int)BuyLimit.BUY_NO_MONEY:
                            show_message(0x47F, 0);
                            break;
                        case (int)BuyLimit.BUY_NO_SHIP:
                            show_message(0x480, 0);
                            break;
                        case (int)BuyLimit.BUY_LOW_REPUTATION:
                            show_message(0x61C, 0);
                            break;
                        case (int)BuyLimit.BUY_LOW_RANK:
                            show_message(0x61B, FloatToInt(requiredLevel));
                            break;
                        case (int)BuyLimit.BUY_NO_HARDPOINT:
                            show_message(0x637, 0);
                            break;
                        case (int)BuyLimit.BUY_NO_FREE_HARDPOINT:
                            show_message(0x63F, 0);
                            break;
                        case (int)BuyLimit.BUY_NANOBOT_LIMIT:
                            show_message(0x3A4, 0);
                            break;
                        case (int)BuyLimit.BUY_BATTERY_LIMIT:
                            show_message(0x3A5, 0);
                            break;
                        case (int)BuyLimit.BUY_AMMO_LIMIT:
                            show_message(0x3CF, 0);
                            break;
                    }
                }
                else
                {
                    quantitySlider.handle_message(SCROLL_SET_RANGE, 1, number);
                    if (quantity > number)
                    {
                        quantity = number;
                        quantitySlider.handle_message(SCROLL_SET_POS, number, 0);
                        buffer = CFormat.Swprintf("%d", quantity);
                        quantityEdit.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                    }
                }
                buffer = CFormat.Swprintf("%d", number);
                transferQuantity.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                if (number > 1)
                {
                    quantityEdit.handle_message(EDIT_SET_ACTIVE, 1, 8);
                    quantityPrompt.handle_message(WIN_HIDE, 0, 0);
                }
                else
                {
                    quantityEdit.handle_message(EDIT_SET_ACTIVE, 0, 0);
                    quantityPrompt.handle_message(WIN_HIDE, 1, 0);
                }
                Archetype.Equipment? arch = Archetype.GetEquipment(chosenArch);
                if (arch != null && arch.get_class_type() == Archetype.AClassType.ENGINE && mode == DEALER_SHIPS)
                    show_message(0x52D, 0);
            }
            else
            {
                quantitySlider.handle_message(SCROLL_SET_RANGE, 1, chosenCount);
                if ((mode == DEALER_COMMODITIES || mode == DEALER_EQUIPMENT) && partner != null)
                {
                    EquipDesc? item = partner.get_selected_item();
                    if (item != null && item.get_temporary())
                        show_message(0x575, 0);
                }
                Archetype.Equipment? arch = Archetype.GetEquipment(chosenArch);
                if (arch != null && arch.get_class_type() == Archetype.AClassType.ENGINE)
                    show_message(mode != DEALER_SHIPS ? 0x52Cu : 0x52Du, 0);
                buffer = CFormat.Swprintf("%d", chosenCount);
                transferQuantity.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                if (chosenCount > 1)
                    quantityEdit.handle_message(EDIT_SET_ACTIVE, 1, 8);
                else
                    quantityEdit.handle_message(EDIT_SET_ACTIVE, 0, 0);
            }
            string total = buffer;
            FormatNumber(ref total, quantity * chosenPrice, -1);
            buffer = total;
            quantityTotalText.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
        }

        if (mode == DEALER_SHIPS)
        {
            if (selected == -1 && partner.selected == -1)
                welcomeHelp.show();
            else
                welcomeHelp.hide();
            int mine = Inventory_GetItemsValue(items.equipment, (int)ObjectSerial.Of(items),
                partner.openingEquipment);
            int theirs = Inventory_GetItemsValue(partner.items.equipment,
                (int)ObjectSerial.Of(partner.items), partner.openingEquipment);
            int cost = hullPrice - mine + theirs;
            if (cost < 0)
                cost = 0;
            string costText = buffer;
            FormatNumber(ref costText, cost, 0x3C9);
            buffer = costText;
            if (shipPrice != null)
                shipPrice.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
            int price = hullPrice - tradeInValue - mine + theirs;
            if (shipBuyProblem != null && price > Player_GetCash())
            {
                continueButton!.handle_message(WIN_HIDE, 1, 0);
                continueText!.handle_message(WIN_HIDE, 1, 0);
                price -= Player_GetCash();
                string shortText = buffer;
                FormatNumber(ref shortText, price, -1);
                buffer = shortText;
                string pattern = "";
                LoadResourceString(0x630, ref pattern, neuroNetBufferSize);
                string text = Text.Fit(CFormat.Swprintf(pattern, buffer), neuroNetBufferSize - 1);
                shipBuyProblem.handle_message(TEXT_SET_TEXT, AsArg(text), 0);
            }
            else
            {
                continueButton!.handle_message(WIN_HIDE, 0, 0);
                continueText!.handle_message(WIN_HIDE, 0, 0);
                shipBuyProblem?.handle_message(TEXT_SET_IDS, 0, 0);
            }
        }

        if (partner.traded)
        {
            tradeButton.handle_message(WIN_HIDE, 1, 0);
            buyText.handle_message(WIN_HIDE, 1, 0);
            buyArrow.handle_message(WIN_HIDE, 1, 0);
            sellText.handle_message(WIN_HIDE, 1, 0);
            sellArrow.handle_message(WIN_HIDE, 1, 0);
        }
        if (partner.boughtCargo || partner.boughtMountable)
            messageText.handle_message(TEXT_SET_IDS, 0, 0);
        if (partner.boughtCargoListed)
        {
            partner.boughtCargoListed = false;
            if (selected != -1 && mode != DEALER_SHIPS)
            {
                uint good = get_chosen_good();
                if (number == 0 && good == partner.lastBought)
                {
                    deselect();
                    messageText.handle_message(TEXT_SET_IDS, 0, 0);
                }
            }
        }
    }

    public override void create_controls()
    {
        string name;
        string help;
        float price = 0.025f;
        float originX = 0.836f;
        float transferX = 0.435f;
        float transferY = -0.04f;
        if (mode == DEALER_COMMODITIES)
            price = 0.0f;

        create_text("PlayerTitle", "PageHeader", new Vector(originX + 0.219f, -0.039f, 0.0f), null, 0.394f, 0.03f, 1.65f,
            0x2143, 1, 0, false);
        for (int i = 0; i < ROWS; i++)
        {
            int row = i + 1;
            float y = i * -0.068f;
            name = Text.Fit(CFormat.Sprintf("ItemButton%d", row), 255);
            create_button(name, "ui_item_select", new Vector(originX + 0.067f, y - 0.131f, 0.0f), new Vector(0.035f, 0.0335f, 0.0f),
                false, false, 0, 0, 0);
            name = Text.Fit(CFormat.Sprintf("ItemView0%d", row), 255);
            create_button(name, "ui_item_select", new Vector(originX + 0.248f, y - 0.131f, 0.0f), new Vector(0.138f, 0.034f, 0.0f),
                false, false, 0, 0, 0);
            name = Text.Fit(CFormat.Sprintf("ItemMesh%d", row), 255);
            create_static(name, "equipment\\models\\weapons\\li_rad_launcher.cmp", new Vector(originX + 0.067f, y - 0.131f, 0.0f),
                null, new Vector(0.036f, 0.041f, 0.0f), false, false, false, true, true, true, true, 0x50, 0, false,
                new Vector(0.0f, 0.0f, 0.0f));
            name = Text.Fit(CFormat.Sprintf("ItemName0%d", row), 255);
            create_text(name, "ItemName", new Vector(originX + 0.256f, y - 0.118f, 0.0f), null, 0.27f, 0.04f, 1.5f, 0, 0, 0,
                false);
            name = Text.Fit(CFormat.Sprintf("ItemQuantity0%d", row), 255);
            create_text(name, "ItemName", new Vector(originX + 0.174f, y - 0.148f, 0.0f), null, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF,
                false);
            name = Text.Fit(CFormat.Sprintf("ItemPrice0%d", row), 255);
            create_text(name, "ItemName", new Vector(price + (originX + 0.293f), y - 0.152f, 0.0f), null, 0.12f, 0.04f, 1.5f,
                0xBD4, 2, 0xBD4, false);
            if (mode == DEALER_COMMODITIES)
            {
                name = Text.Fit(CFormat.Sprintf("ItemGoodDeal0%d", row), 255);
                create_static(name, "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
                    new Vector(originX + 0.365f, y - 0.148f, 0.0001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
                    true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
            }
        }

        create_rich_text("InfoCard_Info", 1.09f, 0.255f, new Vector(0.09f, -0.537f, 0.0f), true);
        facts = create_rich_text("InfoCard_Facts", 0.5f, 0.265f, new Vector(0.09f, -0.537f, 0.0f), true);
        facts!.hide();
        stats = create_rich_text("InfoCard_Stats", 0.29f, 0.265f, new Vector(0.69f, -0.537f, 0.0f), true);
        stats!.hide();
        values = create_rich_text("InfoCard_Values", 0.17f, 0.265f, new Vector(0.99f, -0.537f, 0.0f), true);
        values!.hide();
        create_scroll("Inventory_Scroll", new Vector(originX + 0.3989f, -0.099f, 0.0f), 0.019f, 0.335f, 0, ROWS, ROWS, false);
        closeButton = create_button_control("Inventory_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(1.251f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, true, false,
            false, (int)IDS_CLOSE, 0, 0);

        TextControl? welcome = create_text("WelcomeText", "SubHeader", new Vector(0.645f, -0.05f, 0.0f), null, 0.37f, 0.06f,
            1.8f, 0, 1, 0, false);
        welcomeText = welcome;
        welcome!.block!.set_wrap(true);
        float lineY = -0.143f;
        float helpY = -0.2f;
        if (mode == DEALER_SHIPS)
        {
            helpY = -0.131f;
            lineY = -0.072f;
        }
        welcomeLine = create_static("WelcomeLine", "Interface\\NeuroNet\\Inventory\\partitionline.3db",
            new Vector(0.643f, lineY, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
            0, false, new Vector(0.0f, 0.0f, 0.0f));

        int helpIds = 0;
        help = "";
        switch (mode)
        {
            case DEALER_COMMODITIES:
                if (LoadResourceString(0x48B, ref help, 64) == 0)
                    help = "";
                helpIds = 0x478;
                break;
            case DEALER_SHIPS:
                if (LoadResourceString(0x486, ref help, 64) == 0)
                    help = "";
                helpIds = Player_GetShipArch() != 0 ? 0x489 : 0x499;
                break;
            case DEALER_EQUIPMENT:
                if (LoadResourceString(0x48C, ref help, 64) == 0)
                    help = "";
                helpIds = 0x47D;
                break;
        }
        TextControl? helpText = create_text("WelcomeHelp", "Normal", new Vector(0.657f, helpY, 0.0f), null, 0.35f, 0.06f,
            1.4f, helpIds, 0, 0, false);
        welcomeHelp = helpText;
        helpText!.block!.set_wrap(true);
        uint baseName = locationController.get_base_name();
        if (baseName != 0)
        {
            if (mode != DEALER_SHIPS)
            {
                string @base = "";
                string pattern = "";
                if (LoadResourceString(baseName, ref @base, 64) == 0)
                    @base = "";
                LoadResourceString(0x477, ref pattern, 63);
                string text = Text.Fit(CFormat.Swprintf(pattern, @base, help), 255);
                text = text.ToUpperInvariant();
                welcomeText!.handle_message(TEXT_SET_TEXT, AsArg(text), 0);
            }
            else
                welcomeText!.handle_message(TEXT_SET_TEXT, AsArg(help), 0);
        }

        buyText = create_text("BuyText", "ButtonText", new Vector(0.683f, -0.081f, 0.0f), null, 0.164f, 0.06f, 2.0f, 0xBC8, 1,
            0, false);
        buyArrow = create_static("BuyArrow", "Interface\\NeuroNet\\Inventory\\INV_buyarrow.3db", new Vector(0.563f, -0.074f, 0.0f),
            null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
            new Vector(0.0f, 0.0f, 0.0f));
        sellText = create_text("SellText", "ButtonText", new Vector(0.601f, -0.081f, 0.0f), null, 0.164f, 0.06f, 2.0f, 0xBC9,
            1, 0, false);
        sellArrow = create_static("SellArrow", "Interface\\NeuroNet\\Inventory\\INV_sellarrow.3db",
            new Vector(0.726f, -0.073f, 0.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
            0, false, new Vector(0.0f, 0.0f, 0.0f));
        tradeButton = create_button("BuySellTradeButton", "ui_item_select", new Vector(0.645f, -0.073f, 0.0f),
            new Vector(0.134f, 0.026f, 0.0f), false, false, 0xBC8, 0, 0);

        transfer[0] = create_wire_static("TransferItemButton", new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f),
            new Vector(0.035f, 0.0335f, 0.0f), false, false, 0, 0);
        transfer[1] = create_wire_static("TransferItemView", new Vector(0.683f, transferY - 0.131f, 0.0f),
            new Vector(0.138f, 0.034f, 0.0f), false, false, 0, 0);
        transfer[2] = create_static("TransferItemMesh", "equipment\\models\\weapons\\li_rad_launcher.cmp",
            new Vector(transferX + 0.067f, transferY - 0.131f, 0.0f), null, new Vector(0.036f, 0.041f, 0.0f), false, false, false,
            true, true, true, true, 0x50, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        transfer[3] = create_text("TransferItemName", "ItemName", new Vector(transferX + 0.256f, transferY - 0.118f, 0.0f),
            null, 0.27f, 0.04f, 1.5f, 0, 0, 0, false);
        transferQuantity = create_text("TransferItemQuantity", "ItemName",
            new Vector(transferX + 0.174f, transferY - 0.148f, 0.0f), null, 0.1f, 0.04f, 1.5f, 0, 0, 0xBCF, false);
        transfer[4] = create_cargobar("TransferItemDamage", "", new Vector(transferX + 0.067f, transferY - 0.158f, 0.001f),
            null, new Vector(0.03f, 0.003f, 0.0f), true, 0x43C, colorGreen, colorGreen);
        transfer[4]!.handle_message(WIN_SET_RENDER_FLAGS, 0x10000, 0);
        transfer[5] = create_text("TransferItemPrice", "ItemName",
            new Vector(price + (transferX + 0.293f), transferY - 0.152f, 0.0f), null, 0.12f, 0.04f, 1.5f, 0xBD4, 2, 0xBD4,
            false);
        transfer[6] = create_static("TransferItemGoodDeal", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db",
            new Vector(transferX + 0.365f, transferY - 0.148f, 0.001f), null, new Vector(0.012f, 0.012f, 0.0f), false, false, false,
            true, false, false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
        transfer[6]!.pickOrder = 100;

        float promptY = -0.26f;
        float totalY = -0.461f;
        float textY = -0.359f;
        float sliderY = -0.28f;
        float priceY = -0.41f;
        if (mode == DEALER_SHIPS)
        {
            totalY = -0.424f;
            promptY = -0.247f;
            textY = -0.337f;
            sliderY = -0.263f;
            priceY = -0.382f;
        }
        quantityPrompt = create_text("QuantityPrompt", "Normal", new Vector(0.648f, promptY, 0.0f), null, 0.384f, 0.06f,
            1.8f, 0x479, 1, 0, false);
        UIScroll? slider = create_scroll("QuantitySlider", new Vector(0.494f, sliderY, 0.0f), 0.314f, 0.019f, 0, ROWS, 1, true);
        quantitySlider = slider;
        slider!.discrete = true;
        slider.page = 1.0f;
        quantityText = create_text("QuantityText", "Normal", new Vector(0.706f, textY, 0.0f), null, 0.384f, 0.06f, 1.6f,
            0x47A, 0, 0, false);
        quantityPrice = create_text("QuantityPrice", "Normal", new Vector(0.706f, priceY, 0.0f), null, 0.384f, 0.06f, 1.6f,
            0x47B, 0, 0, false);
        quantityTotal = create_text("QuantityTotal", "Normal", new Vector(0.706f, totalY, 0.0f), null, 0.384f, 0.06f, 1.6f,
            0x47C, 0, 0, false);
        transferPrice = create_text("TransferPriceText", "Normal", new Vector(0.864f, priceY, 0.0f), null, 0.384f, 0.06f,
            1.6f, 0, 0, 0, false);
        quantityTotalText = create_text("QuantityTotalText", "Normal", new Vector(0.864f, totalY, 0.0f), null, 0.384f, 0.06f,
            1.6f, 0, 0, 0, false);
        TextControl? error = create_text("ErrorHelp", "Normal", new Vector(0.645f, -0.072f, 0.0f), null, 0.352f, 0.06f, 1.4f,
            0, 0, 0, false);
        messageText = error;
        error!.block!.set_wrap(true);
        RGBA white = new(0xFF, 0xFF, 0xFF, 0xFF);
        messageText!.handle_message(WIN_SET_COLOR, AsArg(white), 1);
        plusMinus = create_text("PlusMinus", "Normal", new Vector(0.677f, totalY, 0.0f), null, 0.05f, 0.06f, 1.8f, 0x481, 0,
            0, false);
        quantityEdit = create_edit("QuantityEdit", "Normal", new Vector(0.864f, textY, 0.0f), null, 0.384f, 0.06f, 1.6f, 0, 0,
            0);
        quantityEdit!.handle_message(EDIT_SET_ACTIVE, 1, 8);
        quantityEdit.handle_message(EDIT_SET_DIGITS, 1, 0);

        continueButton = null;
        continueText = null;
        shipBuyProblem = null;
        backButton = null;
        if (mode == DEALER_SHIPS)
        {
            tradeInPending = true;
            continueButton = create_button("ContinueButton", "ui_item_select", new Vector(0.645f, -0.473f, 0.0f),
                new Vector(0.134f, 0.026f, 0.0f), false, false, 0x32C, 0, 0);
            continueText = create_text("ContinueText", "ButtonText", new Vector(0.643f, -0.4816f, 0.0f), null, 0.265f, 0.06f,
                1.8f, 0x48E, 1, 0, false);
            if (Player_GetShipArch() != 0)
            {
                backButton = create_button_control("BackToShipDealer", "Interface\\neuronet\\inventory\\INV_goback.3db",
                    null, "ui_select_item", null, new Vector(1.21f, -0.04f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                    false, true, false, false, 0x39F, 0, 0);
                shipPrice = create_text("ShipDealerShipPrice", "SubHeader", new Vector(1.051f, -0.072f, 0.0f), null, 0.403f,
                    0.03f, 1.4f, 0x3C9, 1, 0, false);
                TextControl? problem = create_text("ShipBuyProblem", "SubHeader", new Vector(0.474f, -0.431f, 0.0f), null,
                    0.36f, 0.06f, 1.6f, 0, 0, 0, true);
                shipBuyProblem = problem;
                problem!.block!.set_wrap(true);
                shipBuyProblem!.handle_message(WIN_SET_COLOR, AsArg(white), 1);
            }
        }
    }

    public void reset_trade_in()
    {
        tradeInPending = false;
        if (partner == null)
            return;

        continueText!.handle_message(TEXT_SET_IDS, 0x461, 0);
        continueButton!.handle_message(WIN_SET_TOOLTIP, 0x330, 0);
        buyText!.handle_message(TEXT_SET_IDS, 0x48A, 0);
        sellText!.handle_message(TEXT_SET_IDS, 0x48A, 0);
        tradeInValue = Inventory_GetShipValue(partner.items.archID, true);
        partner.items.archID = items.archID;
        partner.items.set_ship(items.equipment, true);
        partner.items.view!.list_hardpoints();
        partner.transfer_equipment();
    }

    public void update_free_hardpoint()
    {
        partner!.freeHardpoint.clear();
        uint good = get_chosen_good();
        if (good != 0 && (tab == INVENTORY_WEAPONS || tab == INVENTORY_EQUIPMENT))
        {
            string? hardpoint = partner.items.view!.find_free_hardpoint(good, false);
            if (hardpoint != null)
                partner.freeHardpoint = (CacheString)hardpoint;
        }
    }

    public void choose_row(int row)
    {
        select_row(row);
        quantity = 1;
        quantitySlider!.handle_message(SCROLL_SET_POS, 1, 0);
        buffer = CFormat.Swprintf("%d", quantity);
        quantityEdit!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
        bool bought = mode == DEALER_SHIPS || mode == DEALER_EQUIPMENT;
        EquipDesc? item = get_selected_item();
        items.show(item, bought, item != null ? NN_Inventory_GetCategory(item.get_arch_id()) : INVENTORY_NOT_TRADED);
        if (partner != null && mode == DEALER_COMMODITIES && partner.tab != INVENTORY_COMMODITIES)
            partner.select_category(INVENTORY_COMMODITIES, false);
        if (partner != null)
        {
            update_free_hardpoint();
            partner.deselect();
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_MOUSE_ENTER:
            case WIN_MOUSE_LEAVE:
                return base.handle_message(message, arg1, arg2);

            case INVENTORY_HARDPOINT_CHOSEN:
                select_hardpoint(items.view!.find_hardpoint(arg1.AsInt()));
                return 0;

            case INVENTORY_HARDPOINT_DROPPED:
            {
                CacheString hardpoint = new(arg1.AsObject<string>());
                if (partner != null && partner.get_selected_item() != null)
                {
                    EquipDesc? item1 = partner.get_selected_item();
                    if (!ItemFitsHardpoint(items.view, hardpoint, item1))
                        return 0;
                    if (items.install(item1, hardpoint, 0, true))
                        partner.items.remove(item1, 0);
                    deselect();
                    partner.deselect();
                    return 0;
                }
                EquipDesc? item = get_selected_item();
                if (item == null || !ItemFitsHardpoint(items.view, hardpoint, item))
                    return 0;
                items.mount(item, hardpoint);
                deselect();
                if (partner != null)
                    partner.deselect();
                return 0;
            }

            case SCROLL_CHANGED:
                if (arg1 == AsArg(scrollBar))
                {
                    first = arg2.AsUInt();
                    return 0;
                }
                if (arg1 != AsArg(quantitySlider))
                    return 0;
                quantity = arg2.AsInt();
                if (quantity < 0)
                    quantity = 0;
                buffer = CFormat.Swprintf("%d", quantity);
                quantityEdit!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                return 0;

            case EDIT_CHANGED:
            {
                string? text = arg1.AsObject<string>();
                if (text == null)
                {
                    quantitySlider!.handle_message(SCROLL_SET_POS, 1, 0);
                    return 0;
                }
                int number = 1;
                CFormat.Swscanf(text, "%d", out ScanValues scanned);
                scanned.Assign(0, ref number);
                if (number >= 1 && number <= chosenCount)
                    quantity = number;
                else if (number < 1)
                    quantity = 1;
                else
                    quantity = chosenCount;
                buffer = CFormat.Swprintf("%d", quantity);
                if (CRuntime.WcsICmp(text, buffer) != 0)
                    quantityEdit!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                quantitySlider!.handle_message(SCROLL_SET_POS, quantity, 0);
                return 0;
            }

            case STATIC_CLICKED:
            case WIN_CLICKED:
            {
                WinControl? control = arg1.Ref as WinControl;
                if (control == closeButton)
                {
                    NeuroNet_CloseWindow();
                    return 1;
                }
                if (control == backButton)
                {
                    NeuroNet_CloseWindow();
                    NavBar_SelectEntry(HOTSPOT_START_SHIP_DEALER);
                    return 1;
                }
                if (control == continueButton && partner != null)
                {
                    if (Player_GetShipArch() == 0)
                    {
                        NeuroNet_CloseWindow();
                        return 1;
                    }
                    if (!tradeInPending)
                        buy_ship();
                    return 1;
                }
                if (control == tradeButton)
                {
                    if (mode == DEALER_SHIPS)
                    {
                        if (selected != -1)
                            partner!.take_dealer_item();
                        else
                        {
                            EquipDesc? item = partner!.get_selected_item();
                            if (item != null && partner.dealer != null && partner.dealer.quantity != 0)
                            {
                                NN_Dealer side = partner.dealer;
                                int number = side.quantity;
                                item.set_equipped(false);
                                if (side.items.add(item, number, true))
                                    partner.items.remove(item, number);
                                partner.deselect();
                                partner.selectedItem = null;
                                side.selectedItem = null;
                            }
                        }
                    }
                    else if (selected != -1)
                    {
                        partner!.buy((uint)quantity);
                        partner.freeHardpoint.clear();
                    }
                    else
                        partner!.sell((uint)quantity);
                    quantity = 1;
                    quantitySlider!.handle_message(SCROLL_SET_POS, 1, 0);
                    buffer = CFormat.Swprintf("%d", quantity);
                    quantityEdit!.handle_message(TEXT_SET_TEXT, AsArg(buffer), 0);
                    return 1;
                }

                for (int i = 0; i < ROWS; i++)
                {
                    if (control == rowButtons[i] || control == rowViews[i] || control == rowDeals[i])
                    {
                        if (control == rowButtons[i])
                            unknown984 = false;
                        choose_row(i);
                        showShip = false;
                        if (partner != null)
                            partner.deselect();
                    }
                }
                int category = -1;
                if (control == tabs[1])
                    category = INVENTORY_INTERNAL;
                else if (control == tabs[0])
                    category = INVENTORY_WEAPONS;
                else if (control == tabs[2])
                    category = INVENTORY_EQUIPMENT;
                else if (control == tabs[3])
                    category = INVENTORY_COMMODITIES;
                else if (control == tabs[4])
                    category = INVENTORY_AMMO;
                else if (control == items.info)
                {
                    choose_row(-1);
                    showShip = true;
                }
                if (category != -1)
                {
                    select_category(category, true);
                    if (partner != null)
                        partner.select_category(tab, true);
                }
                return 0;
            }
        }
        return 0;
    }

    public void list_goods()
    {
        LocationMarket? market = locationController.get_market(locationController.@base);
        int category = GoodInfo.COMMODITY;
        if (mode == DEALER_COMMODITIES)
            tab = INVENTORY_COMMODITIES;
        else if (mode == DEALER_EQUIPMENT)
            category = GoodInfo.EQUIPMENT;

        uint rows = 0;
        LocationMarketGood? chosen = null;
        StdList<LocationMarketGood?> goods = new();
        market!.find_goods(goods, category);
        if (mode == DEALER_EQUIPMENT)
            sort_equipment(goods);
        else
            sort_commodities(goods);
        foreach (LocationMarketGood? good in goods)
        {
            if (good!.count <= 0)
                continue;
            int kind = INVENTORY_COMMODITIES;
            uint archID = Good2Arch(good.info.goodID);
            if (mode == DEALER_EQUIPMENT)
                kind = NN_Inventory_GetCategory(archID);
            else if (locationController.@base != 0)
            {
                LocationMarket? here = locationController.get_market(locationController.@base);
                if (here != null && here.get_price(Arch2Good(archID)) == 0.0f)
                    kind = INVENTORY_NOT_TRADED;
            }
            bool added = add_row(ref rows, archID, kind, good.count, get_price_with_ammo(good.info.goodID), 0, false,
                false, false, (byte)(good.buyable ? 1 : 0), 0, 0, false);
            if (chosen == null && added)
                chosen = good;
        }
        if (chosen != null)
            show_info(Good2Arch(chosen.info.goodID), 0);
        unknown4E2 = false;
        update_rows(rows);
        if (rows != count)
        {
            if (scrollBar != null)
                scrollBar.handle_message(SCROLL_SET_RANGE, 0, rows - 1);
            if (first != 0 && first + ROWS > rows)
            {
                first = rows > (uint)ROWS ? rows - ROWS : 0;
                if (scrollBar != null)
                    scrollBar.handle_message(SCROLL_SET_POS, first, 0);
            }
            count = rows;
            list_goods();
        }
        if ((uint)selected >= rows)
            selected = -1;
        if (mode == DEALER_EQUIPMENT)
        {
            uint good = get_chosen_good();
            if (good != 0 && partner != null)
                partner.items.view!.set_type(good, true);
        }
    }

    public bool can_buy(uint good)
    {
        if (mode != DEALER_EQUIPMENT)
            return true;

        LocationMarket? market = null;
        if (locationController.@base > 0)
            market = locationController.get_market(locationController.@base);
        if (market == null)
            return false;
        float requiredLevel = market.get_rep(good);
        int level = (int)Player_GetRankLevel();
        if (market.get_rank(good) > reputation)
            return false;
        if (level >= 0 && level < 999 && level < requiredLevel && global::Liberty.Game.Common.Globals.SinglePlayer())
            return false;
        if (partner!.tab == INVENTORY_WEAPONS || partner.tab == INVENTORY_EQUIPMENT)
        {
            if (partner.items.view!.find_free_hardpoint(good, true) == null)
                return false;
        }
        if (partner.tab == INVENTORY_AMMO)
            return NN_Inventory_HasLauncherFor(partner.items.equipment, Good2Arch(good));
        return true;
    }

    public void sort_commodities(StdList<LocationMarketGood?> goods)
    {
        int count = goods.size();
        StdVector<SortedGood> sorted = new(count, () => new SortedGood());
        StdVector<GoodName> names = new(count, () => new GoodName());
        int i = 0;
        foreach (LocationMarketGood? good in goods)
        {
            good!.buyable = can_buy(good.info.goodID);
            sorted[i].good = good;
            sorted[i].index = i;
            Archetype.Equipment? arch = Archetype.GetEquipment(Good2Arch(good.info.goodID));
            if (arch == null)
                names[i].text = "";
            else
            {
                string text = "";
                LoadResourceString(arch.idsName, ref text, 64);
                names[i].text = text;
            }
            i++;
        }
        Std.stable_sort<SortedGood>(sorted.begin(), sorted.end(), (a, b) =>
        {
            if (a.good!.buyable != b.good!.buyable)
                return a.good.buyable;
            return CRuntime.WcsICmp(names[a.index].text, names[b.index].text) < 0;
        });
        goods.clear();
        foreach (SortedGood entry in sorted)
            goods.push_back(entry.good);
    }

    public void sort_equipment(StdList<LocationMarketGood?> goods)
    {
        StdVector<SortedEquipment> sorted = new(() => new SortedEquipment());
        sorted.reserve(goods.size());
        foreach (LocationMarketGood? good in goods)
        {
            SortedEquipment entry = new();
            entry.good = good;
            entry.type = 0;
            entry.late = false;
            entry.price = (float)get_price_with_ammo(good!.info.goodID);
            good.buyable = can_buy(good.info.goodID);
            Archetype.Equipment? arch = Archetype.GetEquipment(Good2Arch(good.info.goodID));
            if (arch != null)
            {
                entry.type = (int)arch.get_class_type();
                if (entry.type == (int)Archetype.AClassType.GUN)
                {
                    Archetype.Gun gun = (Archetype.Gun)arch;
                    if (gun.autoTurret)
                        entry.late = true;
                    else if (!gun.projectileArchID.IsEmpty())
                    {
                        Archetype.Equipment? ammo = Archetype.GetEquipmentByName(gun.projectileArchID);
                        if (ammo != null && ammo.get_class_type() == Archetype.AClassType.MUNITION &&
                            ((Archetype.Munition)ammo).seeker != Archetype.Munition.SeekerType.None)
                            entry.late = true;
                    }
                }
                else if (entry.type == (int)Archetype.AClassType.MUNITION)
                {
                    HpAttachmentType hp = ((Archetype.Munition)arch).hpType;
                    if (hp == HP_TORPEDO || hp == HP_TORPEDO_SPECIAL_2)
                        entry.late = true;
                }
            }
            sorted.push_back(entry);
        }
        Std.stable_sort<SortedEquipment>(sorted.begin(), sorted.end(), (a, b) =>
        {
            if (a.good!.buyable != b.good!.buyable)
                return a.good.buyable;
            if (a.type != b.type)
                return a.type < b.type;
            if (a.late != b.late)
                return !a.late;
            return a.price < b.price;
        });
        goods.clear();
        foreach (SortedEquipment entry in sorted)
            goods.push_back(entry.good);
    }

    public uint get_chosen_good()
    {
        if (selected == -1 || (mode != DEALER_COMMODITIES && mode != DEALER_EQUIPMENT) || locationController.room == 0)
            return 0;

        LocationMarket? market = locationController.get_market(locationController.@base);
        StdList<LocationMarketGood?> goods = new();
        market!.find_goods(goods, mode == DEALER_EQUIPMENT ? GoodInfo.EQUIPMENT : GoodInfo.COMMODITY);
        if (mode == DEALER_EQUIPMENT)
            sort_equipment(goods);
        else
            sort_commodities(goods);
        int row = 0;
        foreach (LocationMarketGood? good in goods)
        {
            if (good!.count <= 0)
                continue;
            uint archID = Good2Arch(good.info.goodID);
            if (mode == DEALER_EQUIPMENT && tab != NN_Inventory_GetCategory(archID))
                continue;
            if (mode == DEALER_COMMODITIES && locationController.@base != 0 && market.get_price(Arch2Good(archID)) == 0.0f)
                continue;
            if (row == selected)
                return good.info.goodID;
            row++;
        }
        return 0;
    }

    public int get_buy_count(uint good, ref int reason)
    {
        reason = (int)BuyLimit.BUY_OK;
        if (Player_GetShipArch() == 0)
        {
            reason = (int)BuyLimit.BUY_NO_SHIP;
            return 0;
        }
        if (good == 0)
            return 0;

        LocationMarket? market = locationController.get_market(locationController.@base);
        LocationMarketGood? stock = market!.find_good(good);
        if (stock == null || stock.count <= 0)
            return 0;
        uint price = (uint)get_price_with_ammo(stock.info.goodID);
        int number = price != 0 ? (int)((uint)Player_GetCash() / price) : stock.count;
        if (number <= 0)
        {
            reason = (int)BuyLimit.BUY_NO_MONEY;
            return 0;
        }
        if (partner != null)
        {
            if (partner.freeHardpoint.value.Length == 0)
                update_free_hardpoint();
            if (partner.freeHardpoint.value.Length != 0)
            {
                int limit = stock.count > 1 ? 1 : stock.count;
                return number < limit ? number : limit;
            }
        }

        uint archID = Good2Arch(stock.info.goodID);
        float volume = archID != 0 ? GetArchVolume(archID) : 0.0f;
        float fit;
        if (volume != 0.0f)
            fit = (Player_GetCargoCapacity() - Player_GetCargoSpaceOccupied()) / volume;
        else
            fit = (float)stock.count;
        int room = FloatToInt(fit);
        if (number >= room)
            number = room;
        if (number >= stock.count)
            number = stock.count;
        if (number < 0)
            number = 0;

        bool limited = archID == nanobotsID || archID == batteriesID;
        if (partner!.tab == INVENTORY_WEAPONS || partner.tab == INVENTORY_EQUIPMENT || partner.tab == INVENTORY_INTERNAL)
        {
            if (partner.tab != INVENTORY_INTERNAL || !limited)
            {
                if (number > 1)
                    number = 1;
            }
            else
            {
                Archetype.Ship? ship = Archetype.GetShip(Player_GetShipArch());
                if (ship != null)
                {
                    if (archID == nanobotsID)
                    {
                        number = LimitToShip(number, ship.nanobotLimit, partner.items.equipment, nanobotsID);
                        if (number <= 0)
                        {
                            reason = (int)BuyLimit.BUY_NANOBOT_LIMIT;
                            number = 0;
                        }
                    }
                    else
                    {
                        number = LimitToShip(number, ship.shieldBatteryLimit, partner.items.equipment, batteriesID);
                        if (number <= 0)
                        {
                            reason = (int)BuyLimit.BUY_BATTERY_LIMIT;
                            number = 0;
                        }
                    }
                }
            }
        }
        if (partner.tab == INVENTORY_AMMO && reason == (int)BuyLimit.BUY_OK)
        {
            int ammo = MAX_PLAYER_AMMO;
            EquipDesc? held = partner.items.equipment.find_matching_cargo(archID, 0, 1.0f);
            if (held != null)
                ammo -= held.count;
            if (number > ammo)
                number = ammo;
            if (number <= 0)
            {
                reason = (int)BuyLimit.BUY_AMMO_LIMIT;
                return 0;
            }
        }
        if (reason == (int)BuyLimit.BUY_OK && room <= 0)
        {
            reason = (int)BuyLimit.BUY_NO_ROOM;
            return 0;
        }
        return number;
    }

    public void buy_ship()
    {
        int mine = Inventory_GetItemsValue(items.equipment, (int)ObjectSerial.Of(items),
            partner!.openingEquipment);
        int theirs = Inventory_GetItemsValue(partner.items.equipment,
            (int)ObjectSerial.Of(partner.items), partner.openingEquipment);
        int cost = hullPrice - tradeInValue - mine + theirs;
        if (Player_GetCash() < cost)
        {
            Messaging_Say(VoiceLine("not_enough_money"), false);
            return;
        }

        uint @base = locationController.@base;
        LocationMarket? market = locationController.get_market(@base);
        market!.buy(@base, package, 1);
        EquipDescList equipment = partner.items.equipment.Clone();
        uint ship = items.archID;
        StdList<CollisionGroupDesc> groups = Player_GetCollisionGroups()!.Clone();
        foreach (ref CollisionGroupDesc group in groups)
            group.health = 1.0f;
        Player_ReqCollisionGroups(groups);
        items.reset();
        partner.items.reset();
        Player_ReqSetCash(Player_GetCash() - cost);
        Player_ReqEquipment(equipment);
        Player_ReqShipArch(ship);
        Player_ReqHullStatus(1.0f);
        NavBar_SetRepairDisabled(true);
        weaponGroups.clear();
        KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
        Messaging_Say(VoiceLine("ship_purchase_complete"), false);
    }

    public void show_package(uint good)
    {
        if (mode != DEALER_SHIPS)
            return;

        items.archID = 0;
        tab = partner!.tab;
        GoodInfo? info = GoodList.find_by_id(good);
        if (info == null)
            return;
        package = info.goodID;
        GoodInfo? hull = GoodList.find_by_id(info.hullGoodID);
        items.archID = hull!.shipGoodID;
        items.set_ship(info.loadout, false);
        LocationMarket? market = locationController.get_market(locationController.@base);
        if (market != null)
            hullPrice = FloatToInt(market.get_price(hull.goodID));
    }
}

public static partial class Globals
{
    public static string? FormatNumber(ref string buffer, int value, int prefix)
    {
        if (prefix < 0)
            prefix = 0x2140;
        else if (prefix == 0)
            buffer = "";
        if (prefix != 0)
            LoadResourceString((uint)prefix, ref buffer, 255);
        if (value == 0)
            return buffer += "0";
        if (value < 0)
            buffer += "-";

        string text;
        uint rest = value < 0 ? 0u - (uint)value : (uint)value;
        uint divisor = 1000000;
        bool started = false;
        do
        {
            if (rest >= divisor || started)
            {
                uint part = rest / divisor;
                if (started)
                    text = Text.Fit(CFormat.Sprintf("%03u", part), 63);
                else
                    text = Text.Fit(CFormat.Sprintf("%u", part), 63);
                buffer += text;
                if (divisor > 1)
                    buffer += ",";
                rest -= part * divisor;
                started = true;
            }
            divisor /= 1000;
        }
        while (divisor > 0);

        return buffer;
    }

    public static void NN_Inventory_OpenDealer(int mode, InventoryCloseCallback? onClose, MsgArg onCloseData, uint good)
    {
        if (Win3D_Find("NN_Dealer") != null)
            return;

        Win3D? window = Win3D_Find("NN_Inventory");
        bool created = false;
        if (window == null || window.closed)
        {
            window = Win3D_CreateWindow("NN_Inventory", "NN_Inventory", NeuroNet_GetButton(USER_INVENTORY), 0);
            if (window == null)
                return;
            window.hide();
            created = true;
        }
        NeuroNet_SetWindowPosition(USER_INVENTORY, new Vector(-0.64f, 0.33f, -1.288f));
        openMainButton!.use_info_card();

        NN_Inventory inventory = (NN_Inventory)window.as_control()!;
        Win3D? dealer = Win3D_CreateWindow("NN_Dealer", "NN_Dealer", inventory.parent, 0);
        if (dealer != null)
        {
            dealer.hide();
            inventory.dealer = (NN_Dealer?)dealer.as_control();
            inventory.handle_message(INVENTORY_SET_DEALER_MODE, mode, 0);
            inventory.dealer!.find_controls();
            if (created)
                inventory.find_controls();
            if (inventory.dealer != null)
            {
                inventory.dealer.partner = inventory;
                inventory.dealer.hide();
            }
        }
        inventory.handle_message(INVENTORY_OPEN, onCloseData, MsgArg.Of(onClose));
        inventory.handle_message(INVENTORY_SHOW_PACKAGE, good, 0);
    }

    public static void NN_Inventory_OpenShipDealer(uint index, InventoryCloseCallback? onClose, MsgArg onCloseData)
    {
        LocationMarket? market = locationController.get_market(locationController.@base);
        StdList<LocationMarketGood?> goods = new();
        market!.find_goods(goods, GoodInfo.SHIP);
        if (goods.empty())
            return;

        LocationMarketGood? good = goods.front();
        uint i = 0;
        foreach (LocationMarketGood? package in goods)
        {
            if (i++ == index)
            {
                good = package;
                break;
            }
        }
        NN_Inventory_OpenDealer(DEALER_SHIPS, onClose, onCloseData, good!.info.goodID);
    }

    public static int NN_Inventory_GetCategory(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null || arch.idsName == 0)
            return INVENTORY_NOT_TRADED;

        if (locationController.@base != 0)
        {
            LocationMarket? market = locationController.get_market(locationController.@base);
            if (market != null && market.get_price(Arch2Good(archID)) == 0.0f)
                return INVENTORY_NOT_TRADED;
        }
        if (GoodList.find_by_id(Arch2Good(archID)) == null)
            return INVENTORY_NOT_TRADED;

        switch (arch.get_hp_type())
        {
            case HP_GUN:
            case HP_TORPEDO:
            case HP_MINE_DROPPER:
            case HP_COUNTERMEASURE_DROPPER:
            case HP_TURRET:
            case HP_GUN_SPECIAL_1:
            case HP_GUN_SPECIAL_2:
            case HP_GUN_SPECIAL_3:
            case HP_GUN_SPECIAL_4:
            case HP_GUN_SPECIAL_5:
            case HP_GUN_SPECIAL_6:
            case HP_GUN_SPECIAL_7:
            case HP_GUN_SPECIAL_8:
            case HP_GUN_SPECIAL_9:
            case HP_GUN_SPECIAL_10:
            case HP_TURRET_SPECIAL_1:
            case HP_TURRET_SPECIAL_2:
            case HP_TURRET_SPECIAL_3:
            case HP_TURRET_SPECIAL_4:
            case HP_TURRET_SPECIAL_5:
            case HP_TURRET_SPECIAL_6:
            case HP_TURRET_SPECIAL_7:
            case HP_TURRET_SPECIAL_8:
            case HP_TURRET_SPECIAL_9:
            case HP_TURRET_SPECIAL_10:
            case HP_TORPEDO_SPECIAL_1:
            case HP_TORPEDO_SPECIAL_2:
                return INVENTORY_WEAPONS;
            case HP_AMMO:
                return INVENTORY_AMMO;
            case HP_SHIELD_GENERATOR:
            case HP_FIGHTER_SHIELD_GENERATOR:
            case HP_ELITE_SHIELD_GENERATOR:
            case HP_FREIGHTER_SHIELD_GENERATOR:
            case HP_THRUSTER:
            case HP_FIGHTER_SHIELD_SPECIAL_1:
            case HP_FIGHTER_SHIELD_SPECIAL_2:
            case HP_FIGHTER_SHIELD_SPECIAL_3:
            case HP_FIGHTER_SHIELD_SPECIAL_4:
            case HP_FIGHTER_SHIELD_SPECIAL_5:
            case HP_FIGHTER_SHIELD_SPECIAL_6:
            case HP_FIGHTER_SHIELD_SPECIAL_7:
            case HP_FIGHTER_SHIELD_SPECIAL_8:
            case HP_FIGHTER_SHIELD_SPECIAL_9:
            case HP_FIGHTER_SHIELD_SPECIAL_10:
            case HP_ELITE_SHIELD_SPECIAL_1:
            case HP_ELITE_SHIELD_SPECIAL_2:
            case HP_ELITE_SHIELD_SPECIAL_3:
            case HP_ELITE_SHIELD_SPECIAL_4:
            case HP_ELITE_SHIELD_SPECIAL_5:
            case HP_ELITE_SHIELD_SPECIAL_6:
            case HP_ELITE_SHIELD_SPECIAL_7:
            case HP_ELITE_SHIELD_SPECIAL_8:
            case HP_ELITE_SHIELD_SPECIAL_9:
            case HP_ELITE_SHIELD_SPECIAL_10:
            case HP_FREIGHTER_SHIELD_SPECIAL_1:
            case HP_FREIGHTER_SHIELD_SPECIAL_2:
            case HP_FREIGHTER_SHIELD_SPECIAL_3:
            case HP_FREIGHTER_SHIELD_SPECIAL_4:
            case HP_FREIGHTER_SHIELD_SPECIAL_5:
            case HP_FREIGHTER_SHIELD_SPECIAL_6:
            case HP_FREIGHTER_SHIELD_SPECIAL_7:
            case HP_FREIGHTER_SHIELD_SPECIAL_8:
            case HP_FREIGHTER_SHIELD_SPECIAL_9:
            case HP_FREIGHTER_SHIELD_SPECIAL_10:
                return INVENTORY_EQUIPMENT;
            case HP_INTERNAL:
                return INVENTORY_INTERNAL;
            default:
                return INVENTORY_COMMODITIES;
        }
    }

    public static bool NN_Inventory_HasLauncherFor(EquipDescList list, uint ammoID)
    {
        foreach (EquipDesc item in list.equip)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
            if (arch == null)
                continue;
            Archetype.AClassType type = arch.get_class_type();
            if (type != Archetype.AClassType.GUN && type != Archetype.AClassType.MINE_DROPPER && type != Archetype.AClassType.COUNTER_MEASURE_DROPPER)
                continue;
            Archetype.Launcher launcher = (Archetype.Launcher)arch;
            if (launcher.projectileArchID.IsEmpty())
                continue;
            Archetype.Equipment? ammo = Archetype.GetEquipmentByName(launcher.projectileArchID);
            if (ammo != null && ammo.archID.get_id() == ammoID)
                return true;
        }
        return false;
    }

    public static float NN_Inventory_GetBaseFeeling()
    {
        uint faction = 0;
        if (!GetBaseFaction(ref faction))
            return 1.0f;

        int reputation = Player_GetReputation();
        float feeling = 0;
        if (Reputation.Vibe.GetGroupFeelingsTowards(reputation, faction, ref feeling) == 0)
            return feeling;
        return 1.0f;
    }

    public static void NN_Inventory_SetDealerReputation(StdVector<FLPACKET_REPRELATION> feelings)
    {
        NN_Dealer? dealer = (NN_Dealer?)Win3D_Find("NN_Dealer");
        if (dealer == null)
            return;

        uint faction = 0;
        if (!GetBaseFaction(ref faction) || faction == unchecked((uint)(-1)))
            return;
        foreach (ref FLPACKET_REPRELATION feeling in feelings)
        {
            if (feeling.group == faction)
            {
                dealer.reputation = feeling.feeling;
                return;
            }
        }
    }
}

internal static partial class NN_Inventory_cpp
{
    public const int INVENTORY_SHOW_PACKAGE = 0x13;
    public const int INVENTORY_HARDPOINT_CHOSEN = 0x15;
    public const int INVENTORY_HARDPOINT_DROPPED = 0x16;
    public const int INVENTORY_SET_DEALER_MODE = 0x47;
    public const int INVENTORY_OPEN = 0x48;
    internal const int ROWS = 5;

    public enum BuyLimit
    {
        BUY_OK = 0,
        BUY_NO_ROOM = 1,
        BUY_NO_MONEY = 2,
        BUY_NO_SHIP = 3,
        BUY_HOLD_FULL = 4,
        BUY_LOW_RANK = 5,
        BUY_LOW_REPUTATION = 6,
        BUY_NO_HARDPOINT = 7,
        BUY_NO_FREE_HARDPOINT = 8,
        BUY_NANOBOT_LIMIT = 9,
        BUY_BATTERY_LIMIT = 10,
        BUY_AMMO_LIMIT = 11,
    }

    internal static uint VoiceLine(string? name)
    {
        return CreateID(name);
    }

    internal static MsgArg AsArg(object? pointer)
    {
        return MsgArg.Of(pointer);
    }

    internal static WINFACTORY<NN_Inventory> inventoryFactory;
    internal static WINFACTORY<NN_Dealer> dealerFactory;
    internal static int inventoryTab = INVENTORY_WEAPONS;
    internal static readonly string?[] dealIcons = new string?[] { "Interface\\NeuroNet\\Inventory\\INV_green_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_red_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_yellow_circle.3db", "Interface\\NeuroNet\\Inventory\\INV_green_square.3db", "Interface\\NeuroNet\\Inventory\\INV_red_square.3db", "Interface\\NeuroNet\\Inventory\\INV_yellow_square.3db" };
    internal static readonly int[] emptyHardpointIds = new int[] { 0x38B, 0x38C, 0x394, 0x38F, 0x38D, 0x38E, 0x390, 0x391, 0x392, 0x393 };

    internal static HpAttachmentType GetBestHardpointType(Archetype.Equipment? arch)
    {
        HpAttachmentType type = arch!.get_hp_type();
        if (arch.get_class_type() == Archetype.AClassType.GUN)
        {
            Archetype.Gun gun = (Archetype.Gun)arch;
            int types = gun.get_number_of_hp_types();
            for (int i = 0; i < types; i++)
            {
                if (gun.get_hp_type_by_index(i) > type)
                    type = gun.get_hp_type_by_index(i);
            }
        }
        return type;
    }

    internal static int GetHardpointClass(HpAttachmentType type)
    {
        switch (type)
        {
            case HP_GUN_SPECIAL_1:
            case HP_TURRET_SPECIAL_1:
            case HP_FIGHTER_SHIELD_SPECIAL_1:
            case HP_ELITE_SHIELD_SPECIAL_1:
            case HP_FREIGHTER_SHIELD_SPECIAL_1:
                return 1;
            case HP_GUN_SPECIAL_2:
            case HP_TURRET_SPECIAL_2:
            case HP_FIGHTER_SHIELD_SPECIAL_2:
            case HP_ELITE_SHIELD_SPECIAL_2:
            case HP_FREIGHTER_SHIELD_SPECIAL_2:
                return 2;
            case HP_GUN_SPECIAL_3:
            case HP_TURRET_SPECIAL_3:
            case HP_FIGHTER_SHIELD_SPECIAL_3:
            case HP_ELITE_SHIELD_SPECIAL_3:
            case HP_FREIGHTER_SHIELD_SPECIAL_3:
                return 3;
            case HP_GUN_SPECIAL_4:
            case HP_TURRET_SPECIAL_4:
            case HP_FIGHTER_SHIELD_SPECIAL_4:
            case HP_ELITE_SHIELD_SPECIAL_4:
            case HP_FREIGHTER_SHIELD_SPECIAL_4:
                return 4;
            case HP_GUN_SPECIAL_5:
            case HP_TURRET_SPECIAL_5:
            case HP_FIGHTER_SHIELD_SPECIAL_5:
            case HP_ELITE_SHIELD_SPECIAL_5:
            case HP_FREIGHTER_SHIELD_SPECIAL_5:
                return 5;
            case HP_GUN_SPECIAL_6:
            case HP_TURRET_SPECIAL_6:
            case HP_FIGHTER_SHIELD_SPECIAL_6:
            case HP_ELITE_SHIELD_SPECIAL_6:
            case HP_FREIGHTER_SHIELD_SPECIAL_6:
                return 6;
            case HP_GUN_SPECIAL_7:
            case HP_TURRET_SPECIAL_7:
            case HP_FIGHTER_SHIELD_SPECIAL_7:
            case HP_ELITE_SHIELD_SPECIAL_7:
            case HP_FREIGHTER_SHIELD_SPECIAL_7:
                return 7;
            case HP_GUN_SPECIAL_8:
            case HP_TURRET_SPECIAL_8:
            case HP_FIGHTER_SHIELD_SPECIAL_8:
            case HP_ELITE_SHIELD_SPECIAL_8:
            case HP_FREIGHTER_SHIELD_SPECIAL_8:
                return 8;
            case HP_GUN_SPECIAL_9:
            case HP_TURRET_SPECIAL_9:
            case HP_FIGHTER_SHIELD_SPECIAL_9:
            case HP_ELITE_SHIELD_SPECIAL_9:
            case HP_FREIGHTER_SHIELD_SPECIAL_9:
                return 9;
            case HP_GUN_SPECIAL_10:
            case HP_TURRET_SPECIAL_10:
            case HP_FIGHTER_SHIELD_SPECIAL_10:
            case HP_ELITE_SHIELD_SPECIAL_10:
            case HP_FREIGHTER_SHIELD_SPECIAL_10:
                return 10;
            default:
                return 0;
        }
    }

    internal static uint GetHardpointClassName(HpAttachmentType type)
    {
        switch (type)
        {
            case HP_GUN_SPECIAL_1:
            case HP_GUN_SPECIAL_2:
            case HP_GUN_SPECIAL_3:
            case HP_GUN_SPECIAL_4:
            case HP_GUN_SPECIAL_5:
            case HP_GUN_SPECIAL_6:
            case HP_GUN_SPECIAL_7:
            case HP_GUN_SPECIAL_8:
            case HP_GUN_SPECIAL_9:
            case HP_GUN_SPECIAL_10:
                return 0x395;
            case HP_TURRET_SPECIAL_1:
            case HP_TURRET_SPECIAL_2:
            case HP_TURRET_SPECIAL_3:
            case HP_TURRET_SPECIAL_4:
            case HP_TURRET_SPECIAL_5:
            case HP_TURRET_SPECIAL_6:
            case HP_TURRET_SPECIAL_7:
            case HP_TURRET_SPECIAL_8:
            case HP_TURRET_SPECIAL_9:
            case HP_TURRET_SPECIAL_10:
                return 0x396;
            case HP_FIGHTER_SHIELD_SPECIAL_1:
            case HP_FIGHTER_SHIELD_SPECIAL_2:
            case HP_FIGHTER_SHIELD_SPECIAL_3:
            case HP_FIGHTER_SHIELD_SPECIAL_4:
            case HP_FIGHTER_SHIELD_SPECIAL_5:
            case HP_FIGHTER_SHIELD_SPECIAL_6:
            case HP_FIGHTER_SHIELD_SPECIAL_7:
            case HP_FIGHTER_SHIELD_SPECIAL_8:
            case HP_FIGHTER_SHIELD_SPECIAL_9:
            case HP_FIGHTER_SHIELD_SPECIAL_10:
                return 0x397;
            case HP_ELITE_SHIELD_SPECIAL_1:
            case HP_ELITE_SHIELD_SPECIAL_2:
            case HP_ELITE_SHIELD_SPECIAL_3:
            case HP_ELITE_SHIELD_SPECIAL_4:
            case HP_ELITE_SHIELD_SPECIAL_5:
            case HP_ELITE_SHIELD_SPECIAL_6:
            case HP_ELITE_SHIELD_SPECIAL_7:
            case HP_ELITE_SHIELD_SPECIAL_8:
            case HP_ELITE_SHIELD_SPECIAL_9:
            case HP_ELITE_SHIELD_SPECIAL_10:
                return 0x398;
            case HP_FREIGHTER_SHIELD_SPECIAL_1:
            case HP_FREIGHTER_SHIELD_SPECIAL_2:
            case HP_FREIGHTER_SHIELD_SPECIAL_3:
            case HP_FREIGHTER_SHIELD_SPECIAL_4:
            case HP_FREIGHTER_SHIELD_SPECIAL_5:
            case HP_FREIGHTER_SHIELD_SPECIAL_6:
            case HP_FREIGHTER_SHIELD_SPECIAL_7:
            case HP_FREIGHTER_SHIELD_SPECIAL_8:
            case HP_FREIGHTER_SHIELD_SPECIAL_9:
            case HP_FREIGHTER_SHIELD_SPECIAL_10:
                return 0x399;
            default:
                return 0;
        }
    }

    internal static uint GetLauncherAmmo(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null)
            return 0;
        Archetype.AClassType type = arch.get_class_type();
        if (type != Archetype.AClassType.GUN && type != Archetype.AClassType.MINE_DROPPER && type != Archetype.AClassType.COUNTER_MEASURE_DROPPER)
            return 0;
        Archetype.Launcher launcher = (Archetype.Launcher)arch;
        if (launcher.projectileArchID.IsEmpty())
            return 0;
        return launcher.projectileArchID.get_id();
    }

    internal static bool FiresWithoutAmmo(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null || arch.get_class_type() != Archetype.AClassType.GUN)
            return false;
        Archetype.Launcher launcher = (Archetype.Launcher)arch;
        if (launcher.projectileArchID.IsEmpty())
            return false;
        Archetype.Munition? ammo =
            (Archetype.Munition?)Archetype.GetEquipmentByName(launcher.projectileArchID);
        return ammo != null && !ammo.requiresAmmo;
    }

    internal static float GetArchVolume(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        return arch != null ? arch.volume : 0.0f;
    }

    internal static float GetGoodVolume(uint good)
    {
        uint archID = Good2Arch(good);
        return archID != 0 ? GetArchVolume(archID) : 0.0f;
    }

    internal static int UsedPrice(int price)
    {
        return FloatToInt(price * 0.3f + 0.49999f);
    }

    internal static void SendEquipment(EquipDescList equipment)
    {
        if (!Player_InBase())
            return;
        Player_ReqEquipment(equipment);
        ShipObject? ship = ShipObject_GetPlayer();
        if (ship != null)
        {
            ship.set_equipment(equipment);
            ship.load();
        }
    }

    internal static void SetRichText(RichTextWin? window, RenderDisplayList list)
    {
        window!.set_scroll(0, 0);
        window.clear();
        window.append(list);
    }

    internal static bool GetBaseFaction(ref uint faction)
    {
        Universe.ISystem? system = Universe.get_system(Player_GetSystem());
        if (system == null)
            return false;

        uint @base = Player_GetBase();
        Universe.ISystem.Object @object = new();
        uint count = system.get_object_count();
        for (uint i = 0; i < count; i++)
        {
            if (system.get_object((int)i, @object) && @object.dockWith == @base)
            {
                faction = Reputation.get_id(Text.Fit(@object.reputation, 15));
                return true;
            }
        }
        return false;
    }

    internal static bool ItemFitsHardpoint(ShipViewControl? view, string? hardpoint, EquipDesc? item)
    {
        view!.get_types(hardpoint);
        switch (NN_Inventory_GetCategory(item!.get_arch_id()))
        {
            case INVENTORY_WEAPONS:
                return view.has_kind(HARDPOINT_KIND_WEAPON);
            case INVENTORY_EQUIPMENT:
                return view.has_kind(HARDPOINT_KIND_EQUIPMENT);
            default:
                return false;
        }
    }

    internal static void JettisonChosen(NN_Inventory inventory)
    {
        if (inventory.selected == -1 || inventory.unknown4E3)
            return;

        EquipDesc? item = inventory.get_selected_item();
        if (item == null || item.is_equipped())
            return;
        GameObject? player = Space_GetPlayer();
        if (player == null)
            return;
        player.jettison_cargo(item.get_id(), (uint)inventory.jettisonCount, clientID);
        inventory.jettisonTimer = 1.0f;
        Messaging_Say(VoiceLine("cargo_jettisoned"), false);
    }

    internal static void ForgetOtherInfo(NN_Inventory inventory)
    {
        if (inventory.dealer != null)
        {
            inventory.dealer.shownArch = 0;
            inventory.dealer.shownIds = 0;
        }
        if (inventory.isDealer)
        {
            NN_Inventory? partner = ((NN_Dealer)inventory).partner;
            partner!.shownArch = 0;
            partner.shownIds = 0;
        }
    }

    internal static RenderDisplayList InfocardText(uint ids)
    {
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        RichText_ReadInfocard(ids, list);
        return list;
    }

    internal static void ClearRichText(RichTextWin? window)
    {
        window!.set_scroll(0, 0);
        window.clear();
    }

    public partial class PricedItem
    {
        public ushort id;
        public float price;
    }

    internal static int LimitToShip(int count, int limit, EquipDescList equipment, uint archID)
    {
        EquipDesc? held = equipment.find_matching_cargo(archID, 0, 1.0f);
        int have = held != null ? held.count : 0;
        if (count > limit - have && limit >= 0)
            count = limit - have;
        return count;
    }

    public partial class SortedEquipment
    {
        public LocationMarketGood? good;
        public int type;
        public bool late;
        public float price;
    }

    internal static void AppendStat(RenderDisplayList list, bool labels, uint label, string? value)
    {
        string line = "";
        if (labels)
            LoadResourceString(label, ref line, 255);
        line += value != null ? value : "\n";
        RichText_Read(line, (uint)line.Length, list, false);
    }

    internal static string? IntValue(ref string text, int value)
    {
        text = Text.Fit(CFormat.Swprintf("%d\n", value), 255);
        return text;
    }

    internal static string? FloatValue(ref string text, float value)
    {
        text = Text.Fit(CFormat.Swprintf("%0.2f\n", value), 255);
        return text;
    }

    internal static string? UnitValue(ref string text, int value, uint unit)
    {
        text = Text.Fit(CFormat.Swprintf("%d", value), 255);
        string unitText = "";
        LoadResourceString(unit, ref unitText, 255);
        text += unitText;
        text += "\n";
        return text;
    }

    internal static void AppendClass(RenderDisplayList list, HpAttachmentType type, bool labels, bool values, ref string text)
    {
        uint label = GetHardpointClassName(type);
        if (label != 0)
            AppendStat(list, labels, label, values ? IntValue(ref text, GetHardpointClass(type)) : null);
    }

    internal static void AppendEquipmentStats(RenderDisplayList list, uint archID, bool labels, bool values)
    {
        string text = "";
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null)
            return;

        switch (arch.get_class_type())
        {
            case Archetype.AClassType.MINE_DROPPER:
            {
                Archetype.MineDropper dropper = (Archetype.MineDropper)arch;
                if (dropper.projectileArchID.IsEmpty())
                    return;
                Archetype.Equipment? mineArch = Archetype.GetEquipmentByName(dropper.projectileArchID);
                if (mineArch == null || mineArch.get_class_type() != Archetype.AClassType.MINE)
                    return;
                Archetype.Mine mine = (Archetype.Mine)mineArch;
                float hull = 0.0f;
                float energy = 0.0f;
                if (!mine.explosionArch.IsEmpty())
                {
                    Archetype.Explosion? explosion = Archetype.GetExplosion(mine.explosionArch);
                    if (explosion != null)
                    {
                        hull = explosion.hullDamage;
                        energy = explosion.energyDamage;
                    }
                }
                AppendStat(list, labels, 0x6CF, values ? IntValue(ref text, FloatToInt(hull)) : null);
                AppendStat(list, labels, 0x6D0, values ?
                    IntValue(ref text, FloatToInt(hull * ShieldEquipConsts.HULL_DAMAGE_FACTOR + energy)) : null);
                AppendStat(list, labels, 0x3B1, values ? UnitValue(ref text, FloatToInt(mine.topSpeed), 0x6E0) : null);
                return;
            }

            case Archetype.AClassType.GUN:
            {
                Archetype.Gun gun = (Archetype.Gun)arch;
                AppendClass(list, GetBestHardpointType(arch), labels, values, ref text);
                if (gun.projectileArchID.IsEmpty())
                    return;
                Archetype.Equipment? munitionArch = Archetype.GetEquipmentByName(gun.projectileArchID);
                if (munitionArch == null || munitionArch.get_class_type() != Archetype.AClassType.MUNITION)
                    return;
                Archetype.Munition munition = (Archetype.Munition)munitionArch;
                float hull = 0.0f;
                float energy = 0.0f;
                if (!munition.explosionArch.IsEmpty())
                {
                    Archetype.Explosion? explosion = Archetype.GetExplosion(munition.explosionArch);
                    if (explosion != null)
                    {
                        hull = explosion.hullDamage;
                        energy = explosion.energyDamage;
                    }
                }
                float damage = hull + munition.hullDamage;
                AppendStat(list, labels, 0x6CF, values ? IntValue(ref text, FloatToInt(damage)) : null);
                AppendStat(list, labels, 0x6D0, values ? IntValue(ref text,
                    FloatToInt((energy + munition.energyDamage) + damage * ShieldEquipConsts.HULL_DAMAGE_FACTOR)) : null);

                float range = munition.lifeTime * gun.muzzleVelocity;
                float speed = gun.muzzleVelocity;
                if (!munition.motorID.IsEmpty())
                {
                    Archetype.MotorData? motor = Archetype.GetMotor(munition.motorID.get_id());
                    if (motor != null && motor.lifetime > 0.0f)
                    {
                        range = munition.seekerRange;
                        speed += (motor.lifetime - motor.delay) * motor.accel;
                    }
                }
                AppendStat(list, labels, 0x6D1, values ? UnitValue(ref text, FloatToInt(range), 0x6DF) : null);
                AppendStat(list, labels, 0x6D2, values ? UnitValue(ref text, FloatToInt(speed), 0x6E0) : null);
                float rate = gun.refireDelay > 0.0f ? 1.0f / gun.refireDelay : 0.0f;
                AppendStat(list, labels, 0x6D3, values ? FloatValue(ref text, rate) : null);
                if (munition.seeker != Archetype.Munition.SeekerType.None)
                    AppendStat(list, labels, 0x3D1, values ? FloatValue(ref text, munition.maxAngularVelocity) : null);
                else
                    AppendStat(list, labels, 0x6D4, values ? IntValue(ref text, FloatToInt(gun.powerUsage)) : null);
                break;
            }

            case Archetype.AClassType.MUNITION:
            case Archetype.AClassType.MINE:
            {
                if (arch.explosionArch.IsEmpty())
                    return;
                Archetype.Explosion? explosion = Archetype.GetExplosion(arch.explosionArch);
                if (explosion == null)
                    return;
                float hull = explosion.hullDamage;
                AppendStat(list, labels, 0x6CF, values ? IntValue(ref text, FloatToInt(hull)) : null);
                AppendStat(list, labels, 0x6D0, values ? IntValue(ref text,
                    FloatToInt(hull * ShieldEquipConsts.HULL_DAMAGE_FACTOR + explosion.energyDamage)) : null);
                AppendStat(list, labels, 0x6D5, values ? UnitValue(ref text, FloatToInt(explosion.radius), 0x6DF) : null);
                break;
            }

            case Archetype.AClassType.REPAIR_KIT:
                AppendStat(list, labels, 0x6DD, values ? IntValue(ref text, FloatToInt(arch.hitPoints)) : null);
                break;

            case Archetype.AClassType.SHIELD_BATTERY:
                AppendStat(list, labels, 0x6DE, values ? IntValue(ref text, FloatToInt(arch.hitPoints)) : null);
                break;

            case Archetype.AClassType.THRUSTER:
            {
                Archetype.Thruster thruster = (Archetype.Thruster)arch;
                AppendStat(list, labels, 0x3C6, values ? IntValue(ref text, FloatToInt(thruster.powerUsage)) : null);
                AppendStat(list, labels, 0x6DC, values ?
                    FloatValue(ref text, (thruster.maxForce + 48000.0f) * (1.0f / 600.0f)) : null);
                break;
            }

            case Archetype.AClassType.SHIELD_GENERATOR:
            {
                Archetype.ShieldGenerator shield = (Archetype.ShieldGenerator)arch;
                AppendClass(list, arch.get_hp_type(), labels, values, ref text);
                AppendStat(list, labels, 0x6D8, values ? IntValue(ref text, FloatToInt(shield.maxCapacity)) : null);
                AppendStat(list, labels, 0x6D9, values ? IntValue(ref text, FloatToInt(shield.regenerationRate)) : null);
                AppendStat(list, labels, 0x6DA, values ? IntValue(ref text, FloatToInt(shield.rebuildPowerDraw)) : null);
                break;
            }

            case Archetype.AClassType.COUNTER_MEASURE:
            case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
            {
                Archetype.CounterMeasure? measure = null;
                if (arch.get_class_type() == Archetype.AClassType.COUNTER_MEASURE_DROPPER)
                {
                    Archetype.Equipment? measureArch = Archetype.GetEquipmentByName(
                        ((Archetype.CounterMeasureDropper)arch).projectileArchID);
                    if (measureArch == null || measureArch.get_class_type() != Archetype.AClassType.COUNTER_MEASURE)
                        return;
                    measure = (Archetype.CounterMeasure)measureArch;
                }
                else
                    measure = (Archetype.CounterMeasure)arch;
                AppendStat(list, labels, 0x6D6, values ? UnitValue(ref text, FloatToInt(measure.range), 0x6DF) : null);
                if (values)
                    text = Text.Fit(CFormat.Swprintf("%d%%\n", measure.diversionPctg), 255);
                AppendStat(list, labels, 0x6D7, values ? text : null);
                break;
            }

            default:
                AppendStat(list, false, 0, null);
                break;
        }
    }
}
