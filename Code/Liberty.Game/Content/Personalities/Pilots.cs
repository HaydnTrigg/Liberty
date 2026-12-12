using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Content.Personalities;

public static class Pilots
{
    public static void Clear()
    {
        ContentModule module = ContentModule.Current;
        module._evadeDodgeBlocks.Clear();
        module._evadeBreakBlocks.Clear();
        module._buzzHeadTowardBlocks.Clear();
        module._buzzPassByBlocks.Clear();
        module._trailBlocks.Clear();
        module._strafeBlocks.Clear();
        module._engineKillBlocks.Clear();
        module._repairBlocks.Clear();
        module._gunBlocks.Clear();
        module._mineBlocks.Clear();
        module._missileBlocks.Clear();
        module._damageReactionBlocks.Clear();
        module._missileReactionBlocks.Clear();
        module._countermeasureBlocks.Clear();
        module._formationBlocks.Clear();
        module._jobBlocks.Clear();
        module._pilots.Clear();
    }

    public static void Load(IniFileReader ini)
    {
        ContentModule module = ContentModule.Current;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("EvadeDodgeBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadEvadeDodgeBlock, module._evadeDodgeBlocks);
            }
            else if (ini.IsHeader("EvadeBreakBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadEvadeBreakBlock, module._evadeBreakBlocks);
            }
            else if (ini.IsHeader("BuzzHeadTowardBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadBuzzHeadTowardBlock, module._buzzHeadTowardBlocks);
            }
            else if (ini.IsHeader("BuzzPassByBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadBuzzPassByBlock, module._buzzPassByBlocks);
            }
            else if (ini.IsHeader("TrailBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadTrailBlock, module._trailBlocks);
            }
            else if (ini.IsHeader("StrafeBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadStrafeBlock, module._strafeBlocks);
            }
            else if (ini.IsHeader("EngineKillBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadEngineKillBlock, module._engineKillBlocks);
            }
            else if (ini.IsHeader("RepairBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadRepairBlock, module._repairBlocks);
            }
            else if (ini.IsHeader("GunBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadGunBlock, module._gunBlocks);
            }
            else if (ini.IsHeader("MineBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadMineBlock, module._mineBlocks);
            }
            else if (ini.IsHeader("MissileBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadMissileBlock, module._missileBlocks);
            }
            else if (ini.IsHeader("DamageReactionBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadDamageReactionBlock, module._damageReactionBlocks);
            }
            else if (ini.IsHeader("MissileReactionBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadMissileReactionBlock, module._missileReactionBlocks);
            }
            else if (ini.IsHeader("CountermeasureBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadCountermeasureBlock, module._countermeasureBlocks);
            }
            else if (ini.IsHeader("FormationBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadFormationBlock, module._formationBlocks);
            }
            else if (ini.IsHeader("JobBlock"))
            {
                LoadBlock(ini, PersonalityBlocks.ReadJobBlock, module._jobBlocks);
            }
            else if (ini.IsHeader("Pilot"))
            {
                ReadPilot(ini);
            }
        }
    }

    public static bool LoadPersonality(uint pilot, ShipAi.Personality personality)
    {
        ContentModule module = ContentModule.Current;
        if (!module._pilots.TryGetValue(pilot, out PilotRecord? record))
        {
            return false;
        }

        ApplyBlock(record.EvadeDodge, module._evadeDodgeBlocks, ref personality.EvadeDodge);
        ApplyBlock(record.EvadeBreak, module._evadeBreakBlocks, ref personality.EvadeBreak);
        ApplyBlock(record.BuzzHeadToward, module._buzzHeadTowardBlocks, ref personality.BuzzHeadToward);
        ApplyBlock(record.BuzzPassBy, module._buzzPassByBlocks, ref personality.BuzzPassBy);
        ApplyBlock(record.Trail, module._trailBlocks, ref personality.Trail);
        ApplyBlock(record.Strafe, module._strafeBlocks, ref personality.Strafe);
        ApplyBlock(record.EngineKill, module._engineKillBlocks, ref personality.EngineKill);
        ApplyBlock(record.Repair, module._repairBlocks, ref personality.Repair);
        ApplyBlock(record.Gun, module._gunBlocks, ref personality.Gun);
        ApplyBlock(record.Mine, module._mineBlocks, ref personality.Mine);
        ApplyBlock(record.Missile, module._missileBlocks, ref personality.Missile);
        ApplyBlock(record.DamageReaction, module._damageReactionBlocks, ref personality.DamageReaction);
        ApplyBlock(record.MissileReaction, module._missileReactionBlocks, ref personality.MissileReaction);
        ApplyBlock(record.Countermeasure, module._countermeasureBlocks, ref personality.Countermeasure);
        ApplyBlock(record.Formation, module._formationBlocks, ref personality.Formation);

        if (!record.Job.IsEmpty())
        {
            if (!record.Inherit.IsEmpty())
            {
                if (module._pilots.TryGetValue(record.Inherit.Id, out PilotRecord? parent))
                {
                    ApplyJobBlock(parent.Job, personality);
                }
            }
            ApplyJobBlock(record.Job, personality);
        }
        return true;
    }

    public static void Apply(in IdString pilot, in IdString job, ShipAi.Personality personality)
    {
        if (!LoadPersonality(pilot.Id, personality))
        {
            return;
        }
        if (!job.IsEmpty())
        {
            ApplyJobBlock(job, personality);
        }
    }

    public static List<uint> CensusIds()
    {
        return ContentModule.Current._pilots.Keys.Order().ToList();
    }

    internal delegate void BlockReader<Block>(IniFileReader ini, Block block, ref IdString nickname);

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.BuzzHeadTowardUse> read, Dictionary<uint, ShipAi.Personality.BuzzHeadTowardUse> blocks)
    {
        ShipAi.Personality.BuzzHeadTowardUse block = new ShipAi.Personality.BuzzHeadTowardUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.BuzzPassByUse> read, Dictionary<uint, ShipAi.Personality.BuzzPassByUse> blocks)
    {
        ShipAi.Personality.BuzzPassByUse block = new ShipAi.Personality.BuzzPassByUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.CountermeasureUse> read, Dictionary<uint, ShipAi.Personality.CountermeasureUse> blocks)
    {
        ShipAi.Personality.CountermeasureUse block = new ShipAi.Personality.CountermeasureUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.DamageReactionSettings> read, Dictionary<uint, ShipAi.Personality.DamageReactionSettings> blocks)
    {
        ShipAi.Personality.DamageReactionSettings block = new ShipAi.Personality.DamageReactionSettings();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.EngineKillUse> read, Dictionary<uint, ShipAi.Personality.EngineKillUse> blocks)
    {
        ShipAi.Personality.EngineKillUse block = new ShipAi.Personality.EngineKillUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.EvadeBreakUse> read, Dictionary<uint, ShipAi.Personality.EvadeBreakUse> blocks)
    {
        ShipAi.Personality.EvadeBreakUse block = new ShipAi.Personality.EvadeBreakUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.EvadeDodgeUse> read, Dictionary<uint, ShipAi.Personality.EvadeDodgeUse> blocks)
    {
        ShipAi.Personality.EvadeDodgeUse block = new ShipAi.Personality.EvadeDodgeUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.FormationUse> read, Dictionary<uint, ShipAi.Personality.FormationUse> blocks)
    {
        ShipAi.Personality.FormationUse block = new ShipAi.Personality.FormationUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.GunUse> read, Dictionary<uint, ShipAi.Personality.GunUse> blocks)
    {
        ShipAi.Personality.GunUse block = new ShipAi.Personality.GunUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.JobSettings> read, Dictionary<uint, ShipAi.Personality.JobSettings> blocks)
    {
        ShipAi.Personality.JobSettings block = new ShipAi.Personality.JobSettings();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.MineUse> read, Dictionary<uint, ShipAi.Personality.MineUse> blocks)
    {
        ShipAi.Personality.MineUse block = new ShipAi.Personality.MineUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.MissileReactionSettings> read, Dictionary<uint, ShipAi.Personality.MissileReactionSettings> blocks)
    {
        ShipAi.Personality.MissileReactionSettings block = new ShipAi.Personality.MissileReactionSettings();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.MissileUse> read, Dictionary<uint, ShipAi.Personality.MissileUse> blocks)
    {
        ShipAi.Personality.MissileUse block = new ShipAi.Personality.MissileUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.RepairUse> read, Dictionary<uint, ShipAi.Personality.RepairUse> blocks)
    {
        ShipAi.Personality.RepairUse block = new ShipAi.Personality.RepairUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.StrafeUse> read, Dictionary<uint, ShipAi.Personality.StrafeUse> blocks)
    {
        ShipAi.Personality.StrafeUse block = new ShipAi.Personality.StrafeUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void LoadBlock(IniFileReader ini, BlockReader<ShipAi.Personality.TrailUse> read, Dictionary<uint, ShipAi.Personality.TrailUse> blocks)
    {
        ShipAi.Personality.TrailUse block = new ShipAi.Personality.TrailUse();
        IdString nickname = new IdString();
        read(ini, block, ref nickname);
        if (!nickname.IsEmpty())
        {
            blocks.TryAdd(nickname.Id, block);
        }
    }

    internal static void InheritBlock(ref IdString block, in IdString parent)
    {
        if (!parent.IsEmpty())
        {
            block = parent;
        }
    }

    internal static void ReadPilot(IniFileReader ini)
    {
        ContentModule module = ContentModule.Current;
        PilotRecord record = new PilotRecord();
        IdString nickname = new IdString();

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (ini.IsValue("inherit"))
            {
                record.Inherit = ini.GetValueString();
                if (record.Inherit.IsEmpty())
                {
                    continue;
                }

                if (module._pilots.TryGetValue(record.Inherit.Id, out PilotRecord? parent))
                {
                    InheritBlock(ref record.EvadeDodge, parent.EvadeDodge);
                    InheritBlock(ref record.EvadeBreak, parent.EvadeBreak);
                    InheritBlock(ref record.BuzzHeadToward, parent.BuzzHeadToward);
                    InheritBlock(ref record.BuzzPassBy, parent.BuzzPassBy);
                    InheritBlock(ref record.Trail, parent.Trail);
                    InheritBlock(ref record.Strafe, parent.Strafe);
                    InheritBlock(ref record.EngineKill, parent.EngineKill);
                    InheritBlock(ref record.Repair, parent.Repair);
                    InheritBlock(ref record.Gun, parent.Gun);
                    InheritBlock(ref record.Mine, parent.Mine);
                    InheritBlock(ref record.Missile, parent.Missile);
                    InheritBlock(ref record.DamageReaction, parent.DamageReaction);
                    InheritBlock(ref record.MissileReaction, parent.MissileReaction);
                    InheritBlock(ref record.Countermeasure, parent.Countermeasure);
                    InheritBlock(ref record.Formation, parent.Formation);
                    InheritBlock(ref record.Job, parent.Job);
                }
            }
            else if (ini.IsValue("evade_dodge_id"))
            {
                record.EvadeDodge = ini.GetValueString();
            }
            else if (ini.IsValue("evade_break_id"))
            {
                record.EvadeBreak = ini.GetValueString();
            }
            else if (ini.IsValue("buzz_head_toward_id"))
            {
                record.BuzzHeadToward = ini.GetValueString();
            }
            else if (ini.IsValue("buzz_pass_by_id"))
            {
                record.BuzzPassBy = ini.GetValueString();
            }
            else if (ini.IsValue("trail_id"))
            {
                record.Trail = ini.GetValueString();
            }
            else if (ini.IsValue("strafe_id"))
            {
                record.Strafe = ini.GetValueString();
            }
            else if (ini.IsValue("engine_kill_id"))
            {
                record.EngineKill = ini.GetValueString();
            }
            else if (ini.IsValue("repair_id"))
            {
                record.Repair = ini.GetValueString();
            }
            else if (ini.IsValue("gun_id"))
            {
                record.Gun = ini.GetValueString();
            }
            else if (ini.IsValue("mine_id"))
            {
                record.Mine = ini.GetValueString();
            }
            else if (ini.IsValue("missile_id"))
            {
                record.Missile = ini.GetValueString();
            }
            else if (ini.IsValue("damage_reaction_id"))
            {
                record.DamageReaction = ini.GetValueString();
            }
            else if (ini.IsValue("missile_reaction_id"))
            {
                record.MissileReaction = ini.GetValueString();
            }
            else if (ini.IsValue("countermeasure_id"))
            {
                record.Countermeasure = ini.GetValueString();
            }
            else if (ini.IsValue("formation_id"))
            {
                record.Formation = ini.GetValueString();
            }
            else if (ini.IsValue("job_id"))
            {
                record.Job = ini.GetValueString();
            }
        }

        if (!nickname.IsEmpty())
        {
            module._pilots.TryAdd(nickname.Id, record);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.BuzzHeadTowardUse> blocks, ref ShipAi.Personality.BuzzHeadTowardUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.BuzzHeadTowardUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.BuzzPassByUse> blocks, ref ShipAi.Personality.BuzzPassByUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.BuzzPassByUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.CountermeasureUse> blocks, ref ShipAi.Personality.CountermeasureUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.CountermeasureUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.DamageReactionSettings> blocks, ref ShipAi.Personality.DamageReactionSettings block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.DamageReactionSettings? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.EngineKillUse> blocks, ref ShipAi.Personality.EngineKillUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.EngineKillUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.EvadeBreakUse> blocks, ref ShipAi.Personality.EvadeBreakUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.EvadeBreakUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.EvadeDodgeUse> blocks, ref ShipAi.Personality.EvadeDodgeUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.EvadeDodgeUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.FormationUse> blocks, ref ShipAi.Personality.FormationUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.FormationUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.GunUse> blocks, ref ShipAi.Personality.GunUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.GunUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.MineUse> blocks, ref ShipAi.Personality.MineUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.MineUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.MissileReactionSettings> blocks, ref ShipAi.Personality.MissileReactionSettings block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.MissileReactionSettings? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.MissileUse> blocks, ref ShipAi.Personality.MissileUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.MissileUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.RepairUse> blocks, ref ShipAi.Personality.RepairUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.RepairUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.StrafeUse> blocks, ref ShipAi.Personality.StrafeUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.StrafeUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyBlock(in IdString nickname, Dictionary<uint, ShipAi.Personality.TrailUse> blocks, ref ShipAi.Personality.TrailUse block)
    {
        if (nickname.IsEmpty())
        {
            return;
        }
        if (blocks.TryGetValue(nickname.Id, out ShipAi.Personality.TrailUse? found))
        {
            block.CopyFrom(found);
        }
    }

    internal static void ApplyJobBlock(in IdString job, ShipAi.Personality personality)
    {
        if (job.IsEmpty())
        {
            return;
        }
        if (!ContentModule.Current._jobBlocks.TryGetValue(job.Id, out ShipAi.Personality.JobSettings? block))
        {
            return;
        }

        bool force = block.ForceAttackFormationUsed ? block.ForceAttackFormation
            : personality.Job.ForceAttackFormation;
        personality.Job.CopyFrom(block);
        personality.Job.ForceAttackFormation = force;
    }
}
