
namespace Liberty.Game.Content;
using static Liberty.Game.Content.LineParts_cpp;

public partial class GcsLine
{
    public virtual bool can_send()
    {
        return text != 0 && system != null && system.find_object(sender) != null && !lines.empty();
    }

    public virtual void send()
    {
        int count = lines.size();
        global::System.Span<uint> ids = stackalloc uint[16];
        for (int i = 0; i < count; i++)
        {
            ids[i] = lines[i];
        }

        if (costume != 0)
        {
            Costume appearance = new();
            Pub.GF.GetCostumeByID(costume, ref appearance);
            SendNpcComm(system, sender, receiver, ref ids[0], count, voice, sender_name, in appearance, text, 0.5f, true);
        }
        else
        {
            SendNpcComm(system, sender, receiver, ref ids[0], count, voice, sender_name,
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), text, 0.5f, true);
        }

        if (!Pub.SinglePlayer())
        {
            float time = get_length() + RECORD_EXTRA_TIME;
            uint line = lines.back();
            uint id = system.get_id();
            GcsManager.instance.add_record(id, sender, receiver, line, time);
        }
    }

    public virtual bool is_done(CommCompleteMessage done)
    {
        return system.get_id() == done.system && receiver == done.arg2 && sender == done.arg1 &&
            lines.back() == done.arg3;
    }

    public virtual float get_length()
    {
        uint id = voice;
        if (id == 0)
        {
            Pub.SpaceObj.GetVoiceID(sender, ref id);
        }

        float length = 0.0f;
        foreach (uint line in lines)
        {
            float part = GetVoiceLineLength(id, line);
            if (part == -1.0f)
            {
                return UNKNOWN_LINE_LENGTH;
            }
            length += part;
        }
        return length;
    }

    public void add_line(string name)
    {
        lines.push_back(Pub.GetNicknameId(Text.Fit(name, 64 - 1)));
    }
}

public partial class GcsPlayerLine
{
    public GcsPlayerLine(SystemInfo? sys) : base(sys, 0, 0)
    {
    }

    public override bool can_send()
    {
        foreach (uint client in clients)
        {
            MPlayer? player = FindPlayer(client);
            if (player != null && player.has_ship())
            {
                if (sender != 0 && Pub.SpaceObj.ExistsAndAlive(sender) != 0)
                {
                    return false;
                }
                return !lines.empty();
            }
        }
        return false;
    }

    public override void send()
    {
        int count = lines.size();
        global::System.Span<uint> ids = stackalloc uint[16];
        for (int i = 0; i < count; i++)
        {
            ids[i] = lines[i];
        }

        Costume buffer = new();
        scoped ref Costume appearance = ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>();
        if (costume != 0)
        {
            Pub.GF.GetCostumeByID(costume, ref buffer);
            appearance = ref buffer;
        }

        MPlayer? player = null;
        foreach (uint client in clients)
        {
            player = FindPlayer(client);
            if (player == null)
            {
                continue;
            }

            if (player.has_ship())
            {
                system = player.get_system();
                SendNpcComm(system, sender, player.get_ship_id(), ref ids[0], count, voice, sender_name, in appearance, text, 0.0f, false);
            }
            else
            {
                player = null;
            }
        }

        if (!Pub.SinglePlayer() && player != null)
        {
            float time = get_length() + RECORD_EXTRA_TIME;
            uint line = lines.back();
            uint ship = player.get_ship_id();
            uint id = system.get_id();
            GcsManager.instance.add_record(id, sender, ship, line, time);
        }
    }

    public override bool is_done(CommCompleteMessage done)
    {
        foreach (uint client in clients)
        {
            MPlayer? player = FindPlayerByShip(done.arg2);
            if (player != null && player.client == client && sender == done.arg1 && lines.back() == done.arg3)
            {
                return true;
            }
        }
        return false;
    }

    public override GcsCopyableLine? clone()
    {
        return Clone();
    }
}

public static partial class Globals
{

    public static bool UseSenderVoice(GcsLine line, uint flags)
    {
        Pub.SpaceObj.GetVoiceID(line.sender, ref line.voice);
        VoiceInfo? info = FindVoiceInfo(line.voice);
        if (info == null || !info.has(flags))
        {
            line.system = null;
            return false;
        }
        return true;
    }

    public static void BeginLine(GcsLine line, int count)
    {
        line.text = GCS_TEXT_BASE + (uint)count;
        line.lines.reserve(count);
    }

    public static void AddSingleLine(GcsLine line, uint flags, string? name)
    {
        if (!UseSenderVoice(line, flags))
        {
            return;
        }

        DrawSingleVariant();
        BeginLine(line, 1);
        line.add_line(GetLineVariant(name, "-", line.voice));
    }

    public static string GetLineVariant(string? line, string? suffix, uint voice)
    {
        string variant = "";
        GetLineVariant(line, suffix, voice, ref variant);
        return variant;
    }

    public static int GetLineVariant(string? line, string? suffix, uint voice, ref string variant)
    {
        string format = Text.Fit(CFormat.Sprintf("%s_%%02d%%s", line), 64 - 1);

        int result = -2;
        VoiceInfo? info = FindVoiceInfo(voice);
        if (info != null)
        {
            int count = info.get_line_count(Pub.GetNicknameId(line));
            if (count > 0)
            {
                variant = Text.Fit(CFormat.Sprintf(format, PickVariant(count), suffix), 64 - 1);
                return 0;
            }
            result = -3;
        }

        variant = "";
        return result;
    }

    public static int GetBasePrefix(uint @base, ref string prefix)
    {
        BaseInfo? info = FindBaseInfo(@base);
        if (info == null)
        {
            return -4;
        }
        prefix = Text.Fit(((CommReferrable)info).GetMsgIdPrefix(), 64 - 1);
        return 0;
    }

    public static int GetFactionPrefix(uint faction, ref string prefix)
    {
        FactionProps? info = FindFactionProps(faction);
        if (info == null)
        {
            return -4;
        }
        prefix = Text.Fit(((CommReferrable)info).GetMsgIdPrefix(), 64 - 1);
        return 0;
    }

    public static string GetFactionLine(ObjDistance? npc)
    {
        string line = "";
        if (GetFactionPrefix(npc.rep.get_affiliation(), ref line) != 0)
        {
            line = "gcs_refer_faction_player";
        }
        line = Text.Fit(line + "_short", 64 - 1);
        return line;
    }

    public static string GetDestinationLine(uint @object)
    {
        string line = "";
        uint @base = 0;
        Pub.SpaceObj.GetDockingTarget(@object, ref @base);
        if (@base != 0)
        {
            GetBasePrefix(@base, ref line);
        }
        else
        {
            uint type = 0;
            Pub.SpaceObj.GetType(@object, ref type);
            if ((type & OBJ_GATES) == 0)
            {
                return line;
            }

            uint system = 0, gate = 0;
            Pub.SpaceObj.GetJumpTarget(@object, ref system, ref gate);
            Pub.TranslateSystemToMsgIdPrefix(system, ref line);
        }

        line = Text.Fit(line + "-", 64 - 1);
        return line;
    }

    public static string GetShipLine(NpcDirectives? npc)
    {
        string line = "";
        Pub.TranslateShipToMsgIdPrefix(npc.ship_arch, ref line);
        return line;
    }

    public static string GetSystemLine(uint system)
    {
        string line = "";
        Pub.TranslateSystemToMsgIdPrefix(system, ref line);
        line = Text.Fit(line + "-", 64 - 1);
        return line;
    }

    public static string GetGoodLine(uint good)
    {
        string line = "";
        Pub.TranslateGoodToMsgIdPrefix(good, ref line);
        return line;
    }

    public static string NumberLine(string? line, bool plural, string? suffix)
    {
        string text = Text.Fit(CFormat.Sprintf("%s%s%s", line, plural ? "_p" : "_s", suffix), 64 - 1);
        return text;
    }

    public static string NumberText(int number, string? suffix)
    {
        string line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d%s", number, suffix), 64 - 1);
        return line;
    }

    public static string DockTypeLine(int dock_type, string? suffix)
    {
        string line = "";
        switch (dock_type)
        {
            case (int)TERMINAL_BERTH:
                line = Text.Fit(CFormat.Sprintf("gcs_dockrequest_todock%s", suffix), 64 - 1);
                break;

            case (int)TERMINAL_MOOR_SMALL:
            case (int)TERMINAL_MOOR_MEDIUM:
            case (int)TERMINAL_MOOR_LARGE:
                line = Text.Fit(CFormat.Sprintf("gcs_dockrequest_tomoor%s", suffix), 64 - 1);
                break;

            case (int)TERMINAL_RING:
                line = Text.Fit(CFormat.Sprintf("gcs_dockrequest_toland%s", suffix), 64 - 1);
                break;
        }
        return line;
    }

    public static string DockClearLine(int dock_type, uint voice)
    {
        string line = "";
        switch (dock_type)
        {
            case (int)TERMINAL_BERTH:
                line = "gcs_docklaunch_clear_berth";
                break;

            case (int)TERMINAL_MOOR_SMALL:
            case (int)TERMINAL_MOOR_MEDIUM:
            case (int)TERMINAL_MOOR_LARGE:
                line = "gcs_docklaunch_clear_moor";
                break;

            case (int)TERMINAL_RING:
                line = "gcs_docklaunch_clear_ring";
                break;
        }
        return GetLineVariant(line, "-", voice);
    }

    public static string FleeReasonLine(int reason, uint voice)
    {
        switch (reason)
        {
            case 0:
                return GetLineVariant("gcs_combat_fleereason_tough", "-", voice);

            case 2:
                return GetLineVariant("gcs_combat_fleereason_damaged", "-", voice);

            case 3:
                return GetLineVariant("gcs_combat_fleereason_noweapons", "-", voice);

            default:
                return GetLineVariant("gcs_combat_fleereason_other", "-", voice);
        }
    }

    public static string HealthLine(uint ship, uint voice)
    {
        float health = 0.0f;
        Pub.SpaceObj.GetRelativeHealth(ship, ref health);
        if (health < 0.3)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagelarge", "-", voice);
        }
        if (health < 0.75)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagemedium", "-", voice);
        }
        if (health < 1.0)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagesmall", "-", voice);
        }
        return GetLineVariant("gcs_fidget_saystatus_damagenone", "-", voice);
    }

    public static string GetCallSignLine(int part, NpcDirectives? ship, string? suffix)
    {
        NpcShip? npc = ship.is_npc_ship() ? (NpcShip)ship : null;
        string line = "";
        switch (part)
        {
            case CALLSIGN_KIND:
                if (npc != null)
                {
                    switch (npc.get_behavior_type())
                    {
                        case MB_TRADE:
                            line = InGroup(npc) ? "gcs_dhail_mbid_traders" : "gcs_dhail_mbid_trader";
                            AddLegality(ref line, npc);
                            break;

                        case MB_PATROL_PATH:
                        case MB_WANDER:
                        case MB_PATROL_GUIDE:
                            line = InGroup(npc) ? "gcs_dhail_mbid_patrollers" : "gcs_dhail_mbid_patrol";
                            AddLegality(ref line, npc);
                            break;
                    }
                }
                break;

            case CALLSIGN_DESIGNATION:
                if (npc != null)
                {
                    int designation = 0;
                    if (npc.get_ship_rep().get_first_name(ref designation))
                    {
                        line = Text.Fit(CFormat.Sprintf("gcs_refer_formationdesig_%02d", designation - FORMATION_DESIGNATION_BASE), 64 - 1);
                    }
                }
                else
                {
                    line = "gcs_refer_formationdesig_01";
                }
                break;

            case CALLSIGN_WING:
                if (npc != null)
                {
                    int number = 0;
                    if (npc.get_ship_rep().get_last_name(ref number))
                    {
                        if (suffix != null)
                        {
                            line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d%s", number, suffix), 64 - 1);
                        }
                        else
                        {
                            line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d", number), 64 - 1);
                        }
                    }
                }
                else
                {
                    MPlayer? player = FindPlayerByShip(ship.get_id());
                    if (player != null)
                    {
                        line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d", (player.get_client() - 1) % 20 + 1), 64 - 1);
                    }
                }
                break;

            case CALLSIGN_NUMBER:
                if (npc != null)
                {
                    int number = 0;
                    npc.get_ship_rep().get_wing_number(ref number);
                    line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d-", number), 64 - 1);
                }
                else
                {
                    line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d-", 1), 64 - 1);
                }
                break;
        }
        return line;
    }

    public static void GetNumberLines(int number, string? suffix, StdVector<string> lines)
    {
        lines.reserve(3);

        if (number == 0)
        {
            lines.push_back(NumberText(number, suffix));
            return;
        }

        for (bool last = true; number > 0; number /= 10)
        {
            string line = Text.Fit(CFormat.Sprintf("gcs_misc_number_%d", number % 10), 64 - 1);
            if (last)
            {
                line = Text.Fit(line + suffix, 64 - 1);
                last = false;
            }
            lines.insert(lines.begin(), line);
        }
    }

    public static void GetRoute(NpcShip? npc, ref uint home, ref uint destination)
    {
        BaseInfo? home_base = null;
        BaseInfo? destination_base = null;
        npc.get_behavior().get_route(ref home, ref destination, ref home_base, ref destination_base);
    }

    public static int GetWaypointsLeft(NpcShip? npc)
    {
        return ((RouteBehavior)npc.get_behavior()).get_waypoints_left();
    }
}

internal static partial class LineParts_cpp
{
    internal const float RECORD_EXTRA_TIME = 1.25f;
    internal const float UNKNOWN_LINE_LENGTH = 5.0f;
    internal const int FORMATION_DESIGNATION_BASE = 197807;

    internal static int PickVariant(int count)
    {
        float max = (float)count;
        return DoubleToInt(global::System.Math.Floor(max - global::System.Math.Cos(CRuntime.rand() / 32768.0f * (MathConstants.Pi / 2.0)) * (max - 1.0f) + 0.5));
    }

    internal static void AddLegality(ref string line, NpcShip? npc)
    {
        FactionProps? props = FindFactionProps(npc.rep.get_affiliation());
        if (props == null)
        {
            line = "";
        }
        else if (props.legality == 1)
        {
            line = Text.Fit(line + "_leg", 64 - 1);
        }
        else
        {
            line = Text.Fit(line + "_ill", 64 - 1);
        }
    }
}
