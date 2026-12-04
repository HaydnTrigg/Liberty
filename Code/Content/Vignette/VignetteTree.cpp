#include <math.h>
#include <string.h>

#include <algorithm>
#include <deque>

#include <Common/INI_Reader.h>
#include <Common/weighted_vector.h>

#include "ContentInternal.h"
#include "Vignette/Vignette.h"

/*
 * VignetteTree.cpp
 *
 * The vignette decision tree, the random missions' generator: the one tree
 * is a static object whose constructor reads the RandomMissions files when
 * the DLL is loaded. For a mission request (create) it picks a leaf that
 * fits, a path to it, and makes the encounter the path describes.
 *
 * The constructor fills the tables of other units (the bonus loot, the solar
 * formations, the killable solars, the critical loot) and the generator's
 * own (money, rank_difficulty). The objects of this file are therefore
 * initialised after those of every other unit: their initialisers go into a
 * section of the C runtime's initialiser table that comes after the one of
 * the ordinary (".CRT$XCU") initialisers. Within the file, the tables come
 * before the tree.
 */

#if defined(_MSC_VER) && !defined(__clang__)
#pragma warning(disable: 4075)	// the initialiser section is deliberate
#endif
#pragma init_seg(".CRT$XCV")

// The reward of a difficulty ("Diff2Money = difficulty, money") and the
// difficulties of the NPC ranks by formation size.
std::map<float, int> VignetteGenerator::money;
std::map<int, std::vector<float>> VignetteGenerator::rank_difficulty;

namespace
{
	// The generator (g_vignette_generator points to it).
	VignetteDecisionTree s_vignette_tree;

	// RandomMissions\Diff2Money.ini.
	void ReadDiff2Money(INI_Reader& ini)
	{
		while (ini.read_header())
		{
			if (!ini.is_header("Diff2Money"))
			{
				continue;
			}

			while (ini.read_value())
			{
				if (ini.is_value("Diff2Money"))
				{
					const float difficulty = ini.get_value_float(0);
					const int money = ini.get_value_int(1);
					VignetteGenerator::money.insert(std::make_pair(difficulty, money));
				}
			}
		}
	}

	// The string id of the frame of a mission's offer text.
	const unsigned int OFFER_TEXT = 0x50001;

	// The node a step of a path leads to: the first child for a true step.
	unsigned int StepChild(const VignetteNode& node, bool first)
	{
		return first ? node.children[0] : node.children[1];
	}
}

VignetteParams::VignetteParams()
	: offer_group(static_cast<unsigned int>(-1)), enemy_group(static_cast<unsigned int>(-1)), reward(0), rep_reward(0.0f),
	rep_hit(0.0f), offer_base(0), difficulty(0.0f), zone(0), position(0.0f, 0.0f, 0.0f), player(0), system(0)
{
}

VignetteDecisionTree::VignetteDecisionTree() : loaded(false), built(false), root(static_cast<unsigned int>(-1))
{
	INI_Reader ini;

	if (OpenDataIni("RandomMissions\\NpcRankToDiff.ini", ini))
	{
		LoadRankDifficulties(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\Diff2Money.ini", ini))
	{
		ReadDiff2Money(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\RMLootInfo.ini", ini))
	{
		ReadBonusLoot(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\SolarFormations.ini", ini))
	{
		ReadSolarFormations(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\KillableSolars.ini", ini))
	{
		ReadKillableSolars(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\VignetteCriticalLoot.ini", ini))
	{
		ReadVignetteCriticalLoot(ini);
		ini.close();
	}

	if (OpenDataIni("RandomMissions\\VignetteParams.ini", ini))
	{
		load(ini);
		ini.close();
	}
}

VignetteDecisionTree::~VignetteDecisionTree()
{
	if (loaded)
	{
		reset();
	}
}

// Every section is a node ([DecisionNode], [DataNode], [DocumentationNode]
// are read; as shipped, a section of another name adds an empty node too).
void VignetteDecisionTree::load(INI_Reader& ini)
{
	while (ini.read_header())
	{
		VignetteNode node;
		if (ini.is_header("DecisionNode") || ini.is_header("DocumentationNode") || ini.is_header("DataNode"))
		{
			node.read(ini);
		}
		nodes.insert(std::map<unsigned int, VignetteNode>::value_type(node.id, node));
	}

	build();
	loaded = true;
}

void VignetteDecisionTree::reset()
{
	loaded = false;
	built = false;
	root = static_cast<unsigned int>(-1);
	leaves.clear();
	nodes.clear();
}

// The request must be complete: the groups, a reward, a reputation reward
// and hit, the offering base, a difficulty in range, the zone, a position, the
// player and the system.
bool VignetteDecisionTree::create(const VignetteParams& params, RefPtr<EncounterDesc>& desc, VignetteTreePath& path)
{
	LoadPendingSystem(params.system);
	desc.release();

	if (params.offer_group == static_cast<unsigned int>(-1) || params.enemy_group == static_cast<unsigned int>(-1) ||
		params.reward <= 0 || !(params.rep_reward > 0.0f) || !(params.rep_hit < 0.0f) || params.offer_base == 0 ||
		!(params.difficulty >= DIFFICULTY_MIN) || !(params.difficulty <= DIFFICULTY_MAX) || params.zone == 0 ||
		params.position.x * params.position.x + params.position.y * params.position.y +
		params.position.z * params.position.z == 0.0f || params.player == 0 || params.system == 0)
	{
		return false;
	}

	const unsigned int leaf = pick_leaf(params);
	if (leaf == static_cast<unsigned int>(-1) || !find_path(path, leaf, params.difficulty, params.offer_group))
	{
		return false;
	}
	return make_encounter(path, params, desc);
}

unsigned int VignetteDecisionTree::pick_leaf(const VignetteParams& params)
{
	weighted_vector<unsigned int> found;
	for (unsigned int id : leaves)
	{
		const VignetteNode& node = nodes.find(id)->second;
		if (node.fits(params))
		{
			found.push_back(std::pair<unsigned int, float>(node.id, node.data.weight));
		}
	}

	// None if no leaf fits or the weights add up to 0.
	const weighted_vector<unsigned int>::iterator pick = found.Pick();
	return pick != found.end() ? pick->first : static_cast<unsigned int>(-1);
}

void VignetteDecisionTree::find_paths(std::vector<VignetteTreePath>& paths, std::list<bool>& path, unsigned int id,
	VignetteRange range, unsigned int group)
{
	const VignetteNode& node = nodes.find(id)->second;

	if (node.parents.empty())
	{
		paths.push_back(VignetteTreePath());
		paths.back().assign(path.begin(), path.end());
		return;
	}

	for (unsigned int parent_id : node.parents)
	{
		const VignetteNode& parent = nodes.find(parent_id)->second;
		const bool first = parent.children[0] == id;

		if (parent.ranges.overlaps(range) &&
			(parent.data.offer_groups.empty() || parent.data.offer_groups.contains(group)))
		{
			// The range left for the nodes above: the parent's own share off.
			VignetteRange above;
			above.low = range.low - parent.data.difficulty.high;
			above.high = range.high - parent.data.difficulty.low;

			path.push_front(first);
			find_paths(paths, path, parent.id, above, group);
			path.pop_front();
		}
	}
}

VignetteTreePath* VignetteDecisionTree::pick_path(std::vector<VignetteTreePath>& paths)
{
	weighted_vector<VignetteTreePath*> chances;

	for (VignetteTreePath& path : paths)
	{
		float chance = 1.0f;
		unsigned int id = root;
		for (bool first : path)
		{
			const VignetteNode& node = nodes.find(id)->second;
			chance *= first ? node.get_first_chance() : 1.0f - node.get_first_chance();
			id = StepChild(node, first);
		}
		chances.push_back(std::pair<VignetteTreePath*, float>(&path, chance));
	}

	// None if there are no paths or the chances add up to 0.
	const weighted_vector<VignetteTreePath*>::iterator pick = chances.Pick();
	return pick != chances.end() ? pick->first : nullptr;
}

bool VignetteDecisionTree::find_path(VignetteTreePath& path, unsigned int leaf, float difficulty, unsigned int group)
{
	std::vector<VignetteTreePath> paths;
	std::list<bool> steps;
	find_paths(paths, steps, leaf, VignetteRange(difficulty, difficulty), group);

	const VignetteTreePath* picked = pick_path(paths);
	if (picked == nullptr)
	{
		return false;
	}
	path = *picked;
	return true;
}

void VignetteDecisionTree::disable(const std::vector<unsigned int>& children)
{
	for (unsigned int id : children)
	{
		VignetteNode& child = nodes.find(id)->second;
		if (child.implemented)
		{
			child.implemented = false;
			disable(child.children);
		}
	}
}

void VignetteDecisionTree::add_ranges(unsigned int id)
{
	VignetteNode& node = nodes.find(id)->second;

	if (node.ranges.ranges.empty())
	{
		node.ranges.add(node.data.difficulty);
	}

	for (unsigned int child_id : node.children)
	{
		VignetteNode& child = nodes.find(child_id)->second;
		VignetteRangeList child_ranges = node.ranges;
		child_ranges.shift(child.data.difficulty);
		child.ranges.add(child_ranges);
		add_ranges(child.id);
	}
}

void VignetteDecisionTree::build()
{
	if (built)
	{
		return;
	}

	// (As shipped: a child that is not a node gets an empty one.)
	for (std::pair<const unsigned int, VignetteNode>& entry : nodes)
	{
		for (unsigned int child : entry.second.children)
		{
			nodes[child].parents.push_back(entry.second.id);
		}
	}

	// The root: up from the first node along the first parents.
	root = nodes.begin()->first;
	while (!nodes.find(root)->second.parents.empty())
	{
		root = nodes.find(root)->second.parents[0];
	}

	for (std::pair<const unsigned int, VignetteNode>& entry : nodes)
	{
		if (!entry.second.implemented)
		{
			disable(entry.second.children);
		}
	}

	for (std::pair<const unsigned int, VignetteNode>& entry : nodes)
	{
		if (entry.second.implemented && entry.second.children.empty())
		{
			leaves.push_back(entry.second.id);
		}
	}

	add_ranges(root);
	built = true;
}

// The objectives 1 - 3 (the guides) are placed at the mission's position. As
// shipped: a second objective of a type is dropped and lost.
void VignetteDecisionTree::add_rules(const VignetteParams& params, RefPtr<EncounterDesc>& desc,
	VignetteObjectiveTexts& objectives)
{
	BattleEncounterDesc* battle = static_cast<BattleEncounterDesc*>(desc.object);

	for (const std::pair<const int, EncounterText>& text : objectives)
	{
		EncounterObjective* rule;
		if (text.first == OBJECTIVE_GUIDE_TO_PRE_BATTLE || text.first == OBJECTIVE_GUIDE_TO_MAIN_BATTLE ||
			text.first == OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE)
		{
			EncounterObjective* objective = new EncounterObjective(text.second);
			objective->set_target(params.system, OBJECTIVE_MARKER_VALUE, params.position);
			rule = objective;
		}
		else
		{
			rule = new EncounterObjectsObjective(text.second);
		}

		// As shipped: an objective of no table's type (an unknown
		// "objective_text" name) has no table.
		EncounterRuleTable* table = nullptr;
		switch (text.first)
		{
		case OBJECTIVE_GUIDE_TO_PRE_BATTLE:
		case OBJECTIVE_GUIDE_TO_MAIN_BATTLE:
		case OBJECTIVE_RETURN_TO_BATTLE:
		case OBJECTIVE_DESTROY_LOOT:
		case OBJECTIVE_TRACTOR_LOOT:
		case OBJECTIVE_RETURN_LOOT:
		case OBJECTIVE_JETTISON_LOOT:
			table = &battle->spawner.table;
			break;
		case OBJECTIVE_KILL_BIG_SOLAR:
		case OBJECTIVE_KILL_OTHER_SOLARS:
			table = &battle->main_solars.table;
			break;
		case OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE:
		case OBJECTIVE_PB_KILL_SHIPS:
		case OBJECTIVE_PB_KILL_BIG_SHIPS:
		case OBJECTIVE_PB_DONT_KILL_SHIPS:
			table = &battle->pre_battle.table;
			break;
		case OBJECTIVE_MB_KILL_SHIPS:
		case OBJECTIVE_MB_KILL_BIG_SHIPS:
		case OBJECTIVE_MB_DONT_KILL_SHIPS:
			table = &battle->main_battle.table;
			break;
		}

		// The ship objectives go into their battle's table under one type.
		int type = text.first;
		switch (type)
		{
		case OBJECTIVE_PB_KILL_SHIPS:
		case OBJECTIVE_MB_KILL_SHIPS:
			type = OBJECTIVE_KILL_SHIPS;
			break;
		case OBJECTIVE_PB_KILL_BIG_SHIPS:
		case OBJECTIVE_MB_KILL_BIG_SHIPS:
			type = OBJECTIVE_KILL_BIG_SHIPS;
			break;
		case OBJECTIVE_PB_DONT_KILL_SHIPS:
		case OBJECTIVE_MB_DONT_KILL_SHIPS:
			type = OBJECTIVE_DONT_KILL_SHIPS;
			break;
		}

		table->insert(EncounterRuleTable::value_type(type, rule));
	}
}

// Each node of the path adds its objective texts, may replace or extend the
// offer (a random one of its offer texts) and replaces the reward / failure
// texts it has.
void VignetteDecisionTree::add_texts(const VignetteParams& params, VignetteTreePath& path, RefPtr<EncounterDesc>& desc)
{
	EncounterDesc* encounter = desc.object;
	FmtStr& title = encounter->title;
	const bool offer_singular = FindFactionProps(params.offer_group)->singular;
	const bool enemy_singular = FindFactionProps(params.enemy_group)->singular;
	VignetteNode* node = &nodes.find(root)->second;
	VignetteObjectiveTexts objectives;

	title.begin_mad_lib(OFFER_TEXT);

	for (VignetteTreePath::iterator step = path.begin(); ; ++step)
	{
		for (const std::pair<const int, EncounterText>& text : node->data.objective_texts)
		{
			objectives[text.first] = text.second;
		}

		if (!node->data.offer_texts.empty())
		{
			std::vector<VignetteOfferText>::iterator text = RandomElement(node->data.offer_texts);
			if (!text->append_mode)
			{
				title.clear();
				title.begin_mad_lib(OFFER_TEXT);
			}
			text->append(offer_singular, enemy_singular, title, *encounter);
		}

		if (!node->data.reward_text.is_empty())
		{
			encounter->reward_text = node->data.reward_text;
		}
		if (!node->data.failure_text.is_empty())
		{
			encounter->failure_text = node->data.failure_text;
		}

		if (node->children.empty())
		{
			break;
		}
		node = &nodes.find(StepChild(*node, *step))->second;
	}

	add_rules(params, desc, objectives);
	title.end_mad_lib();
}

// A condition for each comm sequence line: started by its event, delayed by
// a random time between its delays.
void VignetteDecisionTree::add_comms(VignetteTreePath& path, BattleEncounterDesc* battle)
{
	const VignetteNode* node = &nodes.find(root)->second;
	VignetteTreePath::iterator step = path.begin();

	for (;;)
	{
		for (const VignetteCommLine& line : node->data.comm_sequence)
		{
			battle->spawner.conditions.push_back(EncounterCondition());
			EncounterCondition& condition = battle->spawner.conditions.back();
			condition.event = line.event;
			condition.delay = RandomBetween(line.min_delay, line.max_delay);

			for (const SceneString& voice : line.lines)
			{
				EncounterCommLine* comm = new EncounterCommLine;
				comm->audience = line.receiver;
				comm->speaker = voice.id;
				comm->line = voice.text;
				condition.lines.push_back(comm);
			}
		}

		if (node->children.empty())
		{
			break;
		}
		node = &nodes.find(StepChild(*node, *step))->second;
		++step;
	}
}

bool VignetteDecisionTree::make_encounter(VignetteTreePath& path, const VignetteParams& params,
	RefPtr<EncounterDesc>& desc)
{
	// The path's nodes decide the battle, stage by stage; a node that does not
	// allow the zone's type ends it.
	VignetteStage* stage = new VignetteStage;
	const unsigned int zone_type = GetSystemInfo(params.system)->find_zone(params.zone)->type;
	const VignetteNode* node = &nodes.find(root)->second;

	for (bool first : path)
	{
		if ((zone_type & node->data.zone_types) == 0)
		{
			delete stage;
			return false;
		}

		if (stage->select(*node, first) && stage->decided())
		{
			VignetteStage* next = stage->next();
			delete stage;
			stage = next;
		}

		node = &nodes.find(StepChild(*node, first))->second;
	}

	const bool ok = stage->create(params, desc);
	delete stage;
	if (!ok || desc.object == nullptr)
	{
		return false;
	}

	desc->system = GetSystemInfo(params.system);
	desc->offer_group = params.offer_group;
	desc->enemy_group = params.enemy_group;

	// The level of the difficulty: a cubic up to 0.9, then a logarithm;
	// rounded, at least 1.
	const float difficulty = params.difficulty;
	float level;
	if (difficulty < 0.900376)
	{
		level = static_cast<float>(15.193 * difficulty * difficulty * difficulty - 28.236 * difficulty * difficulty +
			28.682 * difficulty - 1.0113);
	}
	else
	{
		level = static_cast<float>(log(difficulty) * 6.3693 + 13.668);
	}
	if (level < 0.0f)
	{
		level = 0.0f;
	}
	const float rounded = static_cast<float>(static_cast<int>(floor(level + 0.5)));
	desc->level = (std::max)(1.0f, rounded);

	desc->reward = params.reward;
	desc->rep_hit = params.rep_hit;
	desc->rep_reward = params.rep_reward;
	desc->offer_base = params.offer_base;
	desc->mc_costume = FindFactionProps(params.offer_group)->mc_costume;
	pub::GetVoiceID(desc->voice, "mc_leg_m01");
	add_texts(params, path, desc);

	if (desc->kind > 0 && desc->kind <= 3)
	{
		add_comms(path, static_cast<BattleEncounterDesc*>(desc.object));
	}
	return true;
}
