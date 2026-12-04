#pragma once

#ifndef EQUIPDESC_H
#define EQUIPDESC_H

#include "CacheString.h"
#include "Common.h"

/*
 * EquipDesc.h
 *
 * One item of a ship's equipment or cargo: its sub-object id, archetype,
 * hardpoint (CARGO_BAY_HP_NAME for cargo and internal equipment), whether it
 * is mounted, its health, the count and its owner. Items compare by id.
 */

struct COMMON_DEC EquipDesc
{
	EquipDesc();

	unsigned int get_arch_id() const
	{
		return archID;
	}

	int get_count() const
	{
		return count;
	}

	const CacheString& get_hardpoint() const
	{
		return hardpoint;
	}

	unsigned short get_id() const
	{
		return id;
	}

	int get_owner() const
	{
		return owner;
	}

	float get_status() const
	{
		return status;
	}

	bool get_temporary() const
	{
		return temporary;
	}

	bool is_equipped() const
	{
		return equipped;
	}

	void set_temporary(bool isTemporary)
	{
		temporary = isTemporary;
	}

	bool operator==(const EquipDesc& other) const
	{
		return id == other.id;
	}

	bool operator!=(const EquipDesc& other) const
	{
		return id != other.id;
	}

	bool operator<(const EquipDesc& other) const
	{
		return id < other.id;
	}

	bool operator>(const EquipDesc& other) const
	{
		return id > other.id;
	}

	float get_cargo_space_occupied() const;
	bool is_internal() const;
	void make_internal();
	void set_arch_id(unsigned int archID);
	void set_count(int count);
	void set_equipped(bool equipped);
	void set_hardpoint(const CacheString& hardpoint);
	void set_id(unsigned short id);
	void set_owner(int owner);
	void set_status(float status);

	// "BAY": the hardpoint of cargo and internal equipment.
	static const CacheString CARGO_BAY_HP_NAME;

	bool selected;				// the trade screen's selection (the client's; Common only copies it)
	unsigned short id;			// sub-object id
	unsigned int archID;
	CacheString hardpoint;
	bool equipped;
	float status;				// health, 0 .. 1
	int count;
	bool temporary;
	int owner;
};

#endif // EQUIPDESC_H
