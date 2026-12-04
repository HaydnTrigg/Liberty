#pragma once

#ifndef SUBOBJECTID_H
#define SUBOBJECTID_H

#include "Common.h"

/*
 * SubObjectID.h
 *
 * The sub-object ids of an object's parts: SUBOBJ_ID_NONE / ROOT / POWER
 * (Common.h, 0 - 2), then the ranges
 *
 *	[0x0003, 0x0021)	the collision groups
 *	[0x0021, 0xFFFF)	the equipment
 *	[0xFFF0, 0xFFFF)	the shields, the top of the equipment range
 *
 * Each maker hands out the next id of its range (it holds the last one).
 */

namespace SubObjectID
{
	class COMMON_DEC CollGroupIdMaker
	{
	public:
		CollGroupIdMaker();
		unsigned short CreateGroupID();
		void Reset();

	private:
		unsigned short lastID;
	};

	class COMMON_DEC EquipIdMaker
	{
	public:
		EquipIdMaker();
		unsigned short CreateEquipID();
		void Reset();

	private:
		unsigned short lastID;
	};

	class COMMON_DEC ShieldIdMaker
	{
	public:
		ShieldIdMaker();
		unsigned short CreateShieldID();
		void Reset();

	private:
		unsigned short lastID;
	};

	COMMON_DEC bool IsArchGroupID(unsigned short id);
	COMMON_DEC bool IsEquipID(unsigned short id);
	COMMON_DEC bool IsShieldEquipID(unsigned short id);
}

#endif // SUBOBJECTID_H
