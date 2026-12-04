#include <string.h>

#include <Common/BehaviorTypes.h>
#include <Common/Common.h>

#include "AiInternal.h"

/*
 * BehaviorFactory.cpp
 *
 * The behaviour factories: one static IBehaviorFactory<T> per behaviour type
 * (ids 0 - 20) registers itself in the factory table; CREATE_BEHAVIOR (the
 * behaviour manager fills its behaviours with it) makes a behaviour by its
 * id, BehaviorTypes translates ids and names. NullBehavior, behaviour 0,
 * lives here.
 */

// The interface of a behaviour factory.
struct IBF_Virtual
{
	virtual int get_id() = 0;
	virtual Behavior* create() = 0;
	virtual const char* get_name() = 0;
};

// The factories by id. Zero before any static constructor runs, so the
// factories below may register in any order.
static struct BehaviorFactoryTable
{
	// The id of the behaviour called 'name' (case-insensitive), -1 if there
	// is none.
	int find(const char* name)
	{
		for (int i = 0; i < count; i++)
		{
			if (_stricmp(factory[i]->get_name(), name) == 0)
			{
				return i;
			}
		}
		return -1;
	}

	int count;
	IBF_Virtual* factory[21];
} factories;

// A factory of the behaviour T: registers itself under its id when it is
// constructed.
template <class T>
class IBehaviorFactory : public IBF_Virtual
{
public:
	IBehaviorFactory(int id, const char* name) : id(id), name(name)
	{
		factories.factory[id] = this;
		factories.count++;
	}

	virtual int get_id()
	{
		return id;
	}

	virtual Behavior* create()
	{
		return new T(id);
	}

	virtual const char* get_name()
	{
		return name;
	}

private:
	int id;
	const char* name;
};

// The behaviour that does nothing (BEHAVIOR 0).
class NullBehavior : public Behavior
{
public:
	NullBehavior(int type) : Behavior(type)
	{
	}

	virtual bool init(IObjRW*, IBehaviorManager*, PilotState*)
	{
		return true;
	}

	virtual void activate()
	{
	}

	virtual void deactivate()
	{
	}

	virtual int evaluate(float)
	{
		return 1;
	}

	virtual int update()
	{
		return 2;
	}
};

static IBehaviorFactory<NullBehavior> null_factory(BEHAVIOR_NULL, "NULL");
static IBehaviorFactory<BuzzBehavior> buzz_factory(BEHAVIOR_BUZZ, "Buzz");
static IBehaviorFactory<GotoBehavior> goto_factory(BEHAVIOR_GOTO, "Goto");
static IBehaviorFactory<TrailBehavior> trail_factory(BEHAVIOR_TRAIL, "Trail");
static IBehaviorFactory<FleeBehavior> flee_factory(BEHAVIOR_FLEE, "Flee");
static IBehaviorFactory<EvadeBehavior> evade_factory(BEHAVIOR_EVADE, "Evade");
static IBehaviorFactory<IdleBehavior> idle_factory(BEHAVIOR_IDLE, "Idle");
static IBehaviorFactory<DockBehavior> dock_factory(BEHAVIOR_DOCK, "Dock");
static IBehaviorFactory<LaunchBehavior> launch_factory(BEHAVIOR_LAUNCH, "Launch");
static IBehaviorFactory<InstantTradeLaneBehavior> instant_trade_lane_factory(BEHAVIOR_INSTANT_TRADE_LANE, "InstantTradeLane");
static IBehaviorFactory<FormationBehavior> formation_factory(BEHAVIOR_FORMATION, "Formation");
static IBehaviorFactory<LargeShipBehavior> large_ship_factory(BEHAVIOR_LARGE_SHIP, "Large Ship (move)");
static IBehaviorFactory<CruiseBehavior> cruise_factory(BEHAVIOR_CRUISE, "Cruise");
static IBehaviorFactory<StrafeBehavior> strafe_factory(BEHAVIOR_STRAFE, "Strafe");
static IBehaviorFactory<GuideBehavior> guide_factory(BEHAVIOR_GUIDE, "Guide");
static IBehaviorFactory<FaceBehavior> face_factory(BEHAVIOR_FACE, "Face");
static IBehaviorFactory<LootBehavior> loot_factory(BEHAVIOR_LOOT, "Loot");
static IBehaviorFactory<FollowBehavior> follow_factory(BEHAVIOR_FOLLOW, "Follow");
static IBehaviorFactory<DrasticEvadeBehavior> drastic_evade_factory(BEHAVIOR_DRASTIC_EVADE, "DrasticEvade");
static IBehaviorFactory<FreeFlightBehavior> free_flight_factory(BEHAVIOR_FREE_FLIGHT, "FreeFlight");
static IBehaviorFactory<DelayBehavior> delay_factory(BEHAVIOR_DELAY, "Delay");

// As shipped, the id is not range checked.
Behavior* CREATE_BEHAVIOR(int id)
{
	if (IBF_Virtual* factory = factories.factory[id])
	{
		return factory->create();
	}
	return nullptr;
}

const char* BehaviorTypes::get_behavior_name(int id)
{
	if (id == -1)
	{
		return "BEHAVIOR_ID_NONE";
	}
	if (IBF_Virtual* factory = factories.factory[id])
	{
		return factory->get_name();
	}
	return nullptr;
}

int BehaviorTypes::get_behavior_id(const char* name)
{
	return factories.find(name);
}
