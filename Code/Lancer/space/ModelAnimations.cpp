#include <string.h>

#include <Common/Common.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>

#include "space/ModelAnimations.h"

/*
 * space/ModelAnimations.cpp
 *
 * A model's animation scripts: the scripts of its script set archetype by
 * name with their durations (counted, then read through
 * IAnimation2::enumerate_scripts), and the script instances made of them.
 */

namespace
{
	// enumerate_scripts: one more script.
	void __cdecl CountScript(const char* name, void* misc)
	{
		static_cast<ModelAnimations*>(misc)->count++;
	}

	// enumerate_scripts: the next script's name and duration.
	void __cdecl AddScript(const char* name, void* misc)
	{
		ModelAnimations* animations = static_cast<ModelAnimations*>(misc);
		malloc_strcpy(&animations->names[animations->index], name);
		animations->durations[animations->index] = DALib::Anim->get_duration(animations->loading, name);
		animations->index++;
	}
}

ModelAnimations::ModelAnimations()
{
	init();
}

ModelAnimations::~ModelAnimations()
{
	release();
}

void ModelAnimations::init()
{
	count = 0;
	names = nullptr;
	durations = nullptr;
	scripts = -1;
	loading = -1;
	index = 0;
}

void ModelAnimations::release()
{
	for (int i = 0; i < count; i++)
	{
		malloc_strfree(&names[i]);
	}
	delete[] names;
	names = nullptr;
	delete[] durations;
	durations = nullptr;
	count = 0;
	if (scripts != -1)
	{
		DALib::Anim->release_script_set_arch(scripts);
		scripts = -1;
	}
	init();
}

int ModelAnimations::find(const char* name)
{
	for (int i = 0; i < count; i++)
	{
		if (strcmp(name, names[i]) == 0)
		{
			return i;
		}
	}
	return -1;
}

int ModelAnimations::set_scripts(SCRIPT_SET_ARCH scriptSet)
{
	scripts = scriptSet;
	loading = scriptSet;
	if (scriptSet != -1)
	{
		count = 0;
		DALib::Anim->enumerate_scripts(CountScript, scriptSet, this);
		names = new char*[count];
		durations = new float[count];
		index = 0;
		DALib::Anim->enumerate_scripts(AddScript, loading, this);
	}
	loading = -1;
	index = 0;
	return count;
}

SCRIPT_INST ModelAnimations::create(INSTANCE_INDEX root, int index)
{
	return DALib::Anim->create_script_inst(scripts, root, names[index], 0, 0);
}

void ModelAnimations::release_script(SCRIPT_INST& script)
{
	if (script != -1)
	{
		DALib::Anim->script_stop(script);
		DALib::Anim->release_script_inst(script);
		script = -1;
	}
}
