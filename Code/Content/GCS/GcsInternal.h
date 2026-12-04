#pragma once

#ifndef GCSINTERNAL_H
#define GCSINTERNAL_H

#include <vector>

#include <Common/TString.h>

#include "ContentInternal.h"
#include "GcsClasses.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * GcsInternal.h
 *
 * What the files of the comm lines (GCS\*.cpp) share and nothing else uses:
 * the concrete lines, the pieces they are built from (call signs, message
 * id prefixes, numbers), the events and sequences the manager builds, and
 * the history that limits how often a kind of line is said.
 *
 * A line asks the voice of its sender whether it has the role of the line
 * (VoiceFlag); without it the line is not sent (its system is cleared). Its
 * voice lines are "gcs_*" nicknames; most of them come in variants picked by
 * GetLineVariant. A sequence adds a line only when it can be sent; otherwise
 * it deletes the line and clears its own system, which makes the sequence
 * invalid (the manager then drops it).
 */

// ---- Building a line ----------------------------------------------------

// The comm text of a line of n voice lines is GCS_TEXT_BASE + n (the
// resources 19001 - 19011).
const unsigned int GCS_TEXT_BASE = 19000;

// Reads the sender's voice into the line; false (and the line is not sent)
// if the voice does not have the role 'flags'.
bool UseSenderVoice(GcsLine& line, unsigned int flags);

// Sets the text of a line of 'count' voice lines and makes room for them.
void BeginLine(GcsLine& line, int count);

// A line of the one voice line 'name' (its variant), if the sender's voice
// has the role 'flags'.
void AddSingleLine(GcsLine& line, unsigned int flags, const char* name);

// A line with a single variant still draws a random number for its choice,
// as shipped (the random sequence is shared with the rest of the game).
inline void DrawSingleVariant()
{
	rand();
}

// ---- The pieces of the lines --------------------------------------------

// The parts of a ship's call sign GetCallSignLine builds.
enum CallSignPart
{
	CALLSIGN_KIND = 0,					// "trader(s)" / "patrol(lers)", legal or illegal (NPC traders and patrols)
	CALLSIGN_DESIGNATION = 1,			// the formation designation
	CALLSIGN_WING = 2,					// the wing number (a player's: client 1 - 20)
	CALLSIGN_NUMBER = 3,				// the number in the wing, "gcs_misc_number_<n>-"
};

// A part of the call sign of a ship (an NPC ship or a player's); empty if
// the ship has none. 'suffix' is added to the wing number.
TString<64> GetCallSignLine(int part, NpcDirectives* ship, const char* suffix);

// The voice lines of a number, the first digit first
// ("gcs_misc_number_<d>"; the suffix goes to the last digit).
void GetNumberLines(int number, const char* suffix, std::vector<TString<64>>& lines);

// The message id prefix of a base / a faction: 0, or -4 if it has none.
int GetBasePrefix(unsigned int base, TString<64>& prefix);
int GetFactionPrefix(unsigned int faction, TString<64>& prefix);

// "<faction>_short": the prefix of the NPC's faction
// ("gcs_refer_faction_player" if it has none).
TString<64> GetFactionLine(ObjDistance* npc);

// "<prefix>-": where a ship goes - the base of a dock object, or the system
// behind a jump gate / hole; empty for anything else.
TString<64> GetDestinationLine(unsigned int object);

// The message id prefixes of an NPC ship's archetype, of a system ("<prefix>-")
// and of a good.
TString<64> GetShipLine(NpcDirectives* npc);
TString<64> GetSystemLine(unsigned int system);
TString<64> GetGoodLine(unsigned int good);

// "<line>_p" (plural) or "<line>_s" (singular), then the suffix.
TString<64> NumberLine(const char* line, bool plural, const char* suffix);

// "gcs_misc_number_<n><suffix>".
TString<64> NumberText(int number, const char* suffix);

// "gcs_dockrequest_to<dock|moor|land><suffix>" (dock types 1 dock, 3 - 5
// moor, 6 land; empty for the others).
TString<64> DockTypeLine(int dock_type, const char* suffix);

// A variant of "gcs_docklaunch_clear_<berth|moor|ring>" (the dock types as
// DockTypeLine).
TString<64> DockClearLine(int dock_type, unsigned int voice);

// A variant of why a ship flees: 0 too tough, 2 damaged, 3 no weapons,
// anything else "other".
TString<64> FleeReasonLine(int reason, unsigned int voice);

// A variant of "gcs_fidget_saystatus_damage<large|medium|small|none>" by the
// relative health of the ship (below 0.3, 0.75, 1).
TString<64> HealthLine(unsigned int ship, unsigned int voice);

// Whether the NPC flies in a group: its group has more ships than itself.
inline bool InGroup(NpcDirectives* npc)
{
	std::vector<NpcDirectives*> group;
	CollectFollowers(group, npc->get_leader_id());
	return group.size() > 1;
}

// Whether the NPC speaks for itself and its group at a station's phantom, a
// trade lane or a jump gate: it leads its formation or flies in none.
inline bool IsFormationLeader(NpcDirectives* npc)
{
	return npc->formation_position == 0 || npc->leader == -1;
}

// Whether the NPC is the one of its group that talks (its id is a multiple
// of 5).
inline bool IsTalker(NpcDirectives* npc)
{
	return npc->get_id() % 5 == 0;
}

// The route of an NPC ship's behaviour: its home and its destination.
void GetRoute(NpcShip* npc, unsigned int& home, unsigned int& destination);

// The waypoints a patrol has left to fly. As shipped the behaviour is asked
// through TradeBehavior's slot of the carried good, which PatrolBehavior
// answers with the waypoints left.
int GetWaypointsLeft(NpcShip* npc);

// ---- The lines ----------------------------------------------------------

#define GCS_LINE(Name) \
	class Name : public GcsLine \
	{ \
	public: \
		Name(SystemInfo* sys, unsigned int from, unsigned int to); \
	}

// The dock requests and their answers, the jump gates and trade lanes
// (DockLines.cpp).
class GcsDockRequest : public GcsLine		// "this is <faction> <call sign> to <base>, request docking"
{
public:
	GcsDockRequest(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type);
};

GCS_LINE(GcsDockHostile);					// the answer to a hostile ship's request

class GcsDockGranted : public GcsLine		// docking granted: on a planet, or at the ring / berth 'number'
{
public:
	GcsDockGranted(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type, int number);
};

GCS_LINE(GcsDockStandby);					// "stand by, docking is delayed, you will be cleared"

class GcsDockDenied : public GcsLine		// "your request to <dock> - denied, no fit"
{
public:
	GcsDockDenied(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type);
};

class GcsDockCleared : public GcsLine		// "<faction> <call sign>, now cleared to <dock>"
{
public:
	GcsDockCleared(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type);
};

class GcsJumpGateOpen : public GcsLine		// "jump gate open, going to <system>"
{
public:
	GcsJumpGateOpen(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int destination);
};

class GcsJumpGateDelayed : public GcsLine	// "the jump gate is delayed - <system>"
{
public:
	GcsJumpGateDelayed(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int destination);
};

GCS_LINE(GcsJumpGateReady);					// "the jump gate opens after the delay"
GCS_LINE(GcsTradeLaneStart);				// "trade lane start"
GCS_LINE(GcsTradeLaneStop);					// "this is our stop - thanks for the help"

class GcsDockLaunch : public GcsLine		// "<call sign>, this is <base>, clear of the <berth>, good luck"
{
public:
	GcsDockLaunch(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type);
};

// The dock hail of a patrol and the answers (DockLines.cpp).
class GcsDockHail : public GcsLine			// no permission for a hostile ship, the others are asked for their id
{
public:
	GcsDockHail(SystemInfo* sys, unsigned int from, unsigned int to, float attitude);
};

GCS_LINE(GcsDockHailReceived);				// "transmission received - <call sign>, where are you headed?"
GCS_LINE(GcsDockHailAnswer);				// "this is <call sign>, submitting data"
GCS_LINE(GcsDockHailAngry);					// the hailed ship's angry answer
GCS_LINE(GcsGoingTo);						// "we are / I am going to <destination>"
GCS_LINE(GcsPatrolHome);					// "we are / I am out of <home>"
GCS_LINE(GcsPatrolWaypoints);				// "patrol finished" / "we have <n> more waypoints to go"
GCS_LINE(GcsTradeCargo);					// "carrying <good> to ..." / "want to get <good> from ..."
GCS_LINE(GcsTradeHome);						// "we are / I am out of <home>"

// The combat lines (CombatLines.cpp). Some are said to everyone: their
// receiver is 0 whatever 'to' is.
GCS_LINE(GcsCombatDeathSympathy);			// to everyone
GCS_LINE(GcsCombatTakingLead);				// "this is <call sign>, taking the lead", to everyone
GCS_LINE(GcsCombatScream);
GCS_LINE(GcsCombatBrag);

class GcsCombatTakingDamage : public GcsLine	// the worst variant below 0.49 of the health
{
public:
	GcsCombatTakingDamage(SystemInfo* sys, unsigned int from, unsigned int to, float health);
};

class GcsCombatInflictingDamage : public GcsLine	// the worst variant below 0.33
{
public:
	GcsCombatInflictingDamage(SystemInfo* sys, unsigned int from, unsigned int to, float health);
};

GCS_LINE(GcsCombatInsights);
GCS_LINE(GcsCombatHasInsights);
GCS_LINE(GcsCombatRejoiningForm);
GCS_LINE(GcsCombatDisengage);				// "disengage - all clear"
GCS_LINE(GcsCombatAllClear);
GCS_LINE(GcsCombatResumeTrade);				// "resuming trade - to <home>"
GCS_LINE(GcsCombatResumePatrol);
GCS_LINE(GcsCombatEngaging);				// "engaging <faction> <call sign>" ('to' the target), to everyone

class GcsCombatNoEngaging : public GcsLine	// "not engaging - too tough (reason 2) / too far"
{
public:
	GcsCombatNoEngaging(SystemInfo* sys, unsigned int from, unsigned int to, int reason);
};

GCS_LINE(GcsCombatAskEngage);				// "shall we engage?"
GCS_LINE(GcsCombatEngage);					// a leader: "engage"

class GcsCombatNoEngage : public GcsLine	// a leader: "do not engage - too tough (reason 2) / too far"
{
public:
	GcsCombatNoEngage(SystemInfo* sys, unsigned int from, unsigned int to, int reason);
};

GCS_LINE(GcsCombatEnemySighted);
GCS_LINE(GcsCombatAskForHelp);				// "<call sign>, I need help" to the receiver
GCS_LINE(GcsCombatComingIn);				// "acknowledged - we are / I am coming in"
GCS_LINE(GcsCombatOfferHelp);				// "this is <sender> to <receiver>, we offer help"

class GcsCombatRetreat : public GcsLine		// "attention all wingmen, retreat towards <home> - <reason>"
{
public:
	GcsCombatRetreat(SystemInfo* sys, unsigned int from, unsigned int to, int reason);
};

class GcsCombatFlee : public GcsLine		// "I am fleeing - <reason>"
{
public:
	GcsCombatFlee(SystemInfo* sys, unsigned int from, unsigned int to, int reason);
};

GCS_LINE(GcsCombatFriendlyFire);
GCS_LINE(GcsCombatDrift);
GCS_LINE(GcsAcknowledge);					// "acknowledged"
GCS_LINE(GcsStationAllClear);				// a station: "attention all units - this is <base>, all clear"
GCS_LINE(GcsStationEngage);					// a station: "man the turrets" / "... this is <base>, engage"

// The fidget talk and the answers to a player's hail (TalkLines.cpp).
GCS_LINE(GcsTradeRumor);

class GcsTalkCargo : public GcsLine			// "I hear <good> ..."
{
public:
	GcsTalkCargo(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int good);
};

GCS_LINE(GcsTradeSimple);
GCS_LINE(GcsAskStatus);						// "attention all wingmen, this is <call sign>, what is your status?"
GCS_LINE(GcsSayStatus);						// "this is <call sign>, <damage>"
GCS_LINE(GcsPatrolRumor);
GCS_LINE(GcsFidgetPatrol);					// "patrolling"
GCS_LINE(GcsWaypointQuery);					// "this is <call sign>, how many waypoints remain?"
GCS_LINE(GcsWaypointAnswer);				// "patrol finished" / "we have <n> more waypoints to go"
GCS_LINE(GcsHailBlowoff);
GCS_LINE(GcsHailCombatBlowoff);
GCS_LINE(GcsThisIs);						// "this is <faction> <call sign>"

// A patrol scans a ship (ScanLines.cpp).
GCS_LINE(GcsScanAnnounce);					// "this is <call sign> to <call sign>, prepare to be scanned"
GCS_LINE(GcsScanNothingFound);
GCS_LINE(GcsScanOrderDrop);					// "drop your cargo"
GCS_LINE(GcsScanRefuse);
GCS_LINE(GcsScanComply);
GCS_LINE(GcsScanAngry);
GCS_LINE(GcsScanHappy);
GCS_LINE(GcsScanLootDestroyed);

#undef GCS_LINE

// ---- Events -------------------------------------------------------------

// Kind 1: a ship (receiver) entered the phantom of a station (sender).
class GcsStationHailEvent : public GcsCommEvent
{
public:
	GcsStationHailEvent(SystemInfo* system) : GcsCommEvent(system)
	{
	}

	virtual int get_type() const
	{
		return 1;
	}
};

// Kind 5: a player hails an NPC ship.
class GcsPlayerHailEvent : public GcsEvent
{
public:
	GcsPlayerHailEvent(SystemInfo* system) : GcsEvent(system), player(nullptr), npc(nullptr)
	{
	}

	virtual int get_type() const
	{
		return 5;
	}

	MPlayer* player;
	NpcShip* npc;
};

// Kinds 6 - 16: the combat lines - 6 damage, 7 a kill, 8 insights, 9
// engage, 10 all clear, 11 no engagement, 12 help, 13 drift, 14 flee, 15
// friendly fire, 16 a new leader.
class GcsCombatEvent : public GcsCommEvent
{
public:
	GcsCombatEvent(SystemInfo* system, int kind) : GcsCommEvent(system, 0, 0), kind(kind), health(0.0f), detail(0)
	{
	}

	virtual int get_type() const
	{
		return kind;
	}

	int kind;
	float health;						// kind 6: the relative health of the ship hit
	int detail;							// kind 10: the AI's message type (3: back to the formation); 11, 14: the reason
};

// Kind 25: an NPC ship near a player's ship chats; the topic (0 - 2).
class GcsChatterEvent : public GcsEvent
{
public:
	GcsChatterEvent(SystemInfo* system, NpcShip* npc) : GcsEvent(system), npc(npc), variant(0)
	{
	}

	virtual int get_type() const
	{
		return 25;
	}

	NpcShip* npc;
	int variant;
};

// ---- Sequences ----------------------------------------------------------

// Adds a line to a sequence if it can be sent; otherwise deletes it and
// clears 'system' (the sequence's), and returns false.
bool AddSequenceLine(GcsSequence& sequence, SystemInfo*& system, GcsLine* line);

// Kind 1: a patrol (a station) hails a ship that comes in to dock; the ship
// gives its id and where it comes from and goes to, or answers angrily.
class GcsDockHailSequence : public GcsSequence
{
public:
	GcsDockHailSequence(const GcsCommEvent* event);

	virtual bool is_valid();

	SystemInfo* system;					// null: not sent
	unsigned int sender;				// the patrol
	unsigned int receiver;				// the ship it hails
};

// Kinds 6 - 16: the lines of a wing or a station in a fight.
class GcsCombatSequence : public GcsSequence
{
public:
	GcsCombatSequence(const GcsCombatEvent* event);

	virtual bool is_valid()
	{
		return system != nullptr;
	}

	SystemInfo* system;
};

// Kind 5: an NPC ship hailed by a player answers - it blows the player off
// (in combat, or hailed by him again within g_hail_repeat_time) or says who
// it is and where it goes.
class GcsPlayerHailSequence : public GcsSequence
{
public:
	GcsPlayerHailSequence(const GcsPlayerHailEvent* event);

	virtual bool is_valid()
	{
		return system != nullptr;
	}

	SystemInfo* system;
	MPlayer* player;
	NpcShip* npc;
};

// Kinds 17 - 24: the lines of a scan.
class GcsScanSequence : public GcsSequence
{
public:
	GcsScanSequence(const GcsScanEvent* event);

	virtual bool is_valid()
	{
		return system != nullptr;
	}

	SystemInfo* system;
	unsigned int scanner;
	unsigned int target;
};

// Kind 2: a ship comes in to dock - at a jump gate or a trade lane ring the
// leader of a group tells its wing, at a station the ship asks and the
// station answers.
class GcsDockSequence : public GcsSequence
{
public:
	GcsDockSequence(const GcsDockEvent* event);

	virtual bool is_valid();

	SystemInfo* system;
	unsigned int station;
	unsigned int ship;
	int number;
	int dock_type;
	int response;
	bool cleared;						// GcsDockEvent::cleared
};

// Kind 25: the fidget talk of an NPC ship - a trader about its cargo or
// trade, a patrol about its route, its rumours or the state of its wing.
class GcsTalkSequence : public GcsSequence
{
public:
	GcsTalkSequence(const GcsChatterEvent* event);

	virtual bool is_valid()
	{
		return system != nullptr;
	}

	SystemInfo* system;
	NpcShip* npc;
	int topic;
};

// Kind 3: a ship leaves a station - the station says good bye, an NPC
// acknowledges.
class GcsLaunchSequence : public GcsSequence
{
public:
	GcsLaunchSequence(const GcsLaunchEvent* event);

	virtual bool is_valid()
	{
		return system != nullptr;
	}

	SystemInfo* system;
	unsigned int station;
	unsigned int ship;
	int number;
	int dock_type;
};

// ---- History ------------------------------------------------------------

// Records a line of a kind sent (the last ten of each kind are kept, with
// the position of the sender, or of the receiver if there is none).
void AddGcsHistory(int kind, SystemInfo* system, unsigned int sender, unsigned int receiver);

// May a line of the kind be sent now? Mission ships send / receive only the
// kinds of AddGcsSenderKind / AddGcsReceiverKind; otherwise not within the
// kind's interval of a line of that kind sent within 10 km, then by its chance.
// Kinds 1 - 4 need a sender that is no NPC ship and always go to a player.
bool CanSendGcsLine(int kind, SystemInfo* system, unsigned int sender, unsigned int receiver);

#endif // GCSINTERNAL_H
