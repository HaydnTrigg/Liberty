#pragma once

#ifndef EQUIPITEMCONVERT_H
#define EQUIPITEMCONVERT_H

#include <string.h>

#include <Common/CacheString.h>
#include <Common/EquipDesc.h>

#include "EquipListPacket.h"

/*
 * EquipItemConvert.h
 *
 * An item of equipment or cargo travels as a PacketEquipItem. The stubs that
 * send a list of the game's items (EquipDesc) and the handlers that receive
 * one convert them with these, on either side of a connection.
 *
 * The plain lists carry archetype, count, health, sub-object id and whether
 * the item is mounted; an item that sits on a hardpoint carries the hardpoint's
 * name, an internal one (in the cargo hold) none.
 */

// Gives the item a copy of the hardpoint's name.
inline void SetHardpoint(PacketEquipItem& item, const char* hardpoint)
{
	const size_t length = strlen(hardpoint) + 1;

	delete[] item.hardpoint;
	item.hardpointLength = static_cast<unsigned short>(length);
	item.hardpoint = new char[length];
	memcpy(item.hardpoint, hardpoint, length);
}

// The packets' form of an item (new).
inline PacketEquipItem* NewPacketEquipItem(const EquipDesc& desc)
{
	PacketEquipItem* const item = new PacketEquipItem;

	item->archID = desc.get_arch_id();
	item->count = desc.get_count();
	item->status = desc.get_status();
	item->id = desc.get_id();
	item->equipped = desc.is_equipped();
	if (!desc.is_internal())
	{
		SetHardpoint(*item, desc.get_hardpoint().value);
	}
	return item;
}

// The game's form of an item: one without a hardpoint is internal.
inline void GetEquipDesc(EquipDesc& desc, const PacketEquipItem& item)
{
	desc.set_arch_id(item.archID);
	desc.set_count(item.count);
	desc.set_status(item.status);
	desc.set_id(item.id);
	desc.set_equipped(item.equipped);
	if (item.hardpointLength > 0)
	{
		desc.set_hardpoint(CacheString(item.hardpoint));
	}
	else
	{
		desc.make_internal();
	}
}

#endif // EQUIPITEMCONVERT_H
