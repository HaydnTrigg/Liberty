#pragma once

#ifndef LANCER_SPACE_HUD_TARGETABLE_OBJECTS_H
#define LANCER_SPACE_HUD_TARGETABLE_OBJECTS_H

#include <list>
#include <map>
#include <vector>

#include <Common/BaseWatcher.h>
#include <Common/IObjRW.h>
#include <x86math/3dMath.h>

#include "cmn/Font.h"
#include "cmn/WString.h"
#include "Interface/Event.h"
#include "Interface/Object3D.h"
#include "Interface/WinControl.h"
#include "space/HUDItem.h"
#include "space/SpacePick.h"

/*
 * space/HUD_Targetable_Objects.h
 *
 * The HUD's marks of the objects in space (HUD.ini's [Targetable_Objects]):
 * a mark at the place on the screen of every object the target's scanner
 * lists (cut corners or brackets, in the colour of its standing), the
 * target's, the waypoint's and the objective's marks, arrows at the screen's
 * edge towards the objects off it, the lead-fire marks and where the HUD aims
 * (the player's guns and seeking munitions fire there), the object under the
 * mouse picked and targeted by a click, and the indicators: the missile
 * alarm, the trailing ship, the radiation alarm and the lag.
 *
 * space/HUDCamera.cpp and space/HUD_Status.cpp read where the HUD aims
 * through targetableObjects; space/space.cpp hides the indicators under the
 * letterbox.
 */

class CEScanner;
class INI_Reader;
struct ButtonIcon;
struct CSimple;
struct GameObject;
struct IFont;
struct RGBA;
struct ScanList;
struct StaticControl;
struct TextControl;
struct Win3D;

// An object's place on the screen (one per object of the scanner's list, made
// each frame; and the waypoint's and the objective's).
struct TargetablePlace
{
	TargetablePlace()
		: flags(0), position(0.0f, 0.0f, 0.0f), worldPosition(0.0f, 0.0f, 0.0f), id(0), radius(0.0f),
		underMouse(false), depth(0.0f), listed(false), shown(false), playerShip(false), valid(true),
		objective(false), waypoint(false)
	{
	}

	unsigned int flags;						// the object's type (OBJ_ bits; 0: no mark)
	Vector position;						// on the screen, pixels
	Vector worldPosition;					// in space
	unsigned int id;						// the object's
	float radius;							// the mark's half size, pixels
	bool underMouse;						// the mark the mouse is on
	float depth;							// the distance from the player's ship
	bool listed;							// the neural net lists the object (Simple::listed)
	bool shown;								// on the screen
	bool playerShip;						// a player's ship
	bool valid;								// (the waypoint's / objective's) there is one in this system
	bool objective;							// the first objective's object (or place)
	bool waypoint;							// the first waypoint's object (or place)
};

// A lead-fire mark: where to fire at the object (CShip::get_tgt_lead_fire_pos)
// and that place on the screen.
struct LeadMark
{
	LeadMark(IObjRW* object, const Vector& lead, const Vector& screen) : object(object), lead(lead), screen(screen)
	{
	}

	Watcher<IObjRW> object;
	Vector lead;
	Vector screen;
};

struct HUD_Targetable_Objects : public HUDItem, public WinControl, public Event::Handler
{
	HUD_Targetable_Objects(INI_Reader& ini);
	~HUD_Targetable_Objects() override;

	// HUDItem: the target watched and, for a ship, its scanner kept; each
	// frame the marks, the indicators, the aim, the cursor and the tool tip.
	void set_target(IObjRW* object) override;
	void render(ICamera* camera, float dt) override;

	// Event::Handler: a click targets what is under the mouse.
	bool handle(int event) override;

	// Win3D
	bool setup(Win3D* parent, MsgArg param) override;

	// Where the HUD aims.
	Vector get_aim();

	// The indicators hidden.
	void hide_indicators();

	// A diamond around a place, in the colour.
	void draw_diamond(const TargetablePlace& place, const RGBA& color);

	// A place's mark: its square shown by its corners - cut off (hostile) or
	// bracketed; a listed object's with its sides joined (hostile) and
	// chevrons at them, a player's ship's always with chevrons.
	void draw_mark(const TargetablePlace& place, const RGBA& color, bool hostile, bool listed);

	// The scanner's objects' marks drawn (the target's and the objective's
	// excepted) and the lead-fire marks of the threatening ones gathered.
	void draw_listed();

	// The places of this frame made / drawn.
	void make_places();
	void draw_places();

	// The target's place drawn.
	void draw_target_place(IObjRW* object, TargetablePlace* place);

	// The object to target for a click (targetID / targetSubObj); test: the
	// waypoint's or the objective's place under the mouse only answers false.
	bool choose_click_target(bool test);

	// An object's place on the screen (clamped to it; false: off it or
	// behind), the size of its mark and its distance from the player.
	bool get_screen_place(const Vector& position, float radius, Vector& screen, float& size, float& distance);

	// The target of a pick under the mouse and the sub-object of the part
	// hit.
	void get_pick_target(const PickResult& pick, unsigned int& id, unsigned short& subObj);

	// The nearest trade lane ring whose square on the screen holds the mouse
	// (nullptr: none).
	GameObject* find_ring_under_mouse();

	// The arrow towards a place (the waypoint's, the objective's) at the
	// screen's edge; an object's.
	void draw_edge_arrow(TargetablePlace* place);
	void draw_object_arrow(IObjRW* object, TargetablePlace* place, bool selected);

	// The nearest listed hostile ship whose circle on the screen holds the
	// mouse (nullptr: none).
	GameObject* find_hostile_under_mouse();

	// The lead-fire marks gathered / drawn; where the HUD aims found.
	void gather_lead_marks();
	void draw_lead_marks();
	void update_aim();

	// The indicators, each frame.
	void update_trailing_indicator();
	void update_missile_alarm();
	void update_lag_indicator();
	void update_radiation();

	// A distance drawn at the position, less the closing distance.
	void draw_distance(float closing, int distance, const Vector& position);

	CEScanner* scanner;						// the target's (a ship's) scanner
	ScanList* list;							// the objects listed (the scanner's scan list)
	std::vector<TargetablePlace> places;	// theirs on the screen
	TargetablePlace waypointPlace;			// the waypoint's
	TargetablePlace objectivePlace;			// the objective's
	int hoverIndex;							// the entry of the list under the mouse (-1: none)
	float hoverSize;						// its mark's size
	PickResult pick;						// what is under the mouse
	CSimple* pickedObject;					// the picked object, in range (a docked solar's parent instead)
	TextControl* rangeText;					// the text the labels and distances are drawn with
	WinControl* missileAlarm;
	WinControl* trailingIndicator;
	WinControl* radiationAlarm;
	StaticControl* lagIndicator;
	float alarmTime;						// the missile alarm's time since its last blink
	float alarmPeriod;						// its period: the nearest missile's distance / 1000 (0.1 at least)
	bool alarmOn;							// its blink's on half
	float trailTime;						// the trailing indicator's blink's time
	float trailPeriod;						// its half period
	bool trailOff;							// its blink's off half
	float radiationTime;					// the radiation alarm's time since its last blink
	bool radiationOn;						// its blink's on half
	float lagTime;							// the lag indicator's time (a second)
	bool lagOff;							// its blink's off half
	unsigned short targetSubObj;			// the sub-object to target with targetID (handle)
	unsigned int targetID;					// the object a click targets (handle)
	bool alarmSaid;							// the voice said a missile is incoming
	Object3D targetArrowModel;				// the HUD's models, loaded and kept (only the bars' boxes are read)
	Object3D targetArrowHatModel;
	Object3D targetArrowPlayerModel;
	Object3D targetHealthModel;
	Object3D targetShieldsModel;
	Object3D targetArrowQuotesModel;
	Object3D nonSelectedArrowModel;
	Object3D nonSelectedArrowHatModel;
	Object3D nonSelectedArrowQuotesModel;
	Object3D nonSelectedPlayerArrowModel;
	Object3D lootArrowModel;
	float arrowHullBar[4];					// the selected arrow's hull bar (x, z, width, z2)
	float arrowShieldBar[4];				// its shield bar
	Object3D reticleModel;
	Object3D reticleQuotesModel;
	Object3D reticleArrowsModel;
	Object3D reticleHealthModel;
	Object3D reticleShieldsModel;
	Object3D waypointReticleModel;
	Object3D selectedWaypointModel;
	Object3D nonSelectedWaypointModel;
	float waypointReticleWidth;
	float waypointReticleHeight;
	float reticleBox[4];					// the reticle (x, y, width, height)
	float reticleHullBar[4];				// its hull bar (x, y, width, y2)
	float reticleShieldBar[4];				// its shield bar
	ButtonIcon* currentTargetCorner;		// the montage icons, by their names
	ButtonIcon* currentTargetArrow;
	ButtonIcon* currentTargetArrowOutline;
	ButtonIcon* currentTargetArrowHat;
	ButtonIcon* currentTargetHat;
	ButtonIcon* waypointTarget;
	ButtonIcon* waypointArrow;
	ButtonIcon* lootArrow;
	ButtonIcon* nsTargetArrow;
	ButtonIcon* nsTargetHat;
	ButtonIcon* playerArrow;
	ButtonIcon* nsArrowBackground;
	ButtonIcon* lootArrowBackground;
	ButtonIcon* waypointArrowBackground;
	ButtonIcon* playerArrowBackground;
	TextBlock waypointLabel;
	TextBlock objectiveLabel;
	unsigned int nameObject;				// the target whose name nameLabel holds (0: none)
	int nameUnits;							// its loot's units then (-1 at first)
	int nameVisited;						// its visited state then (-1 at first)
	float nameTime;							// how long a trade lane ring's name has been kept
	TextBlock nameLabel;					// the target's name
	TextBlock playerNameLabel;				// a player's ship's
	int rank;								// the target's rank rankLabel holds (-1 at first)
	TextBlock rankLabel;
	IFont* smallFont;						// "HudSmall"
	IFont* playerNameFont;					// "PlayerName"
	std::map<unsigned int, TextBlock> playerLabels;	// the players' ships' labels, by the ships' ids
	std::list<LeadMark> leadMarks;			// gather_lead_marks
	Vector aim;								// where the HUD aims (update_aim)
	bool aimAtMark;							// a lead mark under the mouse
	int aimAttitude;						// the attitude of what is aimed at
	unsigned int lastTargetID;				// the player's target of the last frame
	float zoomTime;							// the target's mark's zoom (0.3 s)
	bool clickTaken;						// (handle) choose_click_target's answer while the button is down
};

// The item (nullptr: no HUD).
extern HUD_Targetable_Objects* targetableObjects;

// An object's text for the HUD, in nn's text buffer and copied to 'text':
// mode 0 the name line, 1 the details (affiliation or type, the place), 2
// both, a line feed between; withFaction: a ship without a name of its own
// gets its faction's short name before its details. False: nothing to show.
bool HUD_Targetable_Objects_GetText(CSimple* object, WString& text, int mode, bool withFaction);

// Under the letterbox the item's indicators hidden (space/space.cpp).
void HUD_Targetable_Objects_HideIndicators();

// A faction's short name is shown in the HUD's labels: there is one, and it is
// not one of the two that are never shown.
bool HUD_IsShownFaction(unsigned int shortName);

#endif // LANCER_SPACE_HUD_TARGETABLE_OBJECTS_H
