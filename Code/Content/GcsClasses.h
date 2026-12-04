#pragma once

#ifndef GCSCLASSES_H
#define GCSCLASSES_H

#include <list>
#include <map>
#include <utility>
#include <vector>

#include <Common/TString.h>

#include "ContentBase.h"

/*
 * GcsClasses.h
 *
 * The comm lines of the NPCs ("GCS", GCS.cpp): what ships, stations and
 * players say to each other in space. A line (GcsLine) is a series of voice
 * lines from a sender to a receiver; a sequence (GcsSequence) sends its lines
 * one after the other, each when the comm before it is done. The comm
 * manager (GcsManager::instance) turns the events the content objects report
 * (GcsEvent: a dock request, a launch, a scan ...) into sequences, keeps them
 * until they are done and, in multiplayer, records every line sent. The
 * handlers (GcsHandler) turn SpaceSupport's controller messages into such
 * events. The encounters (EncounterStateMachine.cpp, Vignette.cpp) derive
 * their comm lines and conditions from GcsPlayerLine and GcsCopyableSequence.
 */

// What the manager records of a line sent in multiplayer.
struct GcsCommRecord
{
	GcsCommRecord(unsigned int system, unsigned int sender, unsigned int receiver, unsigned int line, float time)
		: system(system), sender(sender), receiver(receiver), line(line), elapsed(0.0f), time(time)
	{
	}

	unsigned int system;					// SystemInfo::get_id
	unsigned int sender;
	unsigned int receiver;
	unsigned int line;						// the last voice line
	float elapsed;							// the time since the line was sent
	float time;								// the line's length + 1.25 s
};

// ---- Lines --------------------------------------------------------------

// A comm line: voice lines a sender says to a receiver.
class GcsLine
{
public:
	GcsLine(SystemInfo* sys, unsigned int from, unsigned int to)
		: sender(from), receiver(to), voice(0), costume(0), system(sys), text(0), sender_name(0)
	{
	}

	virtual ~GcsLine()
	{
	}

	virtual bool can_send();
	virtual void send();
	// Whether the comm that ended was this line (the message's arg1 is the
	// sender, arg2 the receiver, arg3 the last voice line).
	virtual bool is_done(const CommCompleteMessage& done);
	// The length in seconds.
	virtual float get_length();

	// Adds the voice line of a name.
	void add_line(TString<64> name);

	unsigned int sender;
	unsigned int receiver;
	unsigned int voice;
	int costume;							// pub::GF costume id
	std::vector<unsigned int> lines;		// voice line ids
	SystemInfo* system;						// null: the line is not sent
	unsigned int text;						// the infocard shown with it
	unsigned int sender_name;				// the ids of the sender's name shown with the line (0: the sender's own)
};

// A line that can be copied.
class GcsCopyableLine : public GcsLine
{
public:
	GcsCopyableLine(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
	{
	}

	virtual GcsCopyableLine* clone() = 0;
};

// A line to players: sent to the ship of each client of the list.
class GcsPlayerLine : public GcsCopyableLine
{
public:
	GcsPlayerLine(SystemInfo* sys);

	virtual bool can_send();
	virtual void send();
	virtual bool is_done(const CommCompleteMessage& done);
	virtual GcsCopyableLine* clone();

	std::vector<unsigned int> clients;
};

// A random variant "<line>_<nn><suffix>" of a voice's line; empty if the
// voice does not have the line. (ContentInternal.h has the form that returns
// a result code.)
TString<64> GetLineVariant(const char* line, const char* suffix, unsigned int voice);

// ---- Sequences ----------------------------------------------------------

// A sequence of lines: it sends its first line (start); when a comm is done
// it drops the line that it was and sends the next one. The destructor
// deletes the lines it still has.
class GcsSequence
{
public:
	GcsSequence() : done(false)
	{
	}

	virtual ~GcsSequence();
	virtual void start();
	virtual bool is_valid() = 0;
	virtual bool comm_done(const CommCompleteMessage& comm);

	virtual bool is_done()
	{
		return done;
	}

	std::vector<GcsLine*> lines;
	bool done;								// the last line was sent, or the next one cannot be
};

// A sequence that hands out copies of itself (the encounters' conditions):
// GcsManager::add_sequence starts a copy.
class GcsCopyableSequence : public GcsSequence
{
public:
	virtual GcsCopyableSequence* clone() const = 0;
	// Makes the lines of a fresh copy copies of the original's.
	virtual void clone_lines();
};

// ---- Events -------------------------------------------------------------

// An event for the comm manager; get_type is its kind, by which the manager
// builds the sequence.
class GcsEvent
{
public:
	GcsEvent(SystemInfo* system) : system(system)
	{
	}

	virtual int get_type() const = 0;

	SystemInfo* system;
};

// An event between two ships.
class GcsCommEvent : public GcsEvent
{
public:
	GcsCommEvent(SystemInfo* system) : GcsEvent(system)
	{
	}

	GcsCommEvent(SystemInfo* system, unsigned int sender, unsigned int receiver)
		: GcsEvent(system), sender(sender), receiver(receiver)
	{
	}

	unsigned int sender;
	unsigned int receiver;
};

// Kind 2: a ship (receiver) asks a station, a jump gate or a trade lane ring
// (sender) to dock, and the answer.
class GcsDockEvent : public GcsCommEvent
{
public:
	GcsDockEvent(SystemInfo* system) : GcsCommEvent(system, 0, 0), number(-1), dock_type(0), response(5), cleared(false)
	{
	}

	GcsDockEvent(SystemInfo* system, unsigned int target, unsigned int ship, int response)
		: GcsCommEvent(system, target, ship), number(-1), dock_type(0), response(response), cleared(false)
	{
	}

	virtual int get_type() const
	{
		return 2;
	}

	int number;								// the docking ring / berth (-1: none)
	int dock_type;
	int response;							// 0 hostile, 2 denied, 3 stand by, 4 granted, 5 not answered
	bool cleared;							// a jump gate: it is open; a station: docking is cleared
};

// Kind 3: a ship (receiver) launched from a dock object (sender).
class GcsLaunchEvent : public GcsCommEvent
{
public:
	GcsLaunchEvent(SystemInfo* system) : GcsCommEvent(system)
	{
	}

	virtual int get_type() const
	{
		return 3;
	}

	int number;								// the docking point
	int dock_type;
};

// Kinds 17 - 24: a scan - 17 announce, 18 nothing found, 19 the cargo found
// ('good'), 20 jettison, 21 the response 'response', 22 done, 24 the loot
// destroyed (hostile).
class GcsScanEvent : public GcsEvent
{
public:
	GcsScanEvent(SystemInfo* system, int kind, unsigned int receiver)
		: GcsEvent(system), kind(kind), receiver(receiver), loot(0), good(0), response(1)
	{
	}

	GcsScanEvent(SystemInfo* system, int kind, unsigned int scanner, const unsigned int& target, const unsigned int& other,
		unsigned int good, int response)
		: GcsEvent(system), kind(kind), receiver(scanner), target(target), loot(other), good(good), response(response)
	{
	}

	virtual int get_type() const
	{
		return kind;
	}

	int kind;
	unsigned int receiver;					// the scanner
	unsigned int target;
	unsigned int loot;						// kind 24: the loot that was destroyed
	unsigned int good;
	int response;
};

// ---- The comm manager ---------------------------------------------------

// Starts the sequences of the events it is told about, hands them the ends
// of the comms and deletes them when they are done. The one object is
// GcsManager::instance.
class GcsManager : public Singleton<GcsManager>
{
public:
	GcsManager();
	~GcsManager();

	// Records a line sent (multiplayer only).
	virtual void add_record(const unsigned int& system, const unsigned int& sender, const unsigned int& receiver,
		const unsigned int& line, const float& time);

	// Starts a copy of a sequence (while the manager is enabled); false if
	// the copy cannot be sent.
	bool add_sequence(GcsCopyableSequence* sequence);

	void comm_done(const CommCompleteMessage& done);
	void update(float delta);
	// Starts the sequence of an event; the time it takes.
	float handle(GcsEvent* event);

	bool enabled;
	std::list<GcsSequence*> sequences;
	std::vector<GcsCommRecord> records;

	static GcsManager instance;
};

// ---- Handlers -----------------------------------------------------------

// A handler of controller messages; the kinds are 0 GcsPhantomHandler, 1 the
// line handler, 2 the chatter handler.
class GcsHandler
{
public:
	virtual ~GcsHandler()
	{
	}

	virtual void handle(int message, void* data) = 0;
	virtual int get_type() = 0;
};

// Kind 0: a phantom (pub::Phantom, 2500 m) around every station with a voice,
// by system; a ship that enters one is hailed - unless the same ship and
// phantom had a hail in the last 30 s or one is to come (add: the
// encounters' formations).
class GcsPhantomHandler : public GcsHandler
{
public:
	~GcsPhantomHandler();

	virtual void handle(int message, void* data);

	virtual int get_type()
	{
		return 0;
	}

	// A hail of the ship in the phantom (0: any) is to come in 'seconds'.
	void add(const unsigned int& ship, const uintptr_t& phantom, int seconds);

	// Whether a hail of the ship in the phantom (or in any) was sent in the
	// last 30 s or is to come.
	bool is_pending(const unsigned int& ship, const uintptr_t& phantom)
	{
		for (std::list<std::pair<uintptr_t, unsigned int>>::iterator it = pending.begin(); it != pending.end(); ++it)
		{
			if ((it->first == phantom || it->first == 0) && it->second == ship)
			{
				return true;
			}
		}
		return false;
	}

	void create_phantoms(const unsigned int& system);
	// System 0: all.
	void remove_phantoms(const unsigned int& system);

	// The phantoms (the handle of pub::Phantom::Create) of each system, with
	// the station each surrounds.
	std::map<unsigned int, std::map<uintptr_t, unsigned int>> phantoms;
	// The phantom (0: any) and the ship of each hail sent in the last 30 s or
	// to come.
	std::list<std::pair<uintptr_t, unsigned int>> pending;
};

// The handler of a kind (0 - 2), made the first time it is asked for; null
// for any other kind.
GcsHandler* GetGcsHandler(const int& kind);

// The handlers SpaceSupport hands its controller messages to. The
// destructor deletes them.
class GcsHandlerList
{
public:
	~GcsHandlerList();

	virtual void receive(int message, void* data);

	void add(const int& kind);

	std::vector<GcsHandler*> handlers;
};

// ---- Settings -----------------------------------------------------------

// What SpaceSupport sets up: the intervals and chances per line kind (the
// default interval 15 s), the kinds mission ships may send and receive. The
// switch is the missions' "gcs_clamp" as well.
void SetGcsDisabled(bool disabled);
bool IsGcsDisabled();
void SetGcsDefaultInterval(double interval);
void SetGcsInterval(int kind, float interval);
void SetGcsChance(int kind, float chance);
void AddGcsSenderKind(int kind);
void AddGcsReceiverKind(int kind);

#endif // GCSCLASSES_H
