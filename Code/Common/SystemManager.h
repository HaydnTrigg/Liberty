#pragma once

#ifndef SYSTEMMANAGER_H
#define SYSTEMMANAGER_H

#include "Common.h"
#include "TargetManager.h"

/*
 * SystemManager.h
 *
 * The pilot of a ship's AI as the server sees it (IBehaviorManager::get_sys):
 * a flag pub::AI::SubmitState sets and the target manager the forced
 * targets go to. Common.dll's own code knows the whole object as its
 * PilotState, which derives from this class.
 */

class COMMON_DEC SystemManager
{
public:
	// Maneuvers::enabled (SetFlagParams' flag 1).
	void set_maneuvers_enabled(bool enabled);

	TargetManager& get_target_manager();
};

#endif // SYSTEMMANAGER_H
