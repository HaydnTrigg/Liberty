#pragma once

#ifndef COSTUMEDESCRIPTIONS_H
#define COSTUMEDESCRIPTIONS_H

#include <list>
#include <map>
#include <string>

#include "Common.h"
#include "DetailSwitchTable.h"
#include "accessory.h"
#include "bodypart.h"

/*
 * CostumeDescriptions.h
 *
 * The costumes, body parts and accessories of the characters
 * (GetCostumeDescriptions() in Common.h), by name or id: load_bodyparts
 * reads bodyparts.ini, load_costumes costumes.ini. The copy constructor and
 * operator= are the implicit ones.
 */

class INI_Reader;
struct Costume;

// A costume of costumes.ini: its id, its gender (0: either), its body parts
// and accessories.
struct costume
{
	costume();
	~costume();

	void set_part(int type, const bodypart* part);

	unsigned long id;
	int gender;
	union
	{
		const bodypart* parts[4];			// by part type
		struct
		{
			const bodypart* body;
			const bodypart* head;
			const bodypart* leftHand;
			const bodypart* rightHand;
		};
	};
	const accessory* accessory[8];
	int accessories;
};

class COMMON_DEC CostumeDescriptions
{
public:
	CostumeDescriptions();
	~CostumeDescriptions();

	const accessory* find_accessory(unsigned long id) const;
	const accessory* find_accessory(const char* name) const;
	const bodypart* find_bodypart(int type, unsigned long id) const;
	const bodypart* find_bodypart(int type, const char* name) const;
	const costume* find_costume(unsigned long id) const;
	const costume* find_costume(const char* name) const;
	void get_costume(int id, Costume& result) const;
	void get_costume(const char* name, Costume& result) const;
	int get_costume_gender(const Costume& c) const;

	unsigned long find_costume_id(const char* name) const
	{
		unsigned long id = 0;
		const costume* found = find_costume(name);
		if (found != nullptr)
		{
			id = found->id;
		}
		return id;
	}

	int get_costume_gender(unsigned long id) const
	{
		int gender = 0;
		const costume* found = find_costume(id);
		if (found != nullptr)
		{
			gender = found->gender;
		}
		return gender;
	}

	const char* get_part_name(int type, unsigned long id) const
	{
		const char* name = nullptr;
		const bodypart* found = find_bodypart(type, id);
		if (found != nullptr)
		{
			name = found->get_name();
		}
		return name;
	}

	const char* get_part_mesh(int type, unsigned long id) const
	{
		const char* mesh = nullptr;
		const bodypart* found = find_bodypart(type, id);
		if (found != nullptr)
		{
			mesh = found->get_mesh();
		}
		return mesh;
	}

	unsigned long find_part_id(int type, const char* name) const
	{
		unsigned long id = 0;
		const bodypart* found = find_bodypart(type, name);
		if (found != nullptr)
		{
			id = found->get_name_crc();
		}
		return id;
	}

	unsigned long find_accessory_id(const char* name) const
	{
		unsigned long id = 0;
		const accessory* found = find_accessory(name);
		if (found != nullptr)
		{
			id = found->get_name_crc();
		}
		return id;
	}

	void load_bodyparts(const char* file);
	void load_costumes(const char* file);

private:
	void load_accessory(INI_Reader* ini);
	void load_bodypart(int type, int gender, DetailSwitchTable* table, INI_Reader* ini);
	void warn(INI_Reader* ini);

public:
	std::list<std::string> animations;			// [Animations] anim =
	std::list<std::string> preloads;			// [Animations] preload =
	std::list<std::list<std::string>> petalAnims;	// the parts' petal animations point into it
	std::list<DetailSwitchTable> switchTables;	// the parts' tables point into it
	std::map<unsigned long, bodypart> bodyparts[4];	// by part type: body, head, left hand, right hand
	std::map<unsigned long, accessory> accessories;
	std::map<unsigned long, costume> costumes;
};

#endif // COSTUMEDESCRIPTIONS_H
