using System;
using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public class Dialog
{
    public Dialog(uint client)
    {
        this.Client = client;
        System = null;
    }

    public uint Client;
    public SortedDictionary<string, List<DialogLine>> Lines = new(StringComparer.Ordinal);
    public SystemInfo? System;

    public void Read(IniFileReader ini)
    {
        uint previousVoice = 0;

        while (ini.ReadValue())
        {
            if (ini.IsValue("line"))
            {
                DialogLine line = new();
                line.Speaker = ini.GetValueString(0) ?? "";
                line.Listener = ini.GetValueString(1) ?? "";
                line.Comm.Id = previousVoice;
                line.Comm.Voice = GameApi.GetNicknameId(ini.GetValueString(2));
                line.First = NicknameId.IsNull(previousVoice);

                if (!Lines.TryGetValue(line.Speaker, out List<DialogLine>? speakerLines))
                {
                    speakerLines = new List<DialogLine>();
                    Lines.Add(line.Speaker, speakerLines);
                }
                speakerLines.Add(line);

                previousVoice = line.Comm.Voice;
            }
            else if (ini.IsValue("system"))
            {
                uint id = 0;
                GameApi.GetSystemId(ref id, ini.GetValueString(0));
                System = SystemInfo.Get(id);
            }
        }
    }

    public void Start(uint player)
    {
        bool allowed = true;

        ContentPlayer? missionPlayer = ContentPlayer.Find(player);
        if (missionPlayer != null)
        {
            SystemInfo? playerSystem = missionPlayer.GetSystem();
            if (playerSystem != null && System != null && playerSystem.GetId() != System.GetId())
            {
                allowed = false;
            }
        }

        if (!allowed || System == null)
        {
            return;
        }

        ControlledObject? speaker = null;
        uint receiver = 0;
        uint voice = 0;

        foreach ((string name, List<DialogLine> speakerLines) in Lines)
        {
            List<ControlledObject.Comm> comms = new();

            foreach (DialogLine line in speakerLines)
            {
                ControlledObject? listener = null;
                uint listenerId = 0;
                FindObject(System, line.Listener, Client, player, ref listener, ref listenerId);

                if (listener == null)
                {
                    allowed = false;
                }
                else
                {
                    line.Comm.Receiver = listenerId;
                    if (line.First)
                    {
                        uint speakerId = 0;
                        if (!FindObject(System, line.Speaker, Client, player, ref speaker, ref speakerId) || speaker == null)
                        {
                            allowed = false;
                        }
                        receiver = line.Comm.Receiver;
                        voice = line.Comm.Voice;
                    }
                }

                comms.Add(line.Comm.Clone());
            }

            ControlledObject? owner = null;
            uint ownerId = 0;
            FindObject(System, name, Client, player, ref owner, ref ownerId);
            if (owner != null)
            {
                owner.SetComms(comms);
            }
            else
            {
                allowed = false;
            }
        }

        if (speaker != null)
        {
            float delay = 0.5f;
            foreach (KeyValuePair<uint, ContentPlayer?> entry in ContentModule.Current._players)
            {
                if (receiver == entry.Value!.GetShipId())
                {
                    delay = 1.0f;
                    break;
                }
            }

            System.SendComm(speaker.GetId(), receiver, voice, 0, 0, null, delay);
        }
    }

    public static void StartById(uint dialogId, uint player)
    {
        if (ContentModule.Current._dialogs.TryGetValue(dialogId, out Dialog? found))
        {
            found.Start(player);
        }
    }

    private static bool FindObject(SystemInfo? system, string name, uint mission, uint player, ref ControlledObject? @object, ref uint id)
    {
        id = system!.FindObjectId(name, mission);
        if (!(name == PlayerShip.ScriptNickname))
        {
            @object = system.FindObject(id);
            return true;
        }

        ContentPlayer? found = ContentPlayer.FindByShip(id);
        if (found == null)
        {
            found = ContentPlayer.Find(player);
        }
        if (found == null)
        {
            return false;
        }

        @object = found.Ship;
        if (@object != null)
        {
            id = @object.GetId();
        }
        return true;
    }
}
