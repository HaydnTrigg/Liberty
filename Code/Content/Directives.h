#pragma once

#ifndef DIRECTIVES_H
#define DIRECTIVES_H

#include <vector>

#include <Common/AIOps.h>
#include <Common/TString.h>

#include "NpcClasses.h"

class INI_Reader;

/*
 * Directives.h
 *
 * The directives of an NPC's directive list that NpcClasses.h does not
 * declare (it has the base NpcDirective and the delay, dock and go-to
 * directives). ObjList.cpp's CreateDirective makes one by its type,
 * ReadObjList by the key of an [ObjList] line ("Avoidance", "Idle",
 * "GotoShip" ...). Each holds the AI operation it submits and, most of them,
 * the nicknames of the objects it needs (looked up in the ship's system when
 * it executes); every one of the types used by the behaviours holds its
 * operation as the member 'op', whose fireWeapons the behaviours set.
 *
 * As shipped, get_type does not always answer the directive's own type:
 * "FollowPlayer" answers 0xF (MakeNewFormation's) and "InstantTradelane" 0x13
 * (Dock's); the code that switches on the type (NpcShip::report_target,
 * NpcDirectives) sees those values.
 */

// Type 0, "Avoidance": sets the avoidance flag of the ship and of the ships of
// its formation.
class NpcAvoidanceDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_AVOIDANCE;
	}

	void set(bool on);

	pub::AI::SetFlagParams params;
};

// Type 2, "Idle".
class NpcIdleDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_IDLE;
	}

	pub::AI::DirectiveIdleOp op;
};

// Type 3, "GotoShip": goes to an object, keeping pace with another.
class NpcGotoShipDirective : public NpcGotoDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_GOTO_SHIP;
	}

	TString<48> target_name;
	TString<48> pace_name;
};

// Type 4, "GotoSpline": goes to a position along a spline, keeping pace with
// an object (its execute is GotoVec's).
class NpcGotoSplineDirective : public NpcGotoDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_GOTO_SPLINE;
	}

	TString<48> pace_name;
};

// Type 5, "GotoVec": goes to a position, keeping pace with an object.
class NpcGotoVecDirective : public NpcGotoDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_GOTO_VEC;
	}

	TString<48> pace_name;
};

// Type 6, "Trail": trails an object.
class NpcTrailDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_TRAIL;
	}

	void set_target(const unsigned int& target, float distance);

	pub::AI::DirectiveTrailOp op;
	TString<48> target_name;
};

// Type 7, "Follow": follows an object. 'report' is the value
// NpcShip::report_target sends for it (1).
class NpcFollowObjectDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_FOLLOW;
	}

	int report;
	TString<48> target_name;
	pub::AI::DirectiveFollowOp op;
};

// Type 8, "Guide": goes somewhere with an object in tow. 'report' is the value
// NpcShip::report_target sends for it (1).
class NpcGuideDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_GUIDE;
	}

	void setup(const unsigned int& guided, const Vector& offset, const Vector& position, float range, bool no_cruise,
		bool cruise, bool lead, bool keep_moving);

	pub::AI::DirectiveGuideOp op;
	int report;
	TString<48> object_name;					// the guided object
};

// Type 9, "GuideShip": the guide directive towards an object.
class NpcGuideShipDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_GUIDE_SHIP;
	}

	pub::AI::DirectiveGuideOp op;
	int report;
	TString<48> object_name;					// the object to go to
	TString<48> guided_name;					// the guided object
};

// Type 0xA, "Face".
class NpcFaceDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_FACE;
	}

	pub::AI::DirectiveFaceOp op;
	TString<48> target_name;
};

// Type 0xB, "SetLifeTime": the ship's life time in seconds.
class NpcSetLifeTimeDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_SET_LIFE_TIME;
	}

	int life_time;
};

// Type 0xC, "SetPriority": the priority of the ship's directives.
class NpcSetPriorityDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_SET_PRIORITY;
	}

	pub::AI::DirectivePriority priority;
};

// Type 0xD, "StayInRange": keeps the ship (and its formation) in a zone
// around a position or an object.
class NpcStayInRangeDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_STAY_IN_RANGE;
	}

	void set_target(const Vector& position, float range);

	pub::AI::SetZoneBehaviorParams params;
	TString<48> target_name;
};

// Type 0xE, "StayOutOfRange": keeps the ship out of such a zone.
class NpcStayOutOfRangeDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_STAY_OUT_OF_RANGE;
	}

	pub::AI::SetZoneBehaviorParams params;
	TString<48> target_name;
};

// Type 0xF, "MakeNewFormation": a formation (missions\formations.ini) and its
// members by nickname; "ADD_FOLLOWERS" adds the followers of the ship.
class NpcMakeNewFormationDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_MAKE_NEW_FORMATION;
	}

	const Formation* formation;
	std::vector<TString<48>> members;
	bool add_followers;
};

// Type 0x10, "FollowPlayer": the ship joins the player's formation.
class NpcFollowPlayerDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	// As shipped: MakeNewFormation's type (see above).
	virtual int get_type()
	{
		return NPC_DIRECTIVE_MAKE_NEW_FORMATION;
	}

	const Formation* formation;
	std::vector<TString<48>> members;
};

// Type 0x11, "BreakFormation".
class NpcBreakFormationDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_BREAK_FORMATION;
	}
};

// Type 0x12, "CancelObjective".
class NpcCancelObjectiveDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_CANCEL_OBJECTIVE;
	}
};

// Type 0x14, "InstantTradelane": the ship is put into a trade lane at once.
class NpcInstantTradelaneDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	// As shipped: Dock's type (see above).
	virtual int get_type()
	{
		return NPC_DIRECTIVE_DOCK;
	}

	// The ring, how far before it the ship was put (go_tradelane's position),
	// the next ring.
	void set_target(const unsigned int& target, float position, const unsigned int& ring);

	pub::AI::DirectiveInstantTradelaneOp op;
};

// Type 0x15, "Launch": the ship launches from an object.
class NpcLaunchDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_LAUNCH;
	}

	void set_target(const unsigned int& target, int index, unsigned int terminal);

	pub::AI::DirectiveLaunchOp op;
};

// Type 0x16, "WaitForPlayerManeuver": waits until the player flies a
// manoeuvre (a behaviour name; 'maneuver' holds the text op.maneuver points
// to).
class NpcWaitForPlayerManeuverDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER;
	}

	pub::AI::DirectiveWaitForPlayerManeuverOp op;
	char maneuver[32];
};

// Type 0x19 (no [ObjList] key): a tractor beam directive.
class NpcTractorBeamDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_TRACTOR_BEAM;
	}

	void set_target(unsigned int target, bool unknown10);

	pub::AI::DirectiveTractorBeamOp op;
};

#endif // DIRECTIVES_H
