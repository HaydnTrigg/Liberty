#pragma once

#ifndef PETALINTERFACEDATABASE_H
#define PETALINTERFACEDATABASE_H

#include <map>
#include <string>
#include <vector>

#include "CacheString.h"
#include "Common.h"

/*
 * PetalInterfaceDatabase.h
 *
 * The petal database (PetalDB_get() in Common.h): the props of the base
 * rooms by category (get_category's 0 - 6) and nickname id, each with its
 * mesh and hardpoints. The copy constructor and operator= are the implicit
 * ones.
 */

class COMMON_DEC PetalInterfaceDatabase
{
public:
	// A record: the nickname's id (its key), the name and the hardpoints.
	struct petal_record
	{
		unsigned long id;
		std::string name;
		std::vector<UniqueCacheString> hardpoints;
	};

	PetalInterfaceDatabase();
	~PetalInterfaceDatabase();

	void destroy();
	const petal_record* find_record(int category, unsigned long id) const;
	static int get_category(const char* name);
	void load_from_ini(const char* file);

private:
	void add_record(int category, const char* nickname, const char* name, char** hardpoints, int count);

	std::map<unsigned long, petal_record> records[7];	// by category
};

#endif // PETALINTERFACEDATABASE_H
