#pragma once

#ifndef LANCER_SPACE_MODELANIMATIONS_H
#define LANCER_SPACE_MODELANIMATIONS_H

#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>

/*
 * space/ModelAnimations.h
 *
 * A model's animation scripts: the names and durations of the scripts of its
 * script set archetype (DALib::Anim), and script instances of them made and
 * released. The rooms' props and the rooms keep one per model.
 */

struct ModelAnimations
{
	ModelAnimations();
	~ModelAnimations();

	void init();

	// The names and durations freed, the script set archetype released.
	void release();

	// The script's index (-1: none).
	int find(const char* name);

	// The script set archetype: its scripts' names and durations read; the
	// number of the scripts.
	int set_scripts(SCRIPT_SET_ARCH scriptSet);

	// A script instance of the indexed script on the instance.
	SCRIPT_INST create(INSTANCE_INDEX root, int index);

	// A script instance stopped and released (-1 after).
	void release_script(SCRIPT_INST& script);

	int count;
	char** names;					// malloc'ed strings
	float* durations;
	SCRIPT_SET_ARCH scripts;		// -1: none
	SCRIPT_SET_ARCH loading;		// set_scripts' enumeration
	int index;						// set_scripts' enumeration
};

#endif // LANCER_SPACE_MODELANIMATIONS_H
