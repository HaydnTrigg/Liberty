
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.SystemNicknames_cpp;

public partial class Dialog
{
    public void read(INI_Reader ini)
    {
        uint previous = 0;

        while (ini.read_value())
        {
            if (ini.is_value("line"))
            {
                DialogLine line = new();
                line.speaker = ini.get_value_string(0) ?? "";
                line.listener = ini.get_value_string(1) ?? "";
                line.comm.id = previous;
                line.comm.voice = Pub.GetNicknameId(ini.get_value_string(2));
                line.first = IsNullID(previous);
                if (!lines.TryGetValue(line.speaker, out List<DialogLine>? speaker_lines))
                {
                    speaker_lines = new List<DialogLine>();
                    lines.Add(line.speaker, speaker_lines);
                }
                speaker_lines.Add(line);

                previous = line.comm.voice;
            }
            else if (ini.is_value("system"))
            {
                uint id = 0;
                Pub.GetSystemID(ref id, ini.get_value_string(0));
                system = GetSystemInfo(id);
            }
        }
    }

    public void start(uint player)
    {
        bool ok = true;

        MPlayer? mplayer = FindPlayer(player);
        if (mplayer != null)
        {
            SystemInfo? player_system = mplayer.get_system();
            if (player_system != null && system != null && player_system.get_id() != system.get_id())
            {
                ok = false;
            }
        }

        if (!ok || system == null)
        {
            return;
        }

        ObjDistance? speaker = null;
        uint receiver = 0;
        uint voice = 0;

        foreach ((string name, List<DialogLine> speaker_lines) in lines)
        {
            List<ObjDistance.Comm> comms = new();

            foreach (DialogLine line in speaker_lines)
            {
                ObjDistance? listener = null;
                uint listener_id = 0;
                FindDialogObject(system, line.listener, client, player, ref listener, ref listener_id);

                if (listener == null)
                {
                    ok = false;
                }
                else
                {
                    line.comm.receiver = listener_id;
                    if (line.first)
                    {
                        uint speaker_id = 0;
                        if (!FindDialogObject(system, line.speaker, client, player, ref speaker, ref speaker_id) || speaker == null)
                        {
                            ok = false;
                        }
                        receiver = line.comm.receiver;
                        voice = line.comm.voice;
                    }
                }

                comms.Add(line.comm.Clone());
            }

            ObjDistance? owner = null;
            uint owner_id = 0;
            FindDialogObject(system, name, client, player, ref owner, ref owner_id);
            if (owner != null)
            {
                owner.set_comms(comms);
            }
            else
            {
                ok = false;
            }
        }

        if (speaker != null)
        {
            float delay = 0.5f;
            foreach (KeyValuePair<uint, MPlayer?> entry in ContentModule.Current.g_players)
            {
                if (receiver == entry.Value!.get_ship_id())
                {
                    delay = 1.0f;
                    break;
                }
            }

            system.send_comm(speaker.get_id(), receiver, voice, 0, 0, null, delay);
        }
    }
}

public static partial class Globals
{
    public static void StartDialog(uint dialog, uint player)
    {
        if (ContentModule.Current.g_dialogs.TryGetValue(dialog, out Dialog? found))
        {
            found.start(player);
        }
    }
}

internal static partial class SystemNicknames_cpp
{
    internal static bool FindDialogObject(SystemInfo? system, string name, uint mission, uint player, ref ObjDistance? @object, ref uint id)
    {
        id = system!.find_object_id(name, mission);
        if (!(name == PLAYER_NICKNAME))
        {
            @object = system.find_object(id);
            return true;
        }

        MPlayer? found = FindPlayerByShip(id);
        if (found == null)
        {
            found = FindPlayer(player);
        }
        if (found == null)
        {
            return false;
        }

        @object = found.ship;
        if (@object != null)
        {
            id = @object.get_id();
        }
        return true;
    }
}
