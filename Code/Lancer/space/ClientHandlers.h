#pragma once

#ifndef LANCER_SPACE_CLIENTHANDLERS_H
#define LANCER_SPACE_CLIENTHANDLERS_H

#include <list>
#include <map>
#include <vector>

#include <Common/Common.h>
#include <Common/ID_String.h>
#include <Common/INotify.h>
#include <x86math/3dMath.h>

#include "cmn/ObjectHandle.h"
#include "space/CliFuse.h"
#include "space/Effect.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"

/*
 * space/ClientHandlers.h
 *
 * The client's objects of space that carry equipment, as the handlers of
 * the server's packets (space/IClientS.cpp and the others) use them:
 * EquippedObj (space/EquippedObj.cpp) and Ship (space/ship.cpp).
 *
 * An EquippedObj keeps the client objects of its equipment (made through
 * create_client_equip: CliThruster, CliShield ...), the fuses lit on it and
 * its guns' targets as the server set them. Its IObjAffect requests (fire,
 * tractor, gun target, activate, use) are carried out here and sent to the
 * server for the player's ship; for another client's ship only the server's
 * reports are carried out. The equipment's client objects pass their events
 * on through INotify (CliShield: SET_SHIELD_INTERNAL).
 *
 * A Ship adds its pilot, its voice lines, the jump through a gate, the trade
 * lanes, docking and launching, and the player's ship's requests to the
 * server (as Server.dll's Ship).
 */

class CliThrusterSound;
struct CObject;
struct CShip;
struct ClientEquip;
struct JumpEffect;
struct ShipKeyCommand;
struct TradeLane;
struct WString;

namespace Archetype
{
	struct ISound;
	struct Ship;
}

namespace Sound
{
	struct Source;
}

// ---- EquippedObj -----------------------------------------------------------

struct EquippedObj : public Simple, public INotify
{
	// A gun's target as the server set it (the ship's own: the slot
	// SUBOBJ_ID_NONE).
	struct GunTarget
	{
		unsigned int target = 0;		// 0: none
		unsigned short subObj = SUBOBJ_ID_NONE;
	};

	EquippedObj(unsigned int kind);
	virtual ~EquippedObj();

	// IObjInspect
	bool is_dying() const override;
	int scan_cargo(IObjRW* scanner, EquipDescVector& cargo) const override;

	// IObjAffect
	int fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client) override;
	int tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client) override;
	int tractor_single(const unsigned short& tractor, IObjRW* object, int client) override;
	int set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client) override;
	int toggle_item(const unsigned short& id, bool on, int client) override;
	int use_item(unsigned short id, unsigned int count, int client) override;

	// GameObject
	void on_created() override;
	void update(float dt) override;
	ObjectLod get_lod(ICamera* camera, const ObjectLod* forced) override;
	void pre_draw() override;
	ObjectLod draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance) override;
	void apply_damage(const DamageList* damage) override;
	void hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj) override;
	void hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition) override;
	void set_remote_gun_target(unsigned short gun, unsigned int target, unsigned short sub_target) override;
	void explode(const Vector* position) override;

	// A fuse lit on the sub-object (BURNFUSE; the inflictor, the fuse's time
	// to start at, its lifetime) / put out; whether one burns.
	virtual bool light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t,
		float lifetime);
	virtual bool unlight_fuse(const ID_String& fuse, unsigned short sub_obj, float fuse_t);
	virtual bool is_fuse_burning() const;

	// A command of the keys (0x18 fire, 0x19 activate); true: carried out.
	virtual bool key_command(const ShipKeyCommand& command);

	// INotify
	void notify(INotify::Event event, void* data) override;

	// The client object of the sub-object's equipment (null: none).
	ClientEquip* get_client_equip(unsigned short sub_obj);

	// Every client object of its equipment let go.
	void release_equipment();

	// The client object of its equipment of the sub-object id.
	void create_client_equip(unsigned int id);

	// A part broken off: its debris of the type, and its explosion.
	void make_debris(CObject* part, const ID_String& debris_type, const ID_String* explosion);

	// (Multiplayer) the gun's target as the server set it, applied.
	void apply_remote_gun_target(unsigned short gun);

	bool unknownB0 : 1;					// cleared by the constructor
	std::list<ClientEquip*> equipment;	// the client objects of its equipment
	std::list<ClientFuse> fuses;		// the fuses lit on it
	std::map<unsigned short, GunTarget> targets;	// its guns' targets
	bool cloaked;						// its look changed for the cloak (draw)
};

// ---- Ship ------------------------------------------------------------------

// The ship in a trade lane (space/tradelane.cpp): the lane, its effects there
// and where it is in the lane.
struct ShipLaneState
{
	struct Flags
	{
		bool laneSide : 1;				// the lane's side (TradeLane::side)
		bool ringSide : 1;				// the side of its ring it is on (IObjInspect::get_ring_side)
		bool unknown2 : 1;
		bool unknown3 : 1;
		bool unknown4 : 1;
		bool travelStarted : 1;			// its travel effect (the player's: the tunnel) made
		bool tunnelKept : 1;			// (the player's) the tunnel taken on to the next lane
		bool traveling : 1;				// going along the lane (GOTRADELANE)
		bool splashed : 1;				// the splash at the ring ahead made (or not wanted: entered)
		bool entered : 1;				// the enter effect made
		bool exited : 1;				// the exit (or disrupt) effect made
	};

	ShipLaneState() : lane(nullptr), flags{}
	{
	}

	TradeLane* lane;					// the lane it is among the ships of (null: none)
	EffectInstance effect;				// its enter / travel effect (also in GameObject::effects)
	EffectInstance tunnel;				// (the player's) the tunnel's particles around the camera
	Flags flags;						// cleared whole: flags = {}
};

struct Ship : public EquippedObj
{
	// The object as a ship (no test for null).
	static Ship* cast(GameObject* object)
	{
		return object->kind == OBJDB_SHIP ? static_cast<Ship*>(object) : nullptr;
	}

	Ship();
	virtual ~Ship();

	// Its Common.dll object as a CShip, and its archetype.
	CShip* get_cship();
	const Archetype::Ship* get_shiparch();

	// The player's gun did not fire (cruise, trade lane, cloak): the
	// FIRE_FAILED sound, not more often than FIRE_FAILED_DELAY.
	virtual void fire_failed();

	// GameObject
	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void on_created() override;
	void update(float dt) override;
	void set_lights(ICamera* camera) override;
	ObjectLod draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance) override;
	void apply_damage(const DamageList* damage) override;
	void hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj) override;
	void hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition) override;
	void explode(const Vector* position) override;
	void update_zone(float dt) override;

	// EquippedObj
	bool light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t,
		float lifetime) override;
	bool key_command(const ShipKeyCommand& command) override;

	// INotify
	void notify(INotify::Event event, void* data) override;

	// IObjAffect: on its CShip; the player's ship's requests also go to the
	// server.
	int set_throttle(float throttle) override;
	int set_axis_throttle(const Vector& throttle) override;
	int set_nudge_vec(const Vector& nudge) override;
	int set_strafe_dir(StrafeDir direction) override;
	FORMATION_RTYPE set_formation_leader(IObjRW* leader) override;
	FORMATION_RTYPE set_formation_offset(const Vector& offset) override;
	FORMATION_RTYPE add_formation_follower(IObjRW* follower) override;
	FORMATION_RTYPE remove_formation_follower(IObjRW* follower) override;
	int jettison_cargo(unsigned short id, unsigned int count, unsigned int client) override;
	int set_target(IObjRW* target, unsigned short sub_obj, int client) override;
	int toggle_cruise(bool on, bool disrupted, int client) override;
	int toggle_thrusters(bool on, int client) override;
	int request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
		RequestCB* callback) override;
	int request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown) override;
	int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position) override;
	int stop_tradelane() override;
	int request_dock_cancel(unsigned int target, unsigned int unknown) override;
	int instant_dock(unsigned int target) override;
	int send_message(unsigned int message) override;

	// (REQUEST_RETURNED) the server's answer to the running request: the
	// caller's callback hears it; the player's docking answers are spoken.
	void request_returned(unsigned int type, int response, int param);

	// The jump's state: 0 done, 1 towards the gate, 2 into the tunnel, 3 in
	// the tunnel (the system switch), 4 arriving, 5 arrived.
	void set_jump_state(int state);

	// The pilot at HpPilot.
	void load_pilot(const ID_String& pilot);

	// (Key command 0xBB) every gun fired straight ahead.
	void fire_all_forward();

	// The ship's target and every gun's.
	void target_object(IObjRW* target, unsigned short sub_target);

	// The tractor at the loot (or off); false: no tractor.
	bool tractor_object(IObjRW* object);

	// Every object tractored; false: no tractor.
	bool tractor_all(const std::vector<IObjRW*>& objects);

	// A key command looked at first: a mine or countermeasure command cycles
	// through the launchers.
	void prepare_key_command(ShipKeyCommand* command);

	// (SYSTEM_SWITCH_OUT through a jump gate or hole) the gate's jump effect
	// made, the jump begun; (through another solar) the destination system to
	// space.
	void jump_out(GameObject* gate);
	void leave_through(GameObject* gate);

	// (SYSTEM_SWITCH_IN) arriving through a gate / out of the airlock at the
	// point.
	void arrive_through_gate(const Vector& position, const Matrix& orientation);
	void arrive_from_airlock(const Vector& position, const Matrix& orientation);

	// (LAND) landing on the solar or docking at the base.
	void land(GameObject* target, const unsigned int& base);

	// (LAUNCH) the player's ship launched from the base or solar at the dock.
	void launch(GameObject* from, unsigned int dock);

	// (Cargo jettisoned) its sound at the ship's bay.
	void play_jettison_sound();

	// The nearest enemy its scanner sees (null: none; the client is not used).
	IObjRW* find_nearest_enemy(unsigned int client);

	float jettisonTimer;				// the bay's open time and the clearance time
	int openBays;
	RequestCB* requestCallback;			// request_event's; request_returned hands it the answer
	CliThrusterSound* thrusterSound;	// its thrusters' sound (made by update once it has a thruster)
	EffectInstance burnEffect;			// the atmosphere burn in a planet's atmosphere or a sun's corona
	Archetype::Root* pilotArch;			// the pilot's archetype
	ObjectHandle pilot;					// its instance (drawn with the ship)
	Transform pilotTransform;			// HpPilot from HpConnect
	Archetype::ISound* fireFailedSound;	// FIRE_FAILED_SOUND (loaded at the first)
	Sound::Source* fireFailedSource;
	float fireFailedTimer;				// FIRE_FAILED_DELAY between two
	bool hullWarned;					// the player was warned of the hull breach
	int jumpState;						// set_jump_state's (2 and 3: in the jump tunnel)
	bool arrivalSet;					// arrive_through_gate gave the arrival point: the tunnel may end (cleared at jump state 4)
	ShipLaneState laneState;			// space/tradelane.cpp
	JumpEffect* jumpEffect;
	bool hullHit : 1;					// a hit on the hull: the view shakes (HUDCamera)
	bool shieldHit : 1;					// on the shield
	bool tradeRequested : 1;			// its player asks the player to trade (PlayerRequestTrade)
	bool landing : 1;					// landing (LAND): no atmosphere burn any more
};

// The transform of an object's dock camera (its HPDockCam<dock> hardpoint);
// false without one.
bool Ship_GetDockCamera(GameObject* object, unsigned int dock, Transform& camera);

// The string resource of an object's name: a ship's archetype's ids_name,
// any other object's own (0: no object).
unsigned int Ship_GetObjectName(CSimple* simple);

// The name of a ship's pilot (empty for an object that is no ship or a ship
// without one); its length.
unsigned int Ship_GetPilotName(CSimple* simple, WString& name);

#endif // LANCER_SPACE_CLIENTHANDLERS_H
