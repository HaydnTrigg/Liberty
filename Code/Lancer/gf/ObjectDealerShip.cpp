#include <Common/Archetype.h>
#include <Common/Csys.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "cmn/CliArch.h"
#include "cmn/MiscUtil.h"
#include "gf/DealerShipObject.h"
#include "gf/RoomControl.h"
#include "gf/RoomShips.h"

/*
 * gf/ObjectDealerShip.cpp
 *
 * The ships of the ship dealer's room: the model of a ship for sale (with the
 * material libraries of its client archetype) placed by its mount on a frame
 * of the room, the package's equipment mounted on it.
 */

DealerShipDesc::DealerShipDesc()
{
	ship = nullptr;
	position = Vector(0.0f, 0.0f, 0.0f);
	orientation.set_identity();
	casts_shadow = false;
	floor_height = 0.0f;
	equipment = nullptr;
}

DealerShipObject::DealerShipObject(RoomObject* room, const DealerShipDesc& desc)
	: SupportObject(room)
{
	casts_shadow = false;
	equipment.init();
	init(desc);
}

DealerShipObject::~DealerShipObject()
{
	equipment.release();
	if (instance != -1)
	{
		DALib::Engine->destroy_instance(instance);
	}
}

void DealerShipObject::init(const DealerShipDesc& desc)
{
	casts_shadow = desc.casts_shadow;
	set_floor_height(desc.floor_height - 1.6f);

	Archetype::CliRoot* root = static_cast<Archetype::CliRoot*>(desc.ship->cliObj);
	ARCHETYPE_INDEX arch = -1;
	instance = LoadModelInstance(desc.ship->archName, DALib::Data, nullptr, 0, &root->materialLibs, &materials, &arch);
	if (instance != -1)
	{
		Csys csys;
		csys.init(desc.position, desc.orientation);
		MountInstance(instance, csys);
		envmap = *static_cast<const char*>(root->envmapMaterial) != '\0';
		equipment.load(instance);
		equipment.attach(desc.equipment);
	}
	light_group = 3;
	sort_group = 0;
	render_type = 0;
	apply_lods(root, arch);
}

void DealerShipObject::update(double dt)
{
	DALib::Engine->update_instance(instance, 0, static_cast<float>(dt));
}

void DealerShipObject::draw(ICamera* camera)
{
	if (casts_shadow)
	{
		room->draw_shadow(instance, get_floor_height(), false);
	}
	room->draw_object(this);
}
