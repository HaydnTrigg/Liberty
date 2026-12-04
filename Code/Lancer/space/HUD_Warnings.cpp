#include <Common/CEScanner.h>
#include <Common/CEquip.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IObjDB.h>
#include <Common/ObjectType.h>
#include <Common/ScanList.h>
#include <Common/Universe.h>
#include <x86math/3dMath.h>

#include "nn/NN_Messaging.h"
#include "space/GameObject.h"
#include "space/HUD_Warnings.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/HUD_Warnings.cpp
 *
 * The ship computer's warnings (voice lines of nn/NN_Messaging.cpp): "anomaly
 * detected" when the scanner shows a jump hole within 2000 m, and - every two
 * seconds outside the trade lanes - "danger" or "warning" with the hazard
 * when the player's ship enters a zone of one (the zones' property flags at
 * its position: radiation, mines, volatile gases, reduced sensors,
 * increased drag). Everything is reset while there is no living player's
 * ship.
 */

namespace
{
	// The property flags of the zones (Universe::ISystem) warned about.
	const unsigned long ZONE_MINES = 0x00001000;
	const unsigned long ZONE_VOLATILE_GASES = 0x00004000;
	const unsigned long ZONE_RADIATION = 0x00040000;
	const unsigned long ZONE_DRAG = 0x00080000;
	const unsigned long ZONE_SENSORS = 0x00100000;

	// How often the zones are looked at, and the radius of the sphere they
	// are looked at with.
	const float WARNING_INTERVAL = 2.0f;
	const float ZONE_RADIUS = 25.0f;

	const float ANOMALY_RANGE_SQUARED = 2000.0f * 2000.0f;

	// The voice lines.
	const unsigned int ANOMALY_DETECTED = CreateID("anomaly_detected");
	const unsigned int DANGER = CreateID("danger");
	const unsigned int RADIATION_DAMAGE_DETECTED = CreateID("radiation_damage_detected");
	const unsigned int MINES_DETECTED = CreateID("mines_detected");
	const unsigned int VOLATILE_GASES_DETECTED = CreateID("volatile_gases_detected");
	const unsigned int WARNING = CreateID("warning");
	const unsigned int SENSOR_EFFICIENCY_REDUCED = CreateID("sensor_efficiency_reduced");
	const unsigned int INCREASED_DRAG_DETECTED = CreateID("increased_drag_detected");

	// The player's ship is in a radiation zone (and not in a planet's
	// atmosphere).
	bool inRadiation = false;

	struct HUDWarnings
	{
		void reset()
		{
			object = 0;
			flags = 0;
			time = WARNING_INTERVAL;
		}

		// A hazard's flag is set in the zones now and was not before.
		bool entered(unsigned long zoneFlags, unsigned long flag) const
		{
			return (zoneFlags & flag) != 0 && (flags & flag) == 0;
		}

		void update(float dt);

		unsigned int object = 0;			// the anomaly warned about
		unsigned long flags = 0;			// the zones' property flags
		float time = WARNING_INTERVAL;		// since the zones were looked at
	};

	void HUDWarnings::update(float dt)
	{
		GameObject* player = Space_GetPlayer();
		if (player == nullptr || player->is_vanished() || CSimple::cast(player)->get_hit_pts() == 0.0f)
		{
			reset();
			inRadiation = false;
			return;
		}

		const Vector& position = player->get_position();
		CShip* ship = CShip::cast(player);

		bool close = false;
		CEScanner* scanner = static_cast<CEScanner*>(ship->equipManager.FindFirst(CEquip::SCANNER_TYPE));
		if (scanner != nullptr)
		{
			const ScanList& list = scanner->scanList;
			for (int i = 0; i < list.count; i++)
			{
				IObjRW* other = list.list[i].get();
				if (other == nullptr)
					continue;
				unsigned int type = 0;
				if (other->get_type(type) != 0 || type != OBJ_JUMP_HOLE)
					continue;
				Vector offset = other->get_position() - position;
				if (offset.x * offset.x + offset.y * offset.y + offset.z * offset.z < ANOMALY_RANGE_SQUARED)
				{
					close = true;
					unsigned int id = other->get_id();
					if (object != id)
					{
						object = id;
						Messaging_Say(ANOMALY_DETECTED, false);
					}
				}
			}
		}
		if (!close)
			object = 0;

		if (ship->is_using_tradelane())
			return;

		time += dt;
		if (time < WARNING_INTERVAL)
			return;

		const Universe::ISystem* system = clientObjDB->get_system();
		Geometry::Sphere sphere;
		sphere.center = position;
		sphere.radius = ZONE_RADIUS;
		unsigned long zoneFlags = system->get_zone_properties(sphere);
		if (zoneFlags != flags)
		{
			// Radiation does not reach a ship in a planet's atmosphere.
			if (zoneFlags & ZONE_RADIATION)
			{
				if (ship != nullptr && ship->atmosphereSolar == nullptr)
					inRadiation = true;
			}
			else
				inRadiation = false;

			if (entered(zoneFlags, ZONE_RADIATION))
			{
				if (ship != nullptr && ship->atmosphereSolar == nullptr)
				{
					Messaging_Say(DANGER, false);
					Messaging_Say(RADIATION_DAMAGE_DETECTED, false);
				}
			}
			else if (entered(zoneFlags, ZONE_MINES))
			{
				Messaging_Say(DANGER, false);
				Messaging_Say(MINES_DETECTED, false);
			}
			else if (entered(zoneFlags, ZONE_VOLATILE_GASES))
			{
				Messaging_Say(DANGER, false);
				Messaging_Say(VOLATILE_GASES_DETECTED, false);
			}
			else if (entered(zoneFlags, ZONE_SENSORS))
			{
				Messaging_Say(WARNING, false);
				Messaging_Say(SENSOR_EFFICIENCY_REDUCED, false);
			}
			else if (entered(zoneFlags, ZONE_DRAG))
			{
				Messaging_Say(WARNING, false);
				Messaging_Say(INCREASED_DRAG_DETECTED, false);
			}
		}
		flags = zoneFlags;
		time = 0.0f;
	}

	HUDWarnings warnings;
}

void HUD_Warnings_Update(float dt)
{
	warnings.update(dt);
}

bool HUD_Warnings_InRadiation()
{
	return inRadiation;
}
