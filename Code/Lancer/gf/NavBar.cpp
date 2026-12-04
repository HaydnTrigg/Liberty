#include <stdio.h>
#include <string.h>

#include <list>
#include <map>
#include <string>

#include <Common/Archetype.h>
#include <Common/BaseData.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/INI_Reader.h>
#include <Common/RoomButtonInfo.h>
#include <Common/RoomData.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "Interface/ButtonControl.h"
#include "Interface/ButtonMover.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Mouse.h"
#include "cmn/Timing.h"
#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/LocationController.h"
#include "gf/MirrorDatabase.h"
#include "gf/NavBar.h"
#include "gf/RoomControl.h"
#include "gf/ScriptSequence.h"
#include "gf/ShipObject.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_Repair.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"
#include "space/NameValue.h"
#include "supt/Support.h"

/*
 * gf/NavBar.cpp
 *
 * The navigation bar of a base's room: a row of buttons for the rooms (and
 * the dealers' desks of a room - its virtual rooms) the player can go to,
 * built from the room's hotspots, and under the selected one a tab with the
 * buttons of what that room offers (the dealers, the news and mission
 * vendors, repair, the launch). Going to a room fades to black and back or
 * moves the room's camera (or plays a transition script); a vendor's button
 * slides down and its panel grows from it before the vendor's window opens,
 * and the reverse when it closes.
 */

namespace
{
	// The time of the bar's scalings and moves, and the buttons' wait after the
	// tab's slide.
	const float ANIMATION_TIME = 0.3f;
	const float TAB_WAIT_TIME = 0.25f;

	// Where a lowered entry's button slides to (by its kind).
	const Vector REPAIR_LOWERED(0.0f, -0.35f, 0.0f);
	const Vector SHIP_DEALER_LOWERED(0.0f, -0.35f, 0.0f);
	const Vector NEWS_LOWERED(0.0f, -0.4f, 0.0f);
	const Vector MISSIONS_LOWERED(0.0f, -0.4f, 0.0f);

	// The maneuver tab's model and the buttons' x offsets for one to three
	// entries under it.
	const char* const TAB_MODELS[] =
	{
		"Interface\\Baseside\\CITY_maneuvertab1.cmp",
		"Interface\\Baseside\\CITY_maneuvertab2.cmp",
		"Interface\\Baseside\\CITY_maneuvertab3.cmp"
	};
	const float TAB_OFFSETS1[] = { 0.0f };
	const float TAB_OFFSETS2[] = { -0.018f, 0.018f };
	const float TAB_OFFSETS3[] = { -0.037f, 0.0f, 0.037f };
	const float* const TAB_OFFSETS[] = { TAB_OFFSETS1, TAB_OFFSETS2, TAB_OFFSETS3 };

	// The room buttons' x offsets for one to five of them, and the maneuver
	// frame's model for their number.
	const float BUTTON_OFFSETS1[] = { 0.0f };
	const float BUTTON_OFFSETS2[] = { 0.0325f, -0.0325f };
	const float BUTTON_OFFSETS3[] = { 0.065f, 0.0f, -0.065f };
	const float BUTTON_OFFSETS4[] = { 0.0975f, 0.0325f, -0.0325f, -0.0975f };
	const float BUTTON_OFFSETS5[] = { 0.13f, 0.065f, 0.0f, -0.065f, -0.13f };
	const float* const BUTTON_OFFSETS[] = { BUTTON_OFFSETS1, BUTTON_OFFSETS2, BUTTON_OFFSETS3, BUTTON_OFFSETS4,
		BUTTON_OFFSETS5 };
	const char* const FRAME_MODELS[] =
	{
		"Interface\\HUD\\HUD_maneuverbox2.cmp",
		"Interface\\HUD\\HUD_maneuverbox3.cmp",
		"Interface\\HUD\\HUD_maneuverbox4.cmp",
		"Interface\\HUD\\HUD_maneuverbox5.cmp",
		"Interface\\HUD\\HUD_maneuverbox6.cmp"
	};

	// The hotspots' names and their tool tips (string resources).
	const NameValue HOTSPOT_NAMES[] =
	{
		{ "IDS_HOTSPOT_EXIT", 0x1965 },
		{ "IDS_HOTSPOT_BAR", 0x196A },
		{ "IDS_HOTSPOT_COMMODITYTRADER", 0x1969 },
		{ "IDS_HOTSPOT_EQUIPMENTDEALER", 0x1968 },
		{ "IDS_HOTSPOT_SHIPDEALER", 0x196B },
		{ "IDS_HOTSPOT_PLANETSCAPE", 0x1976 },
		{ "IDS_HOTSPOT_DECK", 0x1977 },
		{ "IDS_HOTSPOT_LAUNCH", 0x196C },
		{ "IDS_NN_REPAIR_YOUR_SHIP", 0x475 },
		{ "IDS_HOTSPOT_NEWSVENDOR", 0x1966 },
		{ "IDS_HOTSPOT_MISSIONVENDOR", 0x1967 },
		{ "IDS_COMMODITYTRADER_NAME", 0x48B },
		{ "IDS_DEALER_FRONT_DESK", 0x196E },
		{ "IDS_EQUIPMENTDEALER_NAME", 0x48C },
		{ "IDS_SHIPDEALER_NAME", 0x48D },
		{ "IDS_EQUIPMENT_ROOM_RIGHT", 0x40E },
		{ "IDS_HOTSPOT_COMMODITYTRADER_ROOM", 0x527 },
		{ "IDS_HOTSPOT_EQUIPMENTDEALER_ROOM", 0x528 },
		{ "IDS_HOTSPOT_SHIPDEALER_ROOM", 0x529 }
	};
	const unsigned int IDS_HOTSPOT_EQUIPMENTDEALER = 0x1968;
	const unsigned int IDS_HOTSPOT_SHIPDEALER = 0x196B;

	// The tool tips of what the ship lacks to launch.
	const unsigned int IDS_MUST_HAVE_ENGINE = 0x49D;
	const unsigned int IDS_MUST_HAVE_POWER_PLANT = 0x49E;
	const unsigned int IDS_MUST_HAVE_SCANNER = 0x49F;

	// A button's tool tip id (low word) carries this bit while the room it
	// leads to is shown.
	const int BUTTON_TARGET_SHOWN = 0x10000;

	// The base's visited state given the bits (the server told).
	void SetBaseVisited(unsigned char bits)
	{
		const unsigned int base = locationController.get_base_object();
		if (base != 0)
		{
			unsigned char state = 0;
			Player_GetVisitedState(base, state);
			state |= bits;
			Player_SetVisitedState(base, state, true);
		}
	}

	// A vendor's window, if open, told to close.
	void CloseVendor(const char* name)
	{
		Win3D* window = Win3D_Find(name);
		if (window != nullptr && window->as_control() != nullptr)
		{
			window->as_control()->handle_message(WIN_VENDOR_CLOSE, 0, 0);
		}
	}

	// The window is open and shown.
	bool IsShown(const char* name)
	{
		Win3D* window = Win3D_Find(name);
		return window != nullptr && window->visible && window->parent != nullptr;
	}

	// The room's numbered controls deleted - RoomControl1 - 9 and
	// ButtonControl1 - 9.
	void DeleteRoomControls()
	{
		for (int i = 1; i < 10; i++)
		{
			char name[256];
			sprintf(name, "RoomControl%d", i);
			Win3D* window = Win3D_Find(name);
			if (window != nullptr)
			{
				delete window->as_control();
			}
			sprintf(name, "ButtonControl%d", i);
			window = Win3D_Find(name);
			if (window != nullptr)
			{
				delete window->as_control();
			}
		}
	}

	// What the ship lacks to launch said and shown for 8 seconds.
	void SayMissing(const char* line, unsigned int ids)
	{
		Messaging_Say(CreateID(line), false);
		Rollover_Show(ids, 8.0f);
	}

	// The ship can launch: the player's equipment has a mounted engine, power
	// plant and scanner; else the first one missing is said.
	bool CanLaunch()
	{
		bool engine = false;
		bool power = false;
		bool scanner = false;
		for (const EquipDesc& desc : Player_GetEquipment()->equip)
		{
			if (!desc.equipped)
			{
				continue;
			}
			Archetype::Equipment* arch = Archetype::GetEquipment(desc.archID);
			if (arch == nullptr)
			{
				continue;
			}
			switch (arch->get_class_type())
			{
			case Archetype::ENGINE:
				engine = true;
				break;
			case Archetype::POWER:
				power = true;
				break;
			case Archetype::SCANNER:
				scanner = true;
				break;
			default:
				break;
			}
		}
		if (!engine)
		{
			SayMissing("must_have_mounted_engine_to_launch", IDS_MUST_HAVE_ENGINE);
			return false;
		}
		if (!power)
		{
			SayMissing("must_have_mounted_power_plant_to_launch", IDS_MUST_HAVE_POWER_PLANT);
			return false;
		}
		if (!scanner)
		{
			SayMissing("must_have_mounted_scanner_to_launch", IDS_MUST_HAVE_SCANNER);
			return false;
		}
		return true;
	}

	// The id of the current base's room of the name.
	unsigned int RoomID(const char* room)
	{
		return MakeLocationID(locationController.get_current_base_data()->get_base_id(), room);
	}

	// An entry of the bar.
	struct NavBarEntry
	{
		bool disabled = false;					// kept disabled (the button disabled every frame)
		bool is_room = true;					// a room button of the row; else an entry under the tab
		std::string name;						// the room's name or the hotspot's (the button's model is kept by it)
		const char* hotspot = nullptr;			// the hotspot's name (IDS_HOTSPOT_...: the tool tip)
		WinControl* button = nullptr;
		RoomButtonInfo* target = nullptr;		// the room's hotspot it was made for (nullptr: the launch)
		bool lowered = false;					// the button slid down: the entry's panel or window is open
		Vector offset;							// the button's offset before it slid down
		union
		{
			int kind = 0;						// a RoomButtonBehavior
			unsigned int location;				// a room button's: the room it leads to (MakeLocationID)
		};
	};

	struct NavBar : public WinControl, public ButtonMover, public ButtonScaler
	{
		~NavBar() override;

		bool setup(Win3D* parent, MsgArg param) override;
		void update() override;
		void draw() override;
		void write_ini(FILE* file) override;
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
		void MoveDone() override;
		void ScaleDone() override;

		// In a room of a base: the entries built, the first one leading to a
		// target with a state chosen, the buttons marked.
		void open_in_room();
		// The room buttons marked - the one leading to the current room (or
		// the virtual room shown) selected -, the others enabled by their
		// kind; the buttons placed and the tab laid out.
		void mark_entries();
		// The entries under the selected room button (one to three): the tab
		// under it and their buttons, slid down from it or placed at once.
		void layout_tab(bool slide);
		// The room buttons side by side and the frame's model for their
		// number.
		void place_buttons();
		// The repair entry disabled unless something needs repair (disabled
		// anyway with disable); the tab laid out again when that changed.
		void update_repair_entry(bool disable);
		// The vendors' open windows closed.
		void close_vendors();
		// A button's model kept by the entry's name (navbar.ini's values).
		bool keep_model(const char* entry_name, const char* model);
		// The entries made from the room's hotspots (and the launch entry).
		void build_entries();
		// A new entry at the front of the list, its button the first free
		// control of its pool (nullptr: no such control).
		NavBarEntry* add_entry(int kind, bool room_button, const char* entry_name, const char* hotspot);
		// A room button clicked: the room it leads to shown (fade to black) or
		// the virtual room left.
		void select_entry(NavBarEntry* entry);
		// The room's camera and the player's place for the chosen entry's
		// target, then the fade from black.
		void place_camera();
		// An entry under the tab lowered: its button slides down (it waits
		// while the buttons move).
		void lower_entry(NavBarEntry* entry);
		// An entry's panel opened: its background grows (it waits while the
		// buttons move).
		void open_panel(NavBarEntry* entry);
		// The scale of the panel of an entry's kind and its background.
		float panel_scale(int kind);
		void show_background(int kind, float scale);
		// An entry opened: by its target or its kind.
		void open_entry(NavBarEntry* entry);
		// The room's camera taken to the entry's target (a transition script,
		// a camera move); the entry opened when the camera stays.
		void move_to_entry(NavBarEntry* from, NavBarEntry* to);
		// The front desk entry and the dealer's swap places (vendor: the
		// front desk shown).
		void swap_dealer_entries(bool vendor);
		// A script of the bar played in the room (one at a time).
		void play_script(const char* script, bool fade_out, bool letterbox);
		// The dealer's entry of a character's kind opened.
		bool open_dealer_entry(CharacterObject* character, int kind);
		bool open_dealer(const char* dealer, CharacterObject* character);
		// The first lowered entry's panel opened again.
		void reopen_panel();
		// The entry's background made again, scaled about its position.
		void create_background(float scale, const char* file, const Vector& at);

		void destroy_background()
		{
			if (background != nullptr)
			{
				Win3D_Destroy(background);
				background = nullptr;
			}
		}

		// The bar takes the mouse: it is on the interface, no fade and no
		// dialog.
		bool usable()
		{
			return Mouse_IsEnabled() && !fading_out && !fading_in && !neuroNetDialogOpen;
		}

		// The entries the tab shows: under the tab and not disabled.
		int tab_count()
		{
			int count = 0;
			for (const NavBarEntry& entry : entries)
			{
				if (!entry.is_room && !entry.disabled)
				{
					count++;
				}
			}
			return count;
		}

		// The first entry whose target reads a state (nullptr: none).
		NavBarEntry* first_entry()
		{
			for (NavBarEntry& entry : entries)
			{
				if (entry.target != nullptr && entry.target->stateRead == 1)
				{
					return &entry;
				}
			}
			return nullptr;
		}

		// The entry's target moved to when it reads a state, else the entry
		// opened.
		void choose(NavBarEntry* entry)
		{
			if (entry->target != nullptr && entry->target->stateRead != 0)
			{
				if (chosen == nullptr)
				{
					chosen = entry;
				}
				move_to_entry(chosen, entry);
			}
			else
			{
				open_entry(entry);
			}
		}

		std::string virtual_room;							// the dealer's desk shown ("": none)
		std::list<NavBarEntry> entries;
		std::map<std::string, std::string> models;			// the buttons' models by entry name
		const char* unknown_model = nullptr;				// the model of a button without one of its own
		std::list<std::string> free_room_controls;			// RoomControl1 - 9: for the entries under the tab
		std::list<std::string> free_button_controls;		// ButtonControl1 - 9: for the room buttons
		NavBarEntry* chosen = nullptr;
		bool fading_out = false;							// the fade to black before the room changes
		float fade_elapsed = 0.0f;
		bool fading_in = false;								// the fade from black after it
		bool desk_pending = false;							// the desk's camera set once the room changed
		unsigned int desk_room = 0;							// the room when it was asked
		bool script_playing = false;
		float wait = 0.0f;									// the buttons wait (seconds)
		bool repair_pending = false;						// the equipment room is gone to for the repair entry
		bool return_to_front_desk = false;					// the front desk entry chosen once the buttons stop
		StaticControl* maneuver_frame = nullptr;
		StaticControl* maneuver_tab = nullptr;
		CharacterObject* dealer_character = nullptr;		// the character a dealer's entry was opened for
		bool dealer_opened = false;							// it is clicked once the buttons stop
		StaticControl* background = nullptr;				// the open panel's background
		NavBarEntry* panel_entry = nullptr;					// the entry whose panel is open
		NavBarEntry* waiting_panel = nullptr;				// an entry whose panel waits for the buttons
		NavBarEntry* waiting_lower = nullptr;				// an entry lowered once the buttons stop
	};

	// Constant-initialised; adds itself to Interface/Win3D's list of factories.
	WINFACTORY<NavBar> factory("NavBar");

	// The room's camera moved or the bar's script ended: the mouse back on,
	// the chosen entry opened.
	void CameraDone(uintptr_t user1, uintptr_t user2, bool aborted)
	{
		NavBar* bar = reinterpret_cast<NavBar*>(user1);
		bar->script_playing = false;
		Mouse_SetEnabled(true);
		if (bar->chosen != nullptr)
		{
			bar->open_entry(bar->chosen);
		}
	}

	// The open bar (nullptr: none).
	NavBar* FindNavBar()
	{
		Win3D* window = Win3D_Find("NavBar");
		if (window == nullptr)
		{
			return nullptr;
		}
		return static_cast<NavBar*>(window->as_control());
	}
}

NavBar::~NavBar()
{
	destroy_background();
}

bool NavBar::setup(Win3D* parent, MsgArg param)
{
	maneuver_frame = create_static("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox6.cmp", Vector(0.0f, 0.176f, -0.5f),
		nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
		Vector(0.0f, 0.0f, 0.0f));
	maneuver_tab = create_static("ManeuverTab", "Interface\\Baseside\\CITY_maneuvertab3.cmp",
		Vector(0.0f, 0.282f, -1.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true,
		0, 0, false,
		Vector(0.0f, 0.0f, 0.0f));
	maneuver_tab->handle_message(WIN_HIDE, 1, 0);
	if (!WinControl::setup(parent, param))
	{
		Win3D_Destroy(maneuver_frame);
		Win3D_Destroy(maneuver_tab);
		return false;
	}

	char path[256];
	GetFileSysPath(path, "interface\\baseside\\navbar.ini", nullptr);
	read_ini(path);
	INI_Reader ini;
	if (ini.open(path, false) && ini.find_header("NavBar"))
	{
		while (ini.read_value())
		{
			keep_model(ini.get_name_ptr(), ini.get_value_string());
		}
	}
	unknown_model = "interface\\baseside\\unknown.3db";
	return true;
}

void NavBar::open_in_room()
{
	return_to_front_desk = false;
	if (locationController.get_current_room() == nullptr || locationController.get_current_base_data() == nullptr)
	{
		return;
	}
	build_entries();
	chosen = first_entry();
	mark_entries();
}

void NavBar::mark_entries()
{
	const unsigned int room = locationController.room;
	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room)
		{
			bool selected;
			if (virtual_room.empty())
			{
				selected = entry.location == room;
			}
			else
			{
				const char* name = entry.target->roomSwitch;
				selected = name != nullptr && strcmp(virtual_room.c_str(), name) == 0;
			}
			entry.button->handle_message(WIN_SET_SELECTED, selected ? 1 : 0, 0);
		}
		else if (entry.kind == HOTSPOT_FRONT_DESK)
		{
			entry.disabled = true;
			entry.button->handle_message(WIN_DISABLE, 1, 0);
		}
		else if (entry.kind == HOTSPOT_REPAIR)
		{
			const bool repair = NN_Repair_IsNeeded();
			entry.button->handle_message(WIN_DISABLE, !repair, 0);
			entry.disabled = !repair;
		}
		else
		{
			entry.button->handle_message(WIN_DISABLE, 0, 0);
		}
	}
	place_buttons();
	layout_tab(true);
}

void NavBar::layout_tab(bool slide)
{
	// The selected room button; the tab a little left of it when it is the
	// first, right when it is the last.
	NavBarEntry* selected = nullptr;
	float shift = 0.0f;
	bool first = true;
	NavBarEntry* last = nullptr;
	for (NavBarEntry& entry : entries)
	{
		if (!entry.is_room)
		{
			continue;
		}
		shift = 0.0f;
		if (static_cast<ButtonControl*>(entry.button)->selected)
		{
			selected = &entry;
			if (first)
			{
				shift = -0.01f;
				break;
			}
		}
		last = &entry;
		first = false;
	}
	if (last == selected)
	{
		shift = 0.01f;
	}
	if (selected == nullptr)
	{
		return;
	}

	Vector position(0.0f, 0.0f, 0.0f);
	selected->button->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&position), 0);
	int count = tab_count();
	if (count <= 0 || count >= 4)
	{
		return;
	}
	count--;
	if (count > 0)
	{
		position.x += shift;
	}
	maneuver_tab->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(TAB_MODELS[count]), 0);
	Vector tab(position.x, 0.295f, -1.0f);
	maneuver_tab->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&tab), 0);

	const float* offset = TAB_OFFSETS[count];
	ButtonMover::Begin(ANIMATION_TIME);
	wait = TAB_WAIT_TIME;
	NavBarEntry* front_desk = nullptr;
	NavBarEntry* dealer = nullptr;
	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room)
		{
			continue;
		}
		if (!entry.disabled)
		{
			const Vector to(*offset++ + position.x, position.y - 0.065f, position.z);
			if (slide)
			{
				entry.button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&position), 0);
				ButtonMover::Add(entry.button, position, to);
			}
			else
			{
				entry.button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&to), 0);
			}
			entry.offset = to;
		}
		if (entry.kind == HOTSPOT_FRONT_DESK)
		{
			front_desk = &entry;
		}
		if (entry.kind == HOTSPOT_START_DEALER || entry.kind == HOTSPOT_START_SHIP_DEALER
			|| entry.kind == HOTSPOT_START_EQUIP_DEALER)
		{
			dealer = &entry;
		}
	}
	if (slide && front_desk != nullptr && dealer != nullptr)
	{
		front_desk->button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&dealer->offset), 0);
	}
}

void NavBar::place_buttons()
{
	int count = 0;
	for (const NavBarEntry& entry : entries)
	{
		if (entry.is_room)
		{
			count++;
		}
	}
	if (count > 5)
	{
		count = 5;
	}
	count--;
	if (count < 0)
	{
		// (The shipped code read both tables before their start here and gave
		// the frame whatever pointer preceded its models' table as a model.)
		return;
	}
	const float* offset = BUTTON_OFFSETS[count];
	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room)
		{
			Vector position(*offset++, 0.007f, 0.0f);
			entry.button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&position), 0);
		}
	}
	maneuver_frame->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(FRAME_MODELS[count]), 0);
}

void NavBar::update_repair_entry(bool disable)
{
	for (NavBarEntry& entry : entries)
	{
		if (!entry.is_room && entry.kind == HOTSPOT_REPAIR)
		{
			const bool repair = NN_Repair_IsNeeded();
			const bool disabled = !repair || disable;
			entry.button->handle_message(WIN_DISABLE, disabled ? 1 : 0, 0);
			const bool old = entry.disabled;
			entry.disabled = disabled;
			if (old != entry.disabled)
			{
				layout_tab(false);
			}
			break;
		}
	}
}

void NavBar::close_vendors()
{
	CloseVendor("NN_Repair");
	CloseVendor("NN_ShipTrader");
	CloseVendor("NN_News");
	CloseVendor("NN_MissionVendor");
}

// Drawn only while the mouse is on the interface, no fade runs and the neural
// net can be used.
void NavBar::draw()
{
	if (Mouse_IsEnabled() && !fading_out && !fading_in && !NeuroNet_IsUnavailable())
	{
		WinControl::draw();
	}
}

// Every frame: the children; the frame, the tab and the buttons shown while
// the bar takes the mouse. Then the front desk chosen when it is due, the
// buttons moved, a fade timed to its end, the desk's camera once the room
// changed, the repair entry lowered in the equipment room, the dealer's
// character clicked, and the entries that wait for the buttons.
void NavBar::update()
{
	Win3D::update();

	const bool visible = usable();
	maneuver_frame->handle_message(WIN_HIDE, !visible, 0);
	const int count = tab_count();
	maneuver_tab->handle_message(WIN_HIDE, !(visible && count != 0), 0);
	for (NavBarEntry& entry : entries)
	{
		entry.button->handle_message(WIN_HIDE, !visible, 0);
		if (entry.disabled)
		{
			entry.button->handle_message(WIN_DISABLE, 1, 0);
		}
	}

	if (usable())
	{
		bool repair = false;
		if (return_to_front_desk)
		{
			for (const NavBarEntry& entry : entries)
			{
				if (!entry.is_room && entry.lowered && entry.kind == HOTSPOT_REPAIR)
				{
					repair = true;
				}
			}
		}
		if (return_to_front_desk && (repair || (!ButtonMover::IsActive() && !ButtonScaler::IsActive()))
			&& Win3D_Find("NN_Dealer") == nullptr && Win3D_Find("NN_ShipTrader") == nullptr)
		{
			return_to_front_desk = false;
			for (NavBarEntry& entry : entries)
			{
				if (!entry.is_room && entry.kind == HOTSPOT_FRONT_DESK)
				{
					move_to_entry(chosen, &entry);
					break;
				}
			}
		}
		if (wait > 0.0f)
		{
			wait -= Timing_GetDelta();
		}
		else
		{
			ButtonMover::Update();
			ButtonScaler::Update();
		}
	}

	if (fading_out || fading_in)
	{
		fade_elapsed += Timing_GetDelta();
		if (fade_elapsed >= fadeTime)
		{
			if (fading_out)
			{
				fading_out = false;
				place_camera();
			}
			else if (fading_in)
			{
				fading_in = false;
				Mouse_SetEnabled(true);
				select_entry(chosen);
			}
		}
	}

	if (desk_pending && desk_room != locationController.room)
	{
		desk_pending = false;
		if (!virtual_room.empty())
		{
			RoomObject* room = locationController.get_current_room();
			if (_stricmp(virtual_room.c_str(), "Trader") == 0)
			{
				room->set_camera("Camera_Trader_Desk");
				CharacterInfo_PlacePlayer("Player_Trader");
			}
			if (_stricmp(virtual_room.c_str(), "Equipment") == 0)
			{
				room->set_camera("Camera_Equip_Desk");
				CharacterInfo_PlacePlayer("Player_Equip");
			}
			if (_stricmp(virtual_room.c_str(), "ShipDealer") == 0)
			{
				room->set_camera("Camera_Ship_Desk");
				CharacterInfo_PlacePlayer("Player_Ship");
			}
		}
	}

	if (repair_pending && !fading_out && !fading_in && wait <= 0.0f && !ButtonMover::IsActive()
		&& !ButtonScaler::IsActive() && usable())
	{
		bool equipment;
		if (!virtual_room.empty())
		{
			equipment = _stricmp(virtual_room.c_str(), "Equipment") == 0;
		}
		else
		{
			const unsigned int room = locationController.room;
			equipment = room == RoomID("Equipment");
		}
		if (equipment)
		{
			repair_pending = false;
			for (NavBarEntry& entry : entries)
			{
				if (!entry.is_room && entry.kind == HOTSPOT_REPAIR)
				{
					lower_entry(&entry);
					break;
				}
			}
		}
	}

	if (dealer_opened && !fading_out && !fading_in && usable())
	{
		ButtonMover::Finish();
		if (dealer_character != nullptr)
		{
			MousePoint point;
			dealer_character->on_hotspot_click(0, &point);
			dealer_character = nullptr;
			dealer_opened = false;
		}
	}

	if (!ButtonMover::IsActive() && !ButtonScaler::IsActive() && waiting_panel != nullptr)
	{
		close_vendors();
		open_panel(waiting_panel);
		waiting_panel = nullptr;
		return;
	}
	if (!ButtonMover::IsActive() && !ButtonScaler::IsActive() && waiting_lower != nullptr)
	{
		lower_entry(waiting_lower);
		waiting_lower = nullptr;
	}
}

// A click on an entry's button (nothing while a dialog is open; taken while
// the buttons move or the room's camera moves). A dealer's entry under the tab
// clicks the dealer's character; the others are chosen.
int NavBar::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message != WIN_CLICKED || neuroNetDialogOpen)
	{
		return 0;
	}
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
	{
		return 1;
	}
	RoomObject* room = locationController.get_current_room();
	if (room != nullptr && room->is_camera_moving())
	{
		return 1;
	}
	for (NavBarEntry& entry : entries)
	{
		if (reinterpret_cast<MsgArg>(entry.button) != arg1)
		{
			continue;
		}
		if (!entry.is_room)
		{
			int dealer = 0;
			if (entry.kind == HOTSPOT_START_DEALER)
			{
				dealer = VENDOR_TRADER;
			}
			else if (entry.kind == HOTSPOT_START_SHIP_DEALER)
			{
				dealer = VENDOR_SHIP_DEALER;
			}
			else if (entry.kind == HOTSPOT_START_EQUIP_DEALER)
			{
				dealer = VENDOR_EQUIPMENT_DEALER;
			}
			if (dealer != 0)
			{
				CharacterObject* character = locationController.get_current_room()->find_character_by_type(dealer);
				if (character != nullptr)
				{
					MousePoint point;
					character->on_hotspot_click(0, &point);
					return 1;
				}
			}
		}
		choose(&entry);
		return 1;
	}
	return 0;
}

// The kept models written under "[NavBar]", a line each.
void NavBar::write_ini(FILE* file)
{
	fprintf(file, "[NavBar]\n");
	for (const auto& [name, model] : models)
	{
		fprintf(file, "%s = %s\n", name.c_str(), model.c_str());
	}
	fprintf(file, "\n");
}

bool NavBar::keep_model(const char* entry_name, const char* model)
{
	models[entry_name] = model;
	return true;
}

void NavBar::build_entries()
{
	entries.clear();
	for (int i = 1; i < 10; i++)
	{
		char name[256];
		sprintf(name, "RoomControl%d", i);
		free_room_controls.push_back(name);
		sprintf(name, "ButtonControl%d", i);
		free_button_controls.push_back(name);
	}

	RoomData* data = locationController.get_current_room()->room_data;
	for (int h = 0; h < data->hotspots.count(); h++)
	{
		RoomButtonInfo* hotspot = data->hotspots[h];
		// A hotspot of another virtual room than the one shown is left out;
		// the deck's and the planetscape's only while none is shown.
		if (hotspot->virtualRoom != nullptr && virtual_room.compare(hotspot->virtualRoom) != 0)
		{
			if (_stricmp(hotspot->virtualRoom, "Deck") != 0 && _stricmp(hotspot->virtualRoom, "Planetscape") != 0)
			{
				continue;
			}
			if (!virtual_room.empty())
			{
				continue;
			}
		}
		// The news vendor only while the base has news.
		if (hotspot->behavior == HOTSPOT_NEWS_VENDOR)
		{
			const unsigned int base = locationController.get_current_room()->base;
			if (locationController.get_news(base)->count() == 0)
			{
				continue;
			}
		}

		NavBarEntry* entry;
		if (hotspot->setVirtualRoom != nullptr && hotspot->roomSwitch != nullptr)
		{
			entry = add_entry(RoomID(hotspot->roomSwitch), true, hotspot->setVirtualRoom, hotspot->name);
		}
		else if (hotspot->roomSwitch != nullptr)
		{
			entry = add_entry(RoomID(hotspot->roomSwitch), true, hotspot->roomSwitch, hotspot->name);
		}
		else
		{
			entry = add_entry(hotspot->behavior, false, hotspot->name, hotspot->name);
		}
		if (entry != nullptr)
		{
			entry->target = hotspot;
			if (hotspot->roomSwitch != nullptr && virtual_room.compare(hotspot->roomSwitch) == 0)
			{
				chosen = entry;
			}
		}
	}

	// In the city, on the deck or on the planet the launch, while the player
	// has a ship.
	if (strcmp(data->nickname, "Cityscape") == 0 || strcmp(data->nickname, "Deck") == 0
		|| strcmp(data->nickname, "Planetscape") == 0)
	{
		if (virtual_room.empty() || strcmp(virtual_room.c_str(), "Deck") == 0
			|| strcmp(virtual_room.c_str(), "Planetscape") == 0)
		{
			if (Player_GetShipArch() != 0)
			{
				add_entry(HOTSPOT_LAUNCH, false, "IDS_HOTSPOT_LAUNCH", "IDS_HOTSPOT_LAUNCH");
			}
		}
	}

	// The controls left over: the bar's model, no tool tip, hidden and
	// disabled.
	for (std::list<std::string>* pool : { &free_button_controls, &free_room_controls })
	{
		for (const std::string& name : *pool)
		{
			WinControl* window = find_child(name.c_str());
			if (window != nullptr)
			{
				window->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(unknown_model), 0);
				window->handle_message(WIN_SET_TOOLTIP, 0, 0);
				window->handle_message(WIN_HIDE, 1, 0);
				window->handle_message(WIN_DISABLE, 1, 0);
			}
		}
		pool->clear();
	}
}

NavBarEntry* NavBar::add_entry(int kind, bool room_button, const char* entry_name, const char* hotspot)
{
	if (strcmp(entry_name, "Cityscape") == 0 || strcmp(entry_name, "Deck") == 0
		|| strcmp(entry_name, "Planetscape") == 0 || strcmp(entry_name, "IDS_HOTSPOT_DECK") == 0
		|| strcmp(entry_name, "IDS_HOTSPOT_PLANETSCAPE") == 0)
	{
		room_button = true;
	}

	// Nine controls each: an entry more gets none.
	std::list<std::string>& pool = room_button ? free_button_controls : free_room_controls;
	if (pool.empty())
	{
		return nullptr;
	}
	const std::string window = pool.front();
	pool.pop_front();

	if (kind == -1)
	{
		kind = RoomID(entry_name);
	}
	WinControl* button = find_child(window.c_str());
	if (button == nullptr)
	{
		return nullptr;
	}

	entries.emplace_front();
	NavBarEntry& entry = entries.front();
	entry.hotspot = hotspot;
	entry.name = entry_name;
	entry.kind = kind;
	entry.button = button;
	entry.is_room = room_button;

	unsigned int ids = 0;
	if (!HOTSPOT_NAMES->find(entry.hotspot, ids, static_cast<unsigned int>(std::size(HOTSPOT_NAMES))))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown HotspotName = '%s'\n", __FILE__,
			__LINE__, entry.hotspot);
	}
	button->handle_message(WIN_HIDE, 0, 0);
	button->handle_message(WIN_SET_TOOLTIP, ids, 0);
	if (ids == IDS_HOTSPOT_SHIPDEALER && kind == HOTSPOT_START_EQUIP_DEALER)
	{
		button->handle_message(WIN_SET_TOOLTIP, IDS_HOTSPOT_EQUIPMENTDEALER, 0);
	}
	button->userData1 = ids;
	if (!room_button)
	{
		button->handle_message(BUTTON_SET_ROTATE, 1, 0);
	}

	auto it = models.find(entry.name);
	if (it != models.end())
	{
		button->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(it->second.c_str()), 0);
	}
	else
	{
		button->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(unknown_model), 0);
		char model[256];
		button->handle_message(WIN_GET_MODEL_FILE, reinterpret_cast<MsgArg>(model), sizeof(model));
		keep_model(entry.name.c_str(), model);
	}
	return &entry;
}

void NavBar::select_entry(NavBarEntry* entry)
{
	if (entry->target->roomSwitch != nullptr && strcmp(virtual_room.c_str(), entry->target->roomSwitch) == 0)
	{
		return;
	}

	WinControl* button = entry->button;
	if (button->userData1 & BUTTON_TARGET_SHOWN)
	{
		// The room shown: the virtual room it leads to kept, the bar built
		// again.
		button->userData1 &= 0xFFFF;
		if (entry->target == nullptr || entry->target->roomSwitch == nullptr)
		{
			virtual_room.clear();
		}
		else
		{
			virtual_room = entry->target->roomSwitch;
		}
		chosen = nullptr;
		build_entries();
		mark_entries();
	}
	else
	{
		button->userData1 |= BUTTON_TARGET_SHOWN;
		chosen = entry;
		FadeToBlack_Fade(1.0f, static_cast<float>(1.0 / fadeTime));
		fading_out = true;
		fade_elapsed = 0.0f;
		locationController.get_current_room()->stop_camera();
		Mouse_SetEnabled(false);
		close_vendors();
	}
}

void NavBar::place_camera()
{
	NavBarEntry* entry = chosen;
	RoomObject* room = locationController.get_current_room();
	if (entry->target == nullptr || entry->target->roomSwitch == nullptr)
	{
		room->set_camera("Camera_0");
	}
	else if (_stricmp(entry->target->roomSwitch, "Trader") == 0)
	{
		room->set_camera("Camera_Trader_Desk");
		CharacterInfo_PlacePlayer("Player_Trader");
	}
	else if (_stricmp(entry->target->roomSwitch, "Equipment") == 0)
	{
		room->set_camera("Camera_Equip_Desk");
		CharacterInfo_PlacePlayer("Player_Equip");
	}
	else if (_stricmp(entry->target->roomSwitch, "ShipDealer") == 0)
	{
		room->set_camera("Camera_Ship_Desk");
		CharacterInfo_PlacePlayer("Player_Ship");
	}
	else if (_stricmp(entry->target->roomSwitch, "Planetscape") == 0
		|| _stricmp(entry->target->roomSwitch, "Deck") == 0)
	{
		room->set_camera("Camera_0");
	}
	FadeToBlack_Fade(0.0f, static_cast<float>(1.0 / fadeTime));
	fading_in = true;
	fade_elapsed = 0.0f;
}

void NavBar::lower_entry(NavBarEntry* entry)
{
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
	{
		waiting_lower = entry;
		return;
	}
	NeuroNet_CloseWindow();
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);

	const Vector* lowered;
	switch (entry->kind)
	{
	case HOTSPOT_REPAIR:
		lowered = &REPAIR_LOWERED;
		return_to_front_desk = true;
		break;
	case HOTSPOT_START_SHIP_DEALER:
		lowered = &SHIP_DEALER_LOWERED;
		break;
	case HOTSPOT_MISSION_VENDOR:
		lowered = &MISSIONS_LOWERED;
		break;
	case HOTSPOT_NEWS_VENDOR:
		lowered = &NEWS_LOWERED;
		break;
	default:
		return;
	}
	entry->lowered = true;
	entry->button->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&entry->offset), 0);
	ButtonMover::Begin(ANIMATION_TIME);
	ButtonMover::Add(entry->button, entry->offset, *lowered);
}

void NavBar::open_panel(NavBarEntry* entry)
{
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
	{
		waiting_panel = entry;
		return;
	}
	panel_entry = entry;
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
	show_background(entry->kind, 1.0f);
	const float scale = panel_scale(entry->kind);
	ButtonScaler::Begin(ANIMATION_TIME);
	ButtonScaler::Add(background, 1.0f, scale);
}

float NavBar::panel_scale(int kind)
{
	switch (kind)
	{
	case HOTSPOT_NEWS_VENDOR:
	case HOTSPOT_MISSION_VENDOR:
	case HOTSPOT_REPAIR:
		return 0.08f;
	case HOTSPOT_START_SHIP_DEALER:
		return 0.05f;
	}
	return 1.0f;
}

void NavBar::show_background(int kind, float scale)
{
	switch (kind)
	{
	case HOTSPOT_REPAIR:
		create_background(scale, "Interface\\NeuroNet\\Inventory\\repair_bakgrnd.cmp", Vector(0.0f, 0.0f, -1.1f));
		break;
	case HOTSPOT_START_SHIP_DEALER:
		create_background(scale, "Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp",
			Vector(0.0f, -0.086f, -1.288f));
		break;
	case HOTSPOT_NEWS_VENDOR:
	case HOTSPOT_MISSION_VENDOR:
		create_background(scale, "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", Vector(0.0f, -0.1f, -1.498f));
		break;
	}
}

// The scaling ended. With a panel open: it is gone and the entry's button
// slides back up. Else the first lowered entry gets its window.
void NavBar::ScaleDone()
{
	destroy_background();
	if (panel_entry != nullptr)
	{
		const Vector* lowered;
		switch (panel_entry->kind)
		{
		case HOTSPOT_REPAIR:
			lowered = &REPAIR_LOWERED;
			break;
		case HOTSPOT_START_SHIP_DEALER:
			lowered = &SHIP_DEALER_LOWERED;
			break;
		case HOTSPOT_NEWS_VENDOR:
			lowered = &NEWS_LOWERED;
			break;
		case HOTSPOT_MISSION_VENDOR:
			lowered = &MISSIONS_LOWERED;
			break;
		default:
			return;
		}
		ButtonMover::Begin(ANIMATION_TIME);
		panel_entry->lowered = false;
		ButtonMover::Add(panel_entry->button, *lowered, panel_entry->offset);
		panel_entry->disabled = false;
		panel_entry->button->handle_message(WIN_DISABLE, 0, 0);
		return;
	}

	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room || !entry.lowered)
		{
			continue;
		}
		switch (entry.kind)
		{
		case HOTSPOT_NEWS_VENDOR:
		case HOTSPOT_MISSION_VENDOR:
		{
			NeuroNet_CloseWindow();
			RoomObject* room = LocationController_GetRoom();
			if (room != nullptr)
			{
				room->activate_buttons(-1, 3, entry.kind);
			}
			break;
		}
		case HOTSPOT_REPAIR:
		{
			Win3D* window = Win3D_CreateWindow("NN_Repair", "NN_Repair", nullptr, 0);
			if (window != nullptr)
			{
				Vector position(0.0f, 0.0f, -1.1f);
				window->as_control()->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
			}
			break;
		}
		case HOTSPOT_START_SHIP_DEALER:
			SetBaseVisited(VISITED_SHIPS);
			Win3D_CreateWindow("NN_ShipTrader", "NN_ShipTrader", nullptr, 0);
			swap_dealer_entries(true);
			break;
		}
		return;
	}
}

// The move ended. With a panel open (its button back up): it is forgotten.
// Else the first lowered entry's panel grows.
void NavBar::MoveDone()
{
	if (panel_entry != nullptr)
	{
		if (panel_entry->kind == HOTSPOT_START_SHIP_DEALER)
		{
			swap_dealer_entries(false);
		}
		panel_entry = nullptr;
		update_repair_entry(false);
		return;
	}

	destroy_background();
	for (NavBarEntry& entry : entries)
	{
		if (!entry.is_room && entry.lowered)
		{
			const float scale = panel_scale(entry.kind);
			show_background(entry.kind, scale);
			ButtonScaler::Begin(ANIMATION_TIME);
			ButtonScaler::Add(background, scale, 1.0f);
			entry.disabled = true;
			entry.button->handle_message(WIN_DISABLE, 1, 0);
			return;
		}
	}
}

void NavBar::open_entry(NavBarEntry* entry)
{
	repair_pending = false;
	RoomObject* room = LocationController_GetRoom();
	if (entry->target != nullptr && entry->target->behavior == HOTSPOT_VIRTUAL_ROOM)
	{
		select_entry(entry);
		return;
	}
	if (entry->location != 0 && entry->location == locationController.room)
	{
		// The room the player is in: the virtual room shown is left.
		if (virtual_room.empty())
		{
			return;
		}
		virtual_room.clear();
		select_entry(entry);
		return;
	}
	if (entry->is_room && entry->location != 0 && entry->target != nullptr)
	{
		// Another room: the virtual room it shows kept, the room's exit door
		// used.
		virtual_room.clear();
		if (entry->target->setVirtualRoom != nullptr)
		{
			virtual_room = entry->target->setVirtualRoom;
			desk_pending = true;
			desk_room = locationController.room;
		}
		room->activate_buttons(-1, 3, entry->location);
		close_vendors();
		return;
	}

	switch (entry->kind)
	{
	case HOTSPOT_REPAIR:
	{
		if (entry->lowered)
		{
			CloseVendor("NN_Repair");
			open_panel(entry);
			return;
		}

		// Repair is the equipment dealer's: the equipment room (or desk) is
		// gone to first.
		NeuroNet_CloseWindow();
		const unsigned int equipment = RoomID("Equipment");
		if (virtual_room.empty() && equipment != 0)
		{
			if (locationController.room == equipment)
			{
				lower_entry(entry);
				return;
			}
			for (NavBarEntry& other : entries)
			{
				if (other.is_room && other.location == equipment)
				{
					open_entry(&other);
					repair_pending = true;
					break;
				}
			}
			if (repair_pending)
			{
				return;
			}
			for (NavBarEntry& other : entries)
			{
				if (other.is_room && other.target->setVirtualRoom != nullptr
					&& strcmp("Equipment", other.target->setVirtualRoom) == 0)
				{
					wait = TAB_WAIT_TIME;
					open_entry(&other);
					repair_pending = true;
					return;
				}
			}
			return;
		}
		if (_stricmp(virtual_room.c_str(), "Equipment") == 0)
		{
			lower_entry(entry);
			return;
		}
		for (NavBarEntry& other : entries)
		{
			if (other.is_room && other.target->roomSwitch != nullptr
				&& strcmp("Equipment", other.target->roomSwitch) == 0)
			{
				select_entry(&other);
				repair_pending = true;
				break;
			}
		}
		if (repair_pending)
		{
			return;
		}
		for (NavBarEntry& other : entries)
		{
			if (other.is_room && other.target->setVirtualRoom != nullptr
				&& strcmp("Equipment", other.target->setVirtualRoom) == 0)
			{
				wait = TAB_WAIT_TIME;
				open_entry(&other);
				repair_pending = true;
				return;
			}
		}
		return;
	}
	case HOTSPOT_LAUNCH:
	{
		if (!CanLaunch() || Player_GetShipArch() == 0)
		{
			return;
		}
		ShipObject* ship = ShipObject_GetPlayer();
		if (ship != nullptr)
		{
			ship->launch();
		}
		else
		{
			Support_EndInSpaceflight();
		}
		NavBar_Close();
		return;
	}
	case HOTSPOT_START_DEALER:
		SetBaseVisited(VISITED_COMMODITIES);
		NN_Inventory_OpenDealer(DEALER_COMMODITIES, nullptr, 0, 0);
		return;
	case HOTSPOT_START_SHIP_DEALER:
		if (!entry->lowered)
		{
			lower_entry(entry);
			return;
		}
		CloseVendor("NN_ShipTrader");
		open_panel(entry);
		return;
	case HOTSPOT_START_EQUIP_DEALER:
		SetBaseVisited(VISITED_EQUIPMENT);
		NN_Inventory_OpenDealer(DEALER_EQUIPMENT, nullptr, 0, 0);
		return;
	case HOTSPOT_MISSION_VENDOR:
		if (!entry->lowered)
		{
			close_vendors();
			reopen_panel();
			lower_entry(entry);
			return;
		}
		CloseVendor("NN_MissionVendor");
		open_panel(entry);
		return;
	case HOTSPOT_NEWS_VENDOR:
		if (!entry->lowered)
		{
			close_vendors();
			reopen_panel();
			lower_entry(entry);
			return;
		}
		CloseVendor("NN_News");
		open_panel(entry);
		return;
	case HOTSPOT_FRONT_DESK:
	case HOTSPOT_MOVE_RIGHT:
	case HOTSPOT_MOVE_LEFT:
		return;
	default:
		if (IsShown("NN_Inventory"))
		{
			KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
		}
		room->activate_buttons(-1, 3, entry->location);
		return;
	}
}

void NavBar::move_to_entry(NavBarEntry* from, NavBarEntry* to)
{
	ToolTip_Hide();
	chosen = to;
	if (to->target != nullptr)
	{
		// The from entry's transition script to the target's state.
		char number[8];
		sprintf(number, "%d,", to->target->stateRead);
		for (int i = 0; i < 4; i++)
		{
			const char* transition = from->target->stateTransitions[i];
			if (transition != nullptr && strstr(transition, number) != nullptr)
			{
				play_script(transition + strlen(number), false, false);
				return;
			}
		}

		RoomObject* room = locationController.get_current_room();
		switch (to->target->behavior)
		{
		case HOTSPOT_START_EQUIP_DEALER:
			NeuroNet_CloseWindow();
			close_vendors();
			room->skippable_move = true;
			if (room->move_camera("Camera_Track_1", CameraDone, reinterpret_cast<uintptr_t>(this), 0))
			{
				Mouse_SetEnabled(false);
				swap_dealer_entries(true);
				return_to_front_desk = true;
				return;
			}
			swap_dealer_entries(true);
			return_to_front_desk = true;
			break;
		case HOTSPOT_START_DEALER:
		case HOTSPOT_START_SHIP_DEALER:
		{
			if (to->target->behavior != HOTSPOT_START_SHIP_DEALER)
			{
				NeuroNet_CloseWindow();
			}
			const char* camera = "Camera_Wide";
			if (!virtual_room.empty() && to->target->behavior == HOTSPOT_START_DEALER)
			{
				camera = "Camera_Trader_Wide";
			}
			room->skippable_move = true;
			if (room->move_camera(camera, CameraDone, reinterpret_cast<uintptr_t>(this), 0))
			{
				Mouse_SetEnabled(false);
				return_to_front_desk = true;
				if (to->target->behavior == HOTSPOT_START_SHIP_DEALER)
				{
					return;
				}
				swap_dealer_entries(true);
				return;
			}
			break;
		}
		case HOTSPOT_FRONT_DESK:
		{
			const char* camera = "Camera_0";
			if (!virtual_room.empty())
			{
				if (_stricmp(virtual_room.c_str(), "Trader") == 0)
				{
					camera = "Camera_Trader_Desk";
				}
				else if (_stricmp(virtual_room.c_str(), "Equipment") == 0)
				{
					camera = "Camera_Equip_Desk";
				}
				else if (_stricmp(virtual_room.c_str(), "ShipDealer") == 0)
				{
					camera = "Camera_Ship_Desk";
				}
			}
			if (IsShown("NN_Dealer") && IsShown("NN_Inventory"))
			{
				KeyMap_SendEvent(USER_INVENTORY_CLOSE, false);
			}
			CloseVendor("NN_ShipTrader");
			room->skippable_move = true;
			room->stop_camera();
			if (room->move_camera(camera, CameraDone, reinterpret_cast<uintptr_t>(this), 0))
			{
				Mouse_SetEnabled(false);
				swap_dealer_entries(false);
				return_to_front_desk = false;
				return;
			}
			break;
		}
		case HOTSPOT_MOVE_RIGHT:
		case HOTSPOT_MOVE_LEFT:
			room->skippable_move = false;
			if (room->next_camera_track(false, CameraDone, reinterpret_cast<uintptr_t>(this), 0, true))
			{
				return;
			}
			break;
		}
	}
	open_entry(chosen);
}

void NavBar::swap_dealer_entries(bool vendor)
{
	NavBarEntry* front_desk = nullptr;
	NavBarEntry* dealer = nullptr;
	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room)
		{
			continue;
		}
		if (entry.kind == HOTSPOT_FRONT_DESK)
		{
			front_desk = &entry;
		}
		else if (entry.kind == HOTSPOT_START_DEALER || entry.kind == HOTSPOT_START_SHIP_DEALER
			|| entry.kind == HOTSPOT_START_EQUIP_DEALER)
		{
			dealer = &entry;
		}
	}
	if (front_desk == nullptr || dealer == nullptr)
	{
		return;
	}

	Vector offset(0.0f, 0.0f, 0.0f);
	if (vendor)
	{
		if (dealer->lowered)
		{
			dealer->lowered = false;
			dealer->button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&dealer->offset), 0);
		}
		front_desk->disabled = false;
		front_desk->button->handle_message(WIN_DISABLE, 0, 0);
		dealer->button->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		front_desk->button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		dealer->disabled = true;
		dealer->button->handle_message(WIN_DISABLE, 1, 0);
	}
	else
	{
		dealer->disabled = false;
		dealer->button->handle_message(WIN_DISABLE, 0, 0);
		front_desk->button->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		dealer->button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		front_desk->disabled = true;
		front_desk->button->handle_message(WIN_DISABLE, 1, 0);
	}
}

void NavBar::play_script(const char* script, bool fade_out, bool letterbox)
{
	if (script_playing)
	{
		return;
	}
	script_playing = true;
	RoomObject* room = locationController.get_current_room();
	ScriptSequence* sequence = scriptSequences.create(room, false);
	sequence->add_script(script);
	sequence->set_binding_method(0);
	sequence->set_letterbox(letterbox);
	sequence->fade_out = fade_out;
	sequence->set_place_entities(true);
	sequence->set_restore_camera(false);
	sequence->set_camera_priority(1);
	sequence->set_callback(CameraDone, reinterpret_cast<uintptr_t>(this), 0);
	sequence->start();
	Mouse_SetEnabled(false);
}

bool NavBar::open_dealer(const char* dealer, CharacterObject* character)
{
	if (_stricmp(virtual_room.c_str(), dealer) == 0)
	{
		return false;
	}
	for (NavBarEntry& entry : entries)
	{
		if (entry.is_room && entry.target != nullptr && entry.target->roomSwitch != nullptr
			&& strcmp(dealer, entry.target->roomSwitch) == 0)
		{
			dealer_character = character;
			dealer_opened = true;
			choose(&entry);
			return true;
		}
	}
	return false;
}

bool NavBar::open_dealer_entry(CharacterObject* character, int kind)
{
	if (dealer_opened)
	{
		return false;
	}
	if (IsShown("NN_Dealer"))
	{
		return true;
	}
	if (kind == VENDOR_EQUIPMENT_DEALER && open_dealer("Equipment", character))
	{
		return true;
	}
	if (kind == VENDOR_TRADER && open_dealer("Trader", character))
	{
		return true;
	}
	if (kind == VENDOR_SHIP_DEALER && open_dealer("ShipDealer", character))
	{
		return true;
	}
	return false;
}

void NavBar::reopen_panel()
{
	for (NavBarEntry& entry : entries)
	{
		if (!entry.is_room && entry.lowered)
		{
			switch (entry.kind)
			{
			case HOTSPOT_NEWS_VENDOR:
			case HOTSPOT_MISSION_VENDOR:
			case HOTSPOT_START_SHIP_DEALER:
			case HOTSPOT_REPAIR:
				open_panel(&entry);
				break;
			}
			return;
		}
	}
}

void NavBar::create_background(float scale, const char* file, const Vector& at)
{
	destroy_background();
	background = create_static("ScaledBackground", file, at, nullptr, Vector(0.0f, 0.0f, 0.0f), false, false,
		false, true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	const INSTANCE_INDEX instance = background->object.get_instance();
	Transform transform;
	transform.translation = DALib::Engine->get_transform(instance).translation;
	transform.scale(scale);
	DALib::Engine->set_transform(instance, transform);
	DALib::Engine->update_instance(instance, 0, 0.0f);
}

void NavBar_Open()
{
	Win3D* window = Win3D_Find("NavBar");
	if (window == nullptr)
	{
		window = Win3D_CreateWindow("NavBar", "NavBar", nullptr, 0);
	}
	if (window != nullptr && window->as_control() != nullptr)
	{
		static_cast<NavBar*>(window->as_control())->open_in_room();
	}
}

void NavBar_Close()
{
	NavBar* bar = static_cast<NavBar*>(Win3D_Find("NavBar"));
	if (bar != nullptr)
	{
		bar->destroy_background();
		DeleteRoomControls();
		bar->on_close();
		delete bar;
	}
}

void NavBar_ShowInventoryItem(int item)
{
	NavBar* bar = FindNavBar();
	if (bar != nullptr)
	{
		bar->ButtonMover::Finish();
		bar->swap_dealer_entries(true);
		bar->return_to_front_desk = true;
		NN_Inventory_OpenShipDealer(item, nullptr, 0);
	}
}

void NavBar_SelectEntry(int kind)
{
	NavBar* bar = FindNavBar();
	if (bar == nullptr || bar->repair_pending)
	{
		return;
	}
	if (bar->ButtonMover::IsActive())
	{
		bar->ButtonMover::Finish();
	}
	for (NavBarEntry& entry : bar->entries)
	{
		if (entry.kind == kind)
		{
			bar->choose(&entry);
			return;
		}
	}
}

void NavBar_ResumePendingEntry(bool notify_vendors)
{
	NavBar* bar = FindNavBar();
	if (bar == nullptr)
	{
		return;
	}
	if (notify_vendors)
	{
		bar->close_vendors();
	}
	bar->reopen_panel();
}

bool NavBar_IsVendorOpen()
{
	if (FindNavBar() == nullptr)
	{
		return false;
	}
	return Win3D_Find("NN_Repair") != nullptr || Win3D_Find("NN_ShipTrader") != nullptr
		|| Win3D_Find("NN_News") != nullptr || Win3D_Find("NN_MissionVendor") != nullptr;
}

bool NavBar_IsAnimating()
{
	NavBar* bar = static_cast<NavBar*>(Win3D_Find("NavBar"));
	if (bar == nullptr)
	{
		return false;
	}
	return bar->ButtonMover::IsActive() || bar->ButtonScaler::IsActive();
}

void NavBar_SetRepairDisabled(bool disable)
{
	NavBar* bar = FindNavBar();
	if (bar != nullptr)
	{
		bar->update_repair_entry(disable);
	}
}

bool NavBar_OpenDealer(CharacterObject* character, int kind)
{
	NavBar* bar = FindNavBar();
	if (bar != nullptr)
	{
		return bar->open_dealer_entry(character, kind);
	}
	return false;
}

void NavBar_RestoreEntries()
{
	NavBar* bar = FindNavBar();
	if (bar != nullptr)
	{
		bar->swap_dealer_entries(false);
	}
}
