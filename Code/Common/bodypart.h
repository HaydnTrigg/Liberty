#pragma once

#ifndef BODYPART_H
#define BODYPART_H

#include <list>
#include <string>

#include "Common.h"

/*
 * bodypart.h
 *
 * A body part of a character (CostumeDescriptions): the id of its name, its
 * mesh, its gender (0: either), its level of detail table and its petal
 * animations (both owned by CostumeDescriptions). The copy constructor and
 * operator= are the implicit ones.
 */

class DetailSwitchTable;

struct COMMON_DEC bodypart
{
	bodypart();
	~bodypart();

	int get_gender() const
	{
		return gender;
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

	std::list<std::string>* get_petal_anims() const
	{
		return petalAnims;
	}

	DetailSwitchTable* get_switch_table() const
	{
		return switchTable;
	}

	void init(const char* name, const char* meshName, int partGender, std::list<std::string>* anims, DetailSwitchTable* table);

	unsigned long id;						// the name's id
	std::string mesh;
	int gender;
	DetailSwitchTable* switchTable;
	std::list<std::string>* petalAnims;
};

#endif // BODYPART_H
