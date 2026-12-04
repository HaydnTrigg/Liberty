#pragma once

#ifndef LANCER_CMN_VOICE_H
#define LANCER_CMN_VOICE_H

#include <list>
#include <map>
#include <string>

#include <Common/CacheString.h>
#include <Common/ID_String.h>

#include "cmn/SoundArch.h"

/*
 * cmn/Voice.h
 *
 * The voices: the [Voice] sections of the voice ini files are the voice
 * profiles (nickname, extend - more lines for a profile defined before -, the
 * scripts); each [Sound] / [VoiceSound] section after one is a line of that
 * voice (msg, file, priority, attenuation). The lines are sound archetypes
 * (Archetype::ISound), played through the sound manager like any sound; their
 * file comes from the voice's own UTF file (DATA\AUDIO\<nickname>.utf, the
 * line's node named after its id, "0x%X") when there is one, else from the
 * [Sound] file value. The comm, the neural net's messages and the scripts
 * find a voice by its id and a line by the line's id. The class names
 * (VoiceProfile : Archetype::IVoice, VoiceMsg : Archetype::IVoiceMsg) are the
 * original ones.
 */

namespace Archetype
{
	// A line of a voice.
	struct IVoiceMsg : public ISound
	{
	};

	// A voice: its lines and where their files are.
	struct IVoice
	{
		// A line's file (ignored when the voice has a UTF file).
		virtual void set_file(unsigned int msg, const char* file) = 0;

		// The file of a line: its node in the voice's UTF file, else the file
		// value ("": none).
		virtual const char* get_file(unsigned int msg) = 0;

		// The voice's UTF file opened (null: none).
		virtual IFileSystem* open() = 0;

		virtual unsigned int get_id() = 0;
		virtual const char* get_name() = 0;

		// A line (null: none).
		virtual ISound* find_line(unsigned int msg) = 0;

		// The scripts of the [Voice] section.
		virtual const std::list<std::string>* get_scripts() = 0;

		// "" for every line.
		virtual const char* unknown1C(unsigned int msg) = 0;
	};
}

// A line of a voice.
struct VoiceMsg : public Archetype::IVoiceMsg
{
	VoiceMsg();

	VoiceMsg(Archetype::IVoice* voice) : handle(-1), voice(voice), priority(0), attenuation(0), refs(0)
	{
	}

	int get_handle() override;

	// The voice's file of the line.
	const char* get_file() const override;

	// 2 (voice).
	int get_type() const override;

	// Loads the line from the voice's UTF file, else from the data.
	bool AddRef() override;

	int Release() override;
	int get_ref_count() override;
	int get_attenuation() override;
	float get_min_distance() override;
	float get_max_distance() override;
	bool is_streamed() override;
	bool is_2d_sound() override;
	float get_pitch() override;

	// The line itself.
	Archetype::ISound* get_lod_sound() override;

	int get_priority() override;

	int handle;						// the sound manager's archetype (-1)
	Archetype::IVoice* voice;
	char priority;					// priority
	char attenuation;				// attenuation
	short refs;
};

// A [Voice] section.
struct VoiceProfile : public Archetype::IVoice
{
	void set_file(unsigned int msg, const char* file) override;
	const char* get_file(unsigned int msg) override;
	IFileSystem* open() override;
	unsigned int get_id() override;
	const char* get_name() override;
	Archetype::ISound* find_line(unsigned int msg) override;
	const std::list<std::string>* get_scripts() override;
	const char* unknown1C(unsigned int msg) override;

	// Looks for the voice's UTF file.
	void find_utf();

	// Adds a line unless the voice has one of that id.
	void add(unsigned int id, const VoiceMsg& msg)
	{
		if (msgs.find(id) == msgs.end())
		{
			msgs[id] = msg;
		}
	}

	ID_String nickname;						// nickname
	CacheString name;						// its text
	std::map<unsigned int, VoiceMsg> msgs;	// the lines by id
	std::list<std::string> scripts;			// script
	std::string utf;						// the voice's UTF file
	std::map<unsigned int, std::string> files;	// the lines' files by id (without a UTF file)
};

// The voice of an id (null: none).
VoiceProfile* Voice_Find(unsigned int id);

// The [Voice] / [Sound] sections of an ini file; the number of voices added.
int Voice_Load(const char* file);

void Voice_Shutdown();

#endif // LANCER_CMN_VOICE_H
