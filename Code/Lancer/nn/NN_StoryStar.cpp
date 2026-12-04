#include <Core/Immortal.h>
#include <stdint.h>
#include <wchar.h>

#include <list>

#include <windows.h>

#include <Common/CHARACTER_ID.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/StyleNode.h>
#include <Common/Universe.h>
#include <DACOM/DACOM.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "Interface/ButtonControl.h"
#include "Interface/ButtonMover.h"
#include "Interface/Colors.h"
#include "Interface/Intro.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "ListServer.h"
#include "LoginMgr.h"
#include "Main.h"
#include "cmn/Letterbox.h"
#include "cmn/MiscUtil.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/NavBar.h"
#include "network/ServerConnect.h"
#include "nn/KnowledgeMap.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_LoadSave.h"
#include "nn/NN_NavMap.h"
#include "nn/NN_Pause.h"
#include "nn/NN_StoryStar.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/HUD_ContactList.h"

/*
 * nn/NN_StoryStar.cpp
 *
 * The story star: the neural net's log window ("NeuroNetStoryStar") with the
 * mission's objectives and the personal log, the small window that shows the
 * next objective on its own ("MissionObjectiveWindow") and the two windows
 * that move the log's star from the neural net's bar to the objective
 * window's corner and back.
 *
 * The mission messages are kept as texts (FmtStr) in two lists: the mission
 * log, newest first, and the queue of objectives the objective window shows
 * one at a time. A text's values are resolved to string resources when it is
 * stored (the systems, bases, goods ... it names), so it reads the same later.
 * Personal entries are texts that start with '*'; a new mission cuts the log
 * to them. In single player the server keeps a copy of the log (it goes into
 * the save game) and sends it back with SET_MISSION_LOG.
 *
 * When the player dies (a failed mission's or a lost ship's message) the
 * main button's story flag opens the neural net on the log, with the game's
 * buttons (reload, load, main menu; multiplayer: respawn, new player, new
 * server) in place of the close button.
 */

namespace
{
	// The texts.
	const unsigned int IDS_RESULT_FAILURE = 0x412;				// "Mission Result: \nFailure"
	const unsigned int IDS_RESULT_SUCCESS = 0x4CF;				// "MISSION RESULT: \nSuccess"
	const unsigned int IDS_AWAITING_OBJECTIVE = 0x549C;			// "Awaiting Mission Objective"
	const unsigned int IDS_LEVEL_UP = 0x3D3;					// "You have advanced to level %d!"
	const unsigned int IDS_GAME_SAVED = 0x762;					// "GAME SAVED"
	const unsigned int IDS_NO_MISSION_INFORMATION = 0x40F;		// (an infocard)
	const unsigned int IDS_HEADING_FAILURE = 0x3DB;				// "MISSION FAILURE:\n"
	const unsigned int IDS_HEADING_OBJECTIVE = 0x626;			// "OBJECTIVE:\n"
	const unsigned int IDS_HEADING_PERSONAL = 0x63C;			// "PERSONAL ENTRY:\n"
	const int IDS_TITLE_SINGLE_PLAYER = 0x610;					// "NEURAL NET LOG - EDISON TRENT"
	const int IDS_TITLE = 0x62F;								// "NEURAL NET LOG"

	// The buttons' tool tips and texts.
	const int IDS_TIP_LOAD_AUTOSAVE = 0x320;
	const int IDS_TIP_LOAD_GAME = 0x321;
	const int IDS_TIP_MAIN_MENU = 0x322;
	const int IDS_TIP_MISSION = 0x323;
	const int IDS_TIP_LOG = 0x324;
	const int IDS_TIP_RESPAWN = 0x5D0;
	const int IDS_TIP_NEW_PLAYER = 0x5D1;
	const int IDS_TIP_NEW_SERVER = 0x5D2;
	const int IDS_LOAD_AUTOSAVE = 0x652;
	const int IDS_LOAD_GAME = 0x653;
	const int IDS_MAIN_MENU = 0x655;
	const int IDS_RESPAWN = 0x751;
	const int IDS_NEW_PLAYER = 0x5CE;
	const int IDS_NEW_SERVER = 0x5CF;
	const int IDS_MISSION = 0x628;
	const int IDS_LOG = 0x629;

	// Where the log's star sits on the neural net's bar and in the objective
	// window's corner.
	const Vector STAR_ON_BAR(0.40800002f, 0.459f, -1.25f);
	const Vector STAR_IN_CORNER(0.0f, 0.29f, -1.25f);

	// The mission log (newest first), the objectives the objective window
	// shows next, and the last objective shown (or the "awaiting objective"
	// text) with whether it is kept to be shown again.
	std::list<FmtStr>& MissionLog()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<std::list<FmtStr>> logStorage;
		static std::list<FmtStr>& log = logStorage;
		return log;
	}

	std::list<FmtStr>& Objectives()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<std::list<FmtStr>> objectivesStorage;
		static std::list<FmtStr>& objectives = objectivesStorage;
		return objectives;
	}

	FmtStr& LastObjective()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<FmtStr> objectiveStorage;
		static FmtStr& objective = objectiveStorage;
		return objective;
	}

	bool lastObjectiveKept = false;
	// The objective window's objective is still the queue's front (false once
	// the queue is emptied).
	bool objectiveShownQueued = false;
	// The time since an objective window was up (or the arrival text): the
	// log's star moves out of the bar for the next one after half a second.
	float quietTime = 0.0f;
	// The rank the player reached, shown in the next objective window (0:
	// none).
	unsigned int newRank = 0;

	// A value of a FmtStr as a number, and a number stored as one.
	unsigned int ValueOf(const FmtStr::Val* val)
	{
		return static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
	}

	void SetValue(FmtStr::Val* val, unsigned int value)
	{
		val->value = reinterpret_cast<void*>(static_cast<uintptr_t>(value));
	}

	// A text's values resolved in place to the string resources of their
	// names: a system, base, good or faction (0: not found), a reputation by
	// its first name (0: none), a nav marker by its name (the marker freed,
	// the value's type 'M'), a zone (one not found stays), a nested text the
	// same way.
	void ResolveText(FmtStr& text)
	{
		for (FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
		{
			switch (val->type)
			{
			case 'S':
				{
					const Universe::ISystem* system = Universe::get_system(ValueOf(val));
					SetValue(val, system != nullptr ? system->get_name() : 0);
				}
				break;

			case 'B':
				{
					Universe::IBase* base = Universe::get_base(ValueOf(val));
					SetValue(val, base != nullptr ? base->get_name() : 0);
				}
				break;

			case 'G':
				{
					const GoodInfo* good = GoodList::find_by_id(ValueOf(val));
					SetValue(val, good != nullptr ? good->idsName : 0);
				}
				break;

			case 'N':
				if (val->value != nullptr)
				{
					// The marker was made by Common.dll (new).
					FmtStr::NavMarker* marker = static_cast<FmtStr::NavMarker*>(val->value);
					const unsigned int name = marker->idsName;
					delete marker;
					SetValue(val, name);
					val->type = 'M';
				}
				break;

			case 'R':
				{
					const int rep = static_cast<int>(ValueOf(val));
					FmtStr first;
					FmtStr last;
					const unsigned short* name;
					SetValue(val, Reputation::Vibe::GetName(rep, first, last, name) ? first.strid : 0);
				}
				break;

			case 'F':
				{
					const unsigned int name = Reputation::get_name(ValueOf(val));
					SetValue(val, name == static_cast<unsigned int>(-1) ? 0 : name);
				}
				break;

			case 'Z':
				{
					const Universe::IZone* zone = Universe::get_zone(ValueOf(val));
					if (zone != nullptr)
						SetValue(val, zone->get_name());
				}
				break;

			case '!':
				ResolveText(*static_cast<FmtStr*>(val->value));
				break;
			}
		}
	}

	// A resolved text written into the buffer (size characters), as
	// FmtStr::sprintf writes one but from the string resources ResolveText
	// left: %<index><type>[v<variant>] - s S B G R a string resource (M, a
	// nav marker's name, only with missions), F and Z a name or its variant
	// (Z below 64 a cell of the map grid), d a number, I / L an installation
	// / loot description, ! a nested text. Returns the length.
	int FormatText(const FmtStr& text, unsigned short* buffer, int size, bool missions)
	{
		using namespace FmtStrIds;

		unsigned short* const start = buffer;
		unsigned short* const end = buffer + size;
		if (text.strid == 0)
		{
			*buffer = 0;
			return 0;
		}

		wchar_t format[4096];
		LoadResourceString(resourceModule, text.strid, format, 4096);

		bool percent = false;
		const wchar_t* p = format;
		while (*p != 0)
		{
			const wchar_t c = *p++;
			if (c == '%')
			{
				percent = true;
				continue;
			}

			if (!percent)
			{
				// A full buffer ends the text (its terminator in the last
				// character).
				if (end - buffer < 2)
					break;
				*buffer++ = c;
				*buffer = 0;
				continue;
			}

			percent = false;

			// The value's index (at most 64 digits; the array has room for
			// the terminator after them, which as shipped went one past it)
			// and its variant.
			wchar_t digits[65];
			int n = 0;
			while (*p >= '0' && *p <= '9' && n < 64)
				digits[n++] = *p++;
			digits[n] = 0;
			const unsigned char index = static_cast<unsigned char>(_wtoi(digits));

			int variant = -1;
			if (*p == 'v')
			{
				const char v = static_cast<char>(p[1]);
				if (v >= '0' && v <= '9')
				{
					p += 2;
					variant = v - '0';
				}
			}

			const FmtStr::Val* val = text.find_val(index, static_cast<unsigned short>(c));
			if (val == nullptr)
				continue;

			const unsigned int value = ValueOf(val);
			switch (c)
			{
			case 'M':
				if (missions && value != IDS_NONE)
					AppendResourceString(&buffer, end, value);
				break;

			case 's':
			case 'S':
			case 'B':
			case 'G':
			case 'R':
				if (value != IDS_NONE)
					AppendResourceString(&buffer, end, value);
				break;

			case 'F':
				// As shipped: the variant is taken without a test that the
				// name is a faction's.
				if (variant < 0)
					AppendResourceString(&buffer, end, value);
				else
					AppendResourceString(&buffer, end,
						FACTION_COUNT * variant + value - IDS_FACTION_FIRST + IDS_FACTION_VARIANTS);
				break;

			case 'd':
				{
					wchar_t number[NUMBER_LENGTH];
					FormatNumber(number, static_cast<int>(value), IDS_NUMBER_PREFIX);
					const size_t length = wcslen(number);
					if (buffer + length < end)
					{
						wcscat(reinterpret_cast<wchar_t*>(buffer), number);
						buffer += length;
					}
				}
				break;

			case 'Z':
				if (value >= MAP_GRID_CELLS)
				{
					if (variant < 0)
						AppendResourceString(&buffer, end, value);
					else
						AppendResourceString(&buffer, end, 200 * variant + value - IDS_ZONE_FIRST + IDS_ZONE_VARIANTS);
				}
				else
				{
					// "Sector" with the column and the row.
					const unsigned int row = ((value >> 3) & 7) + IDS_GRID_LETTERS;
					const unsigned int column = (value & 7) + IDS_GRID_DIGITS;
					AppendResourceString(&buffer, end, variant < 0 ? IDS_SECTOR : 200 * variant + IDS_SECTOR_VARIANTS);
					AppendResourceString(&buffer, end, IDS_SPACE);
					AppendResourceString(&buffer, end, column);
					AppendResourceString(&buffer, end, row);
				}
				break;

			case 'I':
				AppendResourceString(&buffer, end,
					DESCRIPTION_COUNT * (variant > 0 ? variant : 0) + value + IDS_INSTALLATIONS);
				break;

			case 'L':
				AppendResourceString(&buffer, end, DESCRIPTION_COUNT * (variant > 0 ? variant : 0) + value + IDS_LOOT);
				break;

			case '!':
				buffer += FormatText(*static_cast<const FmtStr*>(val->value), buffer, static_cast<int>(end - buffer),
					missions);
				break;
			}
		}

		if (buffer == end)
		{
			buffer--;
			*buffer = 0;
		}

		return static_cast<int>(buffer - start);
	}

	// The two texts read the same (each written into one of the neural net's
	// buffers).
	bool SameText(const FmtStr& a, const FmtStr& b)
	{
		FormatText(a, neuroNetText, neuroNetBufferSize, true);
		FormatText(b, neuroNetBuffer, neuroNetBufferSize, true);
		return wcscmp(NeuroNet_Text(), NeuroNet_Buffer()) == 0;
	}

	// A log entry sent to the server's copy of the log (single player).
	void SendLogEntry(const FmtStr* entry)
	{
		MissionLogData log;
		if (entry != nullptr)
		{
			log.type = 1;
			log.entries.push_back(*entry);
		}
		g_pServer->SetMissionLog(clientID, log);
	}

	// An objective queued for the objective window: "awaiting objective" only
	// kept as the last objective. Under the letterbox the queue is emptied
	// first. The text is learnt (the knowledge map) and resolved, and dropped
	// again when it reads as the objective queued before it.
	void QueueObjective(const FmtStr& next)
	{
		if (next.strid == IDS_AWAITING_OBJECTIVE)
		{
			LastObjective() = next;
			lastObjectiveKept = true;
			return;
		}

		std::list<FmtStr>& objectives = Objectives();
		if (Letterbox_IsOn())
		{
			objectives.clear();
			objectiveShownQueued = false;
		}
		const FmtStr* last = objectives.empty() ? nullptr : &objectives.back();
		objectives.push_back(next);
		KnowledgeMap_LearnText(next);
		FmtStr& text = objectives.back();
		ResolveText(text);
		if (last != nullptr && SameText(text, *last))
			objectives.pop_back();
	}

	// An entry put at the head of the mission log ("awaiting objective" at
	// the head dropped first), resolved; dropped again when it reads as the
	// newest entry that is not a personal one. In single player the server's
	// copy gets it.
	void LogObjective(const FmtStr& objective)
	{
		std::list<FmtStr>& log = MissionLog();
		if (!log.empty() && log.front().strid == IDS_AWAITING_OBJECTIVE)
			log.pop_front();

		const FmtStr* last = nullptr;
		for (const FmtStr& entry : log)
		{
			FormatText(entry, neuroNetBuffer, neuroNetBufferSize, true);
			if (neuroNetBuffer[0] != '*')
			{
				last = &entry;
				break;
			}
		}

		log.push_front(objective);
		FmtStr& text = log.front();
		ResolveText(text);
		if (last != nullptr && SameText(text, *last))
		{
			log.pop_front();
			return;
		}

		if (SinglePlayer())
			SendLogEntry(&text);
	}
}

// ---- The windows -----------------------------------------------------------

// The neural net's log window: the mission's objectives or the personal log.
class NeuroNetStoryStar : public WinControl
{
public:
	NeuroNetStoryStar();
	~NeuroNetStoryStar() override;

	bool setup(Win3D* parent, MsgArg param) override;
	// Every frame: the log's new entries added.
	void update() override;
	// Drawn; the text scrolled where select() asked.
	void draw() override;
	// WIN_COMMAND_SHOW: placed on its parent and shown; WIN_COMMAND_HIDE:
	// destroyed.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// The buttons.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

private:
	// The objectives (true) or the personal log shown: the shown one's scroll
	// kept, the other's set for the next frame; the buttons lit for it; the
	// text made again.
	void select(bool missions);
	// The text made again from the log.
	void update_log();
	// Single player: the last save loaded again (the load window if there is
	// none); multiplayer: back to the intro's characters.
	void reload();

	WinControl* closeButton;
	RichTextWin* text;
	size_t logCount;					// the log's entries in the text
	WinControl* reloadButton;
	WinControl* loadButton;
	WinControl* quitButton;
	TextControl* reloadText;
	TextControl* loadText;
	TextControl* quitText;
	WinControl* respawnButton;
	WinControl* newPlayerButton;
	WinControl* newServerButton;
	TextControl* respawnText;
	TextControl* newPlayerText;
	TextControl* newServerText;
	WinControl* missionButton;
	TextControl* missionText;
	WinControl* logButton;
	TextControl* logText;
	bool showingMissions;				// the objectives shown (select; false: the personal log)
	bool mouseShown;					// Pause_Suspend's answer, given back to Pause_Resume
	int missionScroll;					// the objectives' scroll (select)
	int logScroll;						// the personal log's
	int scroll;							// the scroll to set at the next frame (-1: none)
	bool suspended;						// the window paused the game
};

// The window that shows the next objective on its own: it fades in, stays,
// fades out.
class MissionObjectiveWindow : public WinControl
{
public:
	MissionObjectiveWindow();
	~MissionObjectiveWindow() override;

	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void draw() override;

	// The next objective shown - kept as the last one (but "game saved") -
	// in capitals, without its line breaks.
	void show_objective();

private:
	// The window destroyed, its objective taken off the queue unless it was
	// given up or the queue was emptied meanwhile.
	void close();
	// Hidden: the neural net is up or the game suspended (unless a mission
	// message is open).
	bool is_hidden() const;

	float time;							// the time into the fade (or the hold)
	bool holding;						// shown in full
	bool fadingIn;
	float holdTime;						// how long it stays
	bool objectiveKept;					// given up for another window: the objective stays queued
	TextControl* text;
};

// The window that moves the log's star from the objective window's corner
// to the neural net's bar (and, MissionLogMoveFromNNWindow, back).
class MissionLogMoveToNNWindow : public WinControl, public ButtonMover
{
public:
	bool setup(Win3D* parent, MsgArg param) override;
	// Moved; destroyed when the move is done.
	void update() override;

protected:
	ButtonControl* button = nullptr;	// the star moved
};

class MissionLogMoveFromNNWindow : public MissionLogMoveToNNWindow
{
public:
	bool setup(Win3D* parent, MsgArg param) override;
};

namespace
{
	WINFACTORY<NeuroNetStoryStar> storyStarFactory("NeuroNetStoryStar");
	WINFACTORY<MissionObjectiveWindow> objectiveFactory("MissionObjectiveWindow");
	WINFACTORY<MissionLogMoveToNNWindow> moveToFactory("MissionLogMoveToNNWindow");
	WINFACTORY<MissionLogMoveFromNNWindow> moveFromFactory("MissionLogMoveFromNNWindow");

	// The open log window (nullptr: none).
	NeuroNetStoryStar* storyStar = nullptr;

	// A new mission: the log cut to its personal entries (in single player
	// the server's copy emptied and the kept entries sent again, the oldest
	// first), the objective window closed unless it announces a new rank, the
	// queue emptied.
	void CutMissionLog()
	{
		if (SinglePlayer())
			SendLogEntry(nullptr);

		std::list<FmtStr>& log = MissionLog();
		for (std::list<FmtStr>::iterator it = log.begin(); it != log.end(); )
		{
			FormatText(*it, neuroNetText, neuroNetBufferSize, true);
			if (neuroNetText[0] != '*')
				it = log.erase(it);
			else
				++it;
		}

		if (SinglePlayer())
		{
			for (std::list<FmtStr>::reverse_iterator it = log.rbegin(); it != log.rend(); ++it)
				SendLogEntry(&*it);
		}

		std::list<FmtStr>& objectives = Objectives();
		if (missionObjectiveWindow != nullptr && !objectives.empty() && objectives.front().strid != IDS_LEVEL_UP)
		{
			Win3D_SetParent(missionObjectiveWindow, nullptr);
			Win3D_Destroy(missionObjectiveWindow);
		}
		objectives.clear();
		objectiveShownQueued = false;
	}
}

MissionObjectiveWindow* missionObjectiveWindow = nullptr;

// ---- The story star's functions --------------------------------------------

void StoryStar_SetNewRank(unsigned int rank)
{
	newRank = rank;
}

void StoryStar_ForgetLastObjective()
{
	lastObjectiveKept = false;
}

void StoryStar_RequeueLastObjective()
{
	if (lastObjectiveKept && Objectives().empty() && Win3D_Find("MissionObjectiveWindow") == nullptr)
		Objectives().push_back(LastObjective());
}

void StoryStar_ClearObjectives()
{
	if (!keepStoryObjectives)
	{
		Objectives().clear();
		objectiveShownQueued = false;
		lastObjectiveKept = false;
	}

	if (missionObjectiveWindow != nullptr)
	{
		Win3D_SetParent(missionObjectiveWindow, nullptr);
		Win3D_Destroy(missionObjectiveWindow);
	}
}

// 10 cuts the log. 0 - 3 make a text of their own (the result for 0 and 1,
// "Success" for 3; 2 and 3 forget the objectives first) that is queued and
// logged in place of the message - or the message itself when there is no
// such text -, 2 and 3 logging the message too; 5 is logged; 7 and 9 are
// queued, 8 and 9 logged. 0 and 5 then open the story's neural net (in
// multiplayer, while a window has the mouse, only once it is free): the log
// window closed, the story flag set, the story star's key sent as if no
// dialog was open.
void StoryStar_SetMissionMessage(const FmtStr& message, unsigned int kind)
{
	switch (kind)
	{
	case STORY_MESSAGE_START:
		CutMissionLog();
		return;

	case STORY_MESSAGE_FAILED:
	case STORY_MESSAGE_SUCCEEDED:
	case STORY_MESSAGE_FAILURE:
	case STORY_MESSAGE_SUCCESS:
		{
			// A result without a text of its own comes as IDS_SPACE. As
			// shipped: a result with a text of its own (0, 1) keeps only its
			// string resource, not its values.
			FmtStr text;
			switch (kind)
			{
			case STORY_MESSAGE_FAILED:
				text.begin_mad_lib(message.strid == FmtStrIds::IDS_SPACE ? IDS_RESULT_FAILURE : message.strid);
				break;

			case STORY_MESSAGE_SUCCEEDED:
				text.begin_mad_lib(message.strid == FmtStrIds::IDS_SPACE ? IDS_RESULT_SUCCESS : message.strid);
				break;

			case STORY_MESSAGE_FAILURE:
				StoryStar_ClearObjectives();
				break;

			case STORY_MESSAGE_SUCCESS:
				StoryStar_ClearObjectives();
				text.begin_mad_lib(IDS_RESULT_SUCCESS);
				break;
			}

			if (text.strid != 0)
			{
				QueueObjective(text);
				if (kind == STORY_MESSAGE_FAILURE || kind == STORY_MESSAGE_SUCCESS)
					LogObjective(message);
				LogObjective(text);
			}
			else
			{
				QueueObjective(message);
				LogObjective(message);
			}
		}
		break;

	case STORY_MESSAGE_SHIP_LOST:
		LogObjective(message);
		break;

	default:
		if (kind == STORY_MESSAGE_OBJECTIVE || kind == STORY_MESSAGE_OBJECTIVE_HISTORY)
			QueueObjective(message);
		if (kind == STORY_MESSAGE_HISTORY || kind == STORY_MESSAGE_OBJECTIVE_HISTORY)
			LogObjective(message);
		return;
	}

	if (kind != STORY_MESSAGE_FAILED && kind != STORY_MESSAGE_SHIP_LOST)
		return;

	if (!SinglePlayer() && Win3D_HasCapture())
	{
		openMainButton->set_story_pending(true);
		Mouse_SetEnabled(true);
		return;
	}

	Letterbox_Set(0.0f, 3.0f);
	Mouse_SetEnabled(true);
	Mouse_SetCursor("Arrow", false);
	if (storyStar != nullptr)
	{
		Win3D_SetParent(storyStar, nullptr);
		Win3D_Destroy(storyStar);
		openMainButton->close();
	}
	openMainButton->set_story_pending(true);
	neuroNetDialogOpen = false;
	KeyMap_SendEvent(USER_STORY_STAR, false);
	neuroNetDialogOpen = true;
}

// The queue is forgotten as StoryStar_ClearObjectives does.
void StoryStar_SetMissionLog(const MissionLogData& log)
{
	MissionLog() = log.entries;
	if (!keepStoryObjectives)
	{
		Objectives().clear();
		objectiveShownQueued = false;
		lastObjectiveKept = false;
	}
}

// Nothing shows while the arrival text or an objective window is up (the
// quiet time starts again). With nothing queued and no new rank only the
// quiet time grows. Otherwise, once nothing holds the screen (no dialog, the
// game running, no neural net window, no vendor, the mouse on, no mission
// message, trade, scanner or commodity window), the new rank is queued first
// and the objective window opens.
void StoryStar_ShowNextObjective()
{
	if ((arrivalTextWindow != nullptr && arrivalTextWindow->is_shown()) || missionObjectiveWindow != nullptr)
	{
		quietTime = 0.0f;
		return;
	}

	std::list<FmtStr>& objectives = Objectives();
	if (objectives.empty() && newRank == 0)
	{
		quietTime += Timing_GetDelta();
		return;
	}

	if (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen() || !Mouse_IsEnabled() || neuroNetDialogOpen ||
		Timing_IsGameSuspended())
		return;
	if (Win3D_Find("NeuroNetMissionMessage") != nullptr || Win3D_Find("NN_Trade") != nullptr ||
		Win3D_Find("NN_Scanner") != nullptr || Win3D_Find("NN_CommodityByBase") != nullptr)
		return;

	if (newRank != 0)
	{
		FmtStr text;
		text.begin_mad_lib(IDS_LEVEL_UP);
		text.append_int(newRank);
		newRank = 0;
		objectives.push_front(text);
		ResolveText(objectives.front());
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_GAIN_LEVEL);
	}

	MissionObjectiveWindow* window = static_cast<MissionObjectiveWindow*>(
		Win3D_CreateWindow("MissionObjectiveWindow", "MissionObjectiveWindow", nullptr, 0));
	quietTime = 0.0f;
	if (window != nullptr)
		window->show_objective();
}

// The nav map and the contact list are told; each objective's change bits
// say what happens to it (the queue reset, logged, queued), then are cleared.
void StoryStar_ShowChangedObjectives()
{
	navMapObjectivesChanged = true;
	contactListObjectivesChanged = true;
	if (missionObjectives.empty())
		return;

	Player_ClearWaypoints();
	const int count = Player_GetObjectiveCount();
	for (int i = 0; i < count; i++)
	{
		MissionObjective* objective = Player_GetObjective(i);
		if (objective != nullptr)
		{
			if (objective->state & OBJECTIVE_RESET)
				StoryStar_ClearObjectives();
			if (objective->state & OBJECTIVE_LOG)
				LogObjective(objective->text);
			if (objective->state & OBJECTIVE_QUEUE)
				QueueObjective(objective->text);
			objective->state &= OBJECTIVE_STATE;
		}
	}
}

// ---- MissionObjectiveWindow ------------------------------------------------

MissionObjectiveWindow::MissionObjectiveWindow() : time(0.0f), holding(false), fadingIn(true), holdTime(2.5f),
	objectiveKept(false), text(nullptr)
{
	missionObjectiveWindow = this;
}

// With no objective left the log's star moves back to the neural net's bar.
MissionObjectiveWindow::~MissionObjectiveWindow()
{
	missionObjectiveWindow = nullptr;
	if (Objectives().empty() && Win3D_Find("MissionLogMoveToNNWindow") == nullptr)
		Win3D_CreateWindow("MissionLogMoveToNNWindow", "MissionLogMoveToNNWindow", nullptr, 0);
}

// The objective's text, the story star's sound (not for a new rank); after
// a quiet time the log's star moves out of the neural net's bar.
bool MissionObjectiveWindow::setup(Win3D* parent, MsgArg param)
{
	text = create_text("MissionObjectiveText", "MissionObjective", Vector(-0.516f, 0.256f, 0.0f), nullptr, 1.023f,
		0.03f, 2.0f, 0, 1, 0, true);
	text->block->set_wrap(true);

	const std::list<FmtStr>& objectives = Objectives();
	if (objectives.empty() || objectives.front().strid != IDS_LEVEL_UP)
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NEW_STORY_STAR);

	if (quietTime > 0.5f && Win3D_Find("MissionLogMoveFromNNWindow") == nullptr)
		Win3D_CreateWindow("MissionLogMoveFromNNWindow", "MissionLogMoveFromNNWindow", nullptr, 0);

	set_offset(Vector(0.0f, 0.0f, -1.0f));
	return WinControl::setup(parent, param);
}

void MissionObjectiveWindow::close()
{
	if (!objectiveKept && objectiveShownQueued)
		Objectives().pop_front();
	Win3D_Destroy(this);
}

bool MissionObjectiveWindow::is_hidden() const
{
	return (NeuroNet_IsUnavailable() || Timing_IsGameSuspended()) && Win3D_Find("NeuroNetMissionMessage") == nullptr;
}

// While hidden the window closes, unless it is fading in. A neural net
// window, a vendor, the mission message, trade, scanner or commodity window
// makes it fade out at once while it is in the first half of its hold or
// fading in (its objective then stays queued). The time runs at most 0.05 a
// frame, twice as fast while fading in: in over 1, shown for the hold time,
// out over 1, then closed. The text is light blue with the fade's alpha.
void MissionObjectiveWindow::update()
{
	if (is_hidden())
	{
		if (!fadingIn)
			close();
		return;
	}

	if (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen() || Win3D_Find("NeuroNetMissionMessage") != nullptr ||
		Win3D_Find("NN_Trade") != nullptr || Win3D_Find("NN_Scanner") != nullptr ||
		Win3D_Find("NN_CommodityByBase") != nullptr)
	{
		if ((holding || fadingIn) && holdTime * 0.5f > time)
		{
			fadingIn = false;
			holding = false;
			time = 0.0f;
			objectiveKept = true;
		}
	}

	float dt = static_cast<float>(Timing_GetDelta());
	if (dt > 0.05f)
		dt = 0.05f;
	if (fadingIn)
		dt += dt;
	time += dt;
	if (holding)
	{
		if (time < holdTime)
			return;
		holding = false;
		time -= holdTime;
	}

	RGBA color = colorLightBlue;
	if (fadingIn)
	{
		float fade;
		if (time > 1.0f)
		{
			time -= 1.0f;
			fadingIn = false;
			holding = true;
			fade = 1.0f;
		}
		else
			fade = time;
		color.a = static_cast<unsigned char>(color.a * fade);
	}
	else
	{
		if (time > 1.0f)
		{
			close();
			return;
		}
		color.a -= static_cast<unsigned char>(color.a * time);
	}
	text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
}

void MissionObjectiveWindow::draw()
{
	if (!is_hidden())
		WinControl::draw();
}

void MissionObjectiveWindow::show_objective()
{
	const std::list<FmtStr>& objectives = Objectives();
	objectiveShownQueued = !objectives.empty();
	if (!objectiveShownQueued)
		return;

	const FmtStr& next = objectives.front();
	if (next.strid != IDS_GAME_SAVED)
	{
		LastObjective() = next;
		lastObjectiveKept = true;
	}

	FormatText(next, neuroNetBuffer, neuroNetBufferSize, false);
	CharUpperW(NeuroNet_Buffer());
	const unsigned short* from = neuroNetBuffer;
	unsigned short* to = neuroNetText;
	for (; *from != 0; from++)
	{
		if (*from != '\n')
			*to++ = *from;
	}
	*to = 0;
	text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(neuroNetText), 0);
}

// ---- NeuroNetStoryStar -----------------------------------------------------

// (The buttons start as nullptr: only some of them are made, and
// handle_message compares the clicked control with each - as shipped it read
// the ones not made uninitialised.)
NeuroNetStoryStar::NeuroNetStoryStar() : closeButton(nullptr), text(nullptr), logCount(0), reloadButton(nullptr),
	loadButton(nullptr), quitButton(nullptr), reloadText(nullptr), loadText(nullptr), quitText(nullptr),
	respawnButton(nullptr), newPlayerButton(nullptr), newServerButton(nullptr), respawnText(nullptr),
	newPlayerText(nullptr), newServerText(nullptr), missionButton(nullptr), missionText(nullptr), logButton(nullptr),
	logText(nullptr), showingMissions(true), mouseShown(false), missionScroll(0), logScroll(0), scroll(-1),
	suspended(false)
{
	storyStar = this;
}

NeuroNetStoryStar::~NeuroNetStoryStar()
{
	storyStar = nullptr;
	interfaceMoving = false;
	if (suspended)
	{
		Pause_Resume(mouseShown);
		suspended = false;
		neuroNetDialogOpen = false;
	}
}

// The info window's model; the close button - or, with the story flag (the
// player died), the dialog open and the game paused; the title and the log's
// text (shorter with the flag in multiplayer). With the flag the game's
// buttons and their texts, else in single player the objectives / log pair.
// The objectives are shown first unless there are none (single player,
// without the flag). Hidden until the neural net shows it.
bool NeuroNetStoryStar::setup(Win3D* parent, MsgArg param)
{
	NavBar_ResumePendingEntry(true);
	set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
	size.set(&object);
	const bool died = openMainButton->is_story_pending();
	if (!died)
	{
		closeButton = create_button_control("StoryStarCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
			"ui_select_item", nullptr, Vector(0.405f, 0.239f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f), false,
			false, false, false, IDS_CLOSE, 0, 0);
	}
	else
	{
		neuroNetDialogOpen = true;
		mouseShown = Pause_Suspend();
		suspended = true;
	}

	create_text("StoryStarTitle", "PageHeader", Vector(-0.42f, 0.251f, 0.0f), nullptr, 0.851f, 0.03f, 2.0f,
		SinglePlayer() ? IDS_TITLE_SINGLE_PLAYER : IDS_TITLE, 1, 0, true);
	const float height = died && !SinglePlayer() ? 0.309f : 0.368f;
	text = create_rich_text("StoryStarHistoryText", 0.77f, height, Vector(-0.39f, 0.2f, 0.0f), true);
	missionScroll = 0;
	logScroll = 0;
	scroll = -1;

	if (died)
	{
		interfaceMoving = true;
		const Vector buttonSize(0.133f, 0.026f, 0.0f);
		if (SinglePlayer())
		{
			reloadButton = create_button("LoadAutosaveButton", "ui_select_item", Vector(-0.278f, -0.21f, 0.0f),
				buttonSize, false, false, IDS_TIP_LOAD_AUTOSAVE, 0, 0);
			loadButton = create_button("LoadSavegameButton", "ui_select_item", Vector(0.274f, -0.21f, 0.0f),
				buttonSize, false, false, IDS_TIP_LOAD_GAME, 0, 0);
		}
		quitButton = create_button("MainMenuButton", "ui_select_item", Vector(-0.001f, -0.21f, 0.0f), buttonSize,
			false, false, IDS_TIP_MAIN_MENU, 0, 0);
		if (!SinglePlayer())
		{
			respawnButton = create_button("RespawnButtonButton", "ui_select_item", Vector(-0.278f, -0.148f, 0.0f),
				buttonSize, false, false, IDS_TIP_RESPAWN, 0, 0);
			newPlayerButton = create_button("NewPlayerButtonButton", "ui_select_item", Vector(-0.001f, -0.148f, 0.0f),
				buttonSize, false, false, IDS_TIP_NEW_PLAYER, 0, 0);
			newServerButton = create_button("NewServerButtonButton", "ui_select_item", Vector(0.274f, -0.148f, 0.0f),
				buttonSize, false, false, IDS_TIP_NEW_SERVER, 0, 0);
		}

		if (SinglePlayer())
		{
			reloadText = create_text("LoadAutosaveText", "ButtonText", Vector(-0.409f, -0.19f, 0.0f), nullptr, 0.262f,
				0.03f, 1.9f, IDS_LOAD_AUTOSAVE, 1, 0, true);
			loadText = create_text("LoadSavegameText", "ButtonText", Vector(0.143f, -0.19f, 0.0f), nullptr, 0.262f,
				0.03f, 1.9f, IDS_LOAD_GAME, 1, 0, true);
		}
		quitText = create_text("MainMenuText", "ButtonText", Vector(-0.13f, -0.19f, 0.0f), nullptr, 0.262f, 0.03f,
			1.9f, IDS_MAIN_MENU, 1, 0, true);
		if (!SinglePlayer())
		{
			respawnText = create_text("RespawnTextText", "ButtonText", Vector(-0.409f, -0.128f, 0.0f), nullptr,
				0.262f, 0.03f, 1.9f, IDS_RESPAWN, 1, 0, true);
			newPlayerText = create_text("NewPlayerTextText", "ButtonText", Vector(-0.13f, -0.128f, 0.0f), nullptr,
				0.262f, 0.03f, 1.9f, IDS_NEW_PLAYER, 1, 0, true);
			newServerText = create_text("NewServerTextText", "ButtonText", Vector(0.143f, -0.128f, 0.0f), nullptr,
				0.262f, 0.03f, 1.9f, IDS_NEW_SERVER, 1, 0, true);
		}
	}
	else if (SinglePlayer())
	{
		missionButton = create_button("MissionButton", "ui_select_item", Vector(-0.203f, -0.21f, 0.0f),
			Vector(0.133f, 0.026f, 0.0f), false, false, IDS_TIP_MISSION, 0, 0);
		missionText = create_text("MissionText", "ButtonText", Vector(-0.334f, -0.188f, 0.0f), nullptr, 0.266f, 0.03f,
			2.0f, IDS_MISSION, 1, 0, true);
		logButton = create_button("LogButton", "ui_select_item", Vector(0.201f, -0.21f, 0.0f),
			Vector(0.133f, 0.026f, 0.0f), false, false, IDS_TIP_LOG, 0, 0);
		logText = create_text("LogText", "ButtonText", Vector(0.068f, -0.188f, 0.0f), nullptr, 0.268f, 0.03f, 2.0f,
			IDS_LOG, 1, 0, true);
	}

	if (missionObjectives.empty() && !openMainButton->is_story_pending() && SinglePlayer())
	{
		showingMissions = false;
		select(false);
	}
	else
		select(true);

	set_offset(Vector(0.0f, 0.0f, 0.0f));
	hide();
	return WinControl::setup(parent, param);
}

void NeuroNetStoryStar::select(bool missions)
{
	int x;
	int y;
	text->get_scroll(&x, &y);
	if (showingMissions)
		missionScroll = y;
	else
		logScroll = y;
	showingMissions = missions;
	scroll = missions ? missionScroll : logScroll;
	if (missionButton != nullptr && logButton != nullptr)
	{
		missionButton->handle_message(WIN_SET_SELECTED, missions, 0);
		missionText->handle_message(WIN_SET_SELECTED, missions, 0);
		logButton->handle_message(WIN_SET_SELECTED, !missions, 0);
		logText->handle_message(WIN_SET_SELECTED, !missions, 0);
	}
	update_log();
}

// The log's entries ("no mission information" without any), two line breaks
// apart. The objectives' view leaves out the personal entries and lights the
// newest entry that reads as one of the mission's objectives; the log's view
// shows only the personal entries, without their '*'. The death message is
// lit. An entry without a ':' gets a heading: "mission failure" for the
// first one after the player died, else "objective" ("personal entry" in
// the log's view).
void NeuroNetStoryStar::update_log()
{
	text->clear();
	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	const std::list<FmtStr>& log = MissionLog();
	logCount = log.size();
	if (logCount == 0)
		RichText_ReadInfocard(IDS_NO_MISSION_INFORMATION, list);
	else
	{
		bool notFirst = false;
		bool matched = false;
		for (const FmtStr& entry : log)
		{
			FormatText(entry, neuroNetText, neuroNetBufferSize, true);
			const wchar_t* line = NeuroNet_Text();
			if (showingMissions)
			{
				if (line[0] == '*')
					continue;

				bool current = false;
				if (!matched)
				{
					const int half = neuroNetBufferSize / 2;
					const int count = Player_GetObjectiveCount();
					for (int i = 0; i < count; i++)
					{
						MissionObjective* objective = Player_GetObjective(i);
						if (objective == nullptr)
							continue;

						FmtStr objectiveText(objective->text);
						ResolveText(objectiveText);
						FormatText(objectiveText, neuroNetBuffer, half, false);
						FormatText(entry, neuroNetBuffer + half, half, false);
						if (wcscmp(NeuroNet_Buffer() + half, NeuroNet_Buffer()) == 0)
						{
							matched = true;
							current = true;
							break;
						}
					}
				}
				list.nodes.push_back(StyleNode(current ? RICHTEXT_HIGHLIGHT_STYLE : RICHTEXT_TEXT_STYLE));
			}
			else
			{
				if (line[0] != '*')
					continue;
				line++;
			}

			if (notFirst)
				RichText_Read(L"\n\n", 2, list, false);

			const bool dead = entry.strid == IDS_YOU_ARE_DEAD;
			if (dead)
				list.nodes.push_back(StyleNode(RICHTEXT_HIGHLIGHT_STYLE));

			if (wcschr(NeuroNet_Text(), L':') == nullptr && !dead)
			{
				unsigned int heading = IDS_HEADING_PERSONAL;
				if (showingMissions)
				{
					const bool first = openMainButton->is_story_pending() && !notFirst;
					heading = first ? IDS_HEADING_FAILURE : IDS_HEADING_OBJECTIVE;
				}
				LoadResourceString(resourceModule, heading, NeuroNet_Buffer(), neuroNetBufferSize);
				wcscat(NeuroNet_Buffer(), line);
				RichText_Read(NeuroNet_Buffer(), static_cast<unsigned int>(wcslen(NeuroNet_Buffer())), list, false);
			}
			else
				RichText_Read(line, static_cast<unsigned int>(wcslen(line)), list, false);
			notFirst = true;
		}
	}
	text->append(list);
}

bool NeuroNetStoryStar::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_SHOW)
	{
		if (parent != nullptr)
			move_to(parent->transform.translation);
		show();
		return true;
	}

	if (command == WIN_COMMAND_HIDE)
	{
		Win3D_SetParent(this, nullptr);
		Win3D_Destroy(this);
		return true;
	}

	return false;
}

// Every button but the objectives / log pair closes the neural net's window
// first. (As shipped other messages are not passed on to WinControl.)
int NeuroNetStoryStar::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message != WIN_CLICKED)
		return 0;

	const auto is = [arg1](WinControl* control)
	{
		return arg1 == reinterpret_cast<MsgArg>(control);
	};
	const auto closeWindow = []()
	{
		NeuroNet_CloseWindow();
		NavBar_ResumePendingEntry(true);
	};

	if (is(closeButton))
	{
		closeWindow();
		return 1;
	}

	if (is(missionButton))
	{
		select(true);
		return 1;
	}

	if (is(logButton))
	{
		select(false);
		return 1;
	}

	if (is(reloadButton))
	{
		closeWindow();
		reload();
		return 1;
	}

	if (is(loadButton))
	{
		closeWindow();
		LoadSave_Open(LOADSAVE_STORY_SAVE);
		return 1;
	}

	if (is(quitButton))
	{
		closeWindow();
		Main_ReturnToIntro();
		return 1;
	}

	if (is(respawnButton))
	{
		closeWindow();
		keepStoryObjectives = true;
		Intro_SetReturnMode(INTRO_RETURN_RESPAWN);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		return 1;
	}

	if (is(newPlayerButton))
	{
		closeWindow();
		Intro_SetReturnMode(INTRO_RETURN_CHARACTERS);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		return 1;
	}

	if (is(newServerButton))
	{
		closeWindow();
		ListServer_Disconnect();
		Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		return 1;
	}

	return 0;
}

// The last save is the character the account's list marks (the restart
// save).
void NeuroNetStoryStar::reload()
{
	if (!SinglePlayer())
	{
		Intro_SetReturnMode(INTRO_RETURN_RESPAWN);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		return;
	}

	CHARACTER_ID id;
	if (loginMgr.RequestCharacters() == 1)
	{
		const int count = loginMgr.GetCharacterCount();
		for (int i = 0; i < count; i++)
		{
			CCharacterSet::CharacterInfo* character = loginMgr.GetCharacter(i);
			if (character->unknown201)
			{
				id = character->id;
				break;
			}
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Failed to retrieve available save games\n");
	}

	if (id.is_valid())
	{
		Main_SetCharacter(id, true);
		return;
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
		"Failed to find character to reload\n");
	LoadSave_Open(LOADSAVE_STORY_SAVE);
}

void NeuroNetStoryStar::draw()
{
	WinControl::draw();
	if (scroll >= 0)
	{
		text->set_scroll(0, scroll);
		scroll = -1;
	}
}

void NeuroNetStoryStar::update()
{
	Win3D::update();
	if (logCount != MissionLog().size())
		update_log();
}

// ---- The log's star --------------------------------------------------------

bool MissionLogMoveToNNWindow::setup(Win3D* parent, MsgArg param)
{
	const Vector zero(0.0f, 0.0f, 0.0f);
	button = create_button_control("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", nullptr, nullptr,
		nullptr, STAR_IN_CORNER, nullptr, zero, false, false, false, false, 0, 0, 0);
	ButtonMover::Begin(0.3f);
	ButtonMover::Add(button, STAR_IN_CORNER, STAR_ON_BAR);
	set_offset(zero);
	return WinControl::setup(parent, param);
}

void MissionLogMoveToNNWindow::update()
{
	if (!ButtonMover::IsActive())
	{
		Win3D_Destroy(this);
		return;
	}

	Win3D::update();
	ButtonMover::Update();
}

bool MissionLogMoveFromNNWindow::setup(Win3D* parent, MsgArg param)
{
	const Vector zero(0.0f, 0.0f, 0.0f);
	button = create_button_control("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", nullptr, nullptr,
		nullptr, STAR_ON_BAR, nullptr, zero, false, false, false, false, 0, 0, 0);
	ButtonMover::Begin(0.2f);
	ButtonMover::Add(button, STAR_ON_BAR, STAR_IN_CORNER);
	set_offset(zero);
	return WinControl::setup(parent, param);
}
