using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetScanner : NeuroNetInventory, Event.IHandler
{
    public override bool IsScanner()
    {
        return true;
    }

    public EquipmentItemList Cargo = new();

    protected override void Destruct()
    {
        Cargo.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        bool result = base.Setup(parent, setup);
        if (result)
        {
            FindControls();
            if (Title != null)
            {
                Title.ReplaceTextIds(IdsScannerTitle);
            }
            if (JettisonButton != null)
            {
                JettisonButton.Hide();
            }
            if (CashText != null)
            {
                CashText.Hide();
            }
            if (CargoLabel != null)
            {
                CargoLabel.Hide();
            }
            if (FullCargoBar != null)
            {
                FullCargoBar.Hide();
                FullCargoBar = null;
            }
            SelectCategory(InventoryCategory.Commodities, true);
        }
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        return result;
    }

    public override void Update()
    {
        if (!MayOpen())
        {
            HandleCommand(WindowCommand.Hide, null, 0);
            return;
        }

        UpdateOwn();

        uint listedCount = 0;
        EquipmentItem? firstListedItem = null;
        foreach (EquipmentItem item in Cargo.Equip)
        {
            bool added = AddRow(ref listedCount, item.GetArchetypeId(), GetCategory(item), item.GetCount(), 0, 0, false,
                false, false, 1, StringId.None, false);
            if (firstListedItem == null && added)
            {
                firstListedItem = item;
            }
        }

        ShowInformation(ShowShip ? Items.ShipArchetypeId : (firstListedItem != null ? firstListedItem.GetArchetypeId() : ArchetypeId.None), StringId.None);
        UpdateRows(listedCount);

        if (listedCount != ListedRowCount)
        {
            SelectedRow = -1;
            if (ScrollBar != null)
            {
                ScrollBar.SetScrollRange(0, (int)(listedCount - 1));
            }
            if (FirstShownRow != 0 && FirstShownRow + VisibleRows > listedCount)
            {
                if (listedCount > VisibleRows)
                {
                    FirstShownRow = listedCount - VisibleRows;
                }
                else
                {
                    FirstShownRow = 0;
                }
                if (ScrollBar != null)
                {
                    ScrollBar.SetScrollPosition((int)(FirstShownRow * 10));
                }
            }
            ListedRowCount = listedCount;
            Update();
        }

        foreach (WindowControl? damage in RowDamage)
        {
            (damage ?? throw new global::System.InvalidOperationException("A row has no damage bar.")).Hide();
        }

        if (SelectedRow == -1)
        {
            ShowShip = true;
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == CloseButton)
                {
                    HandleCommand(WindowCommand.Hide, null, 0);
                    return true;
                }
                break;
        }
        return base.HandleMessage(message, sender, value);
    }

    public void SetCargo(EquipmentItemList cargo, ArchetypeId shipArchetypeId)
    {
        Items.ShipArchetypeId = shipArchetypeId;
        this.Cargo.CopyFrom(cargo);
        Update();
        FollowDealerShip();
    }

    public void ShowScan()
    {
        Show();
        FollowDealerShip();
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.EndScan);
            Close();
            return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable() || @event != UserCommand.Cancel)
        {
            return false;
        }
        InterfaceSound.PlayOrRestart(InterfaceSoundId.EndScan);
        Close();
        return true;
    }

    public static void Open(EquipmentItemList cargo, ArchetypeId shipArchetypeId)
    {
        NeuroNet.CloseWindow();
        if (!MayOpen())
        {
            return;
        }

        Window3D? window = WindowManager.CreateWindow("NN_Scanner", "NN_Scanner", null, null);
        if (window == null)
        {
            return;
        }

        NeuroNetScanner? scanner = (NeuroNetScanner?)window.AsControl();
        if (scanner != null)
        {
            scanner.MoveTo(s_scannerPosition);
            scanner.SetCargo(cargo, shipArchetypeId);
            scanner.ShowScan();
            InterfaceSound.PlayOrRestart(InterfaceSoundId.BeginScan);
        }
    }

    internal const StringId IdsScannerTitle = (StringId)0xBCB;

    internal static readonly Vector s_scannerPosition = new(0.0f, 0.076f, -1.288f);

    internal const uint VisibleRows = 5;

    internal static bool MayOpen()
    {
        return Space.GetPlayer() != null && WindowManager.Find("NeuroNetMissionMessage") == null &&
            WindowManager.Find("NN_Trade") == null && !NeuroNet.IsWindowOpen() && !WindowManager.NeuroNetDialogOpen &&
            !FrameTiming.IsSuspended() && !Letterbox.IsOn();
    }
}
