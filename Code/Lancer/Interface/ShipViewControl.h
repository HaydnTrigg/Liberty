#pragma once

#ifndef LANCER_INTERFACE_SHIPVIEWCONTROL_H
#define LANCER_INTERFACE_SHIPVIEWCONTROL_H

#include <string>
#include <vector>

#include <Common/Archetype.h>
#include <Common/EquipDescList.h>
#include <Common/ID_String.h>
#include <RendComp/View2D.h>

#include "cmn/EngineCamera.h"
#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/ShipViewControl.h
 *
 * A ship's model drawn into a pane of its own (the box position -/+
 * viewSize projected through the interface camera) by a camera of its own
 * under three directional lights, turning at a speed or dragged with the
 * mouse, with the models of its equipment (nn/InfocardMap.h's
 * ShipEquipmentModels) and the list of its hardpoints by type: the
 * inventory, the ship and equipment dealers, the trade window and the menus'
 * pages (UIShipViewControl) show ships with it. WinControl::create_ship_view
 * makes one (init); a window section gives the keys to setup(). It takes
 * WIN_SET_RENDER_FLAGS (the wire frame shown: the low word of arg1) and the
 * message below.
 */

struct EngineLight;
struct EquipDesc;
class ShipEquipmentModels;

// ShipViewControl's own message (handle_message).
enum
{
	SHIPVIEW_SET_HARDPOINT_KIND	= 0x4C		// arg1: hardpointKind (not read here)
};

// The kinds of hardpoint types (ShipViewHardpoint::kind).
enum
{
	HARDPOINT_KIND_WEAPON		= 0,		// guns, turrets, torpedoes, mines, countermeasures
	HARDPOINT_KIND_EQUIPMENT	= 1,		// shields and thrusters
	HARDPOINT_KIND_OTHER		= 2
};

// A hardpoint of the ship's model in the control's list.
struct ShipViewHardpoint
{
	ShipViewHardpoint(int ids, const std::string& name, int kind, int group, int order = 0) : ids(ids), name(name),
		order(order), kind(kind), group(group)
	{
	}

	int ids;					// the string resource of the hardpoint's best type
	std::string name;			// the hardpoint's name
	int order;					// the type's place in the table while the list is sorted (0 in the list)
	int kind;					// HARDPOINT_KIND_*
	int group;					// 1 - 9 by the type (GetHardpointGroup; 0: guns)
};

// The hardpoint type an equipment archetype mounts on: HP_GUN for a gun,
// turret or torpedo launcher (its archetype in gun), HP_CARGO for an
// archetype without one, else the archetype's own type (a shield generator of
// one of the four shield types in shield); 0: no such archetype.
int GetEquipmentHardpointType(unsigned int archID, Archetype::Gun*& gun, Archetype::ShieldGenerator*& shield);
// The same for an item of equipment.
int GetEquipmentHardpointType(const EquipDesc* item, Archetype::Gun*& gun, Archetype::ShieldGenerator*& shield);

// The hardpoint types that have a name (60).
int GetHardpointTypeCount();
int GetHardpointType(int index);

// The group (1 - 9, 0 for the guns) of a hardpoint type.
int GetHardpointGroup(int type);

struct ShipViewControl : public WinControl
{
	ShipViewControl();
	~ShipViewControl() override;

	bool hit_test(const Vector& mouse) override;		// the mouse in the pane

	// The position only: no model or children to move.
	void move_to(const Vector& position) override
	{
		Win3D::move_to(position);
	}

	bool can_place_at(const Vector& position) override;	// the pane at the position lies on the screen
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	void reset();										// no instance, no selection
	// The set-up of a control made in code (WinControl::create_ship_view), as
	// the keys of setup().
	void init(const Vector& rotSpeed, const Vector& offset, const Vector& ypr, const Vector& viewSize,
		const char* hardpoint, bool showRect, bool showWireframe, const RGBA& rectColor, const RGBA& wireColor);
	// The model turned by the mouse inside the pane (start: the drag begins).
	void drag(bool start);
	void set_drag_ypr(const Vector& ypr);
	// The models of the external equipment of a list on the ship's hardpoints
	// (nullptr: none), and an icon for each hardpoint.
	void set_equipment(const EquipDescList* list);
	// The instance drawn (-1: none - the model is released); its size and the
	// camera's place (fixed: the radius is 14).
	void set_instance(INSTANCE_INDEX instance, bool fixed);
	void place_camera(int mode);						// the camera in front of the instance (1: from above)
	// A model file as the ship (damaged: with the player's ship's destroyed
	// parts); true: loaded.
	bool load(const char* file, const char* materials, bool fixed, bool damaged);

	// Called before load (the trade window); does nothing.
	void begin_load(bool unknown)
	{
	}

	// A ship archetype's model (no equipment).
	bool set_ship(const unsigned int& archID, bool fixed, bool damaged);
	// The instance of a piece of equipment that is selected (archID is not
	// read).
	void select(INSTANCE_INDEX instance, bool unknown, unsigned int archID);
	// The hardpoint type looked for (of an item of equipment / of a good).
	void set_type(int type, Archetype::Gun* gun, Archetype::ShieldGenerator* shield, bool unknown);
	void set_type(const EquipDesc* item, bool unknown);
	void set_type(unsigned int good, bool unknown);
	// The hardpoint an equipment's model is on (nullptr: none); the model on
	// a hardpoint (-1: none).
	const char* find_hardpoint(INSTANCE_INDEX instance);
	INSTANCE_INDEX find_instance(const char* hardpoint);
	// A free hardpoint of the ship that takes the equipment (nullptr: none;
	// any: a mounted one too).
	const char* find_free_hardpoint(const EquipDesc* item, bool any);
	const char* find_free_hardpoint(unsigned int good, bool any);
	// The pane on the screen for the control at a position (camera: the
	// control's camera gets it).
	void update_rect(const Vector& position, bool camera);
	bool has_type(int type);							// among the types of the last hardpoint asked for
	void get_types(const char* hardpoint);				// the types the ship allows on a hardpoint
	bool has_kind(int kind);							// among the types' kinds
	void set_view_size(const Vector& size);
	void set_rot_speed(const Vector& speed);
	void set_ypr(const Vector& ypr);
	void set_hardpoint_pos(const Vector& pos);
	void set_show_rect(bool show);
	void set_show_wireframe(bool show);
	void set_rect_color(const float* color);			// four 0 - 1 floats
	void set_wire_color(const float* color);
	void list_hardpoints();								// the ship's typed hardpoints, sorted
	int get_hardpoint_count();
	ShipViewHardpoint* get_hardpoint(int index);		// (nullptr: none)
	// The model's long axis (update).
	bool get_long_axis(Vector& axis);
	// The mount point models released.
	void release_icons();

	ID_String shipID;			// the ship's archetype (set_ship)
	Object3D model;				// the ship's model (load)
	Matrix orientation;			// the model's, of ypr
	Vector ypr;					// object_ypr, degrees
	EngineCamera camera;
	RGBA ambient;				// the ambient light while the model is drawn (black)
	EngineLight* lights[8];
	int lightCount;				// (3)
	Vector viewSize;			// viewSize: the half extents of the pane, in the interface's space
	Vector hardpointPos;		// the position of the parent's hardpoint
	Vector viewOffset;			// offset
	ViewRect rect;				// the pane on the screen (all 0: none)
	float radius;				// the instance's size
	Vector center;				// the instance's centre
	float fovy;					// the camera's (25)
	INSTANCE_INDEX instance;	// the instance drawn (-1: none)
	RGBA wireColor;				// wire_color
	RGBA rectColor;				// rect_color
	RGBA unknown4C4;			// (195, 184, 32, 255)
	EquipDescList equipment;	// the external equipment shown
	ShipEquipmentModels* models;	// its models (nullptr: none)
	Vector rotation;			// the angles turned so far
	Vector rotSpeed;			// rot_speed, degrees per second
	int unknown4F0;				// (-1)
	int unknown4F4;
	int unknown4F8;
	int hpType;					// set_type's
	Archetype::Gun* gun;
	Archetype::ShieldGenerator* shield;
	INSTANCE_INDEX selected;	// select's (-1: none)
	float selectedSize;
	float selectedRadius;		// select's instance's bounding sphere radius (not read)
	int unknown514;
	bool unknown518_0;			// (reset clears these eight)
	bool unknown518_1;
	bool showRect;				// show_rect
	bool showWireframe;			// show_wireframe
	bool unknown518_4;			// (select's)
	bool unknown518_5;			// (set_type's)
	bool unknown518_6;
	bool unknown518_7;			// (the inventory and the trade window clear it)
	int hardpointKind;			// the hardpoint kind of the inventory's tab (HARDPOINT_KIND_*; 2: other; SHIPVIEW_SET_HARDPOINT_KIND; not read)
	Vector dragYpr;				// the angles while the mouse drags the model
	Vector lastMouse;			// the angles of the mouse's last place in the pane
	std::vector<Object3D*> icons;	// a mount point model for each hardpoint (set_equipment)
	int unknown548;
	std::vector<HpAttachmentType> types;	// get_types' result
	bool unknown55C;
	std::vector<ShipViewHardpoint> hardpoints;	// list_hardpoints' result
};

#endif // LANCER_INTERFACE_SHIPVIEWCONTROL_H
