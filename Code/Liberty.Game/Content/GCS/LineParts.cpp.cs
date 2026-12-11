
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.LineParts_cpp;

public partial class GcsLine
{
    public virtual bool can_send()
    {
        return text != 0 && system != null && system.find_object(sender) != null && lines.Count != 0;
    }

    public virtual void send()
    {
        int count = lines.Count;
        global::System.Span<uint> ids = stackalloc uint[16];
        for (int i = 0; i < count; i++)
        {
            ids[i] = lines[i];
        }

        Costume? appearance = null;
        if (costume != 0)
        {
            Costume buffer = new();
            Pub.GF.GetCostumeByID(costume, ref buffer);
            appearance = buffer;
        }
        SendNpcComm(sender, receiver, ids[..count], voice, sender_name, appearance, text, 0.5f, true);

        if (!Pub.SinglePlayer())
        {
            float time = get_length() + RECORD_EXTRA_TIME;
            uint line = lines[^1];
            uint id = system.get_id();
            ContentModule.Current.gcs_manager.add_record(id, sender, receiver, line, time);
        }
    }

    public virtual bool is_done(CommCompleteMessage done)
    {
        return system.get_id() == done.system && receiver == done.receiver && sender == done.sender &&
            lines[^1] == done.line;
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
                return DEFAULT_LINE_LENGTH;
            }
            length += part;
        }
        return length;
    }

    public void add_line(string name)
    {
        lines.Add(Pub.GetNicknameId(name));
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
                if (sender != 0 && !Pub.SpaceObj.ExistsAndAlive(sender))
                {
                    return false;
                }
                return lines.Count != 0;
            }
        }
        return false;
    }

    public override void send()
    {
        int count = lines.Count;
        global::System.Span<uint> ids = stackalloc uint[16];
        for (int i = 0; i < count; i++)
        {
            ids[i] = lines[i];
        }

        Costume? appearance = null;
        if (costume != 0)
        {
            Costume buffer = new();
            Pub.GF.GetCostumeByID(costume, ref buffer);
            appearance = buffer;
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
                SendNpcComm(sender, player.get_ship_id(), ids[..count], voice, sender_name, appearance, text, 0.0f, false);
            }
            else
            {
                player = null;
            }
        }

        if (!Pub.SinglePlayer() && player != null)
        {
            float time = get_length() + RECORD_EXTRA_TIME;
            uint line = lines[^1];
            uint ship = player.get_ship_id();
            uint id = system.get_id();
            ContentModule.Current.gcs_manager.add_record(id, sender, ship, line, time);
        }
    }

    public override bool is_done(CommCompleteMessage done)
    {
        foreach (uint client in clients)
        {
            MPlayer? player = FindPlayerByShip(done.receiver);
            if (player != null && player.client == client && sender == done.sender && lines[^1] == done.line)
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

    public static bool UseSenderVoice(GcsLine line, VoiceFlags flags)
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
        line.lines.EnsureCapacity(count);
    }

    public static void AddSingleLine(GcsLine line, VoiceFlags flags, string? name)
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
        GetLineVariant(line, suffix, voice, out string variant);
        return variant;
    }

    public static bool GetLineVariant(string? line, string? suffix, uint voice, out string variant)
    {
        VoiceInfo? info = FindVoiceInfo(voice);
        if (info != null)
        {
            int count = info.get_line_count(Pub.GetNicknameId(line));
            if (count > 0)
            {
                variant = $"{line}_{PickVariant(count):D2}{suffix}";
                return true;
            }
        }

        variant = "";
        return false;
    }

    public static void GetBasePrefix(uint @base, ref string prefix)
    {
        BaseInfo? info = FindBaseInfo(@base);
        if (info == null)
        {
            return;
        }
        prefix = ((CommReferrable)info).GetMsgIdPrefix();
    }

    public static bool GetFactionPrefix(uint faction, ref string prefix)
    {
        FactionProps? info = FindFactionProps(faction);
        if (info == null)
        {
            return false;
        }
        prefix = ((CommReferrable)info).GetMsgIdPrefix();
        return true;
    }

    public static string GetFactionLine(ObjDistance? npc)
    {
        string line = "";
        if (!GetFactionPrefix(npc.rep.get_affiliation(), ref line))
        {
            line = "gcs_refer_faction_player";
        }
        line += "_short";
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
            ObjectType type = OBJ_NONE;
            Pub.SpaceObj.GetType(@object, ref type);
            if ((type & OBJ_GATES) == 0)
            {
                return line;
            }

            uint system = 0, gate = 0;
            Pub.SpaceObj.GetJumpTarget(@object, ref system, ref gate);
            Pub.TranslateSystemToMsgIdPrefix(system, ref line);
        }

        line += "-";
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
        line += "-";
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
        return line + (plural ? "_p" : "_s") + suffix;
    }

    public static string NumberText(int number, string? suffix)
    {
        return $"gcs_misc_number_{number}{suffix}";
    }

    public static string DockTypeLine(int dock_type, string? suffix)
    {
        string line = "";
        switch (dock_type)
        {
            case (int)TERMINAL_BERTH:
                line = "gcs_dockrequest_todock" + suffix;
                break;

            case (int)TERMINAL_MOOR_SMALL:
            case (int)TERMINAL_MOOR_MEDIUM:
            case (int)TERMINAL_MOOR_LARGE:
                line = "gcs_dockrequest_tomoor" + suffix;
                break;

            case (int)TERMINAL_RING:
                line = "gcs_dockrequest_toland" + suffix;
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
                        line = $"gcs_refer_formationdesig_{designation - FORMATION_DESIGNATION_BASE:D2}";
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
                            line = $"gcs_misc_number_{number}{suffix}";
                        }
                        else
                        {
                            line = $"gcs_misc_number_{number}";
                        }
                    }
                }
                else
                {
                    MPlayer? player = FindPlayerByShip(ship.get_id());
                    if (player != null)
                    {
                        line = $"gcs_misc_number_{(player.get_client() - 1) % 20 + 1}";
                    }
                }
                break;

            case CALLSIGN_NUMBER:
                if (npc != null)
                {
                    int number = 0;
                    npc.get_ship_rep().get_wing_number(ref number);
                    line = $"gcs_misc_number_{number}-";
                }
                else
                {
                    line = "gcs_misc_number_1-";
                }
                break;
        }
        return line;
    }

    public static List<string> GetNumberLines(int number, string? suffix)
    {
        if (number == 0)
        {
            return [NumberText(number, suffix)];
        }

        List<string> lines = new();
        for (bool last = true; number > 0; number /= 10)
        {
            string line = $"gcs_misc_number_{number % 10}";
            if (last)
            {
                line += suffix;
                last = false;
            }
            lines.Insert(0, line);
        }
        return lines;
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
    internal const float DEFAULT_LINE_LENGTH = 5.0f;
    internal const int FORMATION_DESIGNATION_BASE = 197807;

    internal static int PickVariant(int count)
    {
        float max = (float)count;
        return DoubleToInt(global::System.Math.Floor(max - global::System.Math.Cos(GameRandom.NextSingle() * (MathConstants.Pi / 2.0)) * (max - 1.0f) + 0.5));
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
            line += "_leg";
        }
        else
        {
            line += "_ill";
        }
    }
}
