#include "FLPacketServer.h"

#include <wchar.h>

#include <memory>

#include <Common/Common.h>

#include "DAPacketFactory.h"

/*
 * FLPacketServer.cpp
 *
 * The packets the server sends (FLPACKET_SERVER_*), except
 * FLPACKET_SERVER_CHARACTERINFO (CharacterInfoPacket.cpp).
 *
 * Where this differs from the shipped readers:
 *   - SendComm refuses more than 8 accessories (PACKET_E_TOO_LONG); the
 *     shipped reader writes them past the end of the costume.
 *   - A text that cannot be read fails the packet. The shipped readers of
 *     ReplaceMissionObjective, SetMissionMessage, CreateSolar and (in single
 *     player) SetReputation ignore that and accept the packet with the size
 *     of a blob they did not read.
 *   - Names are read with a terminator behind them (PlayerList), and a
 *     negative name length (a length byte of 128 and more, read as a signed
 *     char) is refused by the bound test; the shipped readers refuse it
 *     through the allocation that fails (PACKET_E_OUT_OF_MEMORY) or a bound
 *     test that wraps around.
 */

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

CDAPConnectResponse::CDAPConnectResponse()
{
	SetType(FLPACKET_SERVER_CONNECTRESPONSE);
}

CDAPLoginResponse::CDAPLoginResponse()
{
	SetType(FLPACKET_SERVER_LOGINRESPONSE);
}

int CDAPLoginResponse::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(unknown20))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPLoginResponse::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(unknown20))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPCharSelectVerified::CDAPCharSelectVerified()
{
	SetType(FLPACKET_SERVER_CHARSELECTVERIFIED);
}

int CDAPCharSelectVerified::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<double>(unknown28) ||
		!Write<bool>(accepted))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCharSelectVerified::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<double>(unknown28) ||
		!Read<bool>(accepted))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPGFUpdateChar::CDAPGFUpdateChar()
{
	SetType(FLPACKET_SERVER_GFUPDATECHAR);
}

int CDAPGFUpdateChar::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	const Costume& costume = character.costume;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(character.id) ||
		!Write<unsigned int>(character.client) ||
		!Write<unsigned int>(character.room) ||
		!Write<unsigned int>(character.individualName) ||
		!Write<int>(character.affiliation) ||
		!WriteText(character.name) ||
		!Write<unsigned int>(costume.head) ||
		!Write<unsigned int>(costume.body) ||
		!Write<unsigned int>(costume.leftHand) ||
		!Write<unsigned int>(costume.rightHand) ||
		!Write<int>(costume.accessories) ||
		!WriteBytes(costume.accessory, costume.accessories * sizeof(unsigned int)) ||
		!WriteText(character.script) ||
		!Write<int>(character.behavior) ||
		!WriteText(character.placement) ||
		!Write<int>(character.occupancy) ||
		!Write<int>(character.posture) ||
		!Write<unsigned int>(character.voice))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFUpdateChar::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// A count of accessories out of 0 .. 8 is refused (the shipped reader
	// took the nearest and read on from there); the record must fill the size
	// exactly.
	const unsigned int end = stream.size + size;
	Costume& costume = character.costume;
	unsigned int accessories;
	if (!Read<unsigned int>(character.id) ||
		!Read<unsigned int>(character.client) ||
		!Read<unsigned int>(character.room) ||
		!Read<unsigned int>(character.individualName) ||
		!Read<int>(character.affiliation) ||
		!ReadText(character.name) ||
		!Read<unsigned int>(costume.head) ||
		!Read<unsigned int>(costume.body) ||
		!Read<unsigned int>(costume.leftHand) ||
		!Read<unsigned int>(costume.rightHand) ||
		!Read<unsigned int>(accessories))
	{
		return stream.error;
	}
	if (accessories > sizeof(costume.accessory) / sizeof(costume.accessory[0]))
	{
		return PACKET_E_TOO_LONG;
	}
	costume.accessories = accessories;
	if (!ReadBytes(costume.accessory, accessories * sizeof(unsigned int)) ||
		!ReadText(character.script) ||
		!Read<int>(character.behavior) ||
		!ReadText(character.placement) ||
		!Read<int>(character.occupancy) ||
		!Read<int>(character.posture) ||
		!Read<unsigned int>(character.voice))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	return EndRead(read);
}

CDAPGFCompleteCharList::CDAPGFCompleteCharList()
{
	SetType(FLPACKET_SERVER_GFCOMPLETECHARLIST);
}

CDAPGFDestroyCharacter::CDAPGFDestroyCharacter()
{
	SetType(FLPACKET_SERVER_GFDESTROYCHARACTER);
}

CDAPSetStartRoom::CDAPSetStartRoom()
{
	SetType(FLPACKET_SERVER_SETSTARTROOM);
}

//--------------------------------------------------------------------------//
// FLPACKET_SERVER_CREATESHIP, _CREATESOLAR
//--------------------------------------------------------------------------//

// The flag byte of FLPACKET_SERVER_CREATESHIP.
enum
{
	CREATESHIP_UNKNOWN9C = 0x01,
	CREATESHIP_UNKNOWNE8 = 0x02,
	CREATESHIP_PLAYER = 0x04,		// unknownBC, unknownC4 and the name follow instead of the two texts
};

CDAPCreateShip::CDAPCreateShip()
{
	SetType(FLPACKET_SERVER_CREATESHIP);
}

CDAPCreateShip::~CDAPCreateShip()
{
	delete[] name;
}

void CDAPCreateShip::SetName(const unsigned short* string)
{
	if (string != nullptr)
	{
		delete[] name;
		nameLength = static_cast<unsigned int>(wcslen(AsWide(string)));
		name = new unsigned short[nameLength + 1];
		memcpy(name, string, WideBytes(nameLength + 1));
	}
}

int CDAPCreateShip::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	unsigned char flags = 0;
	if (unknown9C)
	{
		flags |= CREATESHIP_UNKNOWN9C;
	}
	if (unknownBC != 0)
	{
		flags |= CREATESHIP_PLAYER;
	}
	if (unknownE8)
	{
		flags |= CREATESHIP_UNKNOWNE8;
	}

	if (!BeginWrite(*buffer, maxSize) ||
		!SerializeObject() ||
		!Write<unsigned char>(flags) ||
		!Write<PacketVector>(unknownA0) ||
		!Write<char>(PackUnit(unknownB8)) ||
		!Write<unsigned short>(unknownC0) ||
		!Write<unsigned char>(unknownC2))
	{
		return PACKET_E_WRITE;
	}

	const bool multiplayer = !SinglePlayer();
	if ((flags & CREATESHIP_PLAYER) != 0)
	{
		if (!Write<unsigned char>(static_cast<unsigned char>(unknownBC)) ||
			!Write<unsigned short>(unknownC4) ||
			(multiplayer && (!Write<unsigned char>(static_cast<unsigned char>(nameLength)) || !WriteBytes(name, WideBytes(nameLength)))))
		{
			return PACKET_E_WRITE;
		}
	}
	else if (multiplayer && (!WriteFmtStr(firstName) || !WriteFmtStr(secondName)))
	{
		return PACKET_E_WRITE;
	}

	if (multiplayer && (!Write<unsigned int>(affiliation) || !Write<char>(PackUnit(attitude))))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateShip::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned char flags;
	char packedB8;
	if (!UnSerializeObject() ||
		!Read<unsigned char>(flags))
	{
		return stream.error;
	}
	if ((flags & CREATESHIP_UNKNOWN9C) != 0)
	{
		unknown9C = true;
	}
	if ((flags & CREATESHIP_UNKNOWNE8) != 0)
	{
		unknownE8 = true;
	}
	if (!Read<PacketVector>(unknownA0) ||
		!Read<char>(packedB8) ||
		!Read<unsigned short>(unknownC0) ||
		!Read<unsigned char>(unknownC2))
	{
		return stream.error;
	}
	unknownB8 = UnpackUnit(packedB8);

	const bool multiplayer = !SinglePlayer();
	if ((flags & CREATESHIP_PLAYER) != 0)
	{
		if (!Read<unsigned char>(unknownBC) ||
			!Read<unsigned short>(unknownC4))
		{
			return stream.error;
		}
		if (multiplayer)
		{
			// (The length byte is signed.)
			char length;
			if (!Read<char>(length))
			{
				return stream.error;
			}
			nameLength = static_cast<unsigned int>(static_cast<int>(length));
			delete[] name;
			if (!ReadArray(name, nameLength))
			{
				return stream.error;
			}
		}
	}
	else if (multiplayer && (!ReadFmtStr(firstName) || !ReadFmtStr(secondName)))
	{
		return stream.error;
	}

	if (multiplayer)
	{
		char packedAttitude;
		if (!Read<unsigned int>(affiliation) ||
			!Read<char>(packedAttitude))
		{
			return stream.error;
		}
		attitude = UnpackUnit(packedAttitude);
	}
	return EndRead(read);
}

CDAPCreateSolar::CDAPCreateSolar()
{
	SetType(FLPACKET_SERVER_CREATESOLAR);
}

int CDAPCreateSolar::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!SerializeObject() ||
		!Write<unsigned char>(unknown9C) ||
		!Write<unsigned char>(unknown9D))
	{
		return PACKET_E_WRITE;
	}
	if (!SinglePlayer() &&
		(!Write<unsigned int>(affiliation) ||
		!Write<char>(PackUnit(attitude)) ||
		!WriteFmtStr(firstName) ||
		!WriteFmtStr(secondName)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateSolar::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!UnSerializeObject() ||
		!Read<bool>(unknown9C) ||
		!Read<bool>(unknown9D))
	{
		return stream.error;
	}
	if (!SinglePlayer())
	{
		char packedAttitude;
		if (!Read<unsigned int>(affiliation) ||
			!Read<char>(packedAttitude))
		{
			return stream.error;
		}
		attitude = UnpackUnit(packedAttitude);
		if (!ReadFmtStr(firstName) ||
			!ReadFmtStr(secondName))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_SERVER_CREATEGUIDED, _CREATEMINE, _CREATECOUNTER, _CREATELOOT
//--------------------------------------------------------------------------//

CDAPCreateGuided::CDAPCreateGuided()
{
	SetType(FLPACKET_SERVER_CREATEGUIDED);
}

int CDAPCreateGuided::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned short>(Archetype::LargeIDToSmallID(unknown24)) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned short>(unknown2C) ||
		!Write<unsigned int>(unknown30) ||
		!Write<unsigned short>(unknown34) ||
		!Write<unsigned int>(unknown38) ||
		!Write<PacketVector>(unknown3C) ||
		!Write<char>(PackUnit(unknown48.x)) ||
		!Write<char>(PackUnit(unknown48.y)) ||
		!Write<char>(PackUnit(unknown48.z)) ||
		!Write<char>(PackUnit(unknown48.w)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateGuided::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unknown20 = 0;

	unsigned short smallID;
	if (!Read<unsigned short>(smallID))
	{
		return stream.error;
	}
	unknown24 = Archetype::SmallIDToLargeID(smallID);

	char x, y, z, w;
	if (!Read<unsigned int>(unknown28) ||
		!Read<unsigned short>(unknown2C) ||
		!Read<unsigned int>(unknown30) ||
		!Read<unsigned short>(unknown34) ||
		!Read<unsigned int>(unknown38) ||
		!Read<PacketVector>(unknown3C) ||
		!Read<char>(x) ||
		!Read<char>(y) ||
		!Read<char>(z) ||
		!Read<char>(w))
	{
		return stream.error;
	}
	unknown48.x = UnpackUnit(x);
	unknown48.y = UnpackUnit(y);
	unknown48.z = UnpackUnit(z);
	unknown48.w = UnpackUnit(w);
	return EndRead(read);
}

CDAPCreateMine::CDAPCreateMine()
{
	SetType(FLPACKET_SERVER_CREATEMINE);
}

int CDAPCreateMine::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(Archetype::LargeIDToSmallID(unknown24)) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned short>(unknown2C) ||
		!Write<PacketVector>(unknown40))
	{
		return PACKET_E_WRITE;
	}
	if (SinglePlayer() &&
		(!Write<PacketQuaternion>(unknown30) ||
		!Write<PacketVector>(unknown4C) ||
		!Write<PacketVector>(unknown58)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateMine::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned short smallID;
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(smallID))
	{
		return stream.error;
	}
	unknown24 = Archetype::SmallIDToLargeID(smallID);

	if (!Read<unsigned int>(unknown28) ||
		!Read<unsigned short>(unknown2C) ||
		!Read<PacketVector>(unknown40))
	{
		return stream.error;
	}
	if (SinglePlayer() &&
		(!Read<PacketQuaternion>(unknown30) ||
		!Read<PacketVector>(unknown4C) ||
		!Read<PacketVector>(unknown58)))
	{
		return stream.error;
	}
	unknown64 = 0;
	return EndRead(read);
}

CDAPCreateCounter::CDAPCreateCounter() : unknown30(SUBOBJ_ID_NONE)
{
	SetType(FLPACKET_SERVER_CREATECOUNTER);
}

int CDAPCreateCounter::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C) ||
		!Write<unsigned short>(unknown30) ||
		!Write<PacketQuaternion>(unknown34) ||
		!Write<PacketVector>(unknown44) ||
		!Write<PacketVector>(unknown50) ||
		!Write<PacketVector>(unknown5C))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateCounter::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C) ||
		!Read<unsigned short>(unknown30) ||
		!Read<PacketQuaternion>(unknown34) ||
		!Read<PacketVector>(unknown44) ||
		!Read<PacketVector>(unknown50) ||
		!Read<PacketVector>(unknown5C))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPCreateLoot::CDAPCreateLoot()
{
	SetType(FLPACKET_SERVER_CREATELOOT);
}

int CDAPCreateLoot::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned char count = static_cast<unsigned char>(items.size());
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24) ||
		!Write<unsigned char>(count))
	{
		return PACKET_E_WRITE;
	}

	// (A count of 256 and more wraps, and the items are left out.)
	if (count > 0)
	{
		const bool singlePlayer = SinglePlayer();
		for (const Item& item : items)
		{
			if (!Write<unsigned int>(item.unknown00) ||
				!Write<unsigned short>(Archetype::LargeIDToSmallID(item.unknown04)) ||
				!Write<float>(item.unknown08) ||
				!Write<unsigned short>(item.unknown0C) ||
				!Write<unsigned short>(Archetype::LargeIDToSmallID(item.unknown10)) ||
				!Write<float>(item.unknown14) ||
				!Write<unsigned int>(item.unknown18) ||
				!Write<PacketVector>(item.unknown1C) ||
				(singlePlayer && (!Write<PacketVector>(item.unknown28) || !Write<PacketQuaternion>(item.unknown34))) ||
				!Write<unsigned char>(item.unknown44) ||
				!Write<unsigned char>(item.unknown45))
			{
				return PACKET_E_WRITE;
			}
		}
	}
	return EndWrite(written);
}

int CDAPCreateLoot::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned char count;
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24) ||
		!Read<unsigned char>(count))
	{
		return stream.error;
	}

	const bool singlePlayer = SinglePlayer();
	for (unsigned int i = 0; i < count; i++)
	{
		Item item;
		unsigned short smallID04;
		unsigned short smallID10;
		if (!Read<unsigned int>(item.unknown00) ||
			!Read<unsigned short>(smallID04) ||
			!Read<float>(item.unknown08) ||
			!Read<unsigned short>(item.unknown0C) ||
			!Read<unsigned short>(smallID10) ||
			!Read<float>(item.unknown14) ||
			!Read<unsigned int>(item.unknown18) ||
			!Read<PacketVector>(item.unknown1C) ||
			(singlePlayer && (!Read<PacketVector>(item.unknown28) || !Read<PacketQuaternion>(item.unknown34))) ||
			!Read<bool>(item.unknown44) ||
			!Read<bool>(item.unknown45))
		{
			return stream.error;
		}
		item.unknown04 = Archetype::SmallIDToLargeID(smallID04);
		item.unknown10 = Archetype::SmallIDToLargeID(smallID10);
		items.push_back(item);
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Other objects in space
//--------------------------------------------------------------------------//

CDAPExplodeAsteroidMine::CDAPExplodeAsteroidMine()
{
	SetType(FLPACKET_SERVER_EXPLODEASTEROIDMINE);
}

int CDAPExplodeAsteroidMine::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<PacketVector>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPExplodeAsteroidMine::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<PacketVector>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPDamageSpaceObj::CDAPDamageSpaceObj()
{
	SetType(FLPACKET_SERVER_DAMAGEOBJECT);
}

int CDAPDamageSpaceObj::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<bool>(damage.destroyed) ||
		!Write<int>(damage.cause) ||
		!Write<unsigned int>(damage.inflictorID) ||
		!Write<unsigned short>(static_cast<unsigned short>(damage.damageEntries.size())))
	{
		return PACKET_E_WRITE;
	}
	for (const DamageEntry& entry : damage.damageEntries)
	{
		if (!Write<unsigned short>(entry.subObj) ||
			!Write<unsigned char>(static_cast<unsigned char>(entry.fate)) ||
			!Write<float>(entry.health))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPDamageSpaceObj::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned short count;
	if (!Read<unsigned int>(unknown20) ||
		!Read<bool>(damage.destroyed) ||
		!Read<int>(damage.cause) ||
		!Read<unsigned int>(damage.inflictorID) ||
		!Read<unsigned short>(count))
	{
		return stream.error;
	}
	for (unsigned int i = 0; i < count; i++)
	{
		DamageEntry entry;
		unsigned char fate;
		if (!Read<unsigned short>(entry.subObj) ||
			!Read<unsigned char>(fate) ||
			!Read<float>(entry.health))
		{
			return stream.error;
		}
		entry.fate = static_cast<DamageEntry::SubObjFate>(fate);
		damage.damageEntries.push_back(entry);
	}
	return EndRead(read);
}

CDAPDestroyObject::CDAPDestroyObject()
{
	SetType(FLPACKET_SERVER_DESTROYOBJECT);
}

int CDAPDestroyObject::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDestroyObject::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPActivateObject::CDAPActivateObject()
{
	SetType(FLPACKET_SERVER_ACTIVATEOBJECT);
}

int CDAPActivateObject::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24) ||
		!Write<unsigned int>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPActivateObject::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24) ||
		!Read<unsigned int>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPItemTractored::CDAPItemTractored()
{
	SetType(FLPACKET_SERVER_ITEMTRACTORED);
}

int CDAPItemTractored::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned short>(unknown28) ||
		!Write<unsigned short>(unknown2A))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPItemTractored::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned short>(unknown28) ||
		!Read<unsigned short>(unknown2A))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRepairObject::CDAPRepairObject()
{
	SetType(FLPACKET_SERVER_REPAIROBJECT);
}

CDAPSetHullStatus::CDAPSetHullStatus()
{
	SetType(FLPACKET_SERVER_SETHULLSTATUS);
}

CDAPSetCollisionGroups::CDAPSetCollisionGroups()
{
	SetType(FLPACKET_SERVER_SETCOLLISIONGROUPS);
}

CDAPSetGuidedTarget::CDAPSetGuidedTarget()
{
	SetType(FLPACKET_SERVER_SETGUIDEDTARGET);
}

int CDAPSetGuidedTarget::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned short>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetGuidedTarget::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned short>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPBurnFuse::CDAPBurnFuse() : unknown2C(SUBOBJ_ID_NONE)
{
	SetType(FLPACKET_SERVER_BURNFUSE);
}

int CDAPBurnFuse::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned short>(unknown2C) ||
		!Write<float>(unknown30) ||
		!Write<float>(unknown34) ||
		!Write<unsigned char>(unknown38))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPBurnFuse::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned short>(unknown2C) ||
		!Read<float>(unknown30) ||
		!Read<float>(unknown34) ||
		!Read<unsigned char>(unknown38))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPFormationUpdate::CDAPFormationUpdate()
{
	SetType(FLPACKET_SERVER_FORMATION_UPDATE);
}

int CDAPFormationUpdate::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<PacketVector>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPFormationUpdate::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<PacketVector>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetDirective::CDAPSetDirective()
{
	SetType(FLPACKET_SERVER_SETDIRECTIVE);
}

int CDAPSetDirective::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!WriteBytes(&directive, sizeof(directive)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetDirective::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!ReadBytes(&directive, sizeof(directive)))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPUseItem::CDAPUseItem()
{
	SetType(FLPACKET_SERVER_USE_ITEM);
}

int CDAPUseItem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(unknown24) ||
		!Write<unsigned short>(unknown26))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPUseItem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(unknown24) ||
		!Read<unsigned short>(unknown26))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPMarkObj::CDAPMarkObj()
{
	SetType(FLPACKET_SERVER_MARKOBJ);
}

int CDAPMarkObj::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPMarkObj::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_SERVER_MISCOBJUPDATE
//--------------------------------------------------------------------------//

CDAPMiscObjUpdate::CDAPMiscObjUpdate()
{
	SetType(FLPACKET_SERVER_MISCOBJUPDATE);
}

void CDAPMiscObjUpdate::SetUnknown28(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN28;
	unknown28 = value;
}

void CDAPMiscObjUpdate::SetUnknown24(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN24;
	unknown24 = value;
}

void CDAPMiscObjUpdate::SetUnknown54(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN54;
	unknown54 = value;
}

void CDAPMiscObjUpdate::SetUnknown34(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN34;
	unknown34 = value;
}

void CDAPMiscObjUpdate::SetUnknown38(unsigned int value1, unsigned int value2)
{
	flags |= MISCOBJ_UNKNOWN38;
	unknown38 = value1;
	unknown3C = value2;
}

void CDAPMiscObjUpdate::SetUnknown40(const std::wstring& value)
{
	flags |= MISCOBJ_UNKNOWN40;
	unknown40 = value;
}

void CDAPMiscObjUpdate::SetUnknown30(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN30;
	unknown30 = value;
}

void CDAPMiscObjUpdate::SetUnknown2C(unsigned short value)
{
	flags |= MISCOBJ_UNKNOWN2C;
	unknown2C = value;
}

void CDAPMiscObjUpdate::AddUnknown5C(unsigned int value)
{
	flags |= MISCOBJ_UNKNOWN58;
	unknown58.push_back(value);
	unknown68 = static_cast<unsigned char>(unknown58.size());
}

int CDAPMiscObjUpdate::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned short>(flags) ||
		((flags & MISCOBJ_UNKNOWN28) != 0 && !Write<unsigned int>(unknown28)) ||
		((flags & MISCOBJ_UNKNOWN24) != 0 && !Write<unsigned int>(unknown24)) ||
		((flags & MISCOBJ_UNKNOWN34) != 0 && !Write<unsigned int>(unknown34)) ||
		((flags & MISCOBJ_UNKNOWN38) != 0 && (!Write<unsigned int>(unknown38) || !Write<unsigned int>(unknown3C))))
	{
		return PACKET_E_WRITE;
	}

	if ((flags & MISCOBJ_UNKNOWN40) != 0)
	{
		const unsigned short length = static_cast<unsigned short>(unknown40.size());
		if (!Write<unsigned short>(length) ||
			!WriteBytes(unknown40.c_str(), WideBytes(length)))
		{
			return PACKET_E_WRITE;
		}
	}

	if (((flags & MISCOBJ_UNKNOWN54) != 0 && !Write<unsigned int>(unknown54)) ||
		((flags & MISCOBJ_UNKNOWN2C) != 0 && !Write<unsigned short>(unknown2C)) ||
		((flags & MISCOBJ_UNKNOWN30) != 0 && !Write<unsigned int>(unknown30)))
	{
		return PACKET_E_WRITE;
	}

	// The count byte is unknown68; the values that follow are the list's
	// (AddUnknown5C keeps the two equal).
	if ((flags & MISCOBJ_UNKNOWN58) != 0)
	{
		if (!Write<unsigned char>(unknown68))
		{
			return PACKET_E_WRITE;
		}
		for (unsigned int value : unknown58)
		{
			if (!Write<unsigned int>(value))
			{
				return PACKET_E_WRITE;
			}
		}
	}
	return EndWrite(written);
}

int CDAPMiscObjUpdate::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned short>(flags) ||
		((flags & MISCOBJ_UNKNOWN28) != 0 && !Read<unsigned int>(unknown28)) ||
		((flags & MISCOBJ_UNKNOWN24) != 0 && !Read<unsigned int>(unknown24)) ||
		((flags & MISCOBJ_UNKNOWN34) != 0 && !Read<unsigned int>(unknown34)) ||
		((flags & MISCOBJ_UNKNOWN38) != 0 && (!Read<unsigned int>(unknown38) || !Read<unsigned int>(unknown3C))))
	{
		return stream.error;
	}

	if ((flags & MISCOBJ_UNKNOWN40) != 0)
	{
		// The text ends at its first 0 (it is taken as a C string).
		unsigned short length;
		unsigned short* text;
		if (!Read<unsigned short>(length) ||
			!ReadArray(text, length))
		{
			return stream.error;
		}
		unknown40 = AsWide(text);
		delete[] text;
	}

	if (((flags & MISCOBJ_UNKNOWN54) != 0 && !Read<unsigned int>(unknown54)) ||
		((flags & MISCOBJ_UNKNOWN2C) != 0 && !Read<unsigned short>(unknown2C)) ||
		((flags & MISCOBJ_UNKNOWN30) != 0 && !Read<unsigned int>(unknown30)))
	{
		return stream.error;
	}

	if ((flags & MISCOBJ_UNKNOWN58) != 0)
	{
		if (!Read<unsigned char>(unknown68))
		{
			return stream.error;
		}
		for (unsigned int i = 0; i < unknown68; i++)
		{
			unsigned int value;
			if (!Read<unsigned int>(value))
			{
				return stream.error;
			}
			unknown58.push_back(value);
		}
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Cargo of other objects
//--------------------------------------------------------------------------//

CDAPObjectCargoUpdate::CDAPObjectCargoUpdate()
{
	SetType(FLPACKET_SERVER_OBJECTCARGOUPDATE);
}

int CDAPObjectCargoUpdate::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned short>(unknown28) ||
		!Write<unsigned short>(unknown2A) ||
		!Write<float>(unknown2C) ||
		!Write<unsigned char>(unknown30))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPObjectCargoUpdate::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned short>(unknown28) ||
		!Read<unsigned short>(unknown2A) ||
		!Read<float>(unknown2C) ||
		!Read<unsigned char>(unknown30))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRemoteObjectCargoUpdate::CDAPRemoteObjectCargoUpdate()
{
	SetType(FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE);
}

int CDAPRemoteObjectCargoUpdate::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned char>(unknown24) ||
		!SerializeList())
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRemoteObjectCargoUpdate::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown28) ||
		!Read<unsigned char>(unknown24) ||
		!UnSerializeList())
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPScanNotify::CDAPScanNotify()
{
	SetType(FLPACKET_SERVER_SCANNOTIFY);
}

//--------------------------------------------------------------------------//
// Launch, docking, systems
//--------------------------------------------------------------------------//

CDAPLaunch::CDAPLaunch()
{
	SetType(FLPACKET_SERVER_LAUNCH);
}

int CDAPLaunch::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<PacketVector>(unknown2C) ||
		!Write<PacketQuaternion>(unknown38))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPLaunch::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<PacketVector>(unknown2C) ||
		!Read<PacketQuaternion>(unknown38))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPLand::CDAPLand()
{
	SetType(FLPACKET_SERVER_LAND);
}

CDAPSystemSwitchOut::CDAPSystemSwitchOut()
{
	SetType(FLPACKET_SERVER_SYSTEM_SWITCH_OUT);
}

CDAPSystemSwitchIn::CDAPSystemSwitchIn()
{
	SetType(FLPACKET_SERVER_SYSTEM_SWITCH_IN);
}

int CDAPSystemSwitchIn::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<PacketVector>(unknown28) ||
		!Write<PacketQuaternion>(unknown34))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSystemSwitchIn::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<PacketVector>(unknown28) ||
		!Read<PacketQuaternion>(unknown34))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestCreateShipResp::CDAPRequestCreateShipResp()
{
	SetType(FLPACKET_SERVER_REQUESTCREATESHIPRESP);
}

int CDAPRequestCreateShipResp::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<bool>(unknown20) ||
		!Write<unsigned int>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestCreateShipResp::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<bool>(unknown20) ||
		!Read<unsigned int>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Equipment, cargo, money
//--------------------------------------------------------------------------//

CDAPSetShipArch::CDAPSetShipArch()
{
	SetType(FLPACKET_SERVER_SETSHIPARCH);
}

CDAPSetEquipment::CDAPSetEquipment()
{
	SetType(FLPACKET_SERVER_SETEQUIPMENT);
}

CDAPSetCargo::CDAPSetCargo()
{
	SetType(FLPACKET_SERVER_SETCARGO);
}

CDAPSetAddItem::CDAPSetAddItem()
{
	SetType(FLPACKET_SERVER_SETADDITEM);
}

CDAPSetAddItem::~CDAPSetAddItem()
{
	delete[] hardpoint;
}

void CDAPSetAddItem::SetHardpoint(const char* string, unsigned int length)
{
	if (length > 0 && string != nullptr)
	{
		delete[] hardpoint;
		hardpointLength = length + 1;
		hardpoint = new char[hardpointLength];
		memcpy(hardpoint, string, hardpointLength);
	}
}

int CDAPSetAddItem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown30) ||
		!Write<unsigned int>(unknown24) ||
		!Write<float>(unknown34) ||
		!Write<bool>(unknown38) ||
		!Write<bool>(unknown39) ||
		!Write<unsigned int>(unknown2C) ||
		!Write<unsigned int>(hardpointLength) ||
		!WriteBytes(hardpoint, hardpointLength))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetAddItem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown30) ||
		!Read<unsigned int>(unknown24) ||
		!Read<float>(unknown34) ||
		!Read<bool>(unknown38) ||
		!Read<bool>(unknown39) ||
		!Read<unsigned int>(unknown2C) ||
		!Read<unsigned int>(hardpointLength))
	{
		return stream.error;
	}
	if (hardpointLength > 0)
	{
		delete[] hardpoint;
		if (!ReadArray(hardpoint, hardpointLength))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPSetRemoveItem::CDAPSetRemoveItem()
{
	SetType(FLPACKET_SERVER_SETREMOVEITEM);
	unknown24 = 0xFFFFFFFF;
	unknown28 = 0xFFFFFFFF;
}

CDAPSetCash::CDAPSetCash()
{
	SetType(FLPACKET_SERVER_SETCASH);
}

//--------------------------------------------------------------------------//
// FLPACKET_SERVER_SETREPUTATION, _ADJUSTATTITUDE, _SETGROUPFEELINGS
//--------------------------------------------------------------------------//

// The flag byte of FLPACKET_SERVER_SETREPUTATION: what follows.
enum
{
	SETREPUTATION_AFFILIATION = 0x01,
	SETREPUTATION_NAMES = 0x02,			// the two parts of the name (FmtStr)
	SETREPUTATION_NAME = 0x04,			// the name (a string)
	SETREPUTATION_COUNT_BYTE = 0x08,	// the relations, their count as 8 bits
	SETREPUTATION_COUNT_SHORT = 0x10,	// the relations, their count as 16 bits
};

// Appends copies of the relations of 'from' to 'to'.
static void CopyRelations(std::list<FLPACKET_REPRELATION*>& to, const std::list<FLPACKET_REPRELATION*>& from)
{
	for (const FLPACKET_REPRELATION* relation : from)
	{
		if (relation != nullptr)
		{
			to.push_back(new FLPACKET_REPRELATION(*relation));
		}
	}
}

CDAPSetReputation::CDAPSetReputation()
{
	SetType(FLPACKET_SERVER_SETREPUTATION);
}

CDAPSetReputation::~CDAPSetReputation()
{
	for (FLPACKET_REPRELATION* relation : relations)
	{
		delete relation;
	}
	delete[] name;
}

void CDAPSetReputation::SetName(const unsigned short* string, unsigned int length)
{
	if (string != nullptr && length > 0)
	{
		delete[] name;
		nameLength = length + 1;
		name = new unsigned short[nameLength];
		memcpy(name, string, WideBytes(nameLength));
	}
}

void CDAPSetReputation::SetRelations(const std::list<FLPACKET_REPRELATION*>& list)
{
	CopyRelations(relations, list);
}

void CDAPSetReputation::GetRelations(std::list<FLPACKET_REPRELATION*>& list) const
{
	CopyRelations(list, relations);
}

int CDAPSetReputation::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	// Only the single player sends the name and the relations.
	unsigned int count = 0;
	flags = 0;
	if (affiliation != 0xFFFFFFFF)
	{
		flags = SETREPUTATION_AFFILIATION;
	}
	if (SinglePlayer())
	{
		if (nameLength != 0)
		{
			flags |= SETREPUTATION_NAME;
		}
		if (firstName.strid != 0 || secondName.strid != 0)
		{
			flags |= SETREPUTATION_NAMES;
		}
		count = static_cast<unsigned int>(relations.size());
		if (count != 0)
		{
			flags |= count > 255 ? SETREPUTATION_COUNT_SHORT : SETREPUTATION_COUNT_BYTE;
		}
	}

	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(flags) ||
		!Write<unsigned int>(target) ||
		((flags & SETREPUTATION_AFFILIATION) != 0 && !Write<unsigned int>(affiliation)) ||
		((flags & SETREPUTATION_NAME) != 0 && (!Write<unsigned char>(static_cast<unsigned char>(nameLength)) || !WriteBytes(name, WideBytes(nameLength)))) ||
		((flags & SETREPUTATION_NAMES) != 0 && (!WriteFmtStr(firstName) || !WriteFmtStr(secondName))))
	{
		return PACKET_E_WRITE;
	}

	// The multiplayer server sends unknown30 instead.
	if (IsMPServer())
	{
		if (!Write<float>(unknown30))
		{
			return PACKET_E_WRITE;
		}
	}
	else if (count != 0)
	{
		const bool countWritten = (flags & SETREPUTATION_COUNT_SHORT) != 0
			? Write<unsigned short>(static_cast<unsigned short>(count))
			: Write<unsigned char>(static_cast<unsigned char>(count));
		if (!countWritten)
		{
			return PACKET_E_WRITE;
		}
		for (const FLPACKET_REPRELATION* relation : relations)
		{
			if (!Write<float>(relation->feeling) ||
				!Write<unsigned int>(relation->group))
			{
				return PACKET_E_WRITE;
			}
		}
	}
	return EndWrite(written);
}

int CDAPSetReputation::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(flags) ||
		!Read<unsigned int>(target))
	{
		return stream.error;
	}
	if ((flags & SETREPUTATION_AFFILIATION) != 0)
	{
		if (!Read<unsigned int>(affiliation))
		{
			return stream.error;
		}
	}
	else
	{
		affiliation = 0xFFFFFFFF;
	}

	if (!SinglePlayer())
	{
		if (!Read<float>(unknown30))
		{
			return stream.error;
		}
		return EndRead(read);
	}

	if ((flags & SETREPUTATION_NAME) != 0)
	{
		// (The length byte is signed.)
		char length;
		if (!Read<char>(length))
		{
			return stream.error;
		}
		nameLength = static_cast<unsigned int>(static_cast<int>(length));
		delete[] name;
		if (!ReadArray(name, nameLength))
		{
			return stream.error;
		}
	}
	else
	{
		nameLength = 0;
	}

	if ((flags & SETREPUTATION_NAMES) != 0 &&
		(!ReadFmtStr(firstName) || !ReadFmtStr(secondName)))
	{
		return stream.error;
	}

	if ((flags & (SETREPUTATION_COUNT_SHORT | SETREPUTATION_COUNT_BYTE)) != 0)
	{
		unsigned int count;
		const bool countRead = (flags & SETREPUTATION_COUNT_SHORT) != 0
			? Read<unsigned short>(count)
			: Read<unsigned char>(count);
		if (!countRead)
		{
			return stream.error;
		}
		for (unsigned int i = 0; i < count; i++)
		{
			auto relation = std::make_unique<FLPACKET_REPRELATION>();
			if (!Read<float>(relation->feeling) ||
				!Read<unsigned int>(relation->group))
			{
				return stream.error;
			}
			relations.push_back(relation.release());
		}
	}
	return EndRead(read);
}

CDAPAdjustAttitude::CDAPAdjustAttitude()
{
	SetType(FLPACKET_SERVER_ADJUSTATTITUDE);
}

int CDAPAdjustAttitude::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<float>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPAdjustAttitude::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<float>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetGroupFeelings::CDAPSetGroupFeelings()
{
	SetType(FLPACKET_SERVER_SETGROUPFEELINGS);
}

CDAPSetGroupFeelings::~CDAPSetGroupFeelings()
{
	for (FLPACKET_REPRELATION* relation : relations)
	{
		delete relation;
	}
	delete[] name;
}

void CDAPSetGroupFeelings::SetName(const char* string, unsigned int length)
{
	delete[] name;
	name = new char[length + 1]();
	strncpy(name, string, length);
	nameLength = length;
}

void CDAPSetGroupFeelings::SetRelations(const std::list<FLPACKET_REPRELATION*>& list)
{
	CopyRelations(relations, list);
}

void CDAPSetGroupFeelings::GetRelations(std::list<FLPACKET_REPRELATION*>& list) const
{
	CopyRelations(list, relations);
}

int CDAPSetGroupFeelings::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	// As shipped: the count of the relations is not written (the reader
	// expects it in front of them).
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(nameLength) ||
		!WriteBytes(name, nameLength))
	{
		return PACKET_E_WRITE;
	}
	for (const FLPACKET_REPRELATION* relation : relations)
	{
		if (relation != nullptr &&
			(!Write<float>(relation->feeling) || !Write<unsigned int>(relation->group)))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPSetGroupFeelings::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(nameLength))
	{
		return stream.error;
	}
	if (nameLength > 0)
	{
		delete[] name;
		if (!ReadArray(name, nameLength))
		{
			return stream.error;
		}
	}

	unsigned short count;
	if (!Read<unsigned short>(count))
	{
		return stream.error;
	}
	for (unsigned int i = 0; i < count; i++)
	{
		auto relation = std::make_unique<FLPACKET_REPRELATION>();
		if (!Read<float>(relation->feeling) ||
			!Read<unsigned int>(relation->group))
		{
			return stream.error;
		}
		relations.push_back(relation.release());
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Missions, scripts, comms
//--------------------------------------------------------------------------//

CDAPRequestSpaceScript::CDAPRequestSpaceScript() : unknown28(0.0f, 0.0f, 0.0f)
{
	SetType(FLPACKET_SERVER_REQUESTSPACESCRIPT);
}

CDAPRequestSpaceScript::~CDAPRequestSpaceScript()
{
	delete[] script;
}

void CDAPRequestSpaceScript::SetScript(const char* string, unsigned int length)
{
	if (length > 0 && string != nullptr)
	{
		delete[] script;
		scriptLength = length + 1;
		script = new char[scriptLength];
		memcpy(script, string, scriptLength);
	}
}

int CDAPRequestSpaceScript::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(scriptLength) ||
		!WriteBytes(script, scriptLength))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestSpaceScript::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(scriptLength))
	{
		return stream.error;
	}
	if (scriptLength > 0)
	{
		delete[] script;
		if (!ReadArray(script, scriptLength))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPSetMissionObjectiveState::CDAPSetMissionObjectiveState()
{
	SetType(FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE);
}

int CDAPSetMissionObjectiveState::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned short>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetMissionObjectiveState::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned short>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPReplaceMissionObjective::CDAPReplaceMissionObjective()
{
	SetType(FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE);
}

int CDAPReplaceMissionObjective::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!WriteFmtStr(text))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPReplaceMissionObjective::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!ReadFmtStr(text))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetMissionObjectives::CDAPSetMissionObjectives()
{
	SetType(FLPACKET_SERVER_SETMISSIONOBJECTIVES);
}

CDAPSetMissionObjectives::~CDAPSetMissionObjectives()
{
	for (Objective* objective : objectives)
	{
		delete objective;
	}
}

void CDAPSetMissionObjectives::AddObjective(Objective* objective)
{
	if (objective != nullptr)
	{
		objectives.push_back(objective);
		unknown38++;
	}
}

CDAPSetMissionObjectives::Objective* CDAPSetMissionObjectives::GetObjective(unsigned int index)
{
	for (Objective* objective : objectives)
	{
		if (index-- == 0)
		{
			return objective;
		}
	}
	return nullptr;
}

int CDAPSetMissionObjectives::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown38) ||
		!Write<unsigned int>(unknown24) ||
		!WriteFmtStr(unknown28) ||
		!WriteFmtStr(unknown30))
	{
		return PACKET_E_WRITE;
	}

	// The count is unknown38; the objectives that follow are the list's
	// (AddObjective keeps the two equal).
	if (unknown38 > 0)
	{
		for (const Objective* objective : objectives)
		{
			if (!Write<unsigned char>(objective->unknown00) ||
				!WriteFmtStr(objective->text))
			{
				return PACKET_E_WRITE;
			}
		}
	}
	return EndWrite(written);
}

int CDAPSetMissionObjectives::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown38) ||
		!Read<unsigned int>(unknown24) ||
		!ReadFmtStr(unknown28) ||
		!ReadFmtStr(unknown30))
	{
		return stream.error;
	}
	for (unsigned int i = 0; i < unknown38; i++)
	{
		auto objective = std::make_unique<Objective>();
		if (!Read<unsigned char>(objective->unknown00) ||
			!ReadFmtStr(objective->text))
		{
			return stream.error;
		}
		objectives.push_back(objective.release());
	}
	return EndRead(read);
}

CDAPSetMissionMessage::CDAPSetMissionMessage()
{
	SetType(FLPACKET_SERVER_SET_MISSION_MESSAGE);
}

int CDAPSetMissionMessage::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown28) ||
		!WriteFmtStr(text))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetMissionMessage::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown28) ||
		!ReadFmtStr(text))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetStoryCue::CDAPSetStoryCue()
{
	SetType(FLPACKET_SERVER_SET_STORY_CUE);
}

CDAPRequestReturned::CDAPRequestReturned()
{
	SetType(FLPACKET_SERVER_REQUEST_RETURNED);
}

int CDAPRequestReturned::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24) ||
		!Write<char>(unknown25) ||
		!Write<char>(unknown26))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestReturned::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24) ||
		!Read<char>(unknown25) ||
		!Read<char>(unknown26))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPCfgInterfaceNotification::CDAPCfgInterfaceNotification()
{
	SetType(FLPACKET_SERVER_CFGINTERFACENOTIFICATION);
}

int CDAPCfgInterfaceNotification::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown28) ||
		!Write<unsigned int>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCfgInterfaceNotification::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown28) ||
		!Read<unsigned int>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetCamera::CDAPSetCamera()
{
	SetType(FLPACKET_SERVER_SET_CAMERA);
}

int CDAPSetCamera::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<PacketVector>(unknown20) ||
		!Write<PacketQuaternion>(unknown2C) ||
		!Write<float>(unknown3C) ||
		!Write<float>(unknown40))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetCamera::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<PacketVector>(unknown20) ||
		!Read<PacketQuaternion>(unknown2C) ||
		!Read<float>(unknown3C) ||
		!Read<float>(unknown40))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRevertCamera::CDAPRevertCamera()
{
	SetType(FLPACKET_SERVER_REVERT_CAMERA);
}

CDAPLoadHint::CDAPLoadHint()
{
	SetType(FLPACKET_SERVER_LOADHINT);
}

int CDAPLoadHint::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const Costume& costume = hint.costume;
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(hint.type) ||
		!Write<unsigned int>(costume.head) ||
		!Write<unsigned int>(costume.body) ||
		!Write<unsigned int>(costume.leftHand) ||
		!Write<unsigned int>(costume.rightHand) ||
		!Write<int>(costume.accessories) ||
		!WriteBytes(costume.accessory, costume.accessories * sizeof(unsigned int)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPLoadHint::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	Costume& costume = hint.costume;
	unsigned int accessories;
	if (!Read<unsigned int>(hint.type) ||
		!Read<unsigned int>(costume.head) ||
		!Read<unsigned int>(costume.body) ||
		!Read<unsigned int>(costume.leftHand) ||
		!Read<unsigned int>(costume.rightHand) ||
		!Read<unsigned int>(accessories))
	{
		return stream.error;
	}

	// A costume is the only kind of hint; more than 8 accessories are
	// refused.
	if (hint.type != 1)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (accessories > sizeof(costume.accessory) / sizeof(costume.accessory[0]))
	{
		return PACKET_E_TOO_LONG;
	}
	costume.accessories = accessories;
	if (!ReadBytes(costume.accessory, accessories * sizeof(unsigned int)))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSendComm::CDAPSendComm()
{
	SetType(FLPACKET_SERVER_SENDCOMM);
}

CDAPSendComm::~CDAPSendComm()
{
	delete[] lines;
}

void CDAPSendComm::SetLines(const unsigned int* ids, int count)
{
	delete[] lines;
	lines = new unsigned int[count];
	lineCount = static_cast<char>(count);
	for (int i = 0; i < count; i++)
	{
		lines[i] = ids[i];
	}
}

int CDAPSendComm::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<bool>(unknown74))
	{
		return PACKET_E_WRITE;
	}

	if (unknown74)
	{
		if (!Write<unsigned int>(costume.head) ||
			!Write<unsigned int>(costume.body) ||
			!Write<unsigned char>(static_cast<unsigned char>(costume.accessories)))
		{
			return PACKET_E_WRITE;
		}
		for (int i = 0; i < costume.accessories; i++)
		{
			if (!Write<unsigned int>(costume.accessory[i]))
			{
				return PACKET_E_WRITE;
			}
		}
	}

	if (!Write<unsigned int>(unknown60) ||
		!Write<char>(lineCount))
	{
		return PACKET_E_WRITE;
	}
	for (int i = 0; i < lineCount; i++)
	{
		if (!Write<unsigned int>(lines[i]))
		{
			return PACKET_E_WRITE;
		}
	}

	// unknown70 (0 .. 10) as one byte (the product is a double, as the
	// shipped x87 code computes it).
	const unsigned char packed70 = static_cast<unsigned char>(PacketTruncate(static_cast<double>(unknown70) * static_cast<double>(0.1f) * 255.0));
	if (!Write<unsigned short>(static_cast<unsigned short>(unknown6C)) ||
		!Write<unsigned char>(packed70))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSendComm::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<bool>(unknown74))
	{
		return stream.error;
	}

	costume.leftHand = 0;
	costume.rightHand = 0;
	if (unknown74)
	{
		unsigned char accessories;
		if (!Read<unsigned int>(costume.head) ||
			!Read<unsigned int>(costume.body) ||
			!Read<unsigned char>(accessories))
		{
			return stream.error;
		}
		// More accessories than a costume has are refused (the shipped
		// reader writes them past its end).
		if (accessories > sizeof(costume.accessory) / sizeof(costume.accessory[0]))
		{
			return PACKET_E_TOO_LONG;
		}
		costume.accessories = accessories;
		for (int i = 0; i < costume.accessories; i++)
		{
			if (!Read<unsigned int>(costume.accessory[i]))
			{
				return stream.error;
			}
		}
	}
	else
	{
		costume.head = 0;
		costume.body = 0;
		costume.accessories = 0;
	}

	// (The count byte is signed: a negative count is refused.)
	delete[] lines;
	lines = nullptr;
	unsigned short packed6C;
	unsigned char packed70;
	if (!Read<unsigned int>(unknown60) ||
		!Read<char>(lineCount) ||
		!ReadArray(lines, static_cast<unsigned int>(static_cast<int>(lineCount))) ||
		!Read<unsigned short>(packed6C) ||
		!Read<unsigned char>(packed70))
	{
		return stream.error;
	}
	unknown6C = packed6C;
	unknown70 = static_cast<float>(packed70 * (10.0 / 255.0));
	return EndRead(read);
}

CDAPSendNNMessage::CDAPSendNNMessage()
{
	SetType(FLPACKET_SERVER_SENDNNMESSAGE);
}

CDAPSetMusic::CDAPSetMusic()
{
	SetType(FLPACKET_SERVER_SET_MUSIC);
}

int CDAPSetMusic::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C) ||
		!Write<bool>(unknown30) ||
		!Write<float>(unknown34))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetMusic::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C) ||
		!Read<bool>(unknown30) ||
		!Read<float>(unknown34))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPCancelMusic::CDAPCancelMusic()
{
	SetType(FLPACKET_SERVER_CANCEL_MUSIC);
}

CDAPPlaySoundEffect::CDAPPlaySoundEffect()
{
	SetType(FLPACKET_SERVER_PLAY_SOUND_EFFECT);
}

CDAPSetNumKills::CDAPSetNumKills()
{
	SetType(FLPACKET_SERVER_SETNUMKILLS);
}

CDAPSetMissionSuccesses::CDAPSetMissionSuccesses()
{
	SetType(FLPACKET_SERVER_SETMISSIONSUCCESSES);
}

CDAPSetMissionFailures::CDAPSetMissionFailures()
{
	SetType(FLPACKET_SERVER_SETMISSIONFAILURES);
}

CDAPMissionSaveA::CDAPMissionSaveA()
{
	SetType(FLPACKET_SERVER_MISSIONSAVEA);
}

CDAPPlayerList::CDAPPlayerList()
{
	SetType(FLPACKET_SERVER_PLAYERLIST);
}

CDAPPlayerList::~CDAPPlayerList()
{
	delete[] name;
}

void CDAPPlayerList::SetName(const unsigned short* string, unsigned int value)
{
	unknown28 = value;
	delete[] name;
	name = nullptr;
	if (string != nullptr)
	{
		const size_t length = wcslen(AsWide(string)) + 1;
		name = new unsigned short[length];
		memcpy(name, string, WideBytes(static_cast<unsigned int>(length)));
	}
}

int CDAPPlayerList::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	// The length counts the terminator.
	const unsigned char length = name != nullptr ? static_cast<unsigned char>(wcslen(AsWide(name)) + 1) : 0;
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned char>(unknown2C) ||
		!Write<unsigned char>(length) ||
		!WriteBytes(name, WideBytes(length)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPPlayerList::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned char length;
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned char>(unknown2C) ||
		!Read<unsigned char>(length))
	{
		return stream.error;
	}
	if (length > 0)
	{
		delete[] name;
		if (!ReadArray(name, length))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Bases (GF)
//--------------------------------------------------------------------------//

CDAPGFScriptBehavior::CDAPGFScriptBehavior()
{
	SetType(FLPACKET_SERVER_GFSCRIPTBEHAVIOR);
}

int CDAPGFScriptBehavior::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(behavior.id) ||
		!Write<unsigned int>(behavior.room) ||
		!Write<bool>(behavior.placeEntities) ||
		!Write<bool>(behavior.autoplay) ||
		!Write<bool>(behavior.skippable) ||
		!Write<unsigned int>(behavior.relocateLocation) ||
		!Write<unsigned int>(behavior.startRoom) ||
		!Write<bool>(behavior.bindCharacter) ||
		!Write<int>(behavior.numCharacters))
	{
		return PACKET_E_WRITE;
	}
	for (int i = 0; i < behavior.numCharacters; i++)
	{
		if (!Write<unsigned int>(behavior.characters[i]) ||
			!WriteText(behavior.fixtures[i]))
		{
			return PACKET_E_WRITE;
		}
	}
	if (!Write<int>(behavior.numStrings))
	{
		return PACKET_E_WRITE;
	}
	for (int i = 0; i < behavior.numStrings; i++)
	{
		if (!WriteText(behavior.strings[i]) ||
			!Write<int>(behavior.stringTypes[i]))
		{
			return PACKET_E_WRITE;
		}
	}
	if (!Write<int>(behavior.offerType) ||
		!Write<unsigned int>(behavior.user) ||
		!Write<int>(behavior.responseType) ||
		!WriteFmtStr(behavior.text1) ||
		!WriteFmtStr(behavior.text2) ||
		!Write<unsigned int>(behavior.rtc))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFScriptBehavior::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// A flag is true as 1 only, as shipped.
	const auto readFlag = [this](bool& flag)
	{
		unsigned char value;
		if (!Read<unsigned char>(value))
		{
			return false;
		}
		flag = value == 1;
		return true;
	};

	// A count of characters or strings out of 0 .. 32 is refused (the
	// shipped reader took no entries for a negative count, read 32 of a
	// larger one and read on from there); the record must fill the size
	// exactly.
	const unsigned int end = stream.size + size;
	unsigned int characters;
	if (!Read<unsigned int>(behavior.id) ||
		!Read<unsigned int>(behavior.room) ||
		!readFlag(behavior.placeEntities) ||
		!readFlag(behavior.autoplay) ||
		!readFlag(behavior.skippable) ||
		!Read<unsigned int>(behavior.relocateLocation) ||
		!Read<unsigned int>(behavior.startRoom) ||
		!readFlag(behavior.bindCharacter) ||
		!Read<unsigned int>(characters))
	{
		return stream.error;
	}
	if (characters > std::size(behavior.characters))
	{
		return PACKET_E_TOO_LONG;
	}
	behavior.numCharacters = characters;
	for (int i = 0; i < behavior.numCharacters; i++)
	{
		if (!Read<unsigned int>(behavior.characters[i]) ||
			!ReadText(behavior.fixtures[i]))
		{
			return stream.error;
		}
	}
	unsigned int strings;
	if (!Read<unsigned int>(strings))
	{
		return stream.error;
	}
	if (strings > std::size(behavior.strings))
	{
		return PACKET_E_TOO_LONG;
	}
	behavior.numStrings = strings;
	for (int i = 0; i < behavior.numStrings; i++)
	{
		if (!ReadText(behavior.strings[i]) ||
			!Read<int>(behavior.stringTypes[i]))
		{
			return stream.error;
		}
	}
	if (!Read<int>(behavior.offerType) ||
		!Read<unsigned int>(behavior.user) ||
		!Read<int>(behavior.responseType) ||
		!ReadFmtStr(behavior.text1) ||
		!ReadFmtStr(behavior.text2) ||
		!Read<unsigned int>(behavior.rtc))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	return EndRead(read);
}

CDAPGFUpdateMissionComputer::CDAPGFUpdateMissionComputer()
{
	SetType(FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER);
}

int CDAPGFUpdateMissionComputer::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(mission.id) ||
		!Write<unsigned int>(mission.base) ||
		!Write<unsigned int>(mission.offerID) ||
		!Write<unsigned int>(mission.responseType) ||
		!Write<int>(mission.type) ||
		!WriteFmtStr(mission.text0) ||
		!WriteFmtStr(mission.text1) ||
		!WriteFmtStr(mission.text2) ||
		!Write<unsigned int>(mission.reward))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFUpdateMissionComputer::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// The record must fill the size exactly.
	const unsigned int end = stream.size + size;
	if (!Read<unsigned int>(mission.id) ||
		!Read<unsigned int>(mission.base) ||
		!Read<unsigned int>(mission.offerID) ||
		!Read<unsigned int>(mission.responseType) ||
		!Read<int>(mission.type) ||
		!ReadFmtStr(mission.text0) ||
		!ReadFmtStr(mission.text1) ||
		!ReadFmtStr(mission.text2) ||
		!Read<unsigned int>(mission.reward))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	return EndRead(read);
}

CDAPGFUpdateNewsBroadcast::CDAPGFUpdateNewsBroadcast()
{
	SetType(FLPACKET_SERVER_GFUPDATENEWSBROADCAST);
}

int CDAPGFUpdateNewsBroadcast::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(news.id) ||
		!Write<unsigned int>(news.base) ||
		!Write<bool>(news.breaking) ||
		!Write<bool>(news.autoselect) ||
		!Write<int>(news.icon) ||
		!WriteFmtStr(news.category) ||
		!WriteFmtStr(news.headline) ||
		!WriteFmtStr(news.text) ||
		!WriteText(news.logo) ||
		!Write<unsigned int>(news.audio))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFUpdateNewsBroadcast::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// A flag is true as 1 only, as shipped; the record must fill the size
	// exactly.
	const unsigned int end = stream.size + size;
	unsigned char breaking;
	unsigned char autoselect;
	if (!Read<unsigned int>(news.id) ||
		!Read<unsigned int>(news.base) ||
		!Read<unsigned char>(breaking) ||
		!Read<unsigned char>(autoselect) ||
		!Read<int>(news.icon) ||
		!ReadFmtStr(news.category) ||
		!ReadFmtStr(news.headline) ||
		!ReadFmtStr(news.text) ||
		!ReadText(news.logo) ||
		!Read<unsigned int>(news.audio))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	news.breaking = breaking == 1;
	news.autoselect = autoselect == 1;
	return EndRead(read);
}

CDAPGFUpdateAmbientScript::CDAPGFUpdateAmbientScript()
{
	SetType(FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT);
}

int CDAPGFUpdateAmbientScript::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(script.id) ||
		!Write<unsigned int>(script.room) ||
		!Write<unsigned int>(script.type) ||
		!Write<bool>(script.loop) ||
		!WriteText(script.name))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFUpdateAmbientScript::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// The flag is true as 1 only, as shipped; the record must fill the size
	// exactly.
	const unsigned int end = stream.size + size;
	unsigned char loop;
	if (!Read<unsigned int>(script.id) ||
		!Read<unsigned int>(script.room) ||
		!Read<unsigned int>(script.type) ||
		!Read<unsigned char>(loop) ||
		!ReadText(script.name))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	script.loop = loop == 1;
	return EndRead(read);
}

CDAPGFMissionVendorAcceptance::CDAPGFMissionVendorAcceptance()
{
	SetType(FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE);
}

int CDAPGFMissionVendorAcceptance::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}

	// The size goes in front once the rest is written.
	unsigned char* const sizeAt = stream.pos;
	if (!Write<unsigned int>(0) ||
		!Write<unsigned int>(acceptance.mission) ||
		!Write<unsigned int>(acceptance.base) ||
		!Write<bool>(acceptance.accepted) ||
		!WriteFmtStr(acceptance.text))
	{
		return PACKET_E_WRITE;
	}
	const unsigned int size = static_cast<unsigned int>(stream.pos - sizeAt) - sizeof(unsigned int);
	memcpy(sizeAt, &size, sizeof(size));
	return EndWrite(written);
}

int CDAPGFMissionVendorAcceptance::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}

	// The flag is true as 1 only, as shipped; the record must fill the size
	// exactly.
	const unsigned int end = stream.size + size;
	unsigned char accepted;
	if (!Read<unsigned int>(acceptance.mission) ||
		!Read<unsigned int>(acceptance.base) ||
		!Read<unsigned char>(accepted) ||
		!ReadFmtStr(acceptance.text))
	{
		return stream.error;
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	acceptance.accepted = accepted == 1;
	return EndRead(read);
}

CDAPGFMissionVendorWhyEmpty::CDAPGFMissionVendorWhyEmpty()
{
	SetType(FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY);
}

int CDAPGFMissionVendorWhyEmpty::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(unknown20))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPGFMissionVendorWhyEmpty::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(unknown20))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPGFCompleteMissionComputerList::CDAPGFCompleteMissionComputerList()
{
	SetType(FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST);
}

CDAPGFCompleteNewsBroadcastList::CDAPGFCompleteNewsBroadcastList()
{
	SetType(FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST);
}

CDAPGFCompleteScriptBehaviorList::CDAPGFCompleteScriptBehaviorList()
{
	SetType(FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST);
}

CDAPGFCompleteAmbientScriptList::CDAPGFCompleteAmbientScriptList()
{
	SetType(FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST);
}

CDAPGFDestroyMissionComputer::CDAPGFDestroyMissionComputer()
{
	SetType(FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER);
}

CDAPGFDestroyNewsBroadcast::CDAPGFDestroyNewsBroadcast()
{
	SetType(FLPACKET_SERVER_GFDESTROYNEWSBROADCAST);
}

CDAPGFDestroyScriptBehavior::CDAPGFDestroyScriptBehavior()
{
	SetType(FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR);
}

CDAPGFDestroyAmbientScript::CDAPGFDestroyAmbientScript()
{
	SetType(FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT);
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

int RegisterServerPackets(CDAPacketFactory* factory)
{
	if (factory == nullptr)
	{
		return PACKET_E_INVALID_ARG;
	}

	factory->Register(FLPACKET_SERVER_CONNECTRESPONSE, "FLPACKET_SERVER_CONNECTRESPONSE", CreatePacketOf<CDAPConnectResponse>);
	factory->Register(FLPACKET_SERVER_LOGINRESPONSE, "FLPACKET_SERVER_LOGINRESPONSE", CreatePacketOf<CDAPLoginResponse>);
	factory->Register(FLPACKET_SERVER_DAMAGEOBJECT, "FLPACKET_SERVER_DAMAGEOBJECT", CreatePacketOf<CDAPDamageSpaceObj>);
	factory->Register(FLPACKET_SERVER_DESTROYOBJECT, "FLPACKET_SERVER_DESTROYOBJECT", CreatePacketOf<CDAPDestroyObject>);
	factory->Register(FLPACKET_SERVER_CREATESHIP, "FLPACKET_SERVER_CREATESHIP", CreatePacketOf<CDAPCreateShip>);
	factory->Register(FLPACKET_SERVER_REQUEST_RETURNED, "FLPACKET_SERVER_REQUEST_RETURNED", CreatePacketOf<CDAPRequestReturned>);
	factory->Register(FLPACKET_SERVER_CHARACTERINFO, "FLPACKET_SERVER_CHARACTERINFO", CreatePacketOf<CDAPCharacterInfo>);
	factory->Register(FLPACKET_SERVER_LAUNCH, "FLPACKET_SERVER_LAUNCH", CreatePacketOf<CDAPLaunch>);
	factory->Register(FLPACKET_SERVER_CHARSELECTVERIFIED, "FLPACKET_SERVER_CHARSELECTVERIFIED", CreatePacketOf<CDAPCharSelectVerified>);
	factory->Register(FLPACKET_SERVER_ACTIVATEOBJECT, "FLPACKET_SERVER_ACTIVATEOBJECT", CreatePacketOf<CDAPActivateObject>);
	factory->Register(FLPACKET_SERVER_LAND, "FLPACKET_SERVER_LAND", CreatePacketOf<CDAPLand>);
	factory->Register(FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST, "FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST", CreatePacketOf<CDAPGFCompleteNewsBroadcastList>);
	factory->Register(FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST, "FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST", CreatePacketOf<CDAPGFCompleteMissionComputerList>);
	factory->Register(FLPACKET_SERVER_GFCOMPLETECHARLIST, "FLPACKET_SERVER_GFCOMPLETECHARLIST", CreatePacketOf<CDAPGFCompleteCharList>);
	factory->Register(FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST, "FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST", CreatePacketOf<CDAPGFCompleteScriptBehaviorList>);
	factory->Register(FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST, "FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST", CreatePacketOf<CDAPGFCompleteAmbientScriptList>);
	factory->Register(FLPACKET_SERVER_SYSTEM_SWITCH_OUT, "FLPACKET_SERVER_SYSTEM_SWITCH_OUT", CreatePacketOf<CDAPSystemSwitchOut>);
	factory->Register(FLPACKET_SERVER_SYSTEM_SWITCH_IN, "FLPACKET_SERVER_SYSTEM_SWITCH_IN", CreatePacketOf<CDAPSystemSwitchIn>);
	factory->Register(FLPACKET_SERVER_SETSHIPARCH, "FLPACKET_SERVER_SETSHIPARCH", CreatePacketOf<CDAPSetShipArch>);
	factory->Register(FLPACKET_SERVER_SETEQUIPMENT, "FLPACKET_SERVER_SETEQUIPMENT", CreatePacketOf<CDAPSetEquipment>);
	factory->Register(FLPACKET_SERVER_SETCARGO, "FLPACKET_SERVER_SETCARGO", CreatePacketOf<CDAPSetCargo>);
	factory->Register(FLPACKET_SERVER_REQUESTCREATESHIPRESP, "FLPACKET_SERVER_REQUESTCREATESHIPRESP", CreatePacketOf<CDAPRequestCreateShipResp>);
	factory->Register(FLPACKET_SERVER_SETSTARTROOM, "FLPACKET_SERVER_SETSTARTROOM", CreatePacketOf<CDAPSetStartRoom>);
	factory->Register(FLPACKET_SERVER_GFDESTROYCHARACTER, "FLPACKET_SERVER_GFDESTROYCHARACTER", CreatePacketOf<CDAPGFDestroyCharacter>);
	factory->Register(FLPACKET_SERVER_GFDESTROYNEWSBROADCAST, "FLPACKET_SERVER_GFDESTROYNEWSBROADCAST", CreatePacketOf<CDAPGFDestroyNewsBroadcast>);
	factory->Register(FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER, "FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER", CreatePacketOf<CDAPGFDestroyMissionComputer>);
	factory->Register(FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR, "FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR", CreatePacketOf<CDAPGFDestroyScriptBehavior>);
	factory->Register(FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT, "FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT", CreatePacketOf<CDAPGFDestroyAmbientScript>);
	factory->Register(FLPACKET_SERVER_GFSCRIPTBEHAVIOR, "FLPACKET_SERVER_GFSCRIPTBEHAVIOR", CreatePacketOf<CDAPGFScriptBehavior>);
	factory->Register(FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT, "FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT", CreatePacketOf<CDAPGFUpdateAmbientScript>);
	factory->Register(FLPACKET_SERVER_MISSIONSAVEA, "FLPACKET_SERVER_MISSIONSAVEA", CreatePacketOf<CDAPMissionSaveA>);
	factory->Register(FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER, "FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER", CreatePacketOf<CDAPGFUpdateMissionComputer>);
	factory->Register(FLPACKET_SERVER_GFUPDATENEWSBROADCAST, "FLPACKET_SERVER_GFUPDATENEWSBROADCAST", CreatePacketOf<CDAPGFUpdateNewsBroadcast>);
	factory->Register(FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE, "FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE", CreatePacketOf<CDAPGFMissionVendorAcceptance>);
	factory->Register(FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY, "FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY", CreatePacketOf<CDAPGFMissionVendorWhyEmpty>);
	factory->Register(FLPACKET_SERVER_GFUPDATECHAR, "FLPACKET_SERVER_GFUPDATECHAR", CreatePacketOf<CDAPGFUpdateChar>);
	factory->Register(FLPACKET_SERVER_CREATELOOT, "FLPACKET_SERVER_CREATELOOT", CreatePacketOf<CDAPCreateLoot>);
	factory->Register(FLPACKET_SERVER_SETREPUTATION, "FLPACKET_SERVER_SETREPUTATION", CreatePacketOf<CDAPSetReputation>);
	factory->Register(FLPACKET_SERVER_ADJUSTATTITUDE, "FLPACKET_SERVER_ADJUSTATTITUDE", CreatePacketOf<CDAPAdjustAttitude>);
	factory->Register(FLPACKET_SERVER_SETGROUPFEELINGS, "FLPACKET_SERVER_SETGROUPFEELINGS", CreatePacketOf<CDAPSetGroupFeelings>);
	factory->Register(FLPACKET_SERVER_CREATEMINE, "FLPACKET_SERVER_CREATEMINE", CreatePacketOf<CDAPCreateMine>);
	factory->Register(FLPACKET_SERVER_CREATECOUNTER, "FLPACKET_SERVER_CREATECOUNTER", CreatePacketOf<CDAPCreateCounter>);
	factory->Register(FLPACKET_SERVER_EXPLODEASTEROIDMINE, "FLPACKET_SERVER_EXPLODEASTEROIDMINE", CreatePacketOf<CDAPExplodeAsteroidMine>);
	factory->Register(FLPACKET_SERVER_LOADHINT, "FLPACKET_SERVER_LOADHINT", CreatePacketOf<CDAPLoadHint>);
	factory->Register(FLPACKET_SERVER_SETDIRECTIVE, "FLPACKET_SERVER_SETDIRECTIVE", CreatePacketOf<CDAPSetDirective>);
	factory->Register(FLPACKET_SERVER_CREATEGUIDED, "FLPACKET_SERVER_CREATEGUIDED", CreatePacketOf<CDAPCreateGuided>);
	factory->Register(FLPACKET_SERVER_ITEMTRACTORED, "FLPACKET_SERVER_ITEMTRACTORED", CreatePacketOf<CDAPItemTractored>);
	factory->Register(FLPACKET_SERVER_SETREMOVEITEM, "FLPACKET_SERVER_SETREMOVEITEM", CreatePacketOf<CDAPSetRemoveItem>);
	factory->Register(FLPACKET_SERVER_SETADDITEM, "FLPACKET_SERVER_SETADDITEM", CreatePacketOf<CDAPSetAddItem>);
	factory->Register(FLPACKET_SERVER_SETCASH, "FLPACKET_SERVER_SETCASH", CreatePacketOf<CDAPSetCash>);
	factory->Register(FLPACKET_SERVER_REQUESTSPACESCRIPT, "FLPACKET_SERVER_REQUESTSPACESCRIPT", CreatePacketOf<CDAPRequestSpaceScript>);
	factory->Register(FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE, "FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE", CreatePacketOf<CDAPSetMissionObjectiveState>);
	factory->Register(FLPACKET_SERVER_CFGINTERFACENOTIFICATION, "FLPACKET_SERVER_CFGINTERFACENOTIFICATION", CreatePacketOf<CDAPCfgInterfaceNotification>);
	factory->Register(FLPACKET_SERVER_MARKOBJ, "FLPACKET_SERVER_MARKOBJ", CreatePacketOf<CDAPMarkObj>);
	factory->Register(FLPACKET_SERVER_SETMISSIONOBJECTIVES, "FLPACKET_SERVER_SETMISSIONOBJECTIVES", CreatePacketOf<CDAPSetMissionObjectives>);
	factory->Register(FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE, "FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE", CreatePacketOf<CDAPReplaceMissionObjective>);
	factory->Register(FLPACKET_SERVER_SET_STORY_CUE, "FLPACKET_SERVER_SET_STORY_CUE", CreatePacketOf<CDAPSetStoryCue>);
	factory->Register(FLPACKET_SERVER_SET_CAMERA, "FLPACKET_SERVER_SET_CAMERA", CreatePacketOf<CDAPSetCamera>);
	factory->Register(FLPACKET_SERVER_REVERT_CAMERA, "FLPACKET_SERVER_REVERT_CAMERA", CreatePacketOf<CDAPRevertCamera>);
	factory->Register(FLPACKET_SERVER_SET_MISSION_MESSAGE, "FLPACKET_SERVER_SET_MISSION_MESSAGE", CreatePacketOf<CDAPSetMissionMessage>);
	factory->Register(FLPACKET_SERVER_REPAIROBJECT, "FLPACKET_SERVER_REPAIROBJECT", CreatePacketOf<CDAPRepairObject>);
	factory->Register(FLPACKET_SERVER_SETNUMKILLS, "FLPACKET_SERVER_SETNUMKILLS", CreatePacketOf<CDAPSetNumKills>);
	factory->Register(FLPACKET_SERVER_SETMISSIONSUCCESSES, "FLPACKET_SERVER_SETMISSIONSUCCESSES", CreatePacketOf<CDAPSetMissionSuccesses>);
	factory->Register(FLPACKET_SERVER_SETMISSIONFAILURES, "FLPACKET_SERVER_SETMISSIONFAILURES", CreatePacketOf<CDAPSetMissionFailures>);
	factory->Register(FLPACKET_SERVER_BURNFUSE, "FLPACKET_SERVER_BURNFUSE", CreatePacketOf<CDAPBurnFuse>);
	factory->Register(FLPACKET_SERVER_CREATESOLAR, "FLPACKET_SERVER_CREATESOLAR", CreatePacketOf<CDAPCreateSolar>);
	factory->Register(FLPACKET_SERVER_SETCOLLISIONGROUPS, "FLPACKET_SERVER_SETCOLLISIONGROUPS", CreatePacketOf<CDAPSetCollisionGroups>);
	factory->Register(FLPACKET_SERVER_SETHULLSTATUS, "FLPACKET_SERVER_SETHULLSTATUS", CreatePacketOf<CDAPSetHullStatus>);
	factory->Register(FLPACKET_SERVER_SETGUIDEDTARGET, "FLPACKET_SERVER_SETGUIDEDTARGET", CreatePacketOf<CDAPSetGuidedTarget>);
	factory->Register(FLPACKET_SERVER_SENDCOMM, "FLPACKET_SERVER_SENDCOMM", CreatePacketOf<CDAPSendComm>);
	factory->Register(FLPACKET_SERVER_USE_ITEM, "FLPACKET_SERVER_USE_ITEM", CreatePacketOf<CDAPUseItem>);
	factory->Register(FLPACKET_SERVER_SCANNOTIFY, "FLPACKET_SERVER_SCANNOTIFY", CreatePacketOf<CDAPScanNotify>);
	factory->Register(FLPACKET_SERVER_PLAYERLIST, "FLPACKET_SERVER_PLAYERLIST", CreatePacketOf<CDAPPlayerList>);
	factory->Register(FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE, "FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE", CreatePacketOf<CDAPRemoteObjectCargoUpdate>);
	factory->Register(FLPACKET_SERVER_MISCOBJUPDATE, "FLPACKET_SERVER_MISCOBJUPDATE", CreatePacketOf<CDAPMiscObjUpdate>);
	factory->Register(FLPACKET_SERVER_FORMATION_UPDATE, "FLPACKET_SERVER_FORMATION_UPDATE", CreatePacketOf<CDAPFormationUpdate>);
	factory->Register(FLPACKET_SERVER_OBJECTCARGOUPDATE, "FLPACKET_SERVER_OBJECTCARGOUPDATE", CreatePacketOf<CDAPObjectCargoUpdate>);
	factory->Register(FLPACKET_SERVER_SENDNNMESSAGE, "FLPACKET_SERVER_SENDNNMESSAGE", CreatePacketOf<CDAPSendNNMessage>);
	factory->Register(FLPACKET_SERVER_SET_MUSIC, "FLPACKET_SERVER_SET_MUSIC", CreatePacketOf<CDAPSetMusic>);
	factory->Register(FLPACKET_SERVER_CANCEL_MUSIC, "FLPACKET_SERVER_CANCEL_MUSIC", CreatePacketOf<CDAPCancelMusic>);
	factory->Register(FLPACKET_SERVER_PLAY_SOUND_EFFECT, "FLPACKET_SERVER_PLAY_SOUND_EFFECT", CreatePacketOf<CDAPPlaySoundEffect>);
	return PACKET_OK;
}
