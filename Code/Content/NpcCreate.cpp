#include <Common/AIOps.h>
#include <Common/ObjectType.h>
#include <Common/StateGraph.h>

#include "ContentInternal.h"
#include "Directives.h"
#include "MissionBases.h"
#include "SpaceClasses.h"

/*
 * NpcCreate.cpp
 *
 * The NPC ships: what a ship is built from (NpcShipInfo), the ship itself
 * (NpcShip: a directive NPC that creates its space object with
 * pub::SpaceObj::Create and answers the AI's content callbacks - the "bc_"
 * voice lines of the tether and lead events, the flee destinations, the
 * combat states - by telling the controllers with content messages), and the
 * helpers that fill an NpcShipInfo from an [NPCShipArch] record and from a
 * faction.
 */

namespace
{
	// The voice lines of the behaviour events.
	const char* const BEHAVIOR_LINES[12] =
	{
		"bc_enter_dist_follow",
		"bc_exit_dist_follow",
		"bc_enter_near_teth",
		"bc_enter_far_teth",
		"bc_exit_far_teth",
		"bc_goto_pos",
		"bc_goto_flat",
		"bc_goto_neg",
		"bc_follow_pos_app_off",
		"bc_follow_flat",
		"bc_follow_neg",
		"bc_giving_up",
	};

	// The nickname id of a random variant of a behaviour line of the voice (0
	// if the voice has none).
	unsigned int GetBehaviorLine(int line, unsigned int voice)
	{
		TString<64> text;
		if (GetLineVariant(BEHAVIOR_LINES[line], "", voice, text) == 0)
		{
			return pub::GetNicknameId(text);
		}
		return 0;
	}
}

NpcShipInfo::NpcShipInfo() : unknown78(false), loadout(0), position(0.0f, 0.0f, 0.0f), state_graph(-1), voice(0),
	despawn_time(NO_TIME), despawn_timer(NPC_IN_WING), unknown10C(500.0f), dock_index(-1), spawn_object(0), creation_type(2),
	level(0)
{
	orientation.set_identity();
}

NpcShip::NpcShip(const NpcShipInfo* info) : NpcDirectives(info), hailed_by(nullptr), hail_time(-1.0), quiet(false),
	creation_type(info->creation_type), report_countdown(5), despawn_time(info->despawn_time), unknown1C0(info->unknown10C),
	loadout(info->loadout), despawn_timer(info->despawn_timer), unknown5A8(info->unknown78)
{
	// The ship keeps a reference of its own to the reputation instance.
	info->rep->AddRef();

	pub::SpaceObj::ShipInfo ship;
	ship.loadout = info->loadout;
	ship.archID = ship_arch;
	ship.hitPts = info->hit_points;
	ship.system = info->system->get_id();
	ship.position = info->position;
	ship.orientation = info->orientation;
	ship.angularVelocity = ship.velocity = Vector(0.0f, 0.0f, 0.0f);
	ship.controller = controller;
	ship.base = info->base != nullptr ? info->base->base : 0;

	// The cargo pods are freed by the list (an OwnerList).
	for (const std::pair<unsigned int, unsigned int>& good : info->cargo)
	{
		pub::SpaceObj::CargoDesc* cargo = new pub::SpaceObj::CargoDesc;
		cargo->count = good.second;
		cargo->good = good.first;
		ship.cargo.append(cargo);
	}

	ship.costume = info->costume;
	ship.vibe = info->rep->get_rep();
	ship.voiceID = info->voice;
	ship.rank = info->level;
	labels = info->labels;
	creation_type = info->creation_type;
	pub::SpaceObj::Create(id, ship);

	// The info's personality with the faction's scan cargo as the job's
	// wanted goods.
	personality = info->personality;
	personality.job.wanted_good_count = get_faction_list(personality.job.wanted_goods, 16);

	pub::AI::SetPersonalityParams params;
	params.personalityValid = true;
	params.personality = personality;

	int state_graph = info->state_graph;
	if (state_graph == -1)
	{
		state_graph = pub::StateGraph::get_state_graph("NOTHING", static_cast<pub::StateGraph::Type>(0));
	}
	params.stateGraph = state_graph;
	params.contentCallback = this;
	params.directiveCallback = this;
	pub::AI::SubmitState(id, &params);

	set_priority(static_cast<pub::AI::DirectivePriority>(0));
	set_directives(info->directives, static_cast<pub::AI::DirectivePriority>(0));

	if (info->behavior != nullptr)
	{
		if (info->behavior->type == MB_NONE)
		{
			behavior.free();
		}
		else
		{
			info->behavior->owner = this;

			// A ship made at an object starts its behaviour at once only if
			// the object is a gate (it jumps in); one that launches from a
			// base waits for its directives to end.
			bool start = true;
			if (info->spawn_object != 0)
			{
				unsigned int type;
				pub::SpaceObj::GetType(info->spawn_object, type);
				if ((type & OBJ_GATES) == 0)
				{
					start = false;
				}
			}
			set_behavior(*info->behavior, start);
		}
	}

	clear_flee();
}

NpcShip::~NpcShip()
{
	rep->Release();
}

int NpcShip::get_rank() const
{
	float rank;
	pub::Reputation::GetRank(rep->get_rep(), rank);
	return static_cast<int>(rank);
}

pub::AI::Personality* NpcShip::get_personality()
{
	return &personality;
}

bool NpcDirectives::is_space_pop() const
{
	return controller == g_space_pop_controller;
}

void NpcShip::set_flee_position(const Vector& position, const float& distance)
{
	flee_mode = 1;
	flee_position = position;
	flee_distance = distance;
}

void NpcShip::set_flee_object(const unsigned int& object, const float& distance, bool unknown)
{
	flee_object = object;
	flee_distance = distance;
	flee_mode = unknown ? 3 : 2;
}

void NpcShip::set_hailed_by(MPlayer* player)
{
	hail_time = GetGameTime();
	hailed_by = player;
}

void NpcShip::clear_flee()
{
	flee_mode = 0;
	flee_position = Vector(0.0f, 0.0f, 0.0f);
	flee_object = 0;
	flee_distance = 0.0f;
}

NpcRep* NpcShip::get_ship_rep()
{
	return static_cast<NpcRep*>(rep);
}

// The directives first; when they are done the behaviour hears the event.
void NpcShip::directive_event(unsigned int a, unsigned int b)
{
	NpcDirectives::directive_event(a, b);
	if (directives_done() && behavior != nullptr)
	{
		behavior->directive_event(a, b);
	}
}

void NpcShip::set_quiet(bool quiet)
{
	this->quiet = quiet;
	if (quiet)
	{
		NpcShipEvents::instance.cancel(this);
	}
}

bool NpcShip::is_quiet() const
{
	return quiet;
}

void NpcShip::ship_in_sights_event(unsigned int object)
{
	ShipObjectMessage message;
	message.ship = id;
	message.object = object;
	message.system = get_system()->get_id();
	SendContentMessage(g_space_support_id, CONTENT_MSG_INSIGHTS, &message);
}

void NpcShip::combat_drift_event()
{
	ShipSystemMessage message;
	message.ship = id;
	message.system = get_system()->get_id();
	SendContentMessage(g_space_support_id, CONTENT_MSG_COMBAT_DRIFT, &message);
}

void NpcShip::combat_state_notification(CSNType type, unsigned int sender, unsigned int receiver)
{
	CombatStateMessage message;
	message.type = type;
	message.sender = sender;
	message.receiver = receiver;
	message.system = get_system()->get_id();

	// Type 0 is the start of a fight; every other one ends it.
	in_combat = type == static_cast<CSNType>(0);
	SendContentMessage(ALL_OBJECTS, CONTENT_MSG_COMBAT_STATE, &message);
}

// Counts down; at 0 the ship tells its controller the target of its current
// directive (1 for a directive without one).
void NpcShip::report_target()
{
	if (--report_countdown > 0)
	{
		return;
	}

	ShipTargetMessage message;
	message.ship = id;
	message.unknown04 = 0;
	message.target = 1;
	if (!directives.empty())
	{
		NpcDirective* directive = directives.front();
		switch (directive->get_type())
		{
		case NPC_DIRECTIVE_GOTO_SHIP:
		case NPC_DIRECTIVE_GOTO_SPLINE:
		case NPC_DIRECTIVE_GOTO_VEC:
			message.target = static_cast<NpcGotoDirective*>(directive)->target;
			break;

		case NPC_DIRECTIVE_FOLLOW:
			message.target = static_cast<NpcFollowObjectDirective*>(directive)->report;
			break;

		case NPC_DIRECTIVE_GUIDE:
			message.target = static_cast<NpcGuideDirective*>(directive)->report;
			break;

		case NPC_DIRECTIVE_GUIDE_SHIP:
			message.target = static_cast<NpcGuideShipDirective*>(directive)->report;
			break;
		}
	}
	SendContentMessage(get_controller(), CONTENT_MSG_SHIP_TARGET, &message);
}

// The archetypes of the faction's scan cargo (at most 'max').
int NpcShip::get_faction_list(unsigned int* list, int max)
{
	const FactionProps* props = FindFactionProps(rep->get_affiliation());
	if (props == nullptr)
	{
		return 0;
	}
	int count = 0;
	for (VectorSet<ScanCargo>::const_iterator entry = props->scan.cargo.begin(); entry != props->scan.cargo.end(); ++entry)
	{
		if (count >= max)
		{
			break;
		}
		list[count++] = entry->archetype;
	}
	return count;
}

void NpcShip::follow_event(unsigned int, unsigned int, FollowStatusType, float)
{
}

// A voice line for the tether states 1 - 3 (once per change of the status
// the line was last said for), then the content message to the controller.
void NpcShip::tether_object_event(unsigned int ship, unsigned int object, TetherStatusType status, const Vector& position)
{
	if (quiet || NpcShipEvents::instance.last_tether == status)
	{
		return;
	}
	SystemInfo* sys = get_system();
	if (sys == nullptr)
	{
		return;
	}

	unsigned int line = 0;
	unsigned int voice = 0;
	pub::SpaceObj::GetVoiceID(id, voice);
	switch (status)
	{
	case 1:
		line = GetBehaviorLine(2, voice);
		NpcShipEvents::instance.delay(this, 1.0f);
		break;

	case 2:
		line = GetBehaviorLine(3, voice);
		NpcShipEvents::instance.delay(this, 1.0f);
		break;

	case 3:
		line = GetBehaviorLine(4, voice);
		NpcShipEvents::instance.set_report_line(this, line);
		NpcShipEvents::instance.delay_tether(this, object, status, position);
		break;
	}

	if (!IsNullID(line))
	{
		sys->send_comm(id, object, line, 0, 0, nullptr, 0.5f);
	}

	ShipTetherMessage message;
	message.ship = ship;
	message.object = object;
	message.unknown08 = 0;
	message.broken = false;
	SendContentMessage(get_controller(), CONTENT_MSG_SHIP_TETHER, &message);
}

// A voice line for the lead states 1 - 8 (once per change of the status the
// line was last said for; 2 and 7 not straight after each other), then the
// content message to the controller - which is sent in every case.
void NpcShip::lead_object_event(unsigned int ship, unsigned int object, LeadProgressType status, float value,
	const Vector& position)
{
	SystemInfo* sys = get_system();
	if (!quiet && NpcShipEvents::instance.last_lead != status && sys != nullptr)
	{
		unsigned int line = 0;
		unsigned int voice = 0;
		pub::SpaceObj::GetVoiceID(id, voice);

		// The states whose line waits for the event's delay: 3, 6, 7, 8.
		int queued = -1;
		switch (status)
		{
		case 1:
			line = GetBehaviorLine(5, voice);
			NpcShipEvents::instance.delay(this, 1.0f);
			break;

		case 2:
			if (NpcShipEvents::instance.last_lead != 7)
			{
				line = GetBehaviorLine(6, voice);
				NpcShipEvents::instance.delay(this, 1.0f);
			}
			break;

		case 3:
			queued = 7;
			break;

		case 4:
		case 5:
			NpcShipEvents::instance.delay(this, 1.0f);
			break;

		case 6:
			queued = 8;
			break;

		case 7:
			if (NpcShipEvents::instance.last_lead != 2)
			{
				queued = 9;
			}
			break;

		case 8:
			queued = 10;
			break;
		}

		if (queued != -1)
		{
			line = GetBehaviorLine(queued, voice);
			NpcShipEvents::instance.set_report_line(this, line);
			NpcShipEvents::instance.delay_lead(this, object, status, value, position);
		}

		if (!IsNullID(line))
		{
			sys->send_comm(id, object, line, 0, 0, nullptr, 0.5f);
		}
	}

	ShipLeadMessage message;
	message.ship = ship;
	message.object = object;
	message.status = status;
	message.distance = value;
	message.position = position;
	SendContentMessage(get_controller(), CONTENT_MSG_SHIP_LEAD, &message);
}

void NpcShip::destroy()
{
	pub::SpaceObj::Destroy(id, VANISH);
}

// Moves the ship into a system (null: out of the content's systems; its
// controller hears that it left).
void NpcShip::relocate(SystemInfo* sys, const Vector* position, const Matrix* orientation)
{
	if (system != nullptr)
	{
		system->remove_ship(id, false);
	}

	unsigned int system_id = 0;
	if (sys != nullptr)
	{
		system_id = sys->get_id();
	}
	else if (system != nullptr)
	{
		ShipSystemMessage message;
		message.ship = id;
		message.system = system->get_id();
		SendContentMessage(get_controller(), CONTENT_MSG_NPC_SYSTEM_EXIT, &message);
	}

	Vector pos;
	if (position != nullptr)
	{
		pos = *position;
	}
	Matrix orient;
	if (orientation != nullptr)
	{
		orient = *orientation;
	}

	RelocateShip(id, system_id, pos, orient);
	if (sys != nullptr)
	{
		sys->add_ship(this);
	}
	else
	{
		system = nullptr;
	}
}

void NpcShip::scan_state_change(bool scanning)
{
	if (behavior != nullptr)
	{
		behavior->scan_state_change(scanning);
	}
}

// A new behaviour from its description (MB_NONE: none); it starts at once if
// 'start' is set and the ship has no directives.
void NpcShip::set_behavior(MetaBehaviorInfo& info, bool start)
{
	if (behavior != nullptr)
	{
		pub::AI::DirectiveCancelOp cancel;
		submit_directive(&cancel);
		behavior.free();
	}

	if (info.type != MB_NONE)
	{
		CreateMetaBehavior(&info, behavior);
		if (start && directives.empty())
		{
			behavior->apply();
		}
	}
}

// Takes a behaviour ('reset': from its start); null drops the ship's.
void NpcShip::set_behavior(MetaBehavior* new_behavior, bool start, bool reset)
{
	if (new_behavior != nullptr)
	{
		behavior = new_behavior;
		behavior->set_owner(this);
		if (reset)
		{
			behavior->reset();
		}
		if (start && directives.empty())
		{
			behavior->apply();
		}
	}
	else
	{
		if (behavior != nullptr)
		{
			pub::AI::DirectiveCancelOp cancel;
			submit_directive(&cancel);
		}
		behavior.free();
	}
}

// An event for the behaviour (SpaceSupport's messages); a behaviour that is
// done goes.
void NpcShip::update_behavior(unsigned int event, const void* data)
{
	if (behavior != nullptr)
	{
		behavior->handle_event(event, data);
		if (behavior->is_done())
		{
			behavior.free();
		}
	}
}

int NpcShip::get_behavior_type()
{
	if (behavior != nullptr)
	{
		return behavior->get_type();
	}
	return MB_NONE;
}

MetaBehavior* NpcShip::get_behavior()
{
	return behavior;
}

// The AI's creation type of the ship's creation type: 0 -> 2, 2 -> 0, 1 -> 1,
// anything else 3.
pub::AI::ContentCallback::CreationType NpcShip::get_creation_type()
{
	switch (creation_type)
	{
	case 0:
		return static_cast<CreationType>(2);
	case 1:
		return static_cast<CreationType>(1);
	case 2:
		return static_cast<CreationType>(0);
	default:
		return static_cast<CreationType>(3);
	}
}

// Where to flee: the position or object set before, or else where the
// behaviour goes (the ship's current directive becomes a go-to there).
// SpaceSupport hears of every request (the reason as the object).
bool NpcShip::request_flee_destination(unsigned int, FleeReason reason, FleeDestinationType& type, Vector& position,
	unsigned int& object, float& distance)
{
	bool result = false;

	if (flee_mode != 0)
	{
		switch (flee_mode)
		{
		case 1:
			type = static_cast<FleeDestinationType>(3);
			position = flee_position;
			distance = flee_distance;
			result = true;
			break;

		case 2:
			type = static_cast<FleeDestinationType>(1);
			object = flee_object;
			distance = flee_distance;
			result = true;
			break;

		case 3:
			type = static_cast<FleeDestinationType>(2);
			object = flee_object;
			distance = flee_distance;
			result = true;
			break;
		}
	}
	else if (behavior != nullptr)
	{
		int kind = type;
		result = behavior->get_destination(kind, position, object, distance);
		type = static_cast<FleeDestinationType>(kind);
		if (result)
		{
			// As shipped: the target of a destination kind other than 1 - 3
			// is not set.
			Vector target;
			switch (kind)
			{
			case 1:
			case 2:
			{
				Matrix orientation;
				pub::SpaceObj::GetLocation(object, target, orientation);
				break;
			}

			case 3:
				target = position;
				break;
			}

			COMPTR<NpcGotoDirective> directive;
			CreateDirective(NPC_DIRECTIVE_GOTO_VEC, directive);
			directive->set_target(target, distance, -1.0f, 0, false, false);
			current = directive;
		}
	}

	ShipObjectMessage message;
	message.ship = id;
	message.object = reason;
	message.system = get_system()->get_id();
	SendContentMessage(g_space_support_id, CONTENT_MSG_FLEE, &message);
	return result;
}

// An [NPCShipArch] record into a ship's info: its archetype, loadout, state
// graph, level, ship classes (the archetype's and the record's "npc_class")
// and the pilot's personality ('pilot' overrides the record's; 'extra' is the
// job block laid over it).
void ApplyNpcShipArch(NpcShipInfo& info, const NpcShipArch* arch, const ID_String* pilot, const ID_String* extra)
{
	if (arch == nullptr)
	{
		return;
	}

	info.loadout = arch->loadout;
	info.ship_arch = arch->ship_arch;
	GetShipClasses(info.ship_arch, info.members);
	if (info.nickname.len == 0)
	{
		info.nickname = arch->nickname.get_string();
	}
	info.state_graph = arch->state_graph;
	info.members.insert(arch->npc_class.begin(), arch->npc_class.end());

	ID_String job;
	if (extra != nullptr)
	{
		job = *extra;
	}

	if (!arch->pilot.IsEmpty())
	{
		info.pilot = arch->pilot;
		LoadPilot(info.pilot, job, info.personality);
	}

	info.level = arch->level;
	if (pilot != nullptr && !pilot->IsEmpty())
	{
		info.pilot = *pilot;
		LoadPilot(*pilot, job, info.personality);
	}
}

bool SetNpcShipArch(NpcShipInfo& info, const unsigned int& arch, const ID_String* pilot, const ID_String* extra)
{
	const NpcShipArch* record = FindNpcShipArch(arch, g_npc_ship_archs);
	ApplyNpcShipArch(info, record, pilot, extra);
	return record != nullptr;
}

// A costume and a voice of the faction for the gender (1 male, otherwise
// female).
bool PickNpcLooks(unsigned int faction, int gender, NpcShipInfo& info)
{
	const FactionProps* props = FindFactionProps(faction);
	if (props == nullptr)
	{
		return false;
	}
	props->pick_costume(gender, info.costume);
	props->pick_voice(gender != 1 ? VOICE_FEMALE : VOICE_MALE, info.voice);
	return true;
}
