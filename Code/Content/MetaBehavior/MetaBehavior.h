#pragma once

#ifndef METABEHAVIOR_METABEHAVIOR_H
#define METABEHAVIOR_METABEHAVIOR_H

#include <list>

#include "Directives.h"
#include "GcsClasses.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * MetaBehavior.h
 *
 * The meta behaviours of the NPC ships - what a ship does when nothing else
 * tells it: trade between two bases, patrol a path (with a cargo scan on the
 * way), wander about its zone, guide another ship along waypoints, nothing.
 * The shared part (the descriptions, MetaBehavior, RouteBehavior,
 * TradeBehavior, GuideBehavior, BehaviorTask, ApproachTask) is in
 * NpcClasses.h; these are the classes only this object knows.
 *
 * CreateMetaBehavior makes the behaviour of a description by its type
 * (MetaBehaviorType): MetaBehaviorParams for the route behaviours,
 * GotoGuideDef / DockGuideDef ([MB_GOTOGUIDE] / [MB_DOCKGUIDE] sections) for
 * the guides.
 */

// ---- Constants ----------------------------------------------------------

// A trader (and a patrol) heads for a point this far away in the direction of
// a waypoint that is farther.
const float MAX_TRADE_DISTANCE = 10000.0f;
const float MAX_TRADE_DISTANCE_SQUARED = MAX_TRADE_DISTANCE * MAX_TRADE_DISTANCE;

// Beyond the destination's radius, where a trader's approach ends.
const float APPROACH_MARGIN = 3000.0f;

// ---- Descriptions ---------------------------------------------------------

// [MB_GOTOGUIDE]: the guided object, its follow offset and a destination, the
// radius, the waypoints (none: planned) and the priority of the directives.
class GotoGuideDef : public MetaBehaviorDef
{
public:
	GotoGuideDef();

	// target, offset (x, y, z), destination (x, y, z), radius, lead,
	// priority ("NORMAL" / "ALWAYS_EXECUTE").
	virtual void read(INI_Reader& ini);

	int priority;						// 1 "NORMAL", 0 "ALWAYS_EXECUTE": the directives' operation priority
	std::list<GuideWaypoint> waypoints;
	Vector offset;						// the guided object's follow offset (x, y, z)
	Vector destination;
	float radius;
	TString<48> target;					// the nickname of the guided object
	bool cruise;						// never read from the INI (false)
	bool no_cruise;						// never read from the INI (false)
	bool lead;							// start leading (true; the optional INI value 9)
};

// [MB_DOCKGUIDE]: the guide ends docking with the dock target.
class DockGuideDef : public GotoGuideDef
{
public:
	// target, offset (x, y, z), dock target (a nickname), radius.
	virtual void read(INI_Reader& ini);

	unsigned int dock_target;
};

// ---- Route behaviours -----------------------------------------------------

// "nothing": the ship waits (a 10000 s delay directive).
class NothingBehavior : public RouteBehavior
{
public:
	NothingBehavior(const MetaBehaviorParams* params);

	virtual MetaBehavior* clone() const;
	virtual void apply();

	virtual void directive_event(unsigned int, unsigned int)
	{
		apply();
	}

	COMPTR<NpcDirective> directive;
};

// "wander": random points around the ship inside its zone.
class WanderBehavior : public RouteBehavior
{
public:
	WanderBehavior(const MetaBehaviorParams* params);

	virtual MetaBehavior* clone() const;
	virtual void apply();

	virtual void reset()
	{
		state = 0;
	}

	virtual void directive_event(unsigned int, unsigned int)
	{
		apply();
	}

	int state;
	COMPTR<NpcDirective> directive;
	const unsigned int* zone;			// the zone it stays in (MetaBehaviorParams::zone)
	float radius;						// the distance of the points (1500, halved while none is free)
	float max_radius;					// 3000
	float height;						// the points' y (500)
};

// ---- Patrols ------------------------------------------------------------

// The patrol's way along its path: from the point 'index' in 'direction' to
// the point 'end', one go-to directive per point.
class PathTask : public BehaviorTask
{
public:
	PathTask(const MetaBehaviorParams* params) : BehaviorTask(params->owner), path(params->route.patrol.path),
		direction(params->route.patrol.path_direction), index(params->route.patrol.path_start),
		end(params->route.patrol.path_end), state(1)
	{
	}

	virtual BehaviorTask* clone() const;

	virtual int get_kind()
	{
		return 2;
	}

	virtual int get_status();
	virtual int update(DirectiveList& directives);

	// The point it flies to; false when it does not fly.
	bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius);
	// The points to fly before the way ends.
	int get_points_left();
	void next_point();

	// Back along the path to the point 'end': the way starts again, a path
	// that is not a loop is flown the other way.
	void turn(int end)
	{
		this->end = end;
		state = 1;
		if (!path->loop)
		{
			direction = -direction;
		}
	}

	PatrolPath* path;
	int direction;						// 1 or -1
	int index;							// the point it flies to
	int end;							// the point where the way ends
	int state;							// 1 start, 2 flying, 3 asked for the destination, 4 done
};

// The cargo scan of a police ship: it picks a ship of its scanner range,
// flies to it, scans its cargo and asks it to drop what the faction looks for
// (or, a player's ship, waits for its answer); then it collects the dropped
// cargo with its tractor beam - or shoots it once its hold is full - and
// turns hostile towards whoever takes or destroys it.
//
// The states: 0 off, 1 idle, 2 to the target, 3 announce, 4 near the
// target, 5 announcing, 6 scan, 7 / 8 the player's answer, 10 the target
// drops the cargo, 11 collect it, 12 shoot it, 13 done (the target turns
// hostile).
class ScanTask : public BehaviorTask
{
public:
	ScanTask(NpcShip* owner) : BehaviorTask(owner), state(0), scan_range(-1), cargo_count(-1), target(0), scanner(0), good(0),
		cargo(nullptr), elapsed(0.0f), unknown54(0), timer(-1.0f), enabled(true), announce(true)
	{
		set_owner(owner);
	}

	ScanTask(const ScanTask& other);
	virtual ~ScanTask();

	virtual BehaviorTask* clone() const;

	virtual int get_kind()
	{
		return 3;
	}

	// 2 idle, 0 off, 1 scanning.
	virtual int get_status();
	virtual int handle_event(int event, const void* data);
	virtual int update(DirectiveList& directives);
	virtual void set_owner(NpcShip* owner);

	void set_enabled(bool enabled);
	// Ends the scan: the target and the dropped cargo are forgotten.
	void cancel();
	// Whether the target is gone (or in a trade lane): the scan ends.
	bool check_target_lost();
	void follow(unsigned int ship, DirectiveList& directives);
	void attack(unsigned int ship, DirectiveList& directives);
	bool find_target();

	// The target is no longer being scanned.
	void release_target()
	{
		if (target)
		{
			NpcDirectives* ship = owner->get_system()->find_ship(target);
			if (ship != nullptr)
			{
				ship->being_scanned = false;
			}
			target = 0;
		}
	}

	// A scan event for the comm manager.
	void send_scan_event(int kind, const unsigned int& other, unsigned int good, int response)
	{
		GcsScanEvent event(owner->get_system(), kind, owner->get_id(), target, other, good, response);
		scanner = owner->get_id();
		GcsManager::instance.handle(&event);
	}

	DirectiveList directives;			// the directives update hands out
	int state;
	int scan_range;
	int cargo_count;					// the count of the cargo found
	unsigned int target;				// the ship it scans
	unsigned int scanner;				// the ship that sent the last scan event
	unsigned int good;					// the good of the cargo found
	EquipDesc* cargo;					// the cargo found (only valid while the scan reads it)
	VectorSet<unsigned int> checked;	// the ships it looked at
	VectorSet<unsigned int> loot;		// the loot of the dropped cargo
	float elapsed;
	unsigned int unknown54;
	float scan_chance;
	float timer;						// -1: off
	bool enabled;
	bool announce;						// the faction announces its scans
};

// "patrol_path": along a patrol path, docking at its ends, with a cargo scan
// on the way.
class PatrolBehavior : public RouteBehavior
{
public:
	PatrolBehavior(const MetaBehaviorParams* params);
	PatrolBehavior(const PatrolBehavior& other);
	~PatrolBehavior();

	MetaBehavior* clone() const override;
	void apply() override;
	void reset() override;

	void directive_event(unsigned int, unsigned int) override
	{
		apply();
	}

	void handle_event(int event, const void* data) override;
	void set_owner(NpcShip* owner) override;
	void scan_state_change(bool enable) override;
	bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius) override;
	int get_waypoints_left() override;

	// The scan runs while it is switched on and the ship is on its way.
	bool scan_active() const
	{
		return scan_enabled ? active : false;
	}

	bool active;
	bool scan_enabled;
	int state;
	PathTask* path;
	ScanTask* scan;
};

// ---- Guides -------------------------------------------------------------

// "goto_guide": along the waypoints of the definition to its destination,
// with a guided object (a player's ship or an NPC) that has to keep up. The
// copy is the implicit one (the reference count too).
class GotoGuideBehavior : public GuideBehavior
{
public:
	GotoGuideBehavior(const GotoGuideDef* def);
	~GotoGuideBehavior();

	virtual MetaBehavior* clone() const;
	virtual void apply();
	virtual void reset();

	virtual void directive_event(unsigned int, unsigned int)
	{
	}

	virtual void handle_event(int event, const void* data);
	virtual void set_owner(NpcShip* owner);
	virtual bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius);
	virtual void refresh();

	bool check_target(int state, unsigned int object);
	bool find_lane_entry();
	bool find_near_waypoint();

	// The first waypoint; a free point without rings when there is none (the
	// shipped code read the first element of the empty list).
	GuideWaypoint current_waypoint() const
	{
		return waypoints.empty() ? GuideWaypoint() : waypoints.front();
	}

	// Whether the guided ship flies with the owner's group.
	bool target_in_group()
	{
		SystemInfo* system = owner->get_system();
		if (system == nullptr)
		{
			return false;
		}
		NpcDirectives* ship = system->find_ship(target);
		return ship != nullptr && ship->leader == owner->leader;
	}

	// A new state: the old one is kept, the guide applies itself at the end
	// of the event.
	void set_state(int state)
	{
		if (state == this->state)
		{
			return;
		}
		last_state = this->state;
		this->state = state;
		changed = true;
	}

	Vector offset;						// GotoGuideDef::offset: the guided object's follow offset
	Vector destination;
	float radius;
	TString<48> target_name;
	unsigned int target;				// the guided object
	bool cruise;
	bool no_cruise;
	bool lead;							// start leading (true by default)
	COMPTR<NpcDirective> directive;
	int state;
	int last_state;
	int priority;
	std::list<GuideWaypoint> waypoints;
	Vector lane_entry;					// where the guided object can join the way
	float get_going_timer;				// the time since the last "get going" call
	int get_going_calls;				// the "get going" calls made (after 5 the guide goes on alone)
	std::list<unsigned int> attackers;	// the ships fighting the guide or the guided object
	bool changed;
	bool node_end_called;				// the "at node end" call was made
};

// "dock_guide": a goto guide whose destination is the dock target; it ends
// docking there.
class DockGuideBehavior : public GotoGuideBehavior
{
public:
	DockGuideBehavior(const DockGuideDef* def);
	DockGuideBehavior(const DockGuideBehavior& other);

	virtual MetaBehavior* clone() const;
	virtual void apply();
	virtual void handle_event(int event, const void* data);
	virtual void refresh();

	// A new state of the docking (12 dock, 13 docked): the guide's state,
	// and the docking's own change flag.
	void set_dock_state(int state)
	{
		if (this->state != state)
		{
			last_state = this->state;
			this->state = state;
			dock_changed = true;
		}
	}

	unsigned int dock_target;
	bool dock_changed;					// the docking state changed: apply
	bool docked;						// the guide's own events stop
};

#endif // METABEHAVIOR_METABEHAVIOR_H
