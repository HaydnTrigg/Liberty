#include <list>
#include <string.h>

#include <Common/AnimDB.h>
#include <Common/BaseWatcher.h>
#include <Common/CEquip.h>
#include <Common/CETradeLaneEquip.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <RendComp/ICamera.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/Sound.h"
#include "nn/NN_ArrivalText.h"
#include "space/ClientHandlers.h"
#include "space/CliTradeLaneEquip.h"
#include "space/CreateEffect.h"
#include "space/DistanceFade.h"
#include "space/Effect.h"
#include "space/EffectTypes.h"
#include "space/GameLit.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/TradeLane.h"

/*
 * space/tradelane.cpp
 *
 * The trade lanes on the client. A lane is one way from a ring (its side:
 * which of the ring's two lane hardpoints) and holds the ships (by id) going
 * along it to the ring. Each frame it gives each ship the effects it needs by
 * the time it has left to the ring - enter, travel (the player's: the
 * particle tunnel around the camera), the splash at the ring ahead, the exit
 * at the last ring - and takes the ships that pass the ring on to the lane of
 * the next ring. The ring's active effect is faded by the distance of the
 * nearest ship that is not going yet. The server's GOTRADELANE /
 * STOPTRADELANE / ACTIVATEOBJECT and the ring's state events drive the lanes;
 * a lane whose ring is gone is let go and kept for reuse.
 *
 * The ring's equipment (CliTradeLaneEquip) turns the ring's two halves and
 * holds its tube and shield effects.
 */

namespace
{
	// The speed of a ship in a lane, for its time to the next ring.
	const float LANE_SPEED = 2500.0f;

	// A ship's time to the ring when it hardly moves.
	const float NO_TIME = 100.0f;

	// The lane hardpoints of the rings' model.
	const char* const HP_RIGHT_LANE = "HpRightLane";
	const char* const HP_LEFT_LANE = "HpLeftLane";

	// The particles of a lane's tunnel: shown in the inside views only, at the
	// camera.
	struct ParticleTunnel : public ParticleEffect
	{
		ParticleTunnel() : ParticleEffect(0)
		{
		}

		bool update_visibility(float seconds, ICamera* camera) override
		{
			shown = Space_GetFirstPersonCamera() == camera || Space_GetThirdPersonCamera() == camera ||
				Space_GetTurretCamera() == camera;
			return shown;
		}

		bool update(float seconds, ICamera* camera) override
		{
			Transform world(false);
			get_world_transform(world);
			transform = Transform(world, camera->get_position());
			return ParticleEffect::update(seconds, camera);
		}
	};

	// The tunnel's effects: its particles, sounds heard everywhere, lights.
	struct particle_tunnel_factory : public CreateEffectFactory
	{
		Effect* create_effect() override
		{
			return new ParticleTunnel;
		}

		Sound::Source* create_sound() override
		{
			return new Sound::Source(1);
		}

		GameLight* create_light() override
		{
			return new GameLight;
		}
	};

	particle_tunnel_factory particleTunnelFactory;

	// The client archetype of a ring's trade lane equipment (null: none).
	const Archetype::CliEQTradeLane* get_lane_arch(IObjRW* ring)
	{
		const CEquip* equip = CSolar::cast(static_cast<GameObject*>(ring))->equipManager.FindFirst(
			CEquip::TRADE_LANE_EQUIP_TYPE);
		if (equip == nullptr || equip->EquipArch() == nullptr)
		{
			return nullptr;
		}
		return static_cast<const Archetype::CliEQTradeLane*>(equip->EquipArch()->cliObj);
	}

	// The client archetype of the trade lane equipment.
	Archetype::CliEQTradeLane* get_lane_arch(const CEquip* equip)
	{
		return static_cast<Archetype::CliEQTradeLane*>(equip->EquipArch()->cliObj);
	}

	// The ring's lane hardpoint of the side in the ring's frame. The points are
	// found once, at the first ring asked: the rings share their model.
	Vector get_lane_point(IObjRW* ring, bool side)
	{
		static Vector right;
		static Vector left;
		static bool found = false;

		if (!found)
		{
			found = true;
			INSTANCE_INDEX part;
			HardpointInfo info;
			FindHardpoint_PS(ring->get_index(), HP_RIGHT_LANE, part, info);
			right = info.point;
			FindHardpoint_PS(ring->get_index(), HP_LEFT_LANE, part, info);
			left = info.point;
		}
		return side ? right : left;
	}

	// The ring's lane hardpoint of the side in the world.
	Vector lane_position(IObjRW* ring, bool side)
	{
		return ring->get_transform() * get_lane_point(ring, side);
	}

	// The player's camera effect (splash, exit, disrupt) just ahead of the
	// camera, by the ship's radius.
	void player_camera_effect(Ship* ship, const ID_String& name)
	{
		float radius;
		Vector center;
		ship->get_physical_radius(radius, center);
		cameraEffectFactory.create(name, Transform(Vector(0.0f, 0.0f, -radius)), Vector(0.0f, 0.0f, 0.0f), nullptr);
	}

	// Never set: the travel effect is made when the ship goes, not at the enter
	// time already.
	const bool travelOnEnter = false;
}

// ---- The lanes -------------------------------------------------------------

// A trade lane: one way from a ring, the ships going along it to the ring,
// and the ring's active effect, which fades in as the nearest ship that is
// not going yet comes within the lane's activation range.
struct TradeLane
{
	TradeLane() : next(nullptr), prev(nullptr), side(false), active(true)
	{
	}

	~TradeLane()
	{
		clear();
	}

	// Its ships let go, its active effect stopped.
	void clear();

	// The ship's lane state let go: (the player's) the tunnel stopped, its
	// effect out of its effects.
	void release(Ship* ship);

	// Each frame: false with the ring gone or nothing left to show (the lane
	// is let go).
	bool update(float dt);

	// The ring after this one (null: none, or it is destroyed).
	GameObject* next_ring();

	// The ship among its ships (out of its other lane first).
	void add(Ship* ship);

	// The ship's effects, each once.
	void enter(Ship* ship);
	void travel(Ship* ship);
	void splash(Ship* ship);
	void exit(Ship* ship, bool arrive);

	// The ship leaves the lane before its end: the disrupt effect if the ring
	// is off, else the exit effect.
	void disrupt(Ship* ship);

	// Made or reused for the ring's side.
	void init(GameObject* object, bool laneSide);

	// The active effect allowed or not (off: stopped).
	void set_active(bool on)
	{
		active = on;
		if (!on && effect.alive())
		{
			effect.stop();
		}
	}

	// The ships' effects by the time they need to the ring; the ships that
	// pass it taken on to the lane of the next ring; ships gone or in another
	// lane dropped. The nearest ship not going (null: none).
	Ship* nearest_ship();

	TradeLane* next;					// in the lanes in use, or the free ones
	TradeLane* prev;
	std::list<unsigned int> ships;		// the ids of its ships
	Watcher<IObjRW> ring;
	bool side;
	bool active;						// the active effect may be made (the ring is on)
	DistanceFade fade;					// the active effect's level
	EffectInstance effect;				// the ring's active effect (tl_ring_active)
};

namespace
{
	// The lanes in use and the free ones, linked through TradeLane::next / prev.
	struct LaneList
	{
		// The one after the lane (null: the first).
		TradeLane* following(TradeLane* lane) const
		{
			return lane == nullptr ? head : lane->next;
		}

		void remove(TradeLane* lane)
		{
			if (lane->prev == nullptr)
			{
				head = lane->next;
			}
			else
			{
				lane->prev->next = lane->next;
			}
			if (lane->next == nullptr)
			{
				tail = lane->prev;
			}
			else
			{
				lane->next->prev = lane->prev;
			}
			count--;
		}

		// In front of 'before' (null: at the end).
		void insert(TradeLane* lane, TradeLane* before)
		{
			TradeLane* after;
			if (before == nullptr)
			{
				after = tail;
				tail = lane;
			}
			else
			{
				after = before->prev;
				before->prev = lane;
			}
			if (after == nullptr)
			{
				head = lane;
			}
			else
			{
				after->next = lane;
			}
			lane->next = before;
			lane->prev = after;
			count++;
		}

		TradeLane* head = nullptr;
		TradeLane* tail = nullptr;
		int count = 0;
	};

	LaneList lanes;
	LaneList freeLanes;

	// The lane of the ring's side (a lane ring's only; create: made when there
	// is none, a free one reused).
	TradeLane* find_lane(GameObject* ring, bool side, bool create)
	{
		TradeLane* lane = nullptr;
		if (!CSolar::cast(ring)->is_lane_ring())
		{
			return nullptr;
		}

		while ((lane = lanes.following(lane)) != nullptr)
		{
			if (lane->ring.get() == ring && lane->side == side)
			{
				break;
			}
		}

		if (lane == nullptr && create)
		{
			if (freeLanes.count == 0)
			{
				lane = new TradeLane;
			}
			else
			{
				lane = freeLanes.head;
				freeLanes.remove(lane);
			}
			lane->init(ring, side);
			lanes.insert(lane, lanes.head);
		}
		return lane;
	}

	// The ship out of its lane: its exit (or disrupt) effect if it was going
	// (none when the lane's ring is gone), its lane state let go. The lane
	// (null: none, or the ship was not among its ships).
	TradeLane* remove_from_lane(GameObject* object)
	{
		Ship* ship = static_cast<Ship*>(object);
		TradeLane* lane = ship->laneState.lane;
		if (lane == nullptr)
		{
			return nullptr;
		}

		const unsigned int id = ship->get_id();
		for (auto it = lane->ships.begin(); it != lane->ships.end(); ++it)
		{
			if (*it == id)
			{
				if (ship->laneState.flags.traveling && lane->ring.get() != nullptr)
				{
					lane->disrupt(ship);
				}
				lane->release(ship);
				lane->ships.erase(it);
				return lane;
			}
		}
		GENERAL_ERROR("bad things (tm)");
		return nullptr;
	}

	// Each lane's frame; a lane whose ring is gone is let go (kept for reuse).
	void update_lanes(float dt)
	{
		TradeLane* lane = lanes.head;
		while (lane != nullptr)
		{
			TradeLane* next = lane->next;
			if (!lane->update(dt))
			{
				lanes.remove(lane);
				freeLanes.insert(lane, nullptr);
				lane->clear();
			}
			lane = next;
		}
	}

	// The ring's trade lane equipment's client object (null: none).
	CliTradeLaneEquip* find_lane_equip(Solar* ring)
	{
		for (ClientEquip* equip : ring->equipment)
		{
			if (CETradeLaneEquip::cast(equip->equip))
			{
				return static_cast<CliTradeLaneEquip*>(equip);
			}
		}
		return nullptr;
	}

	// The lane of the ring's side switched on / off (if it has one).
	void set_lane_active(Solar* ring, bool side, bool active)
	{
		TradeLane* lane = find_lane(ring, side, false);
		if (lane != nullptr)
		{
			lane->set_active(active);
		}
	}
}

void TradeLane::clear()
{
	while (!ships.empty())
	{
		Ship* ship = static_cast<Ship*>(ObjDB_FindByID(ships.front(), OBJDB_SHIP));
		if (ship != nullptr)
		{
			release(ship);
		}
		ships.pop_front();
	}
	effect.stop();
}

void TradeLane::release(Ship* ship)
{
	if (ship == Space_GetPlayer())
	{
		ship->laneState.tunnel.stop();
		ship->laneState.flags.tunnelKept = false;
	}
	if (ship->laneState.effect.alive())
	{
		ship->effects.remove(ship->laneState.effect);
	}
	ship->laneState.flags = {};
	ship->laneState.lane = nullptr;
}

bool TradeLane::update(float dt)
{
	if (ring.get() == nullptr)
	{
		return false;
	}

	Ship* nearest = nearest_ship();

	Vector point = lane_position(ring.get(), side);
	const Vector* position = nullptr;
	if (nearest != nullptr)
	{
		position = &nearest->get_position();
		if (!effect.alive() && active)
		{
			const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
			basicEffectFactory.create(arch->tlRingActive, ring.get(), ring.get()->get_index(),
				Transform(get_lane_point(ring.get(), side)), &effect);
		}
	}

	// As shipped: the fade's rate is 0 (init), so its level never leaves 0.
	float level = fade.update(dt, &point, position);
	if (ships.empty() && level <= 0.001f)
	{
		return false;
	}
	effect.set_strength(level);
	return true;
}

GameObject* TradeLane::next_ring()
{
	unsigned int id;
	if (ring.get()->traverse_rings(id, side) != 0)
	{
		return nullptr;
	}

	float health = 1.0f;
	ring.get()->get_status(health);
	if (health == 0.0f)
	{
		return nullptr;
	}
	return ObjDB_FindByID(id, OBJDB_SOLAR);
}

void TradeLane::add(Ship* ship)
{
	ShipLaneState& state = ship->laneState;
	if (state.lane != nullptr)
	{
		if (state.lane == this)
		{
			if (state.flags.traveling)
			{
				travel(ship);
			}
			return;
		}
		remove_from_lane(ship);
	}
	state.lane = this;
	state.flags.splashed = false;
	state.flags.exited = false;
	if (state.flags.traveling)
	{
		travel(ship);
	}
	ships.push_back(ship->get_id());
}

void TradeLane::enter(Ship* ship)
{
	ShipLaneState& state = ship->laneState;
	if (state.flags.entered)
	{
		return;
	}
	state.flags.splashed = true;
	state.flags.entered = true;

	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	if (ship == Space_GetPlayer() && !arch->tlPlayerEnter.IsEmpty())
	{
		basicEffectFactory.create(arch->tlPlayerEnter, ship, ship->get_index(), Transform(), nullptr);
	}
	else
	{
		basicEffectFactory.create(arch->tlShipEnter, ship, ship->get_index(), Transform(), nullptr);
	}
}

void TradeLane::travel(Ship* ship)
{
	ShipLaneState& state = ship->laneState;
	if (state.flags.travelStarted)
	{
		return;
	}
	state.flags.travelStarted = true;

	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	if (ship == Space_GetPlayer())
	{
		// The tunnel along the ring's axis (reversed on the lane's side 0).
		Matrix orientation = ring.get()->get_orientation();
		if (!state.flags.laneSide)
		{
			orientation.set_k(-orientation.get_k());
		}
		particleTunnelFactory.create(arch->tlPlayerTravel, ship, -1, Transform(orientation, ship->get_position()),
			&state.tunnel);
	}
	else
	{
		basicEffectFactory.create(arch->tlShipTravel, ship, ship->get_index(), Transform(), &state.effect);
	}
}

void TradeLane::splash(Ship* ship)
{
	if (ship->laneState.flags.splashed)
	{
		return;
	}
	ship->laneState.flags.splashed = true;

	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	if (ship == Space_GetPlayer() && !arch->tlPlayerSplash.IsEmpty())
	{
		player_camera_effect(ship, arch->tlPlayerSplash);
	}
	else
	{
		Transform transform(lane_position(ring.get(), ship->laneState.flags.laneSide));
		basicEffectFactory.create(arch->tlShipSplash, transform, Vector(0.0f, 0.0f, 0.0f), nullptr);
	}
}

void TradeLane::exit(Ship* ship, bool arrive)
{
	if (ship->laneState.flags.exited)
	{
		return;
	}
	ship->laneState.flags.splashed = true;
	ship->laneState.flags.exited = true;

	const bool player = ship == Space_GetPlayer();
	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	if (player)
	{
		// Arriving, the player sees the place's name.
		if (arrive)
		{
			CSolar* solar = CSolar::cast(static_cast<GameObject*>(ring.get()));
			if (solar != nullptr)
			{
				unsigned int name = solar->get_tradelane_space_name();
				if (name)
				{
					ArrivalText_ShowLocation(name);
				}
			}
		}
		ship->laneState.tunnel.stop();
		ship->laneState.flags.tunnelKept = false;
	}
	if (ship->laneState.effect.alive())
	{
		ship->effects.remove(ship->laneState.effect);
	}

	if (player && !arch->tlPlayerExit.IsEmpty())
	{
		player_camera_effect(ship, arch->tlPlayerExit);
	}
	else
	{
		basicEffectFactory.create(arch->tlShipExit, ship, ship->get_index(), Transform(), nullptr);
	}
}

void TradeLane::disrupt(Ship* ship)
{
	if (ship->laneState.flags.exited)
	{
		return;
	}

	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	if (ship == Space_GetPlayer())
	{
		ship->laneState.flags.tunnelKept = false;
		ship->laneState.tunnel.stop();
	}
	if (ship->laneState.effect.alive())
	{
		ship->effects.remove(ship->laneState.effect);
	}

	Solar* solar = static_cast<Solar*>(static_cast<GameObject*>(ship->laneState.lane->ring.get()));
	if (!solar->ringActive)
	{
		if (ship == Space_GetPlayer() && !arch->tlPlayerDisrupt.IsEmpty())
		{
			player_camera_effect(ship, arch->tlPlayerDisrupt);
		}
		else
		{
			basicEffectFactory.create(arch->tlShipDisrupt, ship, ship->get_index(), Transform(), nullptr);
		}
	}
	else
	{
		exit(ship, false);
	}
	ship->laneState.flags.splashed = true;
	ship->laneState.flags.exited = true;
}

void TradeLane::init(GameObject* object, bool laneSide)
{
	active = true;
	ring = object;
	side = laneSide;

	const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
	fade.level = 0.0f;
	fade.set(0.0f, arch->activationEnd, arch->activationStart);
}

Ship* TradeLane::nearest_ship()
{
	Ship* nearest = nullptr;
	float nearestDistance = 1.0e7f;
	auto it = ships.begin();
	while (it != ships.end())
	{
		auto current = it++;
		Ship* ship = static_cast<Ship*>(ObjDB_FindByID(*current, OBJDB_SHIP));
		if (ship == nullptr || ship->laneState.lane != this)
		{
			ships.erase(current);
			continue;
		}

		const Archetype::CliEQTradeLane* arch = get_lane_arch(ring.get());
		float distance = (ship->get_position() - ring.get()->get_position()).fast_magnitude();
		float speed = ship->laneState.flags.traveling ? LANE_SPEED : ship->get_velocity().fast_magnitude();
		float time = NO_TIME;
		if (speed > 1.0f)
		{
			time = distance / speed;
		}

		if (time < arch->secsBeforeEnter)
		{
			enter(ship);
			if (travelOnEnter)
			{
				travel(ship);
			}
		}

		if (!ship->laneState.flags.traveling)
		{
			if (distance < nearestDistance)
			{
				nearestDistance = distance;
				nearest = ship;
			}
			continue;
		}

		GameObject* nextRing = next_ring();
		if (nextRing != nullptr)
		{
			if (time < arch->secsBeforeSplash)
			{
				splash(ship);
			}
		}
		else if (time < arch->secsBeforeExit)
		{
			exit(ship, true);
		}

		// Past the ring: on to the next ring's lane, or out at the last.
		bool ringSide = true;
		ring.get()->get_ring_side(ship->get_transform(), &ringSide);
		if (ship->laneState.flags.ringSide != ringSide)
		{
			ships.erase(current);
			ship->laneState.lane = nullptr;
			if (nextRing != nullptr)
			{
				TradeLane* lane = find_lane(nextRing, side, true);
				if (ship->laneState.flags.travelStarted && ship == Space_GetPlayer())
				{
					ship->laneState.flags.tunnelKept = true;
				}
				lane->add(ship);
			}
			else
			{
				ship->laneState.flags = {};
			}
		}
	}
	return nearest;
}

// ---- The lanes' functions ---------------------------------------------------

void Tradelane_Update(float dt, ICamera* camera)
{
	// The player's ship out of its lane when its CShip no longer uses one.
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		CShip* cship = CShip::cast(player);
		if (cship != nullptr && !cship->is_using_tradelane())
		{
			Ship* ship = static_cast<Ship*>(player);
			if (ship->laneState.flags.traveling)
			{
				remove_from_lane(ship);
				ship->laneState.effect.stop();
				ship->laneState.tunnel.stop();
			}
		}
	}

	update_lanes(dt);
}

void Tradelane_ReleaseAll()
{
	// Every lane deleted, in use (its ships let go) or free.
	while (TradeLane* lane = lanes.head)
	{
		lanes.remove(lane);
		delete lane;
	}
	while (TradeLane* lane = freeLanes.head)
	{
		freeLanes.remove(lane);
		delete lane;
	}
}

bool Tradelane_StartTravel(GameObject* ring1, GameObject* ring2, GameObject* object, bool entered)
{
	// The direction from ring1 in which ring2 is the next ring.
	bool forward = true;
	unsigned int next;
	bool found = ring1->traverse_rings(next, forward) >= 0 && next == ring2->get_id();
	if (!found)
	{
		forward = false;
		found = ring1->traverse_rings(next, forward) >= 0 && next == ring2->get_id();
		if (!found)
		{
			GENERAL_ERROR("server passed non-contigious ring information.... start tradlane command ignored");
			return false;
		}
	}

	GameObject* ring = entered ? ring2 : ring1;
	TradeLane* lane = find_lane(ring, forward, true);
	Ship* ship = static_cast<Ship*>(object);
	if (ship->laneState.lane != nullptr && ship->laneState.lane != lane)
	{
		remove_from_lane(ship);
	}

	bool side;
	ring2->get_ring_side(ship->get_transform(), &side);
	ship->laneState.flags.ringSide = side;
	ship->laneState.flags.traveling = true;
	ship->laneState.flags.laneSide = lane->side;
	if (entered)
	{
		ship->laneState.flags.entered = true;
	}
	lane->add(ship);
	return true;
}

void Tradelane_StopTravel(GameObject* ship)
{
	remove_from_lane(ship);
}

void Tradelane_ActivateRing(Solar* ring, unsigned int shipID, unsigned char activate)
{
	Ship* ship = static_cast<Ship*>(ObjDB_FindByID(shipID, OBJDB_SHIP));
	if (ship == nullptr)
	{
		return;
	}

	if (!activate)
	{
		TradeLane* lane = remove_from_lane(ship);
		if (lane != nullptr)
		{
			lane->update(0.0f);
		}
		return;
	}

	if (ship->laneState.lane != nullptr)
	{
		GENERAL_WARNING("tradelane activate: server activating a tradelane twice for the same ship. ignoring. ");
		TradeLane* lane = remove_from_lane(ship);
		if (lane != nullptr)
		{
			lane->update(0.0f);
		}
	}

	bool side;
	if (ring->get_lane_direction(ship->get_transform(), &side))
	{
		GENERAL_WARNING(" couldnt find lane direction for activation effect. ignoring. ");
		return;
	}

	TradeLane* lane = find_lane(ring, side, true);
	if (lane != nullptr)
	{
		lane->add(ship);
	}
}

bool Tradelane_SetRingState(Solar* ring, unsigned char state)
{
	// (A ring has the equipment: not tested.)
	CliTradeLaneEquip* equip = find_lane_equip(ring);
	if (!state)
	{
		equip->disabled++;
	}
	else
	{
		equip->disabled--;
	}
	if (equip->disabled)
	{
		equip->owner->effects.clear(EFT_LANE_TUBE);
	}
	else
	{
		equip->create_effects();
	}

	bool active = equip->disabled == 0;
	set_lane_active(ring, true, active);
	set_lane_active(ring, false, active);
	return active;
}

// ---- CliTradeLaneEquip -------------------------------------------------------

CliTradeLaneEquip::CliTradeLaneEquip(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), angle(0.0f),
	speed(0.0f), disabled(0)
{
	left.instance = -1;
	right.instance = -1;
	speed = get_lane_arch(this->equip)->spinMax;
	find_rings();
	create_effects();
	get_lane_arch(this->equip)->load_effects();
}

CliTradeLaneEquip::~CliTradeLaneEquip()
{
	get_lane_arch(equip)->unload_effects();
}

void CliTradeLaneEquip::find_rings()
{
	const INSTANCE_INDEX root = equip->GetOwner()->get_index();
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(root, 0, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(root, 0, child))
	{
		const char* name = DALib::Engine->get_instance_part_name(child).name;
		if (name == nullptr)
		{
			name = "";
		}

		RingAnimation* ring;
		RingAnimation* other;
		if (strcmp(name, "TLR_Right") == 0)
		{
			ring = &right;
			other = &left;
		}
		else if (strcmp(name, "TLR_Left") == 0)
		{
			ring = &left;
			other = &right;
		}
		else
		{
			continue;
		}

		ring->instance = child;
		ring->equip = this;
		if (other->instance != -1)
		{
			break;
		}
	}
}

void CliTradeLaneEquip::RingAnimation::Update(float dt)
{
	float angle = equip->angle * MUL_DEG_TO_RAD;
	DALib::Engine->set_joint_state(GetInstance(), IE_JST_BASIC, &angle);
}

void CliTradeLaneEquip::create_effects()
{
	GameObject* object = owner;
	const INSTANCE_INDEX index = object->get_index();
	const Archetype::CliEQTradeLane* arch = get_lane_arch(equip);

	INSTANCE_INDEX part;
	HardpointInfo info;
	EffectArch* effect = EffectArch_Find(arch->tlRingTube.id);
	if (effect != nullptr)
	{
		if (FindHardpoint_PS(index, HP_RIGHT_LANE, part, info))
		{
			Transform transform(info.orientation, info.point);
			basicEffectFactory.create(effect, object, index, &transform, nullptr);
		}
		if (FindHardpoint_PS(index, HP_LEFT_LANE, part, info))
		{
			Transform transform(info.orientation, info.point);
			basicEffectFactory.create(effect, object, index, &transform, nullptr);
		}
	}

	effect = EffectArch_Find(arch->tlRingShield.id);
	if (effect != nullptr && FindHardpoint_PS(index, "HpShield01", part, info))
	{
		Transform transform(info.orientation, info.point);
		basicEffectFactory.create(effect, object, index, &transform, nullptr);
	}
}

bool CliTradeLaneEquip::update(float dt)
{
	if (!GetConfigOption(CONFIG_TRADE_LANES))
	{
		return true;
	}

	// Spun up to spin_max while the ring is on, down to rest while it is off.
	const Archetype::CliEQTradeLane* arch = get_lane_arch(equip);
	if (!disabled)
	{
		speed += dt * arch->spinAccel;
		if (speed > arch->spinMax)
		{
			speed = arch->spinMax;
		}
	}
	else
	{
		speed -= dt * arch->spinAccel;
		if (speed < 0.0f)
		{
			speed = 0.0f;
		}
	}

	angle += dt * speed;
	while (angle > 360.0f)
	{
		angle -= 360.0f;
	}

	if (left.instance != -1)
	{
		AnimDB::Add(&left);
	}
	if (right.instance != -1)
	{
		AnimDB::Add(&right);
	}
	return true;
}
