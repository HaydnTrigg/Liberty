#pragma once

#ifndef EQUIPLISTPACKET_H
#define EQUIPLISTPACKET_H

#include <list>

#include "DAPacket.h"

/*
 * EquipListPacket.h
 *
 * The packets' own form of a list of equipment or cargo (an EquipDescList on
 * either side of the connection): one small structure per item, held by
 * pointer. FLPACKET_SERVER_SETEQUIPMENT, _SETCARGO, _REMOTEOBJECTCARGOUPDATE
 * and FLPACKET_CLIENT_REQEQUIPMENT, _REQCARGO carry nothing else (or little
 * else) and share the base class CDAPEquipListPacket; the character list and
 * the create packets carry such lists too.
 */

struct PacketEquipItem
{
	PacketEquipItem() = default;

	~PacketEquipItem()
	{
		delete[] hardpoint;
	}

	PacketEquipItem(const PacketEquipItem&) = delete;
	PacketEquipItem& operator=(const PacketEquipItem&) = delete;

	unsigned int archID = 0;
	int count = 0;
	float status = 0.0f;
	unsigned short id = 0;				// sub-object id
	bool equipped = false;
	bool unknown0F = false;
	unsigned short hardpointLength = 0;	// with the terminator; 0: no hardpoint
	char* hardpoint = nullptr;			// new[]
};

typedef std::list<PacketEquipItem*> PacketEquipItems;

// The list owns its items.
class PacketEquipList
{
public:
	PacketEquipList() = default;
	~PacketEquipList();

	PacketEquipList(const PacketEquipList&) = delete;
	PacketEquipList& operator=(const PacketEquipList&) = delete;

	PacketEquipItems& GetItems()
	{
		return items;
	}

	const PacketEquipItems& GetItems() const
	{
		return items;
	}

	// Appends copies of the items of another list.
	void Copy(const PacketEquipList& other);

	// Appends the item and takes it over.
	void Add(PacketEquipItem* item);

private:
	PacketEquipItems items;
};

/*
 * A packet that is a list (or has one at its end). The list in the stream is
 * its count (16 bits) and per item the count, status, archetype, id, the two
 * flags and the hardpoint as a 16 bit length and the characters.
 */
class CDAPEquipListPacket : public CDAPacket
{
public:
	int Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written) override;
	int UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read) override;

	// Appends copies of the items of 'list' to the packet's list.
	void SetEquipment(const PacketEquipList& list);

	// Appends copies of the packet's items to 'list'.
	void GetEquipment(PacketEquipList& list) const;

	PacketEquipList equipment;

protected:
	bool SerializeList();
	bool UnSerializeList();
};

#endif // EQUIPLISTPACKET_H
