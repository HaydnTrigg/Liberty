#include <string.h>

#include <Common/BehaviorTypes.h>
#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ObjList/ObjListInternal.h"
#include "PlayerClasses.h"

/*
 * MoveDirectives.cpp
 *
 * The directives that hand the NPC's AI one operation: go to an object or a
 * position (GotoShip, GotoVec, GotoSpline), guide an object (Guide,
 * GuideShip), follow or trail an object, face something, dock, enter a trade
 * lane, launch, wait (Delay, Idle, WaitForPlayerManeuver) and the tractor
 * beam. An execute that does not find a named object in the NPC's system
 * moves on to the next directive.
 *
 * As shipped, most readers take whole numbers for positions, ranges and
 * distances (the value is read as an int and converted).
 */

namespace
{

	// The follow distance of a "Follow" line that gives -1.
	const float DEFAULT_FOLLOW_DISTANCE = 2500.0f;

	// A launch type of a "Launch" line (the dock point types).
	struct LaunchType
	{
		const char* name;
		unsigned int type;
	};

	const LaunchType LAUNCH_TYPES[] =
	{
		{ "NONE", 0 },
		{ "BERTH", 1 },
		{ "PAD", 2 },
		{ "MOOR_SMALL", 3 },
		{ "MOOR_MEDIUM", 4 },
		{ "MOOR_LARGE", 5 },
		{ "RING", 6 },
		{ "JUMP_GATE", 7 },
	};

	// The pace object and its ranges of a go-to line from value 'first' on:
	// "pace object, min range, max range, [speed ratio], [report value]".
	void ReadGotoPace(INI_Reader& ini, unsigned int first, TString<48>& pace_name, pub::AI::DirectiveGotoOp& op,
		int& report)
	{
		if (ini.is_value_empty(first))
		{
			return;
		}

		pace_name = ini.get_value_string(first);
		op.paceNearDistance = static_cast<float>(ini.get_value_int(first + 1));
		op.paceFarDistance = static_cast<float>(ini.get_value_int(first + 2));
		if (!ini.is_value_empty(first + 3))
		{
			op.paceSpeedRatio = ini.get_value_float(first + 3);
		}
		if (!ini.is_value_empty(first + 4))
		{
			report = ini.get_value_int(first + 4);
		}
	}

	// The optional guide values of a "Guide" / "GuideShip" line from value
	// 'first' on, and the report value after them.
	void ReadGuideOptions(INI_Reader& ini, unsigned int first, pub::AI::DirectiveGuideOp& op, int& report)
	{
		if (!ini.is_value_empty(first))
		{
			op.lead = ini.get_value_bool(first);
		}
		if (!ini.is_value_empty(first + 1))
		{
			op.unknownAC = ini.get_value_int(first + 1);
		}
		if (!ini.is_value_empty(first + 2))
		{
			op.period = ini.get_value_float(first + 2);
		}
		if (!ini.is_value_empty(first + 3))
		{
			op.maxClosing = ini.get_value_float(first + 3);
		}
		if (!ini.is_value_empty(first + 4))
		{
			op.minClosing = ini.get_value_float(first + 4);
		}
		if (!ini.is_value_empty(first + 5))
		{
			op.maxAngle = ini.get_value_float(first + 5);
		}
		if (!ini.is_value_empty(first + 6))
		{
			report = ini.get_value_int(first + 6);
		}
	}

	// The go-to directives with a position: the pace object is looked up, then
	// the operation is submitted.
	bool ExecuteGotoPosition(NpcDirectives* npc, const TString<48>& pace_name, pub::AI::DirectiveGotoOp& op)
	{
		if (IsNamedObjectMissing(npc, pace_name, op.paceObject))
		{
			npc->next_directive();
			return true;
		}

		SetDefaultPriority(op, npc);
		DelayShipEvents(npc);
		return npc->submit_directive(&op);
	}
}

void ReadGotoKind(const char* kind, pub::AI::DirectiveGotoOp& op)
{
	if (_stricmp(kind, "goto_no_cruise") == 0)
	{
		op.noCruise = true;
	}
	else if (_stricmp(kind, "goto_cruise") == 0)
	{
		op.forceCruise = true;
	}
}

// ---- Go to --------------------------------------------------------------

void NpcGotoDirective::set_target(const unsigned int& target, float range, float thrust)
{
	op.gotoType = 0;
	op.target = target;
	op.range = range;
	op.keepMoving = false;
	op.thrust = thrust;
}

void NpcGotoDirective::set_target(const Vector& position, float range, float thrust, unsigned int pace, bool no_cruise,
	bool cruise)
{
	op.gotoType = 1;
	op.position = position;
	op.range = range;
	op.thrust = thrust;
	op.keepMoving = false;
	if (!IsNullID(pace))
	{
		op.paceObject = pace;
	}
	op.noCruise = no_cruise;
	op.forceCruise = cruise;
}

bool NpcGotoShipDirective::execute(NpcDirectives* npc)
{
	if (IsNamedObjectMissing(npc, target_name, op.target) || IsNamedObjectMissing(npc, pace_name, op.paceObject))
	{
		npc->next_directive();
		return true;
	}

	SetDefaultPriority(op, npc);
	DelayShipEvents(npc);
	return npc->submit_directive(&op);
}

// "GotoShip = goto | goto_no_cruise | goto_cruise, object, range, true / false,
// [thrust], [pace object, min range, max range, [speed ratio], [report value]]"
void NpcGotoShipDirective::read(INI_Reader& ini)
{
	target = 1;
	ReadGotoKind(ini.get_value_string(0), op);

	op.gotoType = 0;
	target_name = ini.get_value_string(1);
	op.range = ini.get_value_float(2);
	op.keepMoving = _stricmp(ini.get_value_string(3), "true") == 0;
	if (!ini.is_value_empty(4))
	{
		op.thrust = static_cast<float>(ini.get_value_int(4));
	}
	ReadGotoPace(ini, 5, pace_name, op, target);
}

bool NpcGotoVecDirective::execute(NpcDirectives* npc)
{
	return ExecuteGotoPosition(npc, pace_name, op);
}

// "GotoVec = goto | goto_no_cruise | goto_cruise, x, y, z, range, keepMoving,
// [thrust], [pace object, min range, max range, [speed ratio], [report
// value]]"
void NpcGotoVecDirective::read(INI_Reader& ini)
{
	target = 1;
	ReadGotoKind(ini.get_value_string(0), op);

	op.gotoType = 1;
	op.position.x = static_cast<float>(ini.get_value_int(1));
	op.position.y = static_cast<float>(ini.get_value_int(2));
	op.position.z = static_cast<float>(ini.get_value_int(3));
	op.range = static_cast<float>(ini.get_value_int(4));
	op.keepMoving = ini.get_value_bool(5);
	if (!ini.is_value_empty(6))
	{
		op.thrust = static_cast<float>(ini.get_value_int(6));
	}
	ReadGotoPace(ini, 7, pace_name, op, target);
}

bool NpcGotoSplineDirective::execute(NpcDirectives* npc)
{
	return ExecuteGotoPosition(npc, pace_name, op);
}

// "GotoSpline = goto | goto_no_cruise | goto_cruise, four points (x, y, z),
// range, keepMoving, [thrust], [pace object, min range, max range, [speed
// ratio], [report value]]". The points are stored as the spline's points 2,
// 0, 1, 3.
void NpcGotoSplineDirective::read(INI_Reader& ini)
{
	target = 1;
	ReadGotoKind(ini.get_value_string(0), op);

	op.gotoType = 2;
	op.spline.points[2] = Vector(ini.get_value_float(1), ini.get_value_float(2), ini.get_value_float(3));
	op.spline.points[0] = Vector(ini.get_value_float(4), ini.get_value_float(5), ini.get_value_float(6));
	op.spline.points[1] = Vector(ini.get_value_float(7), ini.get_value_float(8), ini.get_value_float(9));
	op.spline.points[3] = Vector(ini.get_value_float(10), ini.get_value_float(11), ini.get_value_float(12));
	op.range = ini.get_value_float(13);
	op.keepMoving = ini.get_value_bool(14);
	if (!ini.is_value_empty(15))
	{
		op.thrust = static_cast<float>(ini.get_value_int(15));
	}
	ReadGotoPace(ini, 16, pace_name, op, target);
}

// ---- Guide --------------------------------------------------------------

bool NpcGuideDirective::execute(NpcDirectives* npc)
{
	if (IsNamedObjectMissing(npc, object_name, op.gotoOp.paceObject))
	{
		npc->next_directive();
		return true;
	}

	op.followOp.target = op.gotoOp.paceObject;
	SetDefaultPriority(op, npc);
	DelayShipEvents(npc);
	return npc->submit_directive(&op);
}

void NpcGuideDirective::setup(const unsigned int& guided, const Vector& offset, const Vector& position, float range,
	bool no_cruise, bool cruise, bool lead, bool keep_moving)
{
	op.gotoOp.gotoType = 1;
	op.gotoOp.position = position;
	op.gotoOp.range = range;
	op.gotoOp.keepMoving = keep_moving;
	op.gotoOp.paceObject = guided;
	op.gotoOp.noCruise = no_cruise;
	op.gotoOp.forceCruise = cruise;
	op.gotoOp.paceNearDistance = 200.0f;
	op.gotoOp.paceFarDistance = 500.0f;
	op.followOp.target = guided;
	op.followOp.offset = offset;
	op.lead = lead;
}

// "Guide = guided object, offset x, y, z, goto | goto_no_cruise | goto_cruise,
// x, y, z, range, keepMoving, thrust, min range, max range, [lead],
// [unknownAC], [period], [maxClosing], [minClosing], [maxAngle], [report
// value]"
void NpcGuideDirective::read(INI_Reader& ini)
{
	report = 1;
	object_name = ini.get_value_string(0);
	op.followOp.offset.x = static_cast<float>(ini.get_value_int(1));
	op.followOp.offset.y = static_cast<float>(ini.get_value_int(2));
	op.followOp.offset.z = static_cast<float>(ini.get_value_int(3));
	op.gotoOp.gotoType = 1;
	ReadGotoKind(ini.get_value_string(4), op.gotoOp);

	op.gotoOp.position.x = static_cast<float>(ini.get_value_int(5));
	op.gotoOp.position.y = static_cast<float>(ini.get_value_int(6));
	op.gotoOp.position.z = static_cast<float>(ini.get_value_int(7));
	op.gotoOp.range = static_cast<float>(ini.get_value_int(8));
	op.gotoOp.keepMoving = ini.get_value_bool(9);
	op.gotoOp.thrust = static_cast<float>(ini.get_value_int(10));
	op.gotoOp.paceNearDistance = static_cast<float>(ini.get_value_int(11));
	op.gotoOp.paceFarDistance = static_cast<float>(ini.get_value_int(12));
	ReadGuideOptions(ini, 13, op, report);
}

// Guides the guided object to the object to go to.
bool NpcGuideShipDirective::execute(NpcDirectives* npc)
{
	op.gotoOp.paceObject = FindDirectiveObject(npc, guided_name);
	if (IsNullID(op.gotoOp.paceObject) || IsNullID(op.gotoOp.target = FindDirectiveObject(npc, object_name)))
	{
		npc->next_directive();
		return true;
	}

	op.followOp.target = op.gotoOp.paceObject;
	SetDefaultPriority(op, npc);
	DelayShipEvents(npc);
	return npc->submit_directive(&op);
}

// "GuideShip = guided object, offset x, y, z, goto | goto_no_cruise |
// goto_cruise, object to go to, range, keepMoving, thrust, min range, max
// range, [lead], [unknownAC], [period], [maxClosing], [minClosing],
// [maxAngle], [report value]"
void NpcGuideShipDirective::read(INI_Reader& ini)
{
	report = 1;
	guided_name = ini.get_value_string(0);
	op.followOp.offset.x = static_cast<float>(ini.get_value_int(1));
	op.followOp.offset.y = static_cast<float>(ini.get_value_int(2));
	op.followOp.offset.z = static_cast<float>(ini.get_value_int(3));
	op.gotoOp.gotoType = 0;
	ReadGotoKind(ini.get_value_string(4), op.gotoOp);

	object_name = ini.get_value_string(5);
	op.gotoOp.range = static_cast<float>(ini.get_value_int(6));
	op.gotoOp.keepMoving = ini.get_value_bool(7);
	op.gotoOp.thrust = static_cast<float>(ini.get_value_int(8));
	op.gotoOp.paceNearDistance = static_cast<float>(ini.get_value_int(9));
	op.gotoOp.paceFarDistance = static_cast<float>(ini.get_value_int(10));
	ReadGuideOptions(ini, 11, op, report);
}

// ---- Follow, trail, face ------------------------------------------------

bool NpcFollowObjectDirective::execute(NpcDirectives* npc)
{
	if (IsNamedObjectMissing(npc, target_name, op.target))
	{
		npc->next_directive();
		return true;
	}

	SetDefaultPriority(op, npc);
	DelayShipEvents(npc);
	return npc->submit_directive(&op);
}

// "Follow = object, distance (-1: the default), [offset x, y, z], [maxRange]"
void NpcFollowObjectDirective::read(INI_Reader& ini)
{
	report = 1;
	target_name = ini.get_value_string(0);
	op.distance = static_cast<float>(ini.get_value_int(1));
	if (op.distance == -1.0f)
	{
		op.distance = DEFAULT_FOLLOW_DISTANCE;
	}

	if (!ini.is_value_empty(2))
	{
		op.offset.x = static_cast<float>(ini.get_value_int(2));
		op.offset.y = static_cast<float>(ini.get_value_int(3));
		op.offset.z = static_cast<float>(ini.get_value_int(4));
	}
	if (!ini.is_value_empty(5))
	{
		op.maxRange = static_cast<float>(ini.get_value_int(5));
	}
}

bool NpcTrailDirective::execute(NpcDirectives* npc)
{
	if (IsNamedObjectMissing(npc, target_name, op.target))
	{
		npc->next_directive();
		return true;
	}

	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

void NpcTrailDirective::set_target(const unsigned int& target, float distance)
{
	op.target = target;
	op.distance = distance;
}

// "Trail = object, distance"
void NpcTrailDirective::read(INI_Reader& ini)
{
	target_name = ini.get_value_string(0);
	op.distance = static_cast<float>(ini.get_value_int(1));
}

bool NpcFaceDirective::execute(NpcDirectives* npc)
{
	if (op.faceType == 1 && IsNamedObjectMissing(npc, target_name, op.target))
	{
		npc->next_directive();
		return true;
	}

	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

// "Face = OBJECT, object, [engineKill]" or "Face = POINT, x, y, z,
// [engineKill]"
void NpcFaceDirective::read(INI_Reader& ini)
{
	if (_stricmp(ini.get_value_string(0), "OBJECT") == 0)
	{
		op.faceType = 1;
	}
	else if (_stricmp(ini.get_value_string(0), "POINT") == 0)
	{
		op.faceType = 2;
	}

	if (op.faceType == 1)
	{
		target_name = ini.get_value_string(1);
		if (!ini.is_value_empty(2))
		{
			op.engineKill = ini.get_value_bool(2);
		}
	}
	else if (op.faceType == 2)
	{
		op.position = Vector(ini.get_value_float(1), ini.get_value_float(2), ini.get_value_float(3));
		if (!ini.is_value_empty(4))
		{
			op.engineKill = ini.get_value_bool(4);
		}
	}
}

// ---- Dock, trade lane, launch -------------------------------------------

bool NpcDockDirective::execute(NpcDirectives* npc)
{
	if (IsNamedObjectMissing(npc, pace_name, op.paceObject))
	{
		npc->next_directive();
		return true;
	}

	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

void NpcDockDirective::set_target(const unsigned int& target, const unsigned int& index)
{
	op.target = target;
	op.directionRing = index;
}

// "Dock = object, [object 2 | NONE, [pace object, min range, max range]]"
void NpcDockDirective::read(INI_Reader& ini)
{
	op.target = pub::GetNicknameId(ini.get_value_string(0));

	if (ini.is_value_empty(1))
	{
		op.directionRing = 0;
		return;
	}

	if (_stricmp(ini.get_value_string(1), "NONE") == 0)
	{
		op.directionRing = 0;
	}
	else
	{
		op.directionRing = pub::GetNicknameId(ini.get_value_string(1));
	}

	if (!ini.is_value_empty(2))
	{
		pace_name = ini.get_value_string(2);
		op.paceNearDistance = static_cast<float>(ini.get_value_int(3));
		op.paceFarDistance = static_cast<float>(ini.get_value_int(4));
	}
}

bool NpcInstantTradelaneDirective::execute(NpcDirectives* npc)
{
	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

void NpcInstantTradelaneDirective::set_target(const unsigned int& target, float position, const unsigned int& ring)
{
	op.target = target;
	op.nextRing = ring;
	op.position = position;
}

// "InstantTradelane = ring, [next ring]"
void NpcInstantTradelaneDirective::read(INI_Reader& ini)
{
	op.target = pub::GetNicknameId(ini.get_value_string(0));

	if (!ini.is_value_empty(1))
	{
		op.nextRing = pub::GetNicknameId(ini.get_value_string(1));
	}
	else
	{
		op.nextRing = 0;
	}
}

// Without a target and launch point of its own the ship launches from its
// dock reservation (none: false, the directive waits). Its lights go off.
bool NpcLaunchDirective::execute(NpcDirectives* npc)
{
	if (op.index == -1 || op.target == 0)
	{
		if (!FindDockReservation(npc->get_id(), op.target, reinterpret_cast<unsigned int&>(op.index), &op.terminal))
		{
			return false;
		}
	}

	SetDefaultPriority(op, npc);
	SetShipLights(npc->get_id(), false, false, nullptr);
	return npc->submit_directive(&op);
}

void NpcLaunchDirective::set_target(const unsigned int& target, int index, unsigned int terminal)
{
	op.target = target;
	op.index = index;
	op.terminal = terminal;
}

// "Launch = object, index, NONE | BERTH | PAD | MOOR_SMALL | MOOR_MEDIUM |
// MOOR_LARGE | RING | JUMP_GATE" (another word leaves the type as it is)
void NpcLaunchDirective::read(INI_Reader& ini)
{
	op.target = pub::GetNicknameId(ini.get_value_string(0));
	op.index = ini.get_value_int(1);

	const char* type = ini.get_value_string(2);
	for (const LaunchType& launch : LAUNCH_TYPES)
	{
		if (_stricmp(type, launch.name) == 0)
		{
			op.terminal = launch.type;
			break;
		}
	}
}

// ---- Waiting ------------------------------------------------------------

bool NpcDelayDirective::execute(NpcDirectives* npc)
{
	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

void NpcDelayDirective::set_delay(float delay)
{
	op.time = delay;
}

// "Delay = seconds"
void NpcDelayDirective::read(INI_Reader& ini)
{
	op.time = ini.get_value_float(0);
}

bool NpcIdleDirective::execute(NpcDirectives* npc)
{
	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

// Done when the player's ship flies in formation in the NPC's group; without
// a player ship in the system the directive waits (true, nothing submitted).
bool NpcWaitForPlayerManeuverDirective::execute(NpcDirectives* npc)
{
	const unsigned int player = FindDirectiveObject(npc, PLAYER_NICKNAME);
	if (player == 0)
	{
		return true;
	}

	if (pub::AI::get_behavior_id(player) == BEHAVIOR_FORMATION)
	{
		PlayerShip* ship = FindPlayerByShip(player)->get_ship();
		if (ship != nullptr && npc->leader == ship->leader)
		{
			npc->next_directive();
			return true;
		}
	}

	SetDefaultPriority(op, npc);
	return npc->submit_directive(&op);
}

// "WaitForPlayerManeuver = maneuver"
void NpcWaitForPlayerManeuverDirective::read(INI_Reader& ini)
{
	strncpy(maneuver, ini.get_value_string(0), sizeof(maneuver) - 1);
	maneuver[sizeof(maneuver) - 1] = '\0';
	op.maneuver = maneuver;
}

bool NpcTractorBeamDirective::execute(NpcDirectives* npc)
{
	return npc->submit_directive(&op);
}

void NpcTractorBeamDirective::set_target(unsigned int target, bool unknown10)
{
	op.target = target;
	op.unknown10 = unknown10;
}
