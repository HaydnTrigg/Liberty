using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public class SceneInfo
{
    public RoomId Location;
    public BaseId Base;
    public bool Autoplay;
    public List<SceneActor> Actors = new();
    public List<int> ReservedPlacements = new();
    public StringId Text;
    public StringId MissionText;
    public RoomId RelocateLocation;
    public RoomId StartRoom;
    public uint Rtc;
    public List<SceneString> Strings = new();

    public SceneInfo()
    {
        Autoplay = false;
        Text = StringId.None;
        MissionText = StringId.None;
        RelocateLocation = RoomId.None;
        StartRoom = RoomId.None;
        Rtc = 0;
    }

    public string? GetString(SceneStringId id)
    {
        foreach (SceneString line in Strings)
        {
            if (line.Id == id)
            {
                return line.Text;
            }
        }
        return null;
    }

    public bool Load(string file)
    {
        IniFileReader ini = new();
        bool opened = ContentData.OpenIni(file, ini);
        if (!opened)
        {
            return false;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("CharacterEncounter"))
            {
                while (ini.ReadValue())
                {
                    SceneString line = new();

                    if (ini.IsValue("Location"))
                    {
                        string baseName = NameLimits.Cut(ini.GetValueString(0), NameLimits.ShortName);
                        string roomName = NameLimits.Cut(ini.GetValueString(1), NameLimits.LongName);
                        GameApi.GetBaseId(ref Base, baseName);
                        Location = Gameflow.FindLocation(Base, roomName);
                        continue;
                    }

                    if (ini.IsValue("action"))
                    {
                        line.Id = SceneStringId.Action;
                    }
                    else if (ini.IsValue("walkup"))
                    {
                        line.Id = SceneStringId.Walkup;
                    }
                    else if (ini.IsValue("greet"))
                    {
                        line.Id = SceneStringId.Greet;
                    }
                    else if (ini.IsValue("offer"))
                    {
                        line.Id = SceneStringId.Offer;
                    }
                    else if (ini.IsValue("decision"))
                    {
                        line.Id = SceneStringId.Decision;
                    }
                    else if (ini.IsValue("accept"))
                    {
                        line.Id = SceneStringId.Accept;
                    }
                    else if (ini.IsValue("decline") || ini.IsValue("reject"))
                    {
                        line.Id = SceneStringId.Decline;
                    }
                    else
                    {
                        if (ini.IsValue("autoplay"))
                        {
                            Autoplay = true;
                        }
                        else if (ini.IsValue("mission_text_id"))
                        {
                            MissionText = (StringId)ini.GetValueInt(0);
                            Text = (StringId)ini.GetValueInt(0);
                        }
                        else if (ini.IsValue("relocate_player"))
                        {
                            if (string.Equals(ini.GetValueString(0), "Spaceflight", StringComparison.OrdinalIgnoreCase))
                            {
                                RelocateLocation = Gameflow.GetSpaceflightLocation();
                            }
                            else
                            {
                                RelocateLocation = ReadRoom(ini, Base);
                            }
                        }
                        else if (ini.IsValue("start_room"))
                        {
                            StartRoom = ReadRoom(ini, Base);
                        }
                        continue;
                    }

                    line.Text = ini.GetValueString();
                    Strings.Add(line);
                }
            }
            else if (ini.IsHeader("Reserve"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("spot"))
                    {
                        int placement = 0;
                        if (Gameflow.GetCharacterPlacementByName(Location, ini.GetValueString(), ref placement))
                        {
                            ReservedPlacements.Add(placement);
                        }
                    }
                }
            }
            else if (ini.IsHeader("Char"))
            {
                SceneActor actor = new();

                while (ini.ReadValue())
                {
                    if (ini.IsValue("actor"))
                    {
                        actor.Fixture = ini.GetValueString();
                        if (actor.Npc == null)
                        {
                            actor.Npc = FindNpcCharacter(ini.GetValueString());
                        }
                    }
                    else if (ini.IsValue("spot"))
                    {
                        Gameflow.GetCharacterPlacementByName(Location, ini.GetValueString(), ref actor.Placement);
                    }
                    else if (ini.IsValue("npc"))
                    {
                        NpcCharacter? npc = FindNpcCharacter(ini.GetValueString());
                        if (npc != null)
                        {
                            actor.Npc = npc;
                        }
                    }
                    else if (ini.IsValue("fidget"))
                    {
                        actor.Posture = ini.GetValueString();
                    }
                }

                Actors.Add(actor);
            }
        }

        return opened;
    }

    private static NpcCharacter? FindNpcCharacter(string nickname)
    {
        return ContentModule.Current._npcCharacters.GetValueOrDefault(NicknameId.Create(nickname));
    }

    private static RoomId ReadRoom(IniFileReader ini, BaseId @base)
    {
        string room = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);
        if (!ini.IsValueEmpty(1))
        {
            GameApi.GetBaseId(ref @base, ini.GetValueString(1));
        }
        return Gameflow.FindLocation(@base, room);
    }
}
