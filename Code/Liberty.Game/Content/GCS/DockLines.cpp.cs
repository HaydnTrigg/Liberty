
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DockLines_cpp;

public partial class GcsDockRequest
{
    public GcsDockRequest(SystemInfo? sys, uint from, uint to, int dock_type) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 10);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_to"));
        add_line(GetDestinationLine(receiver));
        add_line(GetLineVariant("gcs_dockrequest_request", "+", voice));
        add_line(DockTypeLine(dock_type, "-"));
    }
}

public partial class GcsDockHostile
{
    public GcsDockHostile(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant("gcs_dockrequest_responsehostile", "-", voice));
    }
}

public partial class GcsDockGranted
{
    public GcsDockGranted(SystemInfo? sys, uint from, uint to, int dock_type, int number) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            return;
        }

        if (dock_type == (int)TERMINAL_RING)
        {
            BeginLine(this, 6);
            add_line(GetLineVariant("gcs_misc_ack", "-", voice));
            lines.push_back(Pub.GetNicknameId("gcs_dockrequest_yourrequest+"));
            lines.push_back(Pub.GetNicknameId("gcs_dockrequest_toland"));
            add_line(GetLineVariant("gcs_dockrequest_granted", "-", voice));
            add_line(GetLineVariant("gcs_dockrequest_proceed", "+", voice));
            lines.push_back(Pub.GetNicknameId("gcs_dockrequest_toland-"));
            return;
        }

        BeginLine(this, number <= 20 ? 7 : 8);
        add_line(GetLineVariant("gcs_misc_ack", "-", voice));
        lines.push_back(Pub.GetNicknameId("gcs_dockrequest_yourrequest+"));
        add_line(DockTypeLine(dock_type, ""));
        add_line(GetLineVariant("gcs_dockrequest_granted", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_proceed", "+", voice));
        add_line(DockTypeLine(dock_type, "_number"));

        if (number <= 20)
        {
            add_line(NumberText(number + 1, "-"));
        }
        else
        {
            StdVector<string> digits = new();
            GetNumberLines(number + 1, "-", digits);
            add_line(digits[0]);
            add_line(digits[1]);
        }
    }
}

public partial class GcsDockStandby
{
    public GcsDockStandby(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        add_line(GetLineVariant("gcs_misc_ack", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_standby", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_delayedreason", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_willbecleared", "-", voice));
    }
}

public partial class GcsDockDenied
{
    public GcsDockDenied(SystemInfo? sys, uint from, uint to, int dock_type) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 5);
        add_line(GetLineVariant("gcs_misc_ack", "-", voice));
        lines.push_back(Pub.GetNicknameId("gcs_dockrequest_yourrequest+"));
        add_line(DockTypeLine(dock_type, ""));
        add_line(GetLineVariant("gcs_dockrequest_denied", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_nofit", "-", voice));
    }
}

public partial class GcsDockCleared
{
    public GcsDockCleared(SystemInfo? sys, uint from, uint to, int dock_type) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(receiver);
        if (npc == null || !UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 7);
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        add_line(GetLineVariant("gcs_dockrequest_nowcleared", "+", voice));
        add_line(DockTypeLine(dock_type, "-"));
    }
}

public partial class GcsJumpGateOpen
{
    public GcsJumpGateOpen(SystemInfo? sys, uint from, uint to, uint destination) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 3);
        add_line(GetLineVariant("gcs_dockrequest_jumpgateopen", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_goingto", "+", voice));
        add_line(GetSystemLine(destination));
    }
}

public partial class GcsJumpGateDelayed
{
    public GcsJumpGateDelayed(SystemInfo? sys, uint from, uint to, uint destination) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_dockrequest_jumpgatedelayed", "-", voice));
        add_line(GetSystemLine(destination));
    }
}

public partial class GcsJumpGateReady
{
    public GcsJumpGateReady(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant("gcs_dockrequest_jumpgateopenafterdelay", "-", voice));
    }
}

public partial class GcsTradeLaneStart
{
    public GcsTradeLaneStart(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant("gcs_dockrequest_tradelanestart", "-", voice));
    }
}

public partial class GcsTradeLaneStop
{
    public GcsTradeLaneStop(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_DOCKREQUEST_DOCKER))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_dockrequest_thisourstop", "-", voice));
        add_line(GetLineVariant("gcs_dockrequest_thankshelp", "-", voice));
    }
}

public partial class GcsDockLaunch
{
    public GcsDockLaunch(SystemInfo? sys, uint from, uint to, int dock_type) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(receiver);
        if (npc == null || !UseSenderVoice(this, VOICE_DOCKREQUEST_DOCK))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 9);
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetDestinationLine(sender));
        add_line(DockClearLine(dock_type, voice));
        add_line(GetLineVariant("gcs_misc_wellwish", "-", voice));
    }
}

public partial class GcsDockHail
{
    public GcsDockHail(SystemInfo? sys, uint from, uint to, float attitude) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(receiver);
        if (npc == null || !UseSenderVoice(this, VOICE_HAIL_DOCK))
        {
            system = null;
            return;
        }

        if (attitude > REP_HOSTILE)
        {
            switch (RandomIndex(2))
            {
                case 0:
                    BeginLine(this, 6);
                    lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
                    add_line(GetDestinationLine(sender));
                    lines.push_back(Pub.GetNicknameId("gcs_misc_to"));
                    add_line(GetShipLine(npc));
                    add_line(GetCallSignLine(CALLSIGN_KIND, npc, null));
                    add_line(GetLineVariant("gcs_dockhail_dock_idreq", "-", voice));
                    break;

                case 1:
                    BeginLine(this, 7);
                    lines.push_back(Pub.GetNicknameId("gcs_dockhail_dock_incoming+"));
                    add_line(GetShipLine(npc));
                    add_line(GetCallSignLine(CALLSIGN_KIND, npc, null));
                    lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
                    add_line(GetDestinationLine(sender));
                    add_line(GetLineVariant("gcs_dockhail_dock_hailmethod", "-", voice));
                    add_line(GetLineVariant("gcs_dockhail_dock_idreq", "-", voice));
                    break;
            }
        }
        else
        {
            BeginLine(this, 4);
            lines.push_back(Pub.GetNicknameId("gcs_dockhail_dock_incoming+"));
            add_line(GetShipLine(npc));
            add_line(GetCallSignLine(CALLSIGN_KIND, npc, null));
            add_line(GetLineVariant("gcs_dhail_nopermission", "-", voice));
        }
    }
}

public partial class GcsDockHailReceived
{
    public GcsDockHailReceived(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(receiver);
        if (npc == null || !UseSenderVoice(this, VOICE_HAIL_DOCK))
        {
            system = null;
            return;
        }

        BeginLine(this, 5);
        add_line(GetLineVariant("gcs_dockhail_dock_transreceived", "+", voice));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
        add_line(GetLineVariant("gcs_dockhail_dock_whereheaded", "+", voice));
    }
}

public partial class GcsDockHailAnswer
{
    public GcsDockHailAnswer(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 5);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
        add_line(GetLineVariant("gcs_dockhail_hailee_datasubmit", "-", voice));
    }
}

public partial class GcsDockHailAngry
{
    public GcsDockHailAngry(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant("gcs_dhail_angry_response", "-", voice));
    }
}

public partial class GcsGoingTo
{
    public GcsGoingTo(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant(NumberLine("gcs_misc_goingto", InGroup(npc), ""), "+", voice));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(destination));
    }
}

public partial class GcsPatrolHome
{
    public GcsPatrolHome(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant(NumberLine("gcs_patrol_idhome", InGroup(npc), ""), "+", voice));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(home));
    }
}

public partial class GcsPatrolWaypoints
{
    public GcsPatrolWaypoints(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        int count = GetWaypointsLeft(npc);
        if (count == 0)
        {
            BeginLine(this, 1);
            add_line(GetLineVariant(NumberLine("gcs_patrol_finished", InGroup(npc), ""), "-", voice));
            return;
        }

        BeginLine(this, 3);
        if (InGroup(npc))
        {
            lines.push_back(Pub.GetNicknameId(count == 1 ? "gcs_patrol_wehaveonly+" : "gcs_patrol_wehave+"));
        }
        else
        {
            lines.push_back(Pub.GetNicknameId(count == 1 ? "gcs_patrol_ihaveonly+" : "gcs_patrol_ihave+"));
        }
        add_line(NumberText(count, ""));
        lines.push_back(Pub.GetNicknameId(count == 1 ? "gcs_patrol_morewptogo-" : "gcs_patrol_morewpstogo-"));
    }
}

public partial class GcsTradeCargo
{
    public GcsTradeCargo(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);

        TradeBehavior trade = (TradeBehavior)npc.get_behavior();
        uint good = trade.get_good();
        if (good != 0)
        {
            add_line(GetLineVariant(NumberLine("gcs_trade_carrying", InGroup(npc), ""), "+", voice));
            add_line(GetGoodLine(good));
        }
        else
        {
            uint wanted = trade.get_wanted_good();
            if (wanted == 0)
            {
                system = null;
                return;
            }
            add_line(GetLineVariant(NumberLine("gcs_trade_wanttoget", InGroup(npc), ""), "+", voice));
            add_line(GetGoodLine(wanted));
        }
        lines.push_back(Pub.GetNicknameId(good != 0 ? "gcs_misc_to" : "gcs_misc_from"));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(destination));
    }
}

public partial class GcsTradeHome
{
    public GcsTradeHome(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant(NumberLine("gcs_trade_idhome", InGroup(npc), ""), "+", voice));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(home));
    }
}

internal static partial class DockLines_cpp
{
}
