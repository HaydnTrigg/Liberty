
namespace Liberty.Game.Content;
using static Liberty.Game.Content.CombatLines_cpp;

public partial class GcsCombatDeathSympathy
{
    public GcsCombatDeathSympathy(SystemInfo? sys, uint from) : base(sys, from, 0)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_deathsympathy");
    }
}

public partial class GcsCombatScream
{
    public GcsCombatScream(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseCombatVoice(this))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant("gcs_combat_scream", "-", voice));
    }
}

public partial class GcsCombatBrag
{
    public GcsCombatBrag(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_brag");
    }
}

public partial class GcsCombatTakingDamage
{
    public GcsCombatTakingDamage(SystemInfo? sys, uint from, uint to, float health) : base(sys, from, to)
    {
        if (!UseCombatVoice(this))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant(health < 0.49 ? "gcs_combat_taking_damage_worst" : "gcs_combat_taking_damage", "-", voice));
    }
}

public partial class GcsCombatInflictingDamage
{
    public GcsCombatInflictingDamage(SystemInfo? sys, uint from, uint to, float health) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel1))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 1);
        add_line(GetLineVariant(health < 0.33 ? "gcs_combat_inflicting_damage_worst" : "gcs_combat_inflicting_damage", "-",
            voice));
    }
}

public partial class GcsCombatInsights
{
    public GcsCombatInsights(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_insights");
    }
}

public partial class GcsCombatHasInsights
{
    public GcsCombatHasInsights(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_hasinsights");
    }
}

public partial class GcsCombatTakingLead
{
    public GcsCombatTakingLead(SystemInfo? sys, uint from) : base(sys, from, 0)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 6);
        lines.Add(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.Add(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, null));
        add_line(GetLineVariant("gcs_combat_takinglead", "-", voice));
    }
}

public partial class GcsCombatEngage
{
    public GcsCombatEngage(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_order_engage");
    }
}

public partial class GcsCombatNoEngage
{
    public GcsCombatNoEngage(SystemInfo? sys, uint from, uint to, int reason) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_combat_order_noengage", "-", voice));
        lines.Add(Pub.GetNicknameId(reason == 2 ? "gcs_combat_noengagereason_tootough_01-" :
            "gcs_combat_noengagereason_toofar_01-"));
    }
}

public partial class GcsCombatEnemySighted
{
    public GcsCombatEnemySighted(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_enemysighted");
    }
}

public partial class GcsCombatAskEngage
{
    public GcsCombatAskEngage(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel2, "gcs_combat_askengage");
    }
}

public partial class GcsCombatEngaging
{
    public GcsCombatEngaging(SystemInfo? sys, uint from, uint to) : base(sys, from, 0)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        NpcDirectives? target = sys.find_ship(to);
        if (target == null)
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        add_line(GetLineVariant("gcs_combat_engaging", "+", voice));
        add_line(GetFactionLine(target));
        if (lines[^1] == 0)
        {
            system = null;
            return;
        }

        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, target, null));
        if (lines[^1] == 0)
        {
            system = null;
            return;
        }

        add_line(GetCallSignLine(CALLSIGN_WING, target, "-"));
        if (lines[^1] == 0)
        {
            system = null;
        }
    }
}

public partial class GcsCombatNoEngaging
{
    public GcsCombatNoEngaging(SystemInfo? sys, uint from, uint to, int reason) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_combat_noengaging", "+", voice));
        lines.Add(Pub.GetNicknameId(reason == 2 ? "gcs_combat_noengagereason_tootough_01-" :
            "gcs_combat_noengagereason_toofar_01-"));
    }
}

public partial class GcsCombatRejoiningForm
{
    public GcsCombatRejoiningForm(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_rejoiningform");
    }
}

public partial class GcsCombatDisengage
{
    public GcsCombatDisengage(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel1))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_combat_order_disengage", "-", voice));
        add_line(GetLineVariant("gcs_combat_announce_allclear", "-", voice));
    }
}

public partial class GcsCombatAllClear
{
    public GcsCombatAllClear(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_allclear");
    }
}

public partial class GcsCombatResumeTrade
{
    public GcsCombatResumeTrade(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VoiceFlags.CombatLevel3))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 3);
        add_line(GetLineVariant("gcs_combat_resume_trade", "+", voice));
        lines.Add(Pub.GetNicknameId("gcs_misc_to"));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(home));
    }
}

public partial class GcsCombatResumePatrol
{
    public GcsCombatResumePatrol(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel2, "gcs_combat_resume_patrol");
    }
}

public partial class GcsCombatRetreat
{
    public GcsCombatRetreat(SystemInfo? sys, uint from, uint to, int reason) : base(sys, from, to)
    {
        NpcShip? npc = sys.find_npc_ship(sender);
        if (npc == null || npc.get_behavior() == null || !UseSenderVoice(this, VoiceFlags.CombatLevel3))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        add_line(GetLineVariant("gcs_misc_attentionallwingmen", "+", voice));
        add_line(GetLineVariant("gcs_combat_order_retreattowards", "+", voice));

        uint home = 0, destination = 0;
        GetRoute(npc, ref home, ref destination);
        add_line(GetDestinationLine(home));
        add_line(FleeReasonLine(reason, voice));
    }
}

public partial class GcsCombatFlee
{
    public GcsCombatFlee(SystemInfo? sys, uint from, uint to, int reason) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_combat_announce_flee", "-", voice));
        add_line(FleeReasonLine(reason, voice));
    }
}

public partial class GcsCombatFriendlyFire
{
    public GcsCombatFriendlyFire(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_ff");
    }
}

public partial class GcsCombatDrift
{
    public GcsCombatDrift(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.CombatLevel1, "gcs_combat_announce_combatdrift");
    }
}

public partial class GcsAcknowledge
{
    public GcsAcknowledge(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VoiceFlags.MiscChatter, "gcs_misc_ack");
    }
}

public partial class GcsCombatAskForHelp
{
    public GcsCombatAskForHelp(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(receiver);
        if (npc == null || !UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
        add_line(GetLineVariant("gcs_combat_askforhelp", "-", voice));
    }
}

public partial class GcsCombatComingIn
{
    public GcsCombatComingIn(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        if (npc == null || !UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 2);
        add_line(GetLineVariant("gcs_misc_ack", "-", voice));
        add_line(GetLineVariant(NumberLine("gcs_combat_comingin", InGroup(npc), ""), "-", voice));
    }
}

public partial class GcsCombatOfferHelp
{
    public GcsCombatOfferHelp(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        NpcDirectives? other = sys.find_ship(receiver);
        if (npc == null || other == null || !UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 9);
        lines.Add(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.Add(Pub.GetNicknameId("gcs_misc_to"));
        add_line(GetFactionLine(other));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, other, null));
        add_line(GetCallSignLine(CALLSIGN_WING, other, "-"));
        add_line(GetLineVariant("gcs_combat_offerhelp", "-", voice));
    }
}

public partial class GcsStationAllClear
{
    public GcsStationAllClear(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatDock))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 4);
        add_line(GetLineVariant("gcs_combat_attentionallunits", "-", voice));
        lines.Add(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetDestinationLine(sender));
        add_line(GetLineVariant("gcs_combat_announce_allclear", "-", voice));
    }
}

public partial class GcsStationEngage
{
    public GcsStationEngage(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        if (!UseSenderVoice(this, VoiceFlags.CombatDock))
        {
            return;
        }

        string @base = GetDestinationLine(sender);
        if (@base.Length == 0)
        {
            return;
        }

        switch (RandomIndex(2))
        {
            case 0:
                BeginLine(this, 1);
                add_line(GetLineVariant("gcs_combat_manturrets", "-", voice));
                break;

            case 1:
                BeginLine(this, 4);
                add_line(GetLineVariant("gcs_combat_attentionallunits", "-", voice));
                lines.Add(Pub.GetNicknameId("gcs_misc_thisis+"));
                add_line(@base);
                add_line(GetLineVariant("gcs_combat_announce_engage", "-", voice));
                break;
        }
    }
}

internal static partial class CombatLines_cpp
{
    internal static bool UseCombatVoice(GcsLine line)
    {
        ObjectType type = OBJ_NONE;
        Pub.SpaceObj.GetVoiceID(line.sender, ref line.voice);
        VoiceInfo? info = FindVoiceInfo(line.voice);
        Pub.SpaceObj.GetType(line.sender, ref type);

        VoiceFlags flags = (type & OBJ_SHIPS) != 0 ? VoiceFlags.CombatLevel1 : VoiceFlags.CombatDock;
        if (info == null || !info.has(flags))
        {
            line.system = null;
            return false;
        }
        return true;
    }
}
