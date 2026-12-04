#include <Core/Immortal.h>
#include <list>

#include <Common/Common.h>
#include <DACOM/DACOM.h>

#include "cmn/Letterbox.h"
#include "cmn/Sound.h"
#include "cmn/Voice.h"
#include "nn/NN_Messaging.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * nn/NN_Messaging.cpp
 *
 * The neural net's voice ("NNVoice"): a queue of up to four lines. The first
 * line plays (unless a letterbox is on); when it is done the next one plays.
 * A line already queued is not queued again. In space the line is preloaded
 * for the system first.
 */

namespace
{
	const int MESSAGE_QUEUE_LIMIT = 4;

	unsigned int voiceID;
	VoiceProfile* voice = nullptr;

	// A queued line and the sound that says it.
	struct Message
	{
		Message(unsigned int line, bool streamed) : line(line), streamed(streamed), instance(nullptr)
		{
		}

		Message(const Message&) = delete;
		Message& operator=(const Message&) = delete;

		~Message()
		{
			stop();
		}

		// The sound stopped and let go.
		void stop()
		{
			if (instance != nullptr)
			{
				instance->stop();
				instance->Release();
				instance = nullptr;
			}
		}

		// The line said (nothing while a letterbox is on or without the
		// voice).
		void play()
		{
			if (Letterbox_IsOn() || ::voice == nullptr)
				return;

			if (Space_GetPlayer() != nullptr && !StarSys_IsVoiceLinePreloaded(voiceID, line))
				StarSys_PreloadVoiceLine(voiceID, line);
			Archetype::ISound* sound = ::voice->find_line(line);
			if (sound != nullptr)
			{
				SoundParams params;
				params.streamed = streamed;
				Sound_PlayOnce(sound, &params, &instance);
				if (instance != nullptr)
					instance->type = SOUND_DUCKED_VOICE;
			}
		}

		// The line is still being said.
		bool playing() const
		{
			return instance != nullptr && !instance->is_finished();
		}

		unsigned int line;
		bool streamed;
		Sound::Source* instance;
	};

	// The queue, made on first use.
	std::list<Message>& Messages()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<std::list<Message>> messagesStorage;
		static std::list<Message>& messages = messagesStorage;
		return messages;
	}

	void Say(unsigned int line, bool streamed)
	{
		std::list<Message>& messages = Messages();
		size_t count = messages.size();
		if (count >= MESSAGE_QUEUE_LIMIT)
		{
			GENERAL_WARNING("NN Message inbox overflow!");
			return;
		}

		for (const Message& message : messages)
		{
			if (message.line == line)
				return;
		}
		messages.emplace_back(line, streamed);
		if (count == 0)
			messages.front().play();
	}
}

void Messaging_Init()
{
	voiceID = CreateID("NNVoice");
	voice = Voice_Find(voiceID);
}

void Messaging_Update(float delta)
{
	std::list<Message>& messages = Messages();
	if (messages.empty() || messages.front().playing())
		return;

	messages.pop_front();
	if (!messages.empty())
		messages.front().play();
}

void Messaging_Say(unsigned int line, bool streamed)
{
	Say(line, streamed);
}

void Messaging_SayByName(const char* line)
{
	Say(CreateID(line), false);
}
