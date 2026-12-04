#pragma once

#ifndef LOADOUT_H
#define LOADOUT_H

#include "Common.h"
#include "EquipDescVector.h"
#include "ID_String.h"
#include "SubObjectID.h"

/*
 * Loadout.h
 *
 * The loadouts of loadouts.ini: the equipment and cargo an object is made
 * with, by nickname id. Load reads a loadout file, Free forgets them all.
 */

class INI_Reader;
struct EquipDesc;

namespace Loadout
{
	// A loadout: its nickname's id, the equipment and the maker of the
	// equipment ids. The copy constructor and operator= are the implicit
	// ones.
	struct COMMON_DEC Map
	{
		Map()
		{
		}

		~Map()
		{
		}

		ID_String nickname;
		EquipDescVector equipment;			// the equipment and cargo
		SubObjectID::EquipIdMaker maker;	// what the equipment ids were made with
	};

	COMMON_DEC void Free();
	COMMON_DEC const Map* Get(unsigned int id);
	COMMON_DEC unsigned int GetID(const char* nickname);
	COMMON_DEC int Load(const char* file, bool unknown);
	COMMON_DEC bool ReadCargoLine(INI_Reader& ini, EquipDesc& item);
	COMMON_DEC bool ReadEquipLine(INI_Reader& ini, EquipDesc& item);
}

#endif // LOADOUT_H
