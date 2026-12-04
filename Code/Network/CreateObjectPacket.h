#pragma once

#ifndef CREATEOBJECTPACKET_H
#define CREATEOBJECTPACKET_H

#include <Common/CollisionGroupDesc.h>
#include <Common/Costume.h>
#include <Common/DamageList.h>

#include "DAPacket.h"
#include "EquipListPacket.h"
#include "PacketMath.h"

/*
 * CreateObjectPacket.h
 *
 * What FLPACKET_SERVER_CREATESHIP and FLPACKET_SERVER_CREATESOLAR have in
 * common: the values of a new object in space (CEqObjCreateInfo on either
 * side of the connection). To keep the packets small the archetypes travel as
 * their 16 bit ids, the orientation and the hit points as bytes, the
 * equipment list packed (a flag byte per item says which values follow) and
 * the collision groups as bytes; the value at 0x6C and the damage list travel
 * in single player only.
 */

// The looks of a pilot: the game's Costume with the accessories as a
// counted array.
struct PacketCostume
{
	PacketCostume() = default;

	~PacketCostume()
	{
		delete[] accessory;
	}

	PacketCostume(const PacketCostume&) = delete;

	// Takes the game's costume.
	PacketCostume& operator=(const Costume& other)
	{
		head = other.head;
		body = other.body;
		leftHand = other.leftHand;
		rightHand = other.rightHand;
		accessories = other.accessories;
		delete[] accessory;
		accessory = new unsigned int[other.accessories];
		for (int i = 0; i < other.accessories; i++)
		{
			accessory[i] = other.accessory[i];
		}
		return *this;
	}

	unsigned int head = 0;
	unsigned int body = 0;
	unsigned int leftHand = 0;			// (not transmitted by the create packets)
	unsigned int rightHand = 0;			// (not transmitted by the create packets)
	unsigned int accessories = 0;
	unsigned int* accessory = nullptr;	// new[]
};

class CDAPCreateObjectPacket : public CDAPacket
{
public:
	virtual ~CDAPCreateObjectPacket();

	unsigned int id = 0;
	unsigned int archID = 0;
	unsigned int unknown28 = 0;
	int rep = 0;					// the reputation instance (Reputation::Vibe)
	PacketCostume costume;
	unsigned int voiceID = 0;
	PacketVector pos;
	PacketQuaternion dir;
	int hitPoints = 0;
	unsigned int unknown6C = 0;		// single player only
	PacketEquipList equipment;
	CollisionGroupList groups;
	DamageList damage;				// single player only

protected:
	CDAPCreateObjectPacket() = default;

	// The common values in the stream.
	bool SerializeObject();
	bool UnSerializeObject();
};

#endif // CREATEOBJECTPACKET_H
