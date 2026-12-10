
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Pilots_cpp;

public static partial class Globals
{
    public static void ClearPilots()
    {
        evade_dodge_blocks.clear();
        evade_break_blocks.clear();
        buzz_head_toward_blocks.clear();
        buzz_pass_by_blocks.clear();
        trail_blocks.clear();
        strafe_blocks.clear();
        engine_kill_blocks.clear();
        repair_blocks.clear();
        gun_blocks.clear();
        mine_blocks.clear();
        missile_blocks.clear();
        damage_reaction_blocks.clear();
        missile_reaction_blocks.clear();
        countermeasure_blocks.clear();
        formation_blocks.clear();
        job_blocks.clear();
        pilots.clear();
    }

    public static bool LoadPilots(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("EvadeDodgeBlock"))
            {
                LoadBlock(ini, ReadEvadeDodgeBlock, evade_dodge_blocks);
            }
            else if (ini.is_header("EvadeBreakBlock"))
            {
                LoadBlock(ini, ReadEvadeBreakBlock, evade_break_blocks);
            }
            else if (ini.is_header("BuzzHeadTowardBlock"))
            {
                LoadBlock(ini, ReadBuzzHeadTowardBlock, buzz_head_toward_blocks);
            }
            else if (ini.is_header("BuzzPassByBlock"))
            {
                LoadBlock(ini, ReadBuzzPassByBlock, buzz_pass_by_blocks);
            }
            else if (ini.is_header("TrailBlock"))
            {
                LoadBlock(ini, ReadTrailBlock, trail_blocks);
            }
            else if (ini.is_header("StrafeBlock"))
            {
                LoadBlock(ini, ReadStrafeBlock, strafe_blocks);
            }
            else if (ini.is_header("EngineKillBlock"))
            {
                LoadBlock(ini, ReadEngineKillBlock, engine_kill_blocks);
            }
            else if (ini.is_header("RepairBlock"))
            {
                LoadBlock(ini, ReadRepairBlock, repair_blocks);
            }
            else if (ini.is_header("GunBlock"))
            {
                LoadBlock(ini, ReadGunBlock, gun_blocks);
            }
            else if (ini.is_header("MineBlock"))
            {
                LoadBlock(ini, ReadMineBlock, mine_blocks);
            }
            else if (ini.is_header("MissileBlock"))
            {
                LoadBlock(ini, ReadMissileBlock, missile_blocks);
            }
            else if (ini.is_header("DamageReactionBlock"))
            {
                LoadBlock(ini, ReadDamageReactionBlock, damage_reaction_blocks);
            }
            else if (ini.is_header("MissileReactionBlock"))
            {
                LoadBlock(ini, ReadMissileReactionBlock, missile_reaction_blocks);
            }
            else if (ini.is_header("CountermeasureBlock"))
            {
                LoadBlock(ini, ReadCountermeasureBlock, countermeasure_blocks);
            }
            else if (ini.is_header("FormationBlock"))
            {
                LoadBlock(ini, ReadFormationBlock, formation_blocks);
            }
            else if (ini.is_header("JobBlock"))
            {
                LoadBlock(ini, ReadJobBlock, job_blocks);
            }
            else if (ini.is_header("Pilot"))
            {
                ReadPilot(ini);
            }
        }
        return true;
    }

    public static bool LoadPilotPersonality(uint pilot, Pub.AI.Personality personality)
    {
        StdMap<uint, PilotRecord>.Iterator it = pilots.find(pilot);
        if (it == pilots.end())
        {
            return false;
        }

        PilotRecord record = it.Value.second;
        ApplyBlock(record.evade_dodge, evade_dodge_blocks, ref personality.evade_dodge);
        ApplyBlock(record.evade_break, evade_break_blocks, ref personality.evade_break);
        ApplyBlock(record.buzz_head_toward, buzz_head_toward_blocks, ref personality.buzz_head_toward);
        ApplyBlock(record.buzz_pass_by, buzz_pass_by_blocks, ref personality.buzz_pass_by);
        ApplyBlock(record.trail, trail_blocks, ref personality.trail);
        ApplyBlock(record.strafe, strafe_blocks, ref personality.strafe);
        ApplyBlock(record.engine_kill, engine_kill_blocks, ref personality.engine_kill);
        ApplyBlock(record.repair, repair_blocks, ref personality.repair);
        ApplyBlock(record.gun, gun_blocks, ref personality.gun);
        ApplyBlock(record.mine, mine_blocks, ref personality.mine);
        ApplyBlock(record.missile, missile_blocks, ref personality.missile);
        ApplyBlock(record.damage_reaction, damage_reaction_blocks, ref personality.damage_reaction);
        ApplyBlock(record.missile_reaction, missile_reaction_blocks, ref personality.missile_reaction);
        ApplyBlock(record.countermeasure, countermeasure_blocks, ref personality.countermeasure);
        ApplyBlock(record.formation, formation_blocks, ref personality.formation);

        if (!record.job.IsEmpty())
        {
            if (!record.inherit.IsEmpty())
            {
                StdMap<uint, PilotRecord>.Iterator parent = pilots.find(record.inherit.id);
                if (parent != pilots.end())
                {
                    ApplyJobBlock(parent.Value.second.job, personality);
                }
            }
            ApplyJobBlock(record.job, personality);
        }
        return true;
    }

    public static bool LoadPilot(in ID_String pilot, in ID_String job, Pub.AI.Personality personality)
    {
        if (!LoadPilotPersonality(pilot.id, personality))
        {
            return false;
        }
        return job.IsEmpty() || ApplyJobBlock(job, personality);
    }

    public static StdVector<uint> CensusPilotIds()
    {
        StdVector<uint> ids = new StdVector<uint>();
        foreach (ref var entry in pilots)
        {
            ids.push_back(entry.first);
        }
        return ids;
    }
}

internal static partial class Pilots_cpp
{
    public partial class PilotRecord
    {
        public ID_String inherit = new();
        public ID_String evade_dodge = new();
        public ID_String evade_break = new();
        public ID_String buzz_head_toward = new();
        public ID_String buzz_pass_by = new();
        public ID_String trail = new();
        public ID_String strafe = new();
        public ID_String engine_kill = new();
        public ID_String repair = new();
        public ID_String gun = new();
        public ID_String mine = new();
        public ID_String missile = new();
        public ID_String damage_reaction = new();
        public ID_String missile_reaction = new();
        public ID_String countermeasure = new();
        public ID_String formation = new();
        public ID_String job = new();
    }

    internal static StdMap<uint, PilotRecord> pilots = new(() => new PilotRecord());
    internal static StdMap<uint, Pub.AI.Personality.EvadeDodgeUseStruct> evade_dodge_blocks = new(() => new Pub.AI.Personality.EvadeDodgeUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.EvadeBreakUseStruct> evade_break_blocks = new(() => new Pub.AI.Personality.EvadeBreakUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.BuzzHeadTowardUseStruct> buzz_head_toward_blocks = new(() => new Pub.AI.Personality.BuzzHeadTowardUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.BuzzPassByUseStruct> buzz_pass_by_blocks = new(() => new Pub.AI.Personality.BuzzPassByUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.TrailUseStruct> trail_blocks = new(() => new Pub.AI.Personality.TrailUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.StrafeUseStruct> strafe_blocks = new(() => new Pub.AI.Personality.StrafeUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.EngineKillUseStruct> engine_kill_blocks = new(() => new Pub.AI.Personality.EngineKillUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.RepairUseStruct> repair_blocks = new(() => new Pub.AI.Personality.RepairUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.GunUseStruct> gun_blocks = new(() => new Pub.AI.Personality.GunUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.MineUseStruct> mine_blocks = new(() => new Pub.AI.Personality.MineUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.MissileUseStruct> missile_blocks = new(() => new Pub.AI.Personality.MissileUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.DamageReactionStruct> damage_reaction_blocks = new(() => new Pub.AI.Personality.DamageReactionStruct());
    internal static StdMap<uint, Pub.AI.Personality.MissileReactionStruct> missile_reaction_blocks = new(() => new Pub.AI.Personality.MissileReactionStruct());
    internal static StdMap<uint, Pub.AI.Personality.CountermeasureUseStruct> countermeasure_blocks = new(() => new Pub.AI.Personality.CountermeasureUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.FormationUseStruct> formation_blocks = new(() => new Pub.AI.Personality.FormationUseStruct());
    internal static StdMap<uint, Pub.AI.Personality.JobStruct> job_blocks = new(() => new Pub.AI.Personality.JobStruct());

    internal delegate void ReadBlockProc<Block>(INI_Reader ini, Block block, ref ID_String nickname);

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.BuzzHeadTowardUseStruct> read, StdMap<uint, Pub.AI.Personality.BuzzHeadTowardUseStruct> blocks)
    {
        Pub.AI.Personality.BuzzHeadTowardUseStruct block = new Pub.AI.Personality.BuzzHeadTowardUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.BuzzHeadTowardUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.BuzzPassByUseStruct> read, StdMap<uint, Pub.AI.Personality.BuzzPassByUseStruct> blocks)
    {
        Pub.AI.Personality.BuzzPassByUseStruct block = new Pub.AI.Personality.BuzzPassByUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.BuzzPassByUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.CountermeasureUseStruct> read, StdMap<uint, Pub.AI.Personality.CountermeasureUseStruct> blocks)
    {
        Pub.AI.Personality.CountermeasureUseStruct block = new Pub.AI.Personality.CountermeasureUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.CountermeasureUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.DamageReactionStruct> read, StdMap<uint, Pub.AI.Personality.DamageReactionStruct> blocks)
    {
        Pub.AI.Personality.DamageReactionStruct block = new Pub.AI.Personality.DamageReactionStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.DamageReactionStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.EngineKillUseStruct> read, StdMap<uint, Pub.AI.Personality.EngineKillUseStruct> blocks)
    {
        Pub.AI.Personality.EngineKillUseStruct block = new Pub.AI.Personality.EngineKillUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.EngineKillUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.EvadeBreakUseStruct> read, StdMap<uint, Pub.AI.Personality.EvadeBreakUseStruct> blocks)
    {
        Pub.AI.Personality.EvadeBreakUseStruct block = new Pub.AI.Personality.EvadeBreakUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.EvadeBreakUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.EvadeDodgeUseStruct> read, StdMap<uint, Pub.AI.Personality.EvadeDodgeUseStruct> blocks)
    {
        Pub.AI.Personality.EvadeDodgeUseStruct block = new Pub.AI.Personality.EvadeDodgeUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.EvadeDodgeUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.FormationUseStruct> read, StdMap<uint, Pub.AI.Personality.FormationUseStruct> blocks)
    {
        Pub.AI.Personality.FormationUseStruct block = new Pub.AI.Personality.FormationUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.FormationUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.GunUseStruct> read, StdMap<uint, Pub.AI.Personality.GunUseStruct> blocks)
    {
        Pub.AI.Personality.GunUseStruct block = new Pub.AI.Personality.GunUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.GunUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.JobStruct> read, StdMap<uint, Pub.AI.Personality.JobStruct> blocks)
    {
        Pub.AI.Personality.JobStruct block = new Pub.AI.Personality.JobStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.JobStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.MineUseStruct> read, StdMap<uint, Pub.AI.Personality.MineUseStruct> blocks)
    {
        Pub.AI.Personality.MineUseStruct block = new Pub.AI.Personality.MineUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.MineUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.MissileReactionStruct> read, StdMap<uint, Pub.AI.Personality.MissileReactionStruct> blocks)
    {
        Pub.AI.Personality.MissileReactionStruct block = new Pub.AI.Personality.MissileReactionStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.MissileReactionStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.MissileUseStruct> read, StdMap<uint, Pub.AI.Personality.MissileUseStruct> blocks)
    {
        Pub.AI.Personality.MissileUseStruct block = new Pub.AI.Personality.MissileUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.MissileUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.RepairUseStruct> read, StdMap<uint, Pub.AI.Personality.RepairUseStruct> blocks)
    {
        Pub.AI.Personality.RepairUseStruct block = new Pub.AI.Personality.RepairUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.RepairUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.StrafeUseStruct> read, StdMap<uint, Pub.AI.Personality.StrafeUseStruct> blocks)
    {
        Pub.AI.Personality.StrafeUseStruct block = new Pub.AI.Personality.StrafeUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.StrafeUseStruct>(nickname.id, block));
        }
    }

    internal static void LoadBlock(INI_Reader ini, ReadBlockProc<Pub.AI.Personality.TrailUseStruct> read, StdMap<uint, Pub.AI.Personality.TrailUseStruct> blocks)
    {
        Pub.AI.Personality.TrailUseStruct block = new Pub.AI.Personality.TrailUseStruct();
        ID_String nickname = new ID_String();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.insert(new StdPair<uint, Pub.AI.Personality.TrailUseStruct>(nickname.id, block));
        }
    }

    internal static void Inherit(ref ID_String block, in ID_String parent)
    {
        if (!parent.IsEmpty())
        {
            block = parent;
        }
    }

    internal static void ReadPilot(INI_Reader ini)
    {
        PilotRecord record = new PilotRecord();
        ID_String nickname = new ID_String();

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (ini.is_value("inherit"))
            {
                record.inherit = ini.get_value_string();
                if (record.inherit.IsEmpty())
                {
                    continue;
                }

                StdMap<uint, PilotRecord>.Iterator it = pilots.find(record.inherit.id);
                if (it != pilots.end())
                {
                    PilotRecord parent = it.Value.second;
                    Inherit(ref record.evade_dodge, parent.evade_dodge);
                    Inherit(ref record.evade_break, parent.evade_break);
                    Inherit(ref record.buzz_head_toward, parent.buzz_head_toward);
                    Inherit(ref record.buzz_pass_by, parent.buzz_pass_by);
                    Inherit(ref record.trail, parent.trail);
                    Inherit(ref record.strafe, parent.strafe);
                    Inherit(ref record.engine_kill, parent.engine_kill);
                    Inherit(ref record.repair, parent.repair);
                    Inherit(ref record.gun, parent.gun);
                    Inherit(ref record.mine, parent.mine);
                    Inherit(ref record.missile, parent.missile);
                    Inherit(ref record.damage_reaction, parent.damage_reaction);
                    Inherit(ref record.missile_reaction, parent.missile_reaction);
                    Inherit(ref record.countermeasure, parent.countermeasure);
                    Inherit(ref record.formation, parent.formation);
                    Inherit(ref record.job, parent.job);
                }
            }
            else if (ini.is_value("evade_dodge_id"))
            {
                record.evade_dodge = ini.get_value_string();
            }
            else if (ini.is_value("evade_break_id"))
            {
                record.evade_break = ini.get_value_string();
            }
            else if (ini.is_value("buzz_head_toward_id"))
            {
                record.buzz_head_toward = ini.get_value_string();
            }
            else if (ini.is_value("buzz_pass_by_id"))
            {
                record.buzz_pass_by = ini.get_value_string();
            }
            else if (ini.is_value("trail_id"))
            {
                record.trail = ini.get_value_string();
            }
            else if (ini.is_value("strafe_id"))
            {
                record.strafe = ini.get_value_string();
            }
            else if (ini.is_value("engine_kill_id"))
            {
                record.engine_kill = ini.get_value_string();
            }
            else if (ini.is_value("repair_id"))
            {
                record.repair = ini.get_value_string();
            }
            else if (ini.is_value("gun_id"))
            {
                record.gun = ini.get_value_string();
            }
            else if (ini.is_value("mine_id"))
            {
                record.mine = ini.get_value_string();
            }
            else if (ini.is_value("missile_id"))
            {
                record.missile = ini.get_value_string();
            }
            else if (ini.is_value("damage_reaction_id"))
            {
                record.damage_reaction = ini.get_value_string();
            }
            else if (ini.is_value("missile_reaction_id"))
            {
                record.missile_reaction = ini.get_value_string();
            }
            else if (ini.is_value("countermeasure_id"))
            {
                record.countermeasure = ini.get_value_string();
            }
            else if (ini.is_value("formation_id"))
            {
                record.formation = ini.get_value_string();
            }
            else if (ini.is_value("job_id"))
            {
                record.job = ini.get_value_string();
            }
        }

        if (!nickname.IsEmpty())
        {
            pilots.insert(new StdPair<uint, PilotRecord>(nickname.id, record));
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.BuzzHeadTowardUseStruct> blocks, ref Pub.AI.Personality.BuzzHeadTowardUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.BuzzHeadTowardUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.BuzzPassByUseStruct> blocks, ref Pub.AI.Personality.BuzzPassByUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.BuzzPassByUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.CountermeasureUseStruct> blocks, ref Pub.AI.Personality.CountermeasureUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.CountermeasureUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.DamageReactionStruct> blocks, ref Pub.AI.Personality.DamageReactionStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.DamageReactionStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.EngineKillUseStruct> blocks, ref Pub.AI.Personality.EngineKillUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.EngineKillUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.EvadeBreakUseStruct> blocks, ref Pub.AI.Personality.EvadeBreakUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.EvadeBreakUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.EvadeDodgeUseStruct> blocks, ref Pub.AI.Personality.EvadeDodgeUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.EvadeDodgeUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.FormationUseStruct> blocks, ref Pub.AI.Personality.FormationUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.FormationUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.GunUseStruct> blocks, ref Pub.AI.Personality.GunUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.GunUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.MineUseStruct> blocks, ref Pub.AI.Personality.MineUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.MineUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.MissileReactionStruct> blocks, ref Pub.AI.Personality.MissileReactionStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.MissileReactionStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.MissileUseStruct> blocks, ref Pub.AI.Personality.MissileUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.MissileUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.RepairUseStruct> blocks, ref Pub.AI.Personality.RepairUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.RepairUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.StrafeUseStruct> blocks, ref Pub.AI.Personality.StrafeUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.StrafeUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static void ApplyBlock(in ID_String nickname, StdMap<uint, Pub.AI.Personality.TrailUseStruct> blocks, ref Pub.AI.Personality.TrailUseStruct block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        StdMap<uint, Pub.AI.Personality.TrailUseStruct>.Iterator it = blocks.find(nickname.id);
        if (it != blocks.end())
        {
            block.CopyFrom(it.Value.second);
        }
    }

    internal static bool ApplyJobBlock(in ID_String job, Pub.AI.Personality personality)
    {
        if (job.IsEmpty())
        {
            return false;
        }
        StdMap<uint, Pub.AI.Personality.JobStruct>.Iterator it = job_blocks.find(job.id);
        if (it == job_blocks.end())
        {
            return false;
        }

        Pub.AI.Personality.JobStruct block = it.Value.second;
        bool force = block.force_attack_formation_used ? block.force_attack_formation
            : personality.job.force_attack_formation;
        personality.job.CopyFrom(block);
        personality.job.force_attack_formation = force;
        return true;
    }
}
