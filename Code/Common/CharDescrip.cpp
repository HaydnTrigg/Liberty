#include <math.h>
#include <stdlib.h>
#include <string.h>

#include "Common.h"
#include "CommonInternal.h"
#include "Costume.h"
#include "CostumeDescriptions.h"
#include "INI_Reader.h"

/*
 * CharDescrip.cpp
 *
 * The costume descriptions of the characters: bodyparts.ini (the skeletons'
 * gender, the animation names, the petal animations and detail switch
 * tables the parts that follow use, the accessories, and the parts by type)
 * and costumes.ini (the costumes: a nickname, the parts by type and up to
 * eight accessories). Names in both files are ids written as numbers, or
 * nicknames.
 */

namespace
{
	// The descriptions, made on first use.
	CostumeDescriptions* Descriptions = nullptr;

	// The text get_name returns (one buffer for every part and accessory).
	char NameText[256];

	// The part types by the names of their bodyparts.ini headers and
	// costumes.ini values.
	const char* const PART_TYPE_NAMES[] = { "Body", "Head", "LeftHand", "RightHand" };

	// The id of a name: the number it is, or its hash.
	unsigned long NameToID(const char* name)
	{
		const unsigned long id = static_cast<unsigned long>(LegacyAtoi(name));
		if (id != 0)
		{
			return id;
		}
		return CreateID(name);
	}

	// The type of a part's name (-1 for none).
	int GetPartType(const char* name)
	{
		for (int type = 0; type < 4; type++)
		{
			if (_stricmp(PART_TYPE_NAMES[type], name) == 0)
			{
				return type;
			}
		}
		return -1;
	}

	// Adds a name to a list, unless the list has it (in any case).
	void AddName(std::list<std::string>& names, const char* name)
	{
		for (const std::string& known : names)
		{
			if (_stricmp(name, known.c_str()) == 0)
			{
				return;
			}
		}
		names.push_back(std::string(name));
	}
}

// A part's gender fits the costume's: a part without one fits either way, the
// first one given sets the costume's.
bool CostumeGenderAdjust(int* gender, int partGender)
{
	if (partGender == 0)
	{
		return true;
	}
	if (*gender == 0)
	{
		*gender = partGender;
		return true;
	}
	return *gender == partGender;
}

// Compares every part and accessory; costumes with differing accessory counts
// differ.
bool Costume_is_equal(const Costume& a, const Costume& b)
{
	if (a.accessories != b.accessories)
	{
		return false;
	}
	bool equal = a.head == b.head && a.body == b.body && a.leftHand == b.leftHand && a.rightHand == b.rightHand;
	for (int i = 0; i < a.accessories; i++)
	{
		if (a.accessory[i] != b.accessory[i])
		{
			equal = false;
		}
	}
	return equal;
}

//-----------------------------------------------------------------------------
// DetailSwitchTable
//-----------------------------------------------------------------------------

// Room for 16 entries; distances for a 20 degree field of view.
DetailSwitchTable::DetailSwitchTable() : fov(20.0f), sizex(1280.0f)
{
	table.reserve(16);
}

DetailSwitchTable::~DetailSwitchTable()
{
}

// The table runs from the largest distance down. Beyond either end the end's
// value; between two entries the straight line between them (1 when no pair
// brackets the distance).
float DetailSwitchTable::get_switch_distance(float distance) const
{
	const int count = static_cast<int>(table.size());
	if (distance >= table[0].first)
	{
		return table[0].second;
	}
	if (distance <= table[count - 1].first)
	{
		return table[count - 1].second;
	}
	for (int i = 0; i < count - 1; i++)
	{
		if (table[i].first >= distance && table[i + 1].first <= distance)
		{
			const float x0 = table[i].first;
			const float y0 = table[i].second;
			return y0 + (table[i + 1].second - y0) * (distance - x0) / (table[i + 1].first - x0);
		}
	}
	return 1.0f;
}

// A distance for another field of view.
float DetailSwitchTable::adjust_distance(float distance, float newFov, float) const
{
	const float DEGREES_TO_RADIANS = static_cast<float>(3.14159 / 180.0);
	const float a = static_cast<float>(tan(newFov * DEGREES_TO_RADIANS));
	const float b = static_cast<float>(tan(fov * DEGREES_TO_RADIANS));
	return distance * (a / b);
}

void DetailSwitchTable::add_table_entry(float distance, float value)
{
	table.push_back(std::pair<float, float>(distance, value));
}

// "switch = distance, value"; "fovx" is the whole field of view.
void DetailSwitchTable::read_from_ini(INI_Reader* ini)
{
	while (ini->read_value())
	{
		if (ini->is_value("switch"))
		{
			const float distance = static_cast<float>(ini->value_num(0));
			const float value = static_cast<float>(ini->value_num(1));
			add_table_entry(distance, value);
		}
		else if (ini->is_value("fovx"))
		{
			fov = static_cast<float>(ini->value_num(0) * 0.5);
		}
		else if (ini->is_value("sizex"))
		{
			sizex = static_cast<float>(ini->value_num(0));
		}
	}
}

//-----------------------------------------------------------------------------
// bodypart, accessory, costume
//-----------------------------------------------------------------------------

bodypart::bodypart() : id(0), gender(0), switchTable(nullptr), petalAnims(nullptr)
{
}

bodypart::~bodypart()
{
}

void bodypart::init(const char* name, const char* meshName, int partGender, std::list<std::string>* anims,
	DetailSwitchTable* table)
{
	id = NameToID(name);
	mesh = meshName;
	gender = partGender;
	petalAnims = anims;
	switchTable = table;
}

// The id as a decimal number.
const char* bodypart::get_name() const
{
	_ultoa(id, NameText, 10);
	return NameText;
}

accessory::accessory() : id(0)
{
}

accessory::~accessory()
{
}

void accessory::init(const char* name, const char* meshName, const char* accessoryHardpointName,
	const char* characterHardpointName, const std::list<std::string>& materialList)
{
	id = NameToID(name);
	mesh = meshName;
	accessoryHardpoint = accessoryHardpointName;
	characterHardpoint = characterHardpointName;
	materials = materialList;
}

// The id as a decimal number.
const char* accessory::get_name() const
{
	_ultoa(id, NameText, 10);
	return NameText;
}

costume::costume() : id(0), gender(0), parts(), accessories(0)
{
}

costume::~costume()
{
}

// A part of the costume by its type; the costume takes the part's gender
// unless it has one.
void costume::set_part(int type, const bodypart* part)
{
	parts[type] = part;
	CostumeGenderAdjust(&gender, part->get_gender());
}

//-----------------------------------------------------------------------------
// CostumeDescriptions
//-----------------------------------------------------------------------------

CostumeDescriptions::CostumeDescriptions()
{
}

CostumeDescriptions::~CostumeDescriptions()
{
}

const bodypart* CostumeDescriptions::find_bodypart(int type, unsigned long id) const
{
	const auto it = bodyparts[type].find(id);
	return it != bodyparts[type].end() ? &it->second : nullptr;
}

const bodypart* CostumeDescriptions::find_bodypart(int type, const char* name) const
{
	return find_bodypart(type, NameToID(name));
}

const accessory* CostumeDescriptions::find_accessory(unsigned long id) const
{
	const auto it = accessories.find(id);
	return it != accessories.end() ? &it->second : nullptr;
}

const accessory* CostumeDescriptions::find_accessory(const char* name) const
{
	return find_accessory(NameToID(name));
}

const costume* CostumeDescriptions::find_costume(unsigned long id) const
{
	const auto it = costumes.find(id);
	return it != costumes.end() ? &it->second : nullptr;
}

const costume* CostumeDescriptions::find_costume(const char* name) const
{
	return find_costume(NameToID(name));
}

void CostumeDescriptions::get_costume(const char* name, Costume& result) const
{
	get_costume(static_cast<int>(NameToID(name)), result);
}

// The ids of the costume's parts and accessories; an unknown costume is an
// error and gives an empty one.
void CostumeDescriptions::get_costume(int id, Costume& result) const
{
	const costume* found = find_costume(id);
	if (found == nullptr)
	{
		COMMON_ERROR("Costume id %x does not exist\n", id);
		result = Costume();
		return;
	}

	result.head = found->head != nullptr ? found->head->get_name_crc() : 0;
	result.body = found->body != nullptr ? found->body->get_name_crc() : 0;
	result.leftHand = found->leftHand != nullptr ? found->leftHand->get_name_crc() : 0;
	result.rightHand = found->rightHand != nullptr ? found->rightHand->get_name_crc() : 0;
	result.accessories = found->accessories;
	for (int i = 0; i < result.accessories; i++)
	{
		result.accessory[i] = found->accessory[i]->get_name_crc();
	}
}

// The gender the costume's parts agree on (0: either); parts of both genders
// are an error, and the first gender found counts.
int CostumeDescriptions::get_costume_gender(const Costume& c) const
{
	int gender = 0;
	const unsigned long parts[4] = { c.body, c.head, c.leftHand, c.rightHand };
	for (int type = 0; type < 4; type++)
	{
		if (parts[type] == 0)
		{
			continue;
		}
		const bodypart* part = find_bodypart(type, parts[type]);
		if (part == nullptr)
		{
			continue;
		}
		if (!CostumeGenderAdjust(&gender, part->get_gender()))
		{
			COMMON_ERROR("Costume body/head/lhand/rhand values %u/%u/%u/%u have inconsistent gender\n", c.body, c.head,
				c.leftHand, c.rightHand);
		}
	}
	return gender;
}

// An unknown value or block of bodyparts.ini (nothing is reported).
void CostumeDescriptions::warn(INI_Reader*)
{
}

// A [Body] / [Head] / [LeftHand] / [RightHand] block: the part's nickname and
// mesh (a part without either is dropped), the gender of the skeleton
// before it, the detail switch table and the petal animations read last.
void CostumeDescriptions::load_bodypart(int type, int gender, DetailSwitchTable* table, INI_Reader* ini)
{
	std::string nickname;
	std::string mesh;
	while (ini->read_value())
	{
		if (ini->is_value("nickname"))
		{
			nickname = ini->get_value_string();
		}
		else if (ini->is_value("mesh"))
		{
			mesh = ini->get_value_string();
		}
		else if (ini->is_value("multilevel"))
		{
			COMMON_WARNING("%s", "multilevel is obsolete");
		}
		else
		{
			warn(ini);
		}
	}

	if (nickname.empty() || mesh.empty())
	{
		return;
	}

	std::list<std::string>* anims = !petalAnims.empty() ? &petalAnims.back() : nullptr;

	bodypart part;
	part.init(nickname.c_str(), mesh.c_str(), gender, anims, table);
	bodyparts[type].insert(std::pair<const unsigned long, bodypart>(part.id, part));
}

// An [Accessory] block.
void CostumeDescriptions::load_accessory(INI_Reader* ini)
{
	std::string nickname;
	std::string mesh;
	std::string hardpoint;
	std::string bodyHardpoint;
	std::list<std::string> materials;
	while (ini->read_value())
	{
		if (ini->is_value("nickname"))
		{
			nickname = ini->get_value_string();
		}
		else if (ini->is_value("mesh"))
		{
			mesh = ini->get_value_string();
		}
		else if (ini->is_value("hardpoint"))
		{
			hardpoint = ini->get_value_string();
		}
		else if (ini->is_value("body_hardpoint"))
		{
			bodyHardpoint = ini->get_value_string();
		}
		else if (ini->is_value("material_library"))
		{
			materials.push_back(std::string(ini->get_value_string()));
		}
		else
		{
			warn(ini);
		}
	}

	accessory item;
	item.init(nickname.c_str(), mesh.c_str(), hardpoint.c_str(), bodyHardpoint.c_str(), materials);
	accessories.insert(std::pair<const unsigned long, accessory>(item.id, item));
}

void CostumeDescriptions::load_bodyparts(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		COMMON_ERROR("Cannot open bodyparts ini file: %s", file);
		return;
	}

	DetailSwitchTable* table = nullptr;
	int gender = 0;
	while (ini.read_header())
	{
		if (ini.is_header("Skeleton"))
		{
			gender = 0;
			while (ini.read_value())
			{
				if (ini.is_value("nomotion"))
				{
					COMMON_WARNING("%s", "nomotion is obsolete");
				}
				else if (ini.is_value("sex"))
				{
					const char* sex = ini.get_value_string();
					if (_stricmp(sex, "none") == 0)
					{
						gender = 0;
					}
					else if (_stricmp(sex, "male") == 0)
					{
						gender = 1;
					}
					else if (_stricmp(sex, "female") == 0)
					{
						gender = 2;
					}
					else
					{
						warn(&ini);
					}
				}
				else
				{
					warn(&ini);
				}
			}
		}
		else if (ini.is_header("Animations"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("anim"))
				{
					AddName(animations, ini.get_value_string());
				}
				else if (ini.is_value("preload"))
				{
					AddName(preloads, ini.get_value_string());
				}
				else
				{
					warn(&ini);
				}
			}
		}
		else if (ini.is_header("PetalAnimations"))
		{
			std::list<std::string> anims;
			while (ini.read_value())
			{
				if (ini.is_value("anim"))
				{
					AddName(anims, ini.get_value_string());
				}
				else
				{
					warn(&ini);
				}
			}
			petalAnims.push_back(anims);
		}
		else if (ini.is_header("DetailSwitchTable"))
		{
			DetailSwitchTable switchTable;
			switchTable.read_from_ini(&ini);
			switchTables.push_back(switchTable);
			table = &switchTables.back();
		}
		else if (ini.is_header("Accessory"))
		{
			load_accessory(&ini);
		}
		else
		{
			const int type = GetPartType(ini.get_header_ptr());
			if (type != -1)
			{
				load_bodypart(type, gender, table, &ini);
			}
			else
			{
				COMMON_ERROR("Unknown header %s in bodyparts.ini\n", ini.get_header_ptr());
			}
		}
	}
	ini.close();
}

// The [Costume] blocks: a nickname, parts by type name and accessories (the
// parts and accessories are loaded already).
void CostumeDescriptions::load_costumes(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		COMMON_ERROR("Cannot open costume ini file: %s", file);
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("Costume"))
		{
			COMMON_WARNING("Unknown header %s in costumes.ini\n", ini.get_header_ptr());
			continue;
		}

		costume c;
		char nickname[1024] = "";
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				const char* name = ini.get_value_string();
				strcpy(nickname, name);
				c.id = NameToID(name);
			}
			else if (ini.is_value("accessory"))
			{
				const char* name = ini.get_value_string();
				const accessory* found = find_accessory(name);
				if (found == nullptr)
				{
					COMMON_WARNING("Cannot find accessory %s for costume %s\n", name, nickname);
				}
				else if (c.accessories >= 8)
				{
					COMMON_WARNING("Too many accessories for costume %s, %s ignored\n", nickname, name);
				}
				else
				{
					c.accessory[c.accessories++] = found;
				}
			}
			else
			{
				const char* typeName = ini.get_name_ptr();
				const int type = GetPartType(typeName);
				if (type == -1)
				{
					COMMON_WARNING("Invalid part type %s for costume %s\n", typeName, nickname);
					continue;
				}

				const char* name = ini.get_value_string();
				const bodypart* found = find_bodypart(type, name);
				if (found != nullptr)
				{
					c.set_part(type, found);
				}
				else
				{
					COMMON_WARNING("Cannot find bodypart %s (type %s) for costume %s\n", name, typeName, nickname);
				}
			}
		}
		costumes.insert(std::pair<const unsigned long, costume>(c.id, c));
	}
	ini.close();
}

//-----------------------------------------------------------------------------
// The global descriptions
//-----------------------------------------------------------------------------

void LoadBodypartDescriptions(const char* file_name)
{
	if (Descriptions == nullptr)
	{
		Descriptions = new CostumeDescriptions;
	}
	Descriptions->load_bodyparts(file_name);
}

void LoadCostumeDescriptions(const char* file_name)
{
	if (Descriptions == nullptr)
	{
		Descriptions = new CostumeDescriptions;
	}
	Descriptions->load_costumes(file_name);
}

void FreeCostumeDescriptions()
{
	delete Descriptions;
	Descriptions = nullptr;
}

const CostumeDescriptions* GetCostumeDescriptions()
{
	return Descriptions;
}
