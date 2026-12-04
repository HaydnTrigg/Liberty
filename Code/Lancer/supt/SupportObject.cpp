#include <Core/Immortal.h>
#include <list>

#include "cmn/CliArch.h"
#include "cmn/MaterialLib.h"
#include "gf/ScriptScene.h"
#include "supt/SupportObject.h"

/*
 * supt/SupportObject.cpp
 *
 * The list of every SupportObject: an object enters it when it is made and
 * leaves it when it is destroyed, releasing the material libraries loaded for
 * it.
 */

namespace
{
	// Made on its first use.
	std::list<SupportObject*>& Objects()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<std::list<SupportObject*>> objectsStorage;
		static std::list<SupportObject*>& objects = objectsStorage;
		return objects;
	}
}

void SupportObject::clear_all()
{
	Objects().clear();
}

std::list<SupportObject*>* SupportObject::all()
{
	return &Objects();
}

SupportObject::SupportObject(RoomObject* room) : room(room)
{
	Objects().push_back(this);
}

SupportObject::~SupportObject()
{
	for (MaterialLibEntry*& material : materials)
	{
		MaterialLib_Release(&material);
	}
	materials.clear();
	Objects().remove(this);
}

const int* SupportObject::get_ambient_color() const
{
	if (scene)
	{
		return &scene->ambient.r;
	}
	return nullptr;
}

void SupportObject::apply_lods(Archetype::CliRoot* root, INSTANCE_INDEX instance)
{
	if (instance != -1)
	{
		root->ApplyLodsTo(instance, nullptr, false);
	}
}
