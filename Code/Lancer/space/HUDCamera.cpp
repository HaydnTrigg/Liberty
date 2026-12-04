#include <math.h>

#include <algorithm>

#include <Common/CEGun.h>
#include <Common/CEScanner.h>
#include <Common/CEquipTraverser.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/FastInvSqrt.h>
#include <Common/IObjDB.h>
#include <Common/ISpatialPartition.h>
#include <Common/ObjectType.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "Interface/KeyMap.h"
#include "Interface/Win3D.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUDCamera.h"
#include "space/HUD_ContactList.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/HUD_Warnings.h"
#include "space/JumpEffect.h"
#include "space/ObjDB.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"
#include "space/SpaceMath.h"

/*
 * space/HUDCamera.cpp
 *
 * The camera of space with the HUD. While it is the view the cockpit's key
 * map (IDR_COCKPIT) and the HUD's buttons are on and it handles the cockpit's
 * keys: the look-around keys (the direction the player's behaviour turns to,
 * eased in; with Shift towards the target, the more the farther the target
 * is from straight behind), the fire key (everything fires once when it goes
 * down, then the guns without a seeker while it is held), the mouse flight
 * toggle and a command passed to the player's ship. Each frame it aims the
 * ship's guns at the HUD's aim point, marks the solars, zones and factions
 * near the player as visited (once a second) and updates the HUD's
 * warnings; the cockpit's cameras shake their view by cameraShake.
 */

float cameraShake = 0.0f;

namespace
{
	// Told to every window while the fire key is held.
	const int FIRING_COMMAND = 0x3006;

	// The visited marks: the solars within 20000 are near enough within
	// seven radii of them (at least 10000; 7000 for the solars whose visit
	// value has the bit 0x10); the zones within 7500.
	const float SOLAR_QUERY_RANGE = 20000.0f;
	const float SOLAR_MIN_RANGE = 10000.0f;
	const float SOLAR_SHORT_RANGE = 7000.0f;
	const unsigned char SOLAR_SHORT_RANGE_VISIT = 0x10;
	const float ZONE_RANGE = 7500.0f;

	// The flags a zone's visited state gets (VISITED_SEEN, with the zones'
	// own 0x08 and 0x20).
	const unsigned char ZONE_VISITED = 0x29;

	const float SHAKE_DECAY = 0.001f;		// per frame
	const float HULL_HIT_SHAKE = 0.02f;
	const float SHIELD_HIT_SHAKE = 0.005f;
	const float LOOK_RAMP_RATE = 2.0f;		// per second
	const float LOOK_TARGET_EXPONENT = 2.0f;

	float visitTimer = 0.0f;
	bool firing = false;					// the fire key is held
	bool firingStarted = false;				// the fire key went down
	float lookRamp = 0.0f;					// the ease-in of the look-around turn (0 - 1)

	// The look-around keys held: +1 / -1 on each axis.
	Vector lookKeysPositive(0.0f, 0.0f, 0.0f);
	Vector lookKeysNegative(0.0f, 0.0f, 0.0f);

	// The keys and the look direction of the last frame.
	Vector lastKeys(0.0f, 0.0f, 0.0f);
	Vector lastLook(0.0f, 0.0f, 0.0f);

	// Once a second: the solars, zones and ships near the player are marked
	// visited (the ships' factions met).
	void UpdateVisited()
	{
		if (Letterbox_IsOn())
			return;
		visitTimer += static_cast<float>(Timing_GetDelta());
		if (visitTimer < 1.0f)
			return;
		visitTimer -= 1.0f;

		GameObject* player = Space_GetPlayer();
		if (!player)
			return;
		Vector position = player->get_position();

		ISpatialPartition* spatial = clientObjDB->get_spatial(OBJ_SOLARS);
		ISpatialPartition::Result<0x800> found;
		if (spatial->query(ISpatialPartition::Sphere(position, SOLAR_QUERY_RANGE), found) > 0)
		{
			for (unsigned int i = 0; i < found.size(); i++)
			{
				CSolar* solar = CSolar::cast(static_cast<GameObject*>(found[i])->cobj);
				unsigned char visit = solar->GetVisitValue();
				if (visit & (VISITED_SEEN | VISITED_NEVER))
					continue;
				float radius = solar->get_radius();
				float distance = (solar->get_position() - position).magnitude() - radius;
				float range = (std::max)(radius * 7.0f, SOLAR_MIN_RANGE);
				if (visit & SOLAR_SHORT_RANGE_VISIT)
					range = SOLAR_SHORT_RANGE;
				if (distance < range)
					Player_SetVisitedState(solar->get_id(), visit | VISITED_SEEN, true);
			}
		}

		ISpatialPartition* tree = Universe::get_system(Player_GetSystem())->get_zone_tree();
		if (tree)
		{
			ISpatialPartition::Result<0x800> zones;
			if (tree->query(ISpatialPartition::Sphere(position, ZONE_RANGE), zones) > 0)
			{
				for (unsigned int i = 0; i < zones.size(); i++)
				{
					// The zone tree holds the zones themselves.
					const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>(zones[i]);
					unsigned char visit = zone->get_visit();
					if (!(visit & (VISITED_SEEN | VISITED_NEVER)) && zone->in_zone(position, ZONE_RANGE))
						Player_SetVisitedState(zone->get_id(), visit | ZONE_VISITED, true);
				}
			}
		}

		// The ships within the scanner's range: their factions met.
		const CShip* ship = CShip::cast(player->cobj);
		float range = defaultScannerRange;
		const CEquip* scanner = ship->equipManager.FindFirst(CEquip::SCANNER_TYPE);
		if (scanner)
			range = static_cast<const CEScanner*>(scanner)->GetRadarRange();
		for (GameObject* object = ObjDB_First(OBJDB_SHIP); object; object = object->next)
		{
			if (object->get_scanned() || object == player)
				continue;
			CShip* other = CShip::cast(object->cobj);
			if (other->is_cloaked())
				continue;
			if ((other->get_position() - position).magnitude_squared() < range * range)
			{
				object->set_scanned(true);
				unsigned int affiliation;
				if (!Reputation::Vibe::GetAffiliation(other->get_vibe(), affiliation, false))
				{
					unsigned char state = 0;
					Player_GetVisitedState(affiliation, state);
					if (!(state & VISITED_SEEN))
						Player_SetVisitedState(affiliation, state | VISITED_FACTION | VISITED_SEEN, true);
				}
			}
		}
	}
}

HUDCamera::HUDCamera() : unknownFC(false), unknownFE(true)
{
}

const char* HUDCamera::get_name()
{
	return "HUDCamera";
}

// The HUD's target too, when the object is a ship.
void HUDCamera::set_target(IObjRW* object)
{
	target = object;
	GameObject* ship = static_cast<GameObject*>(target.get());
	HUD_SetTarget(ship && ship->kind == OBJDB_SHIP ? ship : nullptr);
}

void HUDCamera::set_view_pane(const ViewRect* pane)
{
	GameCamera::set_view_pane(pane);
	HUD_SetPane(pane);
}

bool HUDCamera::activate(const ViewRect* pane)
{
	HUD_SetButtonsShown(true);
	KeyMap_ActivateMap("IDR_COCKPIT");
	const int events[] = { USER_RADIO, USER_X_ROTATE, USER_X_UNROTATE, USER_Y_ROTATE, USER_Y_UNROTATE, USER_Z_ROTATE,
		USER_Z_UNROTATE, USER_FIRE_WEAPONS, USER_TURN_SHIP };
	for (int event : events)
		add(event);
	return GameCamera::activate(pane);
}

void HUDCamera::deactivate()
{
	KeyMap_DeactivateMap("IDR_COCKPIT");
	HUD_SetButtonsShown(false);
	GameCamera::deactivate();
}

// The controls behind the letterbox while the ship is excluded from them;
// the guns aimed and fired; the visited marks, the HUD's warnings; the
// look-around turn.
void HUDCamera::update(float dt)
{
	CShip* ship = CShip::cast(static_cast<GameObject*>(target.get()));
	if (ship)
	{
		if (ship->is_control_excluded(CEqObj::EXCLUDE_PLAYER))
		{
			if (!Timing_IsSuspended())
			{
				Mouse_SetEnabled(false);
				if (!Letterbox_IsOn())
					Letterbox_Set(1.0f, 3.0f);
			}
		}
		else
		{
			Mouse_SetEnabled(true);
			if (Letterbox_IsOn())
				Letterbox_Set(0.0f, 3.0f);
		}
	}

	if (firing && (!ship || !KeyMap_IsCmdKeyDown(USER_FIRE_WEAPONS) || ship->is_control_excluded(CEqObj::EXCLUDE_PLAYER) ||
		neuroNetDialogOpen))
		firing = false;

	Vector aim = targetableObjects->get_aim();
	if (ship)
	{
		CEquipTraverser traverser(CEquip::GUN_TYPE);
		for (CEGun* gun = CEGun::cast(ship->equipManager.Traverse(traverser)); gun;
			gun = CEGun::cast(ship->equipManager.Traverse(traverser)))
			gun->SetTargetPoint(aim);
	}

	if (firing)
	{
		Win3D_Broadcast(FIRING_COMMAND, 0, 0);
		if (firingStarted)
		{
			// Everything at once when the key goes down, then the guns
			// without a seeker.
			firingStarted = false;
			target.get()->fire_weapons(nullptr, 0, &aim, clientID);
		}
		else
		{
			unsigned short guns[32];
			unsigned int count = 0;
			CEquipTraverser traverser(CEquip::GUN_TYPE);
			for (CEGun* gun = CEGun::cast(ship->equipManager.Traverse(traverser)); gun;
				gun = CEGun::cast(ship->equipManager.Traverse(traverser)))
			{
				if (count < 32 && gun->MunitionArch()->seeker == Archetype::Munition::SeekerType::None && gun->IsActive())
					guns[count++] = gun->GetID();
			}
			if (count)
				target.get()->fire_weapons(guns, count, &aim, clientID);
		}
	}

	UpdateVisited();
	HUD_Warnings_Update(dt);

	Vector look = lookKeysPositive + lookKeysNegative;
	if (fast_length(look - lastKeys) > 0.5f)
		lookRamp = 0.0f;
	lastKeys = look;
	look.x = std::clamp(look.x, -1.0f, 1.0f);
	look.y = std::clamp(look.y, -1.0f, 1.0f);
	look.z = std::clamp(look.z, -1.0f, 1.0f);
	if (look.magnitude_squared() < 0.01)
		lookRamp = 0.0f;
	else
		lookRamp = (std::min)(lookRamp + LOOK_RAMP_RATE * dt, 1.0f);

	if (GetKeyState(VK_SHIFT) & 0x8000)
	{
		// Towards the target: the more the farther it is from straight
		// behind.
		IObjRW* other = nullptr;
		target.get()->get_target(other);
		if (other)
		{
			Vector direction = other->get_position() - target.get()->get_position();
			direction.normalize();
			Vector back = -target.get()->get_orientation().get_k();
			float scale = static_cast<float>((1.0 - pow(dot_product(back, direction), LOOK_TARGET_EXPONENT)) * 1.5);
			look *= std::clamp(scale, 0.1f, 1.0f);
		}
	}
	else
		look *= lookRamp;

	if (!look.equal(lastLook, 0.001f))
	{
		HUD_SetDirection(-look.y, -look.x, -look.z);
		lastLook = look;
	}
	GameCamera::update(dt);
}

// The cockpit's keys; USER_RADIO is passed to the target when it is a ship.
bool HUDCamera::handle(int event)
{
	if (NeuroNet_IsUnavailable())
		return false;

	ShipKeyCommand command;
	switch (event)
	{
	case USER_RADIO:
		command.event = event;
		break;
	case USER_X_ROTATE:
		lookKeysPositive.x = KeyMap_GetState()->down ? 1.0f : 0.0f;
		break;
	case USER_X_UNROTATE:
		lookKeysNegative.x = KeyMap_GetState()->down ? -1.0f : 0.0f;
		break;
	case USER_Y_ROTATE:
		lookKeysPositive.y = KeyMap_GetState()->down ? 1.0f : 0.0f;
		break;
	case USER_Y_UNROTATE:
		lookKeysNegative.y = KeyMap_GetState()->down ? -1.0f : 0.0f;
		break;
	case USER_Z_ROTATE:
		lookKeysPositive.z = KeyMap_GetState()->down ? 1.0f : 0.0f;
		break;
	case USER_Z_UNROTATE:
		lookKeysNegative.z = KeyMap_GetState()->down ? -1.0f : 0.0f;
		break;
	case USER_FIRE_WEAPONS:
		if (!Mouse_IsArrowCursor())
		{
			firing = KeyMap_GetState()->down;
			firingStarted = true;
		}
		break;
	case USER_TURN_SHIP:
		HUD_ToggleHidden();
		break;
	default:
		return false;
	}

	if (!command.event)
		return false;
	GameObject* object = static_cast<GameObject*>(target.get());
	Ship* ship = object && object->kind == OBJDB_SHIP ? static_cast<Ship*>(object) : nullptr;
	if (!ship)
		return false;
	ship->key_command(command);
	return true;
}

int HUDCamera::filter_key_command(ShipKeyCommand* command)
{
	if (!neuroNetDialogOpen && HUD_KeyCommand(command))
		return 1;
	return 0;
}

int HUDCamera::handle_key_event(const int* event)
{
	if (neuroNetDialogOpen)
		return 0;
	return HUD_KeyEvent(event);
}

// The HUD (the options interface and hud).
void HUDCamera::render(unsigned int flags, unsigned int unknown)
{
	if (target.get() && GetConfigOption(CONFIG_INTERFACE) && GetConfigOption(CONFIG_HUD))
	{
		glCamera(this);
		HUD_Render(this, static_cast<float>(Timing_GetDelta()));
	}
}

// A hit on the hull or the shield and the ship's jump set the shake.
void HUDCamera::update_shake()
{
	if (cameraShake > 0.0f)
	{
		cameraShake -= SHAKE_DECAY;
		if (cameraShake < 0.0001f)
			cameraShake = 0.0f;
	}

	Ship* ship = static_cast<Ship*>(static_cast<GameObject*>(target.get()));
	if (ship)
	{
		if (ship->hullHit)
		{
			cameraShake = HULL_HIT_SHAKE;
			ship->hullHit = false;
		}
		if (ship->shieldHit)
		{
			cameraShake = (std::max)(cameraShake, SHIELD_HIT_SHAKE);
			ship->shieldHit = false;
		}
		if (ship->jumpState && ship->jumpEffect)
			cameraShake = (std::max)(cameraShake, ship->jumpEffect->get_shake());
	}
}

// Turned at random about its y and z axes, by cameraShake at most.
void HUDCamera::shake(Matrix& orientation)
{
	update_shake();
	if (cameraShake > 0.0f)
	{
		orientation.y_rotate_left(RandRange(-cameraShake, cameraShake));
		orientation.z_rotate_left(RandRange(-cameraShake, cameraShake));
	}
}
