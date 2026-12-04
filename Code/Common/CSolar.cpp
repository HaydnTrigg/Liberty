#include <stdlib.h>
#include <string.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/AnimTypes.h>
#include <EngBase/IAnim.h>

#include "AnimDB.h"
#include "Archetype.h"
#include "CETradeLaneEquip.h"
#include "CSolar.h"
#include "Common.h"
#include "CostumeDescriptions.h"
#include "FmtStr.h"
#include "INI_Reader.h"
#include "IObjDB.h"
#include "Loadout.h"
#include "PhySys.h"
#include "Reputation.h"
#include "SolarReps.h"
#include "StaticVibes.h"
#include "TString.h"
#include "Universe.h"
#include "accessory.h"
#include "bodypart.h"

/*
 * CSolar.cpp
 *
 * The solars: their [Object] sections, physics, system gates, continual
 * animations, and the reputations of the solars of the universe.
 */

namespace
{
	// The states of a system gate (CSolar::gateState).
	enum GateState
	{
		GATE_OPENING = 0,
		GATE_OPEN = 1,
		GATE_ABOUT_TO_CLOSE = 2,
		GATE_CLOSING = 3,
		GATE_CLOSED = 4,
	};

	// What a gate announces (INotify::SYSTEM_GATE's data).
	enum GateNotice
	{
		GATE_NOTICE_OPENING = 0,
		GATE_NOTICE_OPEN = 1,
		GATE_NOTICE_CLOSING = 2,
		GATE_NOTICE_CLOSED = 3,
	};

	// How long a gate's opening runs, and how long an open gate waits before
	// it closes.
	const float GATE_OPEN_TIME = 10.0f;
	const float GATE_CLOSE_DELAY = 5.0f;

	// The object types of solars one docks with (docking rings, jump gates,
	// stations, airlocks, jump holes ...), of planets, and of suns and trade
	// lane rings (always visited).
	const unsigned int DOCKABLE_TYPES = 0x600D60;
	const unsigned int PLANET_TYPE = 0x2;
	const unsigned int VISITED_TYPES = 0x84;

	// The body part kinds of CostumeDescriptions::find_bodypart.
	const int BODY_PART = 0;
	const int HEAD_PART = 1;

	// One solar's reputation instance, a static vibe of its nickname: its
	// faction, its name (a string resource without values) and infocard, and
	// the archetype's toughness as its rank.
	int CreateSolarVibe(const ID_String& nickname, unsigned int ids_name, const TString<16>& group, unsigned int infocard,
		const Archetype::Solar* arch)
	{
		const int vibe = nickname.get_id();
		Reputation::Vibe::Alloc(vibe);
		Reputation::Vibe::SetAffiliation(vibe, Reputation::get_id(group), false);
		FmtStr name;
		FmtStr short_name;
		name.begin_mad_lib(ids_name);
		name.end_mad_lib();
		Reputation::Vibe::SetName(vibe, name, short_name, nullptr);
		Reputation::Vibe::SetInfocard(vibe, infocard);
		if (arch != nullptr)
		{
			Reputation::Vibe::SetRank(vibe, arch->toughness);
		}
		return vibe;
	}

	// An [Object] section's reputation values (nickname, ids_name, ids_info
	// or infocard_ids, the faction and the archetype), read until the first
	// three are known; without a nickname none (-1).
	int ReadSolarReputation(INI_Reader& ini)
	{
		ID_String nickname;
		TString<16> group;
		unsigned int ids_name = 0;
		unsigned int infocard = 0;
		const Archetype::Solar* arch = nullptr;
		while (ini.read_value())
		{
			if (ids_name != 0 && !nickname.IsEmpty() && group.len != 0)
			{
				break;
			}
			if (ini.is_value("nickname"))
			{
				nickname = ini.get_value_string();
			}
			else if (ini.is_value("ids_name"))
			{
				ids_name = ini.get_value_int(0);
			}
			else if (ini.is_value("infocard_ids") || ini.is_value("ids_info"))
			{
				infocard = ini.get_value_int(0);
			}
			else if (ini.is_value("group"))
			{
				group = ini.get_value_string();
			}
			else if (ini.is_value("archetype"))
			{
				arch = Archetype::GetSolar(Archetype::GetSolarID(ini.get_value_string()));
			}
		}
		if (!nickname.IsEmpty())
		{
			return CreateSolarVibe(nickname, ids_name, group, infocard, arch);
		}
		return -1;
	}
}

// The universe's loader reads the reputations of every [Object] section.
void ReadSolarReputations(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (ini.is_header("Object"))
		{
			ReadSolarReputation(ini);
		}
	}
}

void ClearSolarReputations()
{
	Reputation::FreeStaticVibes();
}

// A reputation the game knows, else none (-1).
int SolarReps::FindSolarRep(const ID_String& rep)
{
	if (Reputation::Vibe::Verify(rep.get_id()))
	{
		return rep.get_id();
	}
	return -1;
}

// The gate is closed (state 4) until activated.
CSolar::CSolar(CObject::Class object_class) : CEqObj(object_class), destructible(false), dynamic(false), jumpSystem(0),
	activated(false), visitValue(0)
{
	atmosphereRange = 0.0f;
	gateTimer = 0.0f;
	prevRing = 0;
	nextRing = 0;
	tradelaneSpaceName = 0;
	gateState = GATE_CLOSED;
}

// The animations leave AnimDB; a waypoint gives its reputation back.
CSolar::~CSolar()
{
	flush_animations();
	if (is_waypoint())
	{
		Reputation::Vibe::Free(get_vibe());
	}
}

// CEqObj's part, then the solar's own values. A system gate gets the
// archetype's open animation; a dockable object without a base or a
// destination is reported. Then the docking points, the continual
// animations and the zones.
void CSolar::init(const CreateParms& parms)
{
	CEqObj::init(parms);
	nickname = parms.nickname.id;
	destructible = parms.destructible;
	dynamic = parms.dynamic;
	if (!SinglePlayer() && !dynamic)
	{
		recovers = true;
	}
	jumpSystem = parms.destSystem;
	jumpObject = parms.destGate.id;
	prevRing = parms.prevRing;
	nextRing = parms.nextRing;
	tradelaneSpaceName = parms.tradelaneSpaceName;
	atmosphereRange = parms.atmosphereRange;
	visitValue = parms.visit;
	parentNickname = parms.parent;
	if (jumpSystem != 0)
	{
		configure_system_gate(solararch()->openAnim.get_string());
	}

	base = parms.base;
	dockTarget = parms.dockBase;
	if ((get_type() & DOCKABLE_TYPES) != 0 && (get_type() & PLANET_TYPE) == 0 && (parms.dockBase & 0x3FFFFFFF) == 0 &&
		(get_dest_system() & 0x3FFFFFFF) == 0)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s is dockable, but doesn't have a valid base or system to go to ",
			__FILE__, __LINE__, parms.nickname.get_string());
	}
	if ((get_type() & VISITED_TYPES) != 0)
	{
		SetVisitValue(1);
	}
	init_docking_points(parms.dockBase);
	for (const CacheString& animation : parms.animations)
	{
		init_continual_anim(animation.get_string());
	}
	update_zones(0.0f, 0);
}

// An IVP object in a collision group of its own (its id in base 24) of the
// archetype's mass; a spinning solar keeps its spin undamped, any other one
// is damped hard. A .sph archetype is a sphere of the solar radius.
void CSolar::init_physics(const Vector&, const Vector& angular_velocity)
{
	PhySys::CreateParms parms;
	_itoa(id, parms.collisionGroup, 24);
	if (angular_velocity.magnitude_squared() > 0.0f)
	{
		parms.unmoveable = false;
		parms.linearDamping = 1.0e12f;
		parms.angularDamping.zero();
	}
	else
	{
		parms.unmoveable = true;
		parms.linearDamping = 1000000.0f;
		parms.angularDamping.set(1000000.0f, 1000000.0f, 1000000.0f);
	}
	parms.mass = solararch()->mass;
	parms.animTechnique = 1;
	parms.system = objectDB->get_system()->get_id();

	char extension[_MAX_EXT];
	_splitpath(solararch()->archName.value, nullptr, nullptr, nullptr, extension);
	if (_stricmp(extension, ".sph") == 0)
	{
		const float radius = solararch()->solarRadius;
		if (radius > 0.0f)
		{
			PhySys::BuildIVP_Sphere(this, radius, parms);
		}
	}
	else
	{
		PhySys::BuildIVP_Real(this, parms);
	}
	if (!parms.unmoveable)
	{
		PhySys::AddToAngularVelocityOS(this, angular_velocity);
	}
}

// The physics' radius (of the whole solar); without an IVP object it is
// reported and CSimple's engine sphere taken.
void CSolar::cache_physical_props()
{
	if (physical != nullptr)
	{
		physicalRadius = PhySys::GetRadiusR(this, true, physicalCenter);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Missing ivp_real in CSimple::cache_physical_props()");
		CSimple::cache_physical_props();
	}
}

// 1 inside the atmosphere (a sphere of its range round the solar), else 0;
// 0 without one.
float CSolar::get_atmosphere_immersion(const Vector& position) const
{
	if (atmosphereRange > 0.0f && (position - get_position()).magnitude_squared() < atmosphereRange * atmosphereRange)
	{
		return 1.0f;
	}
	return 0.0f;
}

// A planet that is physical turns its object-space angular velocity into the
// world; every other solar does not turn.
Vector CSolar::get_angular_velocity() const
{
	if (is_planetary() && physical != nullptr)
	{
		return get_orientation() * PhySys::GetAngularVelocityOS(this);
	}
	return Vector(0.0f, 0.0f, 0.0f);
}

// A solar does not move.
Vector CSolar::get_velocity() const
{
	return Vector(0.0f, 0.0f, 0.0f);
}

float CSolar::get_mass() const
{
	return archetype->mass;
}

// The gate's animation script, an instance on the solar's engine instance.
void CSolar::configure_system_gate(const char* animation)
{
	if (*animation == '\0')
	{
		return;
	}
	continualAnim.handle = DALib::Anim->create_script_inst(archetype->get_script_index(), get_index(), animation);
	if (continualAnim.handle == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: failed to find animation (%s) in object (%s)\n",
			__FILE__, __LINE__, animation, archetype->archID.get_string());
	}
}

// A system gate keeps its own state.
int CSolar::update(float delta, unsigned int flags)
{
	CEqObj::update(delta, flags);
	if (is_system_gate())
	{
		update_system_gate(delta);
	}
	return 0;
}

// Activated, a closed gate starts opening (its animation runs for
// GATE_OPEN_TIME), a gate about to close stays open; deactivated, an open
// gate waits GATE_CLOSE_DELAY, runs the animation backward and is closed when
// it is done. Each change is announced (INotify::SYSTEM_GATE).
void CSolar::update_system_gate(float delta)
{
	if (gateState == GATE_OPENING)
	{
		gateTimer += delta;
	}
	else if (gateState == GATE_ABOUT_TO_CLOSE)
	{
		gateTimer -= delta;
	}
	else
	{
		gateTimer = 0.0f;
	}

	int notice;
	if (activated)
	{
		switch (gateState)
		{
		case GATE_CLOSING:
		case GATE_CLOSED:
			notice = GATE_NOTICE_OPENING;
			notify(INotify::SYSTEM_GATE, &notice);
			gateState = GATE_OPENING;
			gateTimer = 0.0f;
			break;
		case GATE_OPENING:
			if (gateTimer > GATE_OPEN_TIME)
			{
				gateState = GATE_OPEN;
				notice = GATE_NOTICE_OPEN;
				notify(INotify::SYSTEM_GATE, &notice);
			}
			else if (continualAnim.handle != -1)
			{
				DALib::Anim->script_start(continualAnim.handle);
				AnimDB::Add(continualAnim.handle);
			}
			break;
		case GATE_ABOUT_TO_CLOSE:
			gateState = GATE_OPEN;
			notice = GATE_NOTICE_OPEN;
			notify(INotify::SYSTEM_GATE, &notice);
			break;
		default:
			break;
		}
	}
	else
	{
		switch (gateState)
		{
		case GATE_OPENING:
		case GATE_OPEN:
			gateState = GATE_ABOUT_TO_CLOSE;
			gateTimer = GATE_CLOSE_DELAY;
			break;
		case GATE_ABOUT_TO_CLOSE:
			if (gateTimer <= 0.0f)
			{
				if (continualAnim.handle != -1)
				{
					DALib::Anim->script_start(continualAnim.handle, Animation::BACKWARDS);
					AnimDB::Add(continualAnim.handle);
				}
				notice = GATE_NOTICE_CLOSING;
				notify(INotify::SYSTEM_GATE, &notice);
				gateState = GATE_CLOSING;
			}
			break;
		case GATE_CLOSING:
			if (DALib::Anim->script_is_done(continualAnim.handle))
			{
				gateState = GATE_CLOSED;
				notice = GATE_NOTICE_CLOSED;
				notify(INotify::SYSTEM_GATE, &notice);
			}
			break;
		default:
			break;
		}
	}
}

// A system gate switches its own state (1 when that changed it, 2 when it
// already was); a trade lane ring answers 1; anything else is CEqObj's.
ObjActivateResult CSolar::activate(bool on, unsigned int index)
{
	if (is_system_gate())
	{
		if (index != 0)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "UHH index not 0");
		}
		const bool changed = on != activated;
		activated = on;
		return static_cast<ObjActivateResult>(changed ? 1 : 2);
	}
	if (is_lane_ring())
	{
		return static_cast<ObjActivateResult>(1);
	}
	return CEqObj::activate(on, index);
}

// A system gate reports its state (and answers it), a trade lane ring
// nothing.
bool CSolar::get_activate_state(std::vector<bool>& states)
{
	if (is_system_gate())
	{
		states.push_back(activated);
		return activated;
	}
	if (is_lane_ring())
	{
		return false;
	}
	return CEqObj::get_activate_state(states);
}

// A looping animation script of the solar's archetype, in front of the list
// (one that is not found is reported and taken out again).
void CSolar::init_continual_anim(const char* name)
{
	animations.push_front(ContinualAnimHandle());
	ContinualAnimHandle& animation = animations.front();
	animation.handle = DALib::Anim->create_script_inst(solararch()->get_script_index(), index, name);
	if (animation.handle == -1)
	{
		animations.pop_front();
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: failed to find animation (%s) in object (%s)\n",
			__FILE__, __LINE__, name, archetype->archID.get_string());
	}
	else
	{
		DALib::Anim->script_start(animation.handle, Animation::LOOP);
		AnimDB::Add(animation.handle);
	}
}

// A trade lane ring's equipment; anything else as any CEqObj's.
CEquip* CSolar::alloc_equip(unsigned short id, Archetype::Equipment* arch, bool temporary)
{
	if (arch->get_class_type() == Archetype::TRADE_LANE_EQUIP)
	{
		return new CETradeLaneEquip(this, id, static_cast<const Archetype::TradeLaneEquip*>(arch), temporary);
	}
	return CEqObj::alloc_equip(id, arch, temporary);
}

// The animations leave AnimDB.
void CSolar::flush_animations()
{
	for (const ContinualAnimHandle& animation : animations)
	{
		if (animation.handle != -1)
		{
			AnimDB::Rem(animation.handle);
		}
	}
	AnimDB::Rem(continualAnim.handle);
	CEqObj::flush_animations();
}

// An [Object] section of a system file: the archetype and the nickname (both
// required; the nickname is also the reputation), the position, orientation
// and spin, the jump destination, the bases, the trade lane, the costume,
// the voice, the animations; the loadout (the archetype's without one) gives
// the equipment. As shipped: an unknown space costume accessory dereferences
// null, and more than eight overrun the costume.
bool CSolar::ReadObj(INI_Reader& ini, Archetype::Solar*& arch, CreateParms& parms)
{
	arch = nullptr;
	ID_String loadout;
	bool destructible_read = false;
	bool atmosphere_read = false;

	while (ini.read_value())
	{
		if (ini.is_value("archetype"))
		{
			const ID_String archetype_name(ini.get_value_string());
			arch = Archetype::GetSolar(Archetype::GetSolarID(archetype_name));
			if (arch == nullptr)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Archetype \"%s\" not found while reading Solar object \"%s\"\n",
					__FILE__, __LINE__, archetype_name.get_string(), parms.nickname.get_string());
				return false;
			}
			arch->get_undamaged_collision_group_list(parms.collisionGroups);
		}
		else if (ini.is_value("nickname"))
		{
			parms.nickname = ini.get_value_string();
			parms.id = parms.nickname.id;
		}
		else if (ini.is_value("pos"))
		{
			parms.position = ini.get_vector();
		}
		else if (ini.is_value("rotate"))
		{
			parms.orientation = EulerMatrix(ini.get_vector());
		}
		else if (ini.is_value("spin"))
		{
			parms.angularVelocity = ini.get_vector();
		}
		else if (ini.is_value("visit"))
		{
			parms.visit = static_cast<unsigned char>(ini.get_value_int(0));
		}
		else if (ini.is_value("parent"))
		{
			parms.parent = ini.get_value_string();
		}
		else if (ini.is_value("goto"))
		{
			parms.destSystem = Universe::get_system_id(ini.get_value_string(0));
			if ((parms.destSystem & 0x3FFFFFFF) == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Jumpgate has invalid destination: %s\n", __FILE__, __LINE__,
					ini.get_value_string(0));
			}
			parms.destGate = ini.get_value_string(1);
		}
		else if (ini.is_value("base"))
		{
			const char* const name = ini.get_value_string();
			parms.base = Universe::get_base_id(name);
			if (parms.base == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not find base %s for solar object.", __FILE__, __LINE__, name);
			}
		}
		else if (ini.is_value("dock_with"))
		{
			const char* const name = ini.get_value_string();
			parms.dockBase = Universe::get_base_id(name);
			if (parms.dockBase == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not find docking target %s for solar object.", __FILE__,
					__LINE__, name);
			}
		}
		else if (ini.is_value("loadout"))
		{
			loadout = ini.get_value_string();
		}
		else if (ini.is_value("atmosphere_range"))
		{
			parms.atmosphereRange = ini.get_value_float(0);
			atmosphere_read = true;
		}
		else if (ini.is_value("anim"))
		{
			parms.animations.push_back(CacheString(ini.get_value_string()));
		}
		else if (ini.is_value("prev_ring"))
		{
			parms.prevRing = CreateID(ini.get_value_ptr());
		}
		else if (ini.is_value("next_ring"))
		{
			parms.nextRing = CreateID(ini.get_value_ptr());
		}
		else if (ini.is_value("tradelane_space_name"))
		{
			parms.tradelaneSpaceName = ini.get_value_int(0);
		}
		else if (ini.is_value("destructible"))
		{
			destructible_read = true;
			parms.destructible = ini.get_value_bool(0);
		}
		else if (ini.is_value("space_costume"))
		{
			const CostumeDescriptions* const costumes = GetCostumeDescriptions();
			if (!ini.is_value_empty(0) && *ini.get_value_string(0) != '\0')
			{
				const bodypart* const head = costumes->find_bodypart(HEAD_PART, ini.get_value_string(0));
				if (head != nullptr)
				{
					parms.costume.head = head->get_name_crc();
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: space costume head %s does not exist\n", __FILE__, __LINE__,
						ini.get_value_string(0));
				}
			}
			if (!ini.is_value_empty(1) && *ini.get_value_string(1) != '\0')
			{
				const bodypart* const body = costumes->find_bodypart(BODY_PART, ini.get_value_string(1));
				if (body != nullptr)
				{
					parms.costume.body = body->get_name_crc();
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: space costume body %s does not exist\n", __FILE__, __LINE__,
						ini.get_value_string(1));
				}
			}
			for (unsigned int i = 2; !ini.is_value_empty(i) && parms.costume.accessories < static_cast<int>(std::size(parms.costume.accessory)); i++)
			{
				const accessory* const found = costumes->find_accessory(ini.get_value_string(i));
				if (found != nullptr)
				{
					parms.costume.accessory[parms.costume.accessories++] = found->get_name_crc();
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: space costume accessory %s does not exist\n", __FILE__, __LINE__,
						ini.get_value_string(i));
				}
			}
			if (parms.costume.body == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: space costume malformed %s", __FILE__, __LINE__,
					ini.get_value_string());
			}
		}
		else if (ini.is_value("voice"))
		{
			parms.voiceID = CreateID(ini.get_value_ptr());
		}
		else if (ini.is_value("comm_appr"))
		{
			GetCostumeDescriptions()->get_costume(ini.get_value_string(), parms.costume);
		}
	}

	if (atmosphere_read && arch != nullptr && arch->solarRadius > parms.atmosphereRange)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Solar with Archetype(%s) is larger than atmosphere %df in INI File(%s)!",
			__FILE__, __LINE__, arch->archID.get_string(), static_cast<int>(parms.atmosphereRange), ini.get_file_name());
	}
	if (arch == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Solar with Nickname(%s) missing archetype in INI File(%s)!",
			__FILE__, __LINE__, parms.nickname.get_string(), ini.get_file_name());
		return false;
	}
	if (parms.nickname.IsEmpty())
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Solar with Archetype(%s) missing nickname in INI File(%s)!",
			__FILE__, __LINE__, arch->archID.get_string(), ini.get_file_name());
		return false;
	}
	parms.vibe = SolarReps::FindSolarRep(parms.nickname);
	if (parms.vibe == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to read reputation information for solar(%s)!",
			__FILE__, __LINE__, parms.nickname.get_string());
		return false;
	}
	if (loadout.IsEmpty())
	{
		loadout = arch->loadoutID;
	}
	if (!loadout.IsEmpty() && loadout.get_id() != 0)
	{
		const Loadout::Map* const map = Loadout::Get(loadout.get_id());
		if (map != nullptr)
		{
			parms.equipment = map->equipment;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s: Unable to find [Loadout] %s.", __FILE__, __LINE__,
				parms.nickname.get_string(), loadout.get_string());
		}
	}
	if (!destructible_read)
	{
		parms.destructible = arch->destructible;
	}
	return true;
}

unsigned char CSolar::GetVisitValue() const
{
	return visitValue;
}

void CSolar::SetVisitValue(unsigned char visit)
{
	visitValue = visit;
}

unsigned int CSolar::get_tradelane_space_name() const
{
	return tradelaneSpaceName;
}

const ID_String& CSolar::GetParentNickname() const
{
	return parentNickname;
}
