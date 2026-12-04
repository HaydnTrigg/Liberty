#pragma once

#ifndef AIOPS_H
#define AIOPS_H

#include <x86math/3dMath.h>

#include "Common.h"
#include "Personality.h"

/*
 * AIOps.h
 *
 * The operations the content hands to the AI of a ship: the states
 * (pub::AI::SubmitState: personality, zone behaviour, flags) and the
 * directives (pub::AI::SubmitDirective: goto, follow, dock ...). Every
 * operation starts with BaseOp; its type says which one it is, validate()
 * whether it can be carried out. Each one is exported with its implicit copy
 * constructor; none has an assignment (the type is const). The constructors
 * set the defaults.
 *
 * Here too: the two callbacks the AI reports through (the directive
 * callback, and the content callback with its default handlers) and the
 * results and options of the pub::AI functions.
 */

namespace pub
{
	namespace AI
	{
		// The kind of an operation (BaseOp::type): 0 - 2 the states, 3 - 21
		// the directives.
		enum OP_TYPE
		{
			OP_SET_PERSONALITY = 0,
			OP_SET_ZONE_BEHAVIOR = 1,
			OP_SET_FLAG = 2,
			OP_DIRECTIVE_GOTO = 3,
			OP_DIRECTIVE_FOLLOW = 4,
			OP_DIRECTIVE_TRAIL = 5,
			OP_DIRECTIVE_STRAFE = 6,
			OP_DIRECTIVE_FACE = 7,
			OP_DIRECTIVE_RAM = 8,
			OP_DIRECTIVE_TRACTOR_BEAM = 9,
			OP_DIRECTIVE_EVADE = 10,
			OP_DIRECTIVE_DRASTIC_EVADE = 11,
			OP_DIRECTIVE_DELAY = 12,
			OP_DIRECTIVE_DOCK = 13,
			OP_DIRECTIVE_LAUNCH = 14,
			OP_DIRECTIVE_INSTANT_TRADELANE = 15,
			OP_DIRECTIVE_FORMATION = 16,
			OP_DIRECTIVE_GUIDE = 17,
			OP_DIRECTIVE_WAIT_FOR_SHIP = 18,
			OP_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER = 19,
			OP_DIRECTIVE_IDLE = 20,
			OP_DIRECTIVE_CANCEL = 21,
		};

		// The result of an operation (the enumerators are not known).
		enum OP_RTYPE : int
		{
		};

		// How a ship answers a scan (the enumerators are not known).
		enum ScanResponse : int
		{
		};

		// How urgent a directive is (the enumerators are not known).
		enum DirectivePriority : int
		{
		};

		class COMMON_DEC BaseOp
		{
		public:
			virtual bool validate() = 0;

			BaseOp(OP_TYPE op_type) : type(op_type)
			{
				fireWeapons = 0;
			}

			const OP_TYPE type;
			int fireWeapons;
		};

		// What the AI tells about the directives it carries out
		// (IBehaviorManager::set_directive_callback); the content implements
		// it.
		struct DirectiveCallback
		{
			virtual void directive_event(unsigned int, unsigned int) = 0;
		};

		// What the AI of a ship tells its controller and asks it; the
		// defaults do nothing (get_creation_type answers 3). The handlers are
		// in slot order.
		struct ContentCallback
		{
			enum CSNType : int
			{
			};

			enum CreationType : int
			{
			};

			enum FleeDestinationType : int
			{
			};

			enum FleeReason : int
			{
			};

			enum FollowStatusType : int
			{
			};

			enum InformationType : int
			{
			};

			enum LeadProgressType : int
			{
			};

			enum TetherStatusType : int
			{
			};

			COMMON_DEC virtual void follow_event(unsigned int, unsigned int, FollowStatusType, float)
			{
			}

			COMMON_DEC virtual void tether_object_event(unsigned int, unsigned int, TetherStatusType, const Vector&)
			{
			}

			COMMON_DEC virtual void lead_object_event(unsigned int, unsigned int, LeadProgressType, float,
				const Vector&)
			{
			}

			COMMON_DEC virtual void ship_in_sights_event(unsigned int)
			{
			}

			COMMON_DEC virtual bool request_flee_destination(unsigned int, FleeReason, FleeDestinationType&, Vector&,
				unsigned int&, float&)
			{
				return false;
			}

			COMMON_DEC virtual bool information_request(InformationType, int, char*)
			{
				return false;
			}

			COMMON_DEC virtual void scan_state_change(bool)
			{
			}

			COMMON_DEC virtual void combat_state_notification(CSNType, unsigned int, unsigned int)
			{
			}

			COMMON_DEC virtual void combat_drift_event()
			{
			}

			COMMON_DEC virtual CreationType get_creation_type()
			{
				return static_cast<CreationType>(3);
			}
		};

		// SubmitState OP_SET_PERSONALITY
		struct COMMON_DEC SetPersonalityParams : public BaseOp
		{
			SetPersonalityParams();
			virtual bool validate();

			int stateGraph;							// -1 by default, which validate rejects
			ContentCallback* contentCallback;		// -1: keep the one set
			DirectiveCallback* directiveCallback;	// -1: keep the one set
			bool personalityValid;
			Personality personality;
		};

		// SubmitState OP_SET_ZONE_BEHAVIOR: the zone the ship keeps to (or
		// out of): a sphere around a position or an object, or a box.
		struct COMMON_DEC SetZoneBehaviorParams : public BaseOp
		{
			SetZoneBehaviorParams();
			virtual bool validate();

			int zoneType;					// PathfindManager::UserZone::type; not set
			int mode;						// 0 in the zone, 1 out of it, 2 no zone (2 by default)
			Vector position;				// validate: not zero unless there is an object
			unsigned int object;
			Vector corner1;					// the box; not set
			Vector corner2;
			float radius;					// validate rejects 0
		};

		// SubmitState OP_SET_FLAG
		struct COMMON_DEC SetFlagParams : public BaseOp
		{
			SetFlagParams();
			virtual bool validate();

			int flag;						// 0: the path finder's, 1: the pilot's (2 by default, which validate rejects)
			bool value;
		};

		// A spline path of four points.
		struct COMMON_DEC GSplinePath
		{
			GSplinePath()
			{
			}

			Vector points[4];
		};

		class COMMON_DEC DirectiveGotoOp : public BaseOp
		{
		public:
			DirectiveGotoOp();
			virtual bool validate();

			int gotoType;					// 3 by default
			Vector position;				// validate: zero when there is a target
			unsigned int target;
			GSplinePath spline;
			float range;					// 500 by default; validate rejects < 0
			float thrust;					// -1 by default
			bool keepMoving;				// true: the ship flies on at the target instead of stopping (the move's cruise 2)
			bool unknown59;					// true by default; GotoBehavior passes it to MoveIdea::set_unknown58, which nothing reads
			bool forceCruise;				// the cruise engine always on ("goto_cruise"); validate rejects it with noCruise
			bool noCruise;					// the cruise engine never on ("goto_no_cruise")
			unsigned int paceObject;		// an object to keep pace with
			float paceNearDistance;			// 200 by default; validate: <= paceFarDistance
			float paceFarDistance;			// 500 by default
			float paceSpeedRatio;			// the pace object's speed / the ship's (0: computed)
			bool noAvoidance;				// true: the path finder does not steer round obstacles
		};

		class COMMON_DEC DirectiveFollowOp : public BaseOp
		{
		public:
			DirectiveFollowOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
			float distance;					// 150 by default
			Vector offset;
			float maxRange;					// how near the leader has to be for the follow behaviour (400 by default)
		};

		class COMMON_DEC DirectiveTrailOp : public BaseOp
		{
		public:
			DirectiveTrailOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
			float distance;					// 150 by default
			int unknown14;
			int unknown18;
		};

		class COMMON_DEC DirectiveStrafeOp : public BaseOp
		{
		public:
			DirectiveStrafeOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
		};

		class COMMON_DEC DirectiveFaceOp : public BaseOp
		{
		public:
			DirectiveFaceOp();
			virtual bool validate();

			int faceType;					// validate rejects 0; 1 requires the target
			unsigned int target;
			Vector position;
			Matrix orientation;				// not set
			bool engineKill;				// the engine is switched off while the ship turns (true by default)
		};

		class COMMON_DEC DirectiveRamOp : public BaseOp
		{
		public:
			DirectiveRamOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
		};

		class COMMON_DEC DirectiveTractorBeamOp : public BaseOp
		{
		public:
			DirectiveTractorBeamOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
			bool unknown10;					// true by default
		};

		class COMMON_DEC DirectiveFormationOp : public BaseOp
		{
		public:
			DirectiveFormationOp();
			virtual bool validate();
		};

		class COMMON_DEC DirectiveEvadeOp : public BaseOp
		{
		public:
			DirectiveEvadeOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
		};

		class COMMON_DEC DirectiveDrasticEvadeOp : public BaseOp
		{
		public:
			DirectiveDrasticEvadeOp();
			virtual bool validate();

			int evadeType;					// 0: nudge along nudge's x / y, 1: reverse
			Vector nudge;					// the direction of type 0
			float time;						// how long, in seconds (1 by default)
			int unknown20;
			Vector unknown24;
		};

		class COMMON_DEC DirectiveDockOp : public BaseOp
		{
		public:
			DirectiveDockOp();
			virtual bool validate();

			unsigned int target;			// the object to dock with; validate requires it
			unsigned int directionRing;		// a trade lane: a ring of the lane in the direction to fly (0: the ship's position decides)
			bool useIndex;					// use the index: validate then requires it
			int index;						// the dock point to use (-1 by default)
			unsigned int paceObject;		// an object to keep pace with
			float paceNearDistance;			// 200 by default; validate: <= paceFarDistance
			float paceFarDistance;			// 500 by default
			float paceSpeedRatio;			// the speed ratio for keeping pace (0: computed)
		};

		class COMMON_DEC DirectiveLaunchOp : public BaseOp
		{
		public:
			DirectiveLaunchOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
			int index;						// -1 by default, which validate rejects
			unsigned int terminal;			// the dock point's TERMINAL_TYPE; validate requires it
		};

		class COMMON_DEC DirectiveInstantTradelaneOp : public BaseOp
		{
		public:
			DirectiveInstantTradelaneOp();
			virtual bool validate();

			unsigned int target;			// validate requires it
			unsigned int nextRing;			// the ring to fly to (0: get_lane_start finds it)
			float position;					// go_tradelane's last argument (Content: how far before the entry ring the ship starts); LaneAction keeps it unread
		};

		class COMMON_DEC DirectiveDelayOp : public BaseOp
		{
		public:
			DirectiveDelayOp();
			virtual bool validate();

			float time;						// validate rejects 0
		};

		class COMMON_DEC DirectiveCancelOp : public BaseOp
		{
		public:
			DirectiveCancelOp();
			virtual bool validate();
		};

		class COMMON_DEC DirectiveWaitForShip : public BaseOp
		{
		public:
			DirectiveWaitForShip();
			virtual bool validate();

			unsigned int target;			// the ship to wait for (0 by default; validate requires it)
			int unknown10;					// not set
		};

		// A behaviour by name (BehaviorTypes).
		class COMMON_DEC DirectiveWaitForPlayerManeuverOp : public BaseOp
		{
		public:
			DirectiveWaitForPlayerManeuverOp();
			virtual bool validate();

			const char* maneuver;			// not set
		};

		class COMMON_DEC DirectiveIdleOp : public BaseOp
		{
		public:
			DirectiveIdleOp();
			virtual bool validate();
		};

		class COMMON_DEC DirectiveGuideOp : public BaseOp
		{
		public:
			DirectiveGuideOp();
			virtual bool validate();

			DirectiveGotoOp gotoOp;			// validate needs both operations valid
			DirectiveFollowOp followOp;
			bool lead;						// start leading (true by default)
			float period;					// how often the guided ship's progress is measured, in seconds (10 by default)
			float maxAngle;					// the largest angle between the guided ship's heading and the goal (PI / 8 by default)
			int unknownAC;					// 3 by default
			float maxClosing;				// how much nearer to the goal per period the guided ship may come (10 by default)
			float minClosing;				// the least it has to come nearer per period (-10 by default)
			float range;					// how near the guided ship has to be for the guide behaviour (400 by default)
		};
	}
}

#endif // AIOPS_H
