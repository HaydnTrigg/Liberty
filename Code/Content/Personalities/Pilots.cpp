#include <map>

#include "ContentInternal.h"
#include "Personalities/Personalities.h"

/*
 * Pilots.cpp
 *
 * The pilots of the pilot files (missions\pilots_population.ini,
 * missions\pilots_story.ini): the [<Block>] sections go into one map per
 * block kind by nickname id, the [Pilot] sections - one block nickname per
 * kind, inherited from another pilot - into the pilot map. A personality is
 * put together from a pilot's blocks (LoadPilotPersonality); a [JobBlock] can
 * be laid over it (LoadPilot).
 */

namespace
{
	typedef pub::AI::Personality Personality;

	// A [Pilot] section: the pilot it inherits from and the nickname of each
	// of its blocks (empty: the personality keeps its own).
	struct PilotRecord
	{
		ID_String inherit;
		ID_String evade_dodge;
		ID_String evade_break;
		ID_String buzz_head_toward;
		ID_String buzz_pass_by;
		ID_String trail;
		ID_String strafe;
		ID_String engine_kill;
		ID_String repair;
		ID_String gun;
		ID_String mine;
		ID_String missile;
		ID_String damage_reaction;
		ID_String missile_reaction;
		ID_String countermeasure;
		ID_String formation;
		ID_String job;
	};

	std::map<unsigned int, PilotRecord> pilots;
	std::map<unsigned int, Personality::EvadeDodgeUseStruct> evade_dodge_blocks;
	std::map<unsigned int, Personality::EvadeBreakUseStruct> evade_break_blocks;
	std::map<unsigned int, Personality::BuzzHeadTowardUseStruct> buzz_head_toward_blocks;
	std::map<unsigned int, Personality::BuzzPassByUseStruct> buzz_pass_by_blocks;
	std::map<unsigned int, Personality::TrailUseStruct> trail_blocks;
	std::map<unsigned int, Personality::StrafeUseStruct> strafe_blocks;
	std::map<unsigned int, Personality::EngineKillUseStruct> engine_kill_blocks;
	std::map<unsigned int, Personality::RepairUseStruct> repair_blocks;
	std::map<unsigned int, Personality::GunUseStruct> gun_blocks;
	std::map<unsigned int, Personality::MineUseStruct> mine_blocks;
	std::map<unsigned int, Personality::MissileUseStruct> missile_blocks;
	std::map<unsigned int, Personality::DamageReactionStruct> damage_reaction_blocks;
	std::map<unsigned int, Personality::MissileReactionStruct> missile_reaction_blocks;
	std::map<unsigned int, Personality::CountermeasureUseStruct> countermeasure_blocks;
	std::map<unsigned int, Personality::FormationUseStruct> formation_blocks;
	std::map<unsigned int, Personality::JobStruct> job_blocks;

	// Reads one [<Block>] section with its reader into its map (a block
	// without a nickname is dropped; the first block of a nickname wins).
	template <class Block>
	void LoadBlock(INI_Reader& ini, void (*read)(INI_Reader&, Block&, ID_String&), std::map<unsigned int, Block>& blocks)
	{
		Block block;
		ID_String nickname;
		read(ini, block, nickname);
		if (!nickname.IsEmpty())
		{
			blocks.insert(typename std::map<unsigned int, Block>::value_type(nickname.id, block));
		}
	}

	// A block nickname of the inherited pilot, where it names one.
	void Inherit(ID_String& block, const ID_String& parent)
	{
		if (!parent.IsEmpty())
		{
			block = parent;
		}
	}

	// A [Pilot] section. "inherit" takes the blocks the pilot read before
	// names (only where it names one): the keys after it override them, the
	// keys before it are overridden.
	void ReadPilot(INI_Reader& ini)
	{
		PilotRecord record;
		ID_String nickname;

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

				std::map<unsigned int, PilotRecord>::const_iterator it = pilots.find(record.inherit.id);
				if (it != pilots.end())
				{
					const PilotRecord& parent = it->second;
					Inherit(record.evade_dodge, parent.evade_dodge);
					Inherit(record.evade_break, parent.evade_break);
					Inherit(record.buzz_head_toward, parent.buzz_head_toward);
					Inherit(record.buzz_pass_by, parent.buzz_pass_by);
					Inherit(record.trail, parent.trail);
					Inherit(record.strafe, parent.strafe);
					Inherit(record.engine_kill, parent.engine_kill);
					Inherit(record.repair, parent.repair);
					Inherit(record.gun, parent.gun);
					Inherit(record.mine, parent.mine);
					Inherit(record.missile, parent.missile);
					Inherit(record.damage_reaction, parent.damage_reaction);
					Inherit(record.missile_reaction, parent.missile_reaction);
					Inherit(record.countermeasure, parent.countermeasure);
					Inherit(record.formation, parent.formation);
					Inherit(record.job, parent.job);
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
			pilots.insert(std::map<unsigned int, PilotRecord>::value_type(nickname.id, record));
		}
	}

	// The block a pilot names into the personality, if the pilot names one
	// and it is loaded.
	template <class Block>
	void ApplyBlock(const ID_String& nickname, const std::map<unsigned int, Block>& blocks, Block& block)
	{
		if (nickname.IsEmpty())
		{
			return;
		}
		typename std::map<unsigned int, Block>::const_iterator it = blocks.find(nickname.id);
		if (it != blocks.end())
		{
			block = it->second;
		}
	}

	// Lays the [JobBlock] of a nickname over the personality's job; the
	// block's force_attack_formation counts only where the block sets it,
	// otherwise the personality keeps its own. False if there is no such
	// block.
	bool ApplyJobBlock(const ID_String& job, Personality& personality)
	{
		if (job.IsEmpty())
		{
			return false;
		}
		std::map<unsigned int, Personality::JobStruct>::const_iterator it = job_blocks.find(job.id);
		if (it == job_blocks.end())
		{
			return false;
		}

		const Personality::JobStruct& block = it->second;
		const bool force = block.force_attack_formation_used ? block.force_attack_formation
			: personality.job.force_attack_formation;
		personality.job = block;
		personality.job.force_attack_formation = force;
		return true;
	}
}

// The block maps, the pilots last.
void ClearPilots()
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

bool LoadPilots(INI_Reader& ini)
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

// The personality of a pilot: each block the pilot names (and that is
// loaded) replaces the personality's. The job: the inherited pilot's
// [JobBlock], then the pilot's own - only if the pilot names a job itself.
bool LoadPilotPersonality(const unsigned int& pilot, Personality& personality)
{
	std::map<unsigned int, PilotRecord>::const_iterator it = pilots.find(pilot);
	if (it == pilots.end())
	{
		return false;
	}

	const PilotRecord& record = it->second;
	ApplyBlock(record.evade_dodge, evade_dodge_blocks, personality.evade_dodge);
	ApplyBlock(record.evade_break, evade_break_blocks, personality.evade_break);
	ApplyBlock(record.buzz_head_toward, buzz_head_toward_blocks, personality.buzz_head_toward);
	ApplyBlock(record.buzz_pass_by, buzz_pass_by_blocks, personality.buzz_pass_by);
	ApplyBlock(record.trail, trail_blocks, personality.trail);
	ApplyBlock(record.strafe, strafe_blocks, personality.strafe);
	ApplyBlock(record.engine_kill, engine_kill_blocks, personality.engine_kill);
	ApplyBlock(record.repair, repair_blocks, personality.repair);
	ApplyBlock(record.gun, gun_blocks, personality.gun);
	ApplyBlock(record.mine, mine_blocks, personality.mine);
	ApplyBlock(record.missile, missile_blocks, personality.missile);
	ApplyBlock(record.damage_reaction, damage_reaction_blocks, personality.damage_reaction);
	ApplyBlock(record.missile_reaction, missile_reaction_blocks, personality.missile_reaction);
	ApplyBlock(record.countermeasure, countermeasure_blocks, personality.countermeasure);
	ApplyBlock(record.formation, formation_blocks, personality.formation);

	if (!record.job.IsEmpty())
	{
		if (!record.inherit.IsEmpty())
		{
			std::map<unsigned int, PilotRecord>::const_iterator parent = pilots.find(record.inherit.id);
			if (parent != pilots.end())
			{
				ApplyJobBlock(parent->second.job, personality);
			}
		}
		ApplyJobBlock(record.job, personality);
	}
	return true;
}

// The personality of a pilot with the [JobBlock] 'job' laid over it (if
// 'job' is not empty); false if the pilot or the job block is not known.
bool LoadPilot(const ID_String& pilot, const ID_String& job, Personality& personality)
{
	if (!LoadPilotPersonality(pilot.id, personality))
	{
		return false;
	}
	return job.IsEmpty() || ApplyJobBlock(job, personality);
}
