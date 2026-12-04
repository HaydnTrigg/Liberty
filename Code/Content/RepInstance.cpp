#include "NpcClasses.h"

/*
 * RepInstance.cpp
 *
 * The reputation instance of a content object (NPCs, solars): the instance
 * id pub::Reputation hands out, -1 until one is allocated.
 */

RepInstance::RepInstance(const void* owner) : rep(-1)
{
	(void)owner;
}

RepInstance::~RepInstance()
{
}

int RepInstance::get_rep() const
{
	return rep;
}

// The reputation group of the instance.
unsigned int RepInstance::get_affiliation() const
{
	unsigned int affiliation;
	pub::Reputation::GetAffiliation(get_rep(), affiliation);
	return affiliation;
}
