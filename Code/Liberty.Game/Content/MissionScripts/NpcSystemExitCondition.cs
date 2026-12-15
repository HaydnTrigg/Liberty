using System;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class NpcSystemExitCondition : TriggerCondition
{
    public List<NpcSystemEntry> Npcs = new();

    public List<NpcSystemEntry> Expected = new();

    public List<NpcSystemEntry> Tracked = new();

    public SystemId System;

    public bool AnySystem;

    public NpcSystemExitCondition(MissionBase mission) : base(mission)
    {
        System = SystemId.None;
        AnySystem = false;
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
            Npcs.Add(new NpcSystemEntry(ini.GetValueString((uint)valueIndex)));
        }
    }

    public override void Activate()
    {
        Tracked = Npcs.ConvertAll(npc => npc.Clone());
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not NpcSystemExitMessage exit)
        {
            return false;
        }

        bool result = true;

        for (int index = 0; index < Tracked.Count;)
        {
            NpcSystemEntry entry = Tracked[index];
            ObjectId ship = Mission.FindShipId(entry.Name);

            if (ship.IsValid)
            {
                int met = Expected.FindIndex(other => entry.Name == other.Name);
                if (met >= 0)
                {
                    Expected.RemoveAt(met);
                }

                if (ship == exit.Ship)
                {
                    if (exit.System.IsValid && (exit.System == System || AnySystem))
                    {
                        entry.System = exit.System;
                    }
                }
                else if (entry.System != exit.System)
                {
                    result = false;
                }
                index++;
            }
            else if (Expected.Count == 0)
            {
                Tracked.RemoveAt(index);
            }
            else
            {
                result = false;
                index++;
            }
        }
        return result;
    }

    public override void Save(TextWriter file)
    {
        file.Write("Cnd_NPCSystemExit = ");
        foreach (NpcSystemEntry npc in Tracked)
        {
            file.Write(Invariant($"{npc.Name},{npc.System}, "));
        }
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_NPCSystemExit"))
            {
                Tracked.Clear();

                for (int valueIndex = 0; valueIndex < MissionBase.MaxLineValues; valueIndex += 2)
                {
                    string name = ini.GetValueString((uint)valueIndex);
                    if (name == null || name.Length == 0)
                    {
                        break;
                    }

                    NpcSystemEntry entry = new(name);

                    entry.System = new SystemId((uint)ini.GetValueInt((uint)(valueIndex + 1)));
                    Tracked.Add(entry);
                }
                Expected = Tracked.ConvertAll(npc => npc.Clone());
            }
        }
    }
}
