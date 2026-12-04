#include "FLPacketCommon.h"

#include <math.h>

#include <Common/Common.h>

#include "DAPacketFactory.h"

/*
 * FLPacketCommon.cpp
 *
 * The shapes several packet types share and the FLPACKET_COMMON_* packets.
 */

//--------------------------------------------------------------------------//
// Shapes
//--------------------------------------------------------------------------//

int CDAPValuePacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPValuePacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20))
	{
		return stream.error;
	}
	return EndRead(read);
}

int CDAPValuePairPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPValuePairPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

int CDAPValueTripletPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPValueTripletPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

int CDAPFloatPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<float>(unknown20))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPFloatPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<float>(unknown20))
	{
		return stream.error;
	}
	return EndRead(read);
}

int CDAPCollisionGroupList::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned short>(static_cast<unsigned short>(groups.size())))
	{
		return PACKET_E_WRITE;
	}
	for (const CollisionGroupDesc& group : groups)
	{
		if (!Write<unsigned short>(group.id) ||
			!Write<float>(group.health))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPCollisionGroupList::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	groups.clear();

	unsigned short count;
	if (!Read<unsigned short>(count))
	{
		return stream.error;
	}
	for (unsigned short i = 0; i < count; i++)
	{
		CollisionGroupDesc group;
		if (!Read<unsigned short>(group.id) ||
			!Read<float>(group.health))
		{
			return stream.error;
		}
		groups.push_back(group);
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_UPDATEOBJECT
//--------------------------------------------------------------------------//

CDAPUpdateObject::CDAPUpdateObject()
{
	SetType(FLPACKET_COMMON_UPDATEOBJECT);
}

int CDAPUpdateObject::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<char>(data.state) ||
		!Write<unsigned int>(data.objID) ||
		!Write<PacketVector>(data.pos) ||
		!Write<char>(PackUnit(data.dir.x)) ||
		!Write<char>(PackUnit(data.dir.y)) ||
		!Write<char>(PackUnit(data.dir.z)) ||
		!Write<char>(PackUnit(data.dir.w)) ||
		!Write<char>(PackUnit(data.throttle)) ||
		!Write<float>(data.timestamp))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPUpdateObject::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	char x, y, z, w, throttle;
	if (!Read<char>(data.state) ||
		!Read<unsigned int>(data.objID) ||
		!Read<PacketVector>(data.pos) ||
		!Read<char>(x) ||
		!Read<char>(y) ||
		!Read<char>(z) ||
		!Read<char>(w))
	{
		return stream.error;
	}
	data.dir.x = UnpackUnit(x);
	data.dir.y = UnpackUnit(y);
	data.dir.z = UnpackUnit(z);
	data.dir.w = UnpackUnit(w);

	if (!Read<char>(throttle))
	{
		return stream.error;
	}
	data.throttle = UnpackUnit(throttle);

	if (!Read<float>(data.timestamp))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_FIREWEAPON
//--------------------------------------------------------------------------//

// The flag byte in front of the target in multiplayer.
enum
{
	FIREWEAPON_X_BYTE = 0x01,
	FIREWEAPON_X_SHORT = 0x02,
	FIREWEAPON_Y_BYTE = 0x04,
	FIREWEAPON_Y_SHORT = 0x08,
	FIREWEAPON_Z_BYTE = 0x10,
	FIREWEAPON_Z_SHORT = 0x20,		// (never set: z travels as a byte or in full)
	FIREWEAPON_ONE = 0x40,			// one hardpoint: its count is left out
};

CDAPFireWeapon::CDAPFireWeapon() : target(FLT_MAX, FLT_MAX, FLT_MAX)
{
	SetType(FLPACKET_COMMON_FIREWEAPON);
}

int CDAPFireWeapon::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(object))
	{
		return PACKET_E_WRITE;
	}

	if (SinglePlayer())
	{
		if (!Write<PacketVector>(target) ||
			!Write<unsigned char>(static_cast<unsigned char>(hpIds.size())))
		{
			return PACKET_E_WRITE;
		}
	}
	else
	{
		unsigned char flags = 0;
		const float x = static_cast<float>(fabs(target.x));
		if (x < 64.0)
		{
			flags = FIREWEAPON_X_BYTE;
		}
		else if (x < 8192.0)
		{
			flags = FIREWEAPON_X_SHORT;
		}
		const float y = static_cast<float>(fabs(target.y));
		if (y < 64.0)
		{
			flags |= FIREWEAPON_Y_BYTE;
		}
		else if (y < 8192.0)
		{
			flags |= FIREWEAPON_Y_SHORT;
		}
		if (fabs(target.z) < 64.0)
		{
			flags |= FIREWEAPON_Z_BYTE;
		}
		if (hpIds.size() == 1)
		{
			flags |= FIREWEAPON_ONE;
		}

		// A coordinate as a byte (in 64ths), as 16 bits (in 8192ths) or in
		// full.
		const auto writeCoordinate = [this, flags](float value, unsigned char byteFlag, unsigned char shortFlag)
		{
			if ((flags & byteFlag) != 0)
			{
				return Write<char>(static_cast<char>(PacketTruncate(value * (1.0f / 64.0f) * 127.0)));
			}
			if ((flags & shortFlag) != 0)
			{
				return Write<short>(static_cast<short>(PacketTruncate(value * (1.0f / 8192.0f) * 32767.0)));
			}
			return Write<float>(value);
		};

		if (!Write<unsigned char>(flags) ||
			!writeCoordinate(target.x, FIREWEAPON_X_BYTE, FIREWEAPON_X_SHORT) ||
			!writeCoordinate(target.y, FIREWEAPON_Y_BYTE, FIREWEAPON_Y_SHORT) ||
			!writeCoordinate(target.z, FIREWEAPON_Z_BYTE, FIREWEAPON_Z_SHORT))
		{
			return PACKET_E_WRITE;
		}

		const unsigned char count = static_cast<unsigned char>(hpIds.size());
		if (count != 1 && !Write<unsigned char>(count))
		{
			return PACKET_E_WRITE;
		}
	}

	for (unsigned short id : hpIds)
	{
		if (!Write<unsigned short>(id))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPFireWeapon::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(object))
	{
		return stream.error;
	}

	unsigned char count;
	if (SinglePlayer())
	{
		if (!Read<PacketVector>(target) ||
			!Read<unsigned char>(count))
		{
			return stream.error;
		}
	}
	else
	{
		unsigned char flags;
		if (!Read<unsigned char>(flags))
		{
			return stream.error;
		}

		const auto readCoordinate = [this, flags](float& value, unsigned char byteFlag, unsigned char shortFlag)
		{
			if ((flags & byteFlag) != 0)
			{
				char packed;
				if (!Read<char>(packed))
				{
					return false;
				}
				value = static_cast<float>(packed * (64.0 / 127.0));
				return true;
			}
			if ((flags & shortFlag) != 0)
			{
				short packed;
				if (!Read<short>(packed))
				{
					return false;
				}
				value = static_cast<float>(packed * (8192.0 / 32767.0));
				return true;
			}
			return Read<float>(value);
		};

		if (!readCoordinate(target.x, FIREWEAPON_X_BYTE, FIREWEAPON_X_SHORT) ||
			!readCoordinate(target.y, FIREWEAPON_Y_BYTE, FIREWEAPON_Y_SHORT) ||
			!readCoordinate(target.z, FIREWEAPON_Z_BYTE, FIREWEAPON_Z_SHORT))
		{
			return stream.error;
		}

		if ((flags & FIREWEAPON_ONE) != 0)
		{
			count = 1;
		}
		else if (!Read<unsigned char>(count))
		{
			return stream.error;
		}
	}

	for (unsigned char i = 0; i < count; i++)
	{
		unsigned short id;
		if (!Read<unsigned short>(id))
		{
			return stream.error;
		}
		hpIds.push_back(id);
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_SETTARGET
//--------------------------------------------------------------------------//

CDAPSetTarget::CDAPSetTarget()
{
	SetType(FLPACKET_COMMON_SETTARGET);
}

int CDAPSetTarget::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned int>(target) ||
		!Write<unsigned short>(slot) ||
		!Write<unsigned short>(subObjID))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetTarget::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned int>(target) ||
		!Read<unsigned short>(slot) ||
		!Read<unsigned short>(subObjID))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_CHATMSG
//--------------------------------------------------------------------------//

// A CHAT_ID travels as the one 32 bit number it compares as.
static CHAT_ID ChatIdFromValue(unsigned int value)
{
	CHAT_ID id(static_cast<unsigned short>(value), ((value >> 16) & 0xFF) != 0);
	id.unknown03 = static_cast<unsigned char>(value >> 24);
	return id;
}

CDAPChatMsg::CDAPChatMsg()
{
	SetType(FLPACKET_COMMON_CHATMSG);
}

CDAPChatMsg::~CDAPChatMsg()
{
	delete[] data;
}

void CDAPChatMsg::SetData(const void* bytes, unsigned int size)
{
	delete[] data;
	if (bytes != nullptr && size != 0)
	{
		dataSize = size;
		data = new unsigned char[size];
		memcpy(data, bytes, size);
	}
	else
	{
		dataSize = 0;
		data = nullptr;
	}
}

int CDAPChatMsg::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(dataSize) ||
		!WriteBytes(data, dataSize) ||
		!Write<unsigned int>(to.value()) ||
		!Write<unsigned int>(from.value()))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPChatMsg::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	delete[] data;
	data = nullptr;
	unsigned int toValue, fromValue;
	if (!Read<unsigned int>(dataSize) ||
		!ReadArray(data, dataSize) ||
		!Read<unsigned int>(toValue) ||
		!Read<unsigned int>(fromValue))
	{
		return stream.error;
	}
	to = ChatIdFromValue(toValue);
	from = ChatIdFromValue(fromValue);
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_ACTIVATEEQUIP, _ACTIVATECRUISE, _ACTIVATETHRUSTERS
//--------------------------------------------------------------------------//

CDAPActivateEquip::CDAPActivateEquip()
{
	SetType(FLPACKET_COMMON_ACTIVATEEQUIP);
}

int CDAPActivateEquip::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned short>(id) ||
		!Write<bool>(activate))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPActivateEquip::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned short>(id) ||
		!Read<bool>(activate))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPActivateCruise::CDAPActivateCruise()
{
	SetType(FLPACKET_COMMON_ACTIVATECRUISE);
}

int CDAPActivateCruise::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<bool>(activate) ||
		!Write<bool>(unknown25))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPActivateCruise::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<bool>(activate) ||
		!Read<bool>(unknown25))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPActivateThrusters::CDAPActivateThrusters()
{
	SetType(FLPACKET_COMMON_ACTIVATETHRUSTERS);
}

int CDAPActivateThrusters::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<bool>(activate))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPActivateThrusters::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<bool>(activate))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_GOTRADELANE, _STOPTRADELANE
//--------------------------------------------------------------------------//

CDAPGoTradelane::CDAPGoTradelane()
{
	SetType(FLPACKET_COMMON_GOTRADELANE);
}

int CDAPGoTradelane::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned int>(ring1) ||
		!Write<unsigned int>(ring2) ||
		!Write<bool>(instant))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPGoTradelane::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned int>(ring1) ||
		!Read<unsigned int>(ring2) ||
		!Read<bool>(instant))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPStopTradelane::CDAPStopTradelane()
{
	SetType(FLPACKET_COMMON_STOPTRADELANE);
}

int CDAPStopTradelane::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned int>(ring1) ||
		!Write<unsigned int>(ring2))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPStopTradelane::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned int>(ring1) ||
		!Read<unsigned int>(ring2))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_PLAYER_TRADE
//--------------------------------------------------------------------------//

CDAPPlayerTrade::CDAPPlayerTrade()
{
	SetType(FLPACKET_COMMON_PLAYER_TRADE);
}

int CDAPPlayerTrade::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(static_cast<unsigned char>(unknown20)))
	{
		return PACKET_E_WRITE;
	}

	// The server adds unknown28 to the events SET_MONEY, ADD_EQUIP, DEL_EQUIP and ACCEPT.
	const bool server = IsMPServer();
	bool done = true;
	switch (unknown20)
	{
	case PLAYERTRADE_INITIATE:
	case PLAYERTRADE_REQUEST:
	case PLAYERTRADE_STOP_REQUEST:
		done = Write<unsigned int>(unknown28);
		break;

	case PLAYERTRADE_TERMINATE:
		done = Write<char>(static_cast<char>(unknown24));
		break;

	case PLAYERTRADE_SET_MONEY:
		done = Write<unsigned int>(unknown2C) &&
			(!server || Write<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_ADD_EQUIP:
		done = Write<unsigned int>(unknown34) &&
			Write<unsigned int>(unknown38) &&
			Write<float>(unknown3C) &&
			Write<unsigned short>(unknown40) &&
			(!server || Write<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_DEL_EQUIP:
		done = Write<unsigned int>(unknown34) &&
			Write<unsigned int>(unknown38) &&
			Write<unsigned short>(unknown40) &&
			(!server || Write<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_ACCEPT:
		done = Write<bool>(unknown30) &&
			(!server || Write<unsigned int>(unknown28));
		break;
	}

	if (!done)
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPPlayerTrade::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(unknown20))
	{
		return stream.error;
	}

	const bool client = !IsMPServer();
	bool done = true;
	switch (unknown20)
	{
	case PLAYERTRADE_INITIATE:
	case PLAYERTRADE_REQUEST:
	case PLAYERTRADE_STOP_REQUEST:
		done = Read<unsigned int>(unknown28);
		break;

	case PLAYERTRADE_TERMINATE:
		done = Read<char>(unknown24);
		break;

	case PLAYERTRADE_SET_MONEY:
		done = Read<unsigned int>(unknown2C) &&
			(!client || Read<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_ADD_EQUIP:
		done = Read<unsigned int>(unknown34) &&
			Read<unsigned int>(unknown38) &&
			Read<float>(unknown3C) &&
			Read<unsigned short>(unknown40) &&
			(!client || Read<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_DEL_EQUIP:
		done = Read<unsigned int>(unknown34) &&
			Read<unsigned int>(unknown38) &&
			Read<unsigned short>(unknown40) &&
			(!client || Read<unsigned int>(unknown28));
		break;

	case PLAYERTRADE_ACCEPT:
		// As shipped: the client passes over the server's unknown28 without
		// reading it (the shipped code writes the packet's own value over it
		// in the receive buffer), so that it stays 0 here.
		done = Read<bool>(unknown30) &&
			(!client || Skip(sizeof(unsigned int), PACKET_E_WRITE));
		break;
	}

	if (!done)
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_JETTISONCARGO, _TRACTOROBJECTS
//--------------------------------------------------------------------------//

CDAPJettisonCargo::CDAPJettisonCargo()
{
	SetType(FLPACKET_COMMON_JETTISONCARGO);
}

int CDAPJettisonCargo::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned short>(slot) ||
		!Write<unsigned int>(count))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPJettisonCargo::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned short>(slot) ||
		!Read<unsigned int>(count))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPTractorObjects::CDAPTractorObjects()
{
	SetType(FLPACKET_COMMON_TRACTOROBJECTS);
}

int CDAPTractorObjects::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(ship) ||
		!Write<unsigned short>(unknown24) ||
		!Write<unsigned short>(static_cast<unsigned short>(objects.size())))
	{
		return PACKET_E_WRITE;
	}
	for (unsigned int object : objects)
	{
		if (!Write<unsigned int>(object))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPTractorObjects::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned short count;
	if (!Read<unsigned int>(ship) ||
		!Read<unsigned short>(unknown24) ||
		!Read<unsigned short>(count))
	{
		return stream.error;
	}
	for (unsigned short i = 0; i < count; i++)
	{
		unsigned int object;
		if (!Read<unsigned int>(object))
		{
			return stream.error;
		}
		objects.push_back(object);
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_POP_UP_DIALOG
//--------------------------------------------------------------------------//

CDAPPopUpDialog::CDAPPopUpDialog()
{
	SetType(FLPACKET_COMMON_POP_UP_DIALOG);
}

int CDAPPopUpDialog::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!WriteFmtStr(title) ||
		!WriteFmtStr(text) ||
		!Write<unsigned int>(button))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPPopUpDialog::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!ReadFmtStr(title) ||
		!ReadFmtStr(text) ||
		!Read<unsigned int>(button))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// The data packets
//--------------------------------------------------------------------------//

CDAPSetWeaponGroup::CDAPSetWeaponGroup()
{
	SetType(FLPACKET_COMMON_SET_WEAPON_GROUP);
}

int CDAPSetWeaponGroup::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned int size = static_cast<unsigned int>(groups.size());
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(size) ||
		!WriteBytes(groups.data(), size))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetWeaponGroup::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size) ||
		!CanRead(size))
	{
		return stream.error;
	}
	groups.resize(size);
	if (!ReadBytes(groups.data(), size))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSetVisitedState::CDAPSetVisitedState()
{
	SetType(FLPACKET_COMMON_SET_VISITED_STATE);
}

namespace
{
	// The bytes of one visit on the wire.
	constexpr unsigned int VISIT_ENTRY_SIZE = 4 + 1;
}

int CDAPSetVisitedState::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned int count = static_cast<unsigned int>(visits.size());
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(sizeof(int) + count * VISIT_ENTRY_SIZE) ||
		!Write<int>(static_cast<int>(count)))
	{
		return PACKET_E_WRITE;
	}
	for (const VisitEntry& visit : visits)
	{
		if (!Write<unsigned int>(visit.id) ||
			!Write<unsigned char>(visit.flags))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPSetVisitedState::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	int count;
	if (!Read<unsigned int>(size) ||
		!Read<int>(count))
	{
		return stream.error;
	}
	if (count < 0 || size != sizeof(int) + static_cast<uint64_t>(count) * VISIT_ENTRY_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!CanRead(static_cast<uint64_t>(count) * VISIT_ENTRY_SIZE))
	{
		return stream.error;
	}

	visits.resize(count);
	for (VisitEntry& visit : visits)
	{
		if (!Read<unsigned int>(visit.id) ||
			!Read<unsigned char>(visit.flags))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPRequestBestPath::CDAPRequestBestPath()
{
	SetType(FLPACKET_COMMON_REQUEST_BEST_PATH);
}

namespace
{
	// The padding behind failed, and the bytes of the header (id, count,
	// failed, padding) and of one waypoint on the wire.
	constexpr unsigned int BEST_PATH_PADDING = 3;
	constexpr unsigned int BEST_PATH_HEADER_SIZE = 4 + 4 + 1 + BEST_PATH_PADDING;
	constexpr unsigned int BEST_PATH_WAYPOINT_SIZE = 5 * 4;
}

int CDAPRequestBestPath::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned int count = static_cast<unsigned int>(path.waypoints.size());
	const unsigned char padding[BEST_PATH_PADDING] = {};
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(BEST_PATH_HEADER_SIZE + count * BEST_PATH_WAYPOINT_SIZE) ||
		!Write<unsigned int>(path.id) ||
		!Write<int>(static_cast<int>(count)) ||
		!Write<bool>(path.failed) ||
		!WriteBytes(padding, BEST_PATH_PADDING))
	{
		return PACKET_E_WRITE;
	}
	for (const BestPathWaypoint& waypoint : path.waypoints)
	{
		if (!Write<float>(waypoint.position.x) ||
			!Write<float>(waypoint.position.y) ||
			!Write<float>(waypoint.position.z) ||
			!Write<unsigned int>(waypoint.object) ||
			!Write<unsigned int>(waypoint.system))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPRequestBestPath::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	int count;
	if (!Read<unsigned int>(size) ||
		!Read<unsigned int>(path.id) ||
		!Read<int>(count) ||
		!Read<bool>(path.failed) ||
		!Skip(BEST_PATH_PADDING, PACKET_E_READ))
	{
		return stream.error;
	}
	if (count < 0 || size != BEST_PATH_HEADER_SIZE + static_cast<uint64_t>(count) * BEST_PATH_WAYPOINT_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!CanRead(static_cast<uint64_t>(count) * BEST_PATH_WAYPOINT_SIZE))
	{
		return stream.error;
	}

	path.waypoints.resize(count);
	for (BestPathWaypoint& waypoint : path.waypoints)
	{
		if (!Read<float>(waypoint.position.x) ||
			!Read<float>(waypoint.position.y) ||
			!Read<float>(waypoint.position.z) ||
			!Read<unsigned int>(waypoint.object) ||
			!Read<unsigned int>(waypoint.system))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPRequestPlayerStats::CDAPRequestPlayerStats()
{
	SetType(FLPACKET_COMMON_REQUEST_PLAYER_STATS);
}

namespace
{
	// The bytes of the request, of the answer's header and of one kill or
	// feeling on the wire.
	constexpr unsigned int PLAYER_STATS_REQUEST_SIZE = 4;
	constexpr unsigned int PLAYER_STATS_HEADER_SIZE = 13 * 4;
	constexpr unsigned int PLAYER_STATS_ENTRY_SIZE = 2 * 4;
}

int CDAPRequestPlayerStats::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}
	if (!answer)
	{
		if (!Write<unsigned int>(PLAYER_STATS_REQUEST_SIZE) ||
			!Write<int>(0))
		{
			return PACKET_E_WRITE;
		}
		return EndWrite(written);
	}

	const unsigned int kills = static_cast<unsigned int>(stats.kills.size());
	const unsigned int feelings = static_cast<unsigned int>(stats.feelings.size());
	if (!Write<unsigned int>(PLAYER_STATS_HEADER_SIZE + (kills + feelings) * PLAYER_STATS_ENTRY_SIZE) ||
		!Write<int>(stats.missionsCompleted) ||
		!Write<int>(stats.missionsAborted) ||
		!Write<int>(stats.missionsFailed) ||
		!Write<float>(stats.cashEarned) ||
		!Write<float>(stats.timePlayed) ||
		!Write<int>(stats.systemsVisited) ||
		!Write<int>(stats.basesVisited) ||
		!Write<int>(stats.holesVisited) ||
		!Write<int>(static_cast<int>(kills)) ||
		!Write<int>(stats.rank) ||
		!Write<int>(stats.worth) ||
		!Write<int>(stats.moneyToNextRank) ||
		!Write<int>(static_cast<int>(feelings)))
	{
		return PACKET_E_WRITE;
	}
	for (const ShipTypeKills& kill : stats.kills)
	{
		if (!Write<unsigned int>(kill.type) ||
			!Write<int>(kill.count))
		{
			return PACKET_E_WRITE;
		}
	}
	for (const FLPACKET_REPRELATION& feeling : stats.feelings)
	{
		if (!Write<unsigned int>(feeling.group) ||
			!Write<float>(feeling.feeling))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPRequestPlayerStats::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size))
	{
		return stream.error;
	}
	answer = size != PLAYER_STATS_REQUEST_SIZE;
	if (!answer)
	{
		// (What the request holds is not looked at.)
		if (!Skip(PLAYER_STATS_REQUEST_SIZE, PACKET_E_READ))
		{
			return stream.error;
		}
		return EndRead(read);
	}

	int kills;
	int feelings;
	if (!Read<int>(stats.missionsCompleted) ||
		!Read<int>(stats.missionsAborted) ||
		!Read<int>(stats.missionsFailed) ||
		!Read<float>(stats.cashEarned) ||
		!Read<float>(stats.timePlayed) ||
		!Read<int>(stats.systemsVisited) ||
		!Read<int>(stats.basesVisited) ||
		!Read<int>(stats.holesVisited) ||
		!Read<int>(kills) ||
		!Read<int>(stats.rank) ||
		!Read<int>(stats.worth) ||
		!Read<int>(stats.moneyToNextRank) ||
		!Read<int>(feelings))
	{
		return stream.error;
	}
	if (kills < 0 || feelings < 0 ||
		size != PLAYER_STATS_HEADER_SIZE + (static_cast<uint64_t>(kills) + feelings) * PLAYER_STATS_ENTRY_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!CanRead(size - PLAYER_STATS_HEADER_SIZE))
	{
		return stream.error;
	}

	stats.kills.resize(kills);
	for (ShipTypeKills& kill : stats.kills)
	{
		if (!Read<unsigned int>(kill.type) ||
			!Read<int>(kill.count))
		{
			return stream.error;
		}
	}
	stats.feelings.resize(feelings);
	for (FLPACKET_REPRELATION& feeling : stats.feelings)
	{
		if (!Read<unsigned int>(feeling.group) ||
			!Read<float>(feeling.feeling))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPRequestGroupPositions::CDAPRequestGroupPositions()
{
	SetType(FLPACKET_COMMON_REQUEST_GROUP_POSITIONS);
}

namespace
{
	// The bytes of one position on the wire.
	constexpr unsigned int GROUP_POSITION_SIZE = 6 * 4;
}

int CDAPRequestGroupPositions::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned int count = static_cast<unsigned int>(positions.size());
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(sizeof(int) + count * GROUP_POSITION_SIZE) ||
		!Write<int>(static_cast<int>(count)))
	{
		return PACKET_E_WRITE;
	}
	for (const GroupPosition& position : positions)
	{
		if (!Write<float>(position.position.x) ||
			!Write<float>(position.position.y) ||
			!Write<float>(position.position.z) ||
			!Write<unsigned int>(position.base) ||
			!Write<unsigned int>(position.system) ||
			!Write<int>(position.reputation))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPRequestGroupPositions::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	int count;
	if (!Read<unsigned int>(size) ||
		!Read<int>(count))
	{
		return stream.error;
	}
	if (count < 0 || size != sizeof(int) + static_cast<uint64_t>(count) * GROUP_POSITION_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!CanRead(static_cast<uint64_t>(count) * GROUP_POSITION_SIZE))
	{
		return stream.error;
	}

	positions.resize(count);
	for (GroupPosition& position : positions)
	{
		if (!Read<float>(position.position.x) ||
			!Read<float>(position.position.y) ||
			!Read<float>(position.position.z) ||
			!Read<unsigned int>(position.base) ||
			!Read<unsigned int>(position.system) ||
			!Read<int>(position.reputation))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPSetMissionLog::CDAPSetMissionLog()
{
	SetType(FLPACKET_COMMON_SET_MISSION_LOG);
}

namespace
{
	// The bytes of the type and the count, and of the smallest entry (a
	// FmtStr's id and count of values).
	constexpr unsigned int MISSION_LOG_HEADER_SIZE = 2 * 4;
	constexpr unsigned int MISSION_LOG_TEXT_MIN_SIZE = 6;
}

int CDAPSetMissionLog::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	unsigned int size = MISSION_LOG_HEADER_SIZE;
	for (const FmtStr& entry : log.entries)
	{
		size += entry.get_flattened_size();
	}
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(size) ||
		!Write<int>(log.type) ||
		!Write<int>(static_cast<int>(log.entries.size())))
	{
		return PACKET_E_WRITE;
	}
	for (const FmtStr& entry : log.entries)
	{
		if (!WriteFmtStr(entry))
		{
			return PACKET_E_WRITE;
		}
	}
	return EndWrite(written);
}

int CDAPSetMissionLog::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	int count;
	if (!Read<unsigned int>(size))
	{
		return stream.error;
	}
	if (size < MISSION_LOG_HEADER_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!CanRead(size) ||
		!Read<int>(log.type) ||
		!Read<int>(count))
	{
		return stream.error;
	}
	if (count < 0 || static_cast<unsigned int>(count) > (size - MISSION_LOG_HEADER_SIZE) / MISSION_LOG_TEXT_MIN_SIZE)
	{
		return PACKET_E_INVALID_ARG;
	}

	// Each entry is walked within the data before it is unflattened; the
	// entries must fill the size exactly.
	const unsigned int end = stream.size + size - MISSION_LOG_HEADER_SIZE;
	log.entries.resize(count);
	for (FmtStr& entry : log.entries)
	{
		if (!ReadFmtStr(entry))
		{
			return stream.error;
		}
	}
	if (stream.size != end)
	{
		return PACKET_E_INVALID_ARG;
	}
	return EndRead(read);
}

CDAPSetInterfaceState::CDAPSetInterfaceState()
{
	SetType(FLPACKET_COMMON_SET_INTERFACE_STATE);
}

int CDAPSetInterfaceState::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(sizeof(int)) ||
		!Write<int>(state))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSetInterfaceState::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size))
	{
		return stream.error;
	}
	if (size != sizeof(int))
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!Read<int>(state))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestRankLevel::CDAPRequestRankLevel()
{
	SetType(FLPACKET_COMMON_REQUEST_RANK_LEVEL);
}

int CDAPRequestRankLevel::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(sizeof(int)) ||
		!Write<int>(level))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestRankLevel::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned int size;
	if (!Read<unsigned int>(size))
	{
		return stream.error;
	}
	if (size != sizeof(int))
	{
		return PACKET_E_INVALID_ARG;
	}
	if (!Read<int>(level))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

int RegisterCommonPackets(CDAPacketFactory* factory)
{
	if (factory == nullptr)
	{
		return PACKET_E_INVALID_ARG;
	}

	factory->Register(FLPACKET_COMMON_FIREWEAPON, "FLPACKET_COMMON_FIREWEAPON", CreatePacketOf<CDAPFireWeapon>);
	factory->Register(FLPACKET_COMMON_UPDATEOBJECT, "FLPACKET_COMMON_UPDATEOBJECT", CreatePacketOf<CDAPUpdateObject>);
	factory->Register(FLPACKET_COMMON_CHATMSG, "FLPACKET_COMMON_CHATMSG", CreatePacketOf<CDAPChatMsg>);
	factory->Register(FLPACKET_COMMON_ACTIVATEEQUIP, "FLPACKET_COMMON_ACTIVATEEQUIP", CreatePacketOf<CDAPActivateEquip>);
	factory->Register(FLPACKET_COMMON_SETTARGET, "FLPACKET_COMMON_SETTARGET", CreatePacketOf<CDAPSetTarget>);
	factory->Register(FLPACKET_COMMON_ACTIVATECRUISE, "FLPACKET_COMMON_ACTIVATECRUISE", CreatePacketOf<CDAPActivateCruise>);
	factory->Register(FLPACKET_COMMON_ACTIVATETHRUSTERS, "FLPACKET_COMMON_ACTIVATETHRUSTERS", CreatePacketOf<CDAPActivateThrusters>);
	factory->Register(FLPACKET_COMMON_GOTRADELANE, "FLPACKET_COMMON_GOTRADELANE", CreatePacketOf<CDAPGoTradelane>);
	factory->Register(FLPACKET_COMMON_STOPTRADELANE, "FLPACKET_COMMON_STOPTRADELANE", CreatePacketOf<CDAPStopTradelane>);
	factory->Register(FLPACKET_COMMON_SET_WEAPON_GROUP, "FLPACKET_COMMON_SET_WEAPON_GROUP", CreatePacketOf<CDAPSetWeaponGroup>);
	factory->Register(FLPACKET_COMMON_PLAYER_TRADE, "FLPACKET_COMMON_PLAYER_TRADE", CreatePacketOf<CDAPPlayerTrade>);
	factory->Register(FLPACKET_COMMON_SET_VISITED_STATE, "FLPACKET_COMMON_SET_VISITED_STATE", CreatePacketOf<CDAPSetVisitedState>);
	factory->Register(FLPACKET_COMMON_JETTISONCARGO, "FLPACKET_COMMON_JETTISONCARGO", CreatePacketOf<CDAPJettisonCargo>);
	factory->Register(FLPACKET_COMMON_REQUEST_BEST_PATH, "FLPACKET_COMMON_REQUEST_BEST_PATH", CreatePacketOf<CDAPRequestBestPath>);
	factory->Register(FLPACKET_COMMON_REQUEST_PLAYER_STATS, "FLPACKET_COMMON_REQUEST_PLAYER_STATS", CreatePacketOf<CDAPRequestPlayerStats>);
	factory->Register(FLPACKET_COMMON_POP_UP_DIALOG, "FLPACKET_COMMON_POP_UP_DIALOG", CreatePacketOf<CDAPPopUpDialog>);
	factory->Register(FLPACKET_COMMON_REQUEST_GROUP_POSITIONS, "FLPACKET_COMMON_REQUEST_GROUP_POSITIONS", CreatePacketOf<CDAPRequestGroupPositions>);
	factory->Register(FLPACKET_COMMON_SET_MISSION_LOG, "FLPACKET_COMMON_SET_MISSION_LOG", CreatePacketOf<CDAPSetMissionLog>);
	factory->Register(FLPACKET_COMMON_REQUEST_RANK_LEVEL, "FLPACKET_COMMON_REQUEST_RANK_LEVEL", CreatePacketOf<CDAPRequestRankLevel>);
	factory->Register(FLPACKET_COMMON_SET_INTERFACE_STATE, "FLPACKET_COMMON_SET_INTERFACE_STATE", CreatePacketOf<CDAPSetInterfaceState>);
	factory->Register(FLPACKET_COMMON_TRACTOROBJECTS, "FLPACKET_COMMON_TRACTOROBJECTS", CreatePacketOf<CDAPTractorObjects>);
	return PACKET_OK;
}
