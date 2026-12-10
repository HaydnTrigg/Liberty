
namespace Liberty.Game.Content;
using static Liberty.Game.Content.TalkLines_cpp;

public partial class GcsTradeRumor
{
    public GcsTradeRumor(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_FIDGET, "gcs_fidget_traderumor");
    }
}

public partial class GcsTalkCargo
{
    public GcsTalkCargo(SystemInfo? sys, uint from, uint to, uint good) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VOICE_FIDGET))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 3);
        add_line(GetLineVariant("gcs_fidget_trade_ihear", "+", voice));
        add_line(GetGoodLine(good));
        add_line(GetLineVariant("gcs_fidget_talkcargo", "-", voice));
    }
}

public partial class GcsTradeSimple
{
    public GcsTradeSimple(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_FIDGET, "gcs_fidget_trade_simple");
    }
}

public partial class GcsAskStatus
{
    public GcsAskStatus(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_FIDGET))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 8);
        add_line(GetLineVariant("gcs_misc_attentionallwingmen", "+", voice));
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        add_line(GetLineVariant("gcs_fidget_whatstatus", "-", voice));
    }
}

public partial class GcsSayStatus
{
    public GcsSayStatus(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_FIDGET))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 6);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        add_line(HealthLine(npc.get_id(), voice));
    }
}

public partial class GcsPatrolRumor
{
    public GcsPatrolRumor(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_FIDGET, "gcs_fidget_patrolrumor");
    }
}

public partial class GcsFidgetPatrol
{
    public GcsFidgetPatrol(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_FIDGET, "gcs_fidget_patrolsimple");
    }
}

public partial class GcsWaypointQuery
{
    public GcsWaypointQuery(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_FIDGET))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 7);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        add_line(GetLineVariant("gcs_fidget_patrol_wpremainquery", "-", voice));
    }
}

public partial class GcsWaypointAnswer
{
    public GcsWaypointAnswer(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VOICE_FIDGET))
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

        DrawSingleVariant();
        BeginLine(this, 3);
        lines.push_back(Pub.GetNicknameId(count == 1 ? "gcs_patrol_wehaveonly+" : "gcs_patrol_wehave+"));
        add_line(NumberText(count, ""));
        lines.push_back(Pub.GetNicknameId(count == 1 ? "gcs_patrol_morewptogo-" : "gcs_patrol_morewpstogo-"));
    }
}

public partial class GcsHailBlowoff
{
    public GcsHailBlowoff(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_HAIL_HAILEE, "gcs_phail_blowoff");
    }
}

public partial class GcsHailCombatBlowoff
{
    public GcsHailCombatBlowoff(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_HAIL_HAILEE, "gcs_phail_combatblowoff");
    }
}

public partial class GcsThisIs
{
    public GcsThisIs(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VOICE_HAIL_HAILEE))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
    }
}

internal static partial class TalkLines_cpp
{
}
