using System.Collections.Generic;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsLine
{
    public GcsLine(SystemInfo? system, uint sender, uint receiver)
    {
        Sender = sender;
        Receiver = receiver;
        Voice = 0;
        CostumeId = 0;
        System = system;
        TextId = 0;
        SenderNameId = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint Sender;

    public uint Receiver;

    public uint Voice;

    public int CostumeId;

    public List<uint> Lines = new();

    public SystemInfo? System;

    public uint TextId;

    public uint SenderNameId;

    public virtual bool CanSend()
    {
        return TextId != 0 && System != null && System.FindObject(Sender) != null && Lines.Count != 0;
    }

    public virtual void Send()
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
        VoiceLines.SendNpcComm(Sender, Receiver, ids[..count], Voice, SenderNameId, appearance, TextId, 0.5f, true);

        if (!GameApi.SinglePlayer())
        {
            float time = GetLength() + GcsLineParts.RecordExtraTime;
            uint line = Lines[^1];
            uint id = System.GetId();
            ContentModule.Current._gcsManager.AddRecord(id, Sender, Receiver, line, time);
        }
    }

    public virtual bool IsDone(CommCompleteMessage done)
    {
        return System.GetId() == done.System && Receiver == done.Receiver && Sender == done.Sender &&
            Lines[^1] == done.Line;
    }

    public virtual float GetLength()
    {
        uint id = Voice;
        if (id == 0)
        {
            SpaceObjects.GetVoiceId(Sender, ref id);
        }

        float length = 0.0f;
        foreach (uint line in Lines)
        {
            float part = VoiceLines.GetLength(id, line);
            if (part == -1.0f)
            {
                return GcsLineParts.DefaultLineLength;
            }
            length += part;
        }
        return length;
    }

    public void AddLine(string name)
    {
        Lines.Add(GameApi.GetNicknameId(name));
    }

    internal static bool UseCombatVoice(GcsLine line)
    {
        ObjectType type = ObjectType.None;
        SpaceObjects.GetVoiceId(line.Sender, ref line.Voice);
        VoiceInfo? info = VoiceProperties.FindVoice(line.Voice);
        SpaceObjects.GetType(line.Sender, ref type);

        VoiceFlags flags = (type & ObjectType.Ships) != 0 ? VoiceFlags.CombatLevel1 : VoiceFlags.CombatDock;
        if (info == null || !info.Has(flags))
        {
            line.System = null;
            return false;
        }
        return true;
    }

    public const uint TextBase = 19000;

    public static void DrawSingleVariant()
    {
        GameRandom.NextSingle();
    }
}
