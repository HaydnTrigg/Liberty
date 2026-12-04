#include <io.h>
#include <math.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <windows.h>

#include <algorithm>
#include <initializer_list>
#include <list>
#include <map>
#include <type_traits>
#include <utility>
#include <vector>

#include <Common/Archetype.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/ISpatialPartition.h>
#include <Common/ObjectType.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/StyleNode.h>
#include <Common/TString.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/IRenderer.h>
#include <RendComp/View2D.h>
#include <RP9/RPDraw.h>
#include <RP9/RPIndexBuffer.h>
#include <RP9/RPVertexBuffer.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferDesc.h>
#include <Server/IServer.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/Font.h"
#include "cmn/MiscUtil.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "cmn/ResourceString.h"
#include "cmn/ShapeDB.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "gf/MissionBriefing.h"
#include "Interface/ButtonControl.h"
#include "Interface/ButtonMover.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/InfocardMap.h"
#include "nn/NN_Help.h"
#include "nn/NN_NavMap.h"
#include "nn/NN_StoryStar.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD_ContactList.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"
#include "space/SpaceMath.h"

/*
 * nn/NN_NavMap.cpp
 *
 * The neural net's navigation map (NeuroNetNavMap). It has three views:
 *
 *   - the universe: every system as a pulsing star on the grid of
 *     universe.ini's system positions, with the jump connections the player
 *     knows (a route's in the waypoint colour);
 *   - a system: its solars (models of NewNavMap\SpaceObjects) in the
 *     system's nav map scale, its trade lanes (animated strips), its zones
 *     (textured fields and, in the filter modes, coloured shapes), the
 *     player's marker, the waypoints and the objectives with their routes;
 *   - the same system zoomed (8.6 times), dragged with the mouse.
 *
 * The views move into each other with a fade or a pan and zoom. Around the
 * map are the filter buttons (physical, political, patrol, missions, legend,
 * mineable, the list of known bases), the mission panel (the first
 * mission's title and text, its abort button and question), the three rows
 * of the waypoints or the objectives, the grid's labels, and the pop-up of
 * buttons a click on the map opens (information, zoom, set a waypoint, the
 * best path, clear a waypoint, jump to a system, select the object).
 *
 * The rest of the client uses the free functions of nn/NN_NavMap.h: the
 * grid square and the zone at a position, the group members' positions the
 * server sends, and the system the map is to show when it opens next.
 */

namespace
{
	// The map's views (NeuroNetNavMap::view, nextView).
	enum
	{
		VIEW_UNIVERSE	= 0,
		VIEW_SYSTEM		= 1,
		VIEW_ZOOMED		= 2
	};

	// The map's modes (the filter buttons; mapMode).
	enum
	{
		MODE_PHYSICAL	= 0,
		MODE_POLITICAL	= 1,		// the factions' zones without a path label, by the player's reputation
		MODE_PATROL		= 2,		// the factions' zones with a path label
		MODE_MISSIONS	= 3,		// the zones the objectives name
		MODE_LEGEND		= 4,
		MODE_MINEABLE	= 5,		// the zones whose visit value has bit 2
		MODE_INFOCARD	= 6,		// an object's information instead of the map
		MODE_BASES		= 7			// the list of the known bases
	};

	// The reputation filter of the political and patrol modes
	// (reputationView).
	enum
	{
		REPUTATION_ALL		= 0,	// between hostile and friendly
		REPUTATION_HOSTILE	= 1,
		REPUTATION_FRIENDLY	= 2
	};

	// The kinds of the map's objects (NavMapObject::kind).
	enum
	{
		NAVOBJ_SOLAR		= 0,	// a solar of the system, or a system of the universe
		NAVOBJ_OTHER		= 1,	// (treated as a solar; nothing makes one)
		NAVOBJ_PLAYER		= 2,	// the player's marker
		NAVOBJ_WAYPOINT		= 3,	// a waypoint's mark
		NAVOBJ_OBJECTIVE	= 4		// an objective's mark
	};

	// The zone properties the map draws as textured fields (each one picks
	// a texture of batchShapeNames), and the two plain ones.
	const unsigned long ZONE_FIELDS = 0x3FFC0;
	const unsigned long ZONE_TEXTURED = 0x7FC0;
	const unsigned long ZONE_NEBULA = 0x8000;
	const unsigned long ZONE_PLAIN = 0x30000;

	// A zone's own bits of the visited state (beside VISITED_SEEN): the
	// mineable mode shows the zones with the first, the information is given
	// for the zones with the second.
	const unsigned char ZONE_VISIT_MINEABLE = 0x04;
	const unsigned char ZONE_VISIT_DESCRIBED = 0x08;

	// The map's models lie at this depth in front of the camera, the meshes
	// drawn over them a little closer.
	const float MAP_DEPTH = -0.71f;
	const float OVERLAY_DEPTH = MAP_DEPTH + 0.16f;

	// The system's edges (the map's reach in system units, both axes).
	const float MAP_REACH = 112000.0f;

	// The second zoomed map's model is 8.6 times smaller than the system
	// view's: the zoom the zoomed view starts at.
	const float ZOOMED_SCALE = 8.6f;

	// The fade of the views into each other (seconds), the pan and zoom.
	const float FADE_TIME = 0.4f;
	const float PAN_TIME = 1.5f;

	// Seconds between the recounts of the zones the meshes show.
	const float RECOUNT_TIME = 1.0f;

	// The panels' buttons slide in from the map's edges (x).
	const float PANEL_LEFT = -0.434f;
	const float PANEL_RIGHT = 0.421f;

	// The y of the objective rows' texts, 0.07 above their frames.
	const float ROW_TEXT_Y[3] = { 0.046f + 0.135f + 0.07f, 0.046f + 0.07f, -0.089f + 0.07f };

	// The two digits of a mark's number apart from its place (x).
	const float DIGIT_OFFSET = 0.008f;

	// The smallest radius (in the map's scale) of a solar the system view
	// draws.
	const float SMALLEST_DRAWN = 550.0f;

	// A label's height per point of the font's fixed height (1 / 0.03) and
	// the labels' scale across the map.
	const float LABEL_HEIGHT_SCALE = 33.333336f;
	const float LABEL_SCALE_X = 0.2f;
	const float LABEL_SCALE_Y = 0.18f;

	// The string resources the map shows.
	const unsigned int IDS_HIDDEN_SYSTEM = 0x62A;	// the title of a system whose objects are not shown
	const unsigned int IDS_UNIVERSE = 0x505;		// the universe map's title
	const unsigned int IDS_GRID_SQUARE = 0x54D;	// "%s, %s": the row and the column
	const unsigned int IDS_GRID_ROW = FmtStrIds::IDS_GRID_DIGITS + 1;	// the rows' names (eight)
	const unsigned int IDS_WAYPOINT_NUMBER = 0x54B;		// "waypoint %d"
	const unsigned int IDS_WAYPOINT_SYSTEM = 0x54C;	// "... %s"
	const unsigned int IDS_OBJECTIVE_STEP = 0x4DF;	// "%d. "
	const unsigned int IDS_OBJECTIVE = 0x331C;		// an objective without a number
	const unsigned int IDS_ABORT_SINGLE = 0x4DB;	// the abort question
	const unsigned int IDS_ABORT_MULTI = 0x689;
	const unsigned int IDS_PLAYER_POSITION = 0x219A;
	const unsigned int IDS_WAYPOINT_MARK = 0x219B;

	// The map's title by its mode.
	const unsigned int modeTitles[8] = { 0x53A, 0x53B, 0x53C, 0x53D, 0x550, 0x551, 1, 0x3C8 };

	// The textures of the zone fields (NavMapTextures.ini's shapes) by the
	// field's texture index.
	const char* const batchShapeNames[9] =
	{
		"asteroidtest",
		"nav_terrain_debris",
		"dustcloud",
		"nav_terrain_mines",
		"nav_terrain_badlands",
		"nav_terrain_ice",
		"nav_terrain_lava",
		"nav_terrain_nomadast",
		"nav_terrain_ice"
	};

	// Where the space objects' models are.
	const char SPACE_OBJECTS[] = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\";
	const char SPACE_OBJECTS_MAT[] = "Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\spaceobjects.mat";

	// The array sizes of the meshes the map builds.
	const int LANE_VERTICES = 1024;
	const int LANE_INDICES = 3072;
	const int BATCH_VERTICES = 1536;
	const int BATCH_INDICES = 4608;
	const int BATCH_MAX = 16;
	const int PLAIN_VERTICES = 6000;
	const int PLAIN_INDICES = 18000;

	// The render flags the map's models are drawn with (the objects at their
	// level of detail).
	const RenderFlags MAP_RENDER_FLAGS = RF_DONT_CULL_FRUSTUM | RF_DONT_CULL_FACES;
	const RenderFlags OBJECT_RENDER_FLAGS = RF_DONT_CULL_FRUSTUM | RF_DONT_CULL_FACES | RF_RELATIVE_LOD;

	// An object of the map: a system of the universe map, a solar of a
	// system's, the player's marker, a waypoint's or an objective's mark.
	struct NavMapObject
	{
		NavMapObject() : label(nullptr), labelMarked(false), marked(false)
		{
		}

		~NavMapObject()
		{
			delete label;
		}

		// The model's colour by the colour kind at the pulse's brightness
		// and alpha (0 - 255): one channel or two full, the others at the
		// brightness.
		void set_pulse_color(int value, int alpha);

		int kind;					// NAVOBJ_*
		unsigned int type;			// the solar's object type (OBJ_*; a system of the universe map: OBJ_SUN)
		Object3D model;
		Vector position;			// in the map's scale
		float radius;
		float baseRadius;			// the pulse makes the radius up to 1000 larger
		float angle;				// degrees: the model's turn
		bool shown;
		int ids;					// the name's string resource (0: no label)
		int infocard;
		int colorKind;				// a system's pulse colour (0 - 6); a mark's number (0: none, -1: not drawn)
		int waypoint;				// a waypoint's mark: the waypoint's number
		WString text;				// (an objective's mark's tool tip; never set)
		const Universe::ISystem* system;	// a system of the universe map; the system a solar leads to
		float pulseSpeed;			// cycles a second
		float pulse;				// 0 - 1
		unsigned int id;			// the solar's (its nickname's) or the system's id
		unsigned char visit;		// the visit state (VISITED_*)
		TextBlock* label;
		float labelWidth;			// pixels
		bool labelMarked;			// the label shows the mark ("*" before the name)
		bool marked;				// the label is to show it (another label is in its way)
	};

	// An entry of the list of the known bases: its system, position and the
	// indices of its name and its system's name.
	struct NavMapEntry
	{
		unsigned int systemID;
		Vector position;
		int name;
		int system;
	};

	// A label's place on the map (1.4 times its size) and its object.
	struct NavMapLabel
	{
		float x;
		float y;
		float width;
		float height;
		NavMapObject* object;
	};

	// A trade lane ring as the system's file names it, with its neighbours.
	struct NavMapRing
	{
		TString<32> nickname;		// cleared once the ring is on a lane
		Vector position;
		TString<32> nextRing;
		TString<32> prevRing;
	};

	// A trade lane drawn: from one ring to the next, in the map's scale.
	struct NavMapLane
	{
		Vector start;
		Vector end;
	};

	// A jump connection drawn on the universe map.
	struct NavMapJump
	{
		NavMapObject* from;
		NavMapObject* to;
		bool both;					// the connection back was found too
		int route;					// 2: both systems the player's or an objective's, 1: the player's or a waypoint's
	};

	// A vertex of the textured meshes (the trade lanes, the zone fields).
	struct NavMapVertex
	{
		Vector position;
		unsigned long color;
		float u;
		float v;
	};

	// A vertex of the coloured zone shapes.
	struct NavMapColorVertex
	{
		Vector position;
		unsigned long color;
	};

	// The corner of the map's model as the pan and the zoom place it, and
	// its size: where the points of the system are drawn.
	struct MapFrame
	{
		Vector corner;
		Vector size;
	};
}

// The neural net's map window.
class NeuroNetNavMap : public WinControl, public Event::Handler, public ButtonMover
{
public:
	NeuroNetNavMap();
	~NeuroNetNavMap() override;

	bool hit_test(const Vector& mouse) override;
	void move_to(const Vector& position) override;
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	bool handle(int event) override;

private:
	// ---- Objects -------------------------------------------------------

	NavMapObject* add_object(int kind, unsigned int type, const Vector& position, float radius, const char* model,
		int ids, int infocardIds, float angle, unsigned int id, unsigned char visit);
	void delete_objects();
	void refresh_visit(NavMapObject* object);
	NavMapObject* find_object(const Vector& point, bool solarsOnly);
	bool is_hidden(const Universe::ISystem* system) const;
	void show_system_title();
	void load_resources();
	void open();
	void add_player_marker();
	void add_systems();
	void add_system_objects();
	void build_lanes();
	void get_player_place(Vector& position, float& heading);
	Vector get_base_position(unsigned int base, const Universe::ISystem* system);
	bool has_visited_system();
	void collect_zones();
	void place_objects();
	void place_zoomed_map(int which, float alpha);
	bool update_route_marks();
	void update_pulse();

	// ---- Views and modes -------------------------------------------------

	void begin_fade(int next);
	void to_system_view();
	void to_universe_view();
	void begin_pan();
	void set_mode(int mode);
	void update_mode_buttons(bool hidden);
	void select_reputation_view(int filter);
	void update_route_buttons();

	// ---- The mouse ----------------------------------------------------------

	bool get_mouse_point(Vector& point);
	bool get_mouse_fraction(float& u, float& v);
	bool get_window_point(Vector& point);
	void click();
	void close_popup();
	void show_information(NavMapObject* object);
	void show_zone_information(const Vector& point);
	void show_info(unsigned int title, unsigned int infocard, unsigned char visit, unsigned int base);
	unsigned int get_object_base(unsigned int id);
	int find_group_member(const Vector& point);
	int handle_click(WinControl* control);
	void set_view_text_color(const RGBA& color, bool used);

	// ---- Panels -------------------------------------------------------------

	void show_mission();
	void show_abort_question();
	void abort_mission();
	void list_rows();
	void place_grid_labels();
	void update_panels();
	void slide_panels(bool shown);
	void build_list();
	void sort_list(bool byName);
	void list_entries();

	// ---- Drawing ------------------------------------------------------------

	MapFrame get_frame() const;
	Vector to_map(const MapFrame& frame, const Vector& point) const;
	void draw_jumps();
	void draw_routes();
	void draw_lanes();
	void draw_zone_outlines();
	void draw_fields();
	void draw_zone_shapes();
	void draw_group();
	void draw_objects();
	void draw_labels();
	void draw_label(IFont* font, NavMapObject* object);
	void label_objects(IFont* font, unsigned int types);
	void make_label(IFont* font, NavMapObject* object);
	bool label_fits(float x, float y, float width, float height);
	bool place_label(float& x, float& y, float width, float height, NavMapObject* object);
	bool build_lanes_mesh();
	bool build_fields();
	bool build_zone_shapes();
	bool zone_shown(const Universe::IZone* zone, int objectiveZoneCount);
	void update_jumps();
	void add_jump(NavMapObject* from, NavMapObject* to);
	bool on_objective_route(NavMapObject* object);
	const Universe::ISystem* get_objective_system(int objective);
	bool get_objective_location(int objective, Vector& position, unsigned int& system);
	void collect_objective_zones();

	// ---- Members ------------------------------------------------------------

	Object3D zoomedMap;						// the system view's map model (also modes 4, 6, 7)
	Object3D zoomedMap2;					// the zoomed view's
	Object3D universeMap;
	Vector labelPlace;						// the window's position + (0.2, -0.25); z: the labels' distance
	Matrix mapOrientation;
	float zoom;
	std::list<NavMapObject*> objects;
	bool opened;							// the resources and the first view set up
	Vector mapCorner;						// the map rectangle (the window's units)
	Vector mapSize;
	Vector rectCorner;						// the map's pixel rectangle
	Vector rectSize;
	Vector corners[4];						// the map rectangle's corners
	Vector pan;								// the zoomed view's offset (the map's units)
	bool moving;							// a fade or a pan and zoom is under way
	float moveFade;							// its progress (0 - 1, eased)
	float moveTime;
	float moveDuration;
	Vector moveDelta;						// the pan's change; z: the change of the reach shown
	Vector moveFrom;						// the pan at the start
	float moveReach;						// the reach shown at the start (MAP_REACH / zoom)
	int nextView;							// the view the move goes to
	float reachX;							// the system's edges (MAP_REACH)
	float reachZ;
	unsigned int shownTypes;				// the solar types shown (OBJ_*)
	NavMapObject* playerMarker;
	NavMapObject* waypointMarks[PLAYER_MAX_WAYPOINTS];
	NavMapObject* objectiveMarks[PLAYER_MAX_WAYPOINTS];
	int view;								// VIEW_*
	bool dragging;							// a drag of the zoomed view begun
	bool dragged;							// the mouse moved since
	int dragX;
	int dragY;
	const Universe::ISystem* shownSystem;
	float markerRadius;						// the player's and the group's markers (5000)
	float markRadius;						// half a route mark's radius (4500)
	WinControl* universeButton;
	WinControl* labelButton;
	WinControl* setWaypointButton;			// the pop-up's buttons
	WinControl* bestPathButton;
	WinControl* jumpToSystemButton;
	WinControl* selectObjectButton;
	WinControl* shipButton;
	WinControl* closeButton;
	std::list<NavMapJump*> jumps;
	bool beamMode;							// a click beams the player's ship there (never set: a debug mode)
	Vector zoomedMapPosition;
	Vector zoomedMap2Position;
	bool resourcesLoaded;
	unsigned int positionBase;				// the base get_base_position found last
	Vector basePosition;
	std::vector<NavMapLane> lanes;
	std::vector<NavMapRing> rings;
	std::vector<NavMapLabel> labels;
	const Universe::ISystem* requestedSystem;	// the system to go to (the buttons, the rows)
	bool layoutPending;						// the shown system's objects are to be laid out
	bool drawn;								// the map was drawn once
	bool allVisited;						// every system shown as visited (never set: a debug mode)
	ShapeMap shapes;
	bool outlineZones;						// the zones outlined (never set: a debug mode)
	Object3D groupMarker;					// the group members' (made on demand)
	WinControl* systemTitle;
	TextControl* debugText;
	TextControl* noBestPathText;
	bool fading;							// the views fade into each other (else pan and zoom)
	WinControl* physicalButton;				// the mode buttons
	WinControl* politicalButton;
	WinControl* zoomInButton;				// the pop-up's
	WinControl* zoomOutButton;
	WinControl* infoButton;
	WinControl* clearWaypointButton;
	TextControl* missionTitle;
	RichTextWin* missionText;
	WinControl* clearWaypointsButton;
	WinControl* clearWaypointsText;
	WinControl* abortButton;
	WinControl* abortText;
	Vector popupPoint;						// the point of the system the pop-up is for
	Vector popupPlace;						// and its place in the window
	float targetU;							// a point to centre the zoomed view on (fractions of the map)
	float targetV;
	bool popupOpen;
	Object3D digits[10];					// the marks' numbers' digits
	WinControl* abortYesButton;
	WinControl* abortYesText;
	WinControl* abortNoButton;
	WinControl* abortNoText;
	WinControl* popupBridge;
	WireStaticControl* rowFrames[3];		// the rows of the waypoints or the objectives
	UIScroll* rowScroll;
	TextControl* rowTexts[3];
	int rowOver;							// the row under the mouse (-1: none)
	int rowFirst;							// the entry in the first row
	WinControl* houseLabels[4];				// Liberty, Bretonia, Kusari, Rheinland (the universe map)
	WinControl* gridColumns[8];
	WinControl* gridRows[8];
	bool outlineFilter;						// only the zones with field properties outlined (never set)
	WinControl* patrolButton;
	WinControl* missionButton;
	WinControl* modeTitle;
	std::vector<unsigned int> objectiveZones;	// the zones the objectives name
	Shape* batchShapes[9];
	std::vector<const Universe::IZone*> zones;	// the shown system's fields
	int objectiveKey;						// the objective get_objective_location answered last
	Vector objectivePosition;				// and its answer
	unsigned int objectiveSystem;
	float blinkTime;
	bool blink;								// toggled every second
	WinControl* rightWindow;
	WinControl* leftWindow;
	bool panelsShown;
	float pulseTime;						// seconds until another system is picked
	int unlit;								// the system that does not light up
	bool showObjectives;					// the rows list the objectives (else the waypoints)
	Shape* waypathShape;
	Shape* laneShapes[16];					// the trade lanes' animation
	WinControl* legendButton;
	WinControl* basesButton;
	Object3D legend;						// mode 4's (made on demand)
	TextControl* legendLabels[5];
	WinControl* mineableButton;
	WinControl* reputationButtons[3];		// all, hostile, friendly
	bool markerHeld;						// the player's marker is held at the system's edge
	float noBestPathTime;					// the no-best-path text's time left
	float groupRequestTime;					// seconds since the group's positions were asked
	int laneFrame;							// 0 - 15
	float laneTime;
	int waypointsListed;					// the waypoints' count the rows were made for
	EngineCamera camera;					// the map's own
	NavMapVertex* laneVertices;
	unsigned short* laneIndices;
	int laneVertexCount;
	int laneIndexCount;
	U32 laneVertexStart;
	Vector lanePan;							// what the lanes were built for
	float laneZoom;
	unsigned int laneSystem;
	int laneCount;
	NavMapVertex* batchVertices;			// the zone fields
	unsigned short* batchIndices;
	int batchVertexCount;
	int batchMinIndex[BATCH_MAX];			// each batch's first vertex,
	int batchVertexNum[BATCH_MAX];			// its vertices,
	int batchStart[BATCH_MAX];				// its first index,
	int batchIndexCount[BATCH_MAX];			// its indices
	int batchTexture[BATCH_MAX];			// and its texture
	int batchCount;
	int batchIndexTotal;
	float batchTime;						// seconds to the next count
	int batchShown;							// the fields shown then
	U32 batchVertexStart;
	Vector batchPan;						// what the fields were built for
	float batchZoom;
	unsigned int batchSystem;
	NavMapColorVertex* plainVertices;		// the coloured zone shapes
	unsigned short* plainIndices;
	int plainVertexCount;
	int plainIndexCount;
	Vector plainPan;						// what the shapes were built for
	float plainZoom;
	unsigned int plainSystem;
	int plainFilter;
	int plainMode;
	float plainTime;						// seconds to the next count
	int plainShown;							// the zones shown then
	U32 plainVertexStart;
	TextControl* briefingText;				// the mission briefing's
	WinControl* continueButton;
	WinControl* continueText;
	bool briefing;							// the map is the mission briefing's
	unsigned int hiddenSystems[4];			// systems whose objects are not shown
	RichTextWin* infocard;					// mode 6's information
	WinControl* closeInfocardButton;
	WinControl* closeInfocardText;
	int previousMode;						// the mode before mode 6
	float scale;							// the shown system's nav map scale
	TextControl* listNames[15];				// the list's rows
	TextControl* listSystems[15];
	UIScroll* listScroll;
	TextControl* listHeaders[2];			// the list's column titles (by name, by system)
	bool byName;							// the list's order
	std::vector<NavMapEntry> entries;
	std::vector<WString> names;
	std::vector<WString> systems;
	bool listBuilt;
	int listFirst;							// the entry in the list's first row
};

namespace
{
	WINFACTORY<NeuroNetNavMap> factory("NeuroNetNavMap");

	// The map's mode and the reputation filter: kept from one opening to the
	// next.
	int mapMode = MODE_PHYSICAL;
	int reputationView = REPUTATION_ALL;

	// The labels are shown (the label button; kept from one opening to the
	// next).
	bool labelsShown = true;

	// The render pipeline's interfaces the map draws with and its vertex
	// buffers (the zone fields', the zone shapes', the trade lanes').
	IRPVertexBuffer* rpVertexBuffer = nullptr;
	IRPIndexBuffer* rpIndexBuffer = nullptr;
	IRPDraw* rpDraw = nullptr;
	IRP_VERTEXBUFFERHANDLE fieldBuffer = nullptr;
	IRP_VERTEXBUFFERHANDLE shapeBuffer = nullptr;
	IRP_VERTEXBUFFERHANDLE laneBuffer = nullptr;

	// The system the map is to show when it opens next (0: none), and the
	// place in it to centre on (pendingPlace).
	unsigned int pendingSystem = 0;
	bool pendingPlace = false;
	Vector pendingPosition;

	// The other group members' positions on the map (multiplayer).
	std::vector<GroupPosition> groupPositions;

	// A value of a text (FmtStr::Val) that holds an id.
	unsigned int ValueID(const FmtStr::Val* val)
	{
		return static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
	}

	// A zone's visit state: the player's and the zone's own.
	unsigned char GetZoneVisit(const Universe::IZone* zone)
	{
		unsigned char state = 0;
		Player_GetVisitedState(zone->get_id(), state);
		return state | zone->get_visit();
	}

	// A text's colour (used: the colour is used, else the text's own).
	void SetTextColor(WinControl* text, const RGBA& color, bool used)
	{
		text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), used);
	}

	// Each control hidden or shown.
	void SetHidden(std::initializer_list<WinControl*> controls, bool hidden)
	{
		for (WinControl* control : controls)
			control->handle_message(WIN_HIDE, hidden, 0);
	}

	// A control's model scaled (the pop-up's buttons).
	void ScaleModel(WinControl* control, float factor)
	{
		Transform transform = DALib::Engine->get_transform(control->object.instance);
		transform.Matrix::scale(factor);
		DALib::Engine->set_transform(control->object.instance, transform);
	}

	// A rich text window's text replaced by the display list.
	void SetRichText(RichTextWin* window, const RenderDisplayList& list)
	{
		window->clear();
		window->append(list);
		window->set_scroll(0, 0);
	}

	// A rich text window's text replaced by a text in the information style.
	void SetRichText(RichTextWin* window, const wchar_t* text)
	{
		RenderDisplayList list;
		list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		RichText_Read(text, static_cast<unsigned int>(wcslen(text)), list, false);
		SetRichText(window, list);
	}

	// A tip requested at the mouse - in the place of the tip shown when it
	// is the same one (its string resource).
	void RequestTip(ToolTipInfo& tip)
	{
		tip.pos = Win3D_GetMousePosition() - Vector(0.0f, 0.03f, 0.0f);
		tip.offset = Vector(0.0f, 0.0f, 0.0f);
		tip.hasPos = true;
		ToolTipInfo current;
		if (ToolTip_GetInfo(&current) && current.ids == tip.ids)
			tip.pos = current.pos;
		ToolTip_Request(tip);
	}

	// The file of a space object's model.
	void SpaceObjectFile(char* file, const char* model)
	{
		strcpy(file, SPACE_OBJECTS);
		strcat(file, model);
		strcat(file, ".3db");
	}

	// A space object's model loaded from its file (with spaceobjects.mat)
	// when the file is there; false when it is not.
	bool LoadSpaceObject(NavMapObject* object, const char* model)
	{
		char file[MAX_PATH];
		SpaceObjectFile(file, model);
		char path[MAX_PATH];
		GetFileSysPath(path, file, DALib::Data);
		if (_access(path, 0) == -1)
			return false;
		object->model.load(file, SPACE_OBJECTS_MAT, true);
		return true;
	}

	// The direction from the point (x, z) to the system's centre on the
	// map's plane in degrees (0 - 360; 0 at the centre) - for moons and
	// planets, else 0.
	float CentreAngle(unsigned int type, float x, float z)
	{
		if (!(type & (OBJ_MOON | OBJ_PLANET)))
			return 0.0f;
		float dx = -x;
		float dz = -z;
		float length = sqrtf(dx * dx + dz * dz);
		if (length <= 0.0f)
			return 0.0f;
		dx /= length;
		dz /= length;
		float angle = acosf(dx) * (180.0f / PI);
		if (dz > 0.0f)
			angle = 360.0f - angle;
		return angle;
	}

	// The marker size the zoom gives a reach (the player's and the group's
	// markers, the route marks): shrunk by half the zoom beyond 2, or
	// between the move's two zooms.
	float ZoomedReach(float reach, float zoom)
	{
		float divisor = zoom * 0.5f;
		if (divisor < 1.0f)
			divisor = 1.0f;
		return reach / divisor;
	}

	// A line drawn as a band of the width (inside glBegin(GL_TRIANGLES)):
	// four triangles, the centre colour on the line, the edge colour at its
	// two sides; textured: u 0.5 on the line, 1 at the edges, v 0 at from and
	// 1 at to.
	void DrawBand(const Vector& from, const Vector& to, const RGBA& center, const RGBA& edge, float width, bool textured)
	{
		double angle = atan2(to.x - from.x, to.y - from.y) + PI / 2;
		float s = static_cast<float>(sin(angle)) * width;
		float c = static_cast<float>(cos(angle)) * width;
		for (int side = 0; side < 2; side++)
		{
			Vector from1 = from;
			Vector to1 = to;
			from1.x += s;
			from1.y += c;
			to1.x += s;
			to1.y += c;

			glColor4ub(center.r, center.g, center.b, center.a);
			if (textured)
				glTexCoord2f(0.5f, 0.0f);
			glVertex3fv(from);
			glColor4ub(edge.r, edge.g, edge.b, edge.a);
			if (textured)
				glTexCoord2f(1.0f, 0.0f);
			glVertex3fv(from1);
			glColor4ub(center.r, center.g, center.b, center.a);
			if (textured)
				glTexCoord2f(0.5f, 1.0f);
			glVertex3fv(to);
			if (textured)
				glTexCoord2f(0.5f, 1.0f);
			glVertex3fv(to);
			glColor4ub(edge.r, edge.g, edge.b, edge.a);
			if (textured)
				glTexCoord2f(1.0f, 1.0f);
			glVertex3fv(to1);
			if (textured)
				glTexCoord2f(1.0f, 0.0f);
			glVertex3fv(from1);

			s = -s;
			c = -c;
		}
	}

	// A mesh's vertices copied into its vertex buffer (made again when
	// rebuilt or lost) and selected with the indices (vertex format: XYZ,
	// DIFFUSE and with textured TEX1); false: it cannot be drawn. start gets
	// the first index.
	template <class V>
	bool SelectMesh(IRP_VERTEXBUFFERHANDLE& buffer, U32& vertexStart, bool rebuilt, V* vertices, int vertexCount,
		unsigned short* indices, int indexCount, bool textured, U32& start)
	{
		if (rebuilt || rpVertexBuffer->select_vb(buffer) != GR_OK)
		{
			if (buffer != nullptr)
			{
				rpVertexBuffer->destroy_vb(buffer);
				buffer = nullptr;
			}
			U32 format = D3DFVF_XYZ | D3DFVF_DIFFUSE;
			if (textured)
				format |= D3DFVF_TEX1;
			if (rpVertexBuffer->create_vb(format, vertexCount, &buffer, 0) != GR_OK)
				return false;

			VertexBufferDesc desc;
			memset(&desc, 0, sizeof(desc));
			desc.flags = VBD_F_AOS;
			desc.Ps.data = &vertices->position;
			desc.Ps.size = sizeof(Vector);
			desc.Ps.stride = sizeof(V);
			desc.C0s.data = &vertices->color;
			desc.C0s.size = sizeof(DWORD);
			desc.C0s.stride = sizeof(V);
			if constexpr (std::is_same_v<V, NavMapVertex>)
			{
				desc.MCs[0].data = &vertices->u;
				desc.MCs[0].size = 2 * sizeof(float);
				desc.MCs[0].stride = sizeof(V);
			}
			desc.vertex_format = format;
			desc.num_vertices = vertexCount;
			vertexStart = 0;
			if (rpVertexBuffer->copy_vertices(buffer, &vertexStart, &desc, 0, vertexCount) != GR_OK)
				return false;
			if (rpVertexBuffer->select_vb(buffer) != GR_OK)
				return false;
		}
		start = 0;
		if (rpIndexBuffer->copy_indices(IRP_INVALID_IB_HANDLE, &start, indices, indexCount) != GR_OK)
			return false;
		return rpIndexBuffer->select_ib(IRP_INVALID_IB_HANDLE, vertexStart, 0, 0) == GR_OK;
	}
}

// Set from the best path's answer (space/IClientS); the map shows its notice
// for 8 s.
bool bestPathFailed = false;
// Set by the story star when the objectives change: the rows are listed
// again.
bool navMapObjectivesChanged = false;

namespace
{
	// The position of the system's object that docks with the base (false:
	// none).
	bool FindDockingObject(const Universe::ISystem* system, unsigned int base, Vector& position)
	{
		Universe::ISystem::Object object;
		unsigned int count = system->get_object_count();
		for (unsigned int i = 0; i < count; i++)
		{
			if (system->get_object(i, object) && object.dockWith == base)
			{
				position = object.position;
				return true;
			}
		}
		return false;
	}

	// Where the base is in the system: the position of the object that
	// docks with it, else of the mission-created solar of the base (the help
	// window's); else (or no such system) the origin.
	Vector GetBasePosition(unsigned int base, unsigned int systemID)
	{
		const Universe::ISystem* system = Universe::get_system(systemID);
		if (system != nullptr)
		{
			Vector position;
			if (FindDockingObject(system, base, position))
				return position;
			int infocard;
			if (NN_Help_FindMissionSolar(base, position, infocard))
				return position;
		}
		return Vector(0.0f, 0.0f, 0.0f);
	}

	// Within 128 of the origin on every axis: no position.
	bool IsNearOrigin(const Vector& position)
	{
		return fabsf(position.x) < 128.0f && fabsf(position.y) < 128.0f && fabsf(position.z) < 128.0f;
	}
}

void NavMap_SetGroupPositions(const std::vector<GroupPosition>& positions)
{
	groupPositions.clear();
	for (GroupPosition member : positions)
	{
		if (member.base != 0)
		{
			member.position = GetBasePosition(member.base, member.system);
		}
		if (!IsNearOrigin(member.position))
		{
			groupPositions.push_back(member);
		}
	}
}

void NavMap_GetGridSquare(const Vector& position, wchar_t* text, int size)
{
	// Eight rows and columns of 33333 from -99999 each way, in the player's
	// system's nav map scale (z 2700 further).
	float scale = 1.0f;
	const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
	if (system != nullptr)
		scale = system->get_nav_map_scale();
	float z = scale * position.z + 2700.0f;
	float x = scale * position.x;

	wchar_t format[64];
	LoadResourceString(resourceModule, IDS_GRID_SQUARE, format, 64);

	int row = 0;
	for (float line = -99999.0f; row < 8 && z >= line; row++, line += 33333.0f)
	{
	}
	int column = 0;
	for (float line = -99999.0f; column < 8 && x >= line; column++, line += 33333.0f)
	{
	}

	wchar_t rowText[16];
	LoadResourceString(resourceModule, IDS_GRID_ROW + row, rowText, 16);
	wchar_t columnText[16];
	LoadResourceString(resourceModule, FmtStrIds::IDS_GRID_LETTERS + column, columnText, 16);
	swprintf(text, size, format, rowText, columnText);
}

const Universe::IZone* NavMap_FindZone(const Universe::ISystem* system, const Vector& position, bool named,
	bool described, bool any)
{
	ISpatialPartition* tree = system->get_zone_tree();
	if (tree == nullptr)
		return nullptr;

	const Universe::IZone* best = nullptr;
	ISpatialPartition::Result<0x800> found;
	if (tree->query(ISpatialPartition::Sphere(position, 0.1f), found) > 0)
	{
		float smallest = 1e20f;
		for (unsigned int i = 0; i < found.count; i++)
		{
			const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>(found[i]);
			if (named && zone->get_name() == 0)
				continue;
			if (described && zone->get_ids_info() == 0)
				continue;
			if (!any)
			{
				unsigned char visit = GetZoneVisit(zone);
				if (!(visit & VISITED_SEEN))
					continue;
				if (described && !(visit & ZONE_VISIT_DESCRIBED))
					continue;
			}
			if (!zone->in_zone_xz(position, 0.0f))
				continue;
			float radius = zone->get_radius();
			if (radius < smallest)
			{
				smallest = radius;
				best = zone;
			}
		}
	}
	return best;
}

bool NavMap_IsListedName(unsigned int name)
{
	// Names the map's list and the commodity window leave out.
	static const unsigned int unlisted[] =
	{
		0, 0x3FC27, 0x3FC2E, 0x3FC28, 0xEB41, 0xEB3F, 0x300EA, 0x30052, 0x3009C, 0x3009D, 0x300BF
	};
	for (unsigned int id : unlisted)
	{
		if (name == id)
			return false;
	}
	return true;
}

void NavMap_OpenPending()
{
	if (pendingSystem != 0)
		KeyMap_SendEvent(USER_NAV_MAP, false);
}

void NavMap_SetPendingSystem(int id, bool zone)
{
	unsigned int wanted = static_cast<unsigned int>(id);
	for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr; system = Universe::GetNextSystem())
	{
		if (zone)
		{
			for (const Universe::ISystem::Zone& entry : *system->get_zones())
			{
				if (entry.zone->get_id() == wanted)
				{
					pendingPosition = entry.zone->get_position();
					pendingPlace = true;
					pendingSystem = system->get_id();
					return;
				}
			}
			continue;
		}

		if (system->get_id() == wanted)
		{
			pendingSystem = system->get_id();
			return;
		}
		Universe::ISystem::Object object;
		unsigned int count = system->get_object_count();
		for (unsigned int i = 0; i < count; i++)
		{
			if (system->get_object(i, object) && CreateID(object.nickname) == wanted)
			{
				pendingPosition = object.position;
				pendingPlace = true;
				pendingSystem = system->get_id();
				return;
			}
		}
	}
}

bool NavMap_IsOpen()
{
	return Win3D_Find("NeuroNetNavMap") != nullptr;
}

// ---- NavMapObject -----------------------------------------------------------

void NavMapObject::set_pulse_color(int value, int alpha)
{
	float level = static_cast<BYTE>(value) * (1.0f / 255.0f);
	float opacity = static_cast<BYTE>(alpha) * (1.0f / 255.0f);
	switch (colorKind)
	{
	case 0:
		model.color.r = 1.0f;
		model.color.g = level;
		model.color.b = level;
		model.color.alpha = opacity;
		break;
	case 1:
		model.color.g = 1.0f;
		model.color.r = level;
		model.color.b = level;
		model.color.alpha = opacity;
		break;
	case 2:
		model.color.b = 1.0f;
		model.color.r = level;
		model.color.g = level;
		model.color.alpha = opacity;
		break;
	case 3:
		model.color.r = level;
		model.color.g = 1.0f;
		model.color.b = 1.0f;
		model.color.alpha = opacity;
		break;
	case 4:
		model.set_color(RGBA(0xFF, static_cast<BYTE>(value), 0xFF, static_cast<BYTE>(alpha)));
		break;
	case 5:
		model.set_color(RGBA(0xFF, 0xFF, static_cast<BYTE>(value), static_cast<BYTE>(alpha)));
		break;
	case 6:
		model.set_color(RGBA(static_cast<BYTE>(value), static_cast<BYTE>(value), static_cast<BYTE>(value),
			static_cast<BYTE>(alpha)));
		break;
	}
}

// ---- The window ---------------------------------------------------------------

NeuroNetNavMap::NeuroNetNavMap() :
	labelPlace(0.0f, 0.0f, 0.0f),
	zoom(1.0f),
	opened(false),
	mapCorner(-0.234f, -0.234f, 0.0f),
	mapSize(0.468f, 0.468f, 0.0f),
	rectCorner(0.0f, 0.0f, 0.0f),
	rectSize(1.0f, 1.0f, 0.0f),
	pan(0.0f, 0.0f, 0.0f),
	moving(false),
	moveFade(0.0f),
	moveTime(0.0f),
	moveDuration(0.0f),
	moveDelta(0.0f, 0.0f, 0.0f),
	moveFrom(0.0f, 0.0f, 0.0f),
	moveReach(1.0f),
	nextView(VIEW_UNIVERSE),
	reachX(MAP_REACH),
	reachZ(MAP_REACH),
	shownTypes((OBJ_SOLARS & ~OBJ_NON_TARGETABLE) | OBJ_CAPITAL | OBJ_ASTEROID),
	playerMarker(nullptr),
	view(VIEW_SYSTEM),
	dragging(false),
	dragged(false),
	dragX(0),
	dragY(0),
	shownSystem(nullptr),
	markerRadius(5000.0f),
	markRadius(4500.0f),
	beamMode(false),
	zoomedMapPosition(0.0f, 0.0f, MAP_DEPTH),
	zoomedMap2Position(0.0f, 0.0f, OVERLAY_DEPTH),
	resourcesLoaded(false),
	positionBase(static_cast<unsigned int>(-1)),
	requestedSystem(nullptr),
	layoutPending(false),
	drawn(false),
	allVisited(false),
	outlineZones(false),
	fading(false),
	popupPoint(0.0f, 0.0f, 0.0f),
	popupPlace(0.0f, 0.0f, 0.0f),
	targetU(0.5f),
	targetV(0.5f),
	popupOpen(false),
	rowOver(-1),
	rowFirst(0),
	outlineFilter(false),
	objectiveKey(0),
	objectiveSystem(0),
	blinkTime(0.0f),
	blink(false),
	panelsShown(false),
	pulseTime(0.0f),
	unlit(-1),
	showObjectives(true),
	markerHeld(false),
	noBestPathTime(0.0f),
	groupRequestTime(0.0f),
	laneFrame(0),
	laneTime(0.0f),
	waypointsListed(-1),
	laneVertexCount(0),
	laneIndexCount(0),
	laneVertexStart(0),
	lanePan(0.0f, 0.0f, 0.0f),
	laneZoom(-1.0f),
	laneSystem(0),
	laneCount(0),
	batchVertexCount(0),
	batchCount(0),
	batchIndexTotal(0),
	batchTime(RECOUNT_TIME),
	batchShown(0),
	batchVertexStart(0),
	batchPan(0.0f, 0.0f, 0.0f),
	batchZoom(-1.0f),
	batchSystem(0),
	plainVertexCount(0),
	plainIndexCount(0),
	plainPan(0.0f, 0.0f, 0.0f),
	plainZoom(-1.0f),
	plainSystem(0),
	plainFilter(-1),
	plainMode(-1),
	plainTime(RECOUNT_TIME),
	plainShown(0),
	plainVertexStart(0),
	briefingText(nullptr),
	continueButton(nullptr),
	continueText(nullptr),
	briefing(false),
	previousMode(MODE_PHYSICAL),
	scale(1.0f),
	byName(true),
	listBuilt(false),
	listFirst(0)
{
	mapOrientation.set_identity();
	memset(waypointMarks, 0, sizeof(waypointMarks));
	memset(objectiveMarks, 0, sizeof(objectiveMarks));
	bestPathFailed = false;
	navMapObjectivesChanged = false;

	if (!SinglePlayer())
	{
		g_pServer->RequestGroupPositions(clientID);
	}

	laneVertices = new NavMapVertex[LANE_VERTICES];
	laneIndices = new unsigned short[LANE_INDICES];
	batchVertices = new NavMapVertex[BATCH_VERTICES];
	batchIndices = new unsigned short[BATCH_INDICES];
	plainVertices = new NavMapColorVertex[PLAIN_VERTICES];
	plainIndices = new unsigned short[PLAIN_INDICES];

	if (rpVertexBuffer == nullptr)
		DALib::Pipeline->QueryInterface(IID_IRPVertexBuffer, reinterpret_cast<void**>(&rpVertexBuffer));
	if (rpIndexBuffer == nullptr)
		DALib::Pipeline->QueryInterface(IID_IRPIndexBuffer, reinterpret_cast<void**>(&rpIndexBuffer));
	if (rpDraw == nullptr)
		DALib::Pipeline->QueryInterface(IID_IRPDraw, reinterpret_cast<void**>(&rpDraw));

	// The systems whose objects the map does not show.
	hiddenSystems[0] = Universe::get_system_id("St02");
	hiddenSystems[1] = Universe::get_system_id("St03");
	hiddenSystems[2] = Universe::get_system_id("St03b");
	hiddenSystems[3] = Universe::get_system_id("St02c");
}

NeuroNetNavMap::~NeuroNetNavMap()
{
	delete[] batchVertices;
	delete[] batchIndices;
	delete[] plainVertices;
	delete[] plainIndices;
	delete[] laneVertices;
	delete[] laneIndices;

	zoomedMap.release();
	zoomedMap2.release();
	universeMap.release();
	groupMarker.release();
	legend.release();
	for (Object3D& digit : digits)
		digit.release();
	delete_objects();
	shapes.unload();

	// The pipeline's buffers and interfaces given back (the next map asks
	// for them again).
	if (rpVertexBuffer != nullptr)
	{
		if (fieldBuffer != nullptr)
		{
			rpVertexBuffer->destroy_vb(fieldBuffer);
			fieldBuffer = nullptr;
		}
		if (shapeBuffer != nullptr)
		{
			rpVertexBuffer->destroy_vb(shapeBuffer);
			shapeBuffer = nullptr;
		}
		if (laneBuffer != nullptr)
		{
			rpVertexBuffer->destroy_vb(laneBuffer);
			laneBuffer = nullptr;
		}
		rpVertexBuffer->Release();
		rpVertexBuffer = nullptr;
	}
	if (rpIndexBuffer != nullptr)
	{
		rpIndexBuffer->Release();
		rpIndexBuffer = nullptr;
	}
	if (rpDraw != nullptr)
	{
		rpDraw->Release();
		rpDraw = nullptr;
	}
}

// The jumps and the objects deleted, the marks' tables cleared.
void NeuroNetNavMap::delete_objects()
{
	for (NavMapJump* jump : jumps)
		delete jump;
	jumps.clear();
	for (NavMapObject* object : objects)
		delete object;
	objects.clear();
	memset(waypointMarks, 0, sizeof(waypointMarks));
	memset(objectiveMarks, 0, sizeof(objectiveMarks));
}

// The object's visit state brought up to date (the player's and its own);
// shown once visited (or with allVisited).
void NeuroNetNavMap::refresh_visit(NavMapObject* object)
{
	if (object->id == 0)
		return;
	unsigned char state = 0;
	Player_GetVisitedState(object->id, state);
	object->visit |= state;
	object->shown = (object->visit & VISITED_SEEN) != 0;
	if (allVisited)
		object->shown = true;
}

// No system, or one of the systems whose objects are not shown.
bool NeuroNetNavMap::is_hidden(const Universe::ISystem* system) const
{
	if (system == nullptr)
		return true;
	unsigned int id = system->get_id();
	for (unsigned int hidden : hiddenSystems)
	{
		if (hidden == id)
			return true;
	}
	return false;
}

// The shown system's name in capitals as the title (a hidden system's:
// string 0x62A).
void NeuroNetNavMap::show_system_title()
{
	if (is_hidden(shownSystem))
	{
		systemTitle->handle_message(TEXT_SET_IDS, IDS_HIDDEN_SYSTEM, 0);
		return;
	}
	wchar_t* text = NeuroNet_Text();
	LoadResourceString(resourceModule, shownSystem->get_name(), text, neuroNetBufferSize);
	CharUpperW(text);
	systemTitle->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
}

bool NeuroNetNavMap::setup(Win3D* parent, MsgArg param)
{
	// With the mission briefing the map has its text and continue button
	// instead of the close button (and takes the cancel key).
	briefing = MissionBriefing_IsOpeningMap();
	set_model("Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp", nullptr);
	rightWindow = create_static("NavMapRightWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_right.cmp",
		Vector(0.19f, -0.23f, -0.22f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
		0, false, Vector(0.0f, 0.0f, 0.0f));
	leftWindow = create_static("NavMapLeftWindow", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_navmap_left.cmp",
		Vector(1.045f, -0.23f, -0.22f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0,
		0, false, Vector(0.0f, 0.0f, 0.0f));
	size = Vector(0.35f, 0.33f, 0.0f);

	// The top row: the universe, labels, close and ship buttons, the mode
	// buttons.
	const Vector buttonSize(0.018f, 0.018f, 0.0f);
	universeButton = create_button_control("NavMapUniverseButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_universebutton.3db", nullptr, "ui_select_item", nullptr,
		Vector(-0.26f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x219C, 0, 0);
	labelButton = create_button_control("NavMapLabelButton", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_labels.3db",
		nullptr, "ui_select_item", nullptr, Vector(-0.214f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false,
		false, 0x416, 0, 0);
	closeButton = create_button_control("NavMapCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.258f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, IDS_CLOSE, 0,
		0);
	if (briefing)
	{
		closeButton->hide();
		briefingText = create_text("MissionBriefingText", "MissionObjective", Vector(-0.76f, 0.47f, 0.0f), nullptr, 1.48f,
			0.06f, 4.0f, 0x627, 1, 0, true);
		continueButton = create_button("NavMapContinueButton", "ui_select_item", Vector(-0.004f, -0.443f, 0.0f),
			Vector(0.153f, 0.036f, 0.0f), false, false, 0x326, 0, 0);
		continueText = create_text("NavMapContinueText", "ButtonText", Vector(-0.76f, -0.418f, 0.0f), nullptr, 1.51f,
			0.03f, 3.0f, 0x48E, 1, 0, true);
		add(USER_CANCEL);
	}
	shipButton = create_button_control("NavMapShipButton", "Interface\\neuronet\\inventory\\gotoship.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.212f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x4DE, 0,
		0);
	systemTitle = create_text("NavMapSystemName", "SubHeader", Vector(-0.274f, -0.252f, 0.0f), nullptr, 0.549f, 0.06f,
		2.2f, 0, 1, 0, true);
	debugText = create_text("NavMapDebugText", "Normal", Vector(-0.314f, -0.222f, 0.0f), nullptr, 0.64f, 0.06f, 2.2f,
		0x4D2, 1, 0, true);
	SetTextColor(debugText, colorYellow, true);
	noBestPathText = create_text("NavMapNoBestPathText", "Normal", Vector(-0.314f, -0.222f, 0.0f), nullptr, 0.64f, 0.06f,
		2.2f, 0x573, 1, 0, true);
	SetTextColor(noBestPathText, colorYellow, true);
	legendButton = create_button_control("NavMapLegendFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legendtoggle.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.092f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x54E, 0, 0);
	basesButton = create_button_control("NavMapBaseListFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_knownbases.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.138f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x3C7, 0, 0);
	physicalButton = create_button_control("NavMapPhysicalFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_physical.3db", nullptr, "ui_filter_select", nullptr,
		Vector(-0.092f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x4D3, 0, 0);
	physicalButton->handle_message(WIN_SET_SELECTED, 1, 0);
	politicalButton = create_button_control("NavMapPoliticalFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_political.3db", nullptr, "ui_filter_select", nullptr,
		Vector(-0.046f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x4D4, 0, 0);
	patrolButton = create_button_control("NavMapPatrolFilter", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_patrol.3db",
		nullptr, "ui_filter_select", nullptr, Vector(0.0f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false,
		0x521, 0, 0);
	mineableButton = create_button_control("NavMapmineableFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_minablezonefilter.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.046f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x54F, 0, 0);
	missionButton = create_button_control("NavMapMissionFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_filter_missions.3db", nullptr, "ui_filter_select", nullptr,
		Vector(-0.018f, 0.295f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x522, 0, 0);

	// The reputation filter of the political and patrol modes (hidden).
	reputationButtons[REPUTATION_ALL] = create_button_control("NavMapAllFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_allzonefilter.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.161f, 0.246f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x559, 0, 0);
	reputationButtons[REPUTATION_HOSTILE] = create_button_control("NavMapHostileFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_hostilezonefilter.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.207f, 0.246f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x55A, 0, 0);
	reputationButtons[REPUTATION_FRIENDLY] = create_button_control("NavMapFriendlyFilter",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_friendlyzonefilter.3db", nullptr, "ui_filter_select", nullptr,
		Vector(0.253f, 0.246f, 0.0f), nullptr, buttonSize, false, false, false, false, 0x55B, 0, 0);
	SetHidden({ reputationButtons[0], reputationButtons[1], reputationButtons[2] }, true);

	// The pop-up's buttons (1.7 times their models' size).
	const Vector popupSize(0.02f, 0.02f, 0.0f);
	const Vector topRight(0.25f, 0.298f, 0.0f);
	const Vector topLeft(-0.68f, 0.228f, 0.0f);
	zoomInButton = create_button_control("NavMapInZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomin.cmp",
		nullptr, "ui_select_item", nullptr, topRight, nullptr, popupSize, false, false, false, false, 0x4D5, 0, 0);
	ScaleModel(zoomInButton, 1.7f);
	zoomOutButton = create_button_control("NavMapOutZoom", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_zoomout.cmp",
		nullptr, "ui_select_item", nullptr, topRight, nullptr, popupSize, false, false, false, false, 0x4D6, 0, 0);
	ScaleModel(zoomOutButton, 1.7f);
	setWaypointButton = create_button_control("NavMapSetWaypointButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_addwaypoint.cmp", nullptr, "ui_select_item", nullptr, topLeft,
		nullptr, popupSize, false, false, false, false, 0x4D7, 0, 0);
	ScaleModel(setWaypointButton, 1.7f);
	bestPathButton = create_button_control("NavMapBestPathButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_shortestpath.cmp", nullptr, "ui_select_item", nullptr, topLeft,
		nullptr, popupSize, false, false, false, false, 0x56E, 0, 0);
	ScaleModel(bestPathButton, 1.7f);
	jumpToSystemButton = create_button_control("NavMapJumpGateButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_jumptosystem.cmp", nullptr, "ui_select_item", nullptr, topLeft,
		nullptr, popupSize, false, false, false, false, 0x571, 0, 0);
	ScaleModel(jumpToSystemButton, 1.7f);
	selectObjectButton = create_button_control("NavMapSelectObjectButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selectorhand.cmp", nullptr, "ui_select_item", nullptr, topLeft,
		nullptr, popupSize, false, false, false, false, 0x572, 0, 0);
	ScaleModel(selectObjectButton, 1.7f);
	infoButton = create_button_control("NavMapInfo", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_info.cmp", nullptr,
		"ui_select_item", nullptr, topRight, nullptr, popupSize, false, false, false, false, 0x4D9, 0, 0);
	ScaleModel(infoButton, 1.7f);
	clearWaypointButton = create_button_control("NavMapClearWaypointButton",
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_subtractwaypoint.cmp", nullptr, "ui_select_item", nullptr, topLeft,
		nullptr, popupSize, false, false, false, false, 0x4D8, 0, 0);
	ScaleModel(clearWaypointButton, 1.7f);

	// The mission panel (its text and the infocard hidden), the waypoints'
	// clear button, the mission's abort button and the question's two.
	missionText = create_rich_text("NavMapInfoText", 0.27f, 0.33f, Vector(PANEL_LEFT + 0.93f, -0.06f, 0.0f), true);
	missionText->visible = false;
	infocard = create_rich_text("NavMapInfoCard", 0.43f, 0.41f, Vector(0.4f, -0.02f, 0.0f), true);
	infocard->visible = false;
	missionTitle = create_text("NavMapInfoTitle", "Normal", Vector(PANEL_LEFT + 0.36f, 0.256f, 0.0f), nullptr, 0.32f,
		0.03f, 2.1f, 0, 1, 0, true);
	clearWaypointsButton = create_button("NavMapClearAllWaypointsButton", "ui_select_item",
		Vector(PANEL_RIGHT - 0.516f, -0.237f, 0.0f), Vector(0.146f, 0.026f, 0.0f), false, false, 0x327, 0, 0);
	clearWaypointsText = create_text("NavMapClearAllWaypointsText", "ButtonText",
		Vector(PANEL_RIGHT - 0.659f, -0.209f, 0.0f), nullptr, 0.288f, 0.03f, 1.9f, 0x219D, 1, 0, true);
	abortButton = create_button("NavMapAbortMissionButton", "ui_select_item", Vector(PANEL_LEFT + 0.53f, -0.23f, 0.0f),
		Vector(0.133f, 0.026f, 0.0f), false, false, 0x328, 0, 0);
	abortText = create_text("NavMapAbortMissionText", "ButtonText", Vector(PANEL_LEFT + 0.397f, -0.206f, 0.0f), nullptr,
		0.266f, 0.03f, 1.9f, 0x4DA, 1, 0, true);
	SetHidden({ abortButton, abortText }, true);
	abortYesButton = create_button("NavMapAbortYesButton", "ui_select_item", Vector(PANEL_LEFT + 0.447f, -0.23f, 0.0f),
		Vector(0.067f, 0.026f, 0.0f), false, false, 0x329, 0, 0);
	abortYesText = create_text("NavMapAbortYesText", "ButtonText", Vector(PANEL_LEFT + 0.381f, -0.206f, 0.0f), nullptr,
		0.132f, 0.03f, 1.9f, IDS_YES, 1, 0, true);
	abortNoButton = create_button("NavMapAbortNoButton", "ui_select_item", Vector(PANEL_LEFT + 0.617f, -0.23f, 0.0f),
		Vector(0.067f, 0.026f, 0.0f), false, false, 0x32A, 0, 0);
	abortNoText = create_text("NavMapAbortNoText", "ButtonText", Vector(PANEL_LEFT + 0.55f, -0.206f, 0.0f), nullptr,
		0.132f, 0.03f, 1.9f, IDS_NO, 1, 0, true);
	SetHidden({ abortYesButton, abortYesText, abortNoButton, abortNoText }, true);

	// The pop-up's bridge.
	popupBridge = create_static("NavMapOptionBridge", "Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_selector.3db",
		Vector(0.0f, 0.0f, 0.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0,
		false, Vector(0.0f, 0.0f, 0.0f));
	popupBridge->handle_message(WIN_HIDE, 1, 0);

	// The three rows of the waypoints or the objectives, their scroll bar
	// and their texts (wrapped).
	static const float rowY[3] = { 0.181f, 0.046f, -0.089f };
	for (int i = 0; i < 3; i++)
	{
		char name[64];
		sprintf(name, "NavMapMissionObjective%d", i + 1);
		rowFrames[i] = create_wire_static(name, Vector(PANEL_RIGHT - 0.547f, rowY[i], 0.0f), Vector(0.146f, 0.068f, 0.0f),
			false, false, 0, 0);
	}
	rowScroll = create_scroll("NavMapMissionObjectiveScroll", Vector(PANEL_RIGHT + 0.3261f, -0.058f, 0.0f), 0.019f,
		0.285f, 0, 5, 3, false);
	for (int i = 0; i < 3; i++)
	{
		char name[64];
		sprintf(name, "NavMapMissionObjectiveText%d", i + 1);
		rowTexts[i] = create_text(name, "NewsMission", Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[i], 0.0f), nullptr, 0.285f,
			0.03f, 1.4f, 0, 0, 0, true);
		rowTexts[i]->block->set_wrap(true);
	}

	// The houses' labels on the universe map (hidden).
	houseLabels[0] = create_text("NavMapLibertyLabel", "SubHeader", Vector(-0.055f, -0.09f, 0.0f), nullptr, 0.132f, 0.03f,
		1.9f, 0x4E1, 0, 0, true);
	houseLabels[1] = create_text("NavMapBretoniaLabel", "SubHeader", Vector(-0.245f, -0.123f, 0.0f), nullptr, 0.132f,
		0.03f, 1.9f, 0x4E2, 0, 0, true);
	houseLabels[2] = create_text("NavMapKusariLabel", "SubHeader", Vector(0.005f, 0.121f, 0.0f), nullptr, 0.132f, 0.03f,
		1.9f, 0x4E3, 0, 0, true);
	houseLabels[3] = create_text("NavMapRheinlandLabel", "SubHeader", Vector(0.065f, -0.15f, 0.0f), nullptr, 0.132f,
		0.03f, 1.9f, 0x4E4, 0, 0, true);
	SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, true);
	modeTitle = create_text("NavMapFilterTitle", "Normal", Vector(-0.274f, 0.266f, 0.0f), nullptr, 0.547f, 0.03f, 1.5f, 0,
		1, 0, true);

	// The grid's labels: the columns A - H, the rows 1 - 8.
	char name[256];
	for (int i = 0; i < 8; i++)
	{
		sprintf(name, "NavMapGridLetter%c", 'A' + i);
		gridColumns[i] = create_text(name, "Normal", Vector(i * 0.07f - 0.279f, -0.294f, 0.0f), nullptr, 0.08f, 0.03f,
			1.9f, FmtStrIds::IDS_GRID_LETTERS + i, 1, 0, true);
	}
	for (int i = 0; i < 8; i++)
	{
		sprintf(name, "NavMapGridNumber%d", i + 1);
		gridRows[i] = create_text(name, "Normal", Vector(-0.309f, 0.252f - i * 0.07f, 0.0f), nullptr, 0.032f, 0.03f, 1.9f,
			IDS_GRID_ROW + i, 1, 0, true);
	}

	// The legend's labels (light blue, hidden).
	static const char* const legendNames[5] =
	{
		"NavMapHostileLabel", "NavMapFriendlyLabel", "NavMapNeutralLabel", "NavMapPlayerShipLabel",
		"NavMapMissionWaypointsLabel"
	};
	static const float legendY[5] = { 0.194f, 0.09f, 0.14f, -0.047f, -0.198f };
	static const unsigned int legendIds[5] = { 0x553, 0x555, 0x556, 0x557, 0x3AF };
	for (int i = 0; i < 5; i++)
	{
		legendLabels[i] = create_text(legendNames[i], "Normal", Vector(-0.159f, legendY[i], 0.0f), nullptr, 0.53f, 0.03f,
			2.2f, legendIds[i], 0, 0, true);
		legendLabels[i]->handle_message(WIN_HIDE, 1, 0);
		SetTextColor(legendLabels[i], colorLightBlue, true);
	}

	// The infocard's close button.
	closeInfocardButton = create_button("NavMapCloseInfocardButton", "ui_select_item", Vector(0.0f, -0.254f, 0.0f),
		Vector(0.133f, 0.026f, 0.0f), false, false, 0x32B, 0, 0);
	closeInfocardText = create_text("NavMapCloseInfocardText", "ButtonText", Vector(-0.133f, -0.229f, 0.0f), nullptr,
		0.266f, 0.03f, 1.9f, 0x3A1, 1, 0, true);
	closeInfocardButton->hide();
	closeInfocardText->hide();

	// The list of the known bases: 15 rows, its scroll bar and titles.
	for (int i = 0; i < 15; i++)
	{
		float y = 0.171f - i * 0.03f;
		sprintf(name, "NavMapBaseText%d", i);
		listNames[i] = create_text(name, "ItemName", Vector(-0.259f, y, 0.0f), nullptr, 0.39f, 0.03f, 1.9f, 0, 0, 0, true);
		sprintf(name, "NavMapBaseSystemText%d", i);
		listSystems[i] = create_text(name, "ItemName", Vector(0.019f, y, 0.0f), nullptr, 0.21f, 0.03f, 1.9f, 0, 0, 0, true);
	}
	listScroll = create_scroll("NavMapBaseListScroll", Vector(0.829f, -0.058f, 0.0f), 0.019f, 0.406f, 0, 5, 3, false);
	listHeaders[0] = create_text("NavMapBaseTitleText", "SubHeader", Vector(-0.261f, 0.219f, 0.0f), nullptr, 0.279f,
		0.03f, 1.9f, 0x3CC, 0, 0, true);
	listHeaders[1] = create_text("NavMapSystemTitleText", "SubHeader", Vector(0.016f, 0.219f, 0.0f), nullptr, 0.219f,
		0.03f, 1.9f, 0x3CD, 0, 0, true);

	update_route_buttons();
	list_rows();
	update_jumps();
	close_popup();
	show_mission();
	list_rows();
	if (Player_GetObjectiveCount() > 0)
		mapMode = MODE_MISSIONS;
	else if (mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
		mapMode = MODE_PHYSICAL;
	labelButton->handle_message(WIN_SET_SELECTED, labelsShown, 0);
	set_mode(mapMode);
	select_reputation_view(reputationView);
	hide();
	set_offset(Vector(0.624f, -0.23f, -0.22f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

// The map's resources made once: the zoomed maps' models and the universe
// map's (the first 1.5 times its size, the universe map 1.175 by 1.5),
// NavMapTextures.ini's shapes and those the fields, the routes and the
// lanes' animation draw with.
void NeuroNetNavMap::load_resources()
{
	if (resourcesLoaded)
		return;
	resourcesLoaded = true;

	zoomedMap.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", nullptr, true);
	zoomedMap2.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\zoomedmap_liberty.3db", nullptr, true);
	universeMap.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_prettymap.3db", nullptr, true);

	DALib::Engine->set_position(zoomedMap.instance, zoomedMapPosition);
	Transform transform = DALib::Engine->get_transform(zoomedMap.instance);
	for (int row = 0; row < 3; row++)
	{
		for (int column = 0; column < 3; column++)
			transform.d[row][column] *= 1.5f;
	}
	DALib::Engine->set_transform(zoomedMap.instance, transform);
	DALib::Engine->update_instance(zoomedMap.instance, 0, 0.0f);

	DALib::Engine->set_position(zoomedMap2.instance, zoomedMapPosition);
	DALib::Engine->update_instance(zoomedMap2.instance, 0, 0.0f);

	DALib::Engine->set_position(universeMap.instance, zoomedMapPosition);
	transform = DALib::Engine->get_transform(universeMap.instance);
	transform.d[0][0] *= 1.175f;
	transform.d[1][1] *= 1.5f;
	DALib::Engine->set_transform(universeMap.instance, transform);
	DALib::Engine->update_instance(universeMap.instance, 0, 0.0f);

	shapes.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NavMapTextures.ini", DALib::Data);
	for (int i = 0; i < 9; i++)
		batchShapes[i] = shapes.find_shape(batchShapeNames[i]);
	waypathShape = shapes.find_shape("nav_waypathtexture");
	for (int i = 0; i < 16; i++)
	{
		char name[64];
		sprintf(name, "TLRanimated_%.2d", i + 1);
		laneShapes[i] = shapes.find_shape(name);
	}
}

// The map opened the first time: the resources; in a system's view the
// system asked for (else the player's) with its title, else the universe's
// systems; the map rectangle's corners; the buttons of the views hidden.
void NeuroNetNavMap::open()
{
	if (opened)
		return;
	opened = true;
	load_resources();
	pan = Vector(0.0f, 0.0f, 0.0f);
	if (view != VIEW_UNIVERSE)
	{
		if (pendingSystem != 0)
		{
			shownSystem = Universe::get_system(pendingSystem);
			pendingSystem = 0;
		}
		else
			shownSystem = Universe::get_system(Player_GetSystem());
		drawn = false;
		layoutPending = true;
		show_system_title();
	}
	else
		add_systems();

	corners[0] = mapCorner;
	corners[1] = mapCorner + Vector(mapSize.x, 0.0f, 0.0f);
	corners[2] = mapCorner + mapSize;
	corners[3] = mapCorner + Vector(0.0f, mapSize.y, 0.0f);
	SetHidden({ universeButton, labelButton, physicalButton, politicalButton, patrolButton, missionButton,
		mineableButton, modeTitle, legendButton, basesButton, reputationButtons[0], reputationButtons[1],
		reputationButtons[2] }, true);
	update();
}

// The player's marker put on the map at its place and heading (not shown on
// another system's map), the ten digits' models loaded (yellow, 0.6 times
// their size).
void NeuroNetNavMap::add_player_marker()
{
	Vector position;
	float heading;
	get_player_place(position, heading);
	playerMarker = add_object(NAVOBJ_PLAYER, 0, position, markerRadius, "NNM_SM_INFO_POSITION", IDS_PLAYER_POSITION, 0,
		heading, 0, 0);
	if (playerMarker != nullptr)
	{
		playerMarker->pulse = -1.0f;
		if (view != VIEW_UNIVERSE && shownSystem->get_id() != Player_GetSystem())
			playerMarker->shown = false;
	}

	for (int i = 0; i < 10; i++)
	{
		char file[512];
		sprintf(file, "Interface\\NeuroNet\\NavMap\\NewNavMap\\waypoint%d.3db", i);
		digits[i].load(file, nullptr, true);
		digits[i].set_color(colorYellow);
		Transform transform = DALib::Engine->get_transform(digits[i].instance);
		transform.Matrix::scale(0.6f);
		DALib::Engine->set_transform(digits[i].instance, transform);
	}
}

// The universe map's systems: each a star at its place on the universe's
// 16 by 16 grid, spread over -100000 .. 100000 (the rows on z, 5000
// further), with a random radius (3000 - 5000), pulse colour, phase and
// speed; shown once visited. Then the jump connections.
void NeuroNetNavMap::add_systems()
{
	scale = 1.0f;
	reachX = MAP_REACH;
	reachZ = MAP_REACH;
	for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr; system = Universe::GetNextSystem())
	{
		float radius = static_cast<float>(rand() * 2000 / 0x8000 + 3000);
		const Vector& grid = system->get_position();
		Vector position;
		position.x = grid.x * (1.0f / 15.0f) * 200000.0f - 100000.0f;
		position.y = 0.0f;
		position.z = grid.y * (1.0f / 15.0f) * 200000.0f - 100000.0f + 5000.0f;

		NavMapObject* object = add_object(NAVOBJ_SOLAR, OBJ_SUN, position, radius, "NAV_star", system->get_name(),
			system->get_ids_info(), 0.0f, system->get_id(), system->get_visit());
		if (object == nullptr)
			continue;
		object->system = system;
		object->colorKind = rand() * 7 / 0x8000;
		object->pulse = (rand() * 900 / 0x8000 + 100) * 0.001f;
		object->pulseSpeed = (rand() * 100 / 0x8000 + 1) * 0.01f;
		object->baseRadius = radius;
		refresh_visit(object);
	}
	update_jumps();
}

// The shown system's objects put on the map: the lanes and the rings
// cleared; each trade lane ring kept with its neighbours (one in the middle
// of a lane is not drawn itself); the solars of the types shown (never the
// asteroids) at the map's scale with their radius, model and names - moons
// and planets turned towards the system's centre, suns a little
// transparent, an object with a goto system leading to it. Then the lanes
// built, the fields gathered and, unless the player has been to the system,
// the lanes cleared again.
void NeuroNetNavMap::add_system_objects()
{
	reachX = MAP_REACH;
	reachZ = MAP_REACH;
	lanes.clear();
	rings.clear();
	unsigned int count = shownSystem->get_object_count();
	if (is_hidden(shownSystem))
		count = 0;
	scale = shownSystem->get_nav_map_scale();

	Universe::ISystem::Object object;
	for (unsigned int i = 0; i < count; i++)
	{
		if (!shownSystem->get_object(i, object))
			continue;
		const Archetype::Solar* solar = Archetype::GetSolar(object.archID);
		if (solar == nullptr)
			continue;

		unsigned int type = solar->type;
		if (type & OBJ_TRADELANE_RING)
		{
			NavMapRing ring;
			ring.nickname = object.nickname;
			ring.position = object.position;
			ring.nextRing = object.nextRing;
			ring.prevRing = object.prevRing;
			rings.push_back(ring);
			if (object.prevRing.data[0] != 0 && object.nextRing.data[0] != 0)
				type = OBJ_NONE;
		}
		if (!(shownTypes & type) || type == OBJ_ASTEROID)
			continue;

		const Archetype::CliSolar* cli = static_cast<const Archetype::CliSolar*>(solar->cliObj);
		float angle = CentreAngle(type, object.position.x, object.position.z);
		NavMapObject* mapObject = add_object(NAVOBJ_SOLAR, type, object.position * scale, solar->solarRadius,
			cli->shapeName, object.idsName, object.idsInfo, angle, CreateID(object.nickname), object.visit);
		if (mapObject == nullptr)
			continue;
		if (type & OBJ_SUN)
			mapObject->model.color.alpha = 0.99f;
		if (object.gotoSystem != 0)
			mapObject->system = Universe::get_system(object.gotoSystem);
	}

	build_lanes();
	if (is_hidden(shownSystem))
		zones.clear();
	else
		collect_zones();
	if (!has_visited_system())
		lanes.clear();
}

// The trade lanes: from each ring that starts a lane (a next ring, no
// previous one) the rings are followed by their next ring's names, a lane
// in the map's scale added from each ring to the next; the rings emptied
// after.
void NeuroNetNavMap::build_lanes()
{
	int count = static_cast<int>(rings.size());
	for (int i = 0; i < count; i++)
	{
		NavMapRing& ring = rings[i];
		if (ring.prevRing.data[0] != 0 || ring.nextRing.data[0] == 0)
			continue;
		ring.nickname.data[0] = 0;
		TString<32> next = ring.nextRing;
		Vector from = ring.position;
		bool done = false;
		while (!done)
		{
			// A next ring no ring is named (or one already on a lane) ends
			// the lane.
			done = true;
			for (int j = 0; j < count; j++)
			{
				NavMapRing& other = rings[j];
				if (other.nickname.data[0] == 0 || _stricmp(next, other.nickname) != 0)
					continue;
				lanes.push_back({ from * scale, other.position * scale });
				other.nickname.data[0] = 0;
				from = other.position;
				if (other.nextRing.data[0] != 0)
				{
					next = other.nextRing;
					done = false;
				}
				break;
			}
		}
	}
	rings.clear();
}

// The player's place on the map and heading (degrees, 0 - 360). On the
// universe map the place of the player's system - as add_systems puts it -
// and no heading; else the ship's position (docked: the base's) and its
// heading, in the map's scale.
void NeuroNetNavMap::get_player_place(Vector& position, float& heading)
{
	heading = 0.0f;
	if (view == VIEW_UNIVERSE)
	{
		position = Vector(0.0f, 0.0f, 0.0f);
		for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr; system = Universe::GetNextSystem())
		{
			if (system->get_id() == Player_GetSystem())
			{
				const Vector& grid = system->get_position();
				position.x = grid.x * 13333.333f - 100000.0f;
				position.y = 0.0f;
				position.z = grid.y * 13333.333f - 100000.0f + 5000.0f;
				return;
			}
		}
		return;
	}

	position = *Player_GetPosition();
	if (Player_InBase())
	{
		const Universe::IBase* base = Universe::get_base(*Player_GetBase());
		if (base != nullptr)
			position = get_base_position(base->get_id(), Universe::get_system(Player_GetSystem()));
	}
	else
	{
		const Matrix* orientation = Player_GetOrientation();
		float x = orientation->d[0][2];
		float z = orientation->d[2][2];
		float length = sqrtf(x * x + z * z);
		heading = -HeadingAngle(x / length, z / length) * (180.0f / PI);
		while (heading < 0.0f)
			heading += 360.0f;
		while (heading >= 360.0f)
			heading -= 360.0f;
	}
	position *= scale;
}

// Where the base is in the system, as GetBasePosition finds it; the object
// docking with it is kept for the next call.
Vector NeuroNetNavMap::get_base_position(unsigned int base, const Universe::ISystem* system)
{
	if (positionBase == base)
		return basePosition;
	if (system != nullptr)
	{
		if (FindDockingObject(system, base, basePosition))
		{
			positionBase = base;
			return basePosition;
		}
		Vector position;
		int solarInfocard;
		if (NN_Help_FindMissionSolar(base, position, solarInfocard))
			return position;
	}
	return Vector(0.0f, 0.0f, 0.0f);
}

// An object added to the map with its model (nullptr: there is no such
// model file).
NavMapObject* NeuroNetNavMap::add_object(int kind, unsigned int type, const Vector& position, float radius,
	const char* model, int ids, int infocardIds, float angle, unsigned int id, unsigned char visit)
{
	NavMapObject* object = new NavMapObject;
	object->kind = kind;
	object->type = type;
	object->position = position;
	object->radius = radius;
	object->baseRadius = radius;
	object->angle = angle;
	object->shown = true;
	object->ids = ids;
	object->infocard = infocardIds;
	object->colorKind = 0;
	object->waypoint = 0;
	object->system = nullptr;
	object->id = id;
	object->visit = visit;
	if (!LoadSpaceObject(object, model))
	{
		delete object;
		return nullptr;
	}
	objects.push_back(object);
	return object;
}

// The mouse is on the window, or - with the panels out - on one of their
// boxes (0.19 by 0.28) 0.54 right and 0.536 left of the window's model.
bool NeuroNetNavMap::hit_test(const Vector& mouse)
{
	if (WinControl::hit_test(mouse))
		return true;
	if (!panelsShown)
		return false;
	Transform model;
	if (object.is_valid())
		model = DALib::Engine->get_transform(object.instance);
	WinSize box(0.19f, 0.28f, 0.0f);
	Transform panel = model;
	panel.translation += Vector(0.54f, 0.0f, 0.0f);
	if (box.hit(panel, mouse))
		return true;
	panel = model;
	panel.translation -= Vector(0.536f, 0.0f, 0.0f);
	return box.hit(panel, mouse);
}

// The mouse on the map as a point of the shown system (x, z; y 0): false
// off the map's pixel rectangle. In the zoomed view through the zoom and
// the pan, else across the map's half size.
bool NeuroNetNavMap::get_mouse_point(Vector& point)
{
	float x = static_cast<float>(MousePosition.x);
	float y = static_cast<float>(MousePosition.y);
	float dx = x - rectCorner.x;
	float dy = y - rectCorner.y;
	if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.x && dy < rectSize.y))
		return false;

	Vector mouse;
	camera.screen_to_point(mouse, x, y);
	float depth = OVERLAY_DEPTH / mouse.z;
	mouse.x *= depth;
	mouse.y *= depth;
	if (view == VIEW_SYSTEM || view == VIEW_UNIVERSE)
	{
		point.x = mouse.x / (mapSize.x * 0.5f) * reachX;
		point.z = -(mouse.y / (mapSize.y * 0.5f)) * reachZ;
		point.y = 0.0f;
		return true;
	}
	if (view == VIEW_ZOOMED)
	{
		float u = mouse.x / (mapSize.x * 0.5f) * 0.5f + 0.5f;
		float v = -1.0f / (mapSize.y * 0.5f) * mouse.y * 0.5f + 0.5f;
		Vector shown = mapSize / zoom;
		Vector offset(u * shown.x, v * shown.y, 0.0f);
		offset -= shown * 0.5f;
		offset -= Vector(pan.x, -pan.y, 0.0f);
		offset += mapSize * 0.5f;
		point.x = (offset.x / mapSize.x * 2.0f - 1.0f) * reachX;
		point.z = (offset.y / mapSize.y * 2.0f - 1.0f) * reachZ;
		point.y = 0.0f;
		return true;
	}
	return false;
}

// The mouse on the map as a fraction of it (0 - 1 across and down): false
// off its pixel rectangle.
bool NeuroNetNavMap::get_mouse_fraction(float& u, float& v)
{
	float x = static_cast<float>(MousePosition.x);
	float y = static_cast<float>(MousePosition.y);
	float dx = x - rectCorner.x;
	float dy = y - rectCorner.y;
	if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.x && dy < rectSize.y))
		return false;

	Vector point;
	camera.screen_to_point(point, x, y);
	float depth = OVERLAY_DEPTH / point.z;
	point.x *= depth;
	point.y *= depth;
	u = point.x / (mapSize.x * 0.5f) * 0.5f + 0.5f;
	v = -(point.y / (mapSize.y * 0.5f)) * 0.5f + 0.5f;
	return true;
}

// The mouse on the map as a point of the window's plane - the interface
// camera's ray through the pixel at the window's depth, relative to the
// window (z 0): false off the map's pixel rectangle.
bool NeuroNetNavMap::get_window_point(Vector& point)
{
	float dx = MousePosition.x - rectCorner.x;
	float dy = MousePosition.y - rectCorner.y;
	if (!(dx >= 0.0f && dy >= 0.0f && dx < rectSize.x && dy < rectSize.y))
		return false;

	Vector ray = PixelToWorld(interfaceCamera, MousePosition.x, MousePosition.y);
	ray *= (offset.z + transform.translation.z) / ray.z;
	ray += Vector(0.0025f, -0.001f, 0.0f);
	point = ray - get_position();
	point.z = 0.0f;
	return true;
}

namespace
{
	// The labels and the map's pane are offset from the map rectangle's
	// corners by this.
	const Vector paneOffset(0.005f, 0.048f, 0.0f);

	// The group members' positions asked of the server.
	void RequestGroupPositions()
	{
		g_pServer->RequestGroupPositions(clientID);
	}
}

void NeuroNetNavMap::move_to(const Vector& position)
{
	WinControl::move_to(position);
	labelPlace = Vector(position.x + 0.2f, position.y - 0.25f, position.z);
}

void NeuroNetNavMap::draw()
{
	// The panels' windows, the mission briefing's, the rows (the one under
	// the mouse last).
	WinControl* const panels[] =
	{
		rightWindow, leftWindow, missionTitle, missionText, clearWaypointsButton, clearWaypointsText, abortButton,
		abortText, abortYesButton, abortYesText, abortNoButton, abortNoText, rowScroll
	};
	for (WinControl* window : panels)
	{
		if (window != nullptr && window->visible)
			window->draw();
	}
	if (briefing)
	{
		briefingText->draw();
		continueButton->draw();
		continueText->draw();
	}
	for (int i = 0; i < 3; i++)
	{
		if (rowFrames[i] != nullptr && rowFrames[i]->visible && i != rowOver)
			rowFrames[i]->draw();
		if (rowTexts[i] != nullptr && rowTexts[i]->visible)
			rowTexts[i]->draw();
	}
	for (int i = 0; i < 3; i++)
	{
		if (rowFrames[i] != nullptr && rowFrames[i]->visible && i == rowOver)
			rowFrames[i]->draw();
	}
	// The rows' frames are static frames; ShareSides reads only what a
	// static frame has.
	WireControls_ShareSides(reinterpret_cast<WireButtonControl**>(rowFrames), 3);
	if (ButtonMover::IsActive() || (!panelsShown && clearWaypointsButton->visible))
		NeuroNet_FlushControls();
	draw_model();

	// The map in its own viewport (its pixel rectangle on the screen) and
	// camera.
	int viewport[4];
	glGetIntegerv(GL_VIEWPORT, viewport);
	int width = static_cast<int>(rectSize.x);
	int height = static_cast<int>(rectSize.y);
	int top = static_cast<int>(rectCorner.y);
	int left = static_cast<int>(rectCorner.x);
	if (top + height > screenHeight)
		height = screenHeight - top;
	if (left + width > screenWidth)
		width = screenWidth - left;
	if (top < 0)
		top = 0;
	if (left < 0)
		left = 0;
	glViewport(left, screenHeight - top - height, width, height, __FILE__, __LINE__);
	glCamera(&camera);

	if (mapMode != MODE_INFOCARD && mapMode != MODE_BASES && mapMode != MODE_LEGEND)
	{
		if (view == VIEW_UNIVERSE)
			DALib::Renderer->render_instance(&camera, universeMap.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		if (view == VIEW_SYSTEM || (nextView == VIEW_SYSTEM && view != VIEW_UNIVERSE))
			DALib::Renderer->render_instance(&camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		if (view == VIEW_ZOOMED || nextView == VIEW_ZOOMED)
			DALib::Renderer->render_instance(&camera, zoomedMap2.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		if (view == VIEW_UNIVERSE)
			draw_jumps();
		else
		{
			draw_zone_shapes();
			draw_fields();
			draw_lanes();
			draw_zone_outlines();
		}
		draw_routes();
		if (GetConfigOption(CONFIG_OBJECTS))
			draw_objects();
		draw_group();
	}
	else
	{
		// The first zoomed map full-size at the map's depth (mode 4: with the
		// legend over it).
		Transform saved = DALib::Engine->get_transform(zoomedMap.instance);
		Transform full;
		full.translation.z = MAP_DEPTH;
		DALib::Engine->set_transform(zoomedMap.instance, full);
		DALib::Engine->update_instance(zoomedMap.instance, 0, 0.0f);
		DALib::Renderer->render_instance(&camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		DALib::Engine->set_transform(zoomedMap.instance, saved);
		DALib::Engine->update_instance(zoomedMap.instance, 0, 0.0f);
		if (mapMode == MODE_LEGEND)
		{
			if (legend.instance == -1)
			{
				legend.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\NAV_legend.3db", nullptr, false);
				DALib::Engine->set_position(legend.instance, zoomedMapPosition);
				Transform scaled = DALib::Engine->get_transform(legend.instance);
				scaled.d[0][0] *= 1.175f;
				scaled.d[1][1] *= 1.5f;
				DALib::Engine->set_transform(legend.instance, scaled);
				DALib::Engine->update_instance(legend.instance, 0, 0.0f);
			}
			DALib::Renderer->render_instance(&camera, legend.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		}
	}
	if (fading)
	{
		// The system view's map faded over the views.
		zoomedMap.set_color(RGBA(255, 255, 255, static_cast<BYTE>(moveFade * 255.0f)));
		DALib::Renderer->render_instance(&camera, zoomedMap.instance, 1.0f, MAP_RENDER_FLAGS, nullptr, nullptr);
		zoomedMap.set_color(RGBA(255, 255, 255, 255));
	}

	// Back in the interface's viewport: the labels, the other windows, the
	// grid's labels.
	glViewport(viewport[0], viewport[1], viewport[2], viewport[3], __FILE__, __LINE__);
	glCamera(&interfaceCamera);
	if (view != VIEW_UNIVERSE && labelsShown)
		draw_labels();
	if (popupBridge->visible)
		NeuroNet_FlushControls();
	drawn = true;

	WinControl* const controls[] =
	{
		universeButton, labelButton, shipButton, closeButton, debugText, noBestPathText, physicalButton, legendButton,
		basesButton, politicalButton, houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3], patrolButton,
		missionButton, mineableButton, modeTitle, reputationButtons[0], reputationButtons[1], reputationButtons[2],
		zoomInButton, zoomOutButton, infoButton, clearWaypointButton, popupBridge, setWaypointButton, bestPathButton,
		jumpToSystemButton, selectObjectButton, infocard, closeInfocardButton, closeInfocardText
	};
	for (WinControl* window : controls)
	{
		if (window->visible)
			window->draw();
	}
	for (WinControl* label : gridColumns)
	{
		if (label != nullptr && label->visible)
			label->draw();
	}
	for (WinControl* label : gridRows)
	{
		if (label != nullptr && label->visible)
			label->draw();
	}

	if (mapMode == MODE_BASES)
	{
		// The list's rows and titles: light blue, the one under the mouse
		// blinking, the order's title yellow.
		Vector direction = PixelToWorld(interfaceCamera, MousePosition.x, MousePosition.y);
		direction.normalize();
		for (int i = 0; i < 15; i++)
		{
			if (listNames[i] == nullptr || !listNames[i]->visible || listSystems[i] == nullptr || !listSystems[i]->visible)
				continue;
			RGBA color = colorLightBlue;
			if (listNames[i]->hit_test(direction) || listSystems[i]->hit_test(direction))
				color = BlinkColor();
			SetTextColor(listNames[i], color, true);
			SetTextColor(listSystems[i], color, true);
			listNames[i]->draw();
			listSystems[i]->draw();
		}
		if (listScroll != nullptr && listScroll->visible)
			listScroll->draw();
		for (int i = 0; i < 2; i++)
		{
			if (listHeaders[i] == nullptr || !listHeaders[i]->visible)
				continue;
			RGBA color = colorLightBlue;
			if (byName == (i == 0))
				color = colorYellow;
			else if (listHeaders[i]->hit_test(direction))
				color = BlinkColor();
			SetTextColor(listHeaders[i], color, true);
			listHeaders[i]->draw();
		}
	}
	if (mapMode == MODE_LEGEND)
	{
		for (TextControl* label : legendLabels)
			label->draw();
	}
	else if (mapMode != MODE_INFOCARD && mapMode != MODE_BASES && systemTitle != nullptr && systemTitle->visible)
		systemTitle->draw();
	post_draw();
}

// The objects shown drawn (the config's objects option): on the system view
// only the solars of a radius of 550 at the map's scale, on the zoomed view
// only those within reach of the view (both while no move is under way);
// the route marks as a diamond at 0.4 times its size (no number) or with
// their number's digits over it; the player's target and the planets left
// out every other second.
void NeuroNetNavMap::draw_objects()
{
	unsigned int target = 0;
	if (!Player_InBase())
	{
		GameObject* player = Space_GetPlayer();
		if (player != nullptr)
		{
			IObjRW* targeted = static_cast<Ship*>(player)->get_cship()->get_target();
			if (targeted != nullptr)
				target = targeted->get_id();
		}
	}

	for (NavMapObject* object : objects)
	{
		if (!object->shown)
			continue;
		if (!moving)
		{
			if (view == VIEW_SYSTEM)
			{
				if (object->radius * scale < SMALLEST_DRAWN)
					continue;
			}
			else if (view == VIEW_ZOOMED)
			{
				const Vector& position = DALib::Engine->get_position(object->model.instance);
				float dx = position.x - pan.x;
				float dy = position.y - pan.y;
				if (dy * dy + dx * dx > 0.3f)
					continue;
			}
		}
		if (drawn && blink && object->kind == NAVOBJ_PLAYER)
			continue;
		if (drawn && blink && object->kind == NAVOBJ_SOLAR && object->id == target)
			continue;
		int number = object->colorKind;
		if (drawn && object->kind == NAVOBJ_OBJECTIVE && number == -1)
			continue;

		INSTANCE_INDEX instance = object->model.instance;
		if (!drawn || (object->kind != NAVOBJ_WAYPOINT && object->kind != NAVOBJ_OBJECTIVE))
		{
			DALib::Renderer->render_instance(&camera, instance, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
			continue;
		}

		if (number == 0)
		{
			// The diamond alone, smaller.
			Transform saved = DALib::Engine->get_transform(instance);
			Transform scaled = saved;
			scaled.Matrix::scale(0.4f);
			DALib::Engine->set_transform(instance, scaled);
			DALib::Engine->update_instance(instance, 0, 0.0f);
			DALib::Renderer->render_instance(&camera, instance, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
			DALib::Engine->set_transform(instance, saved);
			DALib::Engine->update_instance(instance, 0, 0.0f);
			continue;
		}

		DALib::Renderer->render_instance(&camera, instance, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
		Vector position = DALib::Engine->get_position(instance);
		if (number < 10)
		{
			INSTANCE_INDEX digit = digits[number].instance;
			DALib::Engine->set_position(digit, position);
			DALib::Engine->update_instance(digit, 0, 0.0f);
			DALib::Renderer->render_instance(&camera, digit, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
		}
		else
		{
			INSTANCE_INDEX tens = digits[number / 10].instance;
			DALib::Engine->set_position(tens, Vector(position.x - DIGIT_OFFSET, position.y, position.z));
			DALib::Engine->update_instance(tens, 0, 0.0f);
			DALib::Renderer->render_instance(&camera, tens, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
			INSTANCE_INDEX ones = digits[number % 10].instance;
			DALib::Engine->set_position(ones, Vector(position.x + DIGIT_OFFSET, position.y, position.z));
			DALib::Engine->update_instance(ones, 0, 0.0f);
			DALib::Renderer->render_instance(&camera, ones, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
		}
	}
}

void NeuroNetNavMap::update()
{
	WinControl::update();
	ButtonMover::Update();
	update_panels();

	// The ship button away from the player's system or on the universe map
	// (not while the map moves).
	bool shown = shownSystem->get_id() != Player_GetSystem() || view == VIEW_UNIVERSE;
	if (moving)
		shown = false;
	if (shown != shipButton->visible)
		shipButton->handle_message(WIN_HIDE, !shown, 0);

	// The pop-up closed once the mouse left its point.
	if (popupOpen)
	{
		Vector place;
		if (get_window_point(place))
		{
			place -= popupPlace;
			if (place.x * place.x + place.y * place.y > 0.005f)
			{
				popupOpen = false;
				close_popup();
			}
		}
	}

	corners[0] = mapCorner;
	corners[1] = mapCorner + Vector(mapSize.x, 0.0f, 0.0f);
	corners[2] = mapCorner + mapSize;
	corners[3] = mapCorner + Vector(0.0f, mapSize.y, 0.0f);

	// A system shown: its objects laid out once the map was drawn (and the
	// place asked for centred).
	if (layoutPending && drawn)
	{
		layoutPending = false;
		add_system_objects();
		add_player_marker();
		place_objects();
		if (pendingPlace)
		{
			pendingPlace = false;
			pendingPosition *= scale;
			targetU = (pendingPosition.x + reachX) / (reachX + reachX);
			targetV = (pendingPosition.z + reachZ) / (reachZ + reachZ);
			begin_pan();
		}
	}

	// A system asked for: on a system's view its map, on the universe map
	// the fade to it.
	if (!moving && requestedSystem != nullptr)
	{
		if (requestedSystem == shownSystem && (view == VIEW_ZOOMED || view == VIEW_SYSTEM))
			requestedSystem = nullptr;
		else if (view == VIEW_SYSTEM || view == VIEW_ZOOMED)
		{
			set_mode(MODE_PHYSICAL);
			shownSystem = requestedSystem;
			show_system_title();
			zoom = 1.0f;
			fading = false;
			moving = false;
			to_system_view();
			nextView = view;
		}
		else
		{
			for (NavMapObject* object : objects)
			{
				if (object->system == requestedSystem)
				{
					shownSystem = object->system;
					begin_fade(VIEW_SYSTEM);
					InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
					break;
				}
			}
		}
	}

	bool moved = false;
	float dt = static_cast<float>(Timing_GetDelta());

	// The tool tips over the map: an objective mark's text, an object's
	// name, a group member's name, the zone's name.
	if (!ToolTip_IsRequested() && mapMode != MODE_LEGEND && mapMode != MODE_INFOCARD && mapMode != MODE_BASES)
	{
		Vector point;
		if (get_mouse_point(point))
		{
			NavMapObject* object = find_object(point, false);
			if (object != nullptr)
			{
				ToolTipInfo tip;
				if (object->kind == NAVOBJ_OBJECTIVE && object->text.str != nullptr)
				{
					tip.text.assign(object->text.str);
					RequestTip(tip);
				}
				else
				{
					tip.ids = object->ids;
					tip.id = static_cast<int>(reinterpret_cast<intptr_t>(object));
					if (tip.ids != 0)
						RequestTip(tip);
				}
			}
			else if (view != VIEW_UNIVERSE)
			{
				int reputation = find_group_member(point);
				if (reputation != -1)
				{
					// As shipped: the name is shown when the member's
					// affiliation cannot be read or is none.
					unsigned int affiliation;
					if (Reputation::Vibe::GetAffiliation(reputation, affiliation, false) != 0 ||
						affiliation == static_cast<unsigned int>(-1))
					{
						FmtStr first;
						FmtStr last;
						const unsigned short* name;
						if (Reputation::Vibe::GetName(reputation, first, last, name) == 0)
						{
							ToolTipInfo tip;
							tip.text.assign(reinterpret_cast<const wchar_t*>(name));
							tip.id = reputation + 1;
							RequestTip(tip);
						}
					}
				}
				else
				{
					const Universe::IZone* zone = NavMap_FindZone(shownSystem, point / scale, true, false, allVisited);
					if (zone != nullptr)
					{
						ToolTipInfo tip;
						tip.ids = zone->get_name();
						tip.id = static_cast<int>(reinterpret_cast<intptr_t>(zone));
						if (tip.ids != 0)
							RequestTip(tip);
					}
				}
			}
		}
	}

	// The zoomed view dragged (after more than 4 pixels; the pan kept within
	// half the map).
	if (dragging)
	{
		if (!moving && (mouseButtons & 1))
		{
			if (!dragged && abs(dragX - MousePosition.x) + abs(dragY - MousePosition.y) > 4)
				dragged = true;
		}
		else
		{
			dragging = false;
			dragged = false;
		}
		if (dragged)
		{
			int dx = MousePosition.x - dragX;
			int dy = dragY - MousePosition.y;
			Vector move(dx * 2.0f / rectSize.x, dy * 2.0f / rectSize.y, 0.0f);
			pan += move * (mapSize.x / (zoom + zoom));
			Vector half = mapSize * 0.5f;
			if (pan.x < -half.x)
				pan.x = -half.x;
			else if (pan.x > half.x)
				pan.x = half.x;
			if (pan.y < -half.y)
				pan.y = -half.y;
			else if (pan.y > half.y)
				pan.y = half.y;
			place_zoomed_map(view, 1.0f);
			dragX = MousePosition.x;
			dragY = MousePosition.y;
			moved = true;
			place_grid_labels();
		}
	}

	// The map's pixel rectangle through the interface camera, and its own
	// camera's pane.
	Vector at(paneOffset.x + corners[0].x, paneOffset.y + corners[2].y, -1.25f);
	interfaceCamera.point_to_screen(rectCorner.x, rectCorner.y, rectCorner.z, at);
	rectCorner.x = floorf(rectCorner.x);
	rectCorner.y = floorf(rectCorner.y);
	at.x = paneOffset.x + corners[2].x;
	at.y = paneOffset.y + corners[0].y;
	Vector end;
	interfaceCamera.point_to_screen(end.x, end.y, end.z, at);
	end.x = floorf(end.x);
	end.y = floorf(end.y);
	rectSize = end - rectCorner;
	ViewRect pane;
	pane.x0 = static_cast<int>(rectCorner.x);
	pane.y0 = static_cast<int>(rectCorner.y);
	pane.x1 = static_cast<int>(rectSize.x + rectCorner.x);
	pane.y1 = static_cast<int>(rectSize.y + rectCorner.y);
	camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
	camera.set_fovx(interfaceCamera.fovx);
	camera.set_pane(pane, true);

	// The player's marker and the route marks (the universe map: the
	// systems' pulse).
	if (view != VIEW_UNIVERSE)
	{
		if (playerMarker != nullptr)
		{
			Vector position;
			float heading;
			get_player_place(position, heading);
			if (position.x != playerMarker->position.x || position.y != playerMarker->position.y ||
				position.z != playerMarker->position.z || playerMarker->angle != heading)
			{
				playerMarker->position = position;
				playerMarker->angle = heading;
				moved = true;
			}
		}
		if (update_route_marks())
			moved = true;
	}
	else
	{
		update_pulse();
		moved = true;
	}

	blinkTime += static_cast<float>(Timing_GetDelta());
	while (blinkTime > 1.0f)
	{
		blinkTime -= 1.0f;
		blink = !blink;
	}

	// The move of the views: a fade, or a pan and zoom eased over its time.
	if (moving)
	{
		moveTime += dt;
		if (moveTime >= moveDuration)
		{
			moveTime = moveDuration;
			moving = false;
			if (nextView == VIEW_UNIVERSE)
			{
				// Faded out of a system's view: the universe map, faded in;
				// faded in: the texts' own colours back. The rest of the
				// frame waits for the next one.
				fading = false;
				if (view == VIEW_UNIVERSE)
				{
					set_view_text_color(colorLightBlue, false);
					show_mission();
				}
				else
				{
					zoom = 1.0f;
					to_universe_view();
					begin_fade(VIEW_UNIVERSE);
				}
				return;
			}
			if (nextView == VIEW_SYSTEM && view != VIEW_ZOOMED)
			{
				// The same into a system's view.
				fading = false;
				if (view == VIEW_SYSTEM)
				{
					set_view_text_color(colorLightBlue, false);
					show_mission();
				}
				else
				{
					to_system_view();
					show_system_title();
					begin_fade(VIEW_SYSTEM);
				}
				return;
			}
			view = nextView;
			zoomedMap.set_color(RGBA(255, 255, 255, 255));
			zoomedMap2.set_color(RGBA(255, 255, 255, 255));
		}

		float t = 1.0f - (cosf(moveTime / moveDuration * PI) + 1.0f) * 0.5f;
		moveFade = t;
		if (fading)
		{
			if (nextView == view)
				moveFade = 1.0f - t;
			RGBA color = colorLightBlue;
			color.a = static_cast<BYTE>((1.0f - moveFade) * color.a);
			set_view_text_color(color, true);
		}
		else
		{
			pan = moveDelta * t;
			moved = true;
			zoom = reachX / (moveReach + pan.z);
			pan.z = 0.0f;
			pan += moveFrom;
			if (nextView != VIEW_UNIVERSE)
			{
				if (view == VIEW_ZOOMED)
				{
					place_zoomed_map(view, 1.0f - t);
					place_zoomed_map(nextView, t);
				}
				else if (view == VIEW_SYSTEM)
				{
					place_zoomed_map(nextView, t);
					place_zoomed_map(view, 1.0f);
				}
			}
			place_grid_labels();
		}
	}

	// The no-best-path notice for 8 s.
	if (bestPathFailed)
	{
		bestPathFailed = false;
		noBestPathText->handle_message(WIN_HIDE, 0, 0);
		noBestPathTime = 8.0f;
	}
	if (noBestPathTime > 0.0f)
	{
		noBestPathTime -= static_cast<float>(Timing_GetDelta());
		if (noBestPathTime <= 0.0f)
		{
			noBestPathText->handle_message(WIN_HIDE, 1, 0);
			noBestPathTime = 0.0f;
		}
	}

	// The group's positions asked every 30 s.
	groupRequestTime += static_cast<float>(Timing_GetDelta());
	if (groupRequestTime > 30.0f)
	{
		groupRequestTime -= 30.0f;
		if (!SinglePlayer())
			RequestGroupPositions();
	}

	if (moved)
		place_objects();
}

// The texts of the views (the title, the houses' labels, the grid's labels)
// in a colour (used: else their own).
void NeuroNetNavMap::set_view_text_color(const RGBA& color, bool used)
{
	SetTextColor(systemTitle, color, used);
	for (WinControl* label : houseLabels)
		SetTextColor(label, color, used);
	for (WinControl* label : gridColumns)
		SetTextColor(label, color, used);
	for (WinControl* label : gridRows)
		SetTextColor(label, color, used);
}

int NeuroNetNavMap::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	WinControl* control = reinterpret_cast<WinControl*>(arg1);
	switch (message)
	{
	case SCROLL_CHANGED:
		if (control == rowScroll)
		{
			rowFirst = static_cast<int>(arg2);
			list_rows();
			return 1;
		}
		if (control == listScroll)
		{
			listFirst = static_cast<int>(arg2);
			list_entries();
			return 1;
		}
		// As shipped: another scroll bar's change is taken as its click.
		[[fallthrough]];
	case WIN_CLICKED:
		if (ButtonMover::IsActive())
			return 0;
		return handle_click(control);
	case WIN_MOUSE_ENTER:
	case WIN_MOUSE_LEAVE:
		for (int i = 0; i < 3; i++)
		{
			if (control == rowFrames[i])
			{
				if (message == WIN_MOUSE_ENTER)
					rowOver = i;
				else if (rowOver == i)
					rowOver = -1;
				return 0;
			}
		}
		return 0;
	}
	return 0;
}

// A control of the map clicked.
int NeuroNetNavMap::handle_click(WinControl* control)
{
	if (control == universeButton)
	{
		if (moving)
			return 0;
		begin_fade(VIEW_UNIVERSE);
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
		return 0;
	}
	if (control == abortButton)
	{
		show_abort_question();
		return 0;
	}
	if (control == abortYesButton)
	{
		abort_mission();
		return 0;
	}
	if (control == abortNoButton)
	{
		SetHidden({ abortYesButton, abortYesText, abortNoButton, abortNoText }, true);
		show_mission();
		return 0;
	}
	if (control == closeInfocardButton)
	{
		set_mode(previousMode);
		return 0;
	}
	if (control == labelButton)
	{
		labelsShown = !labelsShown;
		labelButton->handle_message(WIN_SET_SELECTED, labelsShown, 0);
		return 0;
	}
	if (control == infoButton)
	{
		NavMapObject* object = find_object(popupPoint, true);
		if (object != nullptr)
			show_information(object);
		else
			show_zone_information(popupPoint);
		return 1;
	}
	if (control == setWaypointButton)
	{
		if (Player_HasMissionText())
			return 1;
		NavMapObject* object = find_object(popupPoint, false);
		if (object != nullptr && object->kind != NAVOBJ_WAYPOINT && object->kind != NAVOBJ_OBJECTIVE)
			popupPoint = object->position;
		Player_AddWaypoint(popupPoint / scale, shownSystem->get_id(), 0);
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
		close_popup();
		if (showObjectives)
		{
			showObjectives = false;
			rowFirst = 0;
		}
		update_route_buttons();
		list_rows();
		update_jumps();
		return 1;
	}
	if (control == bestPathButton)
	{
		NavMapObject* object = find_object(popupPoint, false);
		unsigned int target = 0;
		if (object != nullptr && object->kind != NAVOBJ_WAYPOINT && object->kind != NAVOBJ_OBJECTIVE)
		{
			popupPoint = object->position;
			target = object->id;
		}
		// The player's place in the player's system's scale.
		float shownScale = scale;
		scale = 1.0f;
		const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
		if (system != nullptr)
			scale = system->get_nav_map_scale();
		float playerScale = scale;
		Vector position;
		float heading;
		get_player_place(position, heading);
		scale = shownScale;
		Player_ReqBestPath(position * (1.0f / playerScale), popupPoint / scale, target, shownSystem->get_id());
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
		close_popup();
		update_route_buttons();
		list_rows();
		update_jumps();
		return 1;
	}
	if (control == clearWaypointButton)
	{
		NavMapObject* object = find_object(popupPoint, false);
		if (object != nullptr && object->kind == NAVOBJ_WAYPOINT)
		{
			int count = Player_GetWaypointCount();
			for (int i = 0; i < count; i++)
			{
				if (waypointMarks[i] == object)
				{
					if (i <= rowFirst)
						rowFirst = 0;
					Player_RemoveWaypoint(i);
					InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WAYPOINT);
					break;
				}
			}
		}
		close_popup();
		if (Player_GetWaypointCount() == 0)
			showObjectives = true;
		update_route_buttons();
		list_rows();
		update_jumps();
		return 1;
	}
	if (control == clearWaypointsButton)
	{
		showObjectives = true;
		Player_ClearWaypoints();
		update_route_buttons();
		list_rows();
		update_jumps();
		return 0;
	}
	if (control == closeButton)
	{
		NeuroNet_CloseWindow();
		return 1;
	}
	if (control == continueButton)
	{
		MissionBriefing_SetDone();
		handle_command(WIN_COMMAND_HIDE, 0, 0);
		return 1;
	}
	if (control == shipButton)
	{
		requestedSystem = Universe::get_system(Player_GetSystem());
		return 0;
	}
	if (control == basesButton)
	{
		build_list();
		list_entries();
		set_mode(MODE_BASES);
		return 0;
	}

	const std::pair<WinControl*, int> modes[] =
	{
		{ legendButton, MODE_LEGEND }, { physicalButton, MODE_PHYSICAL }, { politicalButton, MODE_POLITICAL },
		{ patrolButton, MODE_PATROL }, { missionButton, MODE_MISSIONS }, { mineableButton, MODE_MINEABLE }
	};
	for (const std::pair<WinControl*, int>& mode : modes)
	{
		if (control == mode.first)
		{
			set_mode(mode.second);
			return 0;
		}
	}
	for (int i = 0; i < 3; i++)
	{
		if (control == reputationButtons[i])
		{
			select_reputation_view(i);
			return 0;
		}
	}

	if (control == selectObjectButton)
	{
		// The object targeted (a route mark: the first one chosen in the
		// contact list).
		close_popup();
		if (view != VIEW_SYSTEM && view != VIEW_ZOOMED)
			return 0;
		NavMapObject* object = find_object(popupPoint, false);
		if (object == nullptr)
			return 0;
		if (object->kind == NAVOBJ_WAYPOINT)
		{
			if (object->colorKind == 1)
				ContactList_ShowWaypoint(0);
			return 1;
		}
		if (object->kind == NAVOBJ_OBJECTIVE)
		{
			if (object->colorKind == 1)
				ContactList_ShowObjective(0);
			return 1;
		}
		ShipKeyCommand command;
		command.event = USER_SET_TARGET;
		command.subTarget = SUBOBJ_ID_NONE;
		command.target = object->id;
		Space_KeyCommand(&command);
		return 1;
	}
	if (control == jumpToSystemButton)
	{
		// The system the object leads to (a waypoint's: its object's).
		close_popup();
		if (view != VIEW_SYSTEM && view != VIEW_ZOOMED)
			return 0;
		NavMapObject* object = find_object(popupPoint, false);
		if (object == nullptr)
			return 0;
		if (object->kind == NAVOBJ_SOLAR && object->system != nullptr)
		{
			requestedSystem = object->system;
			return 1;
		}
		if (object->kind == NAVOBJ_WAYPOINT)
		{
			PlayerWaypoint* waypoint = Player_GetWaypoint(object->waypoint - 1);
			if (waypoint != nullptr && waypoint->object != 0)
			{
				for (NavMapObject* other : objects)
				{
					if (other->shown && other->id == waypoint->object)
					{
						if (other->system != nullptr)
							requestedSystem = other->system;
						return 1;
					}
				}
			}
		}
		if (object->kind != NAVOBJ_OBJECTIVE)
			return 0;
		NavMapObject* other = find_object(popupPoint, true);
		if (other == nullptr || other->kind != NAVOBJ_SOLAR || other->system == nullptr)
			return 0;
		requestedSystem = other->system;
		return 1;
	}
	if (control == zoomInButton || control == zoomOutButton)
	{
		close_popup();
		switch (view)
		{
		case VIEW_UNIVERSE:
		{
			// Into the system under the point.
			NavMapObject* object = find_object(popupPoint, false);
			if (object == nullptr)
				return 1;
			if (object->kind == NAVOBJ_SOLAR || object->kind == NAVOBJ_OTHER)
			{
				shownSystem = object->system;
				begin_fade(VIEW_SYSTEM);
				InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_FADE);
			}
			break;
		}
		case VIEW_SYSTEM:
			begin_pan();
			break;
		case VIEW_ZOOMED:
		{
			// Back out to the whole system.
			if (dragged)
				return 1;
			close_popup();
			float reach = reachX / zoom;
			moveFrom = pan;
			moveReach = reach;
			moveDelta = -pan;
			moveDelta.z = reachX - reach;
			moving = true;
			nextView = VIEW_SYSTEM;
			moveTime = 0.0f;
			moveDuration = PAN_TIME;
			ToolTip_Hide();
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_ZOOM_OUT);
			break;
		}
		}
		return 1;
	}
	if (control == listHeaders[0] || control == listHeaders[1])
	{
		sort_list(control == listHeaders[0]);
		list_entries();
		return 1;
	}
	for (int i = 0; i < 3; i++)
	{
		if (control != rowFrames[i])
			continue;
		// A row's system: the objective's, the waypoint's.
		if (showObjectives)
		{
			requestedSystem = get_objective_system(rowFirst + i);
			return 1;
		}
		int index = rowFirst + i;
		if (index >= 0 && index < Player_GetWaypointCount())
			requestedSystem = Universe::get_system(Player_GetWaypoint(index)->system);
		return 1;
	}
	for (int i = 0; i < 15; i++)
	{
		if (control != listNames[i] && control != listSystems[i])
			continue;
		// A base of the list: its system's map, centred on the base.
		const NavMapEntry& entry = entries[listFirst + i];
		set_mode(MODE_PHYSICAL);
		shownSystem = Universe::get_system(entry.systemID);
		show_system_title();
		zoom = 1.0f;
		fading = false;
		moving = false;
		to_system_view();
		Vector position = entry.position * scale;
		targetU = (position.x + reachX) / (reachX + reachX);
		targetV = (position.z + reachZ) / (reachZ + reachZ);
		begin_pan();
		return 1;
	}
	return 0;
}

bool NeuroNetNavMap::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_SHOW)
	{
		// Opened: placed at the parent, set up the first time, shown with
		// the buttons of the view.
		if (parent != nullptr)
			move_to(parent->transform.translation);
		open();
		moveTime = moveDuration;
		show();
		beamMode = false;
		if (view != VIEW_UNIVERSE)
		{
			universeButton->handle_message(WIN_HIDE, 0, 0);
			update_mode_buttons(false);
			if (objectiveZones.empty() && mapMode == MODE_MISSIONS)
				set_mode(MODE_PHYSICAL);
			SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, true);
		}
		debugText->handle_message(WIN_HIDE, !beamMode, 0);
		noBestPathText->handle_message(WIN_HIDE, 1, 0);
		return false;
	}
	if (command == WIN_COMMAND_HIDE)
	{
		hide();
		Win3D_SetParent(this, nullptr);
		Win3D_Destroy(this);
		return true;
	}
	return false;
}

// The mission briefing's map closed with the cancel key.
bool NeuroNetNavMap::handle(int event)
{
	if (event == USER_CANCEL && briefing)
	{
		MissionBriefing_SetDone();
		handle_command(WIN_COMMAND_HIDE, 0, 0);
		return true;
	}
	return false;
}

bool NeuroNetNavMap::on_mouse_button(const WinEvent* event)
{
	if (event->key != KEY_BUTTON0 && event->key != KEY_BUTTON1)
		return false;
	ToolTip_Hide();
	if (mapMode == MODE_LEGEND || mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
		return true;
	float x = MousePosition.x - rectCorner.x;
	float y = MousePosition.y - rectCorner.y;
	if (!(x >= 0.0f && y >= 0.0f && x < rectSize.x && y < rectSize.y))
		return true;

	// A press on the zoomed view begins a drag.
	if (event->type == WINEVENT_PRESSED && view == VIEW_ZOOMED)
	{
		dragging = true;
		dragged = false;
		dragX = MousePosition.x;
		dragY = MousePosition.y;
	}

	// A double click: the information of the solar under the mouse, else of
	// the zone.
	if (event->type == WINEVENT_DOUBLE_CLICKED)
	{
		Vector point;
		if (!get_mouse_point(point))
			return true;
		NavMapObject* object = find_object(point, false);
		if (object != nullptr)
		{
			if (object->kind == NAVOBJ_SOLAR)
				show_information(object);
			return true;
		}
		show_zone_information(point);
		return true;
	}

	// A release that did not drag: the pop-up (in the beam mode the
	// player's ship beamed to the point instead).
	if (event->type == WINEVENT_RELEASED && !dragged)
	{
		if (beamMode && (view == VIEW_SYSTEM || view == VIEW_ZOOMED))
		{
			if (Player_InBase())
				return true;
			Vector point;
			if (!get_mouse_point(point))
				return true;
			GameObject* player = Space_GetPlayer();
			if (player == nullptr)
				return true;
			CObject::cast(player)->beam_object(point / scale, player->get_orientation(), false);
			beamMode = false;
			debugText->handle_message(WIN_HIDE, 1, 0);
			return true;
		}
		click();
	}
	return true;
}

// ---- Views and modes ------------------------------------------------------------

// The views fade into the next one.
void NeuroNetNavMap::begin_fade(int next)
{
	fading = true;
	moving = true;
	nextView = next;
	moveTime = 0.0f;
	moveDuration = FADE_TIME;
}

// The pan and zoom into the zoomed view, centred on the target point.
void NeuroNetNavMap::begin_pan()
{
	close_popup();
	Vector half = mapSize * 0.5f;
	moveDelta.x = half.x - targetU * mapSize.x;
	moveDelta.y = half.y - (1.0f - targetV) * mapSize.y;
	moveDelta.z = 0.0f;
	moveDelta -= pan;
	moveTime = 0.0f;
	moving = true;
	nextView = VIEW_ZOOMED;
	moveDuration = PAN_TIME;
	moveFrom = pan;
	float reach = reachX / zoom;
	moveDelta.z = reachX / ZOOMED_SCALE - reach;
	moveReach = reach;
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_ZOOM_IN);
}

// The mode buttons of a system's view shown or hidden (the mission
// button only while an objective names a zone, the reputation filter in the
// political and patrol modes).
void NeuroNetNavMap::update_mode_buttons(bool hidden)
{
	SetHidden({ labelButton, physicalButton, politicalButton, patrolButton, mineableButton, modeTitle, legendButton,
		basesButton }, hidden);
	missionButton->handle_message(WIN_HIDE, objectiveZones.empty() || hidden, 0);
	bool filter = mapMode == MODE_POLITICAL || mapMode == MODE_PATROL;
	SetHidden({ reputationButtons[0], reputationButtons[1], reputationButtons[2] }, !filter || hidden);
}

// The shown system's map: its objects and the player's marker, the buttons
// of the view (none for a hidden system), the view centred.
void NeuroNetNavMap::to_system_view()
{
	if (mapMode == MODE_INFOCARD)
		set_mode(previousMode);
	view = VIEW_SYSTEM;
	positionBase = static_cast<unsigned int>(-1);
	delete_objects();
	add_system_objects();
	add_player_marker();
	universeButton->handle_message(WIN_HIDE, 0, 0);
	update_mode_buttons(is_hidden(shownSystem));
	SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, true);
	pan = Vector(0.0f, 0.0f, 0.0f);
	place_zoomed_map(view, 1.0f);
	place_objects();
	place_grid_labels();
	for (WinControl* label : gridColumns)
		label->handle_message(WIN_HIDE, 0, 0);
	for (WinControl* label : gridRows)
		label->handle_message(WIN_HIDE, 0, 0);
}

// The universe map: the systems and the player's marker (at the player's
// system's star), the system views' buttons hidden, the houses' labels
// shown, the grid's labels hidden.
void NeuroNetNavMap::to_universe_view()
{
	view = VIEW_UNIVERSE;
	if (mapMode == MODE_LEGEND || mapMode == MODE_BASES)
		set_mode(MODE_PHYSICAL);
	else if (mapMode == MODE_INFOCARD)
		set_mode(previousMode);
	delete_objects();
	add_systems();
	add_player_marker();
	for (NavMapObject* object : objects)
	{
		if (playerMarker != nullptr && object->kind == NAVOBJ_SOLAR && object->system->get_id() == Player_GetSystem())
		{
			playerMarker->position = object->position;
			break;
		}
	}
	SetHidden({ labelButton, universeButton, physicalButton, politicalButton, patrolButton, missionButton,
		mineableButton, legendButton, basesButton, reputationButtons[0], reputationButtons[1], reputationButtons[2],
		modeTitle }, true);
	SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, false);
	pan = Vector(0.0f, 0.0f, 0.0f);
	place_objects();
	for (WinControl* label : gridColumns)
		label->handle_message(WIN_HIDE, 1, 0);
	for (WinControl* label : gridRows)
		label->handle_message(WIN_HIDE, 1, 0);
	systemTitle->handle_message(TEXT_SET_IDS, IDS_UNIVERSE, 0);
}

// The map's mode: the list's rows clickable in the list mode; leaving the
// information or the list the panels hidden and the mode buttons (on a
// system's view) or the houses' labels shown again; the mode's button
// selected, the reputation filter in the political and patrol modes, every
// mode button hidden in the information mode; the mode's title.
void NeuroNetNavMap::set_mode(int mode)
{
	int list = mode == MODE_BASES;
	for (int i = 0; i < 15; i++)
	{
		listNames[i]->handle_message(TEXT_SET_CLICKABLE, list, 0);
		listSystems[i]->handle_message(TEXT_SET_CLICKABLE, list, 0);
	}
	listHeaders[0]->handle_message(TEXT_SET_CLICKABLE, list, 0);
	listHeaders[1]->handle_message(TEXT_SET_CLICKABLE, list, 0);

	WinControl* const modeButtons[] =
	{
		physicalButton, politicalButton, patrolButton, legendButton, basesButton, mineableButton, labelButton
	};
	if (mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
	{
		infocard->hide();
		closeInfocardButton->hide();
		closeInfocardText->hide();
		if (view == VIEW_UNIVERSE)
			SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, false);
		else
		{
			for (WinControl* button : modeButtons)
				button->show();
			if (!objectiveZones.empty())
				missionButton->show();
		}
	}

	mapMode = mode;
	physicalButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_PHYSICAL, 0);
	politicalButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_POLITICAL, 0);
	patrolButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_PATROL, 0);
	missionButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_MISSIONS, 0);
	legendButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_LEGEND, 0);
	basesButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_BASES, 0);
	mineableButton->handle_message(WIN_SET_SELECTED, mapMode == MODE_MINEABLE, 0);
	bool filter = mapMode == MODE_POLITICAL || mapMode == MODE_PATROL;
	SetHidden({ reputationButtons[0], reputationButtons[1], reputationButtons[2] }, !filter);
	if (mapMode == MODE_INFOCARD)
	{
		for (WinControl* button : modeButtons)
			button->hide();
		missionButton->hide();
	}
	modeTitle->handle_message(TEXT_SET_IDS, modeTitles[mapMode], 0);
}

// The reputation filter chosen; its button selected.
void NeuroNetNavMap::select_reputation_view(int filter)
{
	reputationView = filter;
	for (int i = 0; i < 3; i++)
		reputationButtons[i]->handle_message(WIN_SET_SELECTED, reputationView == i, 0);
}

// The buttons that clear the waypoints shown while there are waypoints and
// the rows list them.
void NeuroNetNavMap::update_route_buttons()
{
	bool hide = Player_GetWaypointCount() == 0 || showObjectives;
	SetHidden({ clearWaypointsButton, clearWaypointsText }, hide);
}

// ---- The pop-up and the information -----------------------------------------------

// The pop-up's buttons and bridge hidden.
void NeuroNetNavMap::close_popup()
{
	SetHidden({ zoomInButton, zoomOutButton, infoButton, setWaypointButton, bestPathButton, jumpToSystemButton,
		selectObjectButton, clearWaypointButton, popupBridge }, true);
	popupOpen = false;
}

// A click on the map (not while it moves, not on the legend of the
// political and patrol modes): the pop-up's buttons placed around the point
// (0.038 left, right, above and below) and its bridge at the point; what is
// under it decides which buttons show - a waypoint's mark (the first or
// the last can be removed), a solar or a zone with an infocard (its
// information), the system it leads to, the object to select (in the
// player's system, not docked, not a small one), a waypoint or the best path
// (fewer than 99 waypoints, no mission text).
void NeuroNetNavMap::click()
{
	if (moving)
		return;
	Vector point;
	if (!get_mouse_point(point))
		return;
	Vector place;
	if (!get_window_point(place))
		return;
	float u;
	float v;
	if (!get_mouse_fraction(u, v))
		return;
	if ((mapMode == MODE_POLITICAL || mapMode == MODE_PATROL) && u > 0.81f && v < -0.0133f)
		return;

	Vector at = place;
	at.x -= 0.038f;
	zoomInButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	zoomOutButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	jumpToSystemButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	at = place;
	at.x += 0.038f;
	setWaypointButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	selectObjectButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	at = place;
	at.y += 0.038f;
	infoButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	at = place;
	at.y -= 0.038f;
	clearWaypointButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);
	bestPathButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&at), 0);

	bool end = false;					// the first or the last waypoint's mark
	bool waypoint = false;
	bool information = false;
	bool jumpable = false;				// a system to go to (the jump button instead of the zoom)
	NavMapObject* object = find_object(point, false);
	if (object != nullptr)
	{
		if (object->kind == NAVOBJ_WAYPOINT)
		{
			waypoint = true;
			int count = Player_GetWaypointCount();
			int last = -1;
			int first = 0x7FFFFFFF;
			for (int i = 0; i < count; i++)
			{
				int number = Player_GetWaypoint(i)->number;
				if (number > last)
					last = number;
				if (number < first)
					first = number;
			}
			if (object->colorKind == last || object->colorKind == first)
				end = true;
			PlayerWaypoint* mark = Player_GetWaypoint(object->waypoint - 1);
			if (mark != nullptr && mark->object != 0)
			{
				for (NavMapObject* other : objects)
				{
					if (other->shown && other->id == mark->object)
					{
						if (other->system != nullptr)
							jumpable = true;
						break;
					}
				}
			}
		}
		else if (object->kind == NAVOBJ_OBJECTIVE)
		{
			NavMapObject* other = find_object(point, true);
			if (other != nullptr && view != VIEW_UNIVERSE && other->system != nullptr)
			{
				information = true;
				jumpable = true;
			}
		}
		else if (object->kind == NAVOBJ_SOLAR || object->kind == NAVOBJ_OTHER)
		{
			information = true;
			if (view != VIEW_UNIVERSE && object->system != nullptr)
				jumpable = true;
		}
		if (object->kind == NAVOBJ_WAYPOINT || object->kind == NAVOBJ_OBJECTIVE)
		{
			NavMapObject* other = find_object(point, true);
			if (other != nullptr && other->kind == NAVOBJ_SOLAR)
				information = true;
		}
	}
	if (view == VIEW_UNIVERSE && !information)
		return;
	bool zone = false;
	if (!information && NavMap_FindZone(shownSystem, point / scale, false, true, allVisited) != nullptr)
	{
		information = true;
		zone = true;
	}

	popupPoint = point;
	popupPlace = place;
	targetU = u;
	targetV = v;
	popupOpen = true;
	popupBridge->handle_message(WIN_HIDE, 0, 0);
	place += popupBridge->hardpointTransform.translation;
	popupBridge->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&place), 0);
	if (view == VIEW_ZOOMED)
		zoomOutButton->handle_message(WIN_HIDE, jumpable, 0);
	else
		zoomInButton->handle_message(WIN_HIDE, jumpable, 0);

	bool full = Player_GetLastWaypointNumber() >= PLAYER_MAX_WAYPOINTS;
	bool selectable = false;
	if (information || end)
	{
		selectable = true;
		if (view == VIEW_UNIVERSE || Player_InBase())
			selectable = false;
		if (shownSystem->get_id() != Player_GetSystem())
			selectable = false;
		if (view == VIEW_SYSTEM && !end && object != nullptr && scale * object->radius < 700.0f)
			selectable = false;
		if (end && object->colorKind != 1)
			selectable = false;
	}
	clearWaypointButton->handle_message(WIN_HIDE, !(end && view != VIEW_UNIVERSE), 0);
	infoButton->handle_message(WIN_HIDE, !information, 0);
	bool mission = Player_GetObjectiveCount() > 0 && Player_HasMissionText();
	if (zone)
	{
		selectable = false;
		information = false;
	}
	bool blocked = full || end || view == VIEW_UNIVERSE || waypoint || mission;
	setWaypointButton->handle_message(WIN_HIDE, blocked || information, 0);
	bestPathButton->handle_message(WIN_HIDE, blocked, 0);
	jumpToSystemButton->handle_message(WIN_HIDE, !jumpable, 0);
	selectObjectButton->handle_message(WIN_HIDE, !selectable, 0);
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_SUBMENU);
}

// A solar's information (its visit state brought up to date; a base's
// trade).
void NeuroNetNavMap::show_information(NavMapObject* object)
{
	refresh_visit(object);
	unsigned char visit = 0;
	Player_GetVisitedState(object->id, visit);
	visit |= object->visit;
	show_info(object->ids, object->infocard, visit, get_object_base(object->id));
}

// The information of the zone at a point of the shown system (one with an
// infocard).
void NeuroNetNavMap::show_zone_information(const Vector& point)
{
	const Universe::IZone* zone = NavMap_FindZone(shownSystem, point / scale, false, true, allVisited);
	if (zone != nullptr)
		show_info(zone->get_name(), zone->get_ids_info(), GetZoneVisit(zone), 0);
}

// The information panel (nothing without a title or an infocard): the
// title in capitals, then the infocard and - with its infocard map entry -
// the base's trade the player knows of (its commodities, equipment and
// ships as visited) and the mapped infocard after a paragraph (when the
// base's information is known); the information mode set, the houses'
// labels and the pop-up hidden.
void NeuroNetNavMap::show_info(unsigned int title, unsigned int infocardIds, unsigned char visit, unsigned int base)
{
	if (title == 0 && infocardIds == 0)
		return;

	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_HEADING_STYLE));
	wchar_t* text = NeuroNet_Text();
	if (title != 0)
	{
		LoadResourceString(resourceModule, title, text, neuroNetBufferSize);
		CharUpperW(text);
		wcscat(text, L"\n\n");
		RichText_Read(text, static_cast<unsigned int>(wcslen(text)), list, false);
	}
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	text[0] = 0;
	if (infocardIds != 0)
	{
		RichText_ReadInfocard(infocardIds, list);
		const InfocardMapEntry* entry;
		if (InfocardMap_Find(infocardIds, entry))
		{
			if (base != 0)
			{
				bool goods = (visit & VISITED_COMMODITIES) && entry->flag2;
				bool equipment = (visit & VISITED_EQUIPMENT) && entry->flag1;
				bool ships = (visit & VISITED_SHIPS) && entry->flag3;
				NN_Help_AppendBaseTrade(list, base, goods, equipment, ships);
			}
			if ((visit & VISITED_INFO) && entry->infocard != 0)
			{
				RichText_Read(RICHTEXT_PARAGRAPH, static_cast<unsigned int>(wcslen(RICHTEXT_PARAGRAPH)), list, false);
				RichText_ReadInfocard(entry->infocard, list);
			}
		}
	}
	infocard->show();
	closeInfocardButton->show();
	closeInfocardText->show();
	SetRichText(infocard, list);
	previousMode = mapMode;
	set_mode(MODE_INFOCARD);
	SetHidden({ houseLabels[0], houseLabels[1], houseLabels[2], houseLabels[3] }, true);
	close_popup();
}

// The base of the shown system's object of the nickname id (0: none).
unsigned int NeuroNetNavMap::get_object_base(unsigned int id)
{
	Universe::ISystem::Object object;
	unsigned int count = shownSystem->get_object_count();
	for (unsigned int i = 0; i < count; i++)
	{
		if (shownSystem->get_object(i, object) && CreateID(object.nickname) == id)
			return object.baseID;
	}
	return 0;
}

// The first object shown within reach of the point (x, z): its radius (1.5
// times for a sun or a system of the universe map) times the map's scale for a
// solar, else by the zoom; times 1.05. solarsOnly: no route marks.
NavMapObject* NeuroNetNavMap::find_object(const Vector& point, bool solarsOnly)
{
	for (NavMapObject* object : objects)
	{
		if (solarsOnly && (object->kind == NAVOBJ_WAYPOINT || object->kind == NAVOBJ_OBJECTIVE))
			continue;
		if (!object->shown)
			continue;
		float dx = point.x - object->position.x;
		float dz = point.z - object->position.z;
		float distance = dx * dx + dz * dz;
		float reach = object->radius;
		if (object->type & OBJ_SUN)
			reach *= 1.5f;
		if (object->kind != NAVOBJ_PLAYER && object->kind != NAVOBJ_WAYPOINT && object->kind != NAVOBJ_OBJECTIVE)
			reach *= scale;
		else
			reach = ZoomedReach(reach, zoom);
		reach *= 1.05f;
		if (distance <= reach * reach)
			return object;
	}
	return nullptr;
}

// The reputation of the group member near the point in the shown system
// (multiplayer; -1: none).
int NeuroNetNavMap::find_group_member(const Vector& point)
{
	if (SinglePlayer())
		return -1;
	float reach = ZoomedReach(markerRadius, zoom) * 1.05f;
	float reachSquared = reach * reach;
	for (const GroupPosition& member : groupPositions)
	{
		if (member.system == shownSystem->get_id() &&
			(point - member.position * scale).magnitude_squared() <= reachSquared)
			return member.reputation;
	}
	return -1;
}

// ---- Placing the objects ---------------------------------------------------------------

namespace
{
	// The marker size of a reach on the map: by the zoom, or while the pan and
	// zoom moves between its two zooms.
	float MarkerReach(float reach, bool panning, float zoom, float reachX, float moveReach, float moveDelta,
		float moveFade)
	{
		if (!panning)
			return ZoomedReach(reach, zoom);
		float from = ZoomedReach(reach, reachX / moveReach);
		float to = ZoomedReach(reach, reachX / (moveDelta + moveReach));
		return (to - from) * moveFade + from;
	}
}

// The objects placed on the map: the solars only of the types shown; the
// player's marker held at the system's edge (pointing out, its model the
// off-screen arrow while it is held there), the others at the system's
// edges; each at its map point just above the map, turned by its angle and
// sized from its radius - a solar by the map's scale, the markers by the
// zoom - over the map (1.2 times for a sun or a system of the universe map);
// then
// its visit state brought up to date.
void NeuroNetNavMap::place_objects()
{
	MapFrame frame = get_frame();
	for (NavMapObject* object : objects)
	{
		if ((object->kind == NAVOBJ_SOLAR || object->kind == NAVOBJ_OTHER) && !(shownTypes & object->type))
			continue;

		if (object->kind == NAVOBJ_PLAYER)
		{
			bool held = markerHeld;
			markerHeld = false;
			if (object->position.x > MAP_REACH)
			{
				object->position.x = MAP_REACH;
				markerHeld = true;
				object->angle = 0.0f;
			}
			if (object->position.x < -MAP_REACH)
			{
				object->position.x = -MAP_REACH;
				markerHeld = true;
				object->angle = 180.0f;
			}
			if (object->position.z > MAP_REACH)
			{
				object->position.z = MAP_REACH;
				markerHeld = true;
				object->angle = 270.0f;
			}
			if (object->position.z < -MAP_REACH)
			{
				object->position.z = -MAP_REACH;
				markerHeld = true;
				object->angle = 90.0f;
			}
			if (held != markerHeld)
			{
				object->model.release();
				LoadSpaceObject(object, markerHeld ? "NAV_offscreenarrow" : "NNM_SM_INFO_POSITION");
			}
		}
		else
		{
			if (object->position.x > reachX)
				object->position.x = reachX;
			if (object->position.x < -reachX)
				object->position.x = -reachX;
			if (object->position.z > reachZ)
				object->position.z = reachZ;
			if (object->position.z < -reachZ)
				object->position.z = -reachZ;
		}

		Vector place = to_map(frame, object->position);
		place.z = OVERLAY_DEPTH;
		float size = object->radius;
		if (object->kind != NAVOBJ_PLAYER && object->kind != NAVOBJ_WAYPOINT && object->kind != NAVOBJ_OBJECTIVE)
			size *= scale;
		else
			size = MarkerReach(size, moving && !fading, zoom, reachX, moveReach, moveDelta.z, moveFade);
		size = size / (reachZ + reachZ) * frame.size.x;
		if (object->type & OBJ_SUN)
			size *= 1.2f;
		size *= 60.0f;
		Transform transform = DALib::Engine->get_transform(object->model.instance);
		transform.set_z_rotation(object->angle * (PI / 180.0f));
		transform.Matrix::scale(size);
		DALib::Engine->set_transform(object->model.instance, transform);
		DALib::Engine->set_position(object->model.instance, place);
		DALib::Engine->update_instance(object->model.instance, 0, 0.0f);

		refresh_visit(object);
	}
}

// A zoomed map's model placed by the pan and the zoom and faded to the alpha
// (0 - 1): the zoomed view's (1 / 8.6 of the zoom), else the system view's
// (1.5 times it).
void NeuroNetNavMap::place_zoomed_map(int which, float alpha)
{
	Object3D& map = which == VIEW_ZOOMED ? zoomedMap2 : zoomedMap;
	Vector position = which == VIEW_ZOOMED ? zoomedMap2Position : zoomedMapPosition;
	float size = which == VIEW_ZOOMED ? zoom * (1.0f / ZOOMED_SCALE) : zoom * 1.5f;
	Transform transform = DALib::Engine->get_transform(map.instance);
	transform.d[0][0] = size;
	transform.d[1][1] = size;
	position += Vector(pan.x * zoom, pan.y * zoom, 0.0f);
	transform.translation = position;
	DALib::Engine->set_transform(map.instance, transform);
	map.set_color(RGBA(0xFF, 0xFF, 0xFF, static_cast<BYTE>(alpha * 255.0f)));
}

// The route's marks each frame - true when one moved: each waypoint's mark
// (made when missing) shown in the shown system at its place with its number
// (none for the middle ones); each objective's mark numbered for a step,
// none for a hidden one, at the place its text names in the shown system -
// the objectives' zones gathered again when one was made or moved. The rows
// switched to the waypoints or the objectives as they come and go, listed
// again when the objectives changed, the route buttons when the waypoints'
// count changed.
bool NeuroNetNavMap::update_route_marks()
{
	bool changed = false;
	int count = Player_GetWaypointCount();
	for (int i = 0; i < count; i++)
	{
		if (waypointMarks[i] == nullptr)
		{
			NavMapObject* mark = add_object(NAVOBJ_WAYPOINT, 0, Vector(0.0f, 0.0f, 0.0f), markRadius + markRadius,
				"NAV_waypointdiamond", IDS_WAYPOINT_MARK, 0, 0.0f, 0, 0);
			if (mark == nullptr)
				continue;
			mark->colorKind = i + 1;
			mark->waypoint = i + 1;
			mark->shown = true;
			mark->model.set_color(waypointColor);
			waypointMarks[i] = mark;
		}
		NavMapObject* mark = waypointMarks[i];
		PlayerWaypoint* waypoint = Player_GetWaypoint(i);
		if (waypoint == nullptr || waypoint->system != shownSystem->get_id())
		{
			mark->shown = false;
			continue;
		}
		int number = waypoint->number;
		if (i > 0 && i < count - 1)
			number = 0;
		mark->shown = true;
		mark->waypoint = waypoint->number;
		Vector position = waypoint->pos * scale;
		if (mark->position.x != position.x || mark->position.y != position.y || mark->position.z != position.z ||
			mark->colorKind != number)
		{
			mark->position = position;
			mark->colorKind = number;
			changed = true;
		}
	}
	for (int i = count; i < PLAYER_MAX_WAYPOINTS; i++)
	{
		if (waypointMarks[i] != nullptr)
			waypointMarks[i]->shown = false;
	}

	bool zonesChanged = false;
	count = (std::min)(Player_GetObjectiveCount(), PLAYER_MAX_WAYPOINTS);
	int number = 1;
	for (int i = 0; i < count; i++)
	{
		if (objectiveMarks[i] == nullptr)
		{
			NavMapObject* mark = add_object(NAVOBJ_OBJECTIVE, 0, Vector(0.0f, 0.0f, 0.0f), markRadius + markRadius,
				"NAV_waypointdiamond", IDS_WAYPOINT_MARK, 0, 0.0f, 0, 0);
			if (mark == nullptr)
				continue;
			mark->shown = false;
			mark->model.set_color(waypointColor);
			objectiveMarks[i] = mark;
			zonesChanged = true;
		}
		NavMapObject* mark = objectiveMarks[i];
		MissionObjective* objective = Player_GetObjective(i);
		unsigned int state = objective->state & OBJECTIVE_STATE;
		if (state == OBJECTIVE_STEP)
			mark->colorKind = number++;
		else if (state == OBJECTIVE_HIDDEN)
			mark->colorKind = 0;
		else
			mark->colorKind = -1;

		Vector position;
		unsigned int system;
		bool found = objective->get_location(position, system);
		if (!found)
			found = get_objective_location(i, position, system);
		if (!found || system != shownSystem->get_id())
		{
			mark->shown = false;
			continue;
		}
		mark->shown = true;
		Vector place = position * scale;
		if (mark->position.x != place.x || mark->position.y != place.y || mark->position.z != place.z)
		{
			mark->position = place;
			changed = true;
			zonesChanged = true;
		}
	}
	for (int i = count; i < PLAYER_MAX_WAYPOINTS; i++)
	{
		if (objectiveMarks[i] != nullptr)
			objectiveMarks[i]->shown = false;
	}
	if (zonesChanged)
		collect_objective_zones();

	if (Player_GetWaypointCount() == 0 || !Player_HasMissionText())
	{
		if (Player_GetWaypointCount() != 0 && showObjectives)
		{
			showObjectives = false;
			list_rows();
		}
		else if (Player_HasMissionText() && !showObjectives)
		{
			showObjectives = true;
			list_rows();
		}
	}
	if (navMapObjectivesChanged)
	{
		list_rows();
		show_mission();
	}
	if (waypointsListed != Player_GetWaypointCount())
	{
		waypointsListed = Player_GetWaypointCount();
		update_route_buttons();
		list_rows();
		update_jumps();
	}
	return changed;
}

// The universe map's systems pulse: every 0.1 - 2.1 s another one is picked
// to stay unlit; each one shown cycles its pulse (a triangle wave) - its
// radius up to 1000 above its base, its colour from 191 to 255 with an
// alpha of up to 255 (the unlit one's alpha 255 throughout).
void NeuroNetNavMap::update_pulse()
{
	float dt = static_cast<float>(Timing_GetDelta());
	pulseTime -= dt;
	if (pulseTime <= 0.0f)
	{
		pulseTime += static_cast<unsigned int>(rand() * 2000 / 0x8000 + 100) * 0.001f;
		unlit = rand() * static_cast<int>(objects.size()) * 3 / 0x8000;
	}
	int i = 0;
	for (NavMapObject* object : objects)
	{
		if (object->shown && object->kind == NAVOBJ_SOLAR)
		{
			object->pulse += dt * object->pulseSpeed;
			while (object->pulse > 1.0f)
				object->pulse -= 1.0f;
			float t = object->pulse < 0.5f ? object->pulse : 1.0f - object->pulse;
			t += t;
			object->radius = 1000.0f * t + object->baseRadius;
			int level = static_cast<int>(t * 64.0f);
			int alpha = level * 4;
			if (alpha > 255)
				alpha = 255;
			int value = static_cast<int>(level + 191.0f);
			// As shipped: every system but the picked one keeps the full
			// alpha (the pulse's alpha is the unlit one's).
			if (unlit != i)
				alpha = 255;
			object->set_pulse_color(value, alpha);
		}
		i++;
	}
}

// ---- The universe map's jump connections ------------------------------------------------

// The jump connections made again (only on the universe map): each known
// connection (its gate visited, or visited by its own visit value) of each
// system shown, to each system shown it leads to.
void NeuroNetNavMap::update_jumps()
{
	if (view != VIEW_UNIVERSE)
		return;
	for (NavMapJump* jump : jumps)
		delete jump;
	jumps.clear();
	for (NavMapObject* object : objects)
	{
		if (!object->shown || !(object->type & OBJ_SUN))
			continue;
		const Universe::ISystem* system = object->system;
		int count = system->get_connection_count();
		for (int i = 0; i < count; i++)
		{
			Universe::ISystem::Connection connection;
			system->get_connection(i, connection);
			unsigned char state = 0;
			Player_GetVisitedState(connection.gate, state);
			state |= connection.visit;
			if (!(state & VISITED_SEEN))
				continue;
			for (NavMapObject* to : objects)
			{
				if (to->shown && (to->type & OBJ_SUN) && to->system->get_id() == connection.object)
					add_jump(object, to);
			}
		}
	}
}

// The object's system is the player's, or one of the systems the list
// names (the waypoints' or the objectives').
static bool IsPlayerSystem(const NavMapObject* object)
{
	return Player_GetSystem() == object->system->get_id();
}

bool NeuroNetNavMap::on_objective_route(NavMapObject* object)
{
	if (IsPlayerSystem(object))
		return true;
	int count = Player_GetObjectiveCount();
	for (int i = 0; i < count; i++)
	{
		if (get_objective_system(i) == object->system)
			return true;
	}
	return false;
}

static bool OnWaypointRoute(const NavMapObject* object)
{
	if (IsPlayerSystem(object))
		return true;
	int count = Player_GetWaypointCount();
	for (int i = 0; i < count; i++)
	{
		if (Player_GetWaypoint(i)->system == object->system->get_id())
			return true;
	}
	return false;
}

// A jump connection between two systems: none if it is there already (the
// one back marked as both ways), else a new one - on the objectives' route
// when both systems are the player's or an objective's, else on the
// waypoints' when both are the player's or a waypoint's.
void NeuroNetNavMap::add_jump(NavMapObject* from, NavMapObject* to)
{
	for (NavMapJump* jump : jumps)
	{
		if (jump->from == from && jump->to == to)
			return;
		if (jump->from == to && jump->to == from)
		{
			jump->both = true;
			return;
		}
	}
	NavMapJump* jump = new NavMapJump;
	jump->from = from;
	jump->to = to;
	jump->both = false;
	jump->route = 0;
	if (on_objective_route(from) && on_objective_route(to))
		jump->route = 2;
	else if (OnWaypointRoute(from) && OnWaypointRoute(to))
		jump->route = 1;
	jumps.push_back(jump);
}

// ---- The objectives -------------------------------------------------------------------

// The system an objective's text names - by its first value that names
// one: a base (the system with an object docking with it), a nav marker, a
// system (nullptr: none).
const Universe::ISystem* NeuroNetNavMap::get_objective_system(int objective)
{
	for (const FmtStr::Val* val = Player_GetObjective(objective)->text.vals; val != nullptr; val = val->next)
	{
		switch (val->type)
		{
		case 'B':
		{
			unsigned int base = ValueID(val);
			for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr;
				system = Universe::GetNextSystem())
			{
				Vector position;
				if (FindDockingObject(system, base, position))
					return system;
			}
			break;
		}
		case 'N':
			return Universe::get_system(static_cast<const FmtStr::NavMarker*>(val->value)->system);
		case 'S':
			return Universe::get_system(ValueID(val));
		}
	}
	return nullptr;
}

// Where an objective points - the first value of its text that gives a
// place: a base (the object docking with it - in the system a value named
// before, else searched from the first system) or a nav marker. False:
// none. The last answer is kept for the objective's hash.
bool NeuroNetNavMap::get_objective_location(int objective, Vector& position, unsigned int& system)
{
	int key = Player_GetObjectiveHash(objective);
	if (key == objectiveKey)
	{
		position = objectivePosition;
		system = objectiveSystem;
		return true;
	}

	bool named = false;
	for (const FmtStr::Val* val = Player_GetObjective(objective)->text.vals; val != nullptr; val = val->next)
	{
		switch (val->type)
		{
		case 'B':
		{
			// The named system first, then every system.
			unsigned int base = ValueID(val);
			const Universe::ISystem* candidate = named ? Universe::get_system(system) : nullptr;
			if (candidate == nullptr || !FindDockingObject(candidate, base, position))
			{
				for (candidate = Universe::GetFirstSystem(); candidate != nullptr; candidate = Universe::GetNextSystem())
				{
					if (FindDockingObject(candidate, base, position))
						break;
				}
			}
			if (candidate == nullptr)
				break;
			system = candidate->get_id();
			objectivePosition = position;
			objectiveSystem = system;
			objectiveKey = key;
			return true;
		}
		case 'N':
		{
			const FmtStr::NavMarker* marker = static_cast<const FmtStr::NavMarker*>(val->value);
			system = marker->system;
			position = marker->pos;
			objectivePosition = marker->pos;
			objectiveSystem = system;
			objectiveKey = key;
			return true;
		}
		case 'S':
			named = true;
			system = ValueID(val);
			break;
		}
	}
	return false;
}

// The zones the objectives' texts name gathered, the zone shapes' count
// restarted; on a system's view (not moving) the mission button hidden while
// there is none - in the missions mode then the physical one.
void NeuroNetNavMap::collect_objective_zones()
{
	plainTime = RECOUNT_TIME;
	objectiveZones.clear();
	int count = Player_GetObjectiveCount();
	for (int i = 0; i < count; i++)
	{
		for (const FmtStr::Val* val = Player_GetObjective(i)->text.vals; val != nullptr; val = val->next)
		{
			if (val->type == 'Z')
				objectiveZones.push_back(ValueID(val));
		}
	}
	if (view != VIEW_UNIVERSE && !moving)
	{
		bool none = objectiveZones.empty();
		missionButton->handle_message(WIN_HIDE, none, 0);
		if (none && mapMode == MODE_MISSIONS)
			set_mode(MODE_PHYSICAL);
	}
}

// ---- The shown system -------------------------------------------------------------------

// The shown system's fields in three groups: the nebulae (not plain), the
// textured fields sorted by their property, the plain ones.
void NeuroNetNavMap::collect_zones()
{
	batchShown = 0;
	batchTime = RECOUNT_TIME;
	zones.clear();
	size_t texturedStart = 0;
	size_t texturedEnd = 0;
	for (int pass = 0; pass < 3; pass++)
	{
		if (pass == 1)
			texturedStart = zones.size();
		if (pass == 2)
			texturedEnd = zones.size();
		for (const Universe::ISystem::Zone& entry : *shownSystem->get_zones())
		{
			const Universe::IZone* zone = entry.zone;
			unsigned long properties = zone->get_properties();
			if (pass == 0)
			{
				if ((properties & ZONE_NEBULA) && !(properties & ZONE_PLAIN))
					zones.push_back(zone);
			}
			else if (pass == 1)
			{
				if (!(properties & (ZONE_NEBULA | ZONE_PLAIN)) && (properties & ZONE_TEXTURED))
					zones.push_back(zone);
			}
			else if (properties & ZONE_PLAIN)
				zones.push_back(zone);
		}
	}
	std::stable_sort(zones.begin() + texturedStart, zones.begin() + texturedEnd,
		[](const Universe::IZone* a, const Universe::IZone* b)
		{
			return (a->get_properties() & ZONE_TEXTURED) < (b->get_properties() & ZONE_TEXTURED);
		});
}

// The player has been to the shown system: one of its objects (not the
// trade lane rings and suns) or of its fields visited.
bool NeuroNetNavMap::has_visited_system()
{
	Universe::ISystem::Object object;
	unsigned int count = shownSystem->get_object_count();
	for (unsigned int i = 0; i < count; i++)
	{
		if (!shownSystem->get_object(i, object))
			continue;
		const Archetype::Solar* solar = Archetype::GetSolar(object.archID);
		if (solar != nullptr && (solar->type & (OBJ_TRADELANE_RING | OBJ_SUN)))
			continue;
		unsigned char state = 0;
		Player_GetVisitedState(CreateID(object.nickname), state);
		state |= object.visit;
		if (state & VISITED_SEEN)
			return true;
	}
	for (const Universe::IZone* zone : zones)
	{
		if (GetZoneVisit(zone) & VISITED_SEEN)
			return true;
	}
	return false;
}

// ---- The panels ----------------------------------------------------------------------------

// The mission panel: the first mission's title and text, the abort button
// unless its state is 7 or 8; without a mission the title a space, the text
// emptied and hidden, the abort button hidden.
void NeuroNetNavMap::show_mission()
{
	wchar_t* text = NeuroNet_Text();
	auto it = missionObjectives.begin();
	if (it == missionObjectives.end())
	{
		SetHidden({ abortButton, abortText }, true);
		wcscpy(text, L" ");
		missionTitle->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		missionText->visible = false;
		SetRichText(missionText, text);
		return;
	}
	it->second.title.sprintf(neuroNetText, neuroNetBufferSize);
	missionTitle->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
	it->second.text.sprintf(neuroNetText, neuroNetBufferSize);
	missionText->visible = true;
	SetRichText(missionText, text);
	bool hide = true;
	MissionObjectives* mission = Player_GetObjectives();
	if (mission != nullptr && mission->unknown40 != 7 && mission->unknown40 != 8)
		hide = false;
	SetHidden({ abortButton, abortText }, hide);
}

// The abort question: the abort button hidden; with a mission its title and
// the question in the text, and the answers' buttons shown.
void NeuroNetNavMap::show_abort_question()
{
	SetHidden({ abortButton, abortText }, true);
	auto it = missionObjectives.begin();
	if (it == missionObjectives.end())
		return;
	wchar_t* text = NeuroNet_Text();
	it->second.title.sprintf(neuroNetText, neuroNetBufferSize);
	wcscat(text, L"\n\n");
	LoadResourceString(resourceModule, SinglePlayer() ? IDS_ABORT_SINGLE : IDS_ABORT_MULTI, NeuroNet_Buffer(),
		neuroNetBufferSize);
	wcscat(text, NeuroNet_Buffer());
	missionText->visible = true;
	SetRichText(missionText, text);
	SetHidden({ abortYesButton, abortYesText, abortNoButton, abortNoText }, false);
}

// The question answered: the answers hidden, the text and the rows emptied;
// the first mission (unless its state is 7 or 8) aborted at the server and
// the story star's objectives cleared, then the map closed.
void NeuroNetNavMap::abort_mission()
{
	SetHidden({ abortYesButton, abortYesText, abortNoButton, abortNoText }, true);
	wchar_t* text = NeuroNet_Text();
	text[0] = 0;
	SetRichText(missionText, text);
	missionText->visible = false;
	for (TextControl* row : rowTexts)
		row->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
	rowScroll->handle_message(WIN_DISABLE, 1, 0);

	MissionObjectives* mission = Player_GetObjectives();
	if (mission == nullptr || mission->unknown40 == 7 || mission->unknown40 == 8)
		return;
	g_pServer->AbortMission(clientID, mission->unknown40);
	StoryStar_ClearObjectives();
	if (briefing)
	{
		MissionBriefing_SetDone();
		handle_command(WIN_COMMAND_HIDE, 0, 0);
	}
	else
		NeuroNet_CloseWindow();
}

// The three rows from rowFirst: the waypoints (the number, the system's
// name, the grid square; light blue) or the objectives that are not hidden
// (a step numbered); the rows left over hidden; the scroll bar over the
// entries beyond three (rowFirst back to the first past the end).
void NeuroNetNavMap::list_rows()
{
	navMapObjectivesChanged = false;
	wchar_t* text = NeuroNet_Text();
	wchar_t* buffer = NeuroNet_Buffer();
	int row = 0;
	int listed = 0;
	if (!showObjectives)
	{
		listed = Player_GetWaypointCount();
		rowScroll->handle_message(SCROLL_SET_RANGE, 0, listed - 1);
		rowScroll->handle_message(WIN_DISABLE, listed <= 3, 0);
		if (rowFirst >= listed)
			rowFirst = 0;
		for (int i = rowFirst; i < listed && row < 3; i++)
		{
			text[0] = 0;
			PlayerWaypoint* waypoint = Player_GetWaypoint(i);
			if (waypoint != nullptr)
			{
				LoadResourceString(resourceModule, IDS_WAYPOINT_NUMBER, buffer, neuroNetBufferSize);
				swprintf(text, neuroNetBufferSize, buffer, waypoint->number);
				wchar_t square[256];
				NavMap_GetGridSquare(waypoint->pos, square, 256);
				const Universe::ISystem* system = Universe::get_system(waypoint->system);
				if (system != nullptr)
				{
					LoadResourceString(resourceModule, IDS_WAYPOINT_SYSTEM, buffer, neuroNetBufferSize);
					wcscat(text, L"\n");
					wchar_t name[256];
					LoadResourceString(resourceModule, system->get_name(), name, 256);
					size_t length = wcslen(text);
					swprintf(text + length, neuroNetBufferSize - length, buffer, name);
				}
				wcscat(text, L"\n");
				wcscat(text, square);
			}
			rowTexts[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
			SetTextColor(rowTexts[row], colorLightBlue, true);
			rowTexts[row]->handle_message(WIN_HIDE, 0, 0);
			rowFrames[row]->handle_message(WIN_HIDE, 0, 0);
			row++;
		}
		if (row >= 3)
			return;
	}
	else
	{
		// As shipped: the objectives are read up to five times their count
		// (Player_GetObjective answers nullptr past the end).
		int count = Player_GetObjectiveCount();
		int number = 1;
		for (int i = 0; i < count * 5; i++)
		{
			MissionObjective* objective = Player_GetObjective(i);
			if (objective == nullptr)
				continue;
			unsigned int state = objective->state & OBJECTIVE_STATE;
			if (state != OBJECTIVE_HIDDEN)
				listed++;
			if (i < rowFirst)
			{
				if (state == OBJECTIVE_STEP)
					number++;
				continue;
			}
			if (state == OBJECTIVE_HIDDEN || row >= 3)
				continue;
			if (state == OBJECTIVE_STEP)
			{
				LoadResourceString(resourceModule, IDS_OBJECTIVE_STEP, buffer, neuroNetBufferSize);
				swprintf(text, neuroNetBufferSize, buffer, number++);
			}
			else
				LoadResourceString(resourceModule, IDS_OBJECTIVE, text, neuroNetBufferSize);
			objective->text.sprintf(neuroNetBuffer, neuroNetBufferSize);
			wcscat(text, buffer);
			rowTexts[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
			rowTexts[row]->handle_message(WIN_HIDE, 0, 0);
			rowFrames[row]->handle_message(WIN_HIDE, 0, 0);
			row++;
		}
	}
	for (; row < 3; row++)
	{
		rowTexts[row]->handle_message(WIN_HIDE, 1, 0);
		rowFrames[row]->handle_message(WIN_HIDE, 1, 0);
	}
	if (showObjectives)
	{
		rowScroll->handle_message(SCROLL_SET_RANGE, 0, listed - 1);
		rowScroll->handle_message(WIN_DISABLE, listed <= 3, 0);
		if (rowFirst >= listed)
			rowFirst = 0;
	}
}

// The grid's labels placed: the columns along the top every 0.07, the rows
// down the left - 8.6 times as far apart and moved by the view on the
// zoomed view, and while the map pans between both by the move's progress;
// those off the map hidden.
void NeuroNetNavMap::place_grid_labels()
{
	float fromScale = 1.0f;
	float toScale = 1.0f;
	float t = 0.0f;
	float fromX = 0.0f;
	float toX = 0.0f;
	float fromY = 0.0f;
	float toY = 0.0f;
	if (moving)
	{
		t = moveFade;
		if (view == VIEW_ZOOMED)
		{
			fromX = 0.027f - moveDelta.x;
			fromY = -0.0115f - moveDelta.y;
			fromScale = ZOOMED_SCALE;
		}
		else
		{
			toX = moveDelta.x + 0.027f;
			toY = moveDelta.y - 0.0115f;
			fromX = 0.027f;
			fromY = -0.0115f;
			toScale = ZOOMED_SCALE;
		}
	}
	else if (view == VIEW_ZOOMED)
	{
		fromX = pan.x + 0.027f;
		fromY = pan.y - 0.0115f;
		fromScale = ZOOMED_SCALE;
		toScale = ZOOMED_SCALE;
	}

	for (int i = 0; i < 8; i++)
	{
		float step = i * 0.07f;
		float from = (fromX + step - 0.279f) * fromScale;
		float x = ((step + toX - 0.279f) * toScale - from) * t + from;
		if (x > 0.23f || x < -0.31f)
			gridColumns[i]->handle_message(WIN_HIDE, 1, 0);
		else
		{
			gridColumns[i]->handle_message(WIN_HIDE, 0, 0);
			Vector offset(x, -0.294f, 0.0f);
			gridColumns[i]->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		}
	}
	for (int i = 0; i < 8; i++)
	{
		float step = 0.252f - i * 0.07f;
		float from = (fromY + step) * fromScale;
		float y = ((step + toY) * toScale - from) * t + from;
		if (y > 0.274f || y < -0.257f)
			gridRows[i]->handle_message(WIN_HIDE, 1, 0);
		else
		{
			gridRows[i]->handle_message(WIN_HIDE, 0, 0);
			Vector offset(-0.309f, y, 0.0f);
			gridRows[i]->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		}
	}
}

// Unless a button moves: the panels slid in or out when whether one of them
// is shown changed (the route and abort buttons, the rows, the mission's
// text).
void NeuroNetNavMap::update_panels()
{
	if (ButtonMover::IsActive())
		return;
	bool shown = false;
	WinControl* const buttons[] =
	{
		clearWaypointsButton, clearWaypointsText, abortButton, abortText, abortYesButton, abortYesText, abortNoButton,
		abortNoText
	};
	for (WinControl* button : buttons)
	{
		if (button->visible)
		{
			shown = true;
			break;
		}
	}
	for (int i = 0; i < 3 && !shown; i++)
	{
		if ((rowFrames[i] != nullptr && rowFrames[i]->visible) || (rowTexts[i] != nullptr && rowTexts[i]->visible))
			shown = true;
	}
	if (!shown && missionText->visible)
		shown = true;
	if (shown != panelsShown)
		slide_panels(shown);
}

// The panels slid in (shown) or out over 0.4 s: the two side windows
// between fixed places, the others between the map's left or right edge and
// their places (0.033 in from the left, 0.03 from the right).
void NeuroNetNavMap::slide_panels(bool shown)
{
	if (shown == panelsShown)
		return;
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_EXPAND);
	Begin(0.4f);
	panelsShown = shown;

	struct Slide
	{
		WinControl* window;
		Vector out;
		Vector in;
	};
	const Slide slides[] =
	{
		{ leftWindow, Vector(1.045f, -0.23f, -0.22f), Vector(0.657f, -0.23f, -0.22f) },
		{ rightWindow, Vector(0.19f, -0.23f, -0.22f), Vector(0.585f, -0.23f, -0.22f) },
		{ clearWaypointsButton, Vector(PANEL_RIGHT - 0.516f, -0.237f, 0.0f), Vector(-0.516f, -0.237f, 0.0f) },
		{ clearWaypointsText, Vector(PANEL_RIGHT - 0.659f, -0.209f, 0.0f), Vector(-0.659f, -0.209f, 0.0f) },
		{ missionText, Vector(PANEL_LEFT + 0.93f, -0.06f, 0.0f), Vector(0.93f - 0.033f, -0.06f, 0.0f) },
		{ missionTitle, Vector(PANEL_LEFT + 0.36f, 0.256f, 0.0f), Vector(0.36f - 0.033f, 0.256f, 0.0f) },
		{ abortButton, Vector(PANEL_LEFT + 0.53f, -0.23f, 0.0f), Vector(0.53f - 0.033f, -0.23f, 0.0f) },
		{ abortText, Vector(PANEL_LEFT + 0.397f, -0.206f, 0.0f), Vector(0.397f - 0.033f, -0.206f, 0.0f) },
		{ abortYesButton, Vector(PANEL_LEFT + 0.447f, -0.23f, 0.0f), Vector(0.447f - 0.033f, -0.23f, 0.0f) },
		{ abortYesText, Vector(PANEL_LEFT + 0.381f, -0.206f, 0.0f), Vector(0.381f - 0.033f, -0.206f, 0.0f) },
		{ abortNoButton, Vector(PANEL_LEFT + 0.617f, -0.23f, 0.0f), Vector(0.617f - 0.033f, -0.23f, 0.0f) },
		{ abortNoText, Vector(PANEL_LEFT + 0.55f, -0.206f, 0.0f), Vector(0.55f - 0.033f, -0.206f, 0.0f) },
		{ rowFrames[0], Vector(PANEL_RIGHT - 0.547f, 0.181f, 0.0f), Vector(0.03f - 0.547f, 0.181f, 0.0f) },
		{ rowFrames[1], Vector(PANEL_RIGHT - 0.547f, 0.046f, 0.0f), Vector(0.03f - 0.547f, 0.046f, 0.0f) },
		{ rowFrames[2], Vector(PANEL_RIGHT - 0.547f, -0.089f, 0.0f), Vector(0.03f - 0.547f, -0.089f, 0.0f) },
		{ rowScroll, Vector(PANEL_RIGHT + 0.3261f, -0.058f, 0.0f), Vector(0.3261f, -0.058f, 0.0f) },
		{ rowTexts[0], Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[0], 0.0f), Vector(0.03f - 0.686f, ROW_TEXT_Y[0], 0.0f) },
		{ rowTexts[1], Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[1], 0.0f), Vector(0.03f - 0.686f, ROW_TEXT_Y[1], 0.0f) },
		{ rowTexts[2], Vector(PANEL_RIGHT - 0.686f, ROW_TEXT_Y[2], 0.0f), Vector(0.03f - 0.686f, ROW_TEXT_Y[2], 0.0f) }
	};
	for (const Slide& slide : slides)
	{
		if (shown)
			Add(slide.window, slide.out, slide.in);
		else
			Add(slide.window, slide.in, slide.out);
	}
}

// ---- The list of the known bases ----------------------------------------------------------

// The list built once: the systems the player has visited by name and in
// each the bases visited (objects that are a base, not one of the names
// left out) with their system, position and names; sorted by name.
void NeuroNetNavMap::build_list()
{
	if (listBuilt)
		return;
	listBuilt = true;
	entries.clear();
	names.clear();
	systems.clear();
	wchar_t* text = NeuroNet_Text();
	int index = 0;
	int systemIndex = -1;
	for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr; system = Universe::GetNextSystem())
	{
		unsigned char state = 0;
		Player_GetVisitedState(system->get_id(), state);
		state |= system->get_visit();
		if (!(state & VISITED_SEEN))
			continue;
		LoadResourceString(resourceModule, system->get_name(), text, neuroNetBufferSize);
		systems.push_back(WString(text));
		systemIndex++;

		Universe::ISystem::Object object;
		unsigned int count = system->get_object_count();
		for (unsigned int i = 0; i < count; i++)
		{
			if (!system->get_object(i, object) || object.baseID == 0)
				continue;
			unsigned char visit = 0;
			Player_GetVisitedState(CreateID(object.nickname), visit);
			visit |= object.visit;
			if (!(visit & VISITED_SEEN))
				continue;
			if (!NavMap_IsListedName(object.idsName))
				continue;
			entries.push_back({ system->get_id(), object.position, index++, systemIndex });
			LoadResourceString(resourceModule, object.idsName, text, neuroNetBufferSize);
			names.push_back(WString(text));
		}
	}
	sort_list(true);
}

// The list sorted by name, or by system and then by name (no case; equal
// entries keep their order).
void NeuroNetNavMap::sort_list(bool sortByName)
{
	byName = sortByName;
	std::stable_sort(entries.begin(), entries.end(),
		[this](const NavMapEntry& a, const NavMapEntry& b)
		{
			int order = 0;
			if (!byName)
				order = _wcsicmp(systems[a.system].str, systems[b.system].str);
			if (order == 0)
				order = _wcsicmp(names[a.name].str, names[b.name].str);
			return order < 0;
		});
}

// The list's 15 rows from listFirst: an entry's name and its system's, the
// rows past the last entry hidden; the scroll bar hidden without more than
// 15 entries.
void NeuroNetNavMap::list_entries()
{
	int count = static_cast<int>(entries.size());
	for (int i = 0; i < 15; i++)
	{
		int index = listFirst + i;
		if (index >= count)
		{
			listNames[i]->hide();
			listSystems[i]->hide();
			continue;
		}
		listNames[i]->show();
		listSystems[i]->show();
		const NavMapEntry& entry = entries[index];
		listNames[i]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(names[entry.name].str), 0);
		listSystems[i]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(systems[entry.system].str), 0);
	}
	int extra = count - 15;
	if (extra <= 0)
	{
		listScroll->handle_message(WIN_DISABLE, 1, 0);
		listScroll->visible = false;
	}
	else
	{
		listScroll->handle_message(WIN_DISABLE, 0, 0);
		listScroll->visible = true;
		listScroll->handle_message(SCROLL_SET_RANGE, 0, extra);
	}
}

// ---- Drawing --------------------------------------------------------------------------------

// The map's model as the pan and the zoom place it: its corner and its
// size.
MapFrame NeuroNetNavMap::get_frame() const
{
	MapFrame frame;
	Vector half = mapSize * 0.5f;
	frame.corner = -half - half * (zoom - 1.0f) + pan * zoom;
	frame.size = mapSize * zoom;
	return frame;
}

// A point of the shown system (x, z) on the map: across the map from its
// corner by its place between the system's edges.
Vector NeuroNetNavMap::to_map(const MapFrame& frame, const Vector& point) const
{
	float u = (point.x + reachX) / (reachX + reachX);
	float v = 1.0f - (point.z + reachZ) / (reachZ + reachZ);
	return frame.corner + Vector(frame.size.x * u, frame.size.y * v, frame.size.z);
}

namespace
{
	// The states of the map's overlays: unlit, untextured, blended.
	void SetOverlayStates()
	{
		glDisable(GL_LIGHTING);
		glDisable(GL_DEPTH_TEST);
		glDisable(GL_CULL_FACE);
		glDisable(GL_TEXTURE_2D);
		glEnable(GL_BLEND);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}

	// The world transform of the map's overlays: the map's orientation at
	// the depth.
	void SetOverlayTransform(const Matrix& orientation, float depth)
	{
		glWorldTransform(nullptr, Transform(orientation, Vector(0.0f, 0.0f, depth)));
	}

	// A zone's transform on the map's plane: its translation in the map's
	// scale, y 0.
	Transform GetZoneTransform(const Universe::IZone* zone, float scale)
	{
		Transform transform = zone->get_transform();
		transform.translation.x *= scale;
		transform.translation.z *= scale;
		transform.translation.y = 0.0f;
		return transform;
	}

	// A point of a circle round the transform's centre at an angle.
	Vector CirclePoint(const Transform& transform, float radius, float angle)
	{
		return transform * Vector(sinf(angle) * radius, 0.0f, cosf(angle) * radius);
	}

	// A point of an ellipsoid zone's edge at an angle (from its centre on the
	// map's plane).
	Vector EdgePoint(const Universe::IZone* zone, const Transform& transform, float scale, float angle)
	{
		Vector direction(sinf(angle), 0.0f, cosf(angle));
		direction *= zone->get_edge_distance(direction) * scale;
		return direction + transform.translation;
	}

	// A box zone's four corners at half its height (the size halved).
	void BoxCorners(const Transform& transform, Vector size, Vector* points)
	{
		size *= 0.5f;
		points[0] = transform * size;
		points[1] = transform * Vector(-size.x, size.y, size.z);
		points[2] = transform * Vector(-size.x, size.y, -size.z);
		points[3] = transform * Vector(size.x, size.y, -size.z);
	}

	// A cylinder zone's rectangle (its radius across, its half length along
	// it).
	void CylinderCorners(const Transform& transform, const Vector& size, Vector* points)
	{
		points[0] = transform * Vector(size.x, size.y, 0.0f);
		points[1] = transform * Vector(-size.x, size.y, 0.0f);
		points[2] = transform * Vector(-size.x, -size.y, 0.0f);
		points[3] = transform * Vector(size.x, -size.y, 0.0f);
	}

	// A point of a field's disc moved by the bits of its x - up to 4096
	// across x and y: the textures' scatter.
	void ScatterPoint(Vector& point)
	{
		int bits = static_cast<int>(point.x);
		point.x += static_cast<float>(((bits & 0xFF) - 0x80) * 32);
		point.y += static_cast<float>((((bits >> 8) & 0xFF) - 0x80) * 32);
	}
}

// The universe map's jump connections: a band from system to system - blue,
// a route's in the waypoint colour.
void NeuroNetNavMap::draw_jumps()
{
	SetOverlayTransform(mapOrientation, 0.0f);
	SetOverlayStates();
	glBegin(GL_TRIANGLES);
	RGBA edge = waypointColor;
	edge.a = 0;
	for (NavMapJump* jump : jumps)
	{
		const Vector& from = jump->from->model.get_position();
		const Vector& to = jump->to->model.get_position();
		if (jump->route == 0)
			DrawBand(from, to, RGBA(0x00, 0x40, 0x80, 0xFF), RGBA(0x00, 0x10, 0x20, 0x00), 0.005f, false);
		else
			DrawBand(from, to, waypointColor, edge, 0.005f, false);
	}
	glEnd();
}

// The routes on a system's map: textured bands from the player's marker
// (the waypoints' only in the player's system) through the shown marks of
// the waypoints and of the objectives, in the waypoint colour.
void NeuroNetNavMap::draw_routes()
{
	if (!drawn || view == VIEW_UNIVERSE)
		return;
	SetOverlayTransform(mapOrientation, 0.0f);
	SetOverlayStates();
	glBindTexture(waypathShape->get_rp_handle(0));
	glColor3ub(0xFF, 0xFF, 0xFF);
	glBegin(GL_TRIANGLES);
	RGBA edge = waypointColor;
	edge.a = 0;
	struct Route
	{
		NavMapObject* const* marks;
		int count;
		bool playerSystem;		// the first band only in the player's system
		float width;
	};
	const Route routes[2] =
	{
		{ waypointMarks, Player_GetWaypointCount(), true, 0.0035f },
		{ objectiveMarks, (std::min)(Player_GetObjectiveCount(), PLAYER_MAX_WAYPOINTS), false, 0.005f }
	};
	for (const Route& route : routes)
	{
		for (int i = -1; i < route.count - 1; i++)
		{
			Vector from;
			Vector to;
			if (i == -1)
			{
				// (The shipped code read the entry before the table when
				// there is no first mark; it always skipped the band then.)
				const NavMapObject* first = route.marks[0];
				if (first == nullptr || !first->shown || playerMarker == nullptr)
					continue;
				if (route.playerSystem && Player_GetSystem() != shownSystem->get_id())
					continue;
				from = playerMarker->model.get_position();
				to = first->model.get_position();
			}
			else
			{
				const NavMapObject* mark = route.marks[i];
				const NavMapObject* next = route.marks[i + 1];
				if (mark == nullptr || next == nullptr || !mark->shown || !next->shown)
					continue;
				from = mark->model.get_position();
				to = next->model.get_position();
			}
			DrawBand(from, to, waypointColor, edge, route.width, true);
		}
	}
	glEnd();
}

// The trade lanes: their texture animated (16 frames, 15 a second), the
// strips built again when the view changed, drawn vertex coloured through
// the pipeline's buffers.
void NeuroNetNavMap::draw_lanes()
{
	laneTime += static_cast<float>(Timing_GetDelta());
	if (laneTime > 1.0f / 15.0f)
	{
		laneTime -= 1.0f / 15.0f;
		if (++laneFrame >= 16)
			laneFrame = 0;
	}
	bool rebuilt = build_lanes_mesh();
	if (laneVertexCount == 0)
		return;

	SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
	SetOverlayStates();
	Shape* shape = laneShapes[laneFrame];
	DALib::Pipeline->set_texture_stage_texture(0, shape->get_rp_handle(0));
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
	set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
	set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
	set_render_states(DALib::Pipeline, vertex_color_states);
	ScopedRenderState lighting(DALib::Pipeline, D3DRS_LIGHTING, FALSE);
	U32 start;
	if (!SelectMesh(laneBuffer, laneVertexStart, rebuilt, laneVertices, laneVertexCount, laneIndices, laneIndexCount, true,
		start))
		return;
	rpDraw->draw_indexed_primitive(D3DPT_TRIANGLELIST, 0, laneVertexCount, start, laneIndexCount);
	DALib::Pipeline->set_texture_stage_texture(0, nullptr);
	set_render_states(DALib::Pipeline, no_vertex_color_states);
}

// The trade lanes' strips built again when the view changed - the pan, the
// zoom, the system or the number of lanes (false: unchanged): each lane two
// quads along its points on the map, white on the line and clear at its
// sides (the texture's middle on the line, its edge at the sides, along it
// from 0 to 1), as wide as the zoom makes it; not more than the arrays hold.
bool NeuroNetNavMap::build_lanes_mesh()
{
	int count = static_cast<int>(lanes.size());
	if (pan.x == lanePan.x && pan.y == lanePan.y && pan.z == lanePan.z && laneZoom == zoom &&
		laneSystem == shownSystem->get_id() && laneCount == count)
		return false;
	lanePan = pan;
	laneZoom = zoom;
	laneSystem = shownSystem->get_id();
	laneCount = count;
	NavMapVertex* vertex = laneVertices;
	unsigned short* index = laneIndices;
	laneVertexCount = 0;
	laneIndexCount = 0;

	MapFrame frame = get_frame();
	float width = (zoom - 1.0f) * (1.0f / 7.6f) * 0.002f + 0.003f;
	for (const NavMapLane& lane : lanes)
	{
		if (laneVertexCount + 8 > LANE_VERTICES)
			break;
		Vector from = to_map(frame, lane.start);
		Vector to = to_map(frame, lane.end);
		double angle = atan2(to.x - from.x, to.y - from.y) + PI / 2;
		float s = static_cast<float>(sin(angle)) * width;
		float c = static_cast<float>(cos(angle)) * width;

		static const unsigned short quads[12] = { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };
		for (unsigned short corner : quads)
			*index++ = static_cast<unsigned short>(laneVertexCount + corner);
		laneIndexCount += 12;
		laneVertexCount += 8;

		for (int side = 0; side < 2; side++)
		{
			Vector from1(from.x + s, from.y + c, from.z);
			Vector to1(to.x + s, to.y + c, to.z);
			*vertex++ = { from, 0xFFFFFFFF, 0.5f, 0.0f };
			*vertex++ = { from1, 0x00FFFFFF, 1.0f, 0.0f };
			*vertex++ = { to, 0xFFFFFFFF, 0.5f, 1.0f };
			*vertex++ = { to1, 0x00FFFFFF, 1.0f, 1.0f };
			s = -s;
			c = -c;
		}
	}
	return true;
}

// The shown system's zones outlined (a debug view, never on): red bands
// round each zone's edge - 16 points round a sphere or an ellipsoid, a box's
// four corners at half its height, a cylinder's rectangle -, the triangles'
// batch begun again every 256 points.
void NeuroNetNavMap::draw_zone_outlines()
{
	if (!outlineZones)
		return;
	SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
	SetOverlayStates();
	glBegin(GL_TRIANGLES);
	MapFrame frame = get_frame();
	int bands = 0;
	for (const Universe::ISystem::Zone& entry : *shownSystem->get_zones())
	{
		const Universe::IZone* zone = entry.zone;
		if (outlineFilter && !(zone->get_properties() & (ZONE_TEXTURED | ZONE_NEBULA)))
			continue;
		Vector size = zone->get_size() * scale;
		Transform transform = GetZoneTransform(zone, scale);
		Vector points[16];
		int count = 0;
		switch (zone->get_shape())
		{
		case ZS_BOX:
			count = 4;
			BoxCorners(transform, size, points);
			break;
		case ZS_SPHERE:
		{
			count = 16;
			float angle = 0.0f;
			for (int i = 0; i < 16; i++, angle += PI / 8)
				points[i] = CirclePoint(transform, size.x, angle);
			break;
		}
		case ZS_ELLIPSOID:
		{
			count = 16;
			float angle = 0.0f;
			for (int i = 0; i < 16; i++, angle += PI / 8)
				points[i] = EdgePoint(zone, transform, scale, angle);
			break;
		}
		case ZS_CYLINDER:
			count = 4;
			size.y *= 0.5f;
			CylinderCorners(transform, size, points);
			break;
		default:
			break;
		}
		if (count != 0)
		{
			for (int i = 0; i < count; i++)
				points[i] = to_map(frame, points[i]);
			for (int i = 0; i < count; i++)
				DrawBand(points[i], points[(i + 1) % count], RGBA(0xFF, 0x00, 0x00, 0xFF), RGBA(0x1F, 0x00, 0x00, 0x00),
					0.0025f, false);
			bands += count;
		}
		if (bands >= 256)
		{
			bands = 0;
			glEnd();
			SetOverlayStates();
			glBegin(GL_TRIANGLES);
		}
	}
	glEnd();
}

// The fields drawn (built again when the view changed), each batch with
// its texture, vertex coloured through the pipeline's buffers.
void NeuroNetNavMap::draw_fields()
{
	bool rebuilt = build_fields();
	if (batchVertexCount == 0)
		return;
	SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_CULL_FACE);
	glEnable(GL_BLEND);
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	set_render_states(DALib::Pipeline, vertex_color_states);
	ScopedRenderState lighting(DALib::Pipeline, D3DRS_LIGHTING, FALSE);
	U32 start;
	if (!SelectMesh(fieldBuffer, batchVertexStart, rebuilt, batchVertices, batchVertexCount, batchIndices,
		batchIndexTotal, true, start))
		return;
	for (int i = 0; i < batchCount; i++)
	{
		Shape* shape = batchShapes[batchTexture[i]];
		DALib::Pipeline->set_texture_stage_texture(0, shape->get_rp_handle(0));
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
		set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
		set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
		rpDraw->draw_indexed_primitive(D3DPT_TRIANGLELIST, batchMinIndex[i], batchVertexNum[i], batchStart[i] + start,
			batchIndexCount[i]);
	}
	DALib::Pipeline->set_texture_stage_texture(0, nullptr);
	set_render_states(DALib::Pipeline, no_vertex_color_states);
}

// The fields built again when the view changed - the pan, the zoom or the
// system - or, once a second, the number of fields shown (false:
// unchanged): each visited field of a textured kind (a plain one: not
// scattered, black) a disc of 32 points round its edge and its centre, with
// the kind's texture (a batch begun at each change of texture), white (a
// nebula: its fog colour 1.5 times, at most 1) at the view's alpha,
// textured across 1 / (zoom * 0.09) of the map round the centre; not more
// fields and batches than the arrays hold.
bool NeuroNetNavMap::build_fields()
{
	if (pan.x == batchPan.x && pan.y == batchPan.y && pan.z == batchPan.z && batchZoom == zoom &&
		batchSystem == shownSystem->get_id())
	{
		batchTime += static_cast<float>(Timing_GetDelta());
		if (batchTime < RECOUNT_TIME)
			return false;
		batchTime -= RECOUNT_TIME;
		int visible = 0;
		for (const Universe::IZone* zone : zones)
		{
			if (!(zone->get_properties() & ZONE_FIELDS))
				continue;
			if (!allVisited && !(GetZoneVisit(zone) & VISITED_SEEN))
				continue;
			visible++;
		}
		if (visible == batchShown)
			return false;
		batchShown = visible;
	}
	batchPan = pan;
	batchZoom = zoom;
	batchSystem = shownSystem->get_id();
	batchVertexCount = 0;
	batchIndexTotal = 0;

	// The texture of each field property.
	static const struct
	{
		unsigned long property;
		int texture;
	} fieldTextures[] =
	{
		{ 0x40, 0 }, { 0x80, 1 }, { 0x100, 5 }, { 0x200, 6 }, { 0x400, 7 }, { 0x800, 8 }, { 0x1000, 3 }, { 0x2000, 4 },
		{ ZONE_NEBULA, 2 }
	};

	MapFrame frame = get_frame();
	int lastTexture = -1;
	batchCount = 0;
	NavMapVertex* vertex = batchVertices;
	for (const Universe::IZone* zone : zones)
	{
		unsigned long properties = zone->get_properties();
		if (!(properties & ZONE_FIELDS))
			continue;
		if (!allVisited && !(GetZoneVisit(zone) & VISITED_SEEN))
			continue;

		int texture = -1;
		for (const auto& field : fieldTextures)
		{
			if (properties & field.property)
			{
				texture = field.texture;
				break;
			}
		}
		bool plain = false;
		Vector color(0.0f, 0.0f, 0.0f);
		if (texture == 2)
		{
			color = zone->get_fog_color() * 1.5f;
			if (color.x > 1.0f)
				color.x = 1.0f;
			if (color.y > 1.0f)
				color.y = 1.0f;
			if (color.z > 1.0f)
				color.z = 1.0f;
		}
		if (properties & ZONE_PLAIN)
		{
			texture = 2;
			color = Vector(0.0f, 0.0f, 0.0f);
			plain = true;
		}
		else if (texture == -1)
			continue;
		if (batchShapes[texture] == nullptr)
			continue;

		int alpha = 0xFF;
		if (moving)
			alpha = static_cast<int>(191.0f / zoom + 64.0f);
		else if (view == VIEW_ZOOMED)
			alpha = 0x56;
		if (batchVertexCount + 33 > BATCH_VERTICES || (texture != lastTexture && batchCount == BATCH_MAX))
			break;
		if (texture != lastTexture)
		{
			batchMinIndex[batchCount] = batchVertexCount;
			batchTexture[batchCount] = texture;
			batchVertexNum[batchCount] = 0;
			batchStart[batchCount] = batchIndexTotal;
			batchIndexCount[batchCount] = 0;
			lastTexture = texture;
			batchCount++;
		}
		unsigned long rgba = static_cast<unsigned long>(alpha) << 24 | 0xFFFFFF;
		if (texture == 2)
		{
			rgba = static_cast<unsigned long>(alpha) << 24 | (static_cast<int>(color.x * 255.0f) & 0xFF) << 16 |
				(static_cast<int>(color.y * 255.0f) & 0xFF) << 8 | (static_cast<int>(color.z * 255.0f) & 0xFF);
		}

		// The disc: 32 points round the edge, then the centre.
		Vector points[33];
		Vector size = zone->get_size() * scale;
		Transform transform = GetZoneTransform(zone, scale);
		ZoneShape shape = zone->get_shape();
		if (shape != ZS_ELLIPSOID && shape != ZS_SPHERE)
			continue;
		float angle = 0.0f;
		for (int j = 0; j < 32; j++, angle += PI / 16)
		{
			if (shape == ZS_ELLIPSOID)
				points[j] = EdgePoint(zone, transform, scale, angle);
			else
				points[j] = CirclePoint(transform, size.x, angle);
		}
		points[32] = transform.translation;
		if (!plain)
		{
			for (Vector& point : points)
				ScatterPoint(point);
		}
		for (Vector& point : points)
			point = to_map(frame, point);

		float texels = 1.0f / (zoom * 0.09f);
		int base = batchVertexCount;
		batchVertexCount += 33;
		batchVertexNum[batchCount - 1] += 33;
		for (int j = 0; j < 32; j++)
		{
			*vertex++ = { points[j], rgba, (points[j].x - points[32].x) * texels + 0.5f,
				(points[j].y - points[32].y) * texels + 0.5f };
		}
		*vertex++ = { points[32], rgba, 0.5f, 0.5f };

		batchIndexCount[batchCount - 1] += 96;
		for (int j = 0; j < 32; j++)
		{
			batchIndices[batchIndexTotal++] = static_cast<unsigned short>(base + j);
			batchIndices[batchIndexTotal++] = static_cast<unsigned short>(base + (j + 1) % 32);
			batchIndices[batchIndexTotal++] = static_cast<unsigned short>(base + 32);
		}
	}
	return true;
}

// The coloured zone shapes in the modes that show them (political, patrol,
// missions, mineable), built again when the view changed, vertex coloured
// through the pipeline's buffers.
void NeuroNetNavMap::draw_zone_shapes()
{
	if (mapMode != MODE_POLITICAL && mapMode != MODE_PATROL && mapMode != MODE_MISSIONS && mapMode != MODE_MINEABLE)
		return;
	bool rebuilt = build_zone_shapes();
	if (plainVertexCount == 0)
		return;
	SetOverlayTransform(mapOrientation, OVERLAY_DEPTH);
	SetOverlayStates();
	set_render_states(DALib::Pipeline, vertex_color_states);
	set_texture_stage_states(DALib::Pipeline, 0, disabled_stage_states);
	set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
	ScopedRenderState lighting(DALib::Pipeline, D3DRS_LIGHTING, FALSE);
	U32 start;
	if (!SelectMesh(shapeBuffer, plainVertexStart, rebuilt, plainVertices, plainVertexCount, plainIndices,
		plainIndexCount, false, start))
		return;
	rpDraw->draw_indexed_primitive(D3DPT_TRIANGLELIST, 0, plainVertexCount, start, plainIndexCount);
	set_render_states(DALib::Pipeline, no_vertex_color_states);
}

// A zone the mode shows (once visited): political the factions' zones
// without a path label, patrol those with one, mineable those with the
// mineable bit, the others the factions' zones the objectives name.
bool NeuroNetNavMap::zone_shown(const Universe::IZone* zone, int objectiveZoneCount)
{
	unsigned int factions = zone->get_faction_count();
	if (mapMode == MODE_POLITICAL)
	{
		if (factions == 0 || zone->has_path_label())
			return false;
	}
	else if (mapMode == MODE_PATROL)
	{
		if (factions == 0 || !zone->has_path_label())
			return false;
	}
	else if (mapMode == MODE_MINEABLE)
	{
		if (!(GetZoneVisit(zone) & ZONE_VISIT_MINEABLE))
			return false;
	}
	else
	{
		if (factions == 0)
			return false;
		unsigned int id = zone->get_id();
		bool listed = false;
		for (int i = 0; i < objectiveZoneCount; i++)
		{
			if (objectiveZones[i] == id)
			{
				listed = true;
				break;
			}
		}
		if (!listed)
			return false;
	}
	if (!allVisited && !(GetZoneVisit(zone) & VISITED_SEEN))
		return false;
	return true;
}

// The coloured zone shapes built again when the view changed - the pan,
// the zoom, the system, the reputation filter or the mode - or, once a
// second, the number of zones shown (false: unchanged). Each zone shown in
// the colour of the player's reputation with its factions (weighted; in the
// political and patrol modes only those within the filter's band; mineable
// zones yellow; half transparent but in the political and patrol modes):
// a box its four corners, a sphere or an ellipsoid a fan of 16 points round
// its centre, a cylinder its rectangle and its two end circles - on the
// map, at most 6000 vertices.
bool NeuroNetNavMap::build_zone_shapes()
{
	int objectiveZoneCount = static_cast<int>(objectiveZones.size());
	const std::list<Universe::ISystem::Zone>& list = *shownSystem->get_zones();
	if (pan.x == plainPan.x && pan.y == plainPan.y && pan.z == plainPan.z && plainZoom == zoom &&
		plainSystem == shownSystem->get_id() && plainFilter == reputationView && plainMode == mapMode)
	{
		plainTime += static_cast<float>(Timing_GetDelta());
		if (plainTime < RECOUNT_TIME)
			return false;
		plainTime -= RECOUNT_TIME;
		int shown = 0;
		for (const Universe::ISystem::Zone& entry : list)
		{
			if (zone_shown(entry.zone, objectiveZoneCount))
				shown++;
		}
		if (shown == plainShown)
			return false;
		plainShown = shown;
	}
	plainPan = pan;
	plainZoom = zoom;
	plainSystem = shownSystem->get_id();
	plainFilter = reputationView;
	plainMode = mapMode;
	NavMapColorVertex* vertex = plainVertices;
	unsigned short* index = plainIndices;
	plainVertexCount = 0;
	plainIndexCount = 0;

	MapFrame frame = get_frame();
	int reputation = Player_GetReputation();
	for (const Universe::ISystem::Zone& entry : list)
	{
		const Universe::IZone* zone = entry.zone;
		if (!zone_shown(zone, objectiveZoneCount))
			continue;

		// The player's attitude towards the zone's factions, by their
		// weights.
		float attitude = 0.0f;
		float total = 0.0f;
		unsigned int factions = zone->get_faction_count();
		for (unsigned int i = 0; i < factions; i++)
		{
			unsigned int faction;
			float weight;
			if (!zone->get_faction(i, faction, weight))
				continue;
			float feeling;
			if (Reputation::Vibe::GetGroupFeelingsTowards(reputation, faction, feeling) == 0)
			{
				attitude += feeling * weight;
				total += weight;
			}
		}
		if (total == 0.0f)
			total = 1.0f;
		attitude /= total;
		if (mapMode == MODE_POLITICAL || mapMode == MODE_PATROL)
		{
			if (reputationView == REPUTATION_ALL)
			{
				if (!(attitude > Reputation::HOSTILE_REPUTATION && attitude < Reputation::FRIENDLY_REPUTATION))
					continue;
			}
			else if (reputationView == REPUTATION_HOSTILE)
			{
				if (attitude > Reputation::HOSTILE_REPUTATION)
					continue;
			}
			else if (reputationView == REPUTATION_FRIENDLY)
			{
				if (attitude < Reputation::FRIENDLY_REPUTATION)
					continue;
			}
		}
		RGBA color = NeuroNet_GetReputationColor(attitude);
		if (mapMode == MODE_MINEABLE)
			color = colorYellow;
		if (mapMode != MODE_PATROL && mapMode != MODE_POLITICAL)
			color.a = static_cast<BYTE>(color.a * 0.5f);

		Vector size = zone->get_size() * scale;
		Transform transform = GetZoneTransform(zone, scale);
		Vector points[38];
		int count;
		ZoneShape shape = zone->get_shape();
		switch (shape)
		{
		case ZS_BOX:
			count = 4;
			BoxCorners(transform, size, points);
			break;
		case ZS_SPHERE:
		case ZS_ELLIPSOID:
		{
			float angle = 0.0f;
			for (int j = 0; j < 16; j++, angle += PI / 8)
			{
				if (shape == ZS_SPHERE)
					points[j] = CirclePoint(transform, size.x, angle);
				else
					points[j] = EdgePoint(zone, transform, scale, angle);
			}
			points[16] = transform.translation;
			count = 17;
			break;
		}
		case ZS_CYLINDER:
		{
			// The rectangle, then the end circles round the two ends (their
			// radius narrower as the map zooms in).
			size.y *= 0.5f;
			if (moving || view == VIEW_ZOOMED)
			{
				float fraction = (zoom - 1.0f) * (1.0f / 7.6f);
				size.x /= fraction * 2.0f + 1.0f;
			}
			CylinderCorners(transform, size, points);
			Transform first;
			Transform second;
			Vector offset = transform.get_j() * size.y;
			first.translation = transform.translation + offset;
			second.translation = transform.translation - offset;
			float angle = 0.0f;
			for (int j = 0; j < 16; j++, angle += PI / 8)
			{
				points[4 + j] = CirclePoint(first, size.x, angle);
				points[21 + j] = CirclePoint(second, size.x, angle);
			}
			points[20] = first.translation;
			points[37] = second.translation;
			count = 38;
			break;
		}
		default:
			continue;
		}
		for (int k = 0; k < count; k++)
			points[k] = to_map(frame, points[k]);

		unsigned long rgba = static_cast<unsigned long>(color.a) << 24 | color.r << 16 | color.g << 8 | color.b;
		if (plainVertexCount + count >= PLAIN_VERTICES)
			break;
		for (int k = 0; k < count; k++)
			*vertex++ = { points[k], rgba };

		// A fan of triangles round a centre (the circle's last point).
		auto fan = [&](int first, int points, int centre)
		{
			for (int k = 0; k < points; k++)
			{
				*index++ = static_cast<unsigned short>(plainVertexCount + first + k);
				*index++ = static_cast<unsigned short>(plainVertexCount + first + (k + 1) % points);
				*index++ = static_cast<unsigned short>(plainVertexCount + centre);
			}
			plainIndexCount += points * 3;
		};
		if (count == 4 || shape == ZS_CYLINDER)
		{
			// The rectangle: two triangles.
			static const unsigned short quad[6] = { 0, 1, 2, 0, 2, 3 };
			for (unsigned short corner : quad)
				*index++ = static_cast<unsigned short>(plainVertexCount + corner);
			plainIndexCount += 6;
			if (shape == ZS_CYLINDER)
			{
				fan(4, 16, 20);
				fan(21, 16, 37);
			}
		}
		else
			fan(0, count - 1, count - 1);
		plainVertexCount += count;
	}
	return true;
}

// On a system's map in multiplayer the group's members in the shown system:
// the player ship's model (green; made once) at each member's place, sized
// like the player's marker.
void NeuroNetNavMap::draw_group()
{
	if (view == VIEW_UNIVERSE || SinglePlayer())
		return;
	if (groupPositions.empty())
		return;
	if (groupMarker.instance == -1)
	{
		groupMarker.load("Interface\\NeuroNet\\NavMap\\NewNavMap\\SpaceObjects\\NAV_playership.3db", nullptr, false);
		groupMarker.set_color(colorGreen);
	}
	MapFrame frame = get_frame();
	float reach = MarkerReach(markerRadius, moving, zoom, reachX, moveReach, moveDelta.z, moveFade);
	float markerScale = reach / (reachZ + reachZ) * frame.size.x * 60.0f;
	for (const GroupPosition& member : groupPositions)
	{
		if (member.system != shownSystem->get_id())
			continue;
		Vector position = to_map(frame, member.position * scale);
		position.z = OVERLAY_DEPTH;
		Transform transform;
		transform.set_z_rotation(0.0f);
		transform.Matrix::scale(markerScale);
		transform.translation = position;
		DALib::Engine->set_transform(groupMarker.instance, transform);
		DALib::Engine->update_instance(groupMarker.instance, 0, 0.0f);
		DALib::Renderer->render_instance(&camera, groupMarker.instance, 1.0f, OBJECT_RENDER_FLAGS, nullptr, nullptr);
	}
}

// ---- The labels ------------------------------------------------------------------------------

// The solars' labels (not in the legend, information and list modes): the
// labels placed so far forgotten, the map's font for the screen's width,
// light blue (faded with the views), the marks cleared on the zoomed view;
// the planets first, then the gates and holes, then the moons, stations and
// capital ships.
void NeuroNetNavMap::draw_labels()
{
	if (mapMode == MODE_LEGEND || mapMode == MODE_INFOCARD || mapMode == MODE_BASES)
		return;
	labels.clear();
	glDisable(GL_LIGHTING);
	glDisable(GL_DEPTH_TEST);

	IFont* font;
	if (screenWidth >= 1600)
		font = Font::FindFont("NavMap1600");
	else if (screenWidth == 1024)
		font = Font::FindFont("NavMap1024");
	else if (screenWidth == 1280 || screenWidth == 1152)
		font = Font::FindFont("NavMap1280");
	else
		font = Font::FindFont("NavMap800");

	RGBA color = colorLightBlue;
	if (moving && (nextView == VIEW_UNIVERSE || view == nextView))
		color.a = static_cast<BYTE>((1.0 - moveFade) * 255.0);
	Font::SetColor(color);

	if ((view != VIEW_SYSTEM && view != VIEW_UNIVERSE) || (moving && nextView == VIEW_ZOOMED))
	{
		for (NavMapObject* object : objects)
			object->marked = false;
	}

	label_objects(font, OBJ_PLANET);
	label_objects(font, OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE);
	label_objects(font, OBJ_MOON | OBJ_STATION | OBJ_CAPITAL);
}

// The labels of the solars shown that have a name and one of the types.
void NeuroNetNavMap::label_objects(IFont* font, unsigned int types)
{
	for (NavMapObject* object : objects)
	{
		if (object->ids != 0 && object->shown && object->kind == NAVOBJ_SOLAR && (object->type & types))
		{
			make_label(font, object);
			draw_label(font, object);
		}
	}
}

// A solar's label: made the first time (its name in the font at the
// labels' distance); made again when the mark changes - "*" before the
// name, or not.
void NeuroNetNavMap::make_label(IFont* font, NavMapObject* object)
{
	wchar_t name[128];
	if (object->label == nullptr)
	{
		object->label = new TextBlock;
		object->label->set_font(font);
		object->label->set_size(1.0f, labelPlace.z);
		if (!LoadResourceString(resourceModule, object->ids, name, 128))
			name[0] = 0;
		object->label->set_text(name);
		object->labelWidth = static_cast<float>(font->get_size(name, -1).width);
		return;
	}
	if (object->marked == object->labelMarked)
		return;
	object->labelMarked = object->marked;
	if (!LoadResourceString(resourceModule, object->ids, name, 128))
		name[0] = 0;
	wchar_t* text = NeuroNet_Text();
	if (object->labelMarked)
	{
		wcscpy(text, L"*");
		wcscat(text, name);
	}
	else
		wcscpy(text, name);
	object->label->set_text(text);
	object->labelWidth = static_cast<float>(font->get_size(text, -1).width);
}

// A solar's label placed and drawn at the labels' distance: on the system
// view from the solar's place between the system's edges (when it finds no
// place, the labels it overlaps get the mark), on the zoomed view from its
// place on the map.
void NeuroNetNavMap::draw_label(IFont* font, NavMapObject* object)
{
	float height = font->get_fixed_height() * LABEL_HEIGHT_SCALE * 0.018f;
	bool zoomed = (view != VIEW_SYSTEM && view != VIEW_UNIVERSE) || (moving && nextView == VIEW_ZOOMED);
	Vector position;
	if (zoomed)
	{
		Vector place = to_map(get_frame(), object->position);
		Vector half = mapSize * 0.5f;
		position.x = place.x / half.x;
		position.z = -(place.y / half.y);
	}
	else
	{
		position.x = object->position.x / reachX;
		position.z = object->position.z / reachZ;
	}
	position.x *= LABEL_SCALE_X;
	position.z *= LABEL_SCALE_Y;
	float width = object->labelWidth / screenWidth;
	float x = position.x - width * 0.5f;
	float y = -position.z;
	if (!place_label(x, y, width, height, object))
	{
		if (zoomed)
			return;
		// The labels in the way marked (scaled as label_fits scales).
		float left = x * 0.9f;
		float scaledWidth = width * 1.2f;
		for (const NavMapLabel& label : labels)
		{
			if (label.x + label.width < left || left + scaledWidth < label.x || label.height + label.y < y ||
				y + height < label.y)
				continue;
			if (label.object != nullptr)
				label.object->marked = true;
		}
		return;
	}

	Vector point(x, y + 0.05f, labelPlace.z);
	TextBox box = { 0.0f, 0.0f, 0.0f, 0.0f, TextBox::ALIGN_NEAR, TextBox::ALIGN_NEAR };
	ScreenPoint extent = Font::SizeToScreen(1.0f, 0.03f, labelPlace.z);
	box.w = extent.x;
	box.h = extent.y;
	if (zoomed)
	{
		// As shipped: x is taken a little behind the point, y a little in
		// front of it.
		Vector front = point;
		front.z -= 0.05f;
		ScreenPoint left = Font::ToScreen(front);
		point.z += 0.1f;
		ScreenPoint top = Font::ToScreen(point);
		box.x = left.x;
		box.y = top.y;
	}
	else
	{
		ScreenPoint place = Font::ToScreen(point);
		box.x = place.x;
		box.y = place.y;
	}
	box.draw(object->label, 0.0f, 0.0f);
}

// A label fits (x 0.9 times, the width 1.2 times): inside the map's edges
// and clear of the labels placed.
bool NeuroNetNavMap::label_fits(float x, float y, float width, float height)
{
	x *= 0.9f;
	width *= 1.2f;
	if (x + width > 0.21f || x < -0.21f || height - y > 0.192f || -y < -0.198f)
		return false;
	for (const NavMapLabel& label : labels)
	{
		if (label.x + label.width < x || label.x > x + width || label.height + label.y < y || y + height < label.y)
			continue;
		return false;
	}
	return true;
}

// A label placed: at the point when it fits there, else at the first place
// it fits up to 14 pixels away - up, down, right, left, then the diagonals
// (false: none). Its rectangle (1.4 times its size) joins the labels placed.
bool NeuroNetNavMap::place_label(float& x, float& y, float width, float height, NavMapObject* object)
{
	bool fits = label_fits(x, y, width, height);
	if (!fits)
	{
		float stepX = 1.0f / screenWidth;
		float stepY = 1.0f / screenHeight;
		for (int i = 0; i < 15 && !fits; i++)
		{
			float dx = i * stepX;
			float dy = i * stepY;
			const float moves[8][2] =
			{
				{ 0.0f, dy }, { 0.0f, -dy }, { dx, 0.0f }, { -dx, 0.0f }, { dx, dy }, { -dx, -dy }, { dx, -dy }, { -dx, dy }
			};
			for (const float* move : moves)
			{
				if (label_fits(x + move[0], y + move[1], width, height))
				{
					x += move[0];
					y += move[1];
					fits = true;
					break;
				}
			}
		}
		if (!fits)
			return false;
	}
	labels.push_back({ x, y, width * 1.4f, height * 1.4f, object });
	return true;
}
