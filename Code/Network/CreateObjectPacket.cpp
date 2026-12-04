#include "CreateObjectPacket.h"

#include <memory>

#include <Common/Common.h>

#include "HardpointNames.h"

/*
 * CreateObjectPacket.cpp
 *
 * The values FLPACKET_SERVER_CREATESHIP and _CREATESOLAR share, in the
 * stream.
 */

// The flags in front of every item of the equipment list: what follows and
// what is implied.
enum
{
	EQUIP_ITEM_EQUIPPED = 0x01,
	EQUIP_ITEM_UNKNOWN0F = 0x02,
	EQUIP_ITEM_COUNT_INT = 0x04,		// the count follows as 32 bits instead of 8
	EQUIP_ITEM_ID_SHORT = 0x08,			// the id follows as 16 bits instead of 8
	EQUIP_ITEM_HARDPOINT_NAME = 0x10,	// the hardpoint follows as a string, not as its number
	EQUIP_ITEM_INTERNAL = 0x20,			// no hardpoint
	EQUIP_ITEM_FULL_STATUS = 0x40,		// status 1.0, not transmitted
	EQUIP_ITEM_ONE = 0x80,				// count 1, not transmitted
};

// A fraction of 0 .. 1 as one byte, and back.
static unsigned char PackFraction(double value)
{
	return static_cast<unsigned char>(PacketTruncate(value * 255.0));
}

static double UnpackFraction(unsigned char value)
{
	return value * (1.0 / 255.0);
}

CDAPCreateObjectPacket::~CDAPCreateObjectPacket()
{
}

bool CDAPCreateObjectPacket::SerializeObject()
{
	// The hit points as a fraction of what the archetype has.
	const float hits = static_cast<float>(hitPoints);
	const int maxHits = Archetype::GetArchMaxHitPts(archID);
	const unsigned char health = maxHits != 0 ? PackFraction(static_cast<double>(hits) / maxHits) : 0;

	const unsigned char accessories = static_cast<unsigned char>(costume.accessories);
	if (!Write<unsigned int>(id) ||
		!Write<unsigned short>(Archetype::LargeIDToSmallID(archID)) ||
		!Write<unsigned int>(unknown28) ||
		!Write<int>(rep) ||
		!Write<unsigned int>(costume.body) ||
		!Write<unsigned int>(costume.head) ||
		!Write<unsigned char>(accessories) ||
		!WriteBytes(costume.accessory, costume.accessories * sizeof(unsigned int)) ||
		!Write<unsigned int>(voiceID) ||
		!Write<PacketVector>(pos) ||
		!Write<char>(PackUnit(dir.x)) ||
		!Write<char>(PackUnit(dir.y)) ||
		!Write<char>(PackUnit(dir.z)) ||
		!Write<char>(PackUnit(dir.w)) ||
		!Write<unsigned char>(health))
	{
		return false;
	}

	if (SinglePlayer() && !Write<unsigned int>(unknown6C))
	{
		return false;
	}

	const PacketEquipItems& items = equipment.GetItems();
	if (!Write<unsigned short>(static_cast<unsigned short>(items.size())))
	{
		return false;
	}
	for (const PacketEquipItem* item : items)
	{
		unsigned char flags = 0;
		unsigned char hardpointID = 0;
		if (item->equipped)
		{
			flags |= EQUIP_ITEM_EQUIPPED;
		}
		if (item->unknown0F)
		{
			flags |= EQUIP_ITEM_UNKNOWN0F;
		}
		if (item->count > 255)
		{
			flags |= EQUIP_ITEM_COUNT_INT;
		}
		if (item->id > 255)
		{
			flags |= EQUIP_ITEM_ID_SHORT;
		}
		if (item->hardpoint == nullptr)
		{
			flags |= EQUIP_ITEM_INTERNAL;
		}
		else
		{
			hardpointID = static_cast<unsigned char>(GetHardpointID(item->hardpoint));
			if (hardpointID == 0)
			{
				flags |= EQUIP_ITEM_HARDPOINT_NAME;
			}
		}
		if (item->count == 1)
		{
			flags |= EQUIP_ITEM_ONE;
		}
		if (item->status == 1.0f)
		{
			flags |= EQUIP_ITEM_FULL_STATUS;
		}

		if (!Write<unsigned char>(flags))
		{
			return false;
		}

		if ((flags & EQUIP_ITEM_ONE) == 0)
		{
			const bool written = (flags & EQUIP_ITEM_COUNT_INT) != 0
				? Write<int>(item->count)
				: Write<unsigned char>(static_cast<unsigned char>(item->count));
			if (!written)
			{
				return false;
			}
		}

		if ((flags & EQUIP_ITEM_FULL_STATUS) == 0 && !Write<unsigned char>(PackFraction(item->status)))
		{
			return false;
		}

		if (!Write<unsigned short>(Archetype::LargeIDToSmallID(item->archID)))
		{
			return false;
		}

		const bool idWritten = (flags & EQUIP_ITEM_ID_SHORT) != 0
			? Write<unsigned short>(item->id)
			: Write<unsigned char>(static_cast<unsigned char>(item->id));
		if (!idWritten)
		{
			return false;
		}

		if ((flags & EQUIP_ITEM_INTERNAL) == 0)
		{
			const bool hardpointWritten = (flags & EQUIP_ITEM_HARDPOINT_NAME) != 0
				? Write<unsigned char>(static_cast<unsigned char>(item->hardpointLength)) && WriteBytes(item->hardpoint, item->hardpointLength)
				: Write<unsigned char>(hardpointID);
			if (!hardpointWritten)
			{
				return false;
			}
		}
	}

	if (!Write<unsigned char>(static_cast<unsigned char>(groups.size())))
	{
		return false;
	}
	for (const CollisionGroupDesc& group : groups)
	{
		if (!Write<unsigned char>(static_cast<unsigned char>(group.id)) ||
			!Write<unsigned char>(PackFraction(group.health)))
		{
			return false;
		}
	}

	if (SinglePlayer())
	{
		if (!Write<unsigned int>(static_cast<unsigned int>(damage.damageEntries.size())))
		{
			return false;
		}
		for (const DamageEntry& entry : damage.damageEntries)
		{
			if (!Write<unsigned short>(entry.subObj) ||
				!Write<unsigned int>(entry.fate) ||
				!Write<float>(entry.health))
			{
				return false;
			}
		}
	}
	return true;
}

bool CDAPCreateObjectPacket::UnSerializeObject()
{
	unsigned short smallID;
	unsigned char accessories;
	if (!Read<unsigned int>(id) ||
		!Read<unsigned short>(smallID))
	{
		return false;
	}
	archID = Archetype::SmallIDToLargeID(smallID);

	costume.leftHand = 0;
	costume.rightHand = 0;
	if (!Read<unsigned int>(unknown28) ||
		!Read<int>(rep) ||
		!Read<unsigned int>(costume.body) ||
		!Read<unsigned int>(costume.head) ||
		!Read<unsigned char>(accessories))
	{
		return false;
	}
	costume.accessories = accessories;
	if (accessories > 0)
	{
		delete[] costume.accessory;
		if (!ReadArray(costume.accessory, accessories))
		{
			return false;
		}
	}

	char x, y, z, w;
	unsigned char health;
	if (!Read<unsigned int>(voiceID) ||
		!Read<PacketVector>(pos) ||
		!Read<char>(x) ||
		!Read<char>(y) ||
		!Read<char>(z) ||
		!Read<char>(w) ||
		!Read<unsigned char>(health))
	{
		return false;
	}
	dir.x = UnpackUnit(x);
	dir.y = UnpackUnit(y);
	dir.z = UnpackUnit(z);
	dir.w = UnpackUnit(w);
	hitPoints = static_cast<int>(PacketTruncate(Archetype::GetArchMaxHitPts(archID) * UnpackFraction(health)));

	if (SinglePlayer() && !Read<unsigned int>(unknown6C))
	{
		return false;
	}

	unsigned short count;
	if (!Read<unsigned short>(count))
	{
		return false;
	}
	for (unsigned short i = 0; i < count; i++)
	{
		auto item = std::make_unique<PacketEquipItem>();

		unsigned char flags;
		if (!Read<unsigned char>(flags))
		{
			return false;
		}
		item->unknown0F = (flags & EQUIP_ITEM_UNKNOWN0F) != 0;
		item->equipped = (flags & EQUIP_ITEM_EQUIPPED) != 0;

		if ((flags & EQUIP_ITEM_ONE) != 0)
		{
			item->count = 1;
		}
		else
		{
			const bool read = (flags & EQUIP_ITEM_COUNT_INT) != 0
				? Read<int>(item->count)
				: Read<unsigned char>(item->count);
			if (!read)
			{
				return false;
			}
		}

		if ((flags & EQUIP_ITEM_FULL_STATUS) != 0)
		{
			item->status = 1.0f;
		}
		else
		{
			unsigned char status;
			if (!Read<unsigned char>(status))
			{
				return false;
			}
			item->status = static_cast<float>(UnpackFraction(status));
		}

		unsigned short itemID;
		if (!Read<unsigned short>(itemID))
		{
			return false;
		}
		item->archID = Archetype::SmallIDToLargeID(itemID);

		const bool idRead = (flags & EQUIP_ITEM_ID_SHORT) != 0
			? Read<unsigned short>(item->id)
			: Read<unsigned char>(item->id);
		if (!idRead)
		{
			return false;
		}

		if ((flags & EQUIP_ITEM_INTERNAL) == 0)
		{
			if ((flags & EQUIP_ITEM_HARDPOINT_NAME) != 0)
			{
				unsigned char length;
				if (!Read<unsigned char>(length))
				{
					return false;
				}
				item->hardpointLength = length;
				if (length > 0 && !ReadArray(item->hardpoint, length))
				{
					return false;
				}
			}
			else
			{
				unsigned char hardpointID;
				if (!Read<unsigned char>(hardpointID))
				{
					return false;
				}
				const char* const name = GetHardpointName(hardpointID);
				if (name != nullptr)
				{
					item->hardpointLength = static_cast<unsigned short>(strlen(name) + 1);
					item->hardpoint = new char[item->hardpointLength];
					memcpy(item->hardpoint, name, item->hardpointLength);
				}
			}
		}
		equipment.Add(item.release());
	}

	unsigned char groupCount;
	if (!Read<unsigned char>(groupCount))
	{
		return false;
	}
	for (unsigned int i = 0; i < groupCount; i++)
	{
		unsigned char groupID;
		unsigned char groupHealth;
		if (!Read<unsigned char>(groupID) ||
			!Read<unsigned char>(groupHealth))
		{
			return false;
		}
		CollisionGroupDesc group;
		group.id = groupID;
		group.health = static_cast<float>(UnpackFraction(groupHealth));
		groups.push_back(group);
	}

	if (SinglePlayer())
	{
		unsigned int entries;
		if (!Read<unsigned int>(entries))
		{
			return false;
		}
		for (unsigned int i = 0; i < entries; i++)
		{
			DamageEntry entry;
			if (!Read<unsigned short>(entry.subObj) ||
				!Read<int>(entry.fate) ||
				!Read<float>(entry.health))
			{
				return false;
			}
			damage.damageEntries.push_back(entry);
		}
	}
	return true;
}
