#include <math.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

#include <list>

#include <Common/CEScanner.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/INI_Reader.h>
#include <Common/ISpatialPartition.h>
#include <Common/IObjDB.h>
#include <Common/ObjectType.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "Config.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/ModelCache.h"
#include "Interface/MouseRay.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUDItem.h"
#include "space/HUD_Comm.h"
#include "space/HUD_ContactList.h"
#include "space/HUD_Core.h"
#include "space/HUD_Target.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/HUD_Waypoint.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/HUD_ContactList.cpp
 *
 * The HUD's contact list (HUD.ini's [ContactList]): eight rows - an icon of
 * the contact's kind, its range and its name - of the objects around the
 * player's ship, nearest first, with a scroll bar. The filter buttons choose
 * what is listed: the important contacts (hostile ships, the nearby stations
 * and planets, the first waypoint and the first objective), the ships, the
 * solars, the loot, or everything (multiplayer). While the target window
 * shows the formation the list holds the formation's ships instead. The
 * neural net's watched objects are listed too. A row chosen targets its
 * object (or shows its waypoint); the target keys step through the list.
 *
 * The list is made again every three seconds or when something changed; the
 * rows' names are laid out once and kept in the objects' own text blocks.
 */

bool contactListObjectivesChanged = false;
float defaultScannerRange = 2500.0f;

namespace
{
	// What an entry is: the icon (CONTACT_MODELS) and tool tip of its row.
	enum ContactKind
	{
		CONTACT_NONE = -1,
		CONTACT_SHIP = 0,
		CONTACT_PLANET = 1,
		CONTACT_STATION = 2,
		CONTACT_OBJECTIVE = 3,
		CONTACT_WAYPOINT = 4,
		CONTACT_BATTLESHIP = 5,
		CONTACT_JUMP_GATE = 6,
		CONTACT_TRADE_LANE = 7,
		CONTACT_FREIGHTER = 8,
		CONTACT_TRANSPORT = 9,
		CONTACT_NOMAD = 10,
		CONTACT_LOOT = 11,
		CONTACT_WEAPONS_PLATFORM = 12,
		CONTACT_DEPOT = 13,
		CONTACT_PLAYER = 14,
		CONTACT_GROUP_PLAYER = 15,
		CONTACT_KINDS = 16
	};

	// What the list holds (the filter buttons).
	enum ContactFilter
	{
		FILTER_IMPORTANT = 0,
		FILTER_SHIPS = 1,
		FILTER_SOLARS = 2,
		FILTER_LOOT = 3,
		FILTER_ALL = 4
	};

	// GameObject::get_attitude of a hostile object.
	const int ATTITUDE_HOSTILE = -1;

	// The types of the solars listed by their own kinds, those listed as
	// stations, the weapons platforms.
	const unsigned int LISTED_SOLARS = OBJ_MOON | OBJ_PLANET | OBJ_DOCKING_RING | OBJ_GATES | OBJ_TRADELANE_RING |
		OBJ_STATION | OBJ_CAPITAL | OBJ_MINING;
	const unsigned int STATION_TYPES = LISTED_SOLARS & ~(OBJ_MOON | OBJ_PLANET);
	const unsigned int PLATFORM_TYPES = OBJ_SATELLITE | OBJ_WEAPONS_PLATFORM | OBJ_MISSION_SATELLITE;

	// The square of the distance within which the stations, the loot, the
	// trade lanes ... are listed (14000).
	const float NEAR_RANGE = 14000.0f;
	const float NEAR_RANGE_SQUARED = NEAR_RANGE * NEAR_RANGE;

	// How often the list is made again, and how often a trade lane's name.
	const float REFRESH_TIME = 3.0f;
	const float NAME_REFRESH_TIME = 30.0f;

	// The rows.
	const int ROW_COUNT = 8;
	const float ROW_HEIGHT = 0.018f;

	// The names' size, and their width at a screen width of 800 pixels.
	const float NAME_SIZE = 0.16f;
	const float NAME_SCALE = 0.9f;
	const float NAME_WIDTH_800 = 125.0f;

	const char* const CHAT_MODEL = "interface\\HUD\\HUD_chat.3db";

	// The models of the contacts' icons, by kind.
	const char* const CONTACT_MODELS[CONTACT_KINDS] =
	{
		"interface\\HUD\\HUD_contactship.3db",
		"interface\\HUD\\HUD_contactplanet.3db",
		"interface\\HUD\\HUD_contactstation.3db",
		"interface\\HUD\\HUD_contactwaypoint.3db",
		"interface\\HUD\\HUD_contactwaypoint.3db",
		"interface\\HUD\\HUD_contactbattleship.3db",
		"interface\\HUD\\HUD_contactjumpgate.3db",
		"interface\\HUD\\HUD_contacttradelane.3db",
		"interface\\HUD\\HUD_contactfrieghter.3db",
		"interface\\HUD\\HUD_contacttransport.3db",
		"interface\\HUD\\HUD_contactnomad.3db",
		"interface\\HUD\\HUD_contactloot.3db",
		"interface\\HUD\\HUD_contactweaponplat.3db",
		"interface\\HUD\\HUD_contactlootabledepot.3db",
		"interface\\HUD\\HUD_contactotherplayers.3db",
		"interface\\HUD\\HUD_contactgroup.3db"
	};

	// The icons' tool tips, by kind.
	const int CONTACT_TOOL_TIPS[CONTACT_KINDS] =
	{
		1098, 1099, 1100, 1101, 1102, 1134, 1135, 1274, 1282, 1283, 1284, 1312, 1388, 1389, 1550, 1551
	};

	// While the list is made: where the player's ship is (the entries'
	// distances are from there), the id of its target, and whether an entry
	// of the target (or of its waypoint / objective) was made.
	Vector listPosition;
	unsigned int listTargetID = 0;
	bool listTargetFound = false;

	// The first row's entry the rows were last made for (-1: none).
	int lastFirstRow = -1;
}

// An entry of the list.
struct ContactEntry
{
	// An object's entry: its distance from the list's position to its
	// edge (the player's own ship keeps the one given). A waypoint's or an
	// objective's (no object): the distance to its place, to the edge of
	// the object it names; an objective outside the player's system 0.
	// Never below 0.
	ContactEntry(int kind, IObjRW* object, float distance, unsigned int id, int index);

	// The nearer first (the list's sort).
	bool operator<(const ContactEntry& other) const
	{
		return distance < other.distance;
	}

	int kind;
	Watcher<IObjRW> object;
	float distance;
	unsigned int id;				// the object's
	int index;						// the waypoint's / the objective's
	bool watched;					// one of the neural net's watched objects
};

namespace
{
	// The entry is the object's of the id, or its waypoint / objective is
	// where the HUD's waypoint is or (objects) names the object of the id.
	bool EntryIs(const ContactEntry& entry, unsigned int id, bool objects)
	{
		if (entry.object.get() != nullptr && entry.id == id)
			return true;
		if (entry.kind == CONTACT_WAYPOINT)
		{
			if (entry.index < Player_GetWaypointCount())
			{
				PlayerWaypoint* waypoint = Player_GetWaypoint(entry.index);
				if (hudWaypoint->is_at(waypoint->pos))
					return true;
				if (objects && waypoint->object != 0 && waypoint->object == id)
					return true;
			}
		}
		else if (entry.kind == CONTACT_OBJECTIVE)
		{
			if (entry.index < Player_GetObjectiveCount())
			{
				MissionObjective* objective = Player_GetObjective(entry.index);
				Vector position;
				unsigned int system;
				if (objective->get_location(position, system) && hudWaypoint->is_at(position))
					return true;
				GameObject* object = objective->get_object();
				if (objects && object != nullptr && object->get_id() == id)
					return true;
			}
		}
		return false;
	}

	// A nomad's equipped object (its archetype's nomad flag).
	bool IsNomad(CSimple* object)
	{
		CEqObj* eqobj = CEqObj::cast(object);
		return eqobj != nullptr && eqobj->eqobjarch() != nullptr && eqobj->eqobjarch()->nomad;
	}

	// A string resource appended to the name (nothing when there is none).
	void AppendResource(wchar_t* name, unsigned int ids)
	{
		wchar_t text[128];
		if (!LoadResourceString(resourceModule, ids, text, 128))
			text[0] = 0;
		wcscat(name, text);
	}

	// A shown faction's short name appended to the name; false when there was
	// none, or the name is only a space (then cleared).
	bool AppendFaction(wchar_t* name, unsigned int shortName)
	{
		if (!HUD_IsShownFaction(shortName))
			return false;
		AppendResource(name, shortName);
		if (wcslen(name) == 1 && name[0] == L' ')
		{
			name[0] = 0;
			return false;
		}
		return true;
	}

	// The short name of a reputation's faction (0: none).
	unsigned int FactionShortName(int vibe)
	{
		unsigned int affiliation;
		if (Reputation::Vibe::GetAffiliation(vibe, affiliation, false) != 0)
			return 0;
		return Reputation::get_short_name(affiliation);
	}

	// A name's block: its width, the name cut short to the screen's share,
	// the text.
	void SetName(TextBlock* block, wchar_t* name)
	{
		block->set_size(NAME_SIZE, -1.0f);
		IFont* font = block->font;
		TextSize size = font->get_size(name, -1);
		float limit = screenWidth / 800.0f * NAME_WIDTH_800;
		while (size.width > limit)
		{
			int length = static_cast<int>(wcslen(name)) - 1;
			if (length <= 0)
				break;
			name[length] = 0;
			size = font->get_size(name, length);
		}
		block->set_text(name);
	}
}

ContactEntry::ContactEntry(int kind, IObjRW* object, float distance, unsigned int id, int index)
	: kind(kind), object(object), distance(distance), id(id), index(index), watched(false)
{
	if (this->object.get() != nullptr)
	{
		IObjRW* own = this->object.get();
		this->id = own->get_id();
		if (listTargetID == this->id)
			listTargetFound = true;
		if (own != Space_GetPlayer())
		{
			Vector center;
			float radius = own->cobject()->get_physical_radius_r(center);
			this->distance = (center - listPosition).magnitude() - radius;
		}
	}
	else if (kind == CONTACT_WAYPOINT)
	{
		if (index < Player_GetWaypointCount())
		{
			PlayerWaypoint* waypoint = Player_GetWaypoint(index);
			this->distance = (waypoint->pos - listPosition).magnitude();
			if (waypoint->object != 0)
			{
				GameObject* target = ObjDB_FindByID(waypoint->object, OBJDB_ANY);
				if (target != nullptr)
				{
					Vector center;
					float radius = target->cobj->get_physical_radius_r(center);
					this->distance = static_cast<float>(static_cast<int>(this->distance)) - radius;
				}
			}
		}
		else
			this->distance = 0.0f;
		if (!listTargetFound && EntryIs(*this, listTargetID, true))
			listTargetFound = true;
	}
	else if (kind == CONTACT_OBJECTIVE)
	{
		if (!listTargetFound && EntryIs(*this, listTargetID, true))
			listTargetFound = true;
		if (index < Player_GetObjectiveCount())
		{
			MissionObjective* objective = Player_GetObjective(index);
			Vector position;
			unsigned int system;
			if (objective->get_location(position, system) &&
				system == Universe::get_system(Player_GetSystem())->get_id())
			{
				this->distance = (position - listPosition).magnitude();
				GameObject* target = objective->get_object();
				if (target != nullptr)
				{
					Vector center;
					float radius = target->cobj->get_physical_radius_r(center);
					this->distance = static_cast<float>(static_cast<int>(this->distance)) - radius;
				}
			}
			else
				this->distance = 0.0f;
		}
		else
			this->distance = 0.0f;
	}
	if (this->distance < 0.0f)
		this->distance = 0.0f;
}


void ContactList_ShowWaypoint(int index)
{
	if (index < Player_GetWaypointCount())
	{
		PlayerWaypoint* waypoint = Player_GetWaypoint(index);
		if (waypoint->object != 0)
		{
			HUD_TargetObject(waypoint->object, SUBOBJ_ID_NONE);
			return;
		}
		hudWaypoint->set_waypoint(waypoint->pos, true, index, waypoint->number);
	}
}

void ContactList_ShowObjective(int index)
{
	if (index < Player_GetObjectiveCount())
	{
		MissionObjective* objective = Player_GetObjective(index);
		GameObject* object = objective->get_object();
		if (object != nullptr)
		{
			HUD_TargetObject(object->get_id(), SUBOBJ_ID_NONE);
			return;
		}
		Vector position;
		unsigned int system;
		if (objective->get_location(position, system))
			hudWaypoint->set_waypoint(position, false, index, index);
	}
}

bool ContactList_IsWaypointOrObjective(unsigned int id)
{
	if (Player_GetWaypointCount() > 0)
	{
		PlayerWaypoint* waypoint = Player_GetWaypoint(0);
		if (hudWaypoint->is_at(waypoint->pos))
			return true;
		if (waypoint->object != 0 && waypoint->object == id)
			return true;
	}
	if (Player_GetObjectiveCount() > 0)
	{
		MissionObjective* objective = Player_GetObjective(0);
		Vector position;
		unsigned int system;
		if (objective->get_location(position, system) && hudWaypoint->is_at(position))
			return true;
		GameObject* object = objective->get_object();
		if (object != nullptr && object->get_id() == id)
			return true;
	}
	return false;
}

class HUD_ContactList : public HUDItem, public WinControl, public Event::Handler
{
public:
	HUD_ContactList(INI_Reader& ini);

	// HUDItem: shown in the target window's contact list and formation
	// modes.
	void render(ICamera* camera, float dt) override;

	// Event::Handler: the target keys.
	bool handle(int event) override;

	// Win3D / WinControl
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void update_disabled() override;
	void draw() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The entry of the index (nullptr: past the end).
	ContactEntry* get_entry(int index);

	// The kind of an object's entry (CONTACT_NONE: not listed).
	int get_kind(CSimple* object);

	// The entry of the index chosen: its waypoint's / objective's object
	// targeted or its place shown; another object targeted, unless it is
	// the player's ship.
	void choose_entry(int index);

	// A ship of the formation added, by what it is.
	void add_ship(CSimple* simple, IObjRW* object);

	// A solar added by its type (the large objects and the nearby
	// solars); the depots with the loot.
	void add_solar(GameObject* object, CSimple* simple, bool limited, float maxRange);

	// The list made again around the player's ship (not while the game
	// is held).
	void build();

	// The row's icon of the entry's kind (the comm's while its object
	// speaks), its colour (the waypoints', the object's for the player;
	// yellow for the target, blinking under the mouse).
	void set_row_icon(int row, const ContactEntry& entry, GameObject* object);
	void set_row_color(int row, RGBA color, bool active);

	// The objects' name blocks swapped with the rows' own.
	void swap_blocks();

	ButtonIcon* icons[CONTACT_KINDS];			// the icons of CONTACT_MODELS
	ButtonIcon* chatIcon;
	ButtonControl* iconButtons[ROW_COUNT];		// the rows' icons ("ContactListIcon0" ...)
	TextControl* rangeTexts[ROW_COUNT];			// the rows' ranges ("ContactListRangeText0" ...)
	TextControl* nameTexts[ROW_COUNT];			// the rows' names ("ContactListNameText0" ...)
	UIScroll* scroll;							// "ContactListScroll"
	std::list<ContactEntry> entries;
	int firstRow;								// the entry of the first row (the scroll bar's position)
	float refreshTime;							// seconds since the list was made (starts at REFRESH_TIME)
	ButtonControl* importantButton;				// the filter buttons (shown without the formation)
	ButtonControl* shipsButton;
	ButtonControl* solarButton;
	ButtonControl* lootButton;
	ButtonControl* allButton;					// (hidden in single player)
	int filter;									// ContactFilter
	bool changed;								// the list is made again the next frame
	CEScanner* scanner;							// the player's ship's (its radar range)
	int targetMode;								// the target window's mode shown (-1: none)
	TextControl* formationTitle;				// "FormationTitle" (shown with the formation)
	IFont* smallFont;							// "HudSmall"
	IFont* playerNameFont;						// "PlayerName"
	TextBlock* savedBlocks[ROW_COUNT];			// the rows' name blocks: the objects' own swapped in for the draw
	float blinkTime;							// seconds since the trade lanes' names were made again
};

namespace
{
	HUDFACTORY<HUD_ContactList> factory("ContactList");
}

HUD_ContactList::HUD_ContactList(INI_Reader& ini)
{
	HUDItem::name = "ContactList";
	setup(nullptr, 0);
	Win3D::name = "HUD_ContactList";
	type = "HUD_ContactList";
	firstRow = 0;
	refreshTime = REFRESH_TIME;
	filter = FILTER_IMPORTANT;
	changed = false;
	targetMode = -1;
	scanner = nullptr;
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
		scanner = static_cast<CEScanner*>(CShip::cast(player)->equipManager.FindFirst(CEquip::SCANNER_TYPE));
	smallFont = Font::FindFont("HudSmall");
	playerNameFont = Font::FindFont("PlayerName");
	blinkTime = 0.0f;
	contactListObjectivesChanged = false;
}

bool HUD_ContactList::setup(Win3D* parent, MsgArg param)
{
	for (const char* model : CONTACT_MODELS)
		modelCache.load(model, nullptr);

	formationTitle = create_text("FormationTitle", "PageHeader", Vector(-0.189f, 0.043f, 0.0f), nullptr, 0.269f,
		0.015f, 1.7f, 1549, 1, 0, true);
	formationTitle->hide();

	// The rows, ROW_HEIGHT apart: the range, the name, the icon.
	for (int i = 0; i < ROW_COUNT; i++)
	{
		char name[256];
		float y = 0.016f - (i + 1) * ROW_HEIGHT;
		_snprintf(name, sizeof(name), "ContactListRangeText%d", i);
		rangeTexts[i] = create_text(name, "HudSmall", Vector(-0.126f, 0.0075f + y, 0.0f), nullptr, 0.043f, 0.015f,
			NAME_SCALE, 0, 1, 0, false);
		rangeTexts[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		_snprintf(name, sizeof(name), "ContactListNameText%d", i);
		Vector position(-0.107f, 0.015f + y, 0.0f);
		nameTexts[i] = create_text(name, "HudSmall", position, nullptr, NAME_SIZE, ROW_HEIGHT, NAME_SCALE, 0, 0, 0,
			true);
		nameTexts[i]->homePosition = position;
		nameTexts[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		nameTexts[i]->set_max_lines(1);
	}
	for (int i = 0; i < ROW_COUNT; i++)
	{
		char name[256];
		_snprintf(name, sizeof(name), "ContactListIcon%d", i);
		iconButtons[i] = create_button_control(name, "Interface\\hud\\HUD_contactwaypoint.3db", nullptr,
			"ui_select_item", nullptr, Vector(-0.17f, 0.019f - (i + 1) * ROW_HEIGHT, 0.0f), nullptr,
			Vector(0.006f, 0.006f, 0.0f), false, true, false, false, 1, 0, 0);
	}

	const Vector buttonSize(0.014f, 0.014f, 0.0f);
	importantButton = create_button_control("ImportantFilterButton", "interface\\HUD\\HUD_contactimportant.3db",
		nullptr, "ui_filter_select", nullptr, Vector(-0.128f, 0.024f, 0.0f), nullptr, buttonSize, false, true,
		false, false, 1571, 0, 0);
	shipsButton = create_button_control("ShipsFilterButton", "interface\\HUD\\HUD_contactship.3db", nullptr,
		"ui_filter_select", nullptr, Vector(-0.094f, 0.024f, 0.0f), nullptr, buttonSize, false, true, false, false,
		1276, 0, 0);
	solarButton = create_button_control("SolarFilterButton", "interface\\HUD\\HUD_contactstation.3db", nullptr,
		"ui_filter_select", nullptr, Vector(-0.06f, 0.024f, 0.0f), nullptr, buttonSize, false, true, false, false,
		1277, 0, 0);
	lootButton = create_button_control("LootFilterButton", "interface\\HUD\\HUD_contactloot.3db", nullptr,
		"ui_filter_select", nullptr, Vector(-0.026f, 0.024f, 0.0f), nullptr, buttonSize, false, true, false, false,
		1312, 0, 0);
	allButton = create_button_control("AllFilterButton", "interface\\HUD\\HUD_contactall.3db", nullptr,
		"ui_filter_select", nullptr, Vector(0.008f, 0.024f, 0.0f), nullptr, buttonSize, false, true, false, false,
		1572, 0, 0);
	allButton->handle_message(WIN_HIDE, SinglePlayer(), 0);

	scroll = create_scroll("ContactListScroll", Vector(-0.267f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 8, false);

	set_offset(Vector(-0.323f, -0.241f, -1.0f));
	move_to(transform.translation);
	set_hidden(true);

	add(USER_NEXT_TARGET);
	add(USER_PREV_TARGET);

	for (int i = 0; i < CONTACT_KINDS; i++)
		icons[i] = ButtonControl_FindIcon(CONTACT_MODELS[i]);
	chatIcon = ButtonControl_FindIcon(CHAT_MODEL);

	return WinControl::setup(parent, param);
}

int HUD_ContactList::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_CLICKED:
	{
		if (NeuroNet_IsUnavailable())
			break;
		struct FilterButton
		{
			ButtonControl* button;
			int filter;
		};
		const FilterButton filters[] =
		{
			{ importantButton, FILTER_IMPORTANT },
			{ shipsButton, FILTER_SHIPS },
			{ solarButton, FILTER_SOLARS },
			{ allButton, FILTER_ALL },
			{ lootButton, FILTER_LOOT }
		};
		for (const FilterButton& entry : filters)
		{
			if (arg1 == reinterpret_cast<MsgArg>(entry.button))
			{
				filter = entry.filter;
				changed = true;
				return 1;
			}
		}
		for (int i = 0; i < ROW_COUNT; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(iconButtons[i]) ||
				arg1 == reinterpret_cast<MsgArg>(rangeTexts[i]) ||
				arg1 == reinterpret_cast<MsgArg>(nameTexts[i]))
			{
				choose_entry(firstRow + i);
				InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
				return 1;
			}
		}
		break;
	}

	case WIN_DOUBLE_CLICKED:
		// A row double-clicked: its entry chosen and the target window
		// switched to the target.
		for (int i = 0; i < ROW_COUNT; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(iconButtons[i]) ||
				arg1 == reinterpret_cast<MsgArg>(rangeTexts[i]) ||
				arg1 == reinterpret_cast<MsgArg>(nameTexts[i]))
			{
				choose_entry(firstRow + i);
				hudTarget->set_mode(TARGET_MODE_TARGET);
				InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
				return 1;
			}
		}
		break;

	case SCROLL_CHANGED:
		if (!NeuroNet_IsUnavailable() && arg1 == reinterpret_cast<MsgArg>(scroll))
			firstRow = static_cast<int>(arg2);
		break;
	}
	return 0;
}

ContactEntry* HUD_ContactList::get_entry(int index)
{
	for (ContactEntry& entry : entries)
	{
		if (index-- == 0)
			return &entry;
	}
	return nullptr;
}

void HUD_ContactList::choose_entry(int index)
{
	int count = static_cast<int>(entries.size());
	if (count <= 0 || index >= count)
		return;
	ContactEntry* chosen = get_entry(index);
	if (chosen == nullptr)
		return;
	if (chosen->kind == CONTACT_WAYPOINT)
		ContactList_ShowWaypoint(chosen->index);
	else if (chosen->kind == CONTACT_OBJECTIVE)
		ContactList_ShowObjective(chosen->index);
	else
	{
		GameObject* player = Space_GetPlayer();
		if (player != nullptr && chosen->id == player->get_id())
			return;
		HUD_TargetObject(chosen->id, SUBOBJ_ID_NONE);
	}
}

void HUD_ContactList::render(ICamera* camera, float dt)
{
	int mode = hudTarget->get_mode(false);
	if (mode != TARGET_MODE_CONTACT_LIST && mode != TARGET_MODE_FORMATION)
	{
		targetMode = -1;
		hide();
		return;
	}
	show();
	if (mode == targetMode)
		return;

	// The mode changed: the filter buttons without the formation, its
	// title with it.
	targetMode = mode;
	changed = true;
	if (mode == TARGET_MODE_FORMATION)
	{
		importantButton->hide();
		shipsButton->hide();
		solarButton->hide();
		allButton->hide();
		lootButton->hide();
		formationTitle->show();
	}
	else
	{
		importantButton->show();
		shipsButton->show();
		solarButton->show();
		lootButton->show();
		allButton->show();
		formationTitle->hide();
	}
}

void HUD_ContactList::add_ship(CSimple* simple, IObjRW* object)
{
	unsigned int type = simple->type;
	if (object == nullptr)
		return;
	CShip* ship = static_cast<CShip*>(simple);
	if (ship->is_player())
	{
		if (ship->groupID != 0)
		{
			GameObject* own = Space_GetPlayer();
			if (own != nullptr && CShip::cast(own)->groupID == ship->groupID)
			{
				entries.push_back(ContactEntry(CONTACT_GROUP_PLAYER, object, 0.0f, 0, 0));
				return;
			}
		}
		entries.push_back(ContactEntry(CONTACT_PLAYER, object, 0.0f, 0, 0));
	}
	else if (type & (OBJ_FREIGHTER | OBJ_MINING))
		entries.push_back(ContactEntry(CONTACT_FREIGHTER, object, 0.0f, 0, 0));
	else if (IsNomad(simple))
		entries.push_back(ContactEntry(CONTACT_NOMAD, object, 0.0f, 0, 0));
	else if (type & OBJ_TRANSPORT)
		entries.push_back(ContactEntry(CONTACT_TRANSPORT, object, 0.0f, 0, 0));
	else if (type & OBJ_CAPITAL)
		entries.push_back(ContactEntry(CONTACT_BATTLESHIP, object, 0.0f, 0, 0));
	else
		entries.push_back(ContactEntry(CONTACT_SHIP, object, 0.0f, 0, 0));
}

void HUD_ContactList::add_solar(GameObject* object, CSimple* simple, bool limited, float maxRange)
{
	const Vector& position = listPosition;

	// With a short scanner range only what is within it, at the edge.
	if (limited)
	{
		Vector center;
		float radius = object->cobj->get_physical_radius_r(center);
		if (static_cast<float>(fabs((center - position).magnitude() - radius)) > maxRange)
			return;
	}

	// The important filter lists a hostile one nearby.
	bool hostile = static_cast<int>(object->get_attitude()) == ATTITUDE_HOSTILE;
	bool close = hostile && filter == FILTER_IMPORTANT &&
		(simple->get_position() - position).magnitude_squared() < NEAR_RANGE_SQUARED;

	bool solars = filter == FILTER_SOLARS || filter == FILTER_ALL || close;
	unsigned int type = simple->get_type();
	if (type & LISTED_SOLARS)
	{
		if (HUD_IsUnvisitedSolar(simple))
			return;
		if (type & OBJ_TRADELANE_RING)
		{
			if (!((simple->get_position() - position).magnitude_squared() < NEAR_RANGE_SQUARED))
				return;
			if (solars)
				entries.push_back(ContactEntry(CONTACT_TRADE_LANE, object, 0.0f, 0, 0));
		}
		else if (type & (OBJ_MOON | OBJ_PLANET))
		{
			if (solars)
				entries.push_back(ContactEntry(CONTACT_PLANET, object, 0.0f, 0, 0));
		}
		else if (!(type & OBJ_CAPITAL))
		{
			if (type & OBJ_GATES)
			{
				if (solars)
					entries.push_back(ContactEntry(CONTACT_JUMP_GATE, object, 0.0f, 0, 0));
			}
			else if (solars)
				entries.push_back(ContactEntry(CONTACT_STATION, object, 0.0f, 0, 0));
		}
	}
	else
	{
		if (!((simple->get_position() - position).magnitude_squared() < NEAR_RANGE_SQUARED))
			return;
		if (IsNomad(simple) && filter != FILTER_LOOT)
		{
			if (hostile || filter == FILTER_SOLARS || filter == FILTER_ALL)
				entries.push_back(ContactEntry(CONTACT_NOMAD, object, 0.0f, 0, 0));
		}
		else if (type & PLATFORM_TYPES)
		{
			if (HUD_IsUnvisitedSolar(simple))
				return;
			if (solars)
				entries.push_back(ContactEntry(CONTACT_WEAPONS_PLATFORM, object, 0.0f, 0, 0));
		}
		else if (type & OBJ_DESTROYABLE_DEPOT)
		{
			if (HUD_IsUnvisitedSolar(simple))
				return;
			if (filter == FILTER_LOOT || filter == FILTER_ALL || close)
				entries.push_back(ContactEntry(CONTACT_DEPOT, object, 0.0f, 0, 0));
		}
	}
}

void HUD_ContactList::build()
{
	if (Timing_IsGameSuspended())
		return;
	entries.clear();
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	CShip* ship = CShip::cast(player);
	if (ship == nullptr)
		return;
	Vector position = player->get_position();
	listPosition = position;
	listTargetID = 0;
	listTargetFound = false;

	// The important contacts and everything: the target is marked, the
	// first objective's object listed only as the objective.
	unsigned int objectiveID = 0;
	if (filter == FILTER_IMPORTANT || filter == FILTER_ALL)
	{
		IObjRW* target = ship->get_target();
		if (target != nullptr)
			listTargetID = CSimple::cast(const_cast<CObject*>(target->cobject()))->get_id();
		if (Player_GetObjectiveCount() > 0)
		{
			MissionObjective* objective = Player_GetObjective(0);
			if (objective != nullptr)
			{
				GameObject* object = objective->get_object();
				if (object != nullptr)
					objectiveID = object->get_id();
			}
		}
	}

	// The scanner's range; below the default one the solars and the loot
	// count only within it.
	float range = defaultScannerRange;
	if (scanner != nullptr)
		range = scanner->GetRadarRange();
	bool limited = false;
	float maxRange = 1e30f;
	if (range < defaultScannerRange)
	{
		maxRange = range;
		limited = true;
	}
	float rangeSquared = range * range;

	if (hudTarget->get_mode(false) == TARGET_MODE_FORMATION)
	{
		// The formation: single player the leader and its followers,
		// multiplayer the player's formation (when it has one).
		if (SinglePlayer())
		{
			IObjRW* leader = ship->formationLeader.get();
			CShip* leaderShip = leader != nullptr ? CShip::cast(const_cast<CObject*>(leader->cobject())) : nullptr;
			if (leaderShip != nullptr)
			{
				add_ship(leaderShip, ObjDB_FindByID(leader->get_id(), OBJDB_SHIP));
				int count = static_cast<int>(leaderShip->formationFollowers.size());
				for (int i = 0; i < count; i++)
				{
					IObjRW* follower = leaderShip->formationFollowers[i].get();
					if (follower == nullptr)
						continue;
					GameObject* object = ObjDB_FindByID(follower->get_id(), OBJDB_SHIP);
					if (object == nullptr)
						continue;
					CShip* followerShip = CShip::cast(object);
					if (followerShip != nullptr)
						add_ship(followerShip, object);
				}
			}
		}
		else
		{
			int count = Player_GetFormationCount();
			if (ship->formationLeader.get() != nullptr ||
				(count != 0 && Player_GetFormationShip(0) == ship->get_id()))
			{
				for (int i = 0; i < count; i++)
				{
					unsigned int id = Player_GetFormationShip(i);
					if (id == 0)
						continue;
					GameObject* object = ObjDB_FindByID(id, OBJDB_SHIP);
					if (object == nullptr)
						continue;
					CShip* member = CShip::cast(object);
					if (member != nullptr)
						add_ship(member, object);
				}
			}
		}
	}
	else
	{
		// The ships within the scanner's range, the players' anywhere (not
		// cloaked, not the objective's); the others only when hostile or
		// with the ships' filter.
		if (filter == FILTER_IMPORTANT || filter == FILTER_SHIPS || filter == FILTER_ALL)
		{
			for (GameObject* object = ObjDB_First(OBJDB_SHIP); object != nullptr; object = object->next)
			{
				CShip* other = CShip::cast(object);
				if (other == nullptr || other->is_cloaked() || other->get_id() == objectiveID)
					continue;
				Vector delta = other->get_position() - position;
				if (object == player || !(delta.magnitude_squared() < rangeSquared || other->is_player()))
					continue;
				bool hostile = static_cast<int>(object->get_attitude()) == ATTITUDE_HOSTILE;
				if (!other->is_player())
				{
					unsigned int affiliation;
					if (Reputation::Vibe::GetAffiliation(other->get_vibe(), affiliation, false) != 0 ||
						affiliation == static_cast<unsigned int>(-1))
						continue;
				}
				unsigned int type = other->get_type();
				if (other->is_player())
				{
					if (filter != FILTER_IMPORTANT && filter != FILTER_ALL)
						continue;
					if (other->groupID != 0 && ship->groupID == other->groupID)
						entries.push_back(ContactEntry(CONTACT_GROUP_PLAYER, object, 0.0f, 0, 0));
					else
						entries.push_back(ContactEntry(CONTACT_PLAYER, object, 0.0f, 0, 0));
					continue;
				}
				int kind = CONTACT_SHIP;
				if (type & (OBJ_FREIGHTER | OBJ_MINING))
					kind = CONTACT_FREIGHTER;
				else if (type & OBJ_TRANSPORT)
					kind = CONTACT_TRANSPORT;
				else if (type & OBJ_CAPITAL)
					kind = CONTACT_BATTLESHIP;
				else if (IsNomad(other))
					kind = CONTACT_NOMAD;
				if (hostile || filter == FILTER_SHIPS || filter == FILTER_ALL)
					entries.push_back(ContactEntry(kind, object, 0.0f, 0, 0));
			}
		}

		// The loot near by (or within a short scanner range).
		if (filter == FILTER_LOOT || filter == FILTER_ALL)
		{
			for (GameObject* object = ObjDB_First(OBJDB_LOOT); object != nullptr; object = object->next)
			{
				if (object->get_id() == objectiveID)
					continue;
				if (limited)
				{
					Vector center;
					float radius = object->cobj->get_physical_radius_r(center);
					if (static_cast<float>(fabs((center - position).magnitude() - radius)) > maxRange)
						continue;
				}
				else if ((object->get_position() - position).magnitude_squared() > NEAR_RANGE_SQUARED)
					continue;
				entries.push_back(ContactEntry(CONTACT_LOOT, object, 0.0f, 0, 0));
			}
		}

		// The solars: the large ones, then the others near by. Neither the
		// cloaked ones nor the parts of other solars.
		if (filter == FILTER_IMPORTANT || filter == FILTER_SOLARS || filter == FILTER_ALL || filter == FILTER_LOOT)
		{
			ObjDB_LargeObjects large;
			for (GameObject* object = large.first(); object != nullptr; object = large.next())
			{
				CEqObj* eqobj = CEqObj::cast(object);
				if (eqobj != nullptr && eqobj->get_cloak_percentage() >= 1.0f)
					continue;
				CSolar* solar = CSolar::cast(object);
				if (solar != nullptr && !solar->GetParentNickname().IsEmpty())
					continue;
				if (object->get_id() == objectiveID)
					continue;
				add_solar(object, eqobj, limited, maxRange);
			}

			ISpatialPartition* spatial = clientObjDB->get_spatial(OBJ_SOLARS);
			ISpatialPartition::Result<0x800> found;
			if (spatial->query(ISpatialPartition::Sphere(position, NEAR_RANGE), found) > 0)
			{
				for (unsigned int i = 0; i < found.size(); i++)
				{
					GameObject* object = static_cast<GameObject*>(found[i]);
					if (ObjDB_IsLarge(object) || object->get_id() == objectiveID)
						continue;
					CEqObj* eqobj = CEqObj::cast(object);
					if (eqobj != nullptr && eqobj->get_cloak_percentage() >= 1.0f)
						continue;
					CSimple* simple = CSimple::cast(object);
					if (simple == nullptr)
						continue;
					CSolar* solar = CSolar::cast(object);
					if (solar != nullptr && !solar->GetParentNickname().IsEmpty())
						continue;
					add_solar(object, simple, limited, maxRange);
				}
			}
		}

		// The first waypoint in the player's system and the first
		// objective (when its object or its location is here).
		if (filter == FILTER_IMPORTANT || filter == FILTER_ALL)
		{
			int count = Player_GetWaypointCount();
			for (int i = 0; i < count; i++)
			{
				PlayerWaypoint* waypoint = Player_GetWaypoint(i);
				if (waypoint != nullptr && waypoint->system == Player_GetSystem())
				{
					entries.push_back(ContactEntry(CONTACT_WAYPOINT, nullptr, 0.0f, 0, i));
					break;
				}
			}
			int objectives = Player_GetObjectiveCount();
			if (objectives > 1)
				objectives = 1;
			const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
			for (int i = 0; i < objectives; i++)
			{
				MissionObjective* objective = Player_GetObjective(i);
				Vector where;
				unsigned int whereSystem;
				if (objective->get_object() != nullptr ||
					(objective->get_location(where, whereSystem) && whereSystem == system->get_id()))
					entries.push_back(ContactEntry(CONTACT_OBJECTIVE, nullptr, 0.0f, 0, i));
			}
		}
	}

	// The neural net's watched objects of the filter's kinds, marked (the
	// ones gone are dropped from its list).
	bool gone = false;
	for (WatchedObject& watchedObject : watchedObjects)
	{
		Simple* watched = watchedObject.get();
		if (watched == nullptr)
		{
			gone = true;
			continue;
		}
		CSimple* simple = CSimple::cast(watched);
		if (simple == nullptr || simple->get_id() == objectiveID)
			continue;
		int kind = get_kind(simple);
		if (kind == CONTACT_NONE)
			continue;
		if (filter == FILTER_LOOT)
		{
			if (kind != CONTACT_LOOT)
				continue;
		}
		else if (filter == FILTER_SHIPS)
		{
			if (kind != CONTACT_SHIP && kind != CONTACT_BATTLESHIP && kind != CONTACT_FREIGHTER &&
				kind != CONTACT_TRANSPORT && kind != CONTACT_NOMAD)
				continue;
		}
		else if (filter == FILTER_SOLARS)
		{
			if (kind != CONTACT_PLANET && kind != CONTACT_STATION && kind != CONTACT_JUMP_GATE &&
				kind != CONTACT_TRADE_LANE && kind != CONTACT_WEAPONS_PLATFORM && kind != CONTACT_DEPOT)
				continue;
		}
		IObjRW* object = watched;
		bool listed = false;
		for (ContactEntry& entry : entries)
		{
			if (entry.object.get() == object)
			{
				entry.watched = true;
				listed = true;
				break;
			}
		}
		if (!listed)
		{
			entries.push_back(ContactEntry(kind, object, 0.0f, 0, 0));
			entries.back().watched = true;
		}
	}
	if (gone)
		NeuroNet_Unwatch(nullptr);

	// The target, when it is not listed yet.
	if (hudTarget->get_mode(false) != TARGET_MODE_FORMATION && (filter == FILTER_IMPORTANT || filter == FILTER_ALL))
	{
		IObjRW* target = ship->get_target();
		if (target != nullptr && !listTargetFound)
		{
			CSimple* simple = CSimple::cast(const_cast<CObject*>(target->cobject()));
			int kind = get_kind(simple);
			if (kind != CONTACT_NONE)
			{
				GameObject* object = ObjDB_FindByID(simple->get_id(), OBJDB_ANY);
				if (object != nullptr)
					entries.push_back(ContactEntry(kind, object, 0.0f, 0, 0));
			}
		}
	}
	if (hudTarget->get_mode(false) != TARGET_MODE_FORMATION)
		entries.sort();
}

void HUD_ContactList::set_row_icon(int row, const ContactEntry& entry, GameObject* object)
{
	const char* model = CONTACT_MODELS[entry.kind];
	ButtonIcon* icon = icons[entry.kind];
	if (object != nullptr && HUD_Comm_IsSpeaker(object->get_id()))
	{
		model = CHAT_MODEL;
		icon = chatIcon;
	}
	char current[256];
	iconButtons[row]->handle_message(WIN_GET_MODEL_FILE, reinterpret_cast<MsgArg>(current), sizeof(current));
	if (strcmp(current, model) != 0)
	{
		iconButtons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(model), 0);
		iconButtons[row]->icon = icon;
	}
}

void HUD_ContactList::set_row_color(int row, RGBA color, bool active)
{
	if (active)
		color = colorYellow;
	else
	{
		Vector direction;
		PixelDirection(direction);
		if ((iconButtons[row]->hit_test(direction) || rangeTexts[row]->hit_test(direction) ||
			nameTexts[row]->hit_test(direction)) && !NeuroNet_IsUnavailable())
			color = BlinkColor(color);
	}
	iconButtons[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
	rangeTexts[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
	nameTexts[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
}

void HUD_ContactList::swap_blocks()
{
	for (int i = 0; i < ROW_COUNT; i++)
	{
		TextBlock* block = savedBlocks[i];
		if (block != nullptr)
		{
			TextControl* text = nameTexts[i];
			savedBlocks[i] = text->get_block();
			text->set_block(block);
		}
	}
}

void HUD_ContactList::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_HUD) || !Mouse_IsEnabled() ||
		Space_GetPlayer() == nullptr || Letterbox_IsOn())
		return;
	if (contactListObjectivesChanged)
	{
		changed = true;
		contactListObjectivesChanged = false;
	}
	blinkTime += static_cast<float>(Timing_GetDelta());
	memset(savedBlocks, 0, sizeof(savedBlocks));
	importantButton->handle_message(WIN_SET_SELECTED, filter == FILTER_IMPORTANT, 0);
	shipsButton->handle_message(WIN_SET_SELECTED, filter == FILTER_SHIPS, 0);
	solarButton->handle_message(WIN_SET_SELECTED, filter == FILTER_SOLARS, 0);
	allButton->handle_message(WIN_SET_SELECTED, filter == FILTER_ALL, 0);
	lootButton->handle_message(WIN_SET_SELECTED, filter == FILTER_LOOT, 0);

	bool rebuilt = false;
	refreshTime += static_cast<float>(Timing_GetDelta());
	if (refreshTime >= REFRESH_TIME || changed)
	{
		refreshTime -= REFRESH_TIME;
		if (refreshTime < 0.0f)
			refreshTime = 0.0f;
		build();
		changed = false;
		rebuilt = true;
	}

	unsigned int target = 0;
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		CShip* ship = CShip::cast(player);
		if (ship != nullptr)
		{
			IObjRW* object = ship->get_target();
			if (object != nullptr)
				target = object->get_id();
		}
	}

	// The first row's entry kept within the list.
	unsigned int last = 0;
	if (entries.size() > ROW_COUNT)
		last = static_cast<unsigned int>(entries.size()) - ROW_COUNT;
	if (static_cast<unsigned int>(firstRow) > last)
		firstRow = last;
	std::list<ContactEntry>::iterator it = entries.begin();
	for (int i = 0; i != firstRow && it != entries.end(); i++)
		++it;
	int row = 0;

	if (lastFirstRow == firstRow && !rebuilt)
	{
		// The same rows: only their icons and colours. An entry whose
		// object went away (or whose faction did) asks for the list again.
		while (it != entries.end())
		{
			ContactEntry& entry = *it;
			GameObject* object = static_cast<GameObject*>(entry.object.get());
			if (object == nullptr && entry.kind != CONTACT_WAYPOINT && entry.kind != CONTACT_OBJECTIVE)
			{
				changed = true;
				++it;
				continue;
			}
			if (object != nullptr && object->text_valid())
				savedBlocks[row] = object->get_text();
			bool active = EntryIs(entry, target, filter != FILTER_ALL);
			set_row_icon(row, entry, object);
			RGBA color = colorLightBlue;
			if (entry.kind == CONTACT_WAYPOINT || entry.kind == CONTACT_OBJECTIVE)
				color = waypointColor;
			else
			{
				color = NeuroNet_GetObjectColor(player, object);
				if (color.r == colorWhite.r && color.g == colorWhite.g && color.b == colorWhite.b)
				{
					CShip* ship = CShip::cast(object);
					if (ship != nullptr && !ship->player)
					{
						unsigned int affiliation;
						if (Reputation::Vibe::GetAffiliation(ship->vibe, affiliation, false) != 0 ||
							affiliation == static_cast<unsigned int>(-1))
						{
							changed = true;
							++it;
							continue;
						}
					}
				}
			}
			set_row_color(row, color, active);
			if (++row >= ROW_COUNT)
				break;
			++it;
		}
		swap_blocks();
		WinControl::draw();
		swap_blocks();
		post_draw();
		return;
	}

	// The rows made again: range, name, icon, colour and tool tip.
	lastFirstRow = firstRow;
	bool blink = false;
	if (blinkTime > NAME_REFRESH_TIME)
	{
		blinkTime = 0.0f;
		blink = true;
	}
	while (it != entries.end())
	{
		iconButtons[row]->show();
		rangeTexts[row]->show();
		nameTexts[row]->show();
		ContactEntry& entry = *it;
		GameObject* object = static_cast<GameObject*>(entry.object.get());
		if (object == nullptr && entry.kind != CONTACT_WAYPOINT && entry.kind != CONTACT_OBJECTIVE)
		{
			changed = true;
			++it;
			continue;
		}

		// The range: metres, x.yK, xK; 974 (far) from 99999 on.
		int range = static_cast<int>(entry.distance);
		if (range < 2000)
			rangeTexts[row]->set_text_ascii(TempStr("%d", range));
		else if (range < 10000)
			rangeTexts[row]->set_text_ascii(TempStr("%d.%dK", range / 1000, range % 1000 / 100));
		else if (range < 99999)
			rangeTexts[row]->set_text_ascii(TempStr("%dK", range / 1000));
		else
			rangeTexts[row]->handle_message(TEXT_SET_IDS, 974, 0);

		// The name: a waypoint's or objective's, or the object's own block
		// (a trade lane's made again every NAME_REFRESH_TIME seconds), or
		// made and kept in the object's block. An unvisited solar's type
		// name is the row's own text (the name follows once visited).
		wchar_t name[256];
		name[0] = 0;
		bool found = false;
		if (object == nullptr)
		{
			if (entry.kind == CONTACT_WAYPOINT)
			{
				if (entry.index < Player_GetWaypointCount())
				{
					PlayerWaypoint* waypoint = Player_GetWaypoint(entry.index);
					wchar_t format[64];
					LoadResourceString(resourceModule, 1092, format, 64);
					swprintf(name, 256, format, waypoint->number);
				}
				else
					LoadResourceString(resourceModule, IDS_WAYPOINT, name, 255);
			}
			else
				LoadResourceString(resourceModule, 1091, name, 255);
			found = true;
		}
		else if (object->text_valid() && !(blink && entry.kind == CONTACT_TRADE_LANE))
			savedBlocks[row] = object->get_text();
		else
		{
			CShip* ship = CShip::cast(object);
			if (ship != nullptr)
			{
				CSimple* simple = CSimple::cast(object);
				if (ship->player || entry.watched)
				{
					// A player, or a watched ship: [faction - ] the name.
					if (entry.watched && AppendFaction(name, FactionShortName(ship->vibe)))
					{
						found = true;
						wcscat(name, L" - ");
					}
					if (player == nullptr || entry.id != player->get_id())
					{
						FmtStr first;
						FmtStr second;
						const unsigned short* text;
						if (Reputation::Vibe::GetName(ship->vibe, first, second, text) == 0)
						{
							wcscat(name, reinterpret_cast<const wchar_t*>(text));
							found = true;
						}
					}
					else
					{
						wcscat(name, reinterpret_cast<const wchar_t*>(playerName));
						found = true;
					}
				}
				else
				{
					// Another ship: [faction - ] the pilot's name, or
					// [faction - ] the ship's name.
					unsigned int shortName = FactionShortName(ship->vibe);
					FmtStr first;
					FmtStr second;
					const unsigned short* text;
					if (Reputation::Vibe::GetName(ship->vibe, first, second, text) == 0 && first.strid == 0 &&
						second.strid != 0)
					{
						if (HUD_IsShownFaction(shortName))
						{
							AppendResource(name, shortName);
							wcscat(name, L" - ");
						}
						wchar_t pilot[256];
						second.sprintf(reinterpret_cast<unsigned short*>(pilot), 255);
						wcscat(name, pilot);
						found = true;
					}
					else
					{
						found = AppendFaction(name, shortName);
						if (simple != nullptr)
						{
							if (found)
								wcscat(name, L" - ");
							AppendResource(name, Ship_GetObjectName(simple));
							found = true;
						}
					}
				}
				if (found)
				{
					object->set_text_valid(true);
					TextBlock* block = object->get_text();
					block->set_font(ship->player ? playerNameFont : smallFont);
					SetName(block, name);
					savedBlocks[row] = block;
				}
			}
			if (!found)
			{
				// The ships without a name are not shown.
				if (entry.kind == CONTACT_SHIP || entry.kind == CONTACT_FREIGHTER || entry.kind == CONTACT_TRANSPORT)
				{
					++it;
					continue;
				}
				CSimple* simple = CSimple::cast(object);
				if (simple != nullptr)
				{
					if (entry.kind == CONTACT_NOMAD && (simple->type & OBJ_SHIPS))
					{
						++it;
						continue;
					}
					if (HUD_IsUnvisitedSolar(simple))
						AppendResource(name, HUD_GetTypeName(simple));
					else
					{
						WString text;
						if ((simple->type & OBJ_TRADELANE_RING) &&
							HUD_Targetable_Objects_GetText(simple, text, 1, false))
							wcscpy(name, text.str);
						else
							AppendResource(name, Ship_GetObjectName(simple));
						object->set_text_valid(true);
						TextBlock* block = object->get_text();
						block->set_font(smallFont);
						SetName(block, name);
						savedBlocks[row] = block;
					}
					found = true;
				}
			}
		}
		if (!found)
			wcscat(name, L"???");

		// The players' names a little lower, in their own font.
		TextControl* text = nameTexts[row];
		bool players = entry.kind == CONTACT_PLAYER || entry.kind == CONTACT_GROUP_PLAYER;
		if (savedBlocks[row] == nullptr)
			text->set_font(players ? playerNameFont : smallFont);
		text->offset = text->homePosition;
		if (players)
			text->offset.y -= 0.004;
		text->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&text->offset), 0);
		if (savedBlocks[row] == nullptr)
			text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(name), 0);

		bool active = EntryIs(entry, target, filter != FILTER_ALL);
		set_row_icon(row, entry, object);
		RGBA color = colorLightBlue;
		if (entry.kind == CONTACT_WAYPOINT || entry.kind == CONTACT_OBJECTIVE)
			color = waypointColor;
		else
			color = NeuroNet_GetObjectColor(player, object);
		set_row_color(row, color, active);
		iconButtons[row]->handle_message(WIN_SET_TOOLTIP, CONTACT_TOOL_TIPS[entry.kind], 0);
		if (++row >= ROW_COUNT)
			break;
		++it;
	}
	for (; row < ROW_COUNT; row++)
	{
		rangeTexts[row]->hide();
		nameTexts[row]->hide();
		iconButtons[row]->hide();
	}
	scroll->handle_message(SCROLL_SET_RANGE, 0, static_cast<unsigned int>(entries.size()) - 1);
	swap_blocks();
	WinControl::draw();
	swap_blocks();
	post_draw();
}

void HUD_ContactList::update()
{
	if (!NeuroNet_IsUnavailable())
		Win3D::update();
}

void HUD_ContactList::update_disabled()
{
	int mode = hudTarget->get_mode(false);
	if ((mode == TARGET_MODE_CONTACT_LIST || mode == TARGET_MODE_FORMATION) && Mouse_IsEnabled() &&
		Space_GetPlayer() != nullptr && !Letterbox_IsOn())
		set_hidden(false);
	Win3D::update_disabled();
}

bool HUD_ContactList::handle(int event)
{
	if (NeuroNet_IsUnavailable())
		return false;
	GameObject* player = Space_GetPlayer();
	CShip* ship = nullptr;
	if (player != nullptr && player->kind == OBJDB_SHIP)
		ship = CShip::cast(player);
	if (ship == nullptr)
		return false;
	int count = static_cast<int>(entries.size());
	if (count == 0)
		return false;

	// From the target's entry the next / the previous one, around the
	// list and past the player's own ship; the first entry when the
	// target has none.
	IObjRW* target = ship->get_target();
	if (target != nullptr)
	{
		unsigned int id = target->get_id();
		int index = 0;
		for (auto it = entries.begin(); it != entries.end(); ++it, index++)
		{
			if (!EntryIs(*it, id, true))
				continue;
			if (event == USER_NEXT_TARGET)
			{
				if (++index >= count)
					index = 0;
				if (get_entry(index)->id == player->get_id() && ++index >= count)
					index = 0;
			}
			else if (event == USER_PREV_TARGET)
			{
				if (--index < 0)
					index = count - 1;
				if (get_entry(index)->id == player->get_id() && --index < 0)
					index = count - 1;
			}
			else
				return false;
			choose_entry(index);
			return true;
		}
	}
	choose_entry(0);
	return true;
}

int HUD_ContactList::get_kind(CSimple* object)
{
	if (object == nullptr)
		return CONTACT_NONE;
	unsigned int type = object->type;
	CShip* ship = CShip::cast(object);
	if (ship != nullptr)
	{
		if (ship->player)
		{
			if (ship->groupID != 0)
			{
				GameObject* player = Space_GetPlayer();
				if (player != nullptr && CShip::cast(player)->groupID == ship->groupID)
					return CONTACT_GROUP_PLAYER;
			}
			return CONTACT_PLAYER;
		}
		if (type & (OBJ_FREIGHTER | OBJ_MINING))
			return CONTACT_FREIGHTER;
		if (IsNomad(object))
			return CONTACT_NOMAD;
		if (type & OBJ_TRANSPORT)
			return CONTACT_TRANSPORT;
		return (type & OBJ_CAPITAL) ? CONTACT_BATTLESHIP : CONTACT_SHIP;
	}
	if (type & OBJ_TRADELANE_RING)
		return CONTACT_TRADE_LANE;
	if (type & (OBJ_MOON | OBJ_PLANET))
		return CONTACT_PLANET;
	if (type & OBJ_GATES)
		return CONTACT_JUMP_GATE;
	if (type & STATION_TYPES)
		return CONTACT_STATION;
	if (type & PLATFORM_TYPES)
		return CONTACT_WEAPONS_PLATFORM;
	if (type & OBJ_DESTROYABLE_DEPOT)
		return CONTACT_DEPOT;
	return (type & OBJ_LOOT) ? CONTACT_LOOT : CONTACT_NONE;
}
