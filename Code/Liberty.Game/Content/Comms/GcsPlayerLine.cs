using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsPlayerLine : GcsCopyableLine
{
    public List<ClientId> Clients = new();

    public GcsPlayerLine Clone()
    {
        GcsPlayerLine copy = new(System);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GcsPlayerLine other)
    {
        Sender = other.Sender;
        Receiver = other.Receiver;
        Voice = other.Voice;
        CostumeId = other.CostumeId;
        Lines.Clear();
        Lines.AddRange(other.Lines);
        System = other.System;
        TextId = other.TextId;
        SenderNameId = other.SenderNameId;
        Clients.Clear();
        Clients.AddRange(other.Clients);
    }

    public GcsPlayerLine(SystemInfo? system) : base(system, ObjectId.None, ObjectId.None)
    {
    }

    public override bool CanSend()
    {
        foreach (ClientId client in Clients)
        {
            ContentPlayer? player = ContentPlayer.Find(client);
            if (player != null && player.HasShip())
            {
                if (Sender != ObjectId.None && !SpaceObjects.ExistsAndAlive(Sender))
                {
                    return false;
                }
                return Lines.Count != 0;
            }
        }
        return false;
    }

    public override void Send()
    {
        int count = Lines.Count;
        global::System.Span<uint> ids = stackalloc uint[16];
        for (int lineIndex = 0; lineIndex < count; lineIndex++)
        {
            ids[lineIndex] = Lines[lineIndex];
        }

        Costume? appearance = null;
        if (CostumeId != 0)
        {
            Costume buffer = new();
            Gameflow.GetCostumeById(CostumeId, ref buffer);
            appearance = buffer;
        }

        ContentPlayer? player = null;
        foreach (ClientId client in Clients)
        {
            player = ContentPlayer.Find(client);
            if (player == null)
            {
                continue;
            }

            if (player.HasShip())
            {
                System = player.GetSystem();
                VoiceLines.SendNpcComm(Sender, player.GetShipId(), ids[..count], Voice, SenderNameId, appearance, TextId, 0.0f, false);
            }
            else
            {
                player = null;
            }
        }

        if (!GameApi.SinglePlayer() && player != null)
        {
            float time = GetLength() + GcsLineParts.RecordExtraTime;
            uint line = Lines[^1];
            ObjectId ship = player.GetShipId();
            SystemId id = RequiredSystem.GetId();
            ContentModule.Current._gcsManager.AddRecord(id, Sender, ship, line, time);
        }
    }

    public override bool IsDone(CommCompleteMessage done)
    {
        foreach (ClientId client in Clients)
        {
            ContentPlayer? player = ContentPlayer.FindByShip(done.Receiver);
            if (player != null && player.Client == client && Sender == done.Sender && Lines[^1] == done.Line)
            {
                return true;
            }
        }
        return false;
    }

    public override GcsCopyableLine CloneLine()
    {
        return Clone();
    }
}
