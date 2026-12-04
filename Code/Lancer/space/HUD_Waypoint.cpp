#include <math.h>
#include <stdio.h>

#include <Common/Archetype.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Common/Reputation.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/HUD.h"
#include "space/HUD_ContactList.h"
#include "space/HUD_Waypoint.h"
#include "space/ObjDB.h"
#include "space/Solar.h"
#include "space/Space.h"

/*
 * space/HUD_Waypoint.cpp
 *
 * The HUD's waypoint (HUD.ini's [Waypoint]). The contact list sets it on one
 * of the player's waypoints or on a mission objective's location: a
 * "waypoint" solar is made there (nicknamed "waypoint_target%d", with a
 * reputation of its own named by a string resource) and the player's ship
 * targets it. Each frame the solar turns about its y axis; while it is
 * targeted it fades out between 100 and 15 from the player's ship,
 * "objective reached" is said within 150 (a player's waypoint is then taken
 * off the route and the next one set) and it goes when its waypoint or
 * objective is gone. While it is not targeted, a waypoint of the player's
 * within 300 is reached: it and those before it are taken off.
 */

namespace
{
	HUDFACTORY<HUD_Waypoint> factory("Waypoint");

	// The name of the waypoints' reputation.

	// The ship computer's line.
	unsigned int ObjectiveReachedLine()
	{
		static const unsigned int id = CreateID("objective_reached");
		return id;
	}

	// The two points are within 2 of each other on each axis.
	bool IsNear(const Vector& a, const Vector& b)
	{
		Vector offset = a - b;
		return fabs(offset.x) < 2.0 && fabs(offset.y) < 2.0 && fabs(offset.z) < 2.0;
	}
}

HUD_Waypoint* hudWaypoint = nullptr;

HUD_Waypoint::HUD_Waypoint(INI_Reader& ini)
{
	hudWaypoint = this;
	HUDItem::name = "Waypoint";
	setup(nullptr, 0);
	angle = 0.0f;
	Win3D::name = "HUD_Waypoint";
	solarCount = -1;
	number = -1;
	type = "HUD_Waypoint";
	player = false;
	fade = 1.0f;
	reached = false;
	targeted = false;
}

HUD_Waypoint::~HUD_Waypoint()
{
	hudWaypoint = nullptr;
}

bool HUD_Waypoint::setup(Win3D* parent, MsgArg param)
{
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

void HUD_Waypoint::render(ICamera* camera, float dt)
{
	GameObject* ship = Space_GetPlayer();
	if (!ship)
		return;

	fade = 1.0f;
	if (solar.get() && targeted)
	{
		IObjRW* target = nullptr;
		ship->get_target(target);
		if (target && target->get_id() == solar.get()->get_id())
		{
			// The waypoint still on the player's route, or an objective's
			// location still at the solar.
			bool exists = false;
			if (player)
			{
				int count = Player_GetWaypointCount();
				for (int i = 0; i < count; i++)
				{
					if (Player_GetWaypoint(i)->number == number)
					{
						exists = true;
						break;
					}
				}
			}
			else
			{
				int count = Player_GetObjectiveCount();
				Vector position = solar.get()->get_position();
				for (int i = 0; i < count; i++)
				{
					Vector location;
					unsigned int system;
					if (Player_GetObjective(i)->get_location(location, system) && Player_GetSystem() == system &&
						(location - position).magnitude_squared() < 16.0f)
					{
						exists = true;
						break;
					}
				}
			}
			if (!exists)
			{
				remove_object();
				if (!player)
					ContactList_ShowObjective(0);
				return;
			}

			float distance = (ship->get_position() - target->get_position()).magnitude();
			if (distance < 15.0f)
				fade = 0.0f;
			else if (distance < 100.0f)
				fade = 0.01f * distance;

			if (!reached && distance < 150.0f)
			{
				reached = true;
				Messaging_Say(ObjectiveReachedLine(), false);
				if (player)
				{
					// The reached waypoint and those before it come off; the
					// next one is then first.
					for (int i = index; i >= 0; i--)
						Player_RemoveWaypoint(i);
					remove_object();
					PlayerWaypoint* next = Player_GetWaypoint(0);
					if (next)
						set_waypoint(next->pos, true, 0, next->number);
				}
			}
		}
		else
			targeted = false;
	}
	else
	{
		int count = Player_GetWaypointCount();
		for (int i = 0; i < count; i++)
		{
			PlayerWaypoint* waypoint = Player_GetWaypoint(i);
			if (waypoint && (ship->get_position() - waypoint->pos).magnitude() < 300.0f)
			{
				Messaging_Say(ObjectiveReachedLine(), false);
				for (int j = i; j >= 0; j--)
					Player_RemoveWaypoint(j);
				break;
			}
		}
	}

	if (solar.get())
	{
		angle += dt * 250.0f;
		Matrix orientation;
		orientation.set_orientation(0.0f, 0.0f, angle);
		CSimple* simple = CSimple::cast(solar.get()->cobj);
		if (simple)
			simple->set_orientation(orientation);
	}
}

bool HUD_Waypoint::get_waypoint(bool& player, int& index)
{
	if (solar.get() && targeted)
	{
		player = this->player;
		index = this->index;
		return true;
	}
	return false;
}

void HUD_Waypoint::set_waypoint(const Vector& position, bool player, int index, int number)
{
	if (solar.get() && player == this->player && index == this->index && number == this->number &&
		IsNear(solar.get()->get_position(), position))
	{
		targeted = true;
		HUD_TargetObject(solar.get()->get_id(), SUBOBJ_ID_NONE);
		return;
	}

	remove_object();
	this->player = player;
	this->index = index;
	this->number = number;

	Archetype::Solar* arch = Archetype::GetSolar(Archetype::GetSolarID(ID_String("waypoint")));
	arch->load();
	arch->cliObj->load(false);

	CSolar::CreateParms parms;
	char nickname[128];
	parms.objectDB = clientObjDB;
	sprintf_s(nickname, "waypoint_target%d", solarCount++);
	parms.nickname = ID_String(nickname);
	parms.id = parms.nickname.get_id();
	parms.vibe = parms.nickname.get_id();
	Reputation::Vibe::Alloc(parms.vibe);
	Reputation::Vibe::SetAffiliation(parms.vibe, static_cast<unsigned int>(-1), false);
	FmtStr name;
	FmtStr none;
	name.begin_mad_lib(IDS_WAYPOINT);
	name.end_mad_lib();
	Reputation::Vibe::SetName(parms.vibe, name, none, nullptr);
	Reputation::Vibe::SetInfocard(parms.vibe, 0);
	parms.position = position;

	Solar* object = new Solar;
	object->make_cobject(arch);
	CSolar* csolar = CSolar::cast(object->cobj);
	csolar->init(parms);
	object->on_created();
	ObjDB_Add(object, false);
	arch->Release();
	csolar->enable_collisions_r(false);

	HUD_TargetObject(object->get_id(), SUBOBJ_ID_NONE);
	solar = object;
	targeted = true;
	reached = false;
	GameObject* ship = Space_GetPlayer();
	if (ship && (ship->get_position() - solar.get()->get_position()).magnitude() <= 100.0f)
		reached = true;
}

bool HUD_Waypoint::is_at(const Vector& position)
{
	return solar.get() && targeted && IsNear(solar.get()->get_position(), position);
}

// The children shown while the HUD is (and there is a player's ship).
void HUD_Waypoint::update()
{
	if (Mouse_IsEnabled() && GetConfigOption(CONFIG_INTERFACE) && GetConfigOption(CONFIG_HUD) && Space_GetPlayer())
	{
		set_hidden(false);
		Win3D::update();
	}
	else
		set_hidden(true);
}

void HUD_Waypoint::update_disabled()
{
	if (Mouse_IsEnabled() && Space_GetPlayer())
		set_hidden(false);
	Win3D::update_disabled();
}

float HUD_Waypoint::get_fade()
{
	return fade;
}

GameObject* HUD_Waypoint::get_object()
{
	return solar.get();
}

bool HUD_Waypoint::is_targeted()
{
	return targeted;
}

void HUDWaypoint_OnWaypointsCleared()
{
	if (hudWaypoint)
	{
		GameObject* ship = Space_GetPlayer();
		if (ship && hudWaypoint->solar.get() && hudWaypoint->targeted)
			ship->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
	}
}
