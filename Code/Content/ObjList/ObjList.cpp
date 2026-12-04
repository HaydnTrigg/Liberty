#include <stdio.h>

#include <Common/INI_Reader.h>
#include <DACOM/TSmartPointer.h>

#include "ObjList/ObjListInternal.h"

/*
 * ObjList.cpp
 *
 * The directive lists of the NPCs: CreateDirective makes a directive by its
 * type, ReadObjList reads an [ObjList] section (one directive per line, the
 * line's key names its type) into a list the missions and encounters hand to
 * their ships.
 */

namespace
{
	// The [ObjList] keys and the directive types they make.
	struct DirectiveKey
	{
		const char* key;
		int type;
	};

	const DirectiveKey DIRECTIVE_KEYS[] =
	{
		{ "Avoidance", NPC_DIRECTIVE_AVOIDANCE },
		{ "BreakFormation", NPC_DIRECTIVE_BREAK_FORMATION },
		{ "CancelObjective", NPC_DIRECTIVE_CANCEL_OBJECTIVE },
		{ "Delay", NPC_DIRECTIVE_DELAY },
		{ "Idle", NPC_DIRECTIVE_IDLE },
		{ "Dock", NPC_DIRECTIVE_DOCK },
		{ "InstantTradelane", NPC_DIRECTIVE_INSTANT_TRADELANE },
		{ "Follow", NPC_DIRECTIVE_FOLLOW },
		{ "Guide", NPC_DIRECTIVE_GUIDE },
		{ "GuideShip", NPC_DIRECTIVE_GUIDE_SHIP },
		{ "GotoShip", NPC_DIRECTIVE_GOTO_SHIP },
		{ "GotoSpline", NPC_DIRECTIVE_GOTO_SPLINE },
		{ "GotoVec", NPC_DIRECTIVE_GOTO_VEC },
		{ "Face", NPC_DIRECTIVE_FACE },
		{ "Launch", NPC_DIRECTIVE_LAUNCH },
		{ "MakeNewFormation", NPC_DIRECTIVE_MAKE_NEW_FORMATION },
		{ "FollowPlayer", NPC_DIRECTIVE_FOLLOW_PLAYER },
		{ "SetPriority", NPC_DIRECTIVE_SET_PRIORITY },
		{ "SetLifeTime", NPC_DIRECTIVE_SET_LIFE_TIME },
		{ "StayInRange", NPC_DIRECTIVE_STAY_IN_RANGE },
		{ "StayOutOfRange", NPC_DIRECTIVE_STAY_OUT_OF_RANGE },
		{ "Trail", NPC_DIRECTIVE_TRAIL },
		{ "WaitForPlayerManeuver", NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER },
	};
}

bool CreateDirective(int type, void** directive)
{
	NpcDirective* result = nullptr;

	switch (type)
	{
	case NPC_DIRECTIVE_AVOIDANCE:
		result = new NpcAvoidanceDirective;
		break;
	case NPC_DIRECTIVE_DELAY:
		result = new NpcDelayDirective;
		break;
	case NPC_DIRECTIVE_IDLE:
		result = new NpcIdleDirective;
		break;
	case NPC_DIRECTIVE_GOTO_SHIP:
		result = new NpcGotoShipDirective;
		break;
	case NPC_DIRECTIVE_GOTO_SPLINE:
		result = new NpcGotoSplineDirective;
		break;
	case NPC_DIRECTIVE_GOTO_VEC:
		result = new NpcGotoVecDirective;
		break;
	case NPC_DIRECTIVE_TRAIL:
		result = new NpcTrailDirective;
		break;
	case NPC_DIRECTIVE_FOLLOW:
		result = new NpcFollowObjectDirective;
		break;
	case NPC_DIRECTIVE_GUIDE:
		result = new NpcGuideDirective;
		break;
	case NPC_DIRECTIVE_GUIDE_SHIP:
		result = new NpcGuideShipDirective;
		break;
	case NPC_DIRECTIVE_FACE:
		result = new NpcFaceDirective;
		break;
	case NPC_DIRECTIVE_SET_LIFE_TIME:
		result = new NpcSetLifeTimeDirective;
		break;
	case NPC_DIRECTIVE_SET_PRIORITY:
		result = new NpcSetPriorityDirective;
		break;
	case NPC_DIRECTIVE_STAY_IN_RANGE:
		result = new NpcStayInRangeDirective;
		break;
	case NPC_DIRECTIVE_STAY_OUT_OF_RANGE:
		result = new NpcStayOutOfRangeDirective;
		break;
	case NPC_DIRECTIVE_MAKE_NEW_FORMATION:
		result = new NpcMakeNewFormationDirective;
		break;
	case NPC_DIRECTIVE_FOLLOW_PLAYER:
		result = new NpcFollowPlayerDirective;
		break;
	case NPC_DIRECTIVE_BREAK_FORMATION:
		result = new NpcBreakFormationDirective;
		break;
	case NPC_DIRECTIVE_CANCEL_OBJECTIVE:
		result = new NpcCancelObjectiveDirective;
		break;
	case NPC_DIRECTIVE_DOCK:
		result = new NpcDockDirective;
		break;
	case NPC_DIRECTIVE_INSTANT_TRADELANE:
		result = new NpcInstantTradelaneDirective;
		break;
	case NPC_DIRECTIVE_LAUNCH:
		result = new NpcLaunchDirective;
		break;
	case NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER:
		result = new NpcWaitForPlayerManeuverDirective;
		break;
	case NPC_DIRECTIVE_TRACTOR_BEAM:
		result = new NpcTractorBeamDirective;
		break;
	}

	*directive = result;
	return result != nullptr;
}

// "system" lines are skipped, as are lines of unknown keys.
void ReadObjList(INI_Reader& ini, RefList& list, ID_String& nickname)
{
	nickname.id = CreateID("");

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
			continue;
		}

		for (const DirectiveKey& key : DIRECTIVE_KEYS)
		{
			if (ini.is_value(key.key))
			{
				COMPTR<NpcDirective> directive;
				CreateDirective(key.type, directive);
				directive->set_name(ini);
				directive->read(ini);
				list.add(directive);
				break;
			}
		}
	}
}

void NpcDirective::dump(FILE* stream)
{
	if (name.len != 0)
	{
		fprintf(stream, "%s\n", name.data);
	}
}
