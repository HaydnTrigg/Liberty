#include "EquipListPacket.h"

#include <memory>

/*
 * EquipListPacket.cpp
 *
 * The packets' equipment list and the base of the packets that carry one.
 *
 * Copy copies a hardpoint name by its length; the shipped code uses strcpy,
 * which runs past the end of a name that came without its terminator.
 */

//--------------------------------------------------------------------------//
// PacketEquipList
//--------------------------------------------------------------------------//

PacketEquipList::~PacketEquipList()
{
	for (PacketEquipItem* item : items)
	{
		delete item;
	}
}

void PacketEquipList::Copy(const PacketEquipList& other)
{
	for (const PacketEquipItem* source : other.items)
	{
		PacketEquipItem* const item = new PacketEquipItem;
		item->hardpointLength = source->hardpointLength;
		item->archID = source->archID;
		item->status = source->status;
		item->count = source->count;
		item->id = source->id;
		item->equipped = source->equipped;
		item->unknown0F = source->unknown0F;
		if (item->hardpointLength > 0 && source->hardpoint != nullptr)
		{
			item->hardpoint = new char[item->hardpointLength + 1]();
			memcpy(item->hardpoint, source->hardpoint, item->hardpointLength);
		}
		items.push_back(item);
	}
}

void PacketEquipList::Add(PacketEquipItem* item)
{
	items.push_back(item);
}

//--------------------------------------------------------------------------//
// CDAPEquipListPacket
//--------------------------------------------------------------------------//

int CDAPEquipListPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!SerializeList())
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPEquipListPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!UnSerializeList())
	{
		return stream.error;
	}
	return EndRead(read);
}

void CDAPEquipListPacket::SetEquipment(const PacketEquipList& list)
{
	equipment.Copy(list);
}

void CDAPEquipListPacket::GetEquipment(PacketEquipList& list) const
{
	list.Copy(equipment);
}

bool CDAPEquipListPacket::SerializeList()
{
	const PacketEquipItems& items = equipment.GetItems();
	if (!Write<unsigned short>(static_cast<unsigned short>(items.size())))
	{
		return false;
	}
	for (const PacketEquipItem* item : items)
	{
		if (!WriteItem(*item))
		{
			return false;
		}
	}
	return true;
}

bool CDAPEquipListPacket::UnSerializeList()
{
	unsigned short count;
	if (!Read<unsigned short>(count))
	{
		return false;
	}
	for (unsigned short i = 0; i < count; i++)
	{
		auto item = std::make_unique<PacketEquipItem>();
		if (!ReadItem(*item))
		{
			return false;
		}
		equipment.Add(item.release());
	}
	return true;
}

//--------------------------------------------------------------------------//
// The item in the stream
//--------------------------------------------------------------------------//

bool CDAPacket::WriteItem(const PacketEquipItem& item)
{
	return Write<int>(item.count) &&
		Write<float>(item.status) &&
		Write<unsigned int>(item.archID) &&
		Write<unsigned short>(item.id) &&
		Write<bool>(item.equipped) &&
		Write<bool>(item.unknown0F) &&
		Write<unsigned short>(item.hardpointLength) &&
		WriteBytes(item.hardpoint, item.hardpointLength);
}

bool CDAPacket::ReadItem(PacketEquipItem& item)
{
	return Read<int>(item.count) &&
		Read<float>(item.status) &&
		Read<unsigned int>(item.archID) &&
		Read<unsigned short>(item.id) &&
		Read<bool>(item.equipped) &&
		Read<bool>(item.unknown0F) &&
		Read<unsigned short>(item.hardpointLength) &&
		ReadArray(item.hardpoint, item.hardpointLength);
}
