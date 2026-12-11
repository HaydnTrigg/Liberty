
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.BaseCharacters_cpp;

public partial class SceneInfo
{
    public SceneInfo()
    {
        autoplay = false;
        text = 0;
        mission_text = 0;
        relocate_location = 0;
        start_room = 0;
        rtc = 0;
    }

    public string? get_string(int id)
    {
        foreach (SceneString @string in strings)
        {
            if (@string.id == id)
            {
                return @string.text;
            }
        }
        return null;
    }

    public bool load(string? file)
    {
        INI_Reader ini = new();
        bool opened = OpenDataIni(file, ini);
        if (!opened)
        {
            return false;
        }

        while (ini.read_header())
        {
            if (ini.is_header("CharacterEncounter"))
            {
                while (ini.read_value())
                {
                    SceneString @string = new();

                    if (ini.is_value("Location"))
                    {
                        string base_name = CutText(ini.get_value_string(0), MaxShortNameLength);
                        string room_name = CutText(ini.get_value_string(1), MaxLongNameLength);
                        Pub.GetBaseID(ref @base, base_name);
                        location = Pub.GF.FindLocation(@base, room_name);
                        continue;
                    }

                    if (ini.is_value("action"))
                    {
                        @string.id = 2;
                    }
                    else if (ini.is_value("walkup"))
                    {
                        @string.id = 1;
                    }
                    else if (ini.is_value("greet"))
                    {
                        @string.id = 0;
                    }
                    else if (ini.is_value("offer"))
                    {
                        @string.id = 3;
                    }
                    else if (ini.is_value("decision"))
                    {
                        @string.id = 4;
                    }
                    else if (ini.is_value("accept"))
                    {
                        @string.id = 5;
                    }
                    else if (ini.is_value("decline") || ini.is_value("reject"))
                    {
                        @string.id = 6;
                    }
                    else
                    {
                        if (ini.is_value("autoplay"))
                        {
                            autoplay = true;
                        }
                        else if (ini.is_value("mission_text_id"))
                        {
                            mission_text = (uint)ini.get_value_int(0);
                            text = (uint)ini.get_value_int(0);
                        }
                        else if (ini.is_value("relocate_player"))
                        {
                            if (string.Equals(ini.get_value_string(0), "Spaceflight", StringComparison.OrdinalIgnoreCase))
                            {
                                relocate_location = Pub.GF.GetSpaceflightLocation();
                            }
                            else
                            {
                                relocate_location = ReadRoom(ini, @base);
                            }
                        }
                        else if (ini.is_value("start_room"))
                        {
                            start_room = ReadRoom(ini, @base);
                        }
                        continue;
                    }

                    @string.text = ini.get_value_string();
                    strings.Add(@string);
                }
            }
            else if (ini.is_header("Reserve"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("spot"))
                    {
                        int placement = 0;
                        if (Pub.GF.GetCharacterPlacementByName(location, ini.get_value_string(), ref placement))
                        {
                            users.Add(placement);
                        }
                    }
                }
            }
            else if (ini.is_header("Char"))
            {
                SceneActor actor = new();

                while (ini.read_value())
                {
                    if (ini.is_value("actor"))
                    {
                        actor.fixture = ini.get_value_string();
                        if (actor.npc == null)
                        {
                            actor.npc = FindNpcCharacter(ini.get_value_string());
                        }
                    }
                    else if (ini.is_value("spot"))
                    {
                        Pub.GF.GetCharacterPlacementByName(location, ini.get_value_string(), ref actor.placement);
                    }
                    else if (ini.is_value("npc"))
                    {
                        NpcCharacter? npc = FindNpcCharacter(ini.get_value_string());
                        if (npc != null)
                        {
                            actor.npc = npc;
                        }
                    }
                    else if (ini.is_value("fidget"))
                    {
                        actor.name = ini.get_value_string();
                    }
                }

                actors.Add(actor);
            }
        }

        return opened;
    }
}

internal static partial class BaseCharacters_cpp
{
    internal static NpcCharacter? FindNpcCharacter(string? nickname)
    {
        return ContentModule.Current.g_npc_characters.GetValueOrDefault(CreateID(nickname));
    }

    internal static uint ReadRoom(INI_Reader ini, uint @base)
    {
        string room = CutText(ini.get_value_string(0), MaxLongNameLength);
        if (!ini.is_value_empty(1))
        {
            Pub.GetBaseID(ref @base, ini.get_value_string(1));
        }
        return Pub.GF.FindLocation(@base, room);
    }
}
