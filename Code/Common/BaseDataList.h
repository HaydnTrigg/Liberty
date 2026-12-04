#pragma once

#ifndef BASEDATALIST_H
#define BASEDATALIST_H

#include <list>
#include <map>

#include "Common.h"

/*
 * BaseDataList.h
 *
 * All bases (BaseDataList_get() in Common.h): the list of the BaseData and
 * the maps from base id to BaseData and from room id to RoomData. load reads
 * the bases of the universe, load_market_data a market ini file. The copy
 * constructor and operator= are the implicit ones.
 */

class BaseData;
class RoomData;

class COMMON_DEC BaseDataList
{
public:
	BaseDataList();
	~BaseDataList();

	BaseData* get_base_data(unsigned int base) const;

	std::list<BaseData*>* get_base_data_list()
	{
		return &baseDataList;
	}

	const std::list<BaseData*>* get_const_base_data_list() const
	{
		return &baseDataList;
	}

	RoomData* get_room_data(unsigned int room) const;
	RoomData* get_unloaded_room_data(unsigned int room) const;
	void load();
	void load_market_data(const char* file);

	std::list<BaseData*> baseDataList;
	std::map<unsigned int, BaseData*> baseMap;
	std::map<unsigned int, RoomData*> roomMap;
};

#endif // BASEDATALIST_H
