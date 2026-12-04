#pragma once

#ifndef BASEDATA_H
#define BASEDATA_H

#include <list>
#include <map>

#include "Common.h"
#include "MarketGoodInfo.h"

/*
 * BaseData.h
 *
 * The data of one base: its id and the room a player starts in, its prices,
 * its market (by good) and its rooms. read_from_ini reads the base's ini
 * file; set_market_good adds a good to the market unless every value is the
 * default. The copy constructor and operator= are the implicit ones.
 */

class INI_Reader;
class RoomData;

class COMMON_DEC BaseData
{
public:
	BaseData();
	~BaseData();

	unsigned int get_base_id() const
	{
		return baseID;
	}

	const std::list<RoomData*>* get_const_room_data_list() const
	{
		return &roomDataList;
	}

	const std::map<unsigned int, MarketGoodInfo>* get_market() const
	{
		return &market;
	}

	float get_price_variance() const
	{
		return priceVariance;
	}

	std::list<RoomData*>* get_room_data_list()
	{
		return &roomDataList;
	}

	float get_ship_repair_cost() const
	{
		return shipRepairCost;
	}

	unsigned int get_start_location() const
	{
		return startLocation;
	}

	void read_from_ini(const char* file, unsigned int id);
	void set_market_good(unsigned int goodID, int min, int stock, TransactionType transactionType, float priceScale, float rep, float rank);

private:
	void read_Base_block(INI_Reader* ini);
	void read_Room_block(INI_Reader* ini);

public:
	unsigned int baseID;
	unsigned int startLocation;				// the room a player lands in
	float priceVariance;
	float shipRepairCost;					// 0.33 by default
	std::map<unsigned int, MarketGoodInfo> market;
	std::list<RoomData*> roomDataList;
};

#endif // BASEDATA_H
