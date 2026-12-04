#include <float.h>
#include <math.h>
#include <stdio.h>
#include <wchar.h>

#include <Common/Archetype.h>
#include <Common/CEScanner.h>
#include <Common/CEqObj.h>
#include <Common/CLoot.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/IBehaviorManager.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/ScanList.h>
#include <Common/Universe.h>
#include <DALib/DPClient.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/Win3D.h"
#include "Interface/WireControls.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_NavMap.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUD_Comm.h"
#include "space/HUD_ContactList.h"
#include "space/HUD_Core.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/HUD_Warnings.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/SpaceMath.h"
#include "space/SpacePick.h"

/*
 * space/HUD_Targetable_Objects.cpp
 *
 * The HUD's marks of the objects in space (HUD.ini's [Targetable_Objects]).
 * Each frame, while the interface and the HUD are on and the player has a
 * ship:
 *
 *   - every object the target's scanner lists gets a place on the screen
 *     (make_places) and, on the screen, a mark in the colour of its standing
 *     (draw_listed): cut corners for a hostile, brackets for the others,
 *     chevrons at the sides of a player's ship; blinking under the mouse,
 *     yellow while it speaks on the comm, fading with its distance;
 *   - the target gets the reticle (its corners zooming in, its hull and
 *     shield bars, its distance, name and rank), the waypoint and the first
 *     objective a diamond with their labels (draw_places); what is off the
 *     screen gets an arrow at the screen's edge;
 *   - the lead-fire marks (where the player's guns must fire to hit) of the
 *     threatening objects are gathered and drawn as red crosses, and the HUD
 *     aims at the one under the mouse, else along the mouse's ray
 *     (update_aim; the cockpit's camera and the status window read get_aim);
 *   - the indicators blink: an incoming missile (faster the nearer it is, the
 *     voice warns once), a ship trailing the player's, radiation, the lag of
 *     a multiplayer server;
 *   - the cursor shows the attitude of what is under the mouse, and the tool
 *     tip its name.
 *
 * A click (the left button's event) targets the object under the mouse, its
 * sub-object, or the waypoint / objective whose mark or arrow it is on.
 */

HUD_Targetable_Objects* targetableObjects = nullptr;

namespace
{
	// String resources.
	const unsigned int IDS_OBJECTIVE_LABEL = 0x443;
	const unsigned int IDS_RANGE_TEXT = 0x453;
	const unsigned int IDS_MISSILE_ALERT = 0x4D0;			// the indicators' tool tips
	const unsigned int IDS_TRAIL_ALERT = 0x616;
	const unsigned int IDS_RADIATION_ALERT = 0x617;
	const unsigned int IDS_SYSTEM_SEPARATOR = 0x561;		// after the system's name, before the grid square
	const unsigned int IDS_BASE_SUFFIX = 0x562;				// after a base's faction name

	// A mark's half size on the screen (pixels), at most and at least.
	const float MARK_MIN_SIZE = 10.0f;
	const float MARK_MAX_SIZE = 100.0f;

	// How many of its radii away a picked object (no ship) may be.
	const float PICK_RADII = 45.0f;

	// The text width of the labels (units at the interface camera's distance 1).
	const float LABEL_WIDTH = 0.171f;

	// The arrows at the screen's edge: their depth in front of the interface
	// camera, how far out to the edge they sit and their size for the mouse.
	const float ARROW_DEPTH = -1.3f;
	const float EDGE_ARROW_REACH = 0.945f;
	const float OBJECT_ARROW_REACH_X = 0.89f;
	const float OBJECT_ARROW_REACH_Y = 0.855f;
	const float ARROW_MOUSE_SIZE = 0.02733f;
	const float OBJECT_ARROW_MOUSE_SIZE = 0.03f;

	// The target's mark zooms in over this time (seconds).
	const float ZOOM_TIME = 0.3f;

	// The indicators: the missile alarm's shortest period, the trailing
	// indicator's half period, the trailing ship's distance, the radiation
	// alarm's half period, the lag indicator's period.
	const float ALARM_MIN_PERIOD = 0.1f;
	const float TRAIL_PERIOD = 0.5f;
	const float TRAIL_DISTANCE = 500.0f;
	const float RADIATION_PERIOD = 0.7f;
	const float LAG_PERIOD = 1.0f;

	// A lead mark's size in screen widths: the target's six of them, a
	// ship's, a missile's or a mine's two. The mouse's reach (squared, in screen
	// widths) of the target's mark, of the others', and within which the aim
	// is the mark itself.
	const float LEAD_MARK_UNIT = 1.0f / 640.0f;
	const float LEAD_REACH_TARGET = 0.003f;
	const float LEAD_REACH = 0.002f;
	const float LEAD_REACH_EXACT = 0.001f;

	// The slack of the mouse's distance to a hostile's circle (squared, in
	// screen widths).
	const float HOSTILE_PICK_SLACK = 0.003f;

	// The dark blue of the arrows' backgrounds.
	constexpr RGBA ARROW_BACK_COLOR(0x0C, 0x3E, 0x7A, 0xFF);

	// The object an arrow under the mouse stands for (a click targets it), and
	// the waypoint's / objective's place whose arrow is under the mouse.
	unsigned int hoverObjectID = 0;
	TargetablePlace* hoverPlace = nullptr;

	// The last docking ring's dock target looked up and its base's name.
	unsigned int lastDockTarget = 0;
	unsigned int lastDockName = 0;

	// A point of the screen clamped to the screen; true when it was on the
	// screen already.
	bool ClampToScreen(Vector& screen)
	{
		const float right = static_cast<float>(screenWidth - 1);
		const float bottom = static_cast<float>(screenHeight - 1);
		bool clamped = false;
		if (screen.x < 0.0f)
		{
			screen.x = 0.0f;
			clamped = true;
		}
		else if (screen.x > right)
		{
			screen.x = right;
			clamped = true;
		}
		if (screen.y < 0.0f)
		{
			screen.y = 0.0f;
			clamped = true;
		}
		else if (screen.y > bottom)
		{
			screen.y = bottom;
			clamped = true;
		}
		return !clamped;
	}

	// The name of an object's type: its first type bit's (0: none).
	unsigned int TypeName(unsigned int type)
	{
		static const struct
		{
			unsigned int mask;
			unsigned int ids;
		} names[] =
		{
			{ OBJ_MOON, 0x563 },
			{ OBJ_PLANET, 0x44B },
			{ OBJ_SUN, 0x564 },
			{ OBJ_BLACKHOLE, 0x565 },
			{ OBJ_SATELLITE | OBJ_MISSION_SATELLITE, 0x566 },
			{ OBJ_DOCKING_RING, 0x567 },
			{ OBJ_JUMP_GATE, 0x568 },
			{ OBJ_TRADELANE_RING, 0x4FA },
			{ OBJ_STATION, 0x44C },
			{ OBJ_WAYPOINT, IDS_WAYPOINT },
			{ OBJ_AIRLOCK_GATE, 0x56A },
			{ OBJ_JUMP_HOLE, 0x56B },
			{ OBJ_WEAPONS_PLATFORM, 0x56C },
			{ OBJ_DESTROYABLE_DEPOT, 0x56D },
		};
		for (const auto& name : names)
		{
			if (type & name.mask)
				return name.ids;
		}
		return 0;
	}

	// "<faction> - " appended to the text, unless the faction's short name is
	// empty or a blank.
	void AppendFaction(wchar_t* text, unsigned int shortName)
	{
		wchar_t faction[128];
		if (!LoadResourceString(resourceModule, shortName, faction, 128))
			faction[0] = 0;
		if (wcslen(faction) > 1 || faction[0] != L' ')
		{
			wcscat(text, faction);
			wcscat(text, L" - ");
		}
	}

	// Loot's units after its name when above 1 (" (n)").
	void AppendUnits(CSimple* object)
	{
		CLoot* loot = CLoot::cast(object);
		if (loot && loot->units > 1)
		{
			wchar_t units[128];
			swprintf(units, 128, L" (%d)", loot->units);
			wcscat(NeuroNet_Text(), units);
		}
	}

	// The player's system ("<system><separator>") and the object's square of
	// the nav map's grid.
	void AppendLocation(CSimple* object)
	{
		wchar_t* text = NeuroNet_Text();
		wchar_t* buffer = NeuroNet_Buffer();
		const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
		if (system)
		{
			LoadResourceString(resourceModule, system->get_name(), buffer, neuroNetBufferSize);
			wcscat(text, buffer);
			LoadResourceString(resourceModule, IDS_SYSTEM_SEPARATOR, buffer, neuroNetBufferSize);
			wcscat(text, buffer);
		}
		NavMap_GetGridSquare(object->get_position(), buffer, neuroNetBufferSize);
		wcscat(text, buffer);
	}

	// The name of the base a docking ring docks with (the solar whose base is
	// the dock target; the last one found is remembered), else 'name'.
	unsigned int DockBaseName(unsigned int target, unsigned int name)
	{
		if (target == lastDockTarget)
			return lastDockName;
		for (GameObject* other = ObjDB_First(OBJDB_SOLAR); other; other = other->next)
		{
			unsigned int base = 0;
			other->get_base(base);
			if (base == target)
			{
				CSimple* solar = CSimple::cast(other->cobj);
				if (solar)
				{
					name = Ship_GetObjectName(solar);
					lastDockTarget = target;
					lastDockName = name;
				}
				break;
			}
		}
		return name;
	}

	// The name of a trade lane's end: the rings walked from 'ring' to the
	// lane's first (next false) or last one; false when a ring of the lane is
	// not found.
	bool GetLaneEndName(CSolar* ring, bool next, unsigned int& name)
	{
		for (;;)
		{
			unsigned int id = next ? ring->get_next_trade_ring() : ring->get_prev_trade_ring();
			if (!id)
				break;
			GameObject* object = ObjDB_FindByID(id, OBJDB_ANY);
			ring = object ? CSolar::cast(object->cobj) : nullptr;
			if (!ring)
				return false;
		}
		name = ring->get_tradelane_space_name();
		return true;
	}

	// A trade lane ring's name for the player: the names of the lane's ends,
	// the one behind the player first (by the side of the ring's plane the
	// player is on), "start->end"; false without a lane or when the name does
	// not fit 'size' characters.
	bool GetLaneName(CSimple* object, wchar_t* name, int size)
	{
		CSolar* solar = CSolar::cast(object);
		GameObject* player = Space_GetPlayer();
		if (!player || !solar)
			return false;

		Vector forward = object->get_orientation() * Vector(0.0f, 0.0f, -1.0f);
		forward.normalize();
		const Vector& center = object->get_position();
		float offset = -(forward.x * center.x + forward.y * center.y + forward.z * center.z);
		const Vector& position = player->get_position();
		bool ahead = position.x * forward.x + position.y * forward.y + position.z * forward.z + offset > 0.0f;

		unsigned int from;
		if (!GetLaneEndName(solar, false, from))
			return false;
		unsigned int to;
		if (!GetLaneEndName(solar, true, to))
			return false;
		if (!from || !to)
			return false;
		if (ahead)
		{
			unsigned int swap = from;
			from = to;
			to = swap;
		}

		wchar_t buffer[256];
		LoadResourceString(resourceModule, from, buffer, 255);
		int length = static_cast<int>(wcslen(buffer)) + 2;
		if (length >= size)
			return false;
		wcscpy(name, buffer);
		wcscat(name, L"->");
		LoadResourceString(resourceModule, to, buffer, 255);
		if (static_cast<int>(wcslen(buffer)) + length >= size)
			return false;
		wcscat(name, buffer);
		return true;
	}

	// How far the player's ship is from an object's surface.
	float SurfaceDistance(CSimple* object, GameObject* player)
	{
		Vector center;
		float radius = object->get_physical_radius_r(center);
		return fabsf((center - player->get_position()).magnitude() - radius);
	}

	// A docked solar's parent (the solar of its parent's nickname) instead of
	// it; the object itself otherwise. Null when the parent is not a solar.
	CSimple* ParentOf(CSimple* object)
	{
		CSolar* solar = CSolar::cast(object);
		if (solar && !solar->GetParentNickname().IsEmpty())
		{
			GameObject* parent = ObjDB_FindByID(solar->GetParentNickname().get_id(), OBJDB_SOLAR);
			if (parent)
				return CSolar::cast(parent->cobj);
		}
		return object;
	}

	// A text block's font, width and text.
	void SetUpLabel(TextBlock& block, IFont* font, float width, const wchar_t* text)
	{
		block.set_font(font);
		block.set_size(width, -1.0f);
		block.set_text(text);
	}

	// A text block drawn by the text control at a place of the interface's
	// space (the control's own block given back after).
	void DrawLabel(TextControl* control, TextBlock* block, const Vector& position)
	{
		TextBlock* old = control->get_block();
		control->set_block(block);
		control->handle_message(WIN_SET_POSITION, reinterpret_cast<MsgArg>(&position), 0);
		control->draw();
		control->set_block(old);
	}

	// An object's colour among the marks: a waypoint's, white for loot, red
	// for missiles and mines, else (for the player's ship) by its standing
	// with the player; light blue when its type is not known.
	RGBA MarkColor(IObjRW* object)
	{
		RGBA color = colorLightBlue;
		unsigned int type;
		if (object->get_type(type) == 0)
		{
			if (type & OBJ_WAYPOINT)
				color = waypointColor;
			else if (type & OBJ_LOOT)
				color = colorWhite;
			else if (type & (OBJ_GUIDED | OBJ_MINE))
				color = colorRed;
			else
			{
				GameObject* player = Space_GetPlayer();
				if (player && player->kind == OBJDB_SHIP)
					color = NeuroNet_GetObjectColor(player, static_cast<GameObject*>(object));
			}
		}
		return color;
	}

	// What an object's hull and shield bars show: whether it has them (no
	// hull bar for a planet, a moon or an indestructible solar), the hull's
	// health and the shields' share.
	struct Bars
	{
		Bars(IObjRW* object) : hull(false), shield(false), health(0.0f), shieldRatio(0.0f)
		{
			CSimple* simple = CSimple::cast(const_cast<CObject*>(object->cobject()));
			if (!simple)
				return;
			CSolar* solar = CSolar::cast(simple);
			hull = (!solar || !solar->solararch() || solar->solararch()->destructible) &&
				!(simple->type & (OBJ_MOON | OBJ_PLANET));
			health = simple->get_relative_health();
			CEqObj* eq = CEqObj::cast(simple);
			if (eq)
			{
				float capacity, strength;
				HUD_GetShieldPoints(eq, &capacity, &strength, &shield);
				if (capacity > 0.0f)
					shieldRatio = strength / capacity;
			}
		}

		// The bars drawn: black, then the health / share in red / blue, then
		// the outlines at three quarters of those colours. A bar is x, y,
		// width, y2; 'flat': in the x / z plane instead of x / y.
		void draw(const float* hullBar, const float* shieldBar, bool flat) const
		{
			auto vertex = [flat](float x, float y)
			{
				if (flat)
					glVertex3f(x, 0.0f, y);
				else
					glVertex3f(x, y, 0.0f);
			};
			auto quad = [&vertex](const float* bar, float share)
			{
				vertex(bar[0], bar[1]);
				vertex(bar[0] + share * bar[2], bar[1]);
				vertex(bar[0] + share * bar[2], bar[3]);
				vertex(bar[0], bar[3]);
			};

			glBegin(GL_QUADS);
			glColor4ub(0, 0, 0, 0xFF);
			if (hull)
				quad(hullBar, 1.0f);
			if (shield)
				quad(shieldBar, 1.0f);
			if (hull && health > 0.0f)
			{
				glColor4ub(colorRed.r, colorRed.g, colorRed.b, 0xFF);
				quad(hullBar, health);
			}
			if (shield && shieldRatio > 0.0f)
			{
				glColor4ub(colorBlue.r, colorBlue.g, colorBlue.b, 0xFF);
				quad(shieldBar, shieldRatio);
			}
			glEnd();
			if (hull)
			{
				glBegin(GL_LINE_LOOP);
				glColor4ub(colorRed.r * 3 / 4, colorRed.g * 3 / 4, colorRed.b * 3 / 4, 0xFF);
				quad(hullBar, 1.0f);
				glEnd();
			}
			if (shield)
			{
				glBegin(GL_LINE_LOOP);
				glColor4ub(colorBlue.r * 3 / 4, colorBlue.g * 3 / 4, colorBlue.b * 3 / 4, 0xFF);
				quad(shieldBar, 1.0f);
				glEnd();
			}
		}

		bool hull;
		bool shield;
		float health;
		float shieldRatio;
	};

	// A chevron at a side of a mark: its vertical line from (x, -half) to
	// (x, half) around the position and its two arms 'inward' across and
	// 'rise' up / down.
	void DrawChevron(const Vector& position, float x, float half, float inward, float rise, DWORD argb, DWORD rgb)
	{
		Vector top = position + Vector(x, half, 0.0f);
		Vector bottom = position + Vector(x, -half, 0.0f);
		WireControls_AddScreenLine(bottom, top, argb, rgb, 2.0f);
		WireControls_AddScreenLine(bottom, bottom + Vector(inward, rise, 0.0f), argb, rgb, 2.0f);
		WireControls_AddScreenLine(top, top + Vector(inward, -rise, 0.0f), argb, rgb, 2.0f);
	}

	// The point at the screen's edge in the direction of a point of the
	// camera's space (its x and y), at the depth in front of the interface
	// camera and that share of the way out to the edge.
	Vector EdgePoint(const Vector& local, float depth, float reachX, float reachY)
	{
		Vector edge;
		if (fabsf(local.x) > fabsf(local.y) * interfaceCamera.aspect)
		{
			float x = tanf(interfaceCamera.fovx * (PI / 180.0f)) * -depth * reachX;
			edge.x = local.x > 0.0f ? x : -x;
			edge.y = local.y / local.x * edge.x;
		}
		else
		{
			float y = tanf(interfaceCamera.fovy * (PI / 180.0f)) * -depth * reachY;
			edge.y = local.y > 0.0f ? y : -y;
			edge.x = edge.y / (local.y / local.x);
		}
		edge.z = depth;
		return edge;
	}

	// A point of the interface's space at the depth is within 'size' of the
	// mouse on the screen.
	bool IsMouseOn(const Vector& position, float depth, float size)
	{
		Vector screen;
		if (!interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, position))
			return false;
		Vector mouse(static_cast<float>(MousePosition.x), static_cast<float>(MousePosition.y), screen.z);
		return (screen - mouse).magnitude() <= -size / depth * interfaceCamera.hpc;
	}

	// A camera's place in the world (the cameras' orientation is the matrix
	// of their transform).
	const Transform& CameraTransform(ICamera* camera)
	{
		return static_cast<const Transform&>(camera->get_orientation());
	}

	// A lead-fire mark of the object for the ship's guns added, if there is
	// one in front of the camera.
	void AddLeadMark(std::list<LeadMark>& marks, CShip* ship, IObjRW* object)
	{
		Vector lead;
		Vector screen;
		if (ship->get_tgt_lead_fire_pos(object, lead) &&
			static_cast<EngineCamera*>(GetCurrentCamera())->vector_to_screen(screen, lead))
			marks.emplace_back(object, lead, screen);
	}

	HUDFACTORY<HUD_Targetable_Objects> factory("Targetable_Objects");
}

// ---- The text of an object ----------------------------------------------

bool HUD_Targetable_Objects_GetText(CSimple* object, WString& text, int mode, bool withFaction)
{
	wchar_t* out = NeuroNet_Text();
	wchar_t* buffer = NeuroNet_Buffer();
	const bool nameLine = mode == 0 || mode == 2;
	const bool details = mode == 1 || mode == 2;
	const unsigned int type = object->type;
	unsigned int name = Ship_GetObjectName(object);
	out[0] = 0;

	bool listed = false;
	Simple* simple = static_cast<Simple*>(ObjDB_FindByID(object->get_id(), OBJDB_ANY));
	if (simple && (type & OBJ_SOLARS))
		listed = simple->listed;

	// A mission satellite or a listed solar: its own name.
	if (((type & OBJ_MISSION_SATELLITE) || listed) && name)
	{
		if (nameLine)
			LoadResourceString(resourceModule, name, out, neuroNetBufferSize);
		if (mode == 2)
			wcscat(out, L"\n");
		if (details)
			AppendLocation(object);
		text = out;
		return true;
	}

	CEqObj* eq = CEqObj::cast(object);
	unsigned int affiliation;
	if (!eq || Reputation::Vibe::GetAffiliation(eq->get_vibe(), affiliation, false) ||
		affiliation == static_cast<unsigned int>(-1))
	{
		// No affiliation: its name (a player's ship only its pilot's name).
		if (!name)
			return false;
		if (eq && (type & OBJ_SHIPS))
		{
			if (details)
			{
				FmtStr first, second;
				const unsigned short* player;
				if (!Reputation::Vibe::GetName(eq->get_vibe(), first, second, player) && object->ownerPlayer && player)
				{
					text = reinterpret_cast<const wchar_t*>(player);
					return true;
				}
			}
			return false;
		}
		if (nameLine)
			LoadResourceString(resourceModule, name, out, neuroNetBufferSize);
		if (type == OBJ_LOOT)
		{
			if (!nameLine)
				return false;
			AppendUnits(object);
			text = out;
			return true;
		}
		if (mode == 2)
			wcscat(out, L"\n");
		if (details)
			AppendLocation(object);
		text = out;
		return true;
	}

	unsigned int shortName = Reputation::get_short_name(affiliation);
	if (type & OBJ_SHIPS)
	{
		// A ship: its pilot's names (a player's: the player's name).
		FmtStr first, second;
		const unsigned short* player;
		if (!Reputation::Vibe::GetName(eq->get_vibe(), first, second, player))
		{
			bool empty = !first.strid;
			if (nameLine && !empty)
				first.sprintf(neuroNetText, neuroNetBufferSize);
			if (mode == 2 && !empty)
				wcscat(out, L"\n");
			if (details)
			{
				if (object->ownerPlayer && player)
					wcscat(out, reinterpret_cast<const wchar_t*>(player));
				else
				{
					if (empty && shortName && shortName != static_cast<unsigned int>(-1) && withFaction)
						AppendFaction(out, shortName);
					second.sprintf(neuroNetBuffer, neuroNetBufferSize);
					wcscat(out, buffer);
				}
			}
			text = out;
			return true;
		}
	}

	if (eq->is_base() && shortName)
	{
		// A base: its faction's name and the base's.
		if (nameLine)
		{
			LoadResourceString(resourceModule, shortName, out, neuroNetBufferSize);
			LoadResourceString(resourceModule, IDS_BASE_SUFFIX, buffer, neuroNetBufferSize);
			wcscat(out, buffer);
		}
		if (mode == 2)
			wcscat(out, L"\n");
		if (details)
		{
			LoadResourceString(resourceModule, name, buffer, neuroNetBufferSize);
			wcscat(out, buffer);
		}
		text = out;
		return true;
	}

	// Another: the faction's (a docking ring's: its base's) name and the
	// type's, then its own name or its place.
	unsigned int typeName = TypeName(type);
	unsigned int ids = typeName ? typeName : name;
	if (nameLine)
	{
		unsigned int baseName = shortName;
		if ((type & OBJ_DOCKING_RING) && eq->get_dock_target())
			baseName = DockBaseName(eq->get_dock_target(), baseName);
		LoadResourceString(resourceModule, baseName, out, neuroNetBufferSize);
		LoadResourceString(resourceModule, ids, buffer, neuroNetBufferSize);
		wcscat(out, L" ");
		wcscat(out, buffer);
	}
	if (type == OBJ_LOOT)
	{
		if (!nameLine)
			return false;
		AppendUnits(object);
		text = out;
		return true;
	}
	if (mode == 2)
		wcscat(out, L"\n");
	if (details)
	{
		if ((type & OBJ_TRADELANE_RING) && GetLaneName(object, buffer, neuroNetBufferSize))
		{
			wcscat(out, buffer);
			text = out;
			return true;
		}
		if (type & (OBJ_TRADELANE_RING | OBJ_JUMP_GATE | OBJ_JUMP_HOLE))
		{
			LoadResourceString(resourceModule, name, buffer, neuroNetBufferSize);
			wcscat(out, buffer);
			text = out;
			return true;
		}
		AppendLocation(object);
	}
	text = out;
	return true;
}

bool HUD_IsShownFaction(unsigned int shortName)
{
	// The two short names that are never shown.
	const unsigned int HIDDEN_SHORT_NAME_1 = 0x30386;
	const unsigned int HIDDEN_SHORT_NAME_2 = 0x303B8;
	return shortName && shortName != static_cast<unsigned int>(-1) && shortName != HIDDEN_SHORT_NAME_1 &&
		shortName != HIDDEN_SHORT_NAME_2;
}

void HUD_Targetable_Objects_HideIndicators()
{
	if (targetableObjects && Letterbox_IsOn())
		targetableObjects->hide_indicators();
}

// ---- The item -----------------------------------------------------------

HUD_Targetable_Objects::HUD_Targetable_Objects(INI_Reader& ini)
{
	targetableObjects = this;
	HUDItem::name = "Targetable_Objects";
	HUD_Targetable_Objects::setup(nullptr, 0);
	Win3D::name = "Targetable_Objects";
	type = "Targetable_Objects";
	waypointPlace.waypoint = true;
	waypointPlace.flags = OBJ_WAYPOINT;
	objectivePlace.objective = true;
	objectivePlace.flags = OBJ_WAYPOINT;
	hoverIndex = -1;
	hoverSize = 0.0f;
	scanner = nullptr;
	list = nullptr;
	pickedObject = nullptr;
	alarmTime = ALARM_MIN_PERIOD;
	alarmPeriod = ALARM_MIN_PERIOD;
	alarmOn = true;
	trailTime = TRAIL_PERIOD;
	trailPeriod = TRAIL_PERIOD;
	trailOff = true;
	radiationTime = RADIATION_PERIOD;
	radiationOn = true;
	lagTime = LAG_PERIOD;
	lagOff = false;
	targetSubObj = SUBOBJ_ID_NONE;
	targetID = 0;
	alarmSaid = false;

	// The text the labels and the distances are drawn with (hidden, white).
	rangeText = create_text("ReticleRangeText", "HudSmall", Vector(0.003f, 0.0f, 0.0f), nullptr, LABEL_WIDTH, 0.03f,
		1.0f, IDS_RANGE_TEXT, 1, 0, false);
	rangeText->handle_message(WIN_HIDE, 1, 0);
	rangeText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorWhite), 1);

	// The indicators (red, hidden).
	const Vector alertSize(0.018f, 0.018f, 0.0f);
	const Vector noStart(0.0f, 0.0f, 0.0f);
	missileAlarm = create_static("MissileAlert", "Interface\\hud\\HUD_missilealert.3db", Vector(0.126f, 0.213f, -0.6f),
		nullptr, alertSize, false, false, false, true, false, false, true, 0, 0, false, noStart);
	trailingIndicator = create_static("TrailAlert", "Interface\\hud\\HUD_trailalert.3db",
		Vector(-0.126f, 0.213f, -0.6f), nullptr, alertSize, false, false, false, true, false, false, true, 0, 0, false,
		noStart);
	radiationAlarm = create_static("RadiationAlert", "Interface\\hud\\HUD_radiationalert.3db",
		Vector(0.126f, 0.177f, -0.6f), nullptr, alertSize, false, false, false, true, false, false, true, 0, 0, false,
		noStart);
	lagIndicator = create_static("LagAlert", "Interface\\multiplayer\\MULTI_lag.3db", Vector(-0.126f, 0.177f, -0.6f),
		nullptr, alertSize, false, false, false, true, false, false, true, 0, 0, false, noStart);
	const struct
	{
		WinControl* window;
		unsigned int toolTip;
	} alerts[] =
	{
		{ missileAlarm, IDS_MISSILE_ALERT },
		{ trailingIndicator, IDS_TRAIL_ALERT },
		{ radiationAlarm, IDS_RADIATION_ALERT },
		{ lagIndicator, 0 },
	};
	for (const auto& alert : alerts)
	{
		alert.window->handle_message(STATIC_SET_COLORS, reinterpret_cast<MsgArg>(&colorRed),
			reinterpret_cast<MsgArg>(&colorRed));
		if (alert.toolTip)
			alert.window->handle_message(WIN_SET_TOOLTIP, alert.toolTip, 0);
		alert.window->handle_message(WIN_HIDE, 1, 0);
	}

	// The models; the bars' and the reticles' rectangles from their boxes
	// (max x, min x, max y, min y, max z, min z).
	targetArrowModel.load("interface\\hud\\hud_targetarrow.3db", nullptr, true);
	targetArrowHatModel.load("interface\\hud\\hud_targetarrowhat.3db", nullptr, true);
	targetArrowPlayerModel.load("interface\\hud\\hud_targetarrowplayer.3db", nullptr, true);
	targetHealthModel.load("interface\\hud\\hud_targethealth.3db", nullptr, true);
	targetShieldsModel.load("interface\\hud\\hud_targetshields.3db", nullptr, true);
	targetArrowQuotesModel.load("interface\\hud\\hud_targetarrowquotes.3db", nullptr, true);
	nonSelectedArrowModel.load("interface\\hud\\hud_nonselectedarrow.3db", nullptr, true);
	nonSelectedArrowHatModel.load("interface\\hud\\hud_nonselectedarrowhat.3db", nullptr, true);
	nonSelectedPlayerArrowModel.load("interface\\hud\\hud_nonselectedplayerarrow.3db", nullptr, true);
	lootArrowModel.load("interface\\hud\\hud_lootarrow.3db", nullptr, true);
	nonSelectedArrowQuotesModel.load("interface\\hud\\hud_nonselectedarrowquotes.3db", nullptr, true);
	float box[6];
	targetHealthModel.get_bounding_box(box);
	arrowHullBar[0] = box[1];
	arrowHullBar[1] = box[5];
	arrowHullBar[2] = box[0] - box[1];
	arrowHullBar[3] = box[4];
	targetShieldsModel.get_bounding_box(box);
	arrowShieldBar[0] = box[1];
	arrowShieldBar[1] = box[5];
	arrowShieldBar[2] = box[0] - box[1];
	arrowShieldBar[3] = box[4];

	reticleModel.load("interface\\hud\\hud_reticle.3db", nullptr, true);
	reticleQuotesModel.load("interface\\hud\\hud_reticle_quotes.3db", nullptr, true);
	reticleArrowsModel.load("interface\\hud\\hud_reticle_arrows.3db", nullptr, true);
	reticleHealthModel.load("interface\\hud\\hud_reticle_health.3db", nullptr, true);
	reticleShieldsModel.load("interface\\hud\\hud_reticle_shields.3db", nullptr, true);
	waypointReticleModel.load("interface\\hud\\hud_waypointreticle.3db", nullptr, true);
	selectedWaypointModel.load("interface\\hud\\hud_selectedwaypoint.3db", nullptr, true);
	nonSelectedWaypointModel.load("interface\\hud\\hud_nonselectedwaypoint.3db", nullptr, true);
	waypointReticleModel.get_bounding_box(box);
	waypointReticleWidth = box[0] - box[1];
	waypointReticleHeight = box[2] - box[3];
	reticleModel.get_bounding_box(box);
	reticleBox[0] = box[1];
	reticleBox[1] = box[3];
	reticleBox[2] = box[0] - box[1];
	reticleBox[3] = box[2] - box[3];
	reticleHealthModel.get_bounding_box(box);
	reticleHullBar[0] = box[1];
	reticleHullBar[1] = box[3];
	reticleHullBar[2] = box[0] - box[1];
	reticleHullBar[3] = box[2];
	reticleShieldsModel.get_bounding_box(box);
	reticleShieldBar[0] = box[1];
	reticleShieldBar[1] = box[3];
	reticleShieldBar[2] = box[0] - box[1];
	reticleShieldBar[3] = box[2];

	currentTargetCorner = ButtonControl_FindIcon("CurrentTargetCorner");
	currentTargetHat = ButtonControl_FindIcon("CurrentTargetHat");
	waypointTarget = ButtonControl_FindIcon("WaypointTarget");
	waypointArrow = ButtonControl_FindIcon("WaypointArrow");
	lootArrow = ButtonControl_FindIcon("LootArrow");
	nsTargetArrow = ButtonControl_FindIcon("NSTargetArrow");
	nsTargetHat = ButtonControl_FindIcon("NSTargetHat");
	playerArrow = ButtonControl_FindIcon("PlayerArrow");
	currentTargetArrow = ButtonControl_FindIcon("CurrentTargetArrow");
	currentTargetArrowOutline = ButtonControl_FindIcon("CurrentTargetArrowOutline");
	currentTargetArrowHat = ButtonControl_FindIcon("CurrentTargetArrowHat");
	nsArrowBackground = ButtonControl_FindIcon("NSArrowBackground");
	lootArrowBackground = ButtonControl_FindIcon("LootArrowBackground");
	waypointArrowBackground = ButtonControl_FindIcon("WaypointArrowBackground");
	playerArrowBackground = ButtonControl_FindIcon("PlayerArrowBackground");
	smallFont = Font::FindFont("HudSmall");
	playerNameFont = Font::FindFont("PlayerName");

	// The waypoint's and the objective's labels, twice the waypoint
	// reticle's width.
	wchar_t buffer[128];
	if (!LoadResourceString(resourceModule, IDS_WAYPOINT, buffer, 128))
		buffer[0] = 0;
	SetUpLabel(waypointLabel, smallFont, waypointReticleWidth * 2.0f, buffer);
	if (!LoadResourceString(resourceModule, IDS_OBJECTIVE_LABEL, buffer, 128))
		buffer[0] = 0;
	SetUpLabel(objectiveLabel, smallFont, waypointReticleWidth * 2.0f, buffer);

	nameObject = 0;
	nameUnits = -1;
	nameVisited = -1;
	rank = -1;
	nameTime = 0.0f;
	aim = Vector(0.0f, 0.0f, 0.0f);
	aimAtMark = false;
	aimAttitude = 0;
	lastTargetID = 0;
	zoomTime = 0.0f;
	clickTaken = false;
}

HUD_Targetable_Objects::~HUD_Targetable_Objects()
{
	targetableObjects = nullptr;
}

void HUD_Targetable_Objects::set_target(IObjRW* object)
{
	HUDItem::set_target(object);
	scanner = nullptr;
	if (target.get())
	{
		CShip* ship = CShip::cast(static_cast<GameObject*>(target.get())->cobj);
		scanner = CEScanner::cast(ship->equipManager.FindFirst(CEquip::SCANNER_TYPE));
	}
}

bool HUD_Targetable_Objects::setup(Win3D* parent, MsgArg param)
{
	move_to(transform.translation);
	if (!WinControl::setup(parent, param))
		return false;
	add(USER_BUTTON0);
	return true;
}

Vector HUD_Targetable_Objects::get_aim()
{
	return aim;
}

void HUD_Targetable_Objects::hide_indicators()
{
	missileAlarm->hide();
	trailingIndicator->hide();
	radiationAlarm->hide();
	lagIndicator->hide();
}

// ---- Each frame ---------------------------------------------------------

void HUD_Targetable_Objects::render(ICamera* camera, float dt)
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_HUD) || !Mouse_IsEnabled() || !Space_GetPlayer())
	{
		hide_indicators();
		return;
	}

	hoverPlace = nullptr;
	GameObject* player = Space_GetPlayer();
	pick = Space_PickScreen(GetCurrentCamera(), static_cast<float>(MousePosition.x),
		static_cast<float>(MousePosition.y), player->cobj, true);
	leadMarks.clear();
	make_places();
	draw_listed();
	draw_places();
	gather_lead_marks();
	CShip* ship = CShip::cast(player->cobj);
	if (ship && !ship->is_using_tradelane() && !ship->is_cruise_active())
		draw_lead_marks();
	update_aim();
	update_missile_alarm();
	update_trailing_indicator();
	update_radiation();
	update_lag_indicator();

	// What is under the mouse counts beyond the scanner's range only when the
	// scanner reaches less than a ship without one.
	float range = defaultScannerRange;
	if (scanner)
		range = scanner->GetRadarRange();
	bool limited = false;
	float reach = 1.0e30f;
	if (range < defaultScannerRange)
	{
		reach = range;
		limited = true;
	}

	// The cursor: the attitude of the object under the mouse (a cross for
	// none, a cloaked one or one out of range; an arrow over a window), the
	// fire cursors over a lead mark.
	Win3D* over = Win3D_GetMouseOver();
	int attitude = 0;
	bool cross = true;
	if (!over)
	{
		if (hoverIndex < 0)
		{
			if (pickedObject)
			{
				GameObject* object = ObjDB_FindByID(pickedObject->get_id(), OBJDB_ANY);
				if (object)
				{
					attitude = NeuroNet_GetAttitude(Ship::cast(player), object);
					cross = false;
				}
				if (limited && SurfaceDistance(pickedObject, player) > reach)
					cross = true;
				CEqObj* eq = CEqObj::cast(pickedObject);
				if (eq && eq->is_cloaked())
					cross = true;
			}
		}
		else
		{
			GameObject* object = static_cast<GameObject*>(list->list[hoverIndex].get());
			if (object)
			{
				CSolar* solar = CSolar::cast(object->cobj);
				if (solar && !solar->GetParentNickname().IsEmpty())
				{
					GameObject* parent = ObjDB_FindByID(solar->GetParentNickname().get_id(), OBJDB_SOLAR);
					if (parent)
						object = parent;
				}
				attitude = NeuroNet_GetAttitude(Ship::cast(player), object);
				CEqObj* eq = CEqObj::cast(object->cobj);
				if (!eq || !eq->is_cloaked())
					cross = false;
			}
		}
	}
	if (cross && over)
		Mouse_SetCursor("Arrow", false);
	else
	{
		if (cross)
		{
			if (!aimAtMark)
				Mouse_SetCursor("Cross", false);
		}
		else if (attitude == -1)
			Mouse_SetCursor("hostile", false);
		else if (attitude == 0)
			Mouse_SetCursor("neutral", false);
		else if (attitude == 1)
			Mouse_SetCursor("friendly", false);
		if (aimAtMark)
		{
			if (aimAttitude == -1)
				Mouse_SetCursor("fire", false);
			else if (aimAttitude == 0)
				Mouse_SetCursor("fire_neutral", false);
			else if (aimAttitude == 1)
				Mouse_SetCursor("fire_friendly", false);
		}
	}

	// The tool tip of the object under the mouse: an unvisited solar's type,
	// else its text.
	if (ToolTip_IsRequested() || over || NeuroNet_IsUnavailable() || !HUD_IsShown() || HUD_IsMouseSteering())
		return;
	ToolTipInfo tip;
	if (hoverIndex < 0)
	{
		if (!pickedObject)
			return;
		if (limited && SurfaceDistance(pickedObject, player) > reach)
			return;
		CEqObj* eq = CEqObj::cast(pickedObject);
		if (eq && eq->is_cloaked())
			return;
		if (HUD_IsUnvisitedSolar(pickedObject))
		{
			tip.ids = HUD_GetTypeName(pickedObject);
			if (tip.ids)
			{
				tip.id = ~pickedObject->get_id();
				ToolTip_Request(tip);
			}
		}
		else if (HUD_Targetable_Objects_GetText(pickedObject, tip.text, pickedObject->GetOwnerPlayer() ? 1 : 2, true))
		{
			tip.id = pickedObject->get_id();
			tip.ids = Ship_GetObjectName(pickedObject);
			ToolTip_Request(tip);
		}
		return;
	}
	GameObject* object = static_cast<GameObject*>(list->list[hoverIndex].get());
	if (!object)
		return;
	CSimple* simple = CSimple::cast(object->cobj);
	if (!simple)
		return;
	simple = ParentOf(simple);
	if (!simple)
		return;
	CEqObj* eq = CEqObj::cast(simple);
	if (eq && eq->is_cloaked())
		return;
	if (HUD_IsUnvisitedSolar(simple))
	{
		tip.ids = HUD_GetTypeName(simple);
		if (tip.ids)
		{
			tip.id = simple->get_id();
			ToolTip_Request(tip);
		}
	}
	else if (HUD_Targetable_Objects_GetText(simple, tip.text, simple->GetOwnerPlayer() ? 1 : 2, true))
	{
		tip.id = simple->get_id();
		tip.ids = Ship_GetObjectName(simple);
		ToolTip_Request(tip);
	}
}

// ---- The places ---------------------------------------------------------

bool HUD_Targetable_Objects::get_screen_place(const Vector& position, float radius, Vector& screen, float& size,
	float& distance)
{
	ICamera* camera = GetCurrentCamera();
	Vector view = camera->get_inverse_transform().rotate_translate(position);
	bool onScreen = false;
	if (-view.z >= camera->get_znear() && static_cast<EngineCamera*>(camera)->vector_to_screen(screen, position))
	{
		onScreen = ClampToScreen(screen);
		screen.z = 0.0f;
	}
	distance = (Space_GetPlayer()->get_position() - position).magnitude();
	if (onScreen)
	{
		// The mark's size by how many radii away the object is.
		float radii = distance / radius * 10.0f;
		float scale = radii < 100.0f ? 10.0f * radii + 2000.0f : 3000.0f;
		size = scale / radii;
		if (size < MARK_MIN_SIZE)
			size = MARK_MIN_SIZE;
		else if (size > MARK_MAX_SIZE)
			size = MARK_MAX_SIZE;
	}
	return onScreen;
}

void HUD_Targetable_Objects::make_places()
{
	list = &scanner->scanList;
	places.clear();
	GameObject* player = Space_GetPlayer();
	CShip* ship = player ? CShip::cast(player->cobj) : nullptr;

	// The first waypoint of this system (at its object, if it has one).
	waypointPlace.shown = false;
	waypointPlace.valid = false;
	waypointPlace.id = 0;
	if (Player_GetWaypointCount() > 0)
	{
		PlayerWaypoint* waypoint = Player_GetWaypoint(0);
		if (waypoint && waypoint->system == Player_GetSystem())
		{
			Vector position = waypoint->pos;
			float radius = 40.0f;
			if (waypoint->object)
			{
				GameObject* object = ObjDB_FindByID(waypoint->object, OBJDB_ANY);
				if (object)
				{
					waypointPlace.id = waypoint->object;
					radius = object->cobj->radius;
					position = object->cobj->transform.get_position();
				}
			}
			waypointPlace.valid = true;
			waypointPlace.worldPosition = position;
			waypointPlace.shown = get_screen_place(position, radius, waypointPlace.position, waypointPlace.radius,
				waypointPlace.depth);
			if (waypointPlace.radius < 30.0f)
				waypointPlace.radius = 30.0f;
		}
	}

	// The first objective's location in this system.
	objectivePlace.shown = false;
	objectivePlace.valid = false;
	objectivePlace.id = 0;
	if (Player_GetObjectiveCount() > 0)
	{
		MissionObjective* objective = Player_GetObjective(0);
		Vector position;
		unsigned int system;
		if (objective && objective->get_location(position, system) && system == Player_GetSystem())
		{
			objectivePlace.valid = true;
			objectivePlace.worldPosition = position;
			GameObject* object = objective->get_object();
			objectivePlace.id = object ? object->get_id() : 0;
			objectivePlace.shown = get_screen_place(position, 40.0f, objectivePlace.position, objectivePlace.radius,
				objectivePlace.depth);
			if (objectivePlace.radius < 30.0f)
				objectivePlace.radius = 30.0f;
		}
	}

	// The listed objects' places; the mark under the mouse chosen (the last
	// one listed, of equal marks the nearer).
	float bestDistance = 0.0f;
	hoverSize = 1e8f;
	hoverIndex = -1;
	pickedObject = nullptr;
	for (int i = 0; i < list->count; i++)
	{
		// One place per list entry, an empty one for an object that is gone:
		// every reader indexes the places by the list's index. (As shipped
		// a gone object got no place, which shifted the later places and
		// let the readers run past the end.)
		places.emplace_back();
		TargetablePlace& place = places.back();
		IObjRW* object = list->list[i].get();
		if (!object)
			continue;
		if (!ship)
			continue;

		place.worldPosition = object->get_position();
		place.objective = objectivePlace.valid && object->get_id() == objectivePlace.id;
		place.waypoint = waypointPlace.valid && object->get_id() == waypointPlace.id;
		place.id = object->get_id();
		unsigned int type;
		if (object->get_type(type))
			continue;
		CShip* other = CShip::cast(const_cast<CObject*>(object->cobject()));
		if (other && other->is_player())
			place.playerShip = true;
		if (type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE))
			continue;
		int kind = OBJDB_ANY;
		if (type & OBJ_SHIPS)
			kind = OBJDB_SHIP;
		else if (type & OBJ_SOLARS)
			kind = OBJDB_SOLAR;
		else if (type & OBJ_LOOT)
			kind = OBJDB_LOOT;
		if (kind != OBJDB_ANY)
		{
			Simple* simple = static_cast<Simple*>(ObjDB_FindByID(object->get_id(), kind));
			if (simple)
				place.listed = simple->listed;
		}

		Vector position = object->get_center_of_mass();
		float radius = object->cobject()->hierarchy_radius();
		Vector screen;
		float size;
		float distance;
		place.flags = type;
		if (get_screen_place(position, radius, screen, size, distance))
		{
			place.position = screen;
			place.radius = size;
			place.depth = distance;
			place.shown = true;
			if (MousePosition.x >= screen.x - size && MousePosition.x <= screen.x + size &&
				MousePosition.y >= screen.y - size && MousePosition.y <= screen.y + size)
			{
				if (size == hoverSize && distance > bestDistance)
					continue;
				hoverIndex = i;
				bestDistance = distance;
				hoverSize = size;
			}
		}
		else
		{
			place.shown = false;
			place.depth = distance;
		}
	}

	if (hoverIndex >= 0)
	{
		places[hoverIndex].underMouse = true;
		return;
	}

	// Else the object picked under the mouse, if it is near enough (a docked
	// solar's parent instead), and its mark if it is listed.
	if (!ship)
		return;
	CSimple* simple = CSimple::cast(pick.object);
	if (!simple || (simple->type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE)))
		return;
	Vector center;
	float radius = simple->get_physical_radius_r(center);
	float distance = (center - player->get_position()).magnitude();
	if (!(distance / radius < PICK_RADII))
		return;
	simple = ParentOf(simple);
	if (!simple)
		return;
	pickedObject = simple;
	unsigned int id = simple->get_id();
	for (int j = 0; j < list->count; j++)
	{
		IObjRW* object = list->list[j].get();
		if (object && object->get_id() == id)
		{
			hoverIndex = j;
			places[j].underMouse = true;
			return;
		}
	}
}

void HUD_Targetable_Objects::draw_listed()
{
	GameObject* player = Space_GetPlayer();
	if (!scanner || !player)
		return;
	CShip* ship = CShip::cast(player->cobj);
	if (!ship)
		return;
	IObjRW* target = ship->get_target();
	unsigned int targetId = target ? target->get_id() : 0;

	glDisable(GL_LIGHTING);
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_FOG);
	EngineLight::disable_all();
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
	glEnable(GL_BLEND);
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);

	for (int i = 0; i < list->count; i++)
	{
		IObjRW* object = list->list[i].get();
		if (!object)
			continue;
		TargetablePlace& place = places[i];
		if (!place.flags || object->get_id() == targetId || place.objective)
			continue;

		RGBA color = colorLightBlue;
		unsigned int flags = place.flags;
		bool hostile = false;
		if (player->kind == OBJDB_SHIP)
		{
			color = NeuroNet_GetObjectColor(player, static_cast<GameObject*>(object));
			if (NeuroNet_GetAttitude(player, static_cast<GameObject*>(object)) == -1)
				hostile = true;
		}
		if (flags & OBJ_LOOT)
			color = colorWhite;
		if (place.underMouse)
		{
			if (!NeuroNet_IsUnavailable())
				color = BlinkColor(color);
		}
		else
		{
			// Yellow while it speaks; fading with the distance (loot to
			// half).
			if (HUD_Comm_IsSpeaker(object->get_id()))
				color = colorYellow;
			float alpha = 1.25f - place.depth * 0.0004f;
			if (flags & OBJ_LOOT)
				alpha *= 0.5f;
			if (alpha < 0.0f)
				alpha = 0.0f;
			else if (alpha > 1.0f)
				alpha = 1.0f;
			color.a = static_cast<BYTE>(color.a * alpha);
		}
		if ((flags & (OBJ_SHIPS | OBJ_LOOT)) || place.objective || place.listed)
			draw_mark(place, color, hostile, place.listed);

		// The lead-fire mark of a hostile ship, a missile homing on the
		// player's ship or a mine.
		if (!place.shown)
			continue;
		if (flags & OBJ_SHIPS)
		{
			if (!hostile)
				continue;
		}
		else if (flags & OBJ_GUIDED)
		{
			IObjRW* itsTarget = nullptr;
			object->get_target(itsTarget);
			if (!itsTarget || itsTarget->get_id() != player->get_id())
				continue;
		}
		else if (!(flags & OBJ_MINE))
			continue;
		AddLeadMark(leadMarks, ship, object);
	}
}

void HUD_Targetable_Objects::draw_mark(const TargetablePlace& place, const RGBA& color, bool hostile, bool listed)
{
	float radius = place.radius;
	if (radius == 0.0f)
		return;
	Vector position = place.position;
	const Vector corners[4] =
	{
		Vector(-radius, -radius, 0.0f) + position,
		Vector(radius, -radius, 0.0f) + position,
		Vector(radius, radius, 0.0f) + position,
		Vector(-radius, radius, 0.0f) + position,
	};
	DWORD argb = ColorToARGB(color);
	DWORD rgb = argb & 0x00FFFFFF;

	// The cuts and the brackets' arms: 0.2 of the side at the smallest mark,
	// 0.05 at the largest.
	float f = 0.2f - (radius - MARK_MIN_SIZE) * 0.15f / (MARK_MAX_SIZE - MARK_MIN_SIZE);
	auto along = [f](const Vector& from, const Vector& to)
	{
		return (to - from) * f + from;
	};
	if (hostile)
	{
		// Each corner cut off; a listed object's sides joined (the left side's
		// ends and the right side's, one pixel lower at the top).
		Vector left1 = along(corners[0], corners[3]);
		WireControls_AddScreenLine(along(corners[0], corners[1]), left1, argb, rgb, 2.0f);
		Vector right2 = along(corners[2], corners[1]);
		WireControls_AddScreenLine(along(corners[2], corners[3]), right2, argb, rgb, 2.0f);
		right2.y += 1.0f;
		Vector right1 = along(corners[1], corners[2]);
		WireControls_AddScreenLine(along(corners[1], corners[0]), right1, argb, rgb, 2.0f);
		Vector left2 = along(corners[3], corners[0]);
		WireControls_AddScreenLine(left2, along(corners[3], corners[2]), argb, rgb, 2.0f);
		left2.y += 1.0f;
		if (listed)
		{
			WireControls_AddScreenLine(left1, left2, argb, rgb, 2.0f);
			WireControls_AddScreenLine(right1, right2, argb, rgb, 2.0f);
		}
	}
	else
	{
		// Each corner bracketed: an arm along each of its sides.
		auto bracket = [&](int corner, int first, int second)
		{
			WireControls_AddScreenLine(along(corners[corner], corners[first]), corners[corner], argb, rgb, 2.0f);
			WireControls_AddScreenLine(corners[corner], along(corners[corner], corners[second]), argb, rgb, 2.0f);
		};
		bracket(0, 1, 3);
		bracket(2, 3, 1);
		bracket(1, 0, 2);
		bracket(3, 0, 2);
	}

	// Chevrons at the sides: a player's ship's (blue when it is listed), a
	// listed object's.
	float half = f * radius;
	float width = half + half;
	if (place.playerShip)
	{
		if (listed)
		{
			argb = D3DCOLOR_ARGB(color.a, 0, 0, 0xFF);
			rgb = D3DCOLOR_ARGB(0, 0, 0, 0xFF);
		}
		float height = width * 0.25f;
		DrawChevron(position, -radius, half, width, height, argb, rgb);
		DrawChevron(position, radius, half, -width, height, argb, rgb);
	}
	else if (listed)
	{
		DrawChevron(position, -radius, half, width, half, argb, rgb);
		DrawChevron(position, radius, half, -width, half, argb, rgb);
	}
}

void HUD_Targetable_Objects::draw_diamond(const TargetablePlace& place, const RGBA& color)
{
	float radius = place.radius;
	const Vector& position = place.position;
	const Vector points[4] =
	{
		position + Vector(0.0f, radius, 0.0f),
		position + Vector(radius, 0.0f, 0.0f),
		position + Vector(0.0f, -radius, 0.0f),
		position + Vector(-radius, 0.0f, 0.0f),
	};
	DWORD argb = ColorToARGB(color);
	DWORD rgb = argb & 0x00FFFFFF;
	for (int i = 0; i < 4; i++)
		WireControls_AddScreenLine(points[i], points[(i + 1) % 4], argb, rgb, 2.0f);
}

void HUD_Targetable_Objects::draw_places()
{
	rangeText->handle_message(WIN_HIDE, 0, 0);
	hoverObjectID = 0;
	glCamera(&interfaceCamera);
	GameObject* player = Space_GetPlayer();
	if (scanner && player)
	{
		CShip* ship = CShip::cast(player->cobj);
		if (!ship)
			return;

		// The target; whether it is at the waypoint's or the objective's
		// position (those get no marks of their own then).
		bool waypointTarget = false;
		bool objectiveTarget = false;
		bool special = false;
		bool listed = false;
		IObjRW* target = ship->get_target();
		unsigned int targetId = 0;
		if (target)
		{
			targetId = target->get_id();
			if (lastTargetID != targetId)
			{
				zoomTime = 0.0f;
				lastTargetID = targetId;
			}
			if (waypointPlace.valid && target->get_position() == waypointPlace.worldPosition)
				waypointTarget = listed = special = true;
			if (objectivePlace.valid && target->get_position() == objectivePlace.worldPosition)
				objectiveTarget = listed = special = true;
		}
		else
			lastTargetID = 0;

		// The waypoint's and the objective's diamonds with their labels under
		// them, or their arrows.
		if (!waypointTarget && waypointPlace.valid)
		{
			if (waypointPlace.shown)
			{
				draw_diamond(waypointPlace, waypointColor);
				Vector position = interfaceCamera.screen_to_view(waypointPlace.position.x,
					waypointPlace.position.y - waypointPlace.radius * 1.1f);
				position *= -1.0f / position.z;
				DrawLabel(rangeText, &waypointLabel, position);
			}
			else
				draw_edge_arrow(&waypointPlace);
		}
		if (!objectiveTarget && objectivePlace.valid)
		{
			if (objectivePlace.shown)
			{
				draw_diamond(objectivePlace, waypointColor);
				Vector position = interfaceCamera.screen_to_view(objectivePlace.position.x,
					objectivePlace.position.y - objectivePlace.radius * 1.1f);
				position *= -1.0f / position.z;
				DrawLabel(rangeText, &objectiveLabel, position);
			}
			else
				draw_edge_arrow(&objectivePlace);
		}

		// The listed objects: on the screen the target's reticle and the
		// players' ships' labels (nearer than 3000); off it their arrows.
		for (int i = 0; i < list->count; i++)
		{
			IObjRW* object = list->list[i].get();
			TargetablePlace& place = places[i];
			if (!object)
				continue;
			bool isTarget = object->get_id() == targetId;
			if (isTarget)
				listed = true;
			if (!place.shown)
			{
				draw_object_arrow(object, &place, isTarget);
				continue;
			}
			if (isTarget)
			{
				if (!special)
					draw_target_place(object, &place);
				continue;
			}
			if (!place.playerShip || !(place.depth < 3000.0f))
				continue;
			Vector position = interfaceCamera.screen_to_view(place.position.x, place.position.y - place.radius - 2.0f);
			position *= -1.0f / position.z;
			CShip* other = CShip::cast(const_cast<CObject*>(object->cobject()));
			if (!other)
				continue;

			// The label is made once per ship: its faction's short name and
			// its pilot's.
			auto [it, added] = playerLabels.try_emplace(other->get_id());
			if (added)
			{
				unsigned int shortName = 0;
				unsigned int affiliation;
				if (!Reputation::Vibe::GetAffiliation(other->get_vibe(), affiliation, false))
					shortName = Reputation::get_short_name(affiliation);
				wchar_t name[256];
				name[0] = 0;
				if (HUD_IsShownFaction(shortName))
					AppendFaction(name, shortName);
				wcscat(name, reinterpret_cast<const wchar_t*>(other->get_pilot_name()));
				SetUpLabel(it->second, playerNameFont, LABEL_WIDTH, name);
			}
			DrawLabel(rangeText, &it->second, position);
		}

		// A target that is not listed (or is the waypoint's / objective's)
		// gets a place of its own.
		if (!listed || special)
		{
			target = ship->get_target();
			if (target)
			{
				TargetablePlace place;
				target->get_type(place.flags);
				place.worldPosition = target->get_position();
				if (place.flags & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT))
				{
					Simple* simple = static_cast<Simple*>(ObjDB_FindByID(target->get_id(), OBJDB_ANY));
					if (simple)
						place.listed = simple->listed;
				}
				CShip* other = CShip::cast(const_cast<CObject*>(target->cobject()));
				if (other && other->is_player())
					place.playerShip = true;
				Vector position = target->get_center_of_mass();
				float radius = target->cobject()->hierarchy_radius();
				Vector screen;
				float size;
				float distance;
				bool shown = get_screen_place(position, radius, screen, size, distance);
				if (shown)
				{
					place.position = screen;
					place.radius = size;
				}
				place.depth = distance;
				place.objective = objectivePlace.valid && target->get_position() == objectivePlace.worldPosition;
				place.waypoint = waypointPlace.valid && target->get_position() == waypointPlace.worldPosition;
				if (shown)
					draw_target_place(target, &place);
				else
					draw_object_arrow(target, &place, true);
			}
		}
	}
	rangeText->handle_message(WIN_HIDE, 1, 0);
}

void HUD_Targetable_Objects::draw_distance(float closing, int distance, const Vector& position)
{
	int range = distance;
	if (closing > 0.0f)
	{
		range = static_cast<int>(distance - closing);
		if (range < 0)
			range = 0;
	}
	char text[256];
	if (range <= 2000)
		sprintf(text, "%d M", range);
	else
	{
		int thousands = range / 1000;
		sprintf(text, "%d.%d K", thousands, (range - thousands * 1000) / 100);
	}
	rangeText->set_text_ascii(text);
	rangeText->handle_message(WIN_SET_POSITION, reinterpret_cast<MsgArg>(&position), 0);
	rangeText->draw();
}

void HUD_Targetable_Objects::draw_target_place(IObjRW* object, TargetablePlace* place)
{
	// No reticle for a ship without an affiliation.
	unsigned int flags = place->flags;
	if (flags & OBJ_SHIPS)
	{
		CShip* ship = CShip::cast(const_cast<CObject*>(object->cobject()));
		if (!ship)
			return;
		unsigned int affiliation;
		if (Reputation::Vibe::GetAffiliation(ship->get_vibe(), affiliation, false))
			return;
	}
	// The contact list's waypoint or objective is drawn as a waypoint.
	bool marked = false;
	if (ContactList_IsWaypointOrObjective(object->get_id()))
	{
		flags = OBJ_WAYPOINT;
		marked = true;
	}
	GameObject* player = Space_GetPlayer();
	bool speaking = HUD_Comm_IsSpeaker(object->get_id());
	bool hats = place->listed || place->objective;

	// The reticle's scale by the mark's size; zoomed in (from the corners'
	// and the hats' offsets 0) over the first 0.3 s of a new target.
	Vector corner(0.08f, 0.05f, 0.0f);
	Vector offset(0.091f, 0.0f, 0.0f);
	float scale = 1.0f - (1.0f - place->radius / MARK_MAX_SIZE) * 0.25f;
	if (zoomTime < ZOOM_TIME)
	{
		if (zoomTime == 0.0f)
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TARGET_EXPAND_BRACKETS);
		zoomTime += static_cast<float>(Timing_GetDelta());
		float zoom = zoomTime / ZOOM_TIME;
		if (zoom < 1.0f)
		{
			if (scale > 0.25f)
				scale = (scale - 0.25f) * zoom + 0.25f;
			corner *= zoom;
			offset *= zoom;
		}
	}

	Vector position = interfaceCamera.screen_to_view(place->position.x, place->position.y);
	position *= -1.0f / position.z;
	Transform transform;
	transform.set_identity();
	transform.scale(scale);
	transform.translation = position;

	bool waypoint = (flags & OBJ_WAYPOINT) != 0;
	RGBA color = waypoint || place->objective ? waypointColor : MarkColor(object);
	if (speaking)
		color = colorYellow;

	// The four corners, or the waypoint's target faded towards the screen's
	// centre; the hats of a listed object or the objective's.
	if (!waypoint && currentTargetCorner)
	{
		Vector mirrored(-corner.x, corner.y, corner.z);
		float size = scale * 0.04f;
		ButtonControl_DrawIcon(currentTargetCorner, corner + position, color, size, 1, 0.0f);
		ButtonControl_DrawIcon(currentTargetCorner, position - corner, color, size, 2, 0.0f);
		ButtonControl_DrawIcon(currentTargetCorner, mirrored + position, color, size, 0, 0.0f);
		ButtonControl_DrawIcon(currentTargetCorner, position - mirrored, color, size, 3, 0.0f);
	}
	else if (waypoint && waypointTarget)
	{
		float size = scale * 0.25f;
		float fade = ((position.x * position.x + position.y * position.y) * 4.0f - 0.01f) / 0.29f;
		if (fade > 1.0f)
			fade = 1.0f;
		else if (fade < 0.0f)
			fade = 0.0f;
		RGBA faded = color;
		faded.a = static_cast<BYTE>(fade * 255.0f + (1.0f - fade) * 150.0f);
		ButtonControl_DrawIcon(waypointTarget, position, faded, size, 0, 0.0f);
	}
	if (hats && !waypoint)
	{
		ButtonControl_DrawIcon(currentTargetHat, position - offset, color, 0.04f, 0, 0.0f);
		ButtonControl_DrawIcon(currentTargetHat, position + offset, color, 0.04f, 1, 0.0f);
	}

	// The hull and shield bars (a waypoint's reticle a little lower and to
	// the right).
	Bars bars(object);
	if (waypoint)
		transform.translation += Vector(0.003f, -0.04f, 0.0f);
	glWorldTransform(nullptr, transform * interfaceCamera.transform);
	bars.draw(reticleHullBar, reticleShieldBar, false);

	const float height = reticleBox[3];
	if (place->flags & OBJ_WAYPOINT)
	{
		// A waypoint: its distance and its label.
		Vector at = position;
		at.y = scale * (height * 0.4f) + position.y;
		draw_distance(0.0f, static_cast<int>(place->depth), at);
		Vector label = position;
		label.y = scale * (height * 0.8f) + position.y;
		DrawLabel(rangeText, place->waypoint ? &waypointLabel : &objectiveLabel, label);
		return;
	}

	// Another: the distance to its surface, its name, the objective's label,
	// a ship's rank and a lead-fire mark.
	Vector at = position;
	at.y = height * 0.4f * scale + position.y;
	float closing = 0.0f;
	if (object->cobject())
		closing = object->cobject()->hierarchy_radius();
	draw_distance(closing, static_cast<int>(place->depth), at);

	CShip* ship = CShip::cast(const_cast<CObject*>(object->cobject()));
	CSimple* simple = CSimple::cast(const_cast<CObject*>(object->cobject()));
	bool isPlayer = ship && ship->ownerPlayer;
	if (simple)
	{
		// The name is made again when the target, its loot's units or its
		// visited state changes; a trade lane ring's (which depends on the
		// player's side of the ring) after a while.
		int units = 1;
		CLoot* loot = CLoot::cast(simple);
		if (loot)
			units = loot->units;
		int visited = HUD_IsUnvisitedSolar(simple) ? 0 : 1;
		bool ring = (simple->type & OBJ_TRADELANE_RING) != 0;
		bool gate = (simple->type & OBJ_JUMP_GATE) != 0;
		if (nameObject != simple->get_id() || nameUnits != units || visited != nameVisited)
		{
			CEqObj* eq = CEqObj::cast(simple);
			bool based = eq && eq->is_base();
			WString name;
			if (HUD_Targetable_Objects_GetText(simple, name, ship || based || ring || gate ? 1 : 0, false))
			{
				wchar_t text[256];
				text[0] = 0;
				if (!ship)
				{
					if (!visited)
					{
						wchar_t buffer[128];
						if (!LoadResourceString(resourceModule, HUD_GetTypeName(simple), buffer, 128))
							buffer[0] = 0;
						wcscpy(text, buffer);
					}
					else
						wcscat(text, name.str);
				}
				else
				{
					unsigned int affiliation;
					if (!Reputation::Vibe::GetAffiliation(ship->get_vibe(), affiliation, false))
					{
						unsigned int shortName = Reputation::get_short_name(affiliation);
						if (HUD_IsShownFaction(shortName))
							AppendFaction(text, shortName);
					}
					wcscat(text, name.str);
				}
				nameObject = simple->get_id();
				nameUnits = units;
				nameVisited = visited;
				nameTime = 0.0f;
				if (isPlayer)
					SetUpLabel(playerNameLabel, playerNameFont, LABEL_WIDTH, text);
				else
					SetUpLabel(nameLabel, smallFont, LABEL_WIDTH, text);
			}
			else
			{
				nameUnits = -1;
				nameVisited = -1;
				nameObject = 0;
				nameTime = 0.0f;
				(isPlayer ? playerNameLabel : nameLabel).clear();
			}
		}
		if (ring)
		{
			nameTime += static_cast<float>(Timing_GetDelta());
			if (nameTime > 10.0f)
				nameObject = 0;
		}
		Vector named = position;
		named.y = height * 0.55f * scale + position.y;
		if (marked)
			named.y += 0.03f;
		DrawLabel(rangeText, isPlayer ? &playerNameLabel : &nameLabel, named);
		if (place->objective)
		{
			named = position;
			named.y = (marked ? height : height * 0.7f) * scale + position.y;
			DrawLabel(rangeText, &objectiveLabel, named);
		}
	}
	if (ship)
	{
		int toughness = object->get_toughness();
		if (toughness != rank)
		{
			wchar_t buffer[128];
			buffer[0] = 0;
			if (toughness >= 0 && toughness < 10000)
			{
				swprintf(buffer, 128, L"%d", toughness);
				rank = toughness;
			}
			SetUpLabel(rankLabel, smallFont, LABEL_WIDTH, buffer);
		}
		Vector ranked = position;
		ranked.y = height * 0.34f * scale + position.y;
		ranked.x = reticleBox[2] * 0.37f * scale + ranked.x;
		DrawLabel(rangeText, &rankLabel, ranked);
	}
	if (!(place->flags & OBJ_SOLARS))
		AddLeadMark(leadMarks, CShip::cast(player->cobj), object);
}

// ---- The arrows ---------------------------------------------------------

void HUD_Targetable_Objects::draw_edge_arrow(TargetablePlace* place)
{
	ICamera* camera = GetCurrentCamera();
	Vector local = CameraTransform(camera).inverse_rotate_translate(place->worldPosition);
	Vector edge = EdgePoint(local, ARROW_DEPTH, EDGE_ARROW_REACH, EDGE_ARROW_REACH);
	if (waypointArrow && waypointArrowBackground)
	{
		ButtonControl_DrawIcon(waypointArrowBackground, edge, ARROW_BACK_COLOR, 0.06f, 0, 0.0f);
		ButtonControl_DrawIcon(waypointArrow, edge, waypointColor, 0.06f, 0, 0.0f);
	}
	if (IsMouseOn(edge, ARROW_DEPTH, ARROW_MOUSE_SIZE))
	{
		hoverPlace = place;
		hoverObjectID = 0;
	}
}

void HUD_Targetable_Objects::draw_object_arrow(IObjRW* object, TargetablePlace* place, bool selected)
{
	// No arrow for a ship without an affiliation.
	if (place->flags & OBJ_SHIPS)
	{
		CShip* ship = CShip::cast(const_cast<CObject*>(object->cobject()));
		if (!ship)
			return;
		unsigned int affiliation;
		if (Reputation::Vibe::GetAffiliation(ship->get_vibe(), affiliation, false))
			return;
	}

	unsigned int flags = place->flags;
	bool player = place->playerShip;
	bool loot = (flags & OBJ_LOOT) != 0;
	bool speaking = HUD_Comm_IsSpeaker(object->get_id());
	bool hostile = place->listed || place->objective;
	bool waypoint = (flags & OBJ_WAYPOINT) != 0;
	float attitude = 0.0f;
	if (Space_GetPlayer())
		object->get_attitude_towards(attitude, Space_GetPlayer());

	// Unless it is the target: only what is listed, a player's ship or
	// hostile; no planets, docking rings or jump gates, not the waypoint's or
	// the objective's object.
	if (!selected)
	{
		if (!hostile && !player && !(attitude <= Reputation::HOSTILE_REPUTATION))
			return;
		if ((flags & (OBJ_PLANET | OBJ_DOCKING_RING | OBJ_JUMP_GATE)) || place->objective || place->waypoint)
			return;
	}
	else
	{
		if (ContactList_IsWaypointOrObjective(object->get_id()))
			waypoint = true;
		zoomTime = 0.0f;
	}

	// Faded out from 1500 on (loot from 500) over 1000.
	float fade = 1.0f;
	if (!selected)
	{
		float from = loot ? 500.0f : 1500.0f;
		if (place->depth > from)
			fade = 1.0f - (place->depth - from) * 0.001f;
	}
	if (fade < 0.0f)
		fade = 0.0f;
	if (fade > 1.0f)
		fade = 1.0f;
	BYTE alpha = static_cast<BYTE>(static_cast<int>(fade * 255.0f));
	RGBA dark = ARROW_BACK_COLOR;
	dark.a = alpha;
	glEnable(GL_BLEND);
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	EngineLight::disable_all();
	RGBA color = waypoint ? waypointColor : MarkColor(object);
	if (speaking)
		color = colorYellow;
	color.a = alpha;

	// The arrow at the screen's edge, turned towards the object.
	ICamera* camera = GetCurrentCamera();
	Vector local = CameraTransform(camera).inverse_rotate_translate(object->get_center_of_mass());
	Transform arrow(false);
	Matrix orientation = LookMatrix(Vector(local.x, local.y, 0.0f)) * RotateMatrix(Vector(0.0f, 0.0f, 180.0f));
	arrow.set_orientation(orientation);
	arrow.translation = EdgePoint(local, ARROW_DEPTH, OBJECT_ARROW_REACH_X, OBJECT_ARROW_REACH_Y);
	float heading = 0.0f;
	if (!waypoint)
	{
		Vector k = orientation.get_k();
		heading = HeadingAngle(k.x, k.y);
	}
	float angle = heading + PI - PI / 4.0f;

	if (!selected)
	{
		if (loot)
		{
			if (lootArrow && lootArrowBackground)
			{
				ButtonControl_DrawIcon(lootArrowBackground, arrow.translation, dark, 0.05f, 0, angle);
				ButtonControl_DrawIcon(lootArrow, arrow.translation, color, 0.05f, 0, angle);
			}
		}
		else if (!waypoint && !player)
		{
			if (nsTargetArrow && nsArrowBackground)
			{
				ButtonControl_DrawIcon(nsArrowBackground, arrow.translation, dark, 0.05f, 0, angle);
				ButtonControl_DrawIcon(nsTargetArrow, arrow.translation, color, 0.05f, 0, angle);
			}
		}
		if (player && playerArrow && playerArrowBackground)
		{
			ButtonControl_DrawIcon(playerArrowBackground, arrow.translation, dark, 0.05f, 0, angle);
			ButtonControl_DrawIcon(playerArrow, arrow.translation, color, 0.05f, 0, angle);
		}
	}

	if (!waypoint && !selected)
	{
		if (hostile && nsTargetHat)
			ButtonControl_DrawIcon(nsTargetHat, arrow.translation, color, 0.05f, 0, angle);
	}
	else if (waypoint)
	{
		// The waypoint's arrow, unturned (larger when it is the target); a
		// click on it targets the waypoint.
		if (waypointArrow && waypointArrowBackground)
		{
			float size = selected ? 0.1f : 0.05f;
			ButtonControl_DrawIcon(waypointArrowBackground, arrow.translation, dark, size, 0, 0.0f);
			ButtonControl_DrawIcon(waypointArrow, arrow.translation, color, size, 0, 0.0f);
			if (IsMouseOn(arrow.translation, ARROW_DEPTH, ARROW_MOUSE_SIZE))
			{
				hoverPlace = place;
				hoverObjectID = 0;
			}
		}
	}
	else
	{
		// The target's arrow, larger, with its hull and shield bars.
		if (currentTargetArrow && currentTargetArrowOutline && playerArrow && currentTargetArrowHat)
		{
			if (hostile)
				ButtonControl_DrawIcon(currentTargetArrowHat, arrow.translation, color, 0.1f, 0, angle);
			if (player)
			{
				ButtonControl_DrawIcon(playerArrowBackground, arrow.translation, dark, 0.1f, 0, angle);
				ButtonControl_DrawIcon(playerArrow, arrow.translation, color, 0.1f, 0, angle);
			}
			else
			{
				ButtonControl_DrawIcon(currentTargetArrow, arrow.translation, dark, 0.1f, 0, angle);
				ButtonControl_DrawIcon(currentTargetArrowOutline, arrow.translation, color, 0.1f, 0, angle);
			}
		}
		Bars bars(object);
		glWorldTransform(nullptr, arrow * interfaceCamera.transform);
		bars.draw(arrowHullBar, arrowShieldBar, true);
		return;
	}

	// A click on another's arrow targets the object.
	if (!selected && IsMouseOn(arrow.translation, ARROW_DEPTH, OBJECT_ARROW_MOUSE_SIZE))
	{
		hoverObjectID = place->id;
		hoverPlace = nullptr;
	}
}

// ---- The click ----------------------------------------------------------

bool HUD_Targetable_Objects::handle(int event)
{
	if (NeuroNet_IsUnavailable() || Win3D_GetMouseOver() || event != USER_BUTTON0)
		return false;
	if (HUD_IsMouseSteering() && !HUD_IsHidden())
		return false;
	// The target is chosen when the button goes down and handed to the ship
	// when it comes up (not after a double click).
	if (KeyMap_GetState()->down)
	{
		clickTaken = choose_click_target(true);
		return false;
	}
	if (KeyMap_GetState()->dblclick)
		return false;
	if (!targetID && !clickTaken)
		choose_click_target(false);
	clickTaken = false;
	if (!targetID)
		return false;
	HUD_TargetObject(targetID, targetSubObj);
	return true;
}

bool HUD_Targetable_Objects::choose_click_target(bool test)
{
	targetSubObj = SUBOBJ_ID_NONE;
	targetID = 0;
	GameObject* player = Space_GetPlayer();
	if (!player)
		return false;
	CObject* cobj = player->cobj;
	if (!cobj || (cobj->objectClass & CObject::CSHIP_OBJECT) != CObject::CSHIP_OBJECT)
		return false;

	// An object's arrow under the mouse.
	if (hoverObjectID)
	{
		targetID = hoverObjectID;
		targetSubObj = SUBOBJ_ID_NONE;
		return true;
	}

	// The waypoint's / objective's arrow (or its object's) under the mouse:
	// the contact list shows it.
	if (hoverPlace == &waypointPlace || (hoverPlace && hoverPlace->waypoint))
	{
		if (test)
			return false;
		ContactList_ShowWaypoint(0);
		return true;
	}
	if (hoverPlace == &objectivePlace || (hoverPlace && hoverPlace->objective))
	{
		if (test)
			return false;
		ContactList_ShowObjective(0);
		return true;
	}

	// The waypoint's / objective's diamond under the mouse, unless a smaller
	// mark is.
	make_places();
	auto isUnderMouse = [](const TargetablePlace& place)
	{
		return place.shown && MousePosition.x >= place.position.x - place.radius &&
			MousePosition.x <= place.position.x + place.radius && MousePosition.y >= place.position.y - place.radius &&
			MousePosition.y <= place.position.y + place.radius;
	};
	TargetablePlace* place = nullptr;
	if (isUnderMouse(waypointPlace))
		place = &waypointPlace;
	else if (isUnderMouse(objectivePlace))
		place = &objectivePlace;
	if (place && (hoverIndex < 0 || hoverSize > place->radius))
	{
		if (!test)
		{
			if (place == &waypointPlace)
				ContactList_ShowWaypoint(0);
			else
				ContactList_ShowObjective(0);
		}
		return !test;
	}

	if (hoverIndex >= 0 && list->list[hoverIndex].get())
	{
		// The mark under the mouse (a docked solar: its parent).
		IObjRW* object = list->list[hoverIndex].get();
		targetID = object->get_id();
		targetSubObj = SUBOBJ_ID_NONE;
		const CObject* picked = object->cobject();
		if (picked && (picked->objectClass & CObject::CSOLAR_OBJECT) == CObject::CSOLAR_OBJECT)
		{
			const CSolar* solar = static_cast<const CSolar*>(picked);
			if (!solar->GetParentNickname().IsEmpty())
			{
				GameObject* parent = ObjDB_FindByID(solar->GetParentNickname().get_id(), OBJDB_SOLAR);
				if (parent)
					targetID = parent->get_id();
			}
		}
	}
	else
	{
		// What is picked under the mouse, else a trade lane ring's square;
		// a hostile ship's circle when it is nearer.
		float nearest = FLT_MAX;
		ICamera* camera = GetCurrentCamera();
		PickResult picked = Space_PickScreen(camera, static_cast<float>(MousePosition.x),
			static_cast<float>(MousePosition.y), cobj, true);
		get_pick_target(picked, targetID, targetSubObj);
		if (targetID)
			nearest = picked.distance * picked.distance;
		else
		{
			GameObject* ring = find_ring_under_mouse();
			if (ring)
			{
				targetID = ring->get_id();
				nearest = (ring->get_position() - camera->get_position()).magnitude_squared();
			}
		}
		GameObject* hostile = find_hostile_under_mouse();
		if (hostile && (hostile->get_position() - camera->get_position()).magnitude_squared() < nearest)
		{
			targetID = hostile->get_id();
			GENERAL_WARNING("Used Hostile Pick Assistance!");
		}
	}
	return targetID != 0;
}

void HUD_Targetable_Objects::get_pick_target(const PickResult& pick, unsigned int& id, unsigned short& subObj)
{
	id = 0;
	subObj = SUBOBJ_ID_NONE;
	GameObject* player = Space_GetPlayer();
	CShip* ship = player ? CShip::cast(player->cobj) : nullptr;
	if (!ship)
		return;
	CSimple* simple = CSimple::cast(pick.object);
	if (!simple)
		return;

	// Within the scanner's range of its surface; a sun, a planet or a moon
	// from anywhere, the others within some of their radii.
	float range = defaultScannerRange;
	bool outOfRange = false;
	if (scanner)
		range = scanner->GetRadarRange();
	if (range < defaultScannerRange)
	{
		Vector center;
		float radius = simple->get_physical_radius_r(center);
		float distance = (center - ship->get_position()).magnitude();
		if (fabsf(distance - radius) > range)
			outOfRange = true;
	}
	if (!outOfRange && !(simple->type & (OBJ_ASTEROID | OBJ_NON_TARGETABLE)))
	{
		if (simple->type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN))
			id = simple->get_id();
		else
		{
			Vector center;
			float radius = simple->get_physical_radius_r(center);
			if ((center - ship->get_position()).magnitude() / radius < PICK_RADII)
				id = simple->get_id();
		}
	}

	// The sub-object of the part hit (a docked solar: its parent targeted).
	CEqObj* eq = CEqObj::cast(pick.object);
	if (!eq || outOfRange)
		return;
	CSolar* solar = CSolar::cast(eq);
	if (solar && !solar->GetParentNickname().IsEmpty())
	{
		GameObject* parent = ObjDB_FindByID(solar->GetParentNickname().get_id(), OBJDB_SOLAR);
		if (parent)
		{
			id = parent->get_id();
			return;
		}
	}
	subObj = eq->inst_to_subobj_id(pick.instance);
	if (subObj == SUBOBJ_ID_ROOT)
		subObj = SUBOBJ_ID_NONE;
}

GameObject* HUD_Targetable_Objects::find_ring_under_mouse()
{
	GameObject* found = nullptr;
	float nearest = 1e20f;
	for (GameObject* object = ObjDB_First(OBJDB_SOLAR); object; object = object->next)
	{
		const CSimple* simple = CSimple::cast(object->cobj);
		if (!simple || !(simple->type & OBJ_TRADELANE_RING))
			continue;
		Vector position = object->get_center_of_mass();
		float radius = object->cobj->hierarchy_radius();
		Vector screen;
		float size;
		float distance;
		if (get_screen_place(position, radius, screen, size, distance))
		{
			size += size;
			if (MousePosition.x >= screen.x - size && MousePosition.x <= screen.x + size &&
				MousePosition.y >= screen.y - size && MousePosition.y <= screen.y + size && distance < nearest)
			{
				found = object;
				nearest = distance;
			}
		}
	}
	if (nearest < 11000.0f)
		return found;
	return nullptr;
}

GameObject* HUD_Targetable_Objects::find_hostile_under_mouse()
{
	GameObject* player = Space_GetPlayer();
	if (!player)
		return nullptr;

	GameObject* found = nullptr;
	float nearest = FLT_MAX;
	float halfWidth = screenWidth * 0.5f;
	float halfHeight = screenHeight * 0.5f;
	float mouseX = (MousePosition.x - halfWidth) / screenWidth;
	float mouseY = (MousePosition.y - halfHeight) / screenHeight;
	for (int i = 0; i < list->count; i++)
	{
		GameObject* object = static_cast<GameObject*>(list->list[i].get());
		if (!object)
			continue;
		const TargetablePlace& place = places[i];
		if (place.shown && (place.flags & OBJ_FIGHTER) && NeuroNet_GetAttitude(player, object) == -1)
		{
			float dx = mouseX - (place.position.x - halfWidth) / screenWidth;
			float dy = mouseY - (place.position.y - halfHeight) / screenHeight;
			float radius = place.radius / screenWidth;
			if (dx * dx + dy * dy < radius * radius + HOSTILE_PICK_SLACK && place.depth < nearest)
			{
				found = object;
				nearest = place.depth;
			}
		}
	}
	return found;
}

// ---- The lead-fire marks and the aim ------------------------------------

void HUD_Targetable_Objects::gather_lead_marks()
{
	GameObject* player = Space_GetPlayer();
	if (!player)
		return;
	ICamera* camera = GetCurrentCamera();
	// The dynamic asteroids that stay, collide and are on the screen.
	for (GameObject* object = ObjDB_First(OBJDB_DYNAMIC_ASTEROID); object; object = object->next)
	{
		if (object->is_vanished())
			continue;
		if (!PhySys::GetCollisionState(object->cobj))
			continue;
		Vector screen(0.0f, 0.0f, 0.0f);
		if (!static_cast<EngineCamera*>(camera)->vector_to_screen(screen, object->get_position()))
			continue;
		if (!ClampToScreen(screen))
			continue;
		AddLeadMark(leadMarks, CShip::cast(player->cobj), object);
	}
}

void HUD_Targetable_Objects::draw_lead_marks()
{
	GameObject* player = Space_GetPlayer();
	IObjRW* target = nullptr;
	player->get_target(target);
	DWORD argb = ColorToARGB(colorRed);
	DWORD rgb = argb & 0x00FFFFFF;
	for (const LeadMark& mark : leadMarks)
	{
		IObjRW* object = mark.object.get();
		if (!object)
			continue;
		unsigned int type = 0;
		object->get_type(type);
		// A red cross: the target's six 640ths of the screen's width across,
		// a ship's (not a capital ship's), a missile's or a mine's two, none
		// for the others.
		float size = 0.0f;
		if (object == target)
			size = screenWidth * LEAD_MARK_UNIT * 6.0f;
		else if (type & ((OBJ_SHIPS & ~OBJ_CAPITAL) | OBJ_GUIDED | OBJ_MINE))
			size = screenWidth * LEAD_MARK_UNIT * 2.0f;
		if (size != 0.0f)
		{
			const Vector& at = mark.screen;
			WireControls_AddScreenLine(Vector(at.x - size, at.y, 0.0f), Vector(at.x + size, at.y, 0.0f), argb, rgb,
				2.0f);
			WireControls_AddScreenLine(Vector(at.x, at.y - size, 0.0f), Vector(at.x, at.y + size, 0.0f), argb, rgb,
				2.0f);
		}
	}
}

void HUD_Targetable_Objects::update_aim()
{
	GameObject* player = Space_GetPlayer();
	if (!player)
		return;
	aimAttitude = 0;
	unsigned int targetId = 0;
	IObjRW* target = nullptr;
	player->get_target(target);
	if (target)
		targetId = target->get_id();

	// The aim stops at a picked object that barely moves.
	bool stopAt = false;
	CSimple* simple = pick.object ? CSimple::cast(pick.object) : nullptr;
	if (simple && simple->get_velocity().magnitude_squared() < 25.0f &&
		(simple->type & (OBJ_SOLARS | OBJ_SHIPS | OBJ_LOOT)))
	{
		stopAt = true;
		GameObject* object = ObjDB_FindByID(simple->get_id(), OBJDB_ANY);
		if (object)
			aimAttitude = NeuroNet_GetAttitude(player, object);
	}

	// The lead mark nearest the camera within the mouse's reach (the
	// target's reaches further).
	ICamera* camera = GetCurrentCamera();
	const LeadMark* found = nullptr;
	float nearest = FLT_MAX;
	float range = stopAt ? pick.distance * pick.distance : FLT_MAX;
	int attitude = 0;
	float halfWidth = screenWidth * 0.5f;
	float halfHeight = screenHeight * 0.5f;
	float mouseX = (MousePosition.x - halfWidth) / screenWidth;
	float mouseY = (MousePosition.y - halfHeight) / screenHeight;
	for (const LeadMark& mark : leadMarks)
	{
		float reach = mark.object.get()->get_id() == targetId ? LEAD_REACH_TARGET : LEAD_REACH;
		float dx = mouseX - (mark.screen.x - halfWidth) / screenWidth;
		float dy = mouseY - (mark.screen.y - halfHeight) / screenHeight;
		float d = dx * dx + dy * dy;
		if (d < reach)
		{
			float distance = (mark.lead - camera->get_position()).magnitude_squared();
			if (distance < range)
			{
				range = distance;
				nearest = d;
				found = &mark;
				attitude = NeuroNet_GetAttitude(player, static_cast<GameObject*>(mark.object.get()));
			}
		}
	}

	aimAtMark = found != nullptr;
	Vector ray;
	if (found)
	{
		// At the mark itself when the mouse is right on it (unless the player
		// options' auto aim is 5), else along the mouse's ray as far as it.
		aimAttitude = attitude;
		if ((GetConfigOption(CONFIG_PLAYER) <= 0 || GetConfigOption(CONFIG_AUTO_AIM) != 5) &&
			nearest < LEAD_REACH_EXACT)
		{
			aim = found->lead;
			return;
		}
		camera->screen_to_point(ray, static_cast<float>(MousePosition.x), static_cast<float>(MousePosition.y));
		ray.normalize();
		aim = ray * (found->lead - camera->get_position()).magnitude() + camera->get_position();
	}
	else
	{
		// Along the mouse's ray at the farthest gun's range (1e10 without),
		// or at the picked object when it is nearer.
		camera->screen_to_point(ray, static_cast<float>(MousePosition.x), static_cast<float>(MousePosition.y));
		ray.normalize();
		float gunRange = 0.0f;
		if (!CShip::cast(player->cobj)->get_farthest_active_gun_range(gunRange))
			gunRange = 1e10f;
		if (stopAt && pick.distance < gunRange)
			aim = ray * pick.distance + camera->get_position();
		else
			aim = ray * gunRange + camera->get_position();
	}
}

// ---- The indicators -----------------------------------------------------

void HUD_Targetable_Objects::update_trailing_indicator()
{
	// Shown in the blink's on half while a ship trails the player's within
	// 500 (the first blink comes after a second).
	trailTime += static_cast<float>(Timing_GetDelta());
	if (trailTime < TRAIL_PERIOD)
		return;
	if (trailTime >= trailPeriod)
	{
		trailTime = 0.0f;
		trailPeriod = TRAIL_PERIOD;
		trailOff = !trailOff;
	}
	bool trailed = false;
	GameObject* player = Space_GetPlayer();
	CShip* ship = player ? CShip::cast(player->cobj) : nullptr;
	if (ship)
	{
		IBehaviorManager* behavior = ship->get_behavior_interface();
		if (behavior && behavior->get_closest_trailing_ship() < TRAIL_DISTANCE)
			trailed = true;
	}
	trailingIndicator->handle_message(WIN_HIDE, trailed && !trailOff ? 0 : 1, 0);
}

void HUD_Targetable_Objects::update_missile_alarm()
{
	// Every 0.1 s at most: the nearest of the listed missiles homing on the
	// player's ship found (the voice warns once); the alarm shown in the
	// blink's off half while one homes, blinking faster the nearer it is.
	static const unsigned int incomingTorpedo = CreateID("incoming_torpedo");
	static const unsigned int incomingMissile = CreateID("incoming_missile");

	alarmTime += static_cast<float>(Timing_GetDelta());
	if (alarmTime < ALARM_MIN_PERIOD)
		return;
	bool blink = false;
	if (alarmTime >= alarmPeriod)
	{
		alarmTime = 0.0f;
		alarmOn = !alarmOn;
		blink = true;
	}
	float nearest = 1.0e12f;
	bool incoming = false;
	GameObject* player = Space_GetPlayer();
	if (player)
	{
		for (int i = 0; i < list->count; i++)
		{
			GameObject* object = static_cast<GameObject*>(list->list[i].get());
			if (!object || !(places[i].flags & OBJ_GUIDED))
				continue;
			IObjRW* target;
			if (object->get_target(target) || !target || target->get_id() != player->get_id())
				continue;
			float distance = (player->get_position() - object->get_position()).magnitude_squared();
			if (distance < nearest)
			{
				nearest = distance;
				incoming = true;
				if (!alarmSaid)
				{
					alarmSaid = true;
					const Archetype::Munition* munition =
						static_cast<const Archetype::Munition*>(object->cobj->get_archetype());
					if (munition && munition->hpType == HP_TORPEDO)
						Messaging_Say(incomingTorpedo, false);
					else
						Messaging_Say(incomingMissile, false);
				}
			}
		}
	}
	missileAlarm->handle_message(WIN_HIDE, incoming && !alarmOn ? 0 : 1, 0);
	alarmSaid = incoming;
	if (!incoming)
	{
		alarmPeriod = ALARM_MIN_PERIOD;
		return;
	}
	if (blink)
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_INCOMING_MISSILE);
	alarmPeriod = sqrtf(nearest) * 0.001f;
	if (alarmPeriod < ALARM_MIN_PERIOD)
		alarmPeriod = ALARM_MIN_PERIOD;
}

void HUD_Targetable_Objects::update_radiation()
{
	// Its blink toggled every 0.7 s; shown in the off half in radiation.
	radiationTime += static_cast<float>(Timing_GetDelta());
	if (radiationTime < RADIATION_PERIOD)
		return;
	radiationTime -= RADIATION_PERIOD;
	radiationOn = !radiationOn;
	radiationAlarm->handle_message(WIN_HIDE, HUD_Warnings_InRadiation() && !radiationOn ? 0 : 1, 0);
}

void HUD_Targetable_Objects::update_lag_indicator()
{
	// Once a second in multiplayer: above 600 ms of ping shown, above 1200
	// red and blinking, else yellow.
	if (SinglePlayer())
		return;
	lagTime += static_cast<float>(Timing_GetDelta());
	if (lagTime < LAG_PERIOD)
		return;
	lagTime -= LAG_PERIOD;
	bool lag = CDPClient::GetPingDelay() > 600;
	if (CDPClient::GetPingDelay() > 1200)
	{
		lagOff = !lagOff;
		lagIndicator->handle_message(STATIC_SET_COLORS, reinterpret_cast<MsgArg>(&colorRed),
			reinterpret_cast<MsgArg>(&colorRed));
	}
	else
	{
		lagOff = false;
		lagIndicator->handle_message(STATIC_SET_COLORS, reinterpret_cast<MsgArg>(&colorYellow),
			reinterpret_cast<MsgArg>(&colorYellow));
	}
	lagIndicator->handle_message(WIN_HIDE, lag && !lagOff ? 0 : 1, 0);
}
