#pragma once

#ifndef LANCER_SPACE_RADIO_H
#define LANCER_SPACE_RADIO_H

#include <Common/Costume.h>
#include <DACOM/FDump.h>

/*
 * space/radio.h
 *
 * The comm messages: who sends one to whom, the speaker's costume and voice,
 * the name, up to 16 lines, the type and the radio silence after it. The
 * client's IClient queues them (IClientImpl's SENDCOMM); the comm window
 * (space/HUD_Comm.cpp) takes them out of the two inboxes and plays them. An
 * inbox holds 16 messages.
 *
 * from_player, to_player, pop and peek are space/HUD_Comm.cpp's.
 */

struct RadioMessage
{
	// (The costume's own constructor, a line; the type and the silence 0.
	// The other fields are left to the sender.)
	RadioMessage() : lineCount(1), type(0), radioSilence(0.0f)
	{
	}

	// The player's ship sends / receives the message.
	bool from_player() const;
	bool to_player() const;

	unsigned int sender;
	unsigned int receiver;
	Costume costume;
	unsigned int voice;
	unsigned int name;
	unsigned int lines[16];
	int lineCount;
	unsigned int type;
	float volume;					// the voice's volume, dB (CommVoice::play; SENDCOMM leaves it)
	float radioSilence;
	unsigned int result;			// what the server is told when it is done unheard (CommResult; SENDCOMM leaves it)
};

struct RadioInbox
{
	RadioInbox() : count(0)
	{
	}

	// A message in; a warning when the inbox is full (the message is lost).
	void push(const RadioMessage& message)
	{
		if (count < 16)
			messages[count++] = message;
		else
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"inbox overflow - too many comm messages");
	}

	// The first message taken out / looked at (false: none).
	bool pop(RadioMessage& message);
	bool peek(RadioMessage& message) const;

	unsigned int count;
	RadioMessage messages[16];
};

// space/HUD_Comm.cpp: the messages from or to the player's ship, and the
// others'.
extern RadioInbox radioInboxPlayer;
extern RadioInbox radioInboxOther;

#endif // LANCER_SPACE_RADIO_H
