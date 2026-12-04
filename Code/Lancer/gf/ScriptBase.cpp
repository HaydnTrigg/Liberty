#include <string.h>

#include <Common/Common.h>
#include <Common/HardpointSummary.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "gf/Script.h"
#include "gf/ThornComponent.h"

/*
 * gf/ScriptBase.cpp
 *
 * Thorn_Component, the base of the client's entity classes of a Thorn
 * script: what every entity keeps (the scene's frame, its script, type and
 * label) and the hardpoint connection of two entities, through the
 * hardpoints of their engine instances.
 */

Thorn_Component::Thorn_Component(const Csys& csys, ThornScript* script, const ThornEntity& entity)
{
	this->csys = csys;
	this->script = script;
	type = entity.m_entityType;
	malloc_strcpy(&label, entity.m_label);
	reference = (entity.m_thornFlags & THORN_ENTITY_REFERENCE) != 0;
}

Thorn_Component::~Thorn_Component()
{
	malloc_strfree(&label);
}

void Thorn_Component::connect(int child, const char* child_hardpoint, int parent, const char* parent_hardpoint)
{
	Thorn_Component* child_entity = script->components[child];
	Thorn_Component* parent_entity = script->components[parent];
	if (child_entity == nullptr || parent_entity == nullptr)
	{
		return;
	}

	HardpointSummary child_hardpoints;
	HardpointSummary parent_hardpoints;
	child_hardpoints.analyze_instance(child_entity->get_instance());
	parent_hardpoints.analyze_instance(parent_entity->get_instance());

	if (DALib::Hardpoint->connect(parent_hardpoints.find_name_instance(parent_hardpoint), PartName(parent_hardpoint),
			child_hardpoints.find_name_instance(child_hardpoint), PartName(child_hardpoint)))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot connect hardpoint %s on entity %s to hardpoint %s on entity %s",
			__FILE__, __LINE__, parent_hardpoint, parent_entity->label, child_hardpoint, child_entity->label);
	}

	child_hardpoints.destroy();
	parent_hardpoints.destroy();
}

void Thorn_Component::disconnect(int child, const char* child_hardpoint, int parent, const char* parent_hardpoint)
{
	Thorn_Component* child_entity = script->components[child];
	Thorn_Component* parent_entity = script->components[parent];
	if (child_entity == nullptr || parent_entity == nullptr)
	{
		return;
	}

	HardpointSummary child_hardpoints;
	HardpointSummary parent_hardpoints;
	child_hardpoints.analyze_instance(child_entity->get_instance());
	parent_hardpoints.analyze_instance(parent_entity->get_instance());

	if (DALib::Engine->destroy_joint(parent_hardpoints.find_name_instance(parent_hardpoint),
			child_hardpoints.find_name_instance(child_hardpoint)) != TRUE)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot disconnect hardpoint %s on entity %s from hardpoint %s on entity %s",
			__FILE__, __LINE__, parent_hardpoint, parent_entity->label, child_hardpoint, child_entity->label);
	}

	child_hardpoints.destroy();
	parent_hardpoints.destroy();
}

bool Thorn_Component::matches(ThornEntityType type, const char* name)
{
	return !reference && this->type == type && strcmp(label, name) == 0;
}
