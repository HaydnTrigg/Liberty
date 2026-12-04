#pragma once

#ifndef ACCESSORY_H
#define ACCESSORY_H

#include <list>
#include <string>

#include "Common.h"

/*
 * accessory.h
 *
 * An accessory of a character (CostumeDescriptions): the id of its name, its
 * mesh, the hardpoints it is attached by (its own and the character's) and
 * its materials. The copy constructor and operator= are the implicit ones.
 */

struct COMMON_DEC accessory
{
	accessory();
	~accessory();

	const char* get_accessory_hardpoint() const
	{
		return accessoryHardpoint.c_str();
	}

	const char* get_character_hardpoint() const
	{
		return characterHardpoint.c_str();
	}

	const std::list<std::string>& get_materials() const
	{
		return materials;
	}

	const char* get_mesh() const
	{
		return mesh.c_str();
	}

	// The name, printed from the id into a static buffer.
	const char* get_name() const;

	unsigned long get_name_crc() const
	{
		return id;
	}

	void init(const char* name, const char* meshName, const char* accessoryHardpoint, const char* characterHardpoint, const std::list<std::string>& materialList);

	unsigned long id;						// the name's id
	std::string mesh;
	std::string accessoryHardpoint;
	std::string characterHardpoint;
	std::list<std::string> materials;
};

#endif // ACCESSORY_H
