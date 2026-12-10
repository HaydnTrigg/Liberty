
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ScanLines_cpp;

public partial class GcsScanAnnounce
{
    public GcsScanAnnounce(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        NpcDirectives? npc = sys.find_ship(sender);
        NpcDirectives? target = sys.find_ship(receiver);
        if (npc == null || target == null || !UseSenderVoice(this, VOICE_SCAN))
        {
            system = null;
            return;
        }

        DrawSingleVariant();
        BeginLine(this, 11);
        lines.push_back(Pub.GetNicknameId("gcs_misc_thisis+"));
        add_line(GetFactionLine(npc));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, null));
        add_line(GetCallSignLine(CALLSIGN_WING, npc, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_to"));
        add_line(GetFactionLine(target));
        add_line(GetCallSignLine(CALLSIGN_DESIGNATION, target, null));
        add_line(GetCallSignLine(CALLSIGN_WING, target, null));
        lines.push_back(Pub.GetNicknameId("gcs_misc_dash"));
        add_line(GetCallSignLine(CALLSIGN_NUMBER, target, null));
        add_line(GetLineVariant("gcs_scan_announce", "-", voice));
    }
}

public partial class GcsScanNothingFound
{
    public GcsScanNothingFound(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_nothingfound");
    }
}

public partial class GcsScanOrderDrop
{
    public GcsScanOrderDrop(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_orderdrop");
    }
}

public partial class GcsScanRefuse
{
    public GcsScanRefuse(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_refuse");
    }
}

public partial class GcsScanComply
{
    public GcsScanComply(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_comply");
    }
}

public partial class GcsScanAngry
{
    public GcsScanAngry(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_angry");
    }
}

public partial class GcsScanHappy
{
    public GcsScanHappy(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_happy");
    }
}

public partial class GcsScanLootDestroyed
{
    public GcsScanLootDestroyed(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
        AddSingleLine(this, VOICE_SCAN, "gcs_scan_lootdestroyed");
    }
}

internal static partial class ScanLines_cpp
{
}
