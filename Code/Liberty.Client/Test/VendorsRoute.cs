using System;
using Liberty.Client.Bases;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Test;

public static class VendorsRoute
{
    public static readonly TestRoute Route = new() { Name = "vendors", Start = Start, Update = Update };

    public static readonly TestRoute Dealers = new() { Name = "dealers", Start = StartDealers, Update = Update };

    internal const ulong RoomTime = 15000;

    internal const ulong SettleTime = 300;

    internal const ulong WindowTime = 8000;

    public class Vendor
    {
        public string? Room;

        public HotspotBehavior EntryBehavior;

        public string? Name;

        public bool Dealer;
    }

    internal static readonly Vendor[] s_vendors = new Vendor[]
    {
        new Vendor { Room = "Bar", EntryBehavior = HotspotBehavior.MissionVendor, Name = "NN_MissionVendor", Dealer = false },
        new Vendor { Room = "Bar", EntryBehavior = HotspotBehavior.NewsVendor, Name = "NN_News", Dealer = false },
        new Vendor { Room = "ShipDealer", EntryBehavior = HotspotBehavior.StartShipDealer, Name = "NN_ShipTrader", Dealer = false },
    };
    internal static readonly Vendor[] s_dealers = new Vendor[]
    {
        new Vendor { Room = "Trader", EntryBehavior = HotspotBehavior.StartDealer, Name = "NN_Dealer", Dealer = true },
        new Vendor { Room = "Equipment", EntryBehavior = HotspotBehavior.StartEquipDealer, Name = "NN_Dealer", Dealer = true },
    };

    public enum Step
    {
        StepLoad,

        StepToBase,

        StepToRoom,

        StepSettle,

        StepOpening,

        StepClosing,

        StepDone,
    }

    internal static Vendor[] s_routeVendors = s_vendors;

    internal static int s_vendorCount = s_vendors.Length;

    internal static Step s_step;

    internal static ulong s_stepStart;

    internal static int s_vendorIndex;

    internal static RoomId s_room;

    internal static void Next(Step next)
    {
        s_step = next;
        s_stepStart = Autopilot.GameNow;
    }

    internal static void Fail(string? what)
    {
        string why = $"{s_routeVendors[s_vendorIndex].Name} did not {what} in the {s_routeVendors[s_vendorIndex].Room}";
        TestDriver.Finish(false, why);
    }

    internal static bool IsShown(string? name)
    {
        Window3D? window = WindowManager.Find(name);
        return window != null && window.Visible;
    }

    internal static bool Idle() =>
        TestDriver.IdleInBase() && LocationController.Instance.CurrentRoom == s_room && LocationController.Instance.IsRoomLoaded(s_room) &&
            WindowManager.Find("NavBar") != null && !NavBar.IsAnimating() && !NavBar.IsVendorOpen() &&
            !NeuroNet.IsWindowOpen() && WindowManager.Find("NN_Dealer") == null;

    internal static bool IsOpen(Vendor asked) =>
        IsShown(asked.Name) && !NavBar.IsAnimating() && (!asked.Dealer || (NeuroNet.IsWindowOpen() &&
            IsShown("NN_Inventory")));

    internal static bool IsClosed(Vendor asked) => WindowManager.Find(asked.Name) == null && !NavBar.IsAnimating() && !NeuroNet.IsWindowOpen();

    internal static void ToRoom()
    {
        s_room = TestDriver.FindRoom(s_routeVendors[s_vendorIndex].Room);
        if (s_room == RoomId.None)
        {
            string why = $"the save's base has no room {s_routeVendors[s_vendorIndex].Room}";
            TestDriver.Finish(false, why);
            return;
        }
        if (LocationController.Instance.CurrentRoom != s_room)
        {
            LocationController.Instance.GoToLocationLater(s_room, 0.0f, true);
        }
        Next(Step.StepToRoom);
    }

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
            Next(Step.StepToBase);
        }
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepLoad:
            case Step.StepDone:
                break;
            case Step.StepToBase:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Report("in the base");
                    ToRoom();
                }
                break;
            case Step.StepToRoom:
                if (Idle())
                {
                    TestDriver.Report($"in the {s_routeVendors[s_vendorIndex].Room}");
                    Next(Step.StepSettle);
                }
                else if (Autopilot.GameNow - s_stepStart > RoomTime)
                {
                    Fail("get its room");
                }
                break;
            case Step.StepSettle:
                if (!Idle())
                {
                    s_stepStart = Autopilot.GameNow;
                }
                else if (Autopilot.GameNow - s_stepStart > SettleTime)
                {
                    NavBar.SelectEntryOfBehavior(s_routeVendors[s_vendorIndex].EntryBehavior);
                    Next(Step.StepOpening);
                }
                break;
            case Step.StepOpening:
                if (IsOpen(s_routeVendors[s_vendorIndex]))
                {
                    TestDriver.Report($"{s_routeVendors[s_vendorIndex].Name} open in the {s_routeVendors[s_vendorIndex].Room}");
                    TestDriver.PostKey(VirtualKey.Escape);
                    Next(Step.StepClosing);
                }
                else if (Autopilot.GameNow - s_stepStart > WindowTime)
                {
                    Fail("open");
                }
                break;
            case Step.StepClosing:
                if (IsClosed(s_routeVendors[s_vendorIndex]))
                {
                    if (++s_vendorIndex == s_vendorCount)
                    {
                        Next(Step.StepDone);
                        TestDriver.Finish(true, null);
                    }
                    else if (TestDriver.FindRoom(s_routeVendors[s_vendorIndex].Room) == s_room)
                    {
                        Next(Step.StepSettle);
                    }
                    else
                    {
                        ToRoom();
                    }
                }
                else if (Autopilot.GameNow - s_stepStart > WindowTime)
                {
                    Fail("close");
                }
                break;
        }
    }

    internal static void StartDealers()
    {
        s_routeVendors = s_dealers;
        s_vendorCount = s_dealers.Length;
        Start();
    }
}
