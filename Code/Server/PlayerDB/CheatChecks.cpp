#include <stdio.h>
#include <string.h>
#include <wchar.h>

#include <string>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/BaseData.h>
#include <Common/BinaryRDLWriter.h>
#include <Common/GoodInfo.h>
#include <Common/GoodInfoList.h>
#include <Common/GoodList.h>
#include <Common/MarketGoodInfo.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>

#include "PlayerDB/PlayerFiles.h"
#include "Space/GameObject.h"
#include "Space/SpaceDefs.h"
#include "gf/BaseDB.h"

/*
 * CheatChecks.cpp
 *
 * The multiplayer server's checks against cheating (added by the 1.1 patch).
 * A ship that leaves the system is destroyed. When a character on a base is
 * saved, the server looks at what the player has: more than the player has
 * earned (the worth, which grows with the money the server gives and is set
 * to the assets when the player lands and trades), a ship or equipment the
 * base does not sell, equipment of a better class than the ship takes, more
 * cargo than the hold takes. A cheat is logged, told to every player, noted
 * in Accts\MultiPlayer\cheaters.log, and the player is disconnected and saves
 * no more.
 */

namespace
{
	// The farthest a ship may be from the centre of its system.
	const double MAX_DISTANCE = 750000.0;

	// GoodInfo::type of a ship.
	const int GOOD_SHIP = 3;

	// The cheats as the log names them (CheatReason).
	const char* const CHEAT_REASONS[] =
	{
		"None",
		"Ship Related",
		"Ship or Equipment not sold on base",
		"Equipment exceeds ship specs",
		"Ship capacity exceeded",
	};

	// The text the report starts with (CheatMessage.txt replaces it), and the
	// buffer of the chat message.
	wchar_t cheatMessage[80] = L"Possible cheating detected: ";
	char cheatChat[512];

	// The shield and gun hardpoint types, best class first, 0 at the end:
	// shield special 10 down to 1 (fighter, elite, freighter each), gun and
	// turret special 10 down to 1.
	const int SHIELD_CLASSES[] = { 46, 56, 66, 45, 55, 65, 44, 54, 64, 43, 53, 63, 42, 52, 62, 41, 51, 61, 40, 50, 60,
		39, 49, 59, 38, 48, 58, 37, 47, 57, 0 };
	const int GUN_CLASSES[] = { 24, 34, 23, 33, 22, 32, 21, 31, 20, 30, 19, 29, 18, 28, 17, 27, 16, 26, 15, 25, 0 };

	// The first type of a class list the ship has hardpoints for (0: none).
	int GetBestHardpointType(const Archetype::Ship* ship, const int* types)
	{
		for (int i = 0; types[i] != 0; i++)
		{
			if (ship->get_legal_hps(static_cast<HpAttachmentType>(types[i])) != nullptr)
			{
				return types[i];
			}
		}
		return 0;
	}

	// The position of a type in a class list (the end if it is not in it).
	int GetHardpointTypeIndex(const int* types, int type)
	{
		int i = 0;
		while (types[i] != type && types[i] != 0)
		{
			i++;
		}
		return i;
	}

	// The number of items of an archetype in a list (stacks of a million or
	// more are not counted).
	int CountItems(const EquipDescList& list, unsigned int arch_id)
	{
		int count = 0;
		for (const EquipDesc& item : list.equip)
		{
			if (item.get_arch_id() == arch_id && item.get_count() > 0 && item.get_count() < 1000000)
			{
				count += item.get_count();
			}
		}
		return count;
	}

	// A text in plain characters, for the logs.
	std::string Narrow(const unsigned short* text)
	{
		std::string narrow;
		for (; *text != 0; text++)
		{
			narrow += static_cast<char>(*text);
		}
		return narrow;
	}

	// The base a player is on (null: none, or no bases).
	BaseInfo* GetPlayerBase(unsigned int base)
	{
		if (base == 0)
		{
			return nullptr;
		}
		BaseDB* db = BaseDB::get();
		return db != nullptr ? db->get_base(base) : nullptr;
	}
}

void LoadCheatMessage()
{
	if (SinglePlayer())
	{
		return;
	}

	char path[MAX_PATH];
	char drive[_MAX_DRIVE];
	char dir[MAX_PATH];
	GetModuleFileNameA(nullptr, path, MAX_PATH);
	_splitpath(path, drive, dir, nullptr, nullptr);
	_makepath(path, drive, dir, "CheatMessage", "txt");

	// UTF-16 text, at most 79 characters.
	FILE* file = fopen(path, "rb");
	if (file == nullptr)
	{
		return;
	}
	wchar_t text[_countof(cheatMessage)];
	const size_t count = fread(text, sizeof(wchar_t), _countof(text), file);
	if (count != 0)
	{
		memcpy(cheatMessage, text, count * sizeof(wchar_t));
		cheatMessage[count < _countof(cheatMessage) - 1 ? count : _countof(cheatMessage) - 1] = 0;
	}
	fclose(file);
}

CheatReason FindCheat(PlayerData& player)
{
	if (player.base == 0)
	{
		return CHEAT_NONE;
	}
	if (player.equipment_exceeds_class())
	{
		return CHEAT_CLASS;
	}
	if (player.not_sold_on_base())
	{
		return CHEAT_NOT_SOLD;
	}
	if (player.get_asset_value() > player.worth)
	{
		return CHEAT_ASSETS;
	}
	if (player.is_overloaded())
	{
		return CHEAT_OVERLOADED;
	}
	return CHEAT_NONE;
}

void PlayerData::send_null_packet()
{
	// A null packet disconnects the client (multiplayer).
	if (!SinglePlayer())
	{
		pClient->SendPacket(client, nullptr);
	}
}

bool PlayerData::check_position(const Vector& position, double)
{
	if (SinglePlayer())
	{
		return true;
	}

	GameObject* object = static_cast<GameObject*>(GetObjRW(ship));
	if (object == nullptr)
	{
		return true;
	}

	const double x = position.x;
	const double y = position.y;
	const double z = position.z;
	if (x * x + y * y + z * z > MAX_DISTANCE * MAX_DISTANCE)
	{
		object->object_destroyed(FUSE, ship);
		return false;
	}
	return true;
}

void PlayerData::update_worth()
{
	worth = get_asset_value();
}

int PlayerData::get_asset_value()
{
	// The money, the cargo and the ship at the prices of the base the player is
	// on, each part clipped. (Off a base it is 0.)
	BaseInfo* info = GetPlayerBase(base);
	if (info == nullptr)
	{
		return 0;
	}

	int total = money;
	for (const EquipDesc& item : equipDescList.equip)
	{
		const unsigned int archID = item.get_arch_id();
		const unsigned int good = Arch2Good(archID);
		if (good == 0)
		{
			continue;
		}

		// Commodities at their price, the rest at a part of it (rounded).
		const float price = info->get_price(good);
		long long each;
		if (arch_is_combinable(archID))
		{
			each = static_cast<long long>(price);
		}
		else
		{
			each = static_cast<long long>(static_cast<double>(CARGO_VALUE) * price + static_cast<double>(0.499999f));
		}
		// (As shipped, an amount beyond 32 bits wraps.)
		const int amount = static_cast<int>(each * item.get_count());
		if (amount > MAX_MONEY || total > MAX_MONEY)
		{
			total = MAX_MONEY;
		}
		else
		{
			total += amount;
		}
	}

	int shipPrice = 0;
	if ((shipArchetype & ID_MASK) != 0)
	{
		const GoodInfo* shipGood = GoodList_get()->find_by_ship_arch(shipArchetype);
		if (shipGood != nullptr)
		{
			shipPrice = static_cast<int>(static_cast<double>(SHIP_VALUE) * info->get_price(shipGood->goodID));
		}
	}

	if (shipPrice > MAX_MONEY || total > MAX_MONEY)
	{
		return MAX_MONEY;
	}
	return total + shipPrice;
}

bool PlayerData::is_overloaded()
{
	const Archetype::Ship* archetype = Archetype::GetShip(shipArchetype);
	if (archetype == nullptr)
	{
		return false;
	}
	return equipDescList.get_cargo_space_occupied() > archetype->holdSize;
}

void PlayerData::store_landing_equipment()
{
	shipArchetypeWhenLanding = shipArchetype;
	shadowEquipDescList = equipDescList;
}

bool PlayerData::not_sold_on_base()
{
	BaseInfo* info = GetPlayerBase(base);
	if (info == nullptr)
	{
		return false;
	}

	// A ship bought here must be sold here; its loadout comes with it.
	EquipDescList shipEquipment;
	if (shipArchetypeWhenLanding != shipArchetype)
	{
		const GoodInfo* shipGood = nullptr;
		for (const auto& entry : info->data->market)
		{
			if (!IsSoldByBase(entry.second))
			{
				continue;
			}
			const GoodInfo* good = GoodList::find_by_id(entry.second.goodID);
			if (good == nullptr || good->type != GOOD_SHIP)
			{
				continue;
			}
			// (The shipped server expected the hull good to exist.)
			const GoodInfo* hull = GoodList::find_by_id(good->hullGoodID);
			if (hull != nullptr && hull->shipGoodID == shipArchetype)
			{
				shipGood = good;
				break;
			}
		}
		if (shipGood == nullptr)
		{
			return true;
		}
		shipEquipment = shipGood->loadout;
	}

	// What the player has more of than when landing (with the same ship: the
	// items it landed with are left out) must be sold here, or have come with
	// the new ship.
	EquipDescList equipment(equipDescList);
	if (shipArchetypeWhenLanding == shipArchetype)
	{
		for (const EquipDesc& item : equipDescList.equip)
		{
			if (shadowEquipDescList.find_equipment_item(item.get_id()) != nullptr)
			{
				equipment.remove_equipment_item(item.get_id(), -1);
			}
		}
	}

	for (const EquipDesc& item : equipment.equip)
	{
		const unsigned int archID = item.get_arch_id();
		if (Archetype::GetEquipment(archID) == nullptr)
		{
			return true;
		}

		const unsigned int good = Arch2Good(archID);
		const MarketGoodInfo* market = good != 0 ? info->get_market_good(good) : nullptr;
		if (market != nullptr && IsSoldByBase(*market))
		{
			continue;
		}

		if (CountItems(equipDescList, archID) > CountItems(shadowEquipDescList, archID))
		{
			if (shipArchetypeWhenLanding == shipArchetype || CountItems(shipEquipment, archID) <= 0)
			{
				return true;
			}
		}
	}
	return false;
}

bool PlayerData::equipment_exceeds_class()
{
	const Archetype::Ship* ship = Archetype::GetShip(shipArchetype);
	if (ship == nullptr)
	{
		return false;
	}

	// The best shield and gun classes the ship takes.
	const int shieldIndex = GetHardpointTypeIndex(SHIELD_CLASSES, GetBestHardpointType(ship, SHIELD_CLASSES));
	const int gunIndex = GetHardpointTypeIndex(GUN_CLASSES, GetBestHardpointType(ship, GUN_CLASSES));

	for (const EquipDesc& item : equipDescList.equip)
	{
		if (item.get_hardpoint() == EquipDesc::CARGO_BAY_HP_NAME)
		{
			continue;
		}
		const Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
		if (equipment == nullptr)
		{
			continue;
		}

		const Archetype::AClassType type = equipment->get_class_type();
		if (type == Archetype::SHIELD_GENERATOR)
		{
			if (GetHardpointTypeIndex(SHIELD_CLASSES, equipment->get_hp_type()) < shieldIndex)
			{
				return true;
			}
		}
		if (type == Archetype::GUN)
		{
			// A gun's class is the best of its hardpoint types.
			const Archetype::Gun* gun = static_cast<const Archetype::Gun*>(equipment);
			int best = 0;
			const int count = gun->get_number_of_hp_types();
			for (int i = 0; i < count; i++)
			{
				if (gun->get_hp_type_by_index(i) > best)
				{
					best = gun->get_hp_type_by_index(i);
				}
			}
			if (GetHardpointTypeIndex(GUN_CLASSES, best) < gunIndex)
			{
				return true;
			}
		}
	}
	return false;
}

void PlayerData::report_cheat(int reason)
{
	const std::string name = Narrow(get_character_name());
	const std::string accountText = Narrow(accountName);
	const char* reasonText = CHEAT_REASONS[reason];

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "LOG: Possible cheating detected (%s) by %s (%s)!", reasonText,
		name.c_str(), accountText.c_str());

	// To every player: the message and the character's name.
	RenderDisplayList rdl;
	rdl.nodes.push_back(RDLNodePtr(StyleNode(CHAT_STYLE_UNIVERSE)));
	rdl.nodes.push_back(RDLNodePtr(TextNode(AsU16(cheatMessage), -1)));
	rdl.nodes.push_back(RDLNodePtr(TextNode(get_character_name(), -1)));
	BinaryRDLWriter writer;
	unsigned int size;
	if (writer.write_buffer(rdl, cheatChat, sizeof(cheatChat), size))
	{
		Server.SubmitChat(CHAT_ID(), size, cheatChat, CHATID_UNIVERSE, -1);
	}

	// Into cheaters.log.
	char path[MAX_PATH];
	MakePath(path, GetAccountsPath(), "cheaters.log", nullptr);
	FILE* file = fopen(path, "a+");
	if (file != nullptr)
	{
		SYSTEMTIME time;
		GetLocalTime(&time);
		fprintf(file, "%d/%d/%d %.2d:%.2d:%.2d Possible cheating detected (", time.wMonth, time.wDay, time.wYear,
			time.wHour, time.wMinute, time.wSecond);
		fprintf(file, "%s) by %s(%s)\n", reasonText, name.c_str(), accountText.c_str());
		fclose(file);
	}
}
