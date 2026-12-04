#include <string.h>

#include <string>

#include <Common/CEGun.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CEquipManager.h>
#include <Common/CEquipTraverser.h>
#include <Common/CExternalEquip.h>
#include <Common/CShip.h>
#include <Common/CacheString.h>
#include <Server/IServer.h>

#include "Interface/KeyMap.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"
#include "space/WeaponGroups.h"

/*
 * space/WeaponGroups.cpp
 *
 * The player's weapon groups (space/WeaponGroups.h): the launchers (guns,
 * mine and countermeasure droppers) of the player's ship by the hardpoints
 * they are mounted on. Every change is sent to the server as text.
 */

WeaponGroups weaponGroups;

namespace
{
	// The hardpoint is one of the group's (the names compared without case).
	bool HasHardpoint(const WeaponGroup* group, const char* hardpoint)
	{
		for (const std::string& name : group->hardpoints)
		{
			if (!_stricmp(name.c_str(), hardpoint))
			{
				return true;
			}
		}
		return false;
	}

	// The equipment switched on or off as the keys would.
	void ToggleEquipment(const CEquip* equip)
	{
		ShipKeyCommand command;
		command.event = USER_ACTIVATE_ITEM;
		command.target = equip->GetID();
		command.subTarget = ACTIVATE_TOGGLE;
		Space_KeyCommand(&command);
	}
}

WeaponGroups::WeaponGroups() : current(0)
{
}

WeaponGroups::~WeaponGroups()
{
	delete_groups();
}

void WeaponGroups::set_ship(IObjRW* object)
{
	ship = object;
}

int WeaponGroups::find(int id)
{
	int count = static_cast<int>(groups.size());
	for (int i = 0; i < count; i++)
	{
		if (groups[i]->id == id)
		{
			return i;
		}
	}
	return -1;
}

// The ship's launchers that are on become the group (made if there is none);
// then sent.
void WeaponGroups::store(int id)
{
	WeaponGroup* group = nullptr;
	int index = find(id);
	if (index != -1)
	{
		group = groups[index];
		group->hardpoints.clear();
	}
	else
	{
		group = new WeaponGroup;
		group->id = id;
		groups.push_back(group);
	}

	CEqObj* eqobj = get_eqobj();
	if (eqobj)
	{
		CEquipTraverser traverser(CEquip::LAUNCHER_TYPES);
		for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip; equip = eqobj->equipManager.Traverse(traverser))
		{
			if (equip->IsActive())
			{
				CacheString hardpoint = static_cast<CExternalEquip*>(equip)->GetParentHPName();
				group->hardpoints.push_back(hardpoint.value);
			}
		}
	}
	send();
}

// The ids of the ship's launchers on the group's hardpoints, at most 'max'.
int WeaponGroups::get_weapons(int id, unsigned short* ids, int max)
{
	int index = find(id);
	if (index == -1)
	{
		return 0;
	}

	int count = 0;
	WeaponGroup* group = groups[index];
	CEqObj* eqobj = get_eqobj();
	if (eqobj)
	{
		CEquipTraverser traverser(CEquip::LAUNCHER_TYPES);
		for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip && count < max; equip = eqobj->equipManager.Traverse(traverser))
		{
			CacheString hardpoint = static_cast<CExternalEquip*>(equip)->GetParentHPName();
			if (HasHardpoint(group, hardpoint.value))
			{
				ids[count++] = equip->GetID();
			}
		}
	}
	return count;
}

// The group's launchers on, the others off (no such group: all off), each
// through the toggle of the keys; a gun switched on aims at the ship's
// target.
void WeaponGroups::activate(int id)
{
	CEqObj* eqobj = get_eqobj();
	if (eqobj == nullptr)
	{
		return;
	}

	int index = find(id);
	WeaponGroup* group = index != -1 ? groups[index] : nullptr;

	CEquipTraverser traverser(CEquip::LAUNCHER_TYPES);
	for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip; equip = eqobj->equipManager.Traverse(traverser))
	{
		if (group == nullptr)
		{
			if (equip->IsActive())
			{
				ToggleEquipment(equip);
			}
			continue;
		}

		CacheString hardpoint = static_cast<CExternalEquip*>(equip)->GetParentHPName();
		if (equip->IsActive() != HasHardpoint(group, hardpoint.value))
		{
			ToggleEquipment(equip);

			if (equip->IsActive() && CEGun::cast(equip) && ship.get())
			{
				CShip* cship = CShip::cast(eqobj);
				unsigned short gun = equip->GetID();
				ship.get()->set_gun_target(gun, cship->get_target(), cship->get_sub_target(), clientID);
			}
		}
	}
}

// "wg = <number>, <hardpoint>" for each hardpoint of each group, an empty
// line at the end.
void WeaponGroups::send()
{
	text.clear();
	for (const WeaponGroup* group : groups)
	{
		for (const std::string& hardpoint : group->hardpoints)
		{
			text += "wg = " + std::to_string(group->id) + ", " + hardpoint + "\n";
		}
	}
	text += "\n";
	g_pServer->SetWeaponGroup(clientID, text);
}

// The server's text: "<number>, <hardpoint>" lines (anything before the
// number is skipped; the hardpoint without its spaces). A control character
// where the number or the comma should be ends the text.
void WeaponGroups::set(const std::string& lines)
{
	delete_groups();

	// The characters read as unsigned bytes.
	size_t i = 0;
	const size_t size = lines.size();
	auto at = [&]() { return static_cast<unsigned char>(lines[i]); };

	while (i < size)
	{
		while (i < size && !(at() >= '0' && at() <= '9'))
		{
			if (at() < ' ')
			{
				return;
			}
			i++;
		}

		int id = 0;
		while (i < size && at() >= '0' && at() <= '9')
		{
			id = id * 10 + at() - '0';
			i++;
		}

		while (i < size && at() != ',')
		{
			if (at() < ' ')
			{
				return;
			}
			i++;
		}
		while (i < size && (at() == ',' || at() == ' '))
		{
			i++;
		}

		std::string hardpoint;
		while (i < size && at() >= ' ')
		{
			if (at() != ' ')
			{
				hardpoint += lines[i];
			}
			i++;
		}
		while (i < size && at() < ' ')
		{
			i++;
		}

		WeaponGroup* group = nullptr;
		int index = find(id);
		if (index != -1)
		{
			group = groups[index];
		}
		else
		{
			group = new WeaponGroup;
			group->id = id;
			groups.push_back(group);
		}
		group->hardpoints.push_back(hardpoint);
	}
}

int WeaponGroups::get_current()
{
	return current;
}

void WeaponGroups::set_current(int id)
{
	current = id;
}

void WeaponGroups::clear()
{
	delete_groups();
	send();
}

// Only into a group there is, when the hardpoint is not in it yet; then sent.
void WeaponGroups::add_weapon(int id, const char* hardpoint)
{
	int index = find(id);
	if (index == -1)
	{
		return;
	}

	WeaponGroup* group = groups[index];
	if (HasHardpoint(group, hardpoint))
	{
		return;
	}
	group->hardpoints.push_back(hardpoint);
	send();
}

// The hardpoint out of every group; then sent.
void WeaponGroups::remove_weapon(const char* hardpoint)
{
	for (WeaponGroup* group : groups)
	{
		std::vector<std::string>& hardpoints = group->hardpoints;
		for (size_t i = 0; i < hardpoints.size();)
		{
			if (!_stricmp(hardpoints[i].c_str(), hardpoint))
			{
				hardpoints.erase(hardpoints.begin() + i);
			}
			else
			{
				i++;
			}
		}
	}
	send();
}
