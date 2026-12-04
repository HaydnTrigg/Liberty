#include "GCS/GcsInternal.h"

/*
 * Manager.cpp
 *
 * The comm manager: it builds the sequence of an event and starts it, hands
 * the ends of the comms to the sequences and deletes the finished ones. In
 * multiplayer the client reports no end of a comm: the manager records each
 * line sent and reports its end itself when its time is up.
 */

namespace
{
	// Starts a sequence that is valid and has a line and keeps it; deletes
	// the others (one without a line would never get a comm_done).
	bool StartSequence(std::list<GcsSequence*>& sequences, GcsSequence* sequence)
	{
		if (!sequence->is_valid() || sequence->lines.empty())
		{
			delete sequence;
			return false;
		}

		sequence->start();
		sequences.push_back(sequence);
		return true;
	}
}

GcsManager::GcsManager() : enabled(true)
{
}

GcsManager::~GcsManager()
{
	for (GcsSequence* sequence : sequences)
	{
		delete sequence;
	}
}

void GcsManager::add_record(const unsigned int& system, const unsigned int& sender, const unsigned int& receiver,
	const unsigned int& line, const float& time)
{
	records.push_back(GcsCommRecord(system, sender, receiver, line, time));
}

bool GcsManager::add_sequence(GcsCopyableSequence* sequence)
{
	if (!enabled)
	{
		return false;
	}
	return StartSequence(sequences, sequence->clone());
}

// The sequence the comm belongs to sends its next line; a finished sequence
// is deleted.
void GcsManager::comm_done(const CommCompleteMessage& done)
{
	if (!enabled)
	{
		return;
	}

	for (std::list<GcsSequence*>::iterator it = sequences.begin(); it != sequences.end(); ++it)
	{
		if ((*it)->comm_done(done))
		{
			if ((*it)->is_done())
			{
				delete *it;
				sequences.erase(it);
			}
			return;
		}
	}
}

// Multiplayer: the end of each recorded line whose time is up goes to
// SpaceSupport as a comm complete message.
void GcsManager::update(float delta)
{
	if (pub::SinglePlayer())
	{
		return;
	}

	std::vector<CommCompleteMessage> ended;
	std::vector<GcsCommRecord>::iterator it = records.begin();
	while (it != records.end())
	{
		it->elapsed += delta;
		if (it->elapsed >= it->time)
		{
			CommCompleteMessage done = {};
			done.arg2 = it->receiver;
			done.arg1 = it->sender;
			done.arg3 = it->line;
			done.system = it->system;
			ended.push_back(done);
			it = records.erase(it);
		}
		else
		{
			++it;
		}
	}

	for (const CommCompleteMessage& done : ended)
	{
		pub::Controller::_SendMessage(g_space_support_id, CONTROLLER_MSG_COMM_COMPLETE, &done);
	}
}

// Kinds 1 - 3 are limited by the history of their lines. The result: 1 when
// a sequence was started (kind 7: the length of its first line, which the
// caller waits for), 0 when nothing is said.
float GcsManager::handle(GcsEvent* event)
{
	if (!enabled)
	{
		return 0.0f;
	}

	const int kind = event->get_type();
	switch (kind)
	{
	case 1:
	case 2:
	case 3:
		{
			const GcsCommEvent* comm = static_cast<const GcsCommEvent*>(event);
			if (!CanSendGcsLine(kind, comm->system, comm->sender, comm->receiver))
			{
				return 0.0f;
			}
			AddGcsHistory(kind, comm->system, comm->sender, kind == 2 ? comm->receiver : 0);

			GcsSequence* sequence;
			if (kind == 1)
			{
				sequence = new GcsDockHailSequence(comm);
			}
			else if (kind == 2)
			{
				sequence = new GcsDockSequence(static_cast<const GcsDockEvent*>(event));
			}
			else
			{
				sequence = new GcsLaunchSequence(static_cast<const GcsLaunchEvent*>(event));
			}
			return StartSequence(sequences, sequence) ? 1.0f : 0.0f;
		}

	case 5:
		return StartSequence(sequences, new GcsPlayerHailSequence(static_cast<const GcsPlayerHailEvent*>(event))) ? 1.0f : 0.0f;

	case 6:
	case 8:
	case 9:
	case 10:
	case 11:
	case 12:
	case 13:
	case 14:
	case 15:
	case 16:
		return StartSequence(sequences, new GcsCombatSequence(static_cast<const GcsCombatEvent*>(event))) ? 1.0f : 0.0f;

	case 7:
		if (StartSequence(sequences, new GcsCombatSequence(static_cast<const GcsCombatEvent*>(event))))
		{
			return sequences.back()->lines[0]->get_length();
		}
		return 0.0f;

	case 17:
	case 18:
	case 19:
	case 20:
	case 21:
	case 22:
	case 23:
	case 24:
		return StartSequence(sequences, new GcsScanSequence(static_cast<const GcsScanEvent*>(event))) ? 1.0f : 0.0f;

	case 25:
		return StartSequence(sequences, new GcsTalkSequence(static_cast<const GcsChatterEvent*>(event))) ? 1.0f : 0.0f;
	}
	return 0.0f;
}
