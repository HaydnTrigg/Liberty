#include <string.h>

#include <vector>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/HardpointSummary.h>
#include <Common/Loadout.h>
#include <Common/RtcSlider.h>
#include <Common/Universe.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/MiscUtil.h"
#include "gf/PropObject.h"
#include "gf/RoomControl.h"
#include "gf/Script.h"

/*
 * gf/ObjectProp.cpp
 *
 * The props of the rooms' sets and of the scripts: the model of an archetype
 * - a ship, a solar, an asteroid, an equipment, or a record of the PetalDB
 * (its file and material libraries) - by the template name ("$..." names stand
 * for an archetype of the room's base), placed on the description's frame; a
 * ship with a loadout (under the "ship_loadouts" slider) gets the loadout's
 * attached equipment connected to its hardpoints and its lights.
 */

namespace
{
	// Whether the debug options let a prop of the category be drawn.
	bool IsCategoryDrawn(int category)
	{
		switch (category)
		{
		case PROP_ROOM:
			return GetConfigOption(CONFIG_BACKGROUND) >= 1;
		case PROP_SHIP:
			return GetConfigOption(CONFIG_OBJECTS) && GetConfigOption(CONFIG_SHIPS);
		default:
			return GetConfigOption(CONFIG_OBJECTS) != 0;
		}
	}
}

PropDesc::PropDesc()
{
	category = -1;
	csys.set_identity();
}

PropObject::PropObject(RoomObject* room, const PropDesc& desc)
	: SupportObject(room)
{
	animations.init();
	init(desc);
}

PropObject::~PropObject()
{
	// A model a script's hardpoint holds is not the prop's to destroy.
	if (!connected && instance != -1)
	{
		for (INSTANCE_INDEX part : parts)
		{
			DALib::Engine->destroy_instance(part);
		}
		DALib::Engine->destroy_instance(instance);
	}
	animations.release();
	delete hardpoints;
	hardpoints = nullptr;
}

void PropObject::load_model(const Archetype::Root* arch, const char* name)
{
	if (arch == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: No valid archetype for prop %s\n", __FILE__, __LINE__, name);
		return;
	}

	Archetype::CliRoot* root = static_cast<Archetype::CliRoot*>(arch->cliObj);
	ARCHETYPE_INDEX index = -1;
	envmap = *static_cast<const char*>(root->envmapMaterial) != '\0';
	instance = LoadModelInstance(arch->archName, DALib::Data, &animations, 0, &root->materialLibs, &materials, &index);
	apply_lods(root, index);
}

void PropObject::load_petal(const PetalInterfaceDatabase::petal_record* record, const char* name)
{
	if (record == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: No valid PetalDB archetype for prop %s\n", __FILE__, __LINE__, name);
		return;
	}

	// The record's name is the file, its "hardpoints" the material libraries.
	std::vector<Archetype::MaterialLibRef> libs;
	for (const UniqueCacheString& file : record->hardpoints)
	{
		libs.push_back(Archetype::MaterialLibRef(file, -1));
	}
	instance = LoadModelInstance(record->name.c_str(), DALib::Data, &animations, 0, &libs, &materials, nullptr);
}

unsigned int PropObject::get_archetype_id(const char* name)
{
	if (*name != '$')
	{
		return CreateID(name);
	}

	const Universe::IBase* base = Universe::get_base(room->base);
	if (_stricmp(name, ShipSml01) == 0)
	{
		return base->get_ship_sml_01();
	}
	if (_stricmp(name, ShipSml02) == 0)
	{
		return base->get_ship_sml_02();
	}
	if (_stricmp(name, ShipSml03) == 0)
	{
		return base->get_ship_sml_03();
	}
	if (_stricmp(name, ShipMdm01) == 0)
	{
		return base->get_ship_mdm_01();
	}
	if (_stricmp(name, ShipMdm02) == 0)
	{
		return base->get_ship_mdm_02();
	}
	if (_stricmp(name, ShipMdm03) == 0)
	{
		return base->get_ship_mdm_03();
	}
	if (_stricmp(name, ShipLrg01) == 0)
	{
		return base->get_ship_lrg_01();
	}
	if (_stricmp(name, ShipLrg02) == 0)
	{
		return base->get_ship_lrg_02();
	}
	if (_stricmp(name, ShipLrg03) == 0)
	{
		return base->get_ship_lrg_03();
	}
	if (_stricmp(name, TerrainTiny) == 0)
	{
		return base->get_terrain_tiny();
	}
	if (_stricmp(name, TerrainSml) == 0)
	{
		return base->get_terrain_sml();
	}
	if (_stricmp(name, TerrainMdm) == 0)
	{
		return base->get_terrain_mdm();
	}
	if (_stricmp(name, TerrainLrg) == 0)
	{
		return base->get_terrain_lrg();
	}
	if (_stricmp(name, TerrainDyna01) == 0)
	{
		return base->get_terrain_dyna_01();
	}
	if (_stricmp(name, TerrainDyna02) == 0)
	{
		return base->get_terrain_dyna_02();
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid indirection template name %s in prop\n", __FILE__, __LINE__, name);
	return 0;
}

void PropObject::init(const PropDesc& desc)
{
	name = desc.name;
	category = desc.category;
	const char* archetype = desc.archetype.c_str();
	switch (desc.category)
	{
	case PROP_ROOM:
	case PROP_EQUIPMENT_CART:
	case PROP_PROP:
		load_petal(PetalDB_get()->find_record(desc.category, get_archetype_id(archetype)), archetype);
		break;
	case PROP_SHIP:
		load_model(Archetype::GetShip(get_archetype_id(archetype)), archetype);
		break;
	case PROP_SOLAR:
		load_model(Archetype::GetSolar(get_archetype_id(archetype)), archetype);
		break;
	case PROP_ASTEROID:
		load_model(Archetype::GetAsteroid(get_archetype_id(archetype)), archetype);
		break;
	case PROP_EQUIPMENT:
		load_model(Archetype::GetEquipment(get_archetype_id(archetype)), archetype);
		break;
	}

	if (desc.category == PROP_SHIP && !desc.loadout.empty() && RtcSlider::is_enabled("ship_loadouts"))
	{
		load_loadout(desc.loadout.c_str());
	}

	// A model that could not be loaded (or a category outside 0 - 6) leaves
	// the instance -1.
	if (instance != -1)
	{
		DALib::Engine->set_transform(instance, desc.csys.get_transform());
		DALib::Engine->update_instance(instance, 0, 0.0f);
	}
}

void PropObject::load_loadout(const char* name)
{
	const Loadout::Map* loadout = Loadout::Get(CreateID(name));
	if (loadout == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to find loadout %s\n", __FILE__, __LINE__, name);
		return;
	}

	hardpoints = new HardpointSummary;
	hardpoints->analyze_instance(instance);
	for (const EquipDesc& item : loadout->equipment.equip)
	{
		load_equipment(item, hardpoints);
	}
}

void PropObject::load_equipment(const EquipDesc& item, HardpointSummary* hardpoints)
{
	Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
	Archetype::CliRoot* root = static_cast<Archetype::CliRoot*>(equipment->cliObj);
	if (equipment->get_class_type() == Archetype::LIGHT)
	{
		// A light that is always on: a bulb on its hardpoint.
		if (static_cast<Archetype::Light*>(equipment)->alwaysOn)
		{
			const int hardpoint = hardpoints->find_name(item.get_hardpoint());
			if (hardpoint != -1)
			{
				lights.add(static_cast<Archetype::CliEQLight*>(root), hardpoint);
			}
		}
	}
	else if (equipment->is_attached())
	{
		// Attached equipment: its model connected to its hardpoint.
		const INSTANCE_INDEX part = LoadModelInstance(equipment->archName, DALib::Data, nullptr, 0, &root->materialLibs, &materials, nullptr);
		parts.push_back(part);
		const ARCHETYPE_INDEX arch = DALib::Engine->get_instance_archetype(part);
		root->ApplyLodsTo(arch, nullptr, false);
		DALib::Engine->release_archetype(arch);

		const char* parent_hp = item.get_hardpoint();
		const char* child_hp = static_cast<Archetype::AttachedEquipment*>(equipment)->hpChild;
		if (parent_hp != nullptr && child_hp != nullptr)
		{
			const INSTANCE_INDEX parent = hardpoints->find_name_instance(parent_hp);
			if (parent != -1)
			{
				DALib::Hardpoint->connect(parent, PartName(parent_hp), part, PartName(child_hp));
			}
		}
	}
}

void PropObject::update(double dt)
{
	if (running_lights)
	{
		lights.update(hardpoints, static_cast<float>(dt));
	}
	DALib::Anim->update_instance(instance, static_cast<float>(dt));
	DALib::Engine->update_instance(instance, EN_UPDATE_COMPONENTS, static_cast<float>(dt));
}

void PropObject::draw(ICamera* camera)
{
	if (!IsCategoryDrawn(category) || connected)
	{
		return;
	}

	if (category == PROP_EQUIPMENT_CART)
	{
		room->draw_shadow(get_instance(), 0.0f, false);
	}
	room->draw_object(this);
}

void PropObject::draw_lights(ICamera* camera)
{
	if (!IsCategoryDrawn(category))
	{
		return;
	}

	if (!connected && running_lights)
	{
		lights.draw(camera);
	}
}
