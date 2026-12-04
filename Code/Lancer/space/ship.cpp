#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>

#include <Common/ActionDB.h>
#include <Common/Archetype.h>
#include <Common/BaseWatcher.h>
#include <Common/CArchGroup.h>
#include <Common/CEEngine.h>
#include <Common/CELauncher.h>
#include <Common/CEScanner.h>
#include <Common/CECargo.h>
#include <Common/CEquip.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/DamageList.h>
#include <Common/HardpointSummary.h>
#include <Common/IAction.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjDB.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/ScanList.h>
#include <Common/StateGraph.h>
#include <Common/SubObjectID.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IHardpoint.h>
#include <FLMaterials/IFLAppearance.h>
#include <RendComp/IRenderer.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "Interface/KeyMap.h"
#include "Interface/Win3D.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/EngineLight.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "network/ServerConnect.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/CliThruster.h"
#include "space/CreateEffect.h"
#include "space/FLAppearance.h"
#include "space/GameLit.h"
#include "space/GameObject.h"
#include "space/GateTunnel.h"
#include "space/HUD_DamageIndicator.h"
#include "space/JumpEffect.h"
#include "space/ObjDB.h"
#include "space/ShipKeyCommand.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/StarEffects.h"
#include "space/StarSys.h"
#include "space/TradeLane.h"

/*
 * space/ship.cpp
 *
 * The client's ships: the jump through a gate (the jump effect's states,
 * the fades to white around the tunnel), landing and launching, the
 * atmosphere burn, the pilot drawn in its seat, the player's voice lines of
 * the ship's events, and the IObjAffect requests - carried out on the
 * ship's CShip; the player's ship's requests also go to the server (as
 * Server.dll's Ship does).
 */

namespace
{
	// The voice lines of the ship's events (the neural net's voice).
	const unsigned int CARGO_EXPIRED = CreateID("cargo_expired");
	const unsigned int WEAPON_EXPIRED = CreateID("weapon_expired");
	const unsigned int HULL_BREACH_IMMINENT = CreateID("hull_breach_imminent");
	const unsigned int ENGINE_CRITICAL = CreateID("engine_critical");
	const unsigned int DANGER = CreateID("danger");
	const unsigned int ENTERING_SUN_CORONA = CreateID("entering_sun_corona");
	const unsigned int ENTERING_ATMOSPHERE = CreateID("entering_atmosphere");
	const unsigned int TRADE_LANE_DISRUPTED = CreateID("nnvoice_trade_lane_disrupted");
	const unsigned int DOCK_GRANTED = CreateID("dock_granted");
	const unsigned int DOCK_DENIED_HOSTILE = CreateID("dock_denied_hostile");
	const unsigned int DOCK_DENIED_LOCKED = CreateID("dock_denied_locked");
	const unsigned int CANNOT_DOCK = CreateID("cannot_dock");
	const unsigned int WAITING_TO_DOCK = CreateID("waiting_to_dock");
	const unsigned int DOCK_TOO_FAR = CreateID("nnv_dock_too_far");
	const unsigned int FORMATION_LOST = CreateID("nnv_formation_lost");

	// The landing's time: after it the ship docks or vanishes.
	const float LAND_TIME = 3.0f;

	// The player's ship's hull breach warning, below this relative health.
	const float HULL_BREACH_HEALTH = 0.2f;

	// The jump's fades: to white before the tunnel's end, back from white
	// into the next state.
	const float JUMP_FADE_OUT_TIME = 1.5f;
	const float JUMP_FADE_IN_TIME = 1.5f;

	// The fade to white is due (once per jump).
	bool jumpFadeOutReady = true;

	// The collision groups of the engine kinds (CArchGroup's type).
	const unsigned int ENGINE_GROUP_TYPES = 0x3F00;

	// What a ship's behaviour manager hears of a ship of its formation dying
	// (IBehaviorManager::Message; data: the ship's id).
	const int BEHAVIOR_EVENT_DYING = 7;

	// The kinds of request_event / request_returned (as Server.dll's).
	const unsigned int REQUEST_DOCK = 0;
	const unsigned int REQUEST_LANE = 2;

	// A voice line of the player's ship.
	void Say(unsigned int line)
	{
		Messaging_Say(line, false);
	}

	// The ship's Common.dll object as a CShip.
	CShip* CShipOf(Ship* ship)
	{
		return CShip::cast(ship);
	}

	// The ship's bay (HP_bay_surface; the ship's centre without one).
	void FindBay(Ship* ship, HardpointInfo& bay)
	{
		INSTANCE_INDEX part;
		const CacheString& hardpoint = CShipOf(ship)->shiparch()->hpBaySurface;
		if (*hardpoint.value == 0 || !FindHardpoint_PS(ship->get_index(), hardpoint, part, bay))
		{
			bay.point = Vector(0.0f, 0.0f, 0.0f);
			bay.orientation.set_identity();
		}
	}

	// A sound played at the ship's bay.
	void PlayAtBay(Ship* ship, Archetype::ISound* sound)
	{
		HardpointInfo bay;
		FindBay(ship, bay);
		EffectArch arch;
		arch.snd_effect = sound;
		Transform transform(bay.orientation, bay.point);
		basicEffectFactory.create(&arch, ship, ship->get_index(), &transform, nullptr);
	}

	// The engine's look of an instance: a value (the pilot takes the ship's
	// cloak), the glare's direction, the glare.
	bool Appearance_GetValue(INSTANCE_INDEX instance, uintptr_t* value)
	{
		COMPTR<IFLAppearance> appearance;
		if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
		{
			return appearance->get_value(instance, value) >= GR_OK;
		}
		return false;
	}

	void Appearance_SetGlareDirection(const Vector& direction, const Vector& up)
	{
		COMPTR<IFLAppearance> appearance;
		if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
		{
			appearance->set_glare_direction(direction, up);
		}
	}

	void Appearance_SetGlare(U32 value)
	{
		COMPTR<IFLAppearance> appearance;
		if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
		{
			appearance->set_glare(value);
		}
	}

	// The transform of the object's dock camera of the kind (HPDockCam,
	// HPLaunchCam) for the dock; false without one.
	bool FindDockCamera(GameObject* object, const char* kind, unsigned int dock, Transform& camera)
	{
		char name[64];
		sprintf(name, "%s%c", kind, 'A' + dock);
		return object->get_hardpoint(name, &camera.translation, &camera) == 0;
	}

	// A value between two (t 0 - 1).
	float Lerp(float from, float to, float t)
	{
		return (to - from) * t + from;
	}

	// The watched object's behaviour manager told that the ship is dying,
	// when it is a player's ship.
	void TellDying(const Watcher<IObjRW>& watcher, unsigned int ship)
	{
		IObjRW* object = watcher.get();
		if (object == nullptr || !Space_IsPlayerShip(object->get_id()))
		{
			return;
		}
		IBehaviorManager* behavior = CShip::cast(const_cast<CObject*>(object->cobject()))->get_behavior_interface();
		if (behavior != nullptr)
		{
			IBehaviorManager::Message message;
			message.type = BEHAVIOR_EVENT_DYING;
			message.data = &ship;
			behavior->receive(message);
		}
	}

	// A ship's landing on a solar: its controls taken (no collisions), its
	// throttle off, moved back along the solar's launch axis for LAND_TIME -
	// at once without the solar's docking camera; then the player's ship
	// docks, another one vanishes.
	class Action_Land : public IAction, private PhySys::Controller
	{
	public:
		Action_Land(GameObject* ship, CEqObj* target);

		const char* get_id() const override
		{
			return "Land";
		}

		bool update(float dt) override;
		void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores) override;

		GameObject* ship;
		unsigned int dockTarget;		// the solar's dock target
		float elapsed = 0.0f;
		float speed = 0.0f;				// the ship's speed when it started
		bool instant = false;			// the solar has no docking camera
		Matrix orientation;				// the launch orientation, turned about
	};

	Action_Land::Action_Land(GameObject* ship, CEqObj* target) : ship(ship), dockTarget(0)
	{
		if (ship == nullptr)
		{
			return;
		}

		CShip* cship = CShip::cast(ship);
		PhySys::Controller::Register(this, cship);
		cship->enable_collisions_r(false);
		if (cship->is_control_excluded(CEqObj::EXCLUDE_ALL))
		{
			cship->set_control_exclusion(0);
		}
		cship->set_control_exclusion(CEqObj::EXCLUDE_ALL);

		dockTarget = target->dockTarget;
		Vector position;
		target->launch_pos(position, orientation, 0);
		orientation.set_i(-orientation.get_i());
		orientation.set_k(-orientation.get_k());

		speed = ship->get_velocity().magnitude();
		instant = !static_cast<const Archetype::EqObj*>(target->archetype)->dockingCamera;
		cship->set_throttle(0.0f);
	}

	bool Action_Land::update(float dt)
	{
		elapsed += dt;
		if (ship != nullptr && (instant || elapsed >= LAND_TIME))
		{
			if (ship == Space_GetPlayer())
			{
				Space_SetPendingBase(dockTarget);
			}
			else
			{
				ship->set_vanished(true);
			}
		}
		return true;
	}

	// Each step of the simulation: the ship moved back along the launch
	// axis, faster as the landing goes on (at most 100).
	void Action_Land::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores)
	{
		if (ship == nullptr || instant || elapsed >= LAND_TIME)
		{
			return;
		}

		CObject* cobj = const_cast<CObject*>(ship->cobject());
		float velocity = elapsed * 50.0f + speed;
		if (velocity > 100.0f)
		{
			velocity = 100.0f;
		}
		Vector step = -orientation.get_k() * velocity * event->delta_time;
		Vector position = ship->get_position() + step;
		cobj->beam_object(position, cobj->get_orientation(), false);
	}

	// A ship's jump out through a gate: its controls taken (no collisions,
	// full throttle, no axis throttle) and, each step for the duration,
	// moved from where it is to the gate's jump-out point (the jump effect's
	// transform), turned along unless the gate is a jump hole, faster as it
	// goes (the time's square).
	class JumpOut : public IAction, private PhySys::Controller
	{
	public:
		JumpOut(GameObject* ship, float duration, unsigned int gateType);

		const char* get_id() const override
		{
			return "JumpOut";
		}

		bool update(float dt) override;
		void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores) override;

		unsigned int gateType;			// the gate's object type (a jump hole keeps the orientation)
		float elapsed = 0.0f;
		float duration;
		GameObject* ship;
		Quaternion startOrient;
		Vector startPos;
		Quaternion endOrient;
		Vector endPos;
		bool done = false;
	};

	JumpOut::JumpOut(GameObject* ship, float duration, unsigned int gateType)
		: gateType(gateType), duration(duration), ship(ship)
	{
		if (ship == nullptr)
		{
			return;
		}
		CEqObj* eqobj = CEqObj::cast(ship);
		if (eqobj == nullptr)
		{
			return;
		}

		eqobj->enable_collisions_r(false);
		ship->set_throttle(1.0f);
		ship->set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));

		Transform start = ship->get_transform();
		Transform end = start;
		JumpEffect* effect = static_cast<Ship*>(ship)->jumpEffect;
		if (effect != nullptr)
		{
			end = effect->transform;
		}
		startOrient = Quaternion(start);
		endOrient = Quaternion(end);
		startPos = start.translation;
		endPos = end.translation;
		PhySys::Controller::Register(this, eqobj);
	}

	// The simulation kept awake until the jump is done.
	bool JumpOut::update(float dt)
	{
		if (!done)
		{
			wakeup();
		}
		return !done;
	}

	void JumpOut::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores)
	{
		elapsed += event->delta_time;
		if (elapsed > duration)
		{
			done = true;
			return;
		}

		float t = elapsed / duration;
		t = t * t;
		if (t > 1.0f)
		{
			t = 1.0f;
		}

		Quaternion orient;
		if (gateType & OBJ_JUMP_HOLE)
		{
			orient = startOrient;
		}
		else
		{
			MATH_ENGINE.quat_slerp(orient, startOrient, endOrient, t);
		}

		Vector position;
		position.x = Lerp(startPos.x, endPos.x, t);
		position.y = Lerp(startPos.y, endPos.y, t);
		position.z = Lerp(startPos.z, endPos.z, t);

		CShip* cship = CShip::cast(ship);
		if (cship != nullptr)
		{
			Matrix orientation;
			MATH_ENGINE.quaternion_to_matrix(orientation, orient);
			cship->beam_object(position, orientation, false);
		}
	}
}

// ---- The ship ---------------------------------------------------------------

CShip* Ship::get_cship()
{
	return CShip::cast(this);
}

const Archetype::Ship* Ship::get_shiparch()
{
	return CShip::cast(this)->shiparch();
}

Ship::Ship()
	: EquippedObj(OBJDB_SHIP), jettisonTimer(0.0f), openBays(0), requestCallback(nullptr), thrusterSound(nullptr),
	pilotArch(nullptr), fireFailedSound(nullptr), fireFailedSource(nullptr), fireFailedTimer(0.0f), hullWarned(false),
	arrivalSet(false), jumpEffect(nullptr), hullHit(false), shieldHit(false), tradeRequested(false), landing(false)
{
	jumpState = 0;
	zoneTimer = rand() * (1.0f / 32768);
}

// Its pilot, sounds and jump effect let go; the player's own ship (or any,
// in multiplayer) leaves the object database; its CShip no longer tells it
// of events.
Ship::~Ship()
{
	pilot.release();
	if (pilotArch != nullptr)
	{
		pilotArch->Release();
		pilotArch = nullptr;
	}
	if (fireFailedSound != nullptr)
	{
		fireFailedSound->Release();
	}
	if (fireFailedSource != nullptr)
	{
		fireFailedSource->stop();
		fireFailedSource->Release();
		fireFailedSource = nullptr;
	}
	if (thrusterSound != nullptr)
	{
		thrusterSound->stop();
		thrusterSound->Release();
		thrusterSound = nullptr;
	}
	delete jumpEffect;
	jumpEffect = nullptr;

	if (cobj != nullptr)
	{
		if (!SinglePlayer() || owner_player() == Space_GetClientID())
		{
			CEqObj::cast(cobj)->disconnect(clientObjDB);
		}
		CEqObj::cast(cobj)->disconnect(static_cast<INotify*>(this));
	}
}

// ---- The jump ---------------------------------------------------------------

// The jump effect of the gate made, the jump begun, the ship taken out over
// the effect's jump-out time.
void Ship::jump_out(GameObject* gate)
{
	delete jumpEffect;
	jumpEffect = new JumpEffect(this, static_cast<Solar*>(gate));

	unsigned int type = 0;
	if (gate != nullptr)
	{
		gate->get_type(type);
	}
	set_jump_state(1);
	actions.add(new JumpOut(this, jumpEffect->get_jump_out_time(), type));
}

// The player's own jump effect gets the arrival point and space's view is
// cut; another ship gets a jump effect of its own and arrives.
void Ship::arrive_through_gate(const Vector& position, const Matrix& orientation)
{
	arrivalSet = true;
	if (this == Space_GetPlayer())
	{
		jumpEffect->arrivalPosition = position;
		jumpEffect->arrivalOrientation = orientation;
		Space_SetCameraCut();
		return;
	}

	delete jumpEffect;
	jumpEffect = new JumpEffect(this);
	jumpEffect->arrivalPosition = position;
	jumpEffect->arrivalOrientation = orientation;
	set_jump_state(4);
}

void Ship::leave_through(GameObject* gate)
{
	unsigned int system = CSolar::cast(gate)->get_dest_system();
	Space_SetPendingSystem(system, false);
}

void Ship::arrive_from_airlock(const Vector& position, const Matrix& orientation)
{
	CShip::cast(this)->airlock_in(position, orientation);
}

// 0: the jump effect let go (after the arrival the player's controls back).
// 1: towards the gate - the player's view and controls taken; no target.
// 2: into the tunnel - the jump out over; another ship vanishes (in single
// player its CShip is let go of). 3: in the tunnel - the system switch.
// 4: arriving - the player's ship jumps in at the arrival point, another is
// beamed there; no target. 5: arrived - the player is shown the system's
// name. As shipped: state 5 relies on the jump effect of state 4.
void Ship::set_jump_state(int state)
{
	switch (state)
	{
	case 0:
		delete jumpEffect;
		jumpEffect = nullptr;
		if (jumpState == 5 && this == Space_GetPlayer())
		{
			CShip::cast(this)->set_control_exclusion(0);
			neuroNetDialogOpen = false;
		}
		break;

	case 1:
		if (jumpEffect != nullptr)
		{
			jumpEffect->jump_out();
		}
		if (this == Space_GetPlayer())
		{
			Space_SetCamera("player");
			CShip* cship = CShip::cast(this);
			if (cship->is_control_excluded(CEqObj::EXCLUDE_ALL))
			{
				cship->set_control_exclusion(0);
			}
			cship->set_control_exclusion(CEqObj::EXCLUDE_ALL);
			neuroNetDialogOpen = true;
		}
		CShip::cast(this)->set_target(nullptr);
		break;

	case 2:
	{
		if (jumpEffect != nullptr)
		{
			jumpEffect->tunnel_out();
		}
		IAction* action = actions.find("JumpOut");
		if (action != nullptr)
		{
			actions.remove(action);
		}
		if (this != Space_GetPlayer())
		{
			set_vanished(true);
			if (SinglePlayer())
			{
				CShip* cship = CShip::cast(this);
				cship->launchClear = true;
				cship->AddRef();
				if (cship->Release() != 1)
				{
					cship->SetOwnerPlayer(0);
					cship->set_control_exclusion(0);
				}
			}
		}
		break;
	}

	case 3:
		if (jumpEffect != nullptr)
		{
			jumpEffect->in_tunnel();
			Space_SetPendingSystem(jumpEffect->destSystem, false);
		}
		break;

	case 4:
		if (jumpEffect != nullptr)
		{
			if (get_id() == playerShip)
			{
				CShip::cast(this)->jump_in(this, jumpEffect->arrivalPosition, jumpEffect->arrivalOrientation,
					jumpEffect->jumpInTime);
				jumpEffect->tunnel_in();
			}
			else
			{
				CShip::cast(this)->beam_object(jumpEffect->arrivalPosition, jumpEffect->arrivalOrientation, false);
			}
		}
		CShip::cast(this)->set_target(nullptr);
		arrivalSet = false;
		break;

	case 5:
		jumpEffect->jump_done();
		if (get_id() == playerShip)
		{
			ArrivalText_ShowSystem();
		}
		break;

	default:
		GENERAL_WARNING("invalid jump state set in ship");
		break;
	}

	if (jumpEffect != nullptr)
	{
		jumpEffect->time = 0.0f;
	}
	jumpState = state;
}

// ---- Docking ----------------------------------------------------------------

// On a solar: the landing (the player's seen from the solar's first dock
// camera when space shows the docking view, and the docking camera fades out
// over the landing's time). Without a solar the player's ship docks at the
// base at once (black), another ship vanishes.
void Ship::land(GameObject* target, const unsigned int& base)
{
	landing = true;
	if (target != nullptr)
	{
		actions.add(new Action_Land(this, CSolar::cast(target)));
		set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
		if (this == Space_GetPlayer())
		{
			if (!Space_IsDockingView())
			{
				Transform camera;
				if (FindDockCamera(target, "HPDockCam", 0, camera))
				{
					Space_ReleaseStatusKeys();
					Space_SetDockingCamera(camera);
				}
			}
			Space_FadeOutDockingCamera(LAND_TIME);
		}
	}
	else if (this == Space_GetPlayer())
	{
		if (base == 0)
		{
			GENERAL_ERROR("Cannot land on BASE_ID_NONE");
		}
		Space_SetPendingBase(base);
		FadeToBlack_SetAlpha(1.0f);
	}
	else
	{
		set_vanished(true);
	}
}

// The player's ship launched; its view from the dock's launch camera (or its
// dock camera; else the player's view).
void Ship::launch(GameObject* from, unsigned int dock)
{
	if (get_id() != playerShip)
	{
		return;
	}

	CShip::cast(this)->launch(this, CEqObj::cast(from), dock);
	StarSys_SetCollisionDelay(7.0);
	if (this == Space_GetPlayer())
	{
		Transform camera;
		bool found = FindDockCamera(from, "HPLaunchCam", dock, camera) || FindDockCamera(from, "HPDockCam", dock, camera);
		Space_ReleaseStatusKeys();
		if (found)
		{
			Space_SetDockingCamera(camera);
		}
		else
		{
			Space_SetCamera("player");
		}
	}
}

bool Ship_GetDockCamera(GameObject* object, unsigned int dock, Transform& camera)
{
	return FindDockCamera(object, "HPDockCam", dock, camera);
}

void Ship::play_jettison_sound()
{
	if (SND_CARGO_JETTISONED.IsEmpty())
	{
		return;
	}
	PlayAtBay(this, SoundArch_Find(SND_CARGO_JETTISONED));
}

// The pilot's archetype (pilot_mesh) loaded and its instance made, in the
// ship's HpPilot by its HpConnect.
void Ship::load_pilot(const ID_String& name)
{
	if (name.IsEmpty())
	{
		return;
	}

	INSTANCE_INDEX part;
	HardpointInfo seat;
	if (!FindHardpoint_PS(get_index(), "HpPilot", part, seat))
	{
		return;
	}

	pilotArch = Archetype::GetSimple(name.id);
	if (pilotArch == nullptr)
	{
		return;
	}
	pilotArch->load();
	static_cast<Archetype::CliRoot*>(pilotArch->cliObj)->load(0);

	INSTANCE_INDEX instance = pilotArch->create_instance(nullptr);
	if (instance == -1)
	{
		return;
	}
	pilot.instance = instance;

	HardpointInfo connect;
	FindHardpoint_PS(instance, "HpConnect", part, connect);
	pilotTransform = Transform(seat.orientation, seat.point - connect.point);
}

// ---- GameObject --------------------------------------------------------------

// The hits cleared, out of the jump, its pilot loaded; the player's ship's
// behaviour made ("Player" state graph); its collisions on unless it is
// launching or jumping.
void Ship::on_created()
{
	EquippedObj::on_created();
	hullHit = false;
	shieldHit = false;
	set_jump_state(0);

	CShip* cship = CShip::cast(this);
	load_pilot(static_cast<Archetype::CliShip*>(cship->archetype->cliObj)->pilotMesh);

	if (cship->ownerPlayer == clientID)
	{
		cship->create_behavior_interface(this, pub::StateGraph::get_state_graph("Player", static_cast<pub::StateGraph::Type>(0)));
	}
	if (!cship->is_launching() && !cship->is_jumping())
	{
		cship->enable_collisions_r(true);
	}
}

// Each frame: its CShip updated (by the client that owns it; in multiplayer
// the others' as dumb copies); the player's follows the collisions option;
// the bays closed when the jettison is over; the jump's clock and its states
// one after the other (the fade to white near the tunnel's end and back from
// it); the atmosphere burn while it is in a planet's atmosphere or a sun's
// corona (not while landing), with the player's voice lines; its
// thrusters' sound (made once it has a thruster); the dry fire's delay.
void Ship::update(float dt)
{
	if (is_vanished())
	{
		return;
	}

	CShip* cship = CShip::cast(this);
	if (this == Space_GetPlayer())
	{
		static int noCollisions = GetConfigOption(CONFIG_DISABLE_COLLIDE);
		if (noCollisions != GetConfigOption(CONFIG_DISABLE_COLLIDE))
		{
			noCollisions = GetConfigOption(CONFIG_DISABLE_COLLIDE);
			cship->enable_collisions_r(noCollisions == 0);
		}
	}

	if (owner_player() == Space_GetClientID())
	{
		cship->update(dt, CObject::UPDATE_DEFAULT);
	}
	else if (!SinglePlayer())
	{
		cship->update(dt, CObject::UPDATE_DUMB);
	}
	EquippedObj::update(dt);

	if (jettisonTimer != 0.0f)
	{
		jettisonTimer -= dt;
		if (jettisonTimer <= 0.0f)
		{
			while (openBays > 0)
			{
				CShip::cast(this)->close_bay();
				openBays--;
			}
			jettisonTimer = 0.0f;
		}
	}

	if (jumpState != 0 && jumpEffect != nullptr)
	{
		float step = dt;
		if (dt > 0.1f)
		{
			step = 0.1f;
		}
		jumpEffect->time += step;
		if (jumpFadeOutReady && jumpState == 2 && jumpEffect->jumpOutTunnelTime - jumpEffect->time <= JUMP_FADE_OUT_TIME)
		{
			jumpFadeOutReady = false;
			FadeToBlack_FadeOutTo(Vector(1.0f, 1.0f, 1.0f), JUMP_FADE_OUT_TIME);
		}

		switch (jumpState)
		{
		case 1:
			if (jumpEffect->jumpOutTime < jumpEffect->time)
			{
				set_jump_state(2);
			}
			break;
		case 2:
			if (jumpEffect->jumpOutTunnelTime < jumpEffect->time)
			{
				jumpFadeOutReady = true;
				set_jump_state(3);
				FadeToBlack_FadeInFrom(Vector(1.0f, 1.0f, 1.0f), JUMP_FADE_IN_TIME, true);
			}
			break;
		case 3:
			if (jumpEffect->jumpInTunnelTime < jumpEffect->time && arrivalSet)
			{
				set_jump_state(4);
			}
			break;
		case 4:
			if (jumpEffect->jumpInTime < jumpEffect->time)
			{
				set_jump_state(5);
			}
			break;
		case 5:
			if (jumpEffect->time > 1.0f)
			{
				set_jump_state(0);
			}
			break;
		}
		if (jumpEffect != nullptr)
		{
			jumpEffect->update(step);
		}
	}

	// CShip::atmosphereSolar is the solar whose atmosphere the ship is in.
	bool colliding = PhySys::GetCollisionState(cobj);
	if (!burnEffect.alive())
	{
		if (colliding && cship->atmosphereSolar != nullptr && !landing)
		{
			basicEffectFactory.create(ID_String("atmosphere_burn"), this, get_index(), Transform(), &burnEffect);
			if (this == Space_GetPlayer())
			{
				if (cship->atmosphereSolar->type & OBJ_SUN)
				{
					Say(DANGER);
					Say(ENTERING_SUN_CORONA);
				}
				else if (cship->atmosphereSolar->type & OBJ_PLANET)
				{
					Say(DANGER);
					Say(ENTERING_ATMOSPHERE);
				}
			}
		}
	}
	else if (!colliding || cship->atmosphereSolar == nullptr || landing)
	{
		effects.remove(burnEffect);
	}

	if (thrusterSound == nullptr && cship->equipManager.FindFirst(CEquip::THRUSTER_TYPE) != nullptr)
	{
		thrusterSound = new CliThrusterSound(this);
	}
	if (thrusterSound != nullptr)
	{
		thrusterSound->update(dt);
	}

	if (fireFailedTimer > 0.0f)
	{
		fireFailedTimer -= dt;
	}
}

// The nebula looked up again once a second - the player's ship's every half
// second, at a nebula's edge every tenth; none in the jump tunnel.
void Ship::update_zone(float dt)
{
	zoneTimer += dt;
	if (jumpState == 2 || jumpState == 3)
	{
		zone = nullptr;
		zoneImmersion = 0.0f;
		return;
	}

	float interval = 1.0f;
	if (this == Space_GetPlayer())
	{
		if (zoneImmersion > 0.0f && zoneImmersion < 1.0f)
		{
			interval = 0.1f;
		}
		else
		{
			interval = 0.5f;
		}
	}
	if (zoneTimer > interval)
	{
		zone = StarSys_FindZone(get_position(), &zoneImmersion, zone);
		while (zoneTimer > interval)
		{
			zoneTimer -= interval;
		}
	}
}

// Its CShip's events: the bay doors heard at the bay; (the player's) cargo or
// a weapon decayed, an engine's collision group nearly destroyed; then as
// any equipped object.
void Ship::notify(INotify::Event event, void* data)
{
	switch (event)
	{
	case INotify::BAY_DOORS:
	{
		const Archetype::CliShip* cli = static_cast<const Archetype::CliShip*>(CShipOf(this)->shiparch()->cliObj);
		const ID_String& sound = *static_cast<bool*>(data) ? cli->bayDoorsOpenSnd : cli->bayDoorsCloseSnd;
		PlayAtBay(this, SoundArch_Find(sound));
		break;
	}

	case INotify::CARGO_DECAYED:
		if (this == Space_GetPlayer())
		{
			Say(CARGO_EXPIRED);
		}
		break;

	case INotify::EQUIP_DECAYED:
		if (this == Space_GetPlayer())
		{
			Say(WEAPON_EXPIRED);
		}
		break;

	case INotify::ARCH_GROUP_DAMAGED:
		if (this == Space_GetPlayer())
		{
			CArchGroup* group = static_cast<CArchGroup*>(data);
			if (group != nullptr && (group->GetCollisionGroupType() & ENGINE_GROUP_TYPES) && group->GetRelativeHealth() < 0.05)
			{
				Say(ENGINE_CRITICAL);
			}
		}
		break;

	default:
		break;
	}
	EquippedObj::notify(event, data);
}

// (BURNFUSE) a fuse lit; its death comm fuse: every player's ship among its
// formation followers and its followers told (their behaviour managers),
// and the player's target taken off it.
bool Ship::light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t, float lifetime)
{
	bool lit = EquippedObj::light_fuse(inflictor, fuse, sub_obj, fuse_t, lifetime);
	if (lit && fuse.id == DEATH_COMM_FUSE.id)
	{
		CShip* cship = CShip::cast(this);
		for (const Watcher<IObjRW>& follower : cship->formationFollowers)
		{
			TellDying(follower, get_id());
		}
		for (const Watcher<IObjRW>& follower : cship->followers)
		{
			TellDying(follower, get_id());
		}

		GameObject* player = Space_GetPlayer();
		CShip* playerCShip = CShip::cast(player);
		if (playerCShip != nullptr)
		{
			IObjRW* target = playerCShip->get_target();
			if (target != nullptr && target->get_id() == get_id())
			{
				player->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
			}
		}
	}
	return lit;
}

// The dry fire sound, at most once in FIRE_FAILED_DELAY.
void Ship::fire_failed()
{
	if (fireFailedTimer > 0.0f)
	{
		return;
	}

	if (fireFailedSound == nullptr)
	{
		fireFailedSound = SoundArch_Find(FIRE_FAILED_SOUND);
		if (fireFailedSound != nullptr)
		{
			fireFailedSound->AddRef();
		}
	}
	if (fireFailedSound != nullptr)
	{
		if (fireFailedSource == nullptr)
		{
			Sound_Play(fireFailedSound, nullptr, &fireFailedSource, false);
		}
		else if (fireFailedSource->is_on())
		{
			fireFailedSource->set_offset(0);
		}
		else
		{
			fireFailedSource->play(fireFailedSound, 0);
		}
	}
	fireFailedTimer = FIRE_FAILED_DELAY;
}

// Its atmosphere burn stopped at once.
void Ship::explode(const Vector* position)
{
	burnEffect.stop();
	EquippedObj::explode(position);
}

// The player's: the damage indicator shows the collision.
void Ship::hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other, unsigned short other_sub_obj)
{
	EquippedObj::hit_by_object(info, sub_obj, other, other_sub_obj);
	if (this == Space_GetPlayer() && damageIndicator != nullptr)
	{
		damageIndicator->add_collision(info.position);
	}
}

// The view shakes (HUDCamera) for a hit on the hull or the shield; the
// player's: the damage indicator shows it.
void Ship::hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition)
{
	EquippedObj::hit_by_munition(info, sub_obj, munition);
	if (!SubObjectID::IsShieldEquipID(sub_obj))
	{
		hullHit = true;
	}
	else
	{
		shieldHit = true;
	}
	if (this == Space_GetPlayer() && damageIndicator != nullptr)
	{
		damageIndicator->add_munition_hit(info.position, munition->get_velocity());
	}
}

// The server's damage. The player's: a cruise disruption ends the cruise;
// the hull breach warning (once, below HULL_BREACH_HEALTH). Any ship's: the
// system's music hears of the attack.
void Ship::apply_damage(const DamageList* damage)
{
	if (damage->get_cause() == DC_CRUISE_DISRUPTOR && this == Space_GetPlayer())
	{
		toggle_cruise(false, true, clientID);
		IBehaviorManager* behavior = CShipOf(this)->get_behavior_interface();
		if (behavior != nullptr)
		{
			behavior->update_current_behavior_cruise(false);
		}
	}

	EquippedObj::apply_damage(damage);

	if (this == Space_GetPlayer())
	{
		if (CShipOf(this)->get_relative_health() >= HULL_BREACH_HEALTH)
		{
			hullWarned = false;
		}
		else if (!hullWarned && !damage->destroyed)
		{
			hullWarned = true;
			Say(HULL_BREACH_IMMINENT);
		}
	}
	StarSys_OnShipDamaged(this, damage);
}

// Not drawn in the player's own inside view. Near enough and with the ships
// shown, its pilot too: cloaked with the ship, in its seat. Then the glare
// from the system's first star.
ObjectLod Ship::draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance)
{
	if (Space_IsInside() && Space_GetPlayer() == this)
	{
		return ObjectLod(VS_UNKNOWN, -1);
	}

	if (GetConfigOption(CONFIG_SHIPS) > 0 && lod.visibility >= VS_PARTIALLY_VISIBLE && lod.level < 1 && pilot.is_valid())
	{
		if (CEqObj::cast(this)->cloakPercentage > 0.0f)
		{
			Appearance_GetMaterial(APPEARANCE_CLOAK, &appearance);
			uintptr_t value;
			Appearance_GetValue(get_index(), &value);
			Appearance_SetValue(pilot.instance, value);
		}
		set_lights(camera);
		pilot.set_transform(get_transform() * pilotTransform);
		DALib::Renderer->render_instance(camera, pilot.instance, 1.0f, 8, nullptr, appearance);
	}
	Appearance_SetGlare(0);
	std::list<StarEffects::Star*>* stars = StarEffects_GetStars();
	if (stars != nullptr && !stars->empty())
	{
		StarEffects::Star* star = stars->front();
		if (star != nullptr)
		{
			Vector direction = get_position() - star->get_center();
			direction.normalize();
			Appearance_SetGlareDirection(direction, Vector(1.0f, 1.0f, 1.0f));
		}
	}
	return EquippedObj::draw(camera, lod, modifier, appearance);
}

// The player's ship in the jump tunnel is lit by the jump alone: its ambient
// and the tunnel's light at the ship.
void Ship::set_lights(ICamera* camera)
{
	if (!((jumpState == 2 || jumpState == 3) && this == Space_GetPlayer()))
	{
		GameObject::set_lights(camera);
		return;
	}

	EngineLight::disable_all();
	if (jumpEffect == nullptr)
	{
		return;
	}
	const RGB* ambient = jumpEffect->get_ambient();
	if (ambient != nullptr)
	{
		EngineLight::set_ambient(*ambient);
	}
	if (jumpEffect->tunnel != nullptr)
	{
		Vector position = get_position();
		EngineLight* light = jumpEffect->tunnel->light;
		if (light != nullptr)
		{
			light->set_position(position);
			EngineLight::update_all(&light, 1, camera, &position);
		}
	}
}

void Ship::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CSHIP_OBJECT, arch);
	CShip::cast(this)->open(arch);
	CShip::cast(this)->connect(this);
}

bool Ship::find_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CSHIP_OBJECT);
	advise(true);
	CShip::cast(this)->connect(this);
	return cobj != nullptr;
}

// ---- The player's requests ----------------------------------------------------

// Every gun fired straight ahead, as far as the target's lead position if
// there is one.
void Ship::fire_all_forward()
{
	Vector direction = -get_orientation().get_k();
	direction.normalize();
	Vector lead;
	if (CShip::cast(this)->get_tgt_lead_fire_pos(lead))
	{
		direction *= (lead - get_position()).magnitude();
	}
	else
	{
		direction *= 1.0e10f;
	}
	Vector target = get_position() + direction;
	fire_weapons(nullptr, 0, &target, clientID);
}

// The nearest enemy the scanner sees that is not dying: of the ships and the
// objects the neural net lists the nearest, else the nearest of all.
IObjRW* Ship::find_nearest_enemy(unsigned int client)
{
	IObjRW* nearest = nullptr;
	float nearestDistance = 1.0e9f;
	IObjRW* best = nullptr;
	float bestDistance = 1.0e9f;

	CShip* ship = CShip::cast(const_cast<CObject*>(cobject()));
	CEScanner* scanner = static_cast<CEScanner*>(ship->equipManager.FindFirst(CEquip::SCANNER_TYPE));
	if (scanner == nullptr)
	{
		return nullptr;
	}

	const ScanList& list = scanner->scanList;
	for (int i = 0; i < list.count; i++)
	{
		IObjRW* object = list.list[i].get();
		if (object == nullptr || !ship->is_enemy(object) || object->is_dying())
		{
			continue;
		}
		bool listed = false;
		const CSimple* simple = CSimple::cast(const_cast<CObject*>(object->cobject()));
		if (simple != nullptr)
		{
			GameObject* client = ObjDB_FindByID(object->get_id(), OBJDB_ANY);
			if (client != nullptr)
			{
				listed = static_cast<Simple*>(client)->listed;
			}
			if (!(simple->type & OBJ_SHIPS) && !listed)
			{
				continue;
			}
		}
		float distance = (object->get_position() - get_position()).magnitude();
		if (distance < nearestDistance)
		{
			nearestDistance = distance;
			nearest = object;
		}
		if (listed && distance < bestDistance)
		{
			bestDistance = distance;
			best = object;
		}
	}
	return best != nullptr ? best : nearest;
}

void Ship::target_object(IObjRW* target, unsigned short sub_target)
{
	set_target(target, sub_target, clientID);
	CEquipTraverser traverser(CEquip::GUN_TYPE);
	CEquip* gun;
	while ((gun = CShip::cast(this)->equipManager.Traverse(traverser)) != nullptr)
	{
		EquippedObj::set_gun_target(gun->GetID(), target, sub_target, clientID);
	}
}

// The tractor at a loot (with the tractor off and a loot given), else the
// tractor off.
bool Ship::tractor_object(IObjRW* object)
{
	CEquip* tractor = CShip::cast(this)->equipManager.FindFirst(CEquip::TRACTOR_TYPE);
	if (tractor == nullptr)
	{
		return false;
	}
	if (object != nullptr && !tractor->IsActive())
	{
		if (CLoot::cast(const_cast<CObject*>(object->cobject())) != nullptr)
		{
			tractor_single(tractor->GetID(), object, clientID);
		}
	}
	else
	{
		toggle_item(tractor->GetID(), false, clientID);
	}
	return true;
}

bool Ship::tractor_all(const std::vector<IObjRW*>& objects)
{
	CEquip* tractor = CShip::cast(this)->equipManager.FindFirst(CEquip::TRACTOR_TYPE);
	if (tractor == nullptr)
	{
		return false;
	}
	tractor_objects(tractor->GetID(), objects, clientID);
	return true;
}

// A command of the keys (not while the game is suspended): prepared, then the
// equipment's (fire, activate); then the ship's own.
bool Ship::key_command(const ShipKeyCommand& command)
{
	if (Timing_IsGameSuspended())
	{
		return true;
	}

	ShipKeyCommand copy = command;
	prepare_key_command(&copy);
	if (EquippedObj::key_command(copy))
	{
		return true;
	}

	switch (copy.event)
	{
	case USER_FIRE_FORWARD:
		fire_all_forward();
		break;

	case USER_SET_TARGET:
	{
		GameObject* target = ObjDB_FindByID(copy.target, OBJDB_ANY);
		if (target != nullptr)
		{
			target_object(target, static_cast<unsigned short>(copy.subTarget));
		}
		break;
	}
	}
	return true;
}

namespace
{
	// The launcher before / after the active one, past the end back to the start (the
	// command's target; SUBOBJ_ID_NONE when there is none or it is the only
	// one). The traversal takes the next of the attached equipment.
	template <class Step>
	unsigned short NextLauncher(Step step)
	{
		CEquip* active;
		for (active = step(); active != nullptr; active = step())
		{
			if (CELauncher::cast(active) != nullptr && active->IsActive())
			{
				break;
			}
		}
		CEquip* next = step();
		if (next == nullptr)
		{
			next = step();
		}
		if (next == active || next == nullptr)
		{
			return SUBOBJ_ID_NONE;
		}
		return next->GetID();
	}
}

// USER_PREV_ITEM / USER_NEXT_ITEM: the attached equipment before / after
// the active launcher becomes USER_ACTIVATE_ITEM of that one, alone of its
// type on (sub-target 3).
void Ship::prepare_key_command(ShipKeyCommand* command)
{
	CShip* cship = CShip::cast(this);
	if (cship == nullptr)
	{
		return;
	}

	CEquipTraverser traverser(CEquip::ATTACHED_TYPES);
	switch (command->event)
	{
	case USER_PREV_ITEM:
		command->event = USER_ACTIVATE_ITEM;
		command->target = NextLauncher([&] { return cship->equipManager.ReverseTraverse(traverser); });
		command->subTarget = ACTIVATE_ALONE;
		break;

	case USER_NEXT_ITEM:
		command->event = USER_ACTIVATE_ITEM;
		command->target = NextLauncher([&] { return cship->equipManager.Traverse(traverser); });
		command->subTarget = ACTIVATE_ALONE;
		break;
	}
}

// ---- IObjAffect ---------------------------------------------------------------

int Ship::set_throttle(float throttle)
{
	CShipOf(this)->set_throttle(throttle);
	return 0;
}

int Ship::set_axis_throttle(const Vector& throttle)
{
	CShipOf(this)->steering.SetAxisThrottle(throttle);
	return 0;
}

int Ship::set_nudge_vec(const Vector& nudge)
{
	CShipOf(this)->set_nudge_vec(nudge);
	return 0;
}

// A new strafe direction: the engines switched on first.
int Ship::set_strafe_dir(StrafeDir direction)
{
	if (CShipOf(this)->get_strafe_dir() != direction)
	{
		CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
		while (CEquip* const engine = CShipOf(this)->equipManager.Traverse(traverser))
		{
			if (!engine->IsActive())
			{
				toggle_item(engine->GetID(), true, Space_GetClientID());
			}
		}
		CShipOf(this)->set_strafe_dir(direction);
	}
	return 0;
}

// The player's request goes to the server; the server's report: the cargo
// leaves through the bay.
int Ship::jettison_cargo(unsigned short id, unsigned int count, unsigned int client)
{
	if (client == static_cast<unsigned int>(-1) || client == Space_GetClientID())
	{
		XJettisonCargo info;
		info.ship = get_id();
		info.slot = id;
		info.count = count;
		g_pServer->JettisonCargo(clientID, info);
		return 0;
	}

	CECargo* cargo = CECargo::cast(CShipOf(this)->equipManager.FindByID(id));
	if (cargo != nullptr)
	{
		cargo->RemoveFromStack(count);
		float open = CShipOf(this)->open_bay();
		openBays++;
		jettisonTimer += open + CShip::JETTISON_CLEARANCE_TIME;
	}
	return 0;
}

// The player's: a new object's sub-target reset, the keys told, the server
// told. In single player only the player's own requests change the target.
int Ship::set_target(IObjRW* target, unsigned short sub_obj, int client)
{
	bool local = client == -1 || client == static_cast<int>(Space_GetClientID());
	CShip* ship = CShipOf(this);
	if (local)
	{
		if (target != nullptr)
		{
			KeyMap_SendEvent(USER_TARGET_CHANGED, false);
		}
		if (ship->get_target() != target)
		{
			sub_obj = SUBOBJ_ID_NONE;
		}
	}

	if (SinglePlayer() && !local)
	{
		return 0;
	}

	if (ship->get_target() != target || ship->get_sub_target() != sub_obj)
	{
		ship->set_target(target);
		ship->set_sub_target(sub_obj);
		if (local)
		{
			XSetTarget info;
			info.ship = get_id();
			info.slot = SUBOBJ_ID_NONE;
			info.target = target != nullptr ? target->get_id() : 0;
			info.subObjID = sub_obj;
			g_pServer->SetTarget(clientID, info);
		}
	}
	return 0;
}

// On: the thrusters off first; the player's: the server told.
int Ship::toggle_cruise(bool on, bool disrupted, int client)
{
	bool local = client == -1 || client == static_cast<int>(Space_GetClientID());
	if (SinglePlayer() && !local)
	{
		return -5;
	}

	bool found = false;
	bool changed = false;
	CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
	while (auto engine = CEEngine::cast(CShipOf(this)->equipManager.Traverse(traverser)))
	{
		found = true;

		if (engine->cruiseEngaged != on)
		{
			changed = true;
			if (on && local)
			{
				toggle_thrusters(false, Space_GetClientID());
			}

			engine->EngageCruise(on, disrupted);
		}
	}

	if (!found) 
	{
		return -2;
	}

	if (changed && local)
	{
		XActivateCruise info;
		info.ship = get_id();
		info.activate = on;
		info.unknown05 = disrupted;
		g_pServer->ActivateCruise(clientID, info);
	}

	return 0;
}

// The player's: not in cruise, the engine on first; the server told.
int Ship::toggle_thrusters(bool on, int client)
{
	bool local = client == -1 || client == static_cast<int>(Space_GetClientID());
	if (SinglePlayer() && !local)
	{
		return -5;
	}

	// Not without an engine, nor while one cruises; the engines are switched
	// on first.
	bool found = false;
	CEquipTraverser traverser{ CEquip::ENGINE_TYPE };
	while (const CEEngine* const engine = CEEngine::cast(CShipOf(this)->equipManager.Traverse(traverser)))
	{
		found = true;
		if (local && on && engine->cruiseEngaged)
		{
			return -5;
		}
	}
	if (!found)
	{
		return -5;
	}
	if (local && on)
	{
		traverser = { CEquip::ENGINE_TYPE };
		while (CEquip* const engine = CShipOf(this)->equipManager.Traverse(traverser))
		{
			if (!engine->IsActive())
			{
				toggle_item(engine->GetID(), true, client);
			}
		}
	}

	bool changed = false;
	traverser = { CEquip::THRUSTER_TYPE };
	CEquip* thruster;
	while ((thruster = CShipOf(this)->equipManager.Traverse(traverser)) != nullptr)
	{
		if (thruster->IsActive() != on)
		{
			changed = true;
			thruster->Activate(on);
		}
	}

	if (changed && local)
	{
		XActivateThrusters info;
		info.ship = get_id();
		info.activate = on;
		g_pServer->ActivateThrusters(clientID, info);
	}

	return 0;
}

// The request's callback hears the server's answer; the player's docking
// answers are spoken.
void Ship::request_returned(unsigned int type, int response, int param)
{
	if (requestCallback == nullptr)
	{
		GENERAL_WARNING("stale request detected");
		return;
	}

	if (!requestCallback->response(type, response, param))
	{
		requestCallback = nullptr;
	}

	if (this != Space_GetPlayer())
	{
		return;
	}

	unsigned int line = 0;
	if (type == REQUEST_LANE)
	{
		switch (response)
		{
		case 4:
			line = DOCK_GRANTED;
			break;
		case 0:
		case 1:
		case 2:
		case 5:
			line = CANNOT_DOCK;
			break;
		}
	}
	else if (type == REQUEST_DOCK)
	{
		switch (response)
		{
		case 0:
			line = DOCK_DENIED_HOSTILE;
			break;
		case 1:
			line = DOCK_DENIED_LOCKED;
			break;
		case 2:
		case 5:
			line = CANNOT_DOCK;
			break;
		case 3:
			line = WAITING_TO_DOCK;
			break;
		case 4:
			line = DOCK_GRANTED;
			break;
		}
	}
	if (line != 0)
	{
		Say(line);
	}
}

// A request (dock, formation, trade lane) to the server; the callback hears
// its answer.
int Ship::request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
	RequestCB* callback)
{
	requestCallback = callback;
	g_pServer->RequestEvent(type, get_id(), target, param, unknown, clientID);
	return 0;
}

int Ship::request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown)
{
	requestCallback = nullptr;
	g_pServer->RequestCancel(type, get_id(), target, unknown, clientID);
	return 0;
}

// Into the trade lane between two rings: the server told, the lane's travel
// begun.
int Ship::go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position)
{
	if (exit == nullptr)
	{
		return -4;
	}
	if (CShipOf(this)->go_tradelane(entrance, exit, this, instant, position) != 0)
	{
		return -5;
	}

	XGoTradelane info;
	info.ship = get_id();
	info.ring1 = entrance->get_id();
	info.ring2 = exit->get_id();
	info.instant = instant;
	g_pServer->GoTradelane(clientID, info);
	GameObject* ring1 = ObjDB_FindByID(entrance->get_id(), OBJDB_SOLAR);
	GameObject* ring2 = ObjDB_FindByID(exit->get_id(), OBJDB_SOLAR);
	Tradelane_StartTravel(ring1, ring2, this, false);
	return 0;
}

// Out of the trade lane: the behaviour manager told, the server told.
// As shipped: the ship's behaviour manager is used without a test (BUGS.md).
int Ship::stop_tradelane()
{
	CShipOf(this)->stop_tradelane();
	IBehaviorManager* behavior = CShipOf(this)->get_behavior_interface();
	if (behavior != nullptr)
	{
		TradelaneEvent data;
		data.ship = get_id();
		data.ring1 = CShipOf(this)->get_tradelane_entrance_ring();

		IBehaviorManager::Message message;
		message.type = BEHAVIOR_EVENT_TRADELANE;
		message.data = &data;
		behavior->receive(message);
	}

	g_pServer->StopTradelane(clientID, get_id(), CShipOf(this)->get_tradelane_entrance_ring(),
		CShipOf(this)->get_tradelane_exit_ring());
	Tradelane_StopTravel(this);
	return 0;
}

FORMATION_RTYPE Ship::set_formation_offset(const Vector& offset)
{
	CShipOf(this)->formationOffset = offset;
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::set_formation_leader(IObjRW* leader)
{
	CShipOf(this)->formationLeader.set(leader);
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::add_formation_follower(IObjRW* follower)
{
	return CShipOf(this)->add_formation_follower(follower);
}

FORMATION_RTYPE Ship::remove_formation_follower(IObjRW* follower)
{
	return CShipOf(this)->remove_formation_follower(follower);
}

// The launch is done: the server told.
int Ship::instant_dock(unsigned int base)
{
	g_pServer->LaunchComplete(base, get_id());
	return 0;
}

// The jump is done: the server told.
int Ship::send_message(unsigned int system)
{
	g_pServer->JumpInComplete(system, get_id());
	return 0;
}

// (The player's) a docking or formation request ended: its voice line.
int Ship::request_dock_cancel(unsigned int reason, unsigned int unknown)
{
	if (Space_GetPlayer() != this)
	{
		return 0;
	}

	unsigned int line = 0;
	switch (reason)
	{
	case 0:
		line = DOCK_TOO_FAR;
		break;
	case 1:
		line = TRADE_LANE_DISRUPTED;
		break;
	case 5:
		line = FORMATION_LOST;
		break;
	}
	if (line != 0)
	{
		Say(line);
	}
	return 0;
}

// ---- The names ------------------------------------------------------------------

unsigned int Ship_GetObjectName(CSimple* simple)
{
	if (simple == nullptr)
	{
		return 0;
	}
	if (CShip::cast(simple) != nullptr)
	{
		return simple->archetype->idsName;
	}
	return simple->get_name();
}

unsigned int Ship_GetPilotName(CSimple* simple, WString& name)
{
	name.assign(L"");
	CShip* ship = CShip::cast(simple);
	if (ship != nullptr)
	{
		name.assign(reinterpret_cast<const wchar_t*>(ship->get_pilot_name()));
	}
	return name.str != nullptr ? static_cast<unsigned int>(wcslen(name.str)) : 0;
}
