using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class NpcSystemEnterCondition : TriggerCondition
{
    public List<NpcSystemEntry> Npcs = new();

    public List<NpcSystemEntry> Expected = new();

    public List<NpcSystemEntry> Tracked = new();

    public SystemId System;

    public bool AnySystem;

    public bool DelayRunning;

    public float DelayStart;

    public float Elapsed;

    public float Delay;

    public NpcSystemEnterCondition(MissionBase mission) : base(mission)
    {
        System = SystemId.None;
        AnySystem = false;
        DelayRunning = false;
        DelayStart = 0.0f;
        Elapsed = 0.0f;
        Delay = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        if (string.Equals(ini.GetValueString(0), "ANY", StringComparison.OrdinalIgnoreCase))
        {
            AnySystem = true;
        }
        else
        {
            GameApi.GetSystemId(ref System, ini.GetValueString(0));
        }

        for (int valueIndex = 1; !ini.IsValueEmpty((uint)valueIndex) && valueIndex < MissionBase.MaxLineValues; valueIndex++)
        {
            if (!string.Equals(ini.GetValueString((uint)valueIndex), PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
            {
                Npcs.Add(new NpcSystemEntry(ini.GetValueString((uint)valueIndex)));
            }
        }
        Npcs.Add(new NpcSystemEntry(PlayerShip.ScriptNickname));
    }

    public override void Activate()
    {
        Tracked = Npcs.ConvertAll(npc => npc.Clone());
    }

    public override bool Test(ControllerMessage? message)
    {
        bool result = false;

        if (message is ShipSystemEnterMessage jump)
        {
            result = true;
            for (int index = 0; index < Tracked.Count;)
            {
                NpcSystemEntry entry = Tracked[index];
                ObjectId ship = Mission.FindShipId(entry.Name);

                if (ship.IsValid)
                {
                    if (ship == jump.Ship)
                    {
                        if (jump.System.IsValid && (jump.System == System || AnySystem))
                        {
                            entry.System = jump.System;
                        }
                        else
                        {
                            result = false;
                        }
                    }
                    else if (entry.System != jump.System)
                    {
                        result = false;
                    }
                }
                else if (Expected.Count == 0)
                {
                    Tracked.RemoveAt(index);
                    continue;
                }
                else
                {
                    result = false;
                }
                index++;
            }

            if (result && ContentPlayer.Find(Mission.OwnerClient) != null && Mission.RequiredOwnerPlayer.Ship != null &&
                Mission.RequiredOwnerPlayer.Ship.GetId() == jump.Ship && jump.Gate.IsValid)
            {
                ObjectType type = ObjectType.None;

                SpaceObjects.GetType(jump.Gate, ref type);
                if (type is ObjectType.JumpGate or ObjectType.JumpHole)
                {
                    DelayRunning = true;
                    DelayStart = Mission.ScriptTime;
                    Elapsed = 0.0f;
                    Delay = 10.0f;
                    result = false;
                }
            }
        }
        else if (message is NpcCreatedMessage npc)
        {
            if (Expected.Count > 0 && (Mission.RequiredOwnerPlayer.GetSystemId() == System || AnySystem))
            {
                NpcShip created = npc.Ship;

                int found = Expected.FindIndex(entry => created.Nickname == entry.Name);
                if (found >= 0)
                {
                    Expected.RemoveAt(found);
                }

                if (Expected.Count == 0 || (Expected.Count == 1 && Expected[0].Name == PlayerShip.ScriptNickname))
                {
                    Expected.Clear();
                    DelayRunning = true;
                    DelayStart = Mission.ScriptTime;
                    Elapsed = 0.0f;
                    Delay = 2.0f;
                }
            }
        }
        else if (message is HeartbeatMessage && DelayRunning)
        {
            Elapsed = Mission.ScriptTime - DelayStart;
            if (Elapsed >= Delay)
            {
                result = true;
            }
        }
        return result;
    }

    public override void Save(TextWriter file)
    {
        file.Write("Cnd_NPCSystemEnter = ");
        foreach (NpcSystemEntry npc in Tracked)
        {
            file.Write(Invariant($"{npc.Name},{npc.System}, "));
        }
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_NPCSystemEnter"))
            {
                Tracked.Clear();

                for (int valueIndex = 0; !ini.IsValueEmpty((uint)valueIndex) && valueIndex < MissionBase.MaxLineValues; valueIndex += 2)
                {
                    NpcSystemEntry entry = new(ini.GetValueString((uint)valueIndex));

                    entry.System = new SystemId((uint)ini.GetValueInt((uint)(valueIndex + 1)));
                    Tracked.Add(entry);
                }
                Expected = Tracked.ConvertAll(npc => npc.Clone());
            }
        }
    }
}
