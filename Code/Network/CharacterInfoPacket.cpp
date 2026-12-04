#include "FLPacketServer.h"

#include <memory>

/*
 * CharacterInfoPacket.cpp
 *
 * FLPACKET_SERVER_CHARACTERINFO: the characters of an account, for the
 * character selection screen.
 *
 * The shipped code copies the name and the description of a character
 * without testing them against the buffer (on both sides: the next value
 * notices); here they are tested first like everything else.
 */

static PacketCostume* CopyCostume(const PacketCostume* from)
{
	if (from == nullptr)
	{
		return nullptr;
	}

	PacketCostume* const to = new PacketCostume;
	to->body = from->body;
	to->head = from->head;
	to->rightHand = from->rightHand;
	to->leftHand = from->leftHand;
	to->accessories = from->accessories;
	if (to->accessories > 0)
	{
		to->accessory = new unsigned int[to->accessories];
		for (unsigned int i = 0; i < to->accessories; i++)
		{
			to->accessory[i] = from->accessory[i];
		}
	}
	return to;
}

static CDAPCharacterInfo::Character* CopyCharacter(const CDAPCharacterInfo::Character& from)
{
	CDAPCharacterInfo::Character* const to = new CDAPCharacterInfo::Character;
	to->id = from.id;
	to->unknown200 = from.unknown200;
	to->unknown201 = from.unknown201;
	to->inUse = from.inUse;
	to->name = from.name;
	to->description = from.description;
	to->unknown224 = from.unknown224;
	to->unknown228 = from.unknown228;
	to->unknown22C = from.unknown22C;
	to->unknown230 = from.unknown230;
	to->unknown234 = from.unknown234;
	to->unknown238 = from.unknown238;
	to->unknown23C = from.unknown23C;
	to->unknown240 = from.unknown240;
	to->unknown244 = from.unknown244;
	to->unknown248 = from.unknown248;
	to->unknown24C = from.unknown24C;
	to->unknown250 = from.unknown250;
	to->unknown254 = from.unknown254;
	to->unknown258 = from.unknown258;
	to->unknown25C = from.unknown25C;
	to->costume = CopyCostume(from.costume);
	to->commCostume = CopyCostume(from.commCostume);
	to->equipment.Copy(from.equipment);
	to->unknown260 = static_cast<unsigned char>(to->equipment.GetItems().size());
	to->collisionGroups = from.collisionGroups;
	return to;
}

CDAPCharacterInfo::Character::~Character()
{
	delete costume;
	delete commCostume;
}

CDAPCharacterInfo::CDAPCharacterInfo()
{
	SetType(FLPACKET_SERVER_CHARACTERINFO);
}

CDAPCharacterInfo::~CDAPCharacterInfo()
{
	for (Character* character : characters)
	{
		delete character;
	}
}

void CDAPCharacterInfo::GetCharacters(std::list<Character*>& list) const
{
	for (const Character* character : characters)
	{
		if (character != nullptr)
		{
			list.push_back(CopyCharacter(*character));
		}
	}
}

void CDAPCharacterInfo::SetCharacters(const std::list<Character*>& list)
{
	for (const Character* character : list)
	{
		if (character != nullptr)
		{
			characters.push_back(CopyCharacter(*character));
		}
	}
}

int CDAPCharacterInfo::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned char count = static_cast<unsigned char>(characters.size());
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(count))
	{
		return PACKET_E_WRITE;
	}

	// (A count of 256 and more wraps, and the characters are left out.)
	if (count > 0)
	{
		for (const Character* character : characters)
		{
			if (character == nullptr)
			{
				continue;
			}

			const unsigned short fileLength = static_cast<unsigned short>(strlen(character->id.charFilename));
			const unsigned short nameLength = static_cast<unsigned short>(character->name.size());
			const unsigned short descriptionLength = static_cast<unsigned short>(character->description.size());
			if (!Write<unsigned short>(fileLength) ||
				!WriteBytes(character->id.charFilename, fileLength) ||
				!Write<unsigned char>(character->unknown200) ||
				!Write<unsigned char>(character->unknown201) ||
				!Write<unsigned char>(character->inUse) ||
				!Write<unsigned short>(nameLength) ||
				!WriteBytes(character->name.c_str(), WideBytes(nameLength)) ||
				!Write<unsigned short>(descriptionLength) ||
				!WriteBytes(character->description.c_str(), WideBytes(descriptionLength)) ||
				!Write<unsigned int>(character->unknown224) ||
				!Write<unsigned int>(character->unknown22C) ||
				!Write<unsigned int>(character->unknown228) ||
				!Write<unsigned int>(character->unknown230) ||
				!Write<unsigned int>(character->unknown234) ||
				!Write<unsigned int>(character->unknown238) ||
				!Write<unsigned int>(character->unknown23C) ||
				!Write<unsigned int>(character->unknown240) ||
				!Write<unsigned int>(character->unknown244) ||
				!Write<unsigned int>(character->unknown248) ||
				!Write<unsigned int>(character->unknown24C) ||
				!Write<float>(character->unknown250) ||
				!Write<unsigned int>(character->unknown254) ||
				!Write<unsigned int>(character->unknown258) ||
				!Write<unsigned int>(character->unknown25C))
			{
				return PACKET_E_WRITE;
			}

			for (const PacketCostume* costume : {character->costume, character->commCostume})
			{
				if (costume == nullptr)
				{
					if (!Write<unsigned char>(0))
					{
						return PACKET_E_WRITE;
					}
				}
				else if (!Write<unsigned char>(1) ||
					!Write<unsigned int>(costume->body) ||
					!Write<unsigned int>(costume->head) ||
					!Write<unsigned int>(costume->leftHand) ||
					!Write<unsigned int>(costume->rightHand) ||
					!Write<unsigned int>(costume->accessories) ||
					!WriteBytes(costume->accessory, costume->accessories * sizeof(unsigned int)))
				{
					return PACKET_E_WRITE;
				}
			}

			// The count byte is unknown260; the items that follow are the
			// list's (SetCharacters keeps the two equal).
			if (!Write<unsigned char>(character->unknown260))
			{
				return PACKET_E_WRITE;
			}
			for (const PacketEquipItem* item : character->equipment.GetItems())
			{
				if (!WriteItem(*item))
				{
					return PACKET_E_WRITE;
				}
			}

			if (!Write<unsigned int>(static_cast<unsigned int>(character->collisionGroups.size())))
			{
				return PACKET_E_WRITE;
			}
			for (const CollisionGroupDesc& group : character->collisionGroups)
			{
				if (!Write<unsigned short>(group.id) ||
					!Write<float>(group.health))
				{
					return PACKET_E_WRITE;
				}
			}
		}
	}

	if (!Write<unsigned int>(unknown20))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCharacterInfo::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned char count;
	if (!Read<unsigned char>(count))
	{
		return stream.error;
	}

	for (unsigned int i = 0; i < count; i++)
	{
		auto character = std::make_unique<Character>();

		// A file name longer than the member is refused.
		unsigned short fileLength;
		if (!Read<unsigned short>(fileLength))
		{
			return stream.error;
		}
		if (fileLength >= sizeof(character->id.charFilename))
		{
			return PACKET_E_TOO_LONG;
		}
		if (!ReadBytes(character->id.charFilename, fileLength))
		{
			return stream.error;
		}
		character->id.charFilename[fileLength] = 0;

		unsigned short nameLength;
		unsigned short descriptionLength;
		unsigned short* text;
		if (!Read<unsigned char>(character->unknown200) ||
			!Read<unsigned char>(character->unknown201) ||
			!Read<unsigned char>(character->inUse) ||
			!Read<unsigned short>(nameLength) ||
			!ReadArray(text, nameLength))
		{
			return stream.error;
		}
		character->name.assign(AsWide(text), nameLength);
		delete[] text;

		if (!Read<unsigned short>(descriptionLength) ||
			!ReadArray(text, descriptionLength))
		{
			return stream.error;
		}
		character->description.assign(AsWide(text), descriptionLength);
		delete[] text;

		if (!Read<unsigned int>(character->unknown224) ||
			!Read<unsigned int>(character->unknown22C) ||
			!Read<unsigned int>(character->unknown228) ||
			!Read<unsigned int>(character->unknown230) ||
			!Read<unsigned int>(character->unknown234) ||
			!Read<unsigned int>(character->unknown238) ||
			!Read<unsigned int>(character->unknown23C) ||
			!Read<unsigned int>(character->unknown240) ||
			!Read<unsigned int>(character->unknown244) ||
			!Read<unsigned int>(character->unknown248) ||
			!Read<unsigned int>(character->unknown24C) ||
			!Read<float>(character->unknown250) ||
			!Read<unsigned int>(character->unknown254) ||
			!Read<unsigned int>(character->unknown258) ||
			!Read<unsigned int>(character->unknown25C))
		{
			return stream.error;
		}

		for (PacketCostume** costume : {&character->costume, &character->commCostume})
		{
			unsigned char present;
			if (!Read<unsigned char>(present))
			{
				return stream.error;
			}
			if (present != 0)
			{
				*costume = new PacketCostume;
				if (!Read<unsigned int>((*costume)->body) ||
					!Read<unsigned int>((*costume)->head) ||
					!Read<unsigned int>((*costume)->leftHand) ||
					!Read<unsigned int>((*costume)->rightHand) ||
					!Read<unsigned int>((*costume)->accessories))
				{
					return stream.error;
				}
				if ((*costume)->accessories > 0 && !ReadArray((*costume)->accessory, (*costume)->accessories))
				{
					return stream.error;
				}
			}
		}

		if (!Read<unsigned char>(character->unknown260))
		{
			return stream.error;
		}
		for (unsigned int e = 0; e < character->unknown260; e++)
		{
			auto item = std::make_unique<PacketEquipItem>();
			if (!ReadItem(*item))
			{
				return stream.error;
			}
			character->equipment.Add(item.release());
		}

		unsigned int groupCount;
		if (!Read<unsigned int>(groupCount))
		{
			return stream.error;
		}
		for (unsigned int g = 0; g < groupCount; g++)
		{
			CollisionGroupDesc group;
			if (!Read<unsigned short>(group.id) ||
				!Read<float>(group.health))
			{
				return stream.error;
			}
			character->collisionGroups.push_back(group);
		}

		characters.push_back(character.release());
	}

	if (!Read<unsigned int>(unknown20))
	{
		return stream.error;
	}
	return EndRead(read);
}
