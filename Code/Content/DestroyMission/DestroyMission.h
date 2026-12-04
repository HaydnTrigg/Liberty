#pragma once

#ifndef DESTROYMISSION_DESTROYMISSION_H
#define DESTROYMISSION_DESTROYMISSION_H

#include <stdio.h>

#include <list>

#include <Common/CharacterDescriptions.h>
#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "ContentClasses.h"
#include "EncounterClasses.h"
#include "MissionBases.h"

/*
 * DestroyMission.h
 *
 * The random "destroy" missions of the mission board. The creator
 * (DestroyMissionCreator, which MissionDifficulty's CreateMissionCreator
 * makes) picks a mission zone the player can reach in time from the
 * offering base - through trade lanes and jump gates, a few minutes away -,
 * a faction hostile to the offering one that populates the zones there and a
 * vignette (the encounters the vignette generator builds), and describes the
 * mission to the mission vendor. The mission (DestroyMission,
 * ContentClasses.h) starts one encounter state machine after the other and
 * succeeds when all of them have ended.
 */

// The description of a destroy mission: the controller parameters of the
// mission and the [RandomMission] section of a save game.
struct DestroyMissionInfo : public RandomMissionInfo
{
	DestroyMissionInfo() : objective_position(0.0f, 0.0f, 0.0f), objective_zone(0), random_seed(0)
	{
	}

	// Its zone is free again.
	~DestroyMissionInfo() override;

	void save(FILE* file) override;
	void read_value(INI_Reader& ini) override;

	Vector objective_position;				// "objective_pos"
	unsigned int objective_zone;			// "objective_zone"
	unsigned int random_seed;				// "random_seed": the vignette is the same for the same seed
	VignetteTreePath tree_path;				// the path the generator took
	std::list<RefPtr<EncounterDesc>> encounters;
};

// The creator of the destroy missions.
class DestroyMissionCreator : public IMissionCreator
{
public:
	// 0 made; 1 no enemy faction, 2 no encounter, 3 no zone.
	int create(const MissionParams& params, const pub::Controller::CreateParms*& parms) override;
	bool load(INI_Reader& ini, const pub::Controller::CreateParms*& parms, unsigned int player) override;

	// The description owns nothing to release.
	void destroy_parms(const pub::Controller::CreateParms* parms) override
	{
	}

	void describe(const pub::Controller::CreateParms* parms, MissionVendorOfferDescription& description) override;
	bool accept(const pub::Controller::CreateParms* parms, FmtStr& text, int& reason) override;

private:
	// A new description in 'info' (the creator holds its first reference).
	void new_info();

	// The vignette of the description: 0, or 2 if it has no encounter.
	int finish();

	// Whether the player cannot travel from 'from' to 'to' (no path, or a
	// gate on it is locked for him).
	bool is_blocked(unsigned int from, unsigned int to, unsigned int player);

	// The mission zones within 'range' seconds of travel from 'position':
	// near it, reached through the trade lanes, behind the jump gates; and
	// all three (a zone itself takes ZONE_TIME to reach).
	void find_zones(SystemInfo* system, const Vector& position, float range, VectorSet<unsigned int>& zones);
	void find_lane_zones(unsigned int player, SystemInfo* system, const Vector& position, float range,
		VectorSet<unsigned int>& zones);
	void find_gate_zones(unsigned int player, SystemInfo* system, const Vector& position, float range,
		VectorSet<unsigned int>& zones);
	void find_reachable_zones(unsigned int player, SystemInfo* system, const Vector& position, float range,
		VectorSet<unsigned int>& zones);

	// A free mission zone of the offering faction the player can reach (0:
	// none).
	unsigned int find_objective_zone(unsigned int player, SystemInfo* system, const Vector& position, float range);

	// A faction hostile to 'group' that populates the zones near 'position',
	// else any zone of the system (-1: none).
	unsigned int find_enemy_group(SystemInfo* system, const Vector& position, unsigned int group);

	RefPtr<DestroyMissionInfo> info;
};

#endif // DESTROYMISSION_DESTROYMISSION_H
