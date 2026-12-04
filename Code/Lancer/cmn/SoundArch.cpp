#include <stdlib.h>
#include <string.h>

#include <map>

#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <Sound/ISoundManager.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/SoundArch.h"

/*
 * cmn/SoundArch.cpp
 *
 * The sound archetypes: the [Sound] sections of the sound ini files, kept by
 * nickname. A sound loads its file into the sound manager (DALib::Sound)
 * while it is referenced (AddRef / Release); the sounds of a persistent
 * class stay loaded while the game is in space or in a base. A sound may
 * name a replacement for the lower levels of detail (lod1 / lod2; "NONE": no
 * sound): its references then go to that one.
 */

namespace
{
	// The attenuation of a sound, dB.
	const float MIN_ATTENUATION = -96.0f;

	// A range of one value is the minimum distance; the maximum is this many
	// times it.
	const float RANGE_SCALE = 30.0f;

	// The [Sound] type values.
	const struct
	{
		const char* name;
		unsigned int type;
	} SOUND_TYPES[] =
	{
		{ "normal", 0 },
		{ "interface", 1 },
		{ "voice", 2 },
		{ "music", 3 },
		{ "ambience", 4 }
	};

	// The [Sound] persistent values (a mask of classes).
	const unsigned int CLASS_SPACE = 1;
	const unsigned int CLASS_GAMEFLOW = 2;

	// The nickname of a level of detail without a sound.
	const unsigned int noneID = CreateID("NONE");

	// The level of detail of the sounds (0 - 2).
	int lodLevel = 0;
}

namespace Archetype
{
	// A [Sound] section.
	struct SoundImpl : public ISound
	{
		int get_handle() override;

		const char* get_file() const override
		{
			return file.value;
		}

		int get_type() const override
		{
			return type;
		}

		bool AddRef() override;
		int Release() override;
		int get_ref_count() override;

		int get_attenuation() override
		{
			return attenuation;
		}

		float get_min_distance() override
		{
			return min_distance;
		}

		float get_max_distance() override
		{
			return max_distance;
		}

		bool is_streamed() override
		{
			return streamer;
		}

		bool is_2d_sound() override
		{
			return is_2d;
		}

		float get_pitch() override;
		ISound* get_lod_sound() override;

		bool is_pitch_bendable() override
		{
			return pitch_bendable;
		}

		// A value of the section (false: unknown).
		bool read(INI_Reader& ini);

		// The values of another definition (its references kept; the sound
		// manager's archetype too unless reloaded or of another file).
		void assign(const SoundImpl& other, bool reload);

		// The sound of a level of detail takes the references.
		void set_lod(int level);

		UniqueCacheString file;
		int handle = -1;				// the sound manager's archetype
		float min_distance = 50.0f;		// range
		float max_distance = 300.0f;
		int attenuation = 0;			// dB, -96 - 0
		int crv_pitch = 0;				// the pitch's random range
		unsigned int type = 0;			// 0 normal, 1 interface, 2 voice, 3 music, 4 ambience
		unsigned int classes = 0;		// persistent: a mask of CLASS_*
		bool pitch_bendable = false;
		bool random_pitch = false;		// crv_pitch given
		bool streamer = false;
		bool is_2d = false;
		bool lod_set = false;			// the level of detail applied
		ID_String lods[2];				// the sounds of the levels of detail 1 / 2
		ISound* lod = nullptr;			// the sound played for this one (the level's)
		short lod_refs = 0;				// the references counted while another one plays
		short refs = 0;
	};
}

using Archetype::SoundImpl;

namespace
{
	// The sounds by the id of their nickname.
	std::map<unsigned int, SoundImpl> sounds;

	// The sound of a nickname (null: none).
	SoundImpl* Lookup(const ID_String& nickname)
	{
		auto it = sounds.find(nickname.id);
		if (it != sounds.end())
		{
			return &it->second;
		}

		return nullptr;
	}

	// A sound added; a sound of the same nickname is redefined.
	SoundImpl* Add(const ID_String& nickname, const SoundImpl& sound, bool reload)
	{
		SoundImpl* existing = nullptr;
		if (!nickname.IsEmpty())
		{
			existing = Lookup(nickname);
		}

		if (existing)
		{
			if (_stricmp(existing->nickname.get_string(), nickname.get_string()) == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Redefining sound '%s'.\n", __FILE__, __LINE__, nickname.get_string());
				existing->assign(sound, reload);
				return existing;
			}

			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Sound nickname collision (%s) and (%s)\n", __FILE__, __LINE__, existing->nickname.get_string(), nickname.get_string());
			return nullptr;
		}

		return &sounds.emplace(sound.nickname.id, sound).first->second;
	}
}

namespace Archetype
{
	bool SoundImpl::AddRef()
	{
		if (get_lod_sound() == this)
		{
			if (handle == -1 && DALib::Sound)
			{
				handle = SoundArch_CreateArchetype(this, nullptr);
			}

			refs++;
			return handle != -1;
		}

		if (lod)
		{
			return lod->AddRef();
		}

		lod_refs++;
		return true;
	}

	int SoundImpl::Release()
	{
		if (get_lod_sound() == this)
		{
			if (refs)
			{
				refs--;
			}

			if (refs <= 0 && handle != -1)
			{
				DALib::Sound->destroy_archetype(handle);
				handle = -1;
			}

			return refs;
		}

		if (lod)
		{
			return lod->Release();
		}

		if (lod_refs)
		{
			lod_refs--;
		}

		return lod_refs;
	}

	int SoundImpl::get_ref_count()
	{
		if (get_lod_sound() == this)
		{
			return refs;
		}

		if (lod)
		{
			return lod->get_ref_count();
		}

		return lod_refs;
	}

	int SoundImpl::get_handle()
	{
		if (get_lod_sound() == this)
		{
			return handle;
		}

		if (lod)
		{
			return lod->get_handle();
		}

		return -1;
	}

	float SoundImpl::get_pitch()
	{
		if (get_lod_sound() == this)
		{
			float pitch = 0.0f;
			if (random_pitch && crv_pitch > 0)
			{
				pitch = static_cast<float>(rand() % (crv_pitch * 2 + 1) - crv_pitch);
			}

			return pitch;
		}

		if (lod)
		{
			return lod->get_pitch();
		}

		return 0.0f;
	}

	ISound* SoundImpl::get_lod_sound()
	{
		if (!lod_set)
		{
			set_lod(lodLevel);
		}

		return lod;
	}

	void SoundImpl::set_lod(int level)
	{
		lod_set = true;
		if (lod == nullptr)
		{
			lod = this;
		}

		ISound* sound;
		if (level > 0 && !lods[level - 1].IsEmpty() && lods[level - 1].id != nickname.id)
		{
			if (lods[level - 1].id == noneID)
			{
				sound = nullptr;
			}
			else
			{
				sound = SoundArch_Find(lods[level - 1]);
				if (sound == nullptr)
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: [Sound] %s. Specified 'lod%d = %s' not found.  Sound won't play.", __FILE__, __LINE__, nickname.get_string(), level, lods[level - 1].get_string());
				}
			}
		}
		else
		{
			sound = this;
		}

		// The references move to the new sound.
		if (sound != lod)
		{
			const int count = get_ref_count();
			for (int i = count; i > 0; i--)
			{
				Release();
				if (sound)
				{
					sound->AddRef();
				}
			}

			lod = sound;
		}
	}

	bool SoundImpl::read(INI_Reader& ini)
	{
		if (ini.is_value("file"))
		{
			file = UniqueCacheString(ini.get_value_string());
			return true;
		}

		if (ini.is_value("attenuation"))
		{
			attenuation = static_cast<int>(ini.get_value_float(0));
			return true;
		}

		if (ini.is_value("range"))
		{
			min_distance = ini.get_value_float(0);
			if (ini.is_value_empty(1))
			{
				max_distance = RANGE_SCALE * min_distance;
			}
			else
			{
				max_distance = ini.get_value_float(1);
			}

			return true;
		}

		if (ini.is_value("persistent"))
		{
			const char* value = ini.get_value_string();
			if (_stricmp("space", value) == 0)
			{
				classes = CLASS_SPACE;
			}
			else if (_stricmp("gameflow", value) == 0)
			{
				classes = CLASS_GAMEFLOW;
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown 'persistent' value %s.\n", __FILE__, __LINE__, value);
			}

			return true;
		}

		if (ini.is_value("type"))
		{
			const char* value = ini.get_value_string();
			for (const auto& entry : SOUND_TYPES)
			{
				if (_stricmp(value, entry.name) == 0)
				{
					type = entry.type;
					return true;
				}
			}

			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown 'type' value %s.\n", __FILE__, __LINE__, value);
			return true;
		}

		if (ini.is_value("streamer"))
		{
			streamer = ini.get_bool(0);
			return true;
		}

		if (ini.is_value("is_2d"))
		{
			is_2d = ini.get_value_bool(0);
			return true;
		}

		if (ini.is_value("pitch_bendable"))
		{
			pitch_bendable = ini.get_bool(0);
			return true;
		}

		if (ini.is_value("crv_pitch"))
		{
			random_pitch = true;
			pitch_bendable = true;
			crv_pitch = static_cast<int>(ini.get_value_float(0));
			return true;
		}

		// lod1 names the sound of levels 1 and 2, lod2 the one of level 2.
		int level;
		if (ini.is_value("lod1"))
		{
			level = 0;
		}
		else if (ini.is_value("lod2"))
		{
			level = 1;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown [Sound] parameter %s.\n", __FILE__, __LINE__, ini.get_name_ptr());
			ini.log_link("");
			return false;
		}

		ID_String name;
		name = ini.get_value_string();
		for (; level < 2; level++)
		{
			lods[level] = name;
		}

		return true;
	}

	void SoundImpl::assign(const SoundImpl& other, bool reload)
	{
		if (!reload && strcmp(file.value, other.file.value) == 0)
		{
			const int kept = handle;
			*this = other;
			handle = kept;
			return;
		}

		const int count = get_ref_count();
		for (int i = count; i > 0; i--)
		{
			Release();
		}

		*this = other;
		for (int i = count; i > 0; i--)
		{
			AddRef();
		}
	}
}

void SoundArch_SetLodLevel(int level)
{
	if (level != lodLevel)
	{
		lodLevel = level;
		for (auto& entry : sounds)
		{
			entry.second.set_lod(lodLevel);
		}
	}
}

void SoundArch_LoadClasses(int mask)
{
	for (auto& entry : sounds)
	{
		SoundImpl& sound = entry.second;
		if (sound.classes & mask)
		{
			sound.AddRef();
		}
	}
}

void SoundArch_ReleaseClasses(int mask)
{
	for (auto& entry : sounds)
	{
		SoundImpl& sound = entry.second;
		if (sound.classes & mask)
		{
			sound.Release();
		}
	}
}

Archetype::ISound* SoundArch_Find(const ID_String& nickname)
{
	SoundImpl* sound = nullptr;
	if (!nickname.IsEmpty())
	{
		sound = Lookup(nickname);
	}

	if (sound == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown Sound archetype '%s'", __FILE__, __LINE__, nickname.get_string());
	}

	return sound;
}

int SoundArch_Load(const char* file, bool reload)
{
	const int count = static_cast<int>(sounds.size());
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return 0;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("Sound"))
		{
			continue;
		}

		SoundImpl sound;
		sound.min_distance = sound.max_distance = -1.0f;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				sound.nickname = ini.get_value_string();
			}
			else
			{
				sound.read(ini);
			}
		}

		if (sound.nickname.IsEmpty())
		{
			ini.log_link("Sound has no nickname!");
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Sound has no nickname.  Skipping. Filename(%s) IniFile(%s).", __FILE__, __LINE__, sound.file.value, file);
			continue;
		}

		// -96 - 0 dB.
		const float attenuation = static_cast<float>(sound.attenuation);
		const float clamped = attenuation > 0.0f ? 0.0f : (attenuation < MIN_ATTENUATION ? MIN_ATTENUATION : attenuation);
		if (clamped != attenuation)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: sound \"%s\" has attenuation out of valid range (0, -96)\n", __FILE__, __LINE__, sound.file.value);
		}

		sound.attenuation = static_cast<int>(clamped);

		// No range: -1 for both.
		if (sound.min_distance < 0.0f)
		{
			sound.min_distance = sound.max_distance = -1.0f;
		}
		else if (sound.min_distance >= sound.max_distance)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Sound archetype '%s' has invalid range.\n", __FILE__, __LINE__, sound.nickname.get_string());
		}

		Add(sound.nickname, sound, reload);
	}

	return static_cast<int>(sounds.size()) - count;
}

void SoundArch_Shutdown()
{
	for (auto& entry : sounds)
	{
		while (entry.second.Release())
		{
		}
	}

	sounds.clear();
}

int SoundArch_CreateArchetype(Archetype::ISound* sound, IFileSystem* parent)
{
	int handle = -1;
	if (!DALib::Sound || !DALib::Data)
	{
		return handle;
	}

	// A voice's line is in the voice's UTF file, a sound a file of the data.
	const char* file = sound->get_file();
	COMPTR<IFileSystem> fs;
	DAFILEDESC desc(file, "FileSystem");
	if (parent == nullptr)
	{
		desc.lpImplementation = "DOS";
		parent = DALib::Data;
	}
	else
	{
		desc.lpImplementation = "UTF";
	}

	if (parent->CreateInstance(&desc, fs) == GR_OK)
	{
		const bool flat = PerfOptions::GetEnumOption(PerfOptions::USE_3D_SOUNDS) < 1.0f;
		U32 options;
		if (sound->is_2d_sound() || flat)
		{
			options = SM_MUTE_3D_AT_MAX_DISTANCE | SM_ARCHETYPE_PAN;
		}
		else
		{
			options = SM_ARCHETYPE_DEFAULT;
		}

		const bool bend = GetConfigOption(CONFIG_AUDIO) && GetConfigOption(CONFIG_PITCH_BEND_SOUNDS);
		if (sound->is_pitch_bendable() && bend)
		{
			options |= SM_ENABLE_FREQUENCY_CONTROL;
		}

		handle = DALib::Sound->create_archetype(fs, options);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Sound filename \"%s\" not found.\n", __FILE__, __LINE__, file);
	}

	if (handle == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to create archetype for sound filename \"%s\"\n", __FILE__, __LINE__, file);
	}

	return handle;
}
