#include <string.h>

#include <Common/FmtStr.h>

#include "MissionScript/MissionScript.h"

/*
 * ActionsComm.cpp
 *
 * The actions of the story missions that speak to the player: the comm
 * lines of the mission's objects (Act_SendComm) and from nowhere
 * (Act_EtherComm), the dialogs (Act_StartDialog), the Neural Net messages
 * (Act_PlayNN), the pop-up dialogs, the music and the sound effects.
 */

namespace
{
	// The delay of a comm line without one, and when it goes to (or comes
	// from) the player's ship.
	const float COMM_DELAY = 0.5f;
	const float COMM_DELAY_PLAYER = 1.0f;

	// The values of an INI line from 'index' on: head ("NO_HEAD": none),
	// body and the accessories (up to the eight a costume has).
	void ReadCommCostume(INI_Reader& ini, unsigned int index, Costume& costume)
	{
		if (_stricmp(ini.get_value_string(index), "NO_HEAD"))
		{
			costume.head = pub::GF::GetBodyPart(ini.get_value_string(index), 1);
		}
		else
		{
			costume.head = 0;
		}
		costume.body = pub::GF::GetBodyPart(ini.get_value_string(index + 1), 0);

		for (unsigned int i = index + 2; !ini.is_value_empty(i) && costume.accessories < 8; i++)
		{
			costume.accessory[costume.accessories++] = pub::GF::GetAccessory(ini.get_value_string(i));
		}
	}
}

// ---- Act_SendComm ---------------------------------------------------------

Act_SendComm::Act_SendComm(MissionBase* mission) : TriggerAction(mission), sender(""), receiver(""), line(0), voice(0),
	name(0), delay(-1)
{
}

// The costume of a line to the player joins the mission's costumes (the
// sender's [NPC] costume when the line has none).
void Act_SendComm::read(INI_Reader& ini)
{
	sender = ini.get_value_string(0);
	receiver = ini.get_value_string(1);
	line = pub::GetNicknameId(ini.get_value_string(2));

	if (!ini.is_value_empty(3))
	{
		delay = ini.get_value_int(3);
		if (delay < -1 || delay == 0 || delay > 10)
		{
			delay = -1;
		}
	}

	if (!ini.is_value_empty(4))
	{
		pub::GetVoiceID(voice, ini.get_value_string(4));
		if (!ini.is_value_empty(5))
		{
			name = ini.get_value_int(5);
		}

		if (!ini.is_value_empty(6))
		{
			ReadCommCostume(ini, 6, costume);
			if (!_stricmp(receiver, PLAYER_NICKNAME))
			{
				mission->player_costumes.insert(costume);
			}
		}
	}

	if (ini.is_value_empty(6) && !_stricmp(receiver, PLAYER_NICKNAME))
	{
		Costume* found = mission->find_costume(sender);
		if (found != nullptr)
		{
			mission->player_costumes.insert(*found);
		}
	}
}

// False if the sender or the receiver is unknown ("anyone": any receiver).
bool Act_SendComm::execute()
{
	bool anyone = !_stricmp(receiver, "anyone");
	unsigned int sender_id = mission->find_object_id(sender);
	unsigned int receiver_id = mission->find_object_id(receiver);

	if (IsNullID(sender_id) || (IsNullID(receiver_id) && !anyone))
	{
		return false;
	}

	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return true;
	}

	SystemInfo* system = mission->owner_player->get_system();
	if (system == nullptr)
	{
		return true;
	}

	float time = COMM_DELAY;
	if (delay != -1)
	{
		time = static_cast<float>(delay);
	}
	else if (receiver_id == mission->owner_player->get_ship_id() && !IsNullID(receiver_id))
	{
		time = COMM_DELAY_PLAYER;
	}

	if (costume.head != 0)
	{
		system->send_comm(sender_id, receiver_id, line, voice, name, &costume, time);
	}
	else
	{
		system->send_comm(sender_id, receiver_id, line, 0, 0, nullptr, time);
	}
	return true;
}

// ---- Act_EtherComm --------------------------------------------------------

Act_EtherComm::Act_EtherComm(MissionBase* mission) : TriggerAction(mission), sender(""), voice(0), name(0),
	line(0), priority(-1)
{
}

void Act_EtherComm::read(INI_Reader& ini)
{
	pub::GetVoiceID(voice, ini.get_value_string(0));
	name = ini.get_value_int(1);
	sender = ini.get_value_string(2);
	line = pub::GetNicknameId(ini.get_value_string(3));

	priority = ini.get_value_int(4);
	if (priority < -1 || priority == 0 || priority > 10)
	{
		priority = -1;
	}

	ReadCommCostume(ini, 5, costume);
	mission->player_costumes.insert(costume);
}

// The line's delay is the priority, else the default.
bool Act_EtherComm::execute()
{
	unsigned int ship = mission->find_ship_id(sender);
	float time = COMM_DELAY;

	if (priority != -1)
	{
		time = static_cast<float>(priority);
	}
	else if (FindPlayer(mission->owner_client) != nullptr && ship == mission->owner_player->get_ship_id() && !IsNullID(ship))
	{
		time = COMM_DELAY_PLAYER;
	}

	pub::SpaceObj::SendComm(0, ship, voice, &costume, name, &line, 1, 0, time, true);
	return true;
}

// ---- Act_StartDialog ------------------------------------------------------

Act_StartDialog::Act_StartDialog(MissionBase* mission) : TriggerAction(mission), repeat(-1), waiting(false)
{
}

void Act_StartDialog::read(INI_Reader& ini)
{
	dialog.id = CreateID(ini.get_value_string(0));

	if (!ini.is_value_empty(1))
	{
		repeat = ini.get_value_int(1);
		if (repeat >= -1 && repeat != 0 && repeat <= 10)
		{
			waiting = true;
		}
		else
		{
			repeat = -1;
		}
	}
}

// Starts the dialog (false: it did not start), or sets the mission timer
// that executes this action again after 'repeat' seconds.
bool Act_StartDialog::execute()
{
	if (waiting)
	{
		MissionTimer timer;
		timer.time = static_cast<float>(repeat);
		timer.action = this;
		mission->timers.push_back(timer);
		waiting = false;
		return true;
	}

	bool started = StartDialog(dialog.id, mission->owner_client);
	if (repeat != -1)
	{
		waiting = true;
	}
	return started;
}

// ---- Act_PlayNN / Act_PopUpDialog -----------------------------------------

Act_PlayNN::Act_PlayNN(MissionBase* mission) : TriggerAction(mission), message(0)
{
}

void Act_PlayNN::read(INI_Reader& ini)
{
	message = pub::GetNicknameId(ini.get_value_string(0));
}

bool Act_PlayNN::execute()
{
	pub::Player::SendNNMessage(mission->owner_client, message);
	return true;
}

Act_PopUpDialog::Act_PopUpDialog(MissionBase* mission) : TriggerAction(mission), title(1), message(1), buttons(0)
{
}

void Act_PopUpDialog::read(INI_Reader& ini)
{
	title = ini.get_value_int(0);
	message = ini.get_value_int(1);

	if (!ini.is_value_empty(2))
	{
		const char* kind = ini.get_value_string(2);
		if (!_stricmp(kind, "YES_NO"))
		{
			buttons = 3;
		}
		else if (!_stricmp(kind, "YES_NO_LATER"))
		{
			buttons = 7;
		}
		else if (!_stricmp(kind, "CLOSE"))
		{
			buttons = 8;
		}
	}
}

bool Act_PopUpDialog::execute()
{
	FmtStr title_text;
	title_text.begin_mad_lib(title);
	title_text.end_mad_lib();

	FmtStr message_text;
	message_text.begin_mad_lib(message);
	message_text.end_mad_lib();

	pub::Player::PopUpDialog(mission->owner_client, title_text, message_text, buttons);
	return true;
}

// ---- Act_PlayMusic / Act_PlaySoundEffect ----------------------------------

Act_PlayMusic::Act_PlayMusic(MissionBase* mission) : TriggerAction(mission), cancel(false)
{
}

// Space, danger, battle and override music, cross fade, play once ("none":
// not set); nothing or "no_params": the music is cancelled.
void Act_PlayMusic::read(INI_Reader& ini)
{
	if (ini.is_value_empty(0) || !_stricmp(ini.get_value_string(0), "no_params"))
	{
		cancel = true;
		return;
	}

	unsigned int* const tracks[] = { &music.spaceMusic, &music.dangerMusic, &music.battleMusic, &music.overrideMusic };
	for (unsigned int i = 0; i < 4; i++)
	{
		if (!ini.is_value_empty(i) && _stricmp(ini.get_value_string(i), "none"))
		{
			*tracks[i] = pub::GetNicknameId(ini.get_value_string(i));
		}
	}

	if (!ini.is_value_empty(4) && _stricmp(ini.get_value_string(4), "none"))
	{
		music.crossFadeDuration = ini.get_value_float(4);
	}
	if (!ini.is_value_empty(5) && _stricmp(ini.get_value_string(5), "none"))
	{
		music.playOnce = ini.get_value_bool(5);
	}
}

bool Act_PlayMusic::execute()
{
	if (cancel)
	{
		pub::Audio::CancelMusic(mission->owner_client);
	}
	else
	{
		pub::Audio::SetMusic(mission->owner_client, music);
	}
	return true;
}

Act_PlaySoundEffect::Act_PlaySoundEffect(MissionBase* mission) : TriggerAction(mission), sound(0)
{
}

void Act_PlaySoundEffect::read(INI_Reader& ini)
{
	sound = pub::GetNicknameId(ini.get_value_string(0));
}

bool Act_PlaySoundEffect::execute()
{
	pub::Audio::PlaySoundEffect(mission->owner_client, sound);
	return true;
}
