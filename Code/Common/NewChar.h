#pragma once

#ifndef NEWCHAR_H
#define NEWCHAR_H

#include <set>
#include <string>
#include <vector>

#include "Common.h"

/*
 * NewChar.h
 *
 * The database of new characters (newcharacter.ini): the factions, the
 * starting packages (ship, loadout, money), the pilots (costumes, voice and
 * thumbnail) and the home bases a new character is made from.
 */

namespace NewChar
{
	// [Faction]
	struct Faction
	{
		unsigned int id;						// the nickname's id
		std::string nickname;						// the reputation group's nickname
		std::set<unsigned long> bases;			// base = (each also a Base record)
		std::set<unsigned long> packages;			// package =
		std::set<unsigned long> pilots;			// pilot =
	};

	// [Package]
	struct Package
	{
		unsigned int id;						// the nickname's id
		int stridName;
		int stridDesc;
		std::string ship;							// the ship archetype's nickname
		std::string loadout;						// the loadout's nickname
		int money;
	};

	// [Pilot]
	struct Pilot
	{
		unsigned int id;						// the nickname's id
		std::string baseCostume;					// body: the body costume
		std::vector<std::string> bodyAnims;			// body.anim = (a list)
		std::string commCostume;					// comm: the comm costume
		std::vector<std::string> commAnims;			// comm.anim = (a list)
		std::string voice;
		std::string thumb;
	};

	// A home base of a faction ([Faction] base = nickname).
	struct Base
	{
		unsigned int id;						// the nickname's id
		std::string nickname;
	};

	// What enumerate_factions calls for every faction; false stops it.
	typedef bool (*FactionCB)(unsigned int id, const Faction* faction, void* context);

	class IDatabase
	{
	public:
		virtual const Faction* find_faction(unsigned int id) = 0;
		virtual const Package* find_package(unsigned int id) = 0;
		virtual const Pilot* find_pilot(unsigned int id) = 0;
		virtual const Base* find_base(unsigned int id) = 0;
		virtual void enumerate_factions(FactionCB callback, void* context) = 0;
		virtual void clear() = 0;
		virtual bool add_faction(const Faction& faction) = 0;
		virtual bool add_package(const Package& package) = 0;
		virtual bool add_pilot(const Pilot& pilot) = 0;
		virtual bool add_base(const Base& base) = 0;
		virtual bool remove_faction(unsigned int id) = 0;
		virtual bool remove_package(unsigned int id) = 0;
		virtual bool remove_pilot(unsigned int id) = 0;
		virtual bool remove_base(unsigned int id) = 0;
		virtual bool load(const char* file) = 0;
		virtual bool save(const char* file) = 0;	// the database's returns false
	};

	COMMON_DEC extern IDatabase* TheDB;
}

#endif // NEWCHAR_H
