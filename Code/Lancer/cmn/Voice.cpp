#include <io.h>
#include <stdio.h>
#include <stdlib.h>

#include <list>
#include <map>
#include <string>

#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <Sound/ISoundManager.h>

#include "cmn/SoundArch.h"
#include "cmn/Voice.h"

/*
 * cmn/Voice.cpp
 *
 * The voices: the [Voice] sections of the voice ini files and the lines
 * ([Sound] / [VoiceSound] sections) that follow each one. A line is a sound
 * archetype loaded through the sound manager while it is referenced; its
 * file is a node of the voice's UTF file (DATA\AUDIO\<nickname>.utf) when
 * there is one, else the line's file value.
 */

namespace
{
	// The [Sound] type of the lines (voice).
	const int VOICE_SOUND_TYPE = 2;

	// The voices by the id of their nickname.
	std::map<unsigned int, VoiceProfile> voices;

	// A voice added (null: one of that nickname exists), its UTF file looked
	// for.
	VoiceProfile* AddVoice(const VoiceProfile& profile)
	{
		auto result = voices.emplace(profile.nickname.id, profile);
		if (!result.second)
		{
			return nullptr;
		}

		VoiceProfile* voice = &result.first->second;
		voice->find_utf();
		return voice;
	}
}

VoiceMsg::VoiceMsg() : handle(-1), voice(nullptr), priority(0), attenuation(0), refs(0)
{
}

int VoiceMsg::get_handle()
{
	return handle;
}

const char* VoiceMsg::get_file() const
{
	return voice->get_file(nickname.id);
}

int VoiceMsg::get_type() const
{
	return VOICE_SOUND_TYPE;
}

bool VoiceMsg::AddRef()
{
	if (handle == -1)
	{
		IFileSystem* fs = voice->open();
		handle = SoundArch_CreateArchetype(this, fs);
		if (fs)
		{
			fs->Release();
		}
	}

	refs++;
	return handle != -1;
}

int VoiceMsg::Release()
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

int VoiceMsg::get_ref_count()
{
	return refs;
}

int VoiceMsg::get_attenuation()
{
	return attenuation;
}

// The lines have no range.
float VoiceMsg::get_min_distance()
{
	return -1.0f;
}

float VoiceMsg::get_max_distance()
{
	return -1.0f;
}

bool VoiceMsg::is_streamed()
{
	return false;
}

bool VoiceMsg::is_2d_sound()
{
	return true;
}

float VoiceMsg::get_pitch()
{
	return 0.0f;
}

Archetype::ISound* VoiceMsg::get_lod_sound()
{
	return this;
}

int VoiceMsg::get_priority()
{
	return priority;
}

void VoiceProfile::find_utf()
{
	char dir[MAX_PATH];
	char path[MAX_PATH];
	GetFileSysPath(dir, "audio", DALib::Data);
	_makepath(path, nullptr, dir, name.value, "utf");
	if (_access(path, 0) != -1)
	{
		utf = path;
	}
}

unsigned int VoiceProfile::get_id()
{
	return nickname.id;
}

const char* VoiceProfile::get_name()
{
	return nickname.get_string();
}

void VoiceProfile::set_file(unsigned int msg, const char* file)
{
	if (utf.empty())
	{
		files[msg] = file;
	}
}

const char* VoiceProfile::get_file(unsigned int msg)
{
	// The node's name is kept until the next call.
	static char node[16] = {};

	if (utf.empty())
	{
		auto it = files.find(msg);
		if (it != files.end())
		{
			return it->second.c_str();
		}
	}
	else if (Archetype::ISound* line = find_line(msg))
	{
		sprintf(node, "0x%X", line->nickname.id);
		return node;
	}

	return "";
}

const char* VoiceProfile::unknown1C(unsigned int msg)
{
	return "";
}

IFileSystem* VoiceProfile::open()
{
	if (!utf.empty())
	{
		DAFILEDESC desc(utf.c_str());
		desc.lpImplementation = "UTF";
		IFileSystem* fs;
		if (DALib::Data->CreateInstance(&desc, reinterpret_cast<void**>(&fs)) == GR_OK)
		{
			return fs;
		}
	}

	return nullptr;
}

Archetype::ISound* VoiceProfile::find_line(unsigned int msg)
{
	auto it = msgs.find(msg);
	if (it != msgs.end())
	{
		return &it->second;
	}

	return nullptr;
}

const std::list<std::string>* VoiceProfile::get_scripts()
{
	return &scripts;
}

VoiceProfile* Voice_Find(unsigned int id)
{
	auto it = voices.find(id);
	if (it != voices.end())
	{
		return &it->second;
	}

	return nullptr;
}

int Voice_Load(const char* file)
{
	const int count = static_cast<int>(voices.size());
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return 0;
	}

	// The voice the lines that follow belong to. (As shipped a voice whose
	// nickname is taken leaves none, and its lines are reported as outside
	// a [Voice] block.)
	VoiceProfile* voice = nullptr;
	while (ini.read_header())
	{
		if (ini.is_header("Voice"))
		{
			VoiceProfile profile;
			TString<128> extend;
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					const char* value = ini.get_value_string();
					profile.nickname.id = CreateID(value);
					profile.name = CacheString(value);
				}
				else if (ini.is_value("extend"))
				{
					extend = ini.get_value_string();
				}
				else if (ini.is_value("script"))
				{
					profile.scripts.push_back(ini.get_value_string());
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice (%s) has invalid parameter %s", __FILE__, __LINE__, profile.get_name(), ini.get_name_ptr());
					ini.log_link("");
				}
			}

			voice = extend.len == 0 ? AddVoice(profile) : Voice_Find(CreateID(extend));
		}
		else if (ini.is_header("Sound") || ini.is_header("VoiceSound"))
		{
			if (!voice)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "Voice [Sound] listed outside [Voice] block\n");
				ini.log_link("");
				continue;
			}

			// As shipped a file value before the msg value is filed under
			// the id 0.
			VoiceMsg msg(voice);
			while (ini.read_value())
			{
				if (ini.is_value("file"))
				{
					msg.voice->set_file(msg.nickname.id, ini.get_value_string());
				}
				else if (ini.is_value("priority"))
				{
					msg.priority = static_cast<char>(ini.get_value_int(0));
				}
				else if (ini.is_value("attenuation"))
				{
					msg.attenuation = static_cast<char>(ini.get_value_int(0));
				}
				else if (ini.is_value("duration"))
				{
				}
				else if (ini.is_value("msg"))
				{
					msg.nickname.id = CreateID(ini.get_value_string(0));
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice (%s) has invalid [Sound] parameter %s", __FILE__, __LINE__, voice->get_name(), ini.get_name_ptr());
					ini.log_link("");
				}
			}

			if (msg.nickname.IsEmpty())
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Voice (%s) missing [Sound] msg parameter", __FILE__, __LINE__, voice->get_name());
				ini.log_link("");
			}
			else
			{
				voice->add(msg.nickname.id, msg);
			}
		}
	}

	return static_cast<int>(voices.size()) - count;
}

void Voice_Shutdown()
{
	voices.clear();
}
