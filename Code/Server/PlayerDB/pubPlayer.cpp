#include <string.h>

#include <Common/CostumeDescriptions.h>
#include <Common/CostumeHint.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>

#include "PlayerDB/PlayerFiles.h"
#include "Space/GameObject.h"
#include "Space/SpaceDefs.h"
#include "StarSystem.h"

/*
 * pubPlayer.cpp
 *
 * pub::Player: the content's access to the players - their ship, cargo,
 * money and statistics, group, mission objectives and messages, camera and
 * costume. Most functions return -2 for a client that is not logged in.
 */

namespace
{
	// The costume parts of SetMonkey / SetRobot and the costume of SetTrent
	// (CreateID values).
	const unsigned int MONKEY_HEAD = 0x88DB0044;
	const unsigned int ROBOT_BODY = 0x8DFFC147;
	const unsigned int ROBOT_LEFT_HAND = 0x9DC4C883;
	const unsigned int ROBOT_RIGHT_HAND = 0x93582D4F;
	const int TRENT_COSTUME = static_cast<int>(0xB8249F07);
}

int pub::Player::MarkObj(unsigned int client, unsigned int object, int mark)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	GameObject* found;
	StarSystem* system;
	if (!FindObject(object, found, system) || found == nullptr)
	{
		return -3;
	}
	found->set_flag(client, mark);
	pClient->Send_FLPACKET_SERVER_MARKOBJ(client, object, mark);
	return 0;
}

int pub::Player::CfgInterfaceNotification(unsigned int client, unsigned int unknown, bool flag, int value)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	FLPACKET_CFGINTERFACENOTIFICATION info;
	info.unknown00 = unknown;
	info.unknown08 = flag;
	info.unknown04 = value;
	pClient->Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(client, info);
	return 0;
}

int pub::Player::GetSystem(const unsigned int& client, unsigned int& system)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	system = Players[client].system;
	return 0;
}

int pub::Player::GetShip(const unsigned int& client, unsigned int& ship)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	ship = Players[client].ship;
	return 0;
}

int pub::Player::GetShipID(const unsigned int& client, unsigned int& arch_id)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	arch_id = Players[client].shipArchetype;
	return 0;
}

int pub::Player::GetRep(const unsigned int& client, int& vibe)
{
	vibe = -1;
	if (!Players.is_valid(client))
	{
		return -2;
	}
	vibe = Players[client].reputation;
	return 0;
}

int pub::Player::GetBase(const unsigned int& client, unsigned int& base)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	base = Players[client].base;
	return 0;
}

int pub::Player::GetLocation(const unsigned int& client, unsigned int& location)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	location = Players[client].location;
	return 0;
}

int pub::Player::GetCharacter(const unsigned int& client, unsigned int& character)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	character = Players[client].unknown3FC;
	return 0;
}

int pub::Player::GetRelativeHealth(const unsigned int& client, float& health)
{
	health = -1.0f;
	if (!Players.is_valid(client))
	{
		return -2;
	}
	health = Players[client].get_relative_health();
	return 0;
}

int pub::Player::EnumerateCargo(const unsigned int& client, CargoEnumerator& enumerator)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	// The cargo, not the mounted equipment, as goods.
	for (const EquipDesc& item : Players[client].get_equip_desc_list().equip)
	{
		if (!item.is_equipped())
		{
			enumerator.cargo(Arch2Good(item.get_arch_id()), item.get_count(), item.get_id());
		}
	}
	return 0;
}

int pub::Player::GetRemainingHoldSize(const unsigned int& client, float& volume)
{
	unsigned int archID = 0;
	unsigned int holdSize = 0;
	GetShipID(client, archID);
	pub::GetCargoHoldSize(archID, holdSize);

	int result = -2;
	float occupied = 0.0f;
	if (Players.is_valid(client))
	{
		occupied = Players[client].get_equip_desc_list().get_cargo_space_occupied();
		result = 0;
	}
	volume = holdSize - occupied;
	return result;
}

int pub::Player::GetAssetValue(const unsigned int& client, float& value)
{
	// The ship and the cargo at the goods' prices (what is not a commodity at
	// a part of its price, by its health).
	value = 0.0f;
	unsigned int archID = 0;
	GetShipID(client, archID);
	if ((archID & ID_MASK) == 0)
	{
		return -2;
	}
	const GoodInfo* shipGood = GoodList_get()->find_by_ship_arch(archID);
	if (shipGood == nullptr)
	{
		return -2;
	}

	value = SHIP_VALUE * shipGood->price;
	for (const EquipDesc& item : Players[client].get_equip_desc_list().equip)
	{
		if ((item.get_arch_id() & ID_MASK) == 0)
		{
			continue;
		}
		const GoodInfo* good = GoodList::find_by_archetype(item.get_arch_id());
		if (good == nullptr)
		{
			continue;
		}
		if (good->multiCount)
		{
			value += item.get_count() * good->price;
		}
		else
		{
			value += static_cast<int>(item.get_status() * good->price) * item.get_count() * CARGO_VALUE;
		}
	}
	return 0;
}

int pub::Player::InspectCash(const unsigned int& client, int& cash)
{
	cash = 0;
	if (!Players.is_valid(client))
	{
		return -2;
	}
	cash = Players[client].get_money();
	return 0;
}

int pub::Player::AdjustCash(const unsigned int& client, int amount)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	// Money the content gives counts as earned.
	Players[client].adjust_cash(amount, true);
	return 0;
}

int pub::Player::GetRank(const unsigned int& client, int& rank)
{
	rank = 0;
	if (!Players.is_valid(client))
	{
		return -2;
	}
	rank = Players[client].get_rank();
	return 0;
}

int pub::Player::SetRank(unsigned int client, int rank)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Players[client].rank = rank;
	pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_3(client, client, rank);
	return 0;
}

int pub::Player::GetMoneyNeededToNextRank(const unsigned int& client, int& money)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	money = Players[client].moneyNeededToNextRank;
	return 0;
}

int pub::Player::SetMoneyNeededToNextRank(unsigned int client, int money)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Players[client].moneyNeededToNextRank = money;
	return 0;
}

int pub::Player::GetNumKills(const unsigned int& client, int& kills)
{
	if (!Players.is_valid(client))
	{
		kills = -1;
		return -2;
	}
	kills = Players[client].numKills;
	return 0;
}

int pub::Player::SetNumKills(const unsigned int& client, int kills)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	PlayerData& player = Players[client];
	player.numKills = kills;
	pClient->Send_FLPACKET_SERVER_SETNUMKILLS(player.client, kills);
	return 0;
}

int pub::Player::GetNumMissionSuccesses(const unsigned int& client, int& count)
{
	if (!Players.is_valid(client))
	{
		count = -1;
		return -2;
	}
	count = Players[client].numMissionSuccesses;
	return 0;
}

int pub::Player::SetNumMissionSuccesses(const unsigned int& client, int count)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	PlayerData& player = Players[client];
	player.numMissionSuccesses = count;
	pClient->Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(player.client, count);
	return 0;
}

int pub::Player::GetNumMissionFailures(const unsigned int& client, int& count)
{
	if (!Players.is_valid(client))
	{
		count = -1;
		return -2;
	}
	count = Players[client].numMissionFailures;
	return 0;
}

int pub::Player::SetNumMissionFailures(const unsigned int& client, int count)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	PlayerData& player = Players[client];
	player.numMissionFailures = count;
	pClient->Send_FLPACKET_SERVER_SETMISSIONFAILURES(player.client, count);
	return 0;
}

//-----------------------------------------------------------------------------
// Cargo and ship
//-----------------------------------------------------------------------------

int pub::Player::AddCargo(const unsigned int& client, const unsigned int& good, unsigned int count, float status,
	bool mission)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	if (status < 0.0f || status > 1.0f)
	{
		return -4;
	}

	// In space the ship gets it, docked the player's list.
	PlayerData& player = Players[client];
	if (player.ship != 0)
	{
		GameObject* object;
		StarSystem* system;
		if (!FindObject(player.ship, object, system))
		{
			return -2;
		}
		system->add_cargo(object, Good2Arch(good), count, status, mission);
		return 0;
	}
	player.add_cargo(Good2Arch(good), count, status, mission, true);
	return 0;
}

int pub::Player::RemoveCargo(const unsigned int& client, unsigned short id, unsigned int count)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	PlayerData& player = Players[client];
	if (player.ship != 0)
	{
		GameObject* object;
		StarSystem* system;
		if (!FindObject(player.ship, object, system))
		{
			return -2;
		}
		system->remove_cargo(object, id, count);
		return 0;
	}
	player.remove_item(id, count, true);
	return 0;
}

int pub::Player::SetShipAndLoadout(const unsigned int& client, unsigned int ship, const EquipDescVector& equipment)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	// The equipment gets new ids (set_equipment hands them out).
	PlayerData& player = Players[client];
	player.set_ship_archetype(ship);
	EquipDescList list;
	for (const EquipDesc& item : equipment.equip)
	{
		list.equip.push_back(item);
		list.equip.back().set_id(SUBOBJ_ID_NONE);
	}
	player.set_equipment(list);
	return 0;
}

int pub::Player::SetInitialPos(const unsigned int& client, const Vector& position)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Players[client].position = position;
	return 0;
}

int pub::Player::SetInitialOrnt(const unsigned int& client, const Matrix& orientation)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Players[client].orientation = orientation;
	return 0;
}

int pub::Player::ForceLand(unsigned int client, unsigned int base)
{
	Server.Dock(base, client);
	return 0;
}

//-----------------------------------------------------------------------------
// Missions
//-----------------------------------------------------------------------------

int pub::Player::DisplayMissionMessage(const unsigned int& client, const FmtStr& text, MissionMessageType type,
	bool flag)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	CSetMissionMessage message;
	message.text = text;
	message.unknown18 = type;

	// A message of type 0 skips the next auto save.
	PlayerData& player = Players[client];
	if (type == 0)
	{
		player.set_skip_autosave();
	}

	// To the player's group if asked and there is one.
	if (flag && player.group != nullptr)
	{
		player.group->SetMissionMessage(message);
	}
	else
	{
		pClient->Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(client, message);
	}
	return 0;
}

int pub::Player::SetMissionObjectives(const unsigned int& client, const unsigned int& unknown,
	const MissionObjective* objectives, unsigned int count, const FmtStr& title, unsigned char flag, const FmtStr& text)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	FLPACKET_SETMISSIONOBJECTIVES packet;
	packet.unknown00 = unknown;
	packet.objectiveCount = count;
	packet.unknown0C = title;
	packet.unknown3C = flag;
	packet.unknown24 = text;
	packet.objectives = count != 0 ? new FLPACKET_MISSIONOBJECTIVE[count] : nullptr;
	for (unsigned int i = 0; i < count; i++)
	{
		packet.objectives[i].text = objectives[i].text;
		packet.objectives[i].unknown18 = objectives[i].unknown00;
	}

	pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, packet);
	delete[] packet.objectives;
	return 0;
}

int pub::Player::ReplaceMissionObjective(const unsigned int& client, const unsigned int& unknown, unsigned int index,
	const MissionObjective& objective)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	FLPACKET_REPLACEMISSIONOBJECTIVE packet;
	packet.unknown00 = unknown;
	packet.unknown20 = static_cast<unsigned char>(index);
	packet.text = objective.text;
	packet.unknown1C = objective.unknown00;
	pClient->Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(client, packet);
	return 0;
}

int pub::Player::SetMissionObjectiveState(const unsigned int& client, const unsigned int& unknown, int state,
	unsigned int index)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	FLPACKET_SETMISSIONOBJECTIVESTATE packet;
	packet.unknown00 = unknown;
	packet.unknown04 = static_cast<unsigned char>(state);
	packet.unknown08 = index;
	pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(client, packet);
	return 0;
}

int pub::Player::GetMsnID(unsigned int client, unsigned int& mission)
{
	if (Players.is_valid(client))
	{
		mission = Players[client].missionID;
	}
	return 0;
}

int pub::Player::SetMsnID(unsigned int client, unsigned int mission, unsigned int set_by, bool flag,
	unsigned int unknown)
{
	if (Players.is_valid(client))
	{
		PlayerData& player = Players[client];
		player.missionID = mission;
		player.missionSetBy = set_by;
		if (flag)
		{
			pClient->Send_FLPACKET_SERVER_MISSIONSAVEA(player.client, unknown);
		}
		pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, mission, set_by);
	}
	return 0;
}

int pub::Player::SetStoryCue(const unsigned int& client, unsigned int cue)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	pClient->Send_FLPACKET_SERVER_SET_STORY_CUE(client, cue);
	return 0;
}

int pub::Player::SendNNMessage(unsigned int client, unsigned int message)
{
	if (message == 0 || !Players.is_valid(client))
	{
		return -4;
	}
	pClient->Send_FLPACKET_SERVER_SENDNNMESSAGE(client, message);
	return 0;
}

int pub::Player::PopUpDialog(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons)
{
	pClient->Send_FLPACKET_COMMON_POP_UP_DIALOG(client, title, text, buttons);
	return 0;
}

int pub::Player::ReturnBestPath(unsigned int client, const BestPath& path)
{
	pClient->Send_FLPACKET_COMMON_REQUEST_BEST_PATH(client, path);
	return 0;
}

int pub::Player::ReturnPlayerStats(unsigned int client, const PlayerStats& stats)
{
	pClient->Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(client, stats);
	return 0;
}

//-----------------------------------------------------------------------------
// Camera and costume
//-----------------------------------------------------------------------------

int pub::Player::SetCamera(unsigned int client, const Transform& transform, float fov, float unknown)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}

	FLPACKET_SETCAMERA packet;
	packet.unknown00 = transform.translation;
	packet.unknown0C = Quaternion(static_cast<const Matrix&>(transform));
	packet.unknown1C = fov;
	packet.unknown20 = unknown;
	pClient->Send_FLPACKET_SERVER_SET_CAMERA(client, packet);
	return 0;
}

int pub::Player::RevertCamera(unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	pClient->Send_FLPACKET_SERVER_REVERT_CAMERA(client);
	return 0;
}

int pub::Player::LoadHint(unsigned int client, const CostumeHint& hint)
{
	pClient->Send_FLPACKET_SERVER_LOADHINT(client, hint);
	return 0;
}

int pub::Player::SetMonkey(unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Players[client].baseCostume.head = MONKEY_HEAD;
	return 0;
}

int pub::Player::SetRobot(unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	Costume& costume = Players[client].baseCostume;
	costume.head = 0;
	costume.body = ROBOT_BODY;
	costume.leftHand = ROBOT_LEFT_HAND;
	costume.rightHand = ROBOT_RIGHT_HAND;
	return 0;
}

int pub::Player::SetTrent(unsigned int client)
{
	if (!Players.is_valid(client))
	{
		return -2;
	}
	GetCostumeDescriptions()->get_costume(TRENT_COSTUME, Players[client].baseCostume);
	return 0;
}

// As shipped: the gender, body and costume are fixed; the client is not
// looked up.
int pub::Player::GetGender(const unsigned int&, int& gender)
{
	gender = 1;
	return 0;
}

int pub::Player::GetBody(const unsigned int&, unsigned int& body)
{
	body = 0;
	return 0;
}

int pub::Player::SetCostume(const unsigned int&, int)
{
	return 0;
}

int pub::Player::GetName(unsigned int client, std::wstring& name)
{
	if (Players.is_valid(client))
	{
		const unsigned short* text = Players.GetActiveCharacterName(client);
		name = text != nullptr ? AsWide(text) : L"<bad name>";
	}
	return 0;
}

//-----------------------------------------------------------------------------
// Groups
//-----------------------------------------------------------------------------

// (As shipped, the group functions do not check the client.)

int pub::Player::GetGroupMembers(unsigned int client, std::vector<unsigned int>& members)
{
	// A player without a group is a group of one.
	CPlayerGroup* group = Players[client].group;
	if (group != nullptr)
	{
		group->StoreMemberList(members);
	}
	else
	{
		members.push_back(client);
	}
	return 0;
}

int pub::Player::GetGroupSize(unsigned int client, unsigned int& size)
{
	CPlayerGroup* group = Players[client].group;
	size = group != nullptr ? group->GetMemberCount() : 1;
	return 0;
}

int pub::Player::IsGroupMember(unsigned int client, unsigned int other, bool& member)
{
	if (client == other)
	{
		member = true;
		return 0;
	}
	CPlayerGroup* group = Players[client].group;
	member = group != nullptr && group->IsMember(other);
	return 0;
}

int pub::Player::RemoveFromGroup(unsigned int client)
{
	CPlayerGroup* group = Players[client].group;
	if (group == nullptr)
	{
		return -3;
	}
	group->DelMember(client);
	return 0;
}

int pub::Player::RewardGroup(unsigned int client, int money)
{
	CPlayerGroup* group = Players[client].group;
	if (group != nullptr)
	{
		group->RewardMembers(money);
	}
	else
	{
		AdjustCash(client, money);
	}
	return 0;
}
