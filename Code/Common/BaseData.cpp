#include <stdio.h>

#include <DALib/DALib.h>

#include "BaseData.h"
#include "BaseDataList.h"
#include "Common.h"
#include "CommonInternal.h"
#include "GoodInfo.h"
#include "GoodList.h"
#include "INI_Reader.h"
#include "MarketGoodInfo.h"
#include "RoomData.h"
#include "Universe.h"
#include "weighted_vector.h"

/*
 * BaseData.cpp
 *
 * The bases' data: each base's ini file (its start room, prices and rooms)
 * and the markets of the market ini files. The ids of the rooms (and the
 * other locations of a base) are made from the base's id and the room's
 * nickname (MakeLocationID).
 */

// Common.dll exports the members of the zones' population vectors.
template class COMMON_DEC weighted_vector<unsigned int>;

namespace
{
	// The bases of the universe (BaseDataList_load makes them).
	BaseDataList* Bases = nullptr;
}

// The id of a location of a base: "<base id in hex>_<name>".
unsigned int MakeLocationID(unsigned int base, const char* name)
{
	// As shipped: a name of about 245 characters or more overruns the buffer.
	char buffer[256];
	sprintf(buffer, "%X_%s", base, name);
	return CreateID(buffer);
}

//-----------------------------------------------------------------------------
// MarketGoodInfo, BaseData
//-----------------------------------------------------------------------------

MarketGoodInfo::MarketGoodInfo() : goodID(0), price(1.0f), minimum(0), stock(0), transType(static_cast<TransactionType>(0)),
	rep(0.0f), rank(-1.0f)
{
}

BaseData::BaseData() : baseID(0), startLocation(0), priceVariance(0.0f), shipRepairCost(0.33f)
{
}

BaseData::~BaseData()
{
	for (RoomData* room : roomDataList)
	{
		delete room;
	}
}

// A good gets a market entry unless every value is the default
// (MarketGoodInfo's). Its price is the good's, scaled and cut to a whole
// number.
void BaseData::set_market_good(unsigned int goodID, int min, int stock, TransactionType transactionType, float priceScale,
	float rep, float rank)
{
	if (min == 0 && stock == 0 && transactionType == 0 && priceScale == 1.0 && rep == 0.0f && rank == -1.0f)
	{
		return;
	}

	MarketGoodInfo info;
	info.goodID = goodID;
	info.price = static_cast<float>(static_cast<int>(GoodList::find_by_id(goodID)->price * priceScale));
	info.minimum = min;
	info.stock = stock;
	info.transType = transactionType;
	info.rep = rep;
	info.rank = rank;
	market[goodID] = info;
}

void BaseData::read_Base_block(INI_Reader* ini)
{
	while (ini->read_value())
	{
		if (ini->is_value("nickname"))
		{
		}
		else if (ini->is_value("start_room"))
		{
			startLocation = MakeLocationID(baseID, ini->get_value_string());
		}
		else if (ini->is_value("price_variance"))
		{
			priceVariance = ini->get_value_float(0);
		}
		else if (ini->is_value("ship_repair_cost"))
		{
			shipRepairCost = ini->get_value_float(0);
		}
		else
		{
			COMMON_ERROR("Invalid ini data in file %s\n", ini->get_file_name());
		}
	}

	if (startLocation == 0)
	{
		COMMON_ERROR("No start room in base ini file %s\n", ini->get_file_name());
	}
}

// A [Room] block: the room's nickname and its ini file. The room is added
// even when either is missing (it is then not initialised).
void BaseData::read_Room_block(INI_Reader* ini)
{
	RoomData* room = new RoomData;
	roomDataList.push_back(room);

	std::string nickname;
	std::string file;
	while (ini->read_value())
	{
		if (ini->is_value("nickname"))
		{
			nickname = ini->get_value_string();
		}
		else if (ini->is_value("file"))
		{
			file = ini->get_value_string();
		}
		else
		{
			COMMON_ERROR("Invalid ini data in file %s\n", ini->get_name());
		}
	}

	if (!nickname.empty() && !file.empty())
	{
		room->init(get_base_id(), MakeLocationID(get_base_id(), nickname.c_str()), nickname.c_str(), file.c_str());
	}
	else
	{
		COMMON_ERROR("Invalid [Room] entry in ini file %s, nickname or file is missing\n", ini->get_name());
	}
}

void BaseData::read_from_ini(const char* file, unsigned int id)
{
	baseID = id;

	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		COMMON_ERROR("Cannot open base .ini file %s\n", path);
		return;
	}

	while (ini.read_header())
	{
		if (ini.is_header("Base") || ini.is_header("BaseInfo"))
		{
			read_Base_block(&ini);
		}
		else if (ini.is_header("Room"))
		{
			read_Room_block(&ini);
		}
		else
		{
			COMMON_ERROR("Invalid ini block in file %s\n", ini.get_file_name());
		}
	}
	ini.close();
}

//-----------------------------------------------------------------------------
// BaseDataList
//-----------------------------------------------------------------------------

BaseDataList::BaseDataList()
{
}

BaseDataList::~BaseDataList()
{
	for (BaseData* base : baseDataList)
	{
		delete base;
	}
}

// A BaseData for every base of the universe, read from the base's ini file;
// then the maps of the bases and their rooms.
void BaseDataList::load()
{
	for (Universe::IBase* universeBase = Universe::GetFirstBase(); universeBase != nullptr; universeBase = Universe::GetNextBase())
	{
		BaseData* base = new BaseData;
		baseDataList.push_back(base);

		const char* file = universeBase->get_file();
		if (file != nullptr && *file != 0)
		{
			base->read_from_ini(file, universeBase->get_id());
		}
		else
		{
			COMMON_ERROR("No ini file for base %u\n", universeBase->get_id());
		}
	}

	for (BaseData* base : baseDataList)
	{
		baseMap.insert(std::pair<const unsigned int, BaseData*>(base->baseID, base));
		for (RoomData* room : base->roomDataList)
		{
			roomMap.insert(std::pair<const unsigned int, RoomData*>(room->roomID, room));
		}
	}
}

// The [BaseGood] blocks of a market file:
//
//	base = nickname
//	MarketGood = good, rep, rank, min, stock, transaction type, price scale
//
// (a value after the price scale is read and dropped).
void BaseDataList::load_market_data(const char* file)
{
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		COMMON_ERROR("Cannot open market .ini file %s\n", path);
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("BaseGood"))
		{
			COMMON_WARNING("Unknown ini block [%s] in market .ini file %s - ignoring\n", ini.get_header_ptr(), path);
			continue;
		}

		BaseData* base = nullptr;
		while (ini.read_value())
		{
			if (ini.is_value("base"))
			{
				const char* name = ini.get_value_string();
				const unsigned int id = Universe::get_base_id(name);
				if (id == 0)
				{
					COMMON_WARNING("base name %s is unknown in market data file %s", name, path);
				}
				else
				{
					base = get_base_data(id);
				}
			}
			else if (ini.is_value("MarketGood"))
			{
				const GoodInfo* good = GoodList::find_by_nickname(ini.get_value_string(0));
				const unsigned int goodID = good != nullptr ? good->goodID : 0;

				int min = 0;
				int stock = 0;
				int transactionType = 0;
				float priceScale = 1.0f;
				float rep = 0.0f;
				float rank = -1.0f;
				if (!ini.is_value_empty(1))
				{
					rep = ini.get_value_float(1);
				}
				if (!ini.is_value_empty(2))
				{
					rank = ini.get_value_float(2);
				}
				if (!ini.is_value_empty(3))
				{
					min = ini.get_value_int(3);
				}
				if (!ini.is_value_empty(4))
				{
					stock = ini.get_value_int(4);
				}
				if (!ini.is_value_empty(5))
				{
					transactionType = ini.get_value_int(5);
				}
				if (!ini.is_value_empty(6))
				{
					priceScale = ini.get_value_float(6);
				}

				if (goodID != 0 && base != nullptr)
				{
					base->set_market_good(goodID, min, stock, static_cast<TransactionType>(transactionType), priceScale, rep, rank);
				}
			}
			else
			{
				COMMON_WARNING("Unknown ini data: [%s]  %s = %s in market .ini file - ignoring\n", ini.get_header_ptr(),
					ini.get_name_ptr(), ini.get_value_string());
			}
		}
	}
	ini.close();
}

// The base of an id (null, with an error, when there is none).
BaseData* BaseDataList::get_base_data(unsigned int base) const
{
	const auto it = baseMap.find(base);
	if (it == baseMap.end())
	{
		COMMON_ERROR("Could not find base %u\n", base);
		return nullptr;
	}
	return it->second;
}

// The room of an id (null, with an error, when there is none).
RoomData* BaseDataList::get_unloaded_room_data(unsigned int room) const
{
	const auto it = roomMap.find(room);
	if (it == roomMap.end())
	{
		COMMON_ERROR("Could not find room %u\n", room);
		return nullptr;
	}
	return it->second;
}

RoomData* BaseDataList::get_room_data(unsigned int room) const
{
	return get_unloaded_room_data(room);
}

//-----------------------------------------------------------------------------
// The global list
//-----------------------------------------------------------------------------

void BaseDataList_load()
{
	Bases = new BaseDataList;
	Bases->load();
}

void BaseDataList_load_market_data(const char* file_name)
{
	Bases->load_market_data(file_name);
}

void BaseDataList_destroy()
{
	delete Bases;
	Bases = nullptr;
}

BaseDataList* BaseDataList_get()
{
	return Bases;
}
