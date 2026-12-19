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

        ApplyBlock(record.EvadeDodge, module._evadeDodgeBlocks, personality.EvadeDodge);
        ApplyBlock(record.EvadeBreak, module._evadeBreakBlocks, personality.EvadeBreak);
        ApplyBlock(record.BuzzHeadToward, module._buzzHeadTowardBlocks, personality.BuzzHeadToward);
        ApplyBlock(record.BuzzPassBy, module._buzzPassByBlocks, personality.BuzzPassBy);
        ApplyBlock(record.Trail, module._trailBlocks, personality.Trail);
        ApplyBlock(record.Strafe, module._strafeBlocks, personality.Strafe);
        ApplyBlock(record.EngineKill, module._engineKillBlocks, personality.EngineKill);
        ApplyBlock(record.Repair, module._repairBlocks, personality.Repair);
        ApplyBlock(record.Gun, module._gunBlocks, personality.Gun);
        ApplyBlock(record.Mine, module._mineBlocks, personality.Mine);
        ApplyBlock(record.Missile, module._missileBlocks, personality.Missile);
        ApplyBlock(record.DamageReaction, module._damageReactionBlocks, personality.DamageReaction);
        ApplyBlock(record.MissileReaction, module._missileReactionBlocks, personality.MissileReaction);
        ApplyBlock(record.Countermeasure, module._countermeasureBlocks, personality.Countermeasure);
        ApplyBlock(record.Formation, module._formationBlocks, personality.Formation);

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

    internal static void LoadBlock<T>(IniFileReader ini, BlockReader<T> read, Dictionary<uint, T> blocks) where T : new()
    {
        T block = new T();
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

    private static readonly IniFields<PilotRecord> PilotFields = new()
    {
        ["evade_dodge_id"] = (record, ini) => record.EvadeDodge = ini.GetValueString(),
        ["evade_break_id"] = (record, ini) => record.EvadeBreak = ini.GetValueString(),
        ["buzz_head_toward_id"] = (record, ini) => record.BuzzHeadToward = ini.GetValueString(),
        ["buzz_pass_by_id"] = (record, ini) => record.BuzzPassBy = ini.GetValueString(),
        ["trail_id"] = (record, ini) => record.Trail = ini.GetValueString(),
        ["strafe_id"] = (record, ini) => record.Strafe = ini.GetValueString(),
        ["engine_kill_id"] = (record, ini) => record.EngineKill = ini.GetValueString(),
        ["repair_id"] = (record, ini) => record.Repair = ini.GetValueString(),
        ["gun_id"] = (record, ini) => record.Gun = ini.GetValueString(),
        ["mine_id"] = (record, ini) => record.Mine = ini.GetValueString(),
        ["missile_id"] = (record, ini) => record.Missile = ini.GetValueString(),
        ["damage_reaction_id"] = (record, ini) => record.DamageReaction = ini.GetValueString(),
        ["missile_reaction_id"] = (record, ini) => record.MissileReaction = ini.GetValueString(),
        ["countermeasure_id"] = (record, ini) => record.Countermeasure = ini.GetValueString(),
        ["formation_id"] = (record, ini) => record.Formation = ini.GetValueString(),
        ["job_id"] = (record, ini) => record.Job = ini.GetValueString(),
    };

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
            else
            {
                PilotFields.Read(ini, record);
            }
        }

        if (!nickname.IsEmpty())
        {
            module._pilots.TryAdd(nickname.Id, record);
        }
    }

    internal static void ApplyBlock<T>(in IdString nickname, Dictionary<uint, T> blocks, T block) where T : class, ICopyFrom<T>
    {
        if (!nickname.IsEmpty() && blocks.TryGetValue(nickname.Id, out T? found))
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
