#include <map>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/HardpointSummary.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <EngBase/JointInfo.h>

#include "cmn/CliArch.h"
#include "cmn/MaterialLib.h"
#include "cmn/MiscUtil.h"
#include "nn/InfocardMap.h"

/*
 * nn/InfocardMap.cpp
 *
 * ShipEquipmentModels, the models of the attached equipment of a ship model
 * (each the model of the good's attachment_archetype on its hardpoint,
 * connected by the good's hp_child or fixed on the hardpoint) and the lights
 * of its always-on light equipment; and the infocard map, the
 * [InfocardMapTable] entries of interface\InfocardMap.ini, made and freed
 * with the neural net and looked up by the help and the nav map for an
 * object's second infocard.
 */

namespace
{
	// The infocard map by ids (nullptr: not made).
	std::map<unsigned int, InfocardMapEntry>* infocardMap = nullptr;

	// interface\InfocardMap.ini's "map = ids, infocard[, flag1, flag2, flag3]"
	// entries (the first entry of an ids is kept).
	void LoadInfocardMap(std::map<unsigned int, InfocardMapEntry>& entries)
	{
		char path[MAX_PATH];
		GetFileSysPath(path, "interface\\InfocardMap.ini", nullptr);

		INI_Reader ini;
		if (!ini.open(path, false))
			return;

		while (ini.read_header())
		{
			if (!ini.is_header("InfocardMapTable"))
				continue;
			while (ini.read_value())
			{
				if (!ini.is_value("map"))
					continue;

				unsigned int ids = static_cast<int>(ini.get_value_float(0));
				InfocardMapEntry entry;
				entry.infocard = static_cast<int>(ini.get_value_float(1));
				entry.flag1 = 1;
				entry.flag2 = 1;
				entry.flag3 = 1;
				if (!ini.is_value_empty(2))
					entry.flag1 = static_cast<int>(ini.get_value_float(2));
				if (!ini.is_value_empty(3))
					entry.flag2 = static_cast<int>(ini.get_value_float(3));
				if (!ini.is_value_empty(4))
					entry.flag3 = static_cast<int>(ini.get_value_float(4));
				entries.insert(std::make_pair(ids, entry));
			}
		}
	}
}

// ---- ShipEquipmentModels -----------------------------------------------------

ShipEquipmentModels::ShipEquipmentModels()
{
	init();
}

ShipEquipmentModels::~ShipEquipmentModels()
{
	release();
}

void ShipEquipmentModels::init()
{
	hardpoints = nullptr;
	count = 0;
	instances.clear();
	equipment.clear();
}

void ShipEquipmentModels::release()
{
	for (MaterialLibEntry*& lib : materials)
		MaterialLib_Release(&lib);
	materials.clear();

	for (int i = 0; i < count; i++)
	{
		if (instances[i] != -1)
		{
			DALib::Engine->destroy_instance(instances[i]);
			instances[i] = -1;
		}
		equipment[i] = 0;
	}

	lights.clear();
	delete hardpoints;
	init();
}

INSTANCE_INDEX ShipEquipmentModels::get_instance(int hardpoint) const
{
	return instances[hardpoint];
}

void ShipEquipmentModels::load(INSTANCE_INDEX root)
{
	hardpoints = new HardpointSummary;
	hardpoints->analyze_instance(root);
	count = hardpoints->get_count();
	instances.assign(count, -1);
	equipment.assign(count, 0);
}

bool ShipEquipmentModels::mount(int hardpoint, const Archetype::Equipment* arch)
{
	if (instances[hardpoint] != -1)
		return false;

	// As shipped: the archetype is recorded even when it has no model.
	unsigned int id = arch->archID.id;
	equipment[hardpoint] = id;
	Archetype::CliRoot* root = static_cast<Archetype::CliRoot*>(arch->cliObj);
	const GoodInfo* good = GoodList::find_by_archetype(id);
	if (good == nullptr || !good->has_visual_attachment())
		return false;

	instances[hardpoint] = LoadModelInstance(good->attachmentArchetype, DALib::Data, nullptr, 0, &root->materialLibs,
		&materials, nullptr);
	const char* childHp = good->hpChild;
	if (childHp != nullptr)
	{
		DALib::Hardpoint->connect(hardpoints->get_instance(hardpoint), PartName(hardpoints->get_name(hardpoint)),
			instances[hardpoint], PartName(childHp));
	}
	else
	{
		// Fixed on the hardpoint's position and orientation.
		JointInfo joint(JT_FIXED);
		const HardpointInfo& info = hardpoints->get_info(hardpoint);
		joint.child_point = info.point;
		joint.rel_orientation = info.orientation;
		DALib::Engine->create_joint(hardpoints->get_instance(hardpoint), instances[hardpoint], &joint);
	}
	return true;
}

void ShipEquipmentModels::unmount(int hardpoint)
{
	if (instances[hardpoint] != -1)
	{
		DALib::Engine->destroy_instance(instances[hardpoint]);
		instances[hardpoint] = -1;
	}
	equipment[hardpoint] = 0;
}

void ShipEquipmentModels::attach(const EquipDescList* list)
{
	for (const EquipDesc& desc : list->equip)
	{
		const Archetype::Equipment* arch = Archetype::GetEquipment(desc.get_arch_id());
		if (arch == nullptr || desc.is_internal())
			continue;

		int hardpoint = hardpoints->find_name(desc.get_hardpoint());
		if (hardpoint != -1)
			mount(hardpoint, arch);
	}
}

void ShipEquipmentModels::attach_lights(const EquipDescList* list)
{
	for (const EquipDesc& desc : list->equip)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(desc.get_arch_id());
		if (arch == nullptr || desc.is_internal())
			continue;

		int hardpoint = hardpoints->find_name(desc.get_hardpoint());
		if (hardpoint == -1)
			continue;

		if (arch->get_class_type() == Archetype::LIGHT && static_cast<Archetype::Light*>(arch)->alwaysOn)
			lights.add(static_cast<Archetype::CliEQLight*>(arch->cliObj), hardpoint);
	}
}

void ShipEquipmentModels::draw_lights(ICamera* camera)
{
	lights.draw(camera);
}

void ShipEquipmentModels::update_lights(float dt)
{
	lights.update(hardpoints, dt);
}

// ---- The infocard map ------------------------------------------------------------

void InfocardMap_Create()
{
	if (infocardMap == nullptr)
	{
		infocardMap = new std::map<unsigned int, InfocardMapEntry>;
		LoadInfocardMap(*infocardMap);
	}
}

void InfocardMap_Destroy()
{
	delete infocardMap;
	infocardMap = nullptr;
}

bool InfocardMap_Find(int ids, const InfocardMapEntry*& entry)
{
	if (infocardMap == nullptr)
		return false;

	auto it = infocardMap->find(ids);
	if (it == infocardMap->end())
		return false;

	entry = &it->second;
	return true;
}
