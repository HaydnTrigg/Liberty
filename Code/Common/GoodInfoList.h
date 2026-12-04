#pragma once

#ifndef GOODINFOLIST_H
#define GOODINFOLIST_H

#include <list>
#include <map>

#include "Common.h"

/*
 * GoodInfoList.h
 *
 * All goods (GoodList_get() in Common.h): the list of the GoodInfo and two
 * maps of them, by id and by archetype. load reads goods.ini. The copy
 * constructor and operator= are the implicit ones.
 */

class INI_Reader;
struct GoodInfo;

class COMMON_DEC GoodInfoList
{
public:
	GoodInfoList();
	~GoodInfoList();

	void destroy();
	const GoodInfo* find_by_archetype(unsigned int id) const;
	const GoodInfo* find_by_id(unsigned int id) const;
	const GoodInfo* find_by_name(const char* name) const;
	const GoodInfo* find_by_ship_arch(unsigned int ship) const;

	const std::list<GoodInfo*>* get_list() const
	{
		return &goods;
	}

	void load(const char* file);

private:
	void read_Good_block(INI_Reader* ini, GoodInfo* good);

public:
	std::list<GoodInfo*> goods;
	std::map<unsigned int, GoodInfo*> byID;
	std::map<unsigned int, GoodInfo*> byArchetype;
};

#endif // GOODINFOLIST_H
