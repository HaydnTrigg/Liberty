#include <math.h>
#include <string.h>

#include <algorithm>
#include <vector>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/HardpointSummary.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>

#include "cmn/CliArch.h"
#include "cmn/EngineLight.h"
#include "cmn/MaterialLib.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "gf/ShipObject.h"
#include "Interface/Colors.h"
#include "Interface/ShipViewControl.h"
#include "Interface/WinFactory.h"
#include "nn/InfocardMap.h"
#include "space/InstanceBox.h"

/*
 * Interface/ShipViewControl.cpp
 *
 * The interface's ship view: a ship's model drawn into a pane of its own by a
 * camera of its own under three directional lights, turning or dragged with
 * the mouse, with the models of its equipment, and what the inventory asks
 * about its hardpoints.
 */

// A hardpoint type that has a name, as the inventory lists them.
struct HardpointTypeName
{
	int type;					// HpAttachmentType
	int ids;					// the name's string resource
};

static const HardpointTypeName hardpointTypes[] =
{
	{ HP_GUN_SPECIAL_1, 1525 },
	{ HP_GUN_SPECIAL_2, 1526 },
	{ HP_GUN_SPECIAL_3, 1527 },
	{ HP_GUN_SPECIAL_4, 1528 },
	{ HP_GUN_SPECIAL_5, 1529 },
	{ HP_GUN_SPECIAL_6, 1530 },
	{ HP_GUN_SPECIAL_7, 1531 },
	{ HP_GUN_SPECIAL_8, 1532 },
	{ HP_GUN_SPECIAL_9, 1533 },
	{ HP_GUN_SPECIAL_10, 1534 },
	{ HP_TURRET, 1524 },
	{ HP_TURRET_SPECIAL_1, 1731 },
	{ HP_TURRET_SPECIAL_2, 1732 },
	{ HP_TURRET_SPECIAL_3, 1733 },
	{ HP_TURRET_SPECIAL_4, 1734 },
	{ HP_TURRET_SPECIAL_5, 1735 },
	{ HP_TURRET_SPECIAL_6, 1736 },
	{ HP_TURRET_SPECIAL_7, 1737 },
	{ HP_TURRET_SPECIAL_8, 1738 },
	{ HP_TURRET_SPECIAL_9, 1739 },
	{ HP_TURRET_SPECIAL_10, 1740 },
	{ HP_TORPEDO, 1521 },
	{ HP_TORPEDO_SPECIAL_1, 1741 },
	{ HP_TORPEDO_SPECIAL_2, 1742 },
	{ HP_MINE_DROPPER, 1522 },
	{ HP_COUNTERMEASURE_DROPPER, 1523 },
	{ HP_FIGHTER_SHIELD_SPECIAL_1, 1700 },
	{ HP_FIGHTER_SHIELD_SPECIAL_2, 1701 },
	{ HP_FIGHTER_SHIELD_SPECIAL_3, 1702 },
	{ HP_FIGHTER_SHIELD_SPECIAL_4, 1704 },
	{ HP_FIGHTER_SHIELD_SPECIAL_5, 1705 },
	{ HP_FIGHTER_SHIELD_SPECIAL_6, 1706 },
	{ HP_FIGHTER_SHIELD_SPECIAL_7, 1707 },
	{ HP_FIGHTER_SHIELD_SPECIAL_8, 1708 },
	{ HP_FIGHTER_SHIELD_SPECIAL_9, 1709 },
	{ HP_FIGHTER_SHIELD_SPECIAL_10, 1710 },
	{ HP_FIGHTER_SHIELD_GENERATOR, 1517 },
	{ HP_ELITE_SHIELD_SPECIAL_1, 1711 },
	{ HP_ELITE_SHIELD_SPECIAL_2, 1712 },
	{ HP_ELITE_SHIELD_SPECIAL_3, 1713 },
	{ HP_ELITE_SHIELD_SPECIAL_4, 1714 },
	{ HP_ELITE_SHIELD_SPECIAL_5, 1715 },
	{ HP_ELITE_SHIELD_SPECIAL_6, 1716 },
	{ HP_ELITE_SHIELD_SPECIAL_7, 1717 },
	{ HP_ELITE_SHIELD_SPECIAL_8, 1718 },
	{ HP_ELITE_SHIELD_SPECIAL_9, 1719 },
	{ HP_ELITE_SHIELD_SPECIAL_10, 1720 },
	{ HP_ELITE_SHIELD_GENERATOR, 1518 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_1, 1721 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_2, 1722 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_3, 1723 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_4, 1724 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_5, 1725 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_6, 1726 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_7, 1727 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_8, 1728 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_9, 1729 },
	{ HP_FREIGHTER_SHIELD_SPECIAL_10, 1730 },
	{ HP_FREIGHTER_SHIELD_GENERATOR, 1519 },
	{ HP_THRUSTER, 1520 }
};

static WINFACTORY<ShipViewControl> factory("ShipViewControl");

// The model each hardpoint shows as its mount point.
static const char MOUNT_POINT_MODEL[] = "Interface\\NeuroNet\\Inventory\\mountpoint.3db";

static bool IsShieldGeneratorType(int type)
{
	return type == HP_SHIELD_GENERATOR || type == HP_FIGHTER_SHIELD_GENERATOR || type == HP_ELITE_SHIELD_GENERATOR ||
		type == HP_FREIGHTER_SHIELD_GENERATOR;
}

int GetEquipmentHardpointType(unsigned int archID, Archetype::Gun*& gun, Archetype::ShieldGenerator*& shield)
{
	gun = nullptr;
	shield = nullptr;

	Archetype::Equipment* equipment = Archetype::GetEquipment(archID);
	if (equipment == nullptr)
		return 0;

	int type = equipment->get_hp_type();
	if (type == HP_NONE)
		return HP_CARGO;
	if (type == HP_GUN || type == HP_TURRET || type == HP_TORPEDO)
		type = HP_GUN;
	if (type == HP_GUN)
		gun = static_cast<Archetype::Gun*>(equipment);
	else if (IsShieldGeneratorType(type) && equipment->get_class_type() == Archetype::SHIELD_GENERATOR)
		shield = static_cast<Archetype::ShieldGenerator*>(equipment);
	return type;
}

int GetEquipmentHardpointType(const EquipDesc* item, Archetype::Gun*& gun, Archetype::ShieldGenerator*& shield)
{
	return GetEquipmentHardpointType(item->get_arch_id(), gun, shield);
}

// The type of a good's equipment (0: no such good).
static int GetGoodHardpointType(unsigned int good, Archetype::Gun*& gun, Archetype::ShieldGenerator*& shield)
{
	const GoodInfo* info = GoodList::find_by_id(good);
	if (info != nullptr)
		return GetEquipmentHardpointType(info->archID, gun, shield);
	return 0;
}

int GetHardpointTypeCount()
{
	return sizeof(hardpointTypes) / sizeof(hardpointTypes[0]);
}

int GetHardpointType(int index)
{
	if (index >= 0 && index < GetHardpointTypeCount())
		return hardpointTypes[index].type;
	return 0;
}

int GetHardpointGroup(int type)
{
	switch (type)
	{
	case HP_TORPEDO:
	case HP_TORPEDO_SPECIAL_1:
		return 1;
	case HP_TORPEDO_SPECIAL_2:
		return 2;
	case HP_MINE_DROPPER:
		return 3;
	case HP_TURRET:
	case HP_TURRET_SPECIAL_1:
	case HP_TURRET_SPECIAL_2:
	case HP_TURRET_SPECIAL_3:
	case HP_TURRET_SPECIAL_4:
	case HP_TURRET_SPECIAL_5:
	case HP_TURRET_SPECIAL_6:
	case HP_TURRET_SPECIAL_7:
	case HP_TURRET_SPECIAL_8:
	case HP_TURRET_SPECIAL_9:
	case HP_TURRET_SPECIAL_10:
		return 4;
	case HP_COUNTERMEASURE_DROPPER:
		return 5;
	case HP_SHIELD_GENERATOR:
	case HP_FIGHTER_SHIELD_GENERATOR:
	case HP_FIGHTER_SHIELD_SPECIAL_1:
	case HP_FIGHTER_SHIELD_SPECIAL_2:
	case HP_FIGHTER_SHIELD_SPECIAL_3:
	case HP_FIGHTER_SHIELD_SPECIAL_4:
	case HP_FIGHTER_SHIELD_SPECIAL_5:
	case HP_FIGHTER_SHIELD_SPECIAL_6:
	case HP_FIGHTER_SHIELD_SPECIAL_7:
	case HP_FIGHTER_SHIELD_SPECIAL_8:
	case HP_FIGHTER_SHIELD_SPECIAL_9:
	case HP_FIGHTER_SHIELD_SPECIAL_10:
		return 6;
	case HP_ELITE_SHIELD_GENERATOR:
	case HP_ELITE_SHIELD_SPECIAL_1:
	case HP_ELITE_SHIELD_SPECIAL_2:
	case HP_ELITE_SHIELD_SPECIAL_3:
	case HP_ELITE_SHIELD_SPECIAL_4:
	case HP_ELITE_SHIELD_SPECIAL_5:
	case HP_ELITE_SHIELD_SPECIAL_6:
	case HP_ELITE_SHIELD_SPECIAL_7:
	case HP_ELITE_SHIELD_SPECIAL_8:
	case HP_ELITE_SHIELD_SPECIAL_9:
	case HP_ELITE_SHIELD_SPECIAL_10:
		return 7;
	case HP_FREIGHTER_SHIELD_GENERATOR:
	case HP_FREIGHTER_SHIELD_SPECIAL_1:
	case HP_FREIGHTER_SHIELD_SPECIAL_2:
	case HP_FREIGHTER_SHIELD_SPECIAL_3:
	case HP_FREIGHTER_SHIELD_SPECIAL_4:
	case HP_FREIGHTER_SHIELD_SPECIAL_5:
	case HP_FREIGHTER_SHIELD_SPECIAL_6:
	case HP_FREIGHTER_SHIELD_SPECIAL_7:
	case HP_FREIGHTER_SHIELD_SPECIAL_8:
	case HP_FREIGHTER_SHIELD_SPECIAL_9:
	case HP_FREIGHTER_SHIELD_SPECIAL_10:
		return 8;
	case HP_THRUSTER:
		return 9;
	default:
		return 0;
	}
}

// The kind of a hardpoint type.
static int GetHardpointKind(int type)
{
	switch (type)
	{
	case HP_GUN:
	case HP_TORPEDO:
	case HP_MINE_DROPPER:
	case HP_COUNTERMEASURE_DROPPER:
	case HP_TURRET:
	case HP_GUN_SPECIAL_1:
	case HP_GUN_SPECIAL_2:
	case HP_GUN_SPECIAL_3:
	case HP_GUN_SPECIAL_4:
	case HP_GUN_SPECIAL_5:
	case HP_GUN_SPECIAL_6:
	case HP_GUN_SPECIAL_7:
	case HP_GUN_SPECIAL_8:
	case HP_GUN_SPECIAL_9:
	case HP_GUN_SPECIAL_10:
	case HP_TURRET_SPECIAL_1:
	case HP_TURRET_SPECIAL_2:
	case HP_TURRET_SPECIAL_3:
	case HP_TURRET_SPECIAL_4:
	case HP_TURRET_SPECIAL_5:
	case HP_TURRET_SPECIAL_6:
	case HP_TURRET_SPECIAL_7:
	case HP_TURRET_SPECIAL_8:
	case HP_TURRET_SPECIAL_9:
	case HP_TURRET_SPECIAL_10:
	case HP_TORPEDO_SPECIAL_2:
	case HP_TORPEDO_SPECIAL_1:
		return HARDPOINT_KIND_WEAPON;
	case HP_SHIELD_GENERATOR:
	case HP_FIGHTER_SHIELD_GENERATOR:
	case HP_ELITE_SHIELD_GENERATOR:
	case HP_FREIGHTER_SHIELD_GENERATOR:
	case HP_THRUSTER:
	case HP_FIGHTER_SHIELD_SPECIAL_1:
	case HP_FIGHTER_SHIELD_SPECIAL_2:
	case HP_FIGHTER_SHIELD_SPECIAL_3:
	case HP_FIGHTER_SHIELD_SPECIAL_4:
	case HP_FIGHTER_SHIELD_SPECIAL_5:
	case HP_FIGHTER_SHIELD_SPECIAL_6:
	case HP_FIGHTER_SHIELD_SPECIAL_7:
	case HP_FIGHTER_SHIELD_SPECIAL_8:
	case HP_FIGHTER_SHIELD_SPECIAL_9:
	case HP_FIGHTER_SHIELD_SPECIAL_10:
	case HP_ELITE_SHIELD_SPECIAL_1:
	case HP_ELITE_SHIELD_SPECIAL_2:
	case HP_ELITE_SHIELD_SPECIAL_3:
	case HP_ELITE_SHIELD_SPECIAL_4:
	case HP_ELITE_SHIELD_SPECIAL_5:
	case HP_ELITE_SHIELD_SPECIAL_6:
	case HP_ELITE_SHIELD_SPECIAL_7:
	case HP_ELITE_SHIELD_SPECIAL_8:
	case HP_ELITE_SHIELD_SPECIAL_9:
	case HP_ELITE_SHIELD_SPECIAL_10:
	case HP_FREIGHTER_SHIELD_SPECIAL_1:
	case HP_FREIGHTER_SHIELD_SPECIAL_2:
	case HP_FREIGHTER_SHIELD_SPECIAL_3:
	case HP_FREIGHTER_SHIELD_SPECIAL_4:
	case HP_FREIGHTER_SHIELD_SPECIAL_5:
	case HP_FREIGHTER_SHIELD_SPECIAL_6:
	case HP_FREIGHTER_SHIELD_SPECIAL_7:
	case HP_FREIGHTER_SHIELD_SPECIAL_8:
	case HP_FREIGHTER_SHIELD_SPECIAL_9:
	case HP_FREIGHTER_SHIELD_SPECIAL_10:
		return HARDPOINT_KIND_EQUIPMENT;
	default:
		return HARDPOINT_KIND_OTHER;
	}
}

// A colour's 0 - 1 floats as bytes (the low byte of the truncated value, as
// the shipped conversion stores it).
static void SetColor(RGBA& color, double r, double g, double b, double a)
{
	color.r = static_cast<BYTE>(static_cast<int>(r * 255.0));
	color.g = static_cast<BYTE>(static_cast<int>(g * 255.0));
	color.b = static_cast<BYTE>(static_cast<int>(b * 255.0));
	color.a = static_cast<BYTE>(static_cast<int>(a * 255.0));
}

ShipViewControl::ShipViewControl()
{
	models = nullptr;
	radius = 0.0f;
	hardpointKind = 2;
	reset();

	hardpointPos = viewSize = viewOffset = Vector(0.0f, 0.0f, 0.0f);
	orientation.set_identity();
	wireColor = colorLightBlueAlpha;
	rectColor = colorLightBlueAlpha;
	unknown4C4 = RGBA(195, 184, 32, 255);
	fovy = 25.0f;
	rotation = rotSpeed = Vector(0.0f, 0.0f, 0.0f);
	ambient = RGBA(0, 0, 0, 255);

	// A white key light and two dim blue fill lights.
	const Vector directions[3] = { Vector(1.0f, 1.0f, -1.0f), Vector(-0.965f, 0.259f, 0.965f), Vector(-1.0f, -1.0f, 1.0f) };
	const RGBA colors[3] = { RGBA(255, 255, 255, 255), RGBA(50, 70, 100, 255), RGBA(50, 70, 100, 255) };
	lightCount = 3;
	for (int i = 0; i < lightCount; i++)
	{
		lights[i] = new EngineLight(-1);
		lights[i]->set_type(EngineLight::DIRECTIONAL, false);
		Vector direction = directions[i];
		direction.normalize();
		lights[i]->set_direction(-direction);
		lights[i]->set_color(colors[i]);
		lights[i]->enable();
	}
	unknown55C = false;
}

void ShipViewControl::reset()
{
	hpType = 0;
	gun = nullptr;
	shield = nullptr;
	unknown4F4 = 0;
	unknown4F8 = 0;
	unknown4F0 = selected = instance = -1;
	unknown518_0 = false;
	unknown518_1 = false;
	showRect = false;
	showWireframe = false;
	unknown518_4 = false;
	unknown518_5 = false;
	unknown518_6 = false;
	unknown518_7 = false;
	lastMouse = Vector(0.0f, 0.0f, 0.0f);
	dragYpr = Vector(0.0f, 0.0f, 0.0f);
}

void ShipViewControl::release_icons()
{
	for (Object3D* icon : icons)
	{
		if (icon->get_instance() != -1)
			icon->release();
		delete icon;
	}
	icons.clear();
}

ShipViewControl::~ShipViewControl()
{
	release_icons();

	for (int i = 0; i < lightCount; i++)
		delete lights[i];

	delete models;
	models = nullptr;
	model.release();
}

// The parent's hardpoint the pane is placed at.
static void FindHardpoint(ShipViewControl* view, const char* name)
{
	view->hardpointTransform.set_identity();
	if (view->parent != nullptr)
	{
		WinControl* control = view->parent->as_control();
		if (control != nullptr)
		{
			control->get_hardpoint_transform(name, view->hardpointTransform);
			view->hardpointPos = view->hardpointTransform.translation;
		}
	}
}

bool ShipViewControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);

	Win3D::setup(parent, param);

	if (ini != nullptr)
	{
		while (ini->read_value())
		{
			if (ini->is_value("rot_speed"))
			{
				rotSpeed = ini->get_vector();
			}
			else if (ini->is_value("offset"))
			{
				viewOffset = ini->get_vector();
			}
			else if (ini->is_value("object_ypr"))
			{
				ypr = ini->get_vector();
				orientation.set_orientation(ypr.y, ypr.z, ypr.x);
			}
			else if (ini->is_value("viewSize"))
			{
				viewSize = ini->get_vector();
			}
			else if (ini->is_value("hardpoint"))
			{
				FindHardpoint(this, ini->get_value_string());
			}
			else if (ini->is_value("show_rect"))
			{
				showRect = ini->value_num(0) != 0;
			}
			else if (ini->is_value("show_wireframe"))
			{
				showWireframe = ini->value_num(0) != 0;
			}
			else if (ini->is_value("rect_color"))
			{
				SetColor(rectColor, ini->value_num(0), ini->value_num(1), ini->value_num(2), ini->value_num(3));
			}
			else if (ini->is_value("wire_color"))
			{
				SetColor(wireColor, ini->value_num(0), ini->value_num(1), ini->value_num(2), ini->value_num(3));
			}
		}
	}
	return true;
}

void ShipViewControl::init(const Vector& rotSpeed, const Vector& offset, const Vector& ypr, const Vector& viewSize,
	const char* hardpoint, bool showRect, bool showWireframe, const RGBA& rectColor, const RGBA& wireColor)
{
	this->rotSpeed = rotSpeed;
	viewOffset = offset;
	this->ypr = ypr;
	orientation.set_orientation(this->ypr.y, this->ypr.z, this->ypr.x);
	this->viewSize = viewSize;
	if (hardpoint != nullptr)
		FindHardpoint(this, hardpoint);
	this->showRect = showRect;
	this->showWireframe = showWireframe;
	this->rectColor = rectColor;
	this->wireColor = wireColor;
}

// The instance in the pane, through the control's camera under its lights;
// the depth of the pane is cleared first.
void ShipViewControl::draw()
{
	Win3D::draw();
	if (instance == -1)
		return;
	if (rect.x0 == 0 && rect.y0 == 0 && rect.x1 == 0 && rect.y1 == 0)
		return;

	EngineLight::disable_all();
	RGB color;
	color.r = ambient.r;
	color.g = ambient.g;
	color.b = ambient.b;
	EngineLight::set_ambient(color);
	ICamera* view = &camera;
	EngineLight::update_all(lights, lightCount, view, nullptr);

	camera.set_fovy(fovy);
	camera.set_pane(rect, true);
	int viewport[4];
	glGetIntegerv(GL_VIEWPORT, viewport);
	glViewportCamera(view, __FILE__, __LINE__);

	const ViewRect pane = *view->get_pane();
	RECT area;
	area.left = 0;
	area.top = 0;
	area.right = pane.x1 - pane.x0 - 1;
	area.bottom = pane.y1 - pane.y0 - 1;
	DALib::Pipeline->clear_buffers(RP_CLEAR_DEPTH_BIT, &area);
	glPerspectiveCamera(view);

	DALib::Pipeline->set_render_state(D3DRS_ZENABLE, TRUE);
	DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
	DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	DALib::Renderer->render_instance(view, instance, 1.0f, RF_DONT_CULL_FRUSTUM | RF_DONT_CULL_FACES, nullptr, nullptr);
	glDisable(GL_DEPTH_TEST);
	DALib::Pipeline->set_render_state(D3DRS_ZENABLE, FALSE);
	DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
	DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
	glDisable(GL_DEPTH_TEST);

	glCamera(&interfaceCamera);
	glViewport(viewport[0], viewport[1], viewport[2], viewport[3], __FILE__, __LINE__);

	RGB white;
	white.r = 255;
	white.g = 255;
	white.b = 255;
	EngineLight::disable_all();
	EngineLight::set_ambient(white);
}

bool ShipViewControl::on_mouse_button(const WinEvent* event)
{
	return WinControl::on_mouse_button(event);
}

bool ShipViewControl::can_place_at(const Vector& position)
{
	update_rect(position, false);
	const int screenWidth = interfaceCamera.pane.x1 - interfaceCamera.pane.x0 + 1;
	const int screenHeight = interfaceCamera.pane.y1 - interfaceCamera.pane.y0 + 1;
	return rect.x0 > 0 && rect.x1 < screenWidth && rect.y0 > 0 && rect.y1 < screenHeight;
}

// For a model without equipment models: the axis of the archetype's box that
// is longer than both others together (false: none).
bool ShipViewControl::get_long_axis(Vector& axis)
{
	if (model.instance == -1 || models != nullptr)
		return false;
	const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(model.instance);
	if (archetype == -1)
		return false;

	float box[6] = { 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f };
	DALib::Renderer->get_archetype_bounding_box(archetype, 1.0f, box);
	DALib::Engine->release_archetype(archetype);
	const float dx = box[0] - box[1];
	const float dy = box[2] - box[3];
	const float dz = box[4] - box[5];
	if (dx > dy && dx > dz && (dz + dy) / (dz + dy + dx) < 0.5f)
		axis.x = 1.0f;
	else if (dy > dx && dy > dz && (dz + dx) / (dz + dy + dx) < 0.5f)
		axis.y = 1.0f;
	else if (dz > dx && dz > dy && (dy + dx) / (dz + dy + dx) < 0.5f)
		axis.z = 1.0f;
	else
		return false;
	return true;
}

// The model turned at its speed (about the yaw, pitch and roll of object_ypr;
// a model with a long axis is kept turning about the centre of its bounding
// sphere), else the model keeps object_ypr; the pane at the window's
// position.
void ShipViewControl::update()
{
	if (model.is_valid())
	{
		if (!rotSpeed.equal(Vector(0.0f, 0.0f, 0.0f), 0.0f))
		{
			rotation += rotSpeed * static_cast<float>(Timing_GetDelta());

			Matrix m;
			m.set_orientation(rotation.y + ypr.y, rotation.z + ypr.z, ypr.x + rotation.x);
			model.set_orientation(m);
			model.update();

			Vector axis(0.0f, 0.0f, 0.0f);
			if (get_long_axis(axis))
			{
				float r;
				Vector c;
				DALib::Engine->get_instance_bounding_sphere(instance, 0, &r, &c);
				const Vector turned = Transform(m, c).rotate_translate(axis * r);
				const Vector half = (turned - c) * 0.5f;
				DALib::Engine->set_transform(model.instance, Transform(m, half));
				DALib::Engine->update_instance(model.instance, 0, 0);
			}
		}
		else
		{
			model.set_orientation(orientation);
			model.update();
		}
	}
	update_rect(transform.translation, true);
}

bool ShipViewControl::hit_test(const Vector& mouse)
{
	Vector screen;
	interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, mouse * 1000.0f);
	return rect.x0 < screen.x && rect.x1 > screen.x && rect.y0 < screen.y && rect.y1 > screen.y;
}

// The mouse's place in the pane gives two angles (180 to 0 across, -90 to
// -270 down); their change since the last call is added to the model's
// angles.
void ShipViewControl::drag(bool start)
{
	Vector screen;
	interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, Win3D_GetMousePosition() * 1000.0f);
	if (!(screen.x > rect.x0 && rect.x1 > screen.x && screen.y > rect.y0 && rect.y1 > screen.y))
		return;

	const float halfWidth = (rect.x1 - rect.x0) * 0.5f;
	const float halfHeight = (rect.y1 - rect.y0) * 0.5f;
	const float across = (rect.x0 + halfWidth - screen.x) / fabsf(halfWidth);
	const float down = (rect.y0 + halfHeight - screen.y) / fabsf(halfHeight);
	const Vector angles(180.0f - across * 90.0f, -90.0f - down * 90.0f, 0.0f);
	if (start)
	{
		lastMouse = angles;
		return;
	}

	Vector delta = angles - lastMouse;
	if (dragYpr.y > 180.0f || dragYpr.y < -180.0f)
		delta.x = -delta.x;
	dragYpr += delta;
	lastMouse = angles;
	while (dragYpr.x < -360.0f)
		dragYpr.x += 360.0f;
	while (dragYpr.y < -360.0f)
		dragYpr.y += 360.0f;
	while (dragYpr.x > 360.0f)
		dragYpr.x -= 360.0f;
	while (dragYpr.y > 360.0f)
		dragYpr.y -= 360.0f;

	ypr = dragYpr;
	orientation.set_orientation(ypr.y, ypr.z, ypr.x);
}

void ShipViewControl::set_drag_ypr(const Vector& ypr)
{
	dragYpr = ypr;
}

// The external equipment that has a hardpoint on the ship gets its models,
// and every hardpoint a mount point model.
void ShipViewControl::set_equipment(const EquipDescList* list)
{
	if (models != nullptr)
	{
		models->release();
		delete models;
		models = nullptr;
	}
	if (list == nullptr)
		return;

	equipment.equip.clear();
	equipment = *list;
	models = new ShipEquipmentModels;
	models->load(instance);

	HardpointSummary* summary = models->hardpoints;
	for (auto it = equipment.equip.begin(); it != equipment.equip.end();)
	{
		if (it->is_internal() || summary->find_name(it->get_hardpoint().get_string()) == -1)
			it = equipment.equip.erase(it);
		else
			++it;
	}
	models->attach(&equipment);
	release_icons();

	icons.reserve(models->count);
	for (int i = 0; i < models->count; i++)
	{
		Object3D* icon = new Object3D;
		icon->load(MOUNT_POINT_MODEL, nullptr, true);
		icons.push_back(icon);
	}
}

// The instance's box in its own frame gives the centre and the size the
// camera is placed by.
void ShipViewControl::set_instance(INSTANCE_INDEX instance, bool fixed)
{
	if (instance == -1)
	{
		this->instance = -1;
		if (model.is_valid())
			model.release();
		return;
	}

	this->instance = instance;
	InstanceBox box;
	box.set(instance, DALib::Engine->get_transform(instance), true);
	box.get_sphere(center);
	const float width = box.get_max().x - box.get_min().x;
	const float depth = box.get_max().z - box.get_min().z;
	radius = (width > depth ? width : depth) * 0.5f;
	float size;
	Vector sphereCenter;
	DALib::Engine->get_instance_bounding_sphere(instance, 0, &size, &sphereCenter);
	radius += sphereCenter.magnitude();
	if (fixed)
		radius = 14.0f;
	place_camera(1);
	rect.x0 = rect.y0 = rect.x1 = rect.y1 = 0;
}

// The camera at the instance's centre, moved back along its z axis by the
// distance that shows the instance's size (1: looking down on the instance).
void ShipViewControl::place_camera(int mode)
{
	if (instance == -1)
		return;

	const float scale = static_cast<float>(1.0 / tan(fovy * PI / 180.0));
	float distance;
	if (radius < 1.0f)
		distance = radius * 2.0f;
	else
		distance = scale * radius < 2.0 ? 2.0f : scale * radius;

	if (mode == 1)
	{
		Transform t = DALib::Engine->get_transform(instance);
		t.x_rotate_right(-PI / 2);
		const Vector position = DALib::Engine->get_transform(instance).rotate_translate(center);
		t.translation = position + t.get_k() * distance;
		camera.set_transform(t);
	}
	else if (mode == 0)
	{
		Transform t = DALib::Engine->get_transform(instance);
		const Vector position = t.rotate_translate(center);
		t.translation = position + t.get_k() * distance;
		camera.set_transform(t);
	}
}

// The model's centre is moved to the origin.
bool ShipViewControl::load(const char* file, const char* materials, bool fixed, bool damaged)
{
	if (file != nullptr && *file)
	{
		model.release();
		model.load(file, materials, false);
		if (damaged)
			ShipObject_ApplyDamage(model.instance);

		set_instance(model.instance, fixed);
		float r;
		Vector c;
		DALib::Engine->get_instance_bounding_sphere(instance, 0, &r, &c);
		const Transform world = DALib::Engine->get_transform(instance);
		const Matrix m = world;
		Transform t;
		t.translation = (c - world.translation) * m;
		DALib::Engine->set_transform(model.instance, t);
		DALib::Engine->update_instance(model.instance, 0, 0);
	}
	return instance != -1;
}

// The archetype's material libraries are held while the model loads.
bool ShipViewControl::set_ship(const unsigned int& archID, bool fixed, bool damaged)
{
	set_equipment(nullptr);
	shipID.id = archID;
	Archetype::Ship* ship = Archetype::GetShip(shipID.id);
	MaterialLibEntry* libs[4];
	const int count = MaterialLib_LoadList(&static_cast<Archetype::CliRoot*>(ship->cliObj)->materialLibs, libs, 4);
	load(ship->archName.get_string(), nullptr, fixed, damaged);
	for (int i = 0; i < count; i++)
		MaterialLib_Release(&libs[i]);
	return true;
}

// The size is the instance's bounding sphere's radius or the width of its
// archetype's box, whichever is smaller.
void ShipViewControl::select(INSTANCE_INDEX instance, bool unknown, unsigned int archID)
{
	if (instance == -1)
		return;

	selected = instance;
	unknown518_4 = unknown;
	float r;
	Vector c;
	DALib::Engine->get_instance_bounding_sphere(instance, 0, &r, &c);
	selectedRadius = selectedSize = r;

	const ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);
	if (archetype != -1)
	{
		float box[6] = { 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f };
		DALib::Renderer->get_archetype_bounding_box(archetype, 1.0f, box);
		const float width = box[0] - box[1];
		selectedSize = r < width ? r : width;
		DALib::Engine->release_archetype(archetype);
	}
}

// No selection either.
void ShipViewControl::set_type(int type, Archetype::Gun* gun, Archetype::ShieldGenerator* shield, bool unknown)
{
	hpType = type;
	this->gun = gun;
	this->shield = shield;
	selected = -1;
	unknown518_5 = unknown;
	unknown518_4 = false;
}

void ShipViewControl::set_type(const EquipDesc* item, bool unknown)
{
	Archetype::Gun* gun = nullptr;
	Archetype::ShieldGenerator* shield = nullptr;
	const int type = GetEquipmentHardpointType(item->get_arch_id(), gun, shield);
	set_type(type, gun, shield, unknown);
}

void ShipViewControl::set_type(unsigned int good, bool unknown)
{
	Archetype::Gun* gun = nullptr;
	Archetype::ShieldGenerator* shield = nullptr;
	const int type = good != 0 ? GetGoodHardpointType(good, gun, shield) : 0;
	set_type(type, gun, shield, unknown);
}

const char* ShipViewControl::find_hardpoint(INSTANCE_INDEX instance)
{
	if (instance != -1 && models != nullptr)
	{
		for (int i = 0; i < models->count; i++)
		{
			if (models->get_instance(i) == instance && models->hardpoints != nullptr)
				return models->hardpoints->get_name(i);
		}
	}
	return nullptr;
}

INSTANCE_INDEX ShipViewControl::find_instance(const char* hardpoint)
{
	if (models != nullptr)
	{
		HardpointSummary* summary = models->hardpoints;
		for (int i = 0; summary != nullptr && i < summary->get_count(); i++)
		{
			if (_stricmp(summary->get_name(i), hardpoint) == 0)
				return models->get_instance(i);
		}
	}
	return -1;
}

const char* ShipViewControl::find_free_hardpoint(const EquipDesc* item, bool any)
{
	if (item == nullptr)
		return nullptr;
	return find_free_hardpoint(Arch2Good(item->archID), any);
}

// Whether one of the hardpoint types the equipment fits is the type.
template <class Arch>
static bool FitsType(const Arch* arch, int type)
{
	const int count = arch->get_number_of_hp_types();
	for (int i = 0; i < count; i++)
	{
		if (type == arch->get_hp_type_by_index(i))
			return true;
	}
	return false;
}

// One of the ship's hardpoints of the equipment's type (or of a type the gun
// or shield fits) that has no model (any: the first one, mounted or not). Of
// several free hardpoints a gun fits, the first in list_hardpoints' list is
// taken.
const char* ShipViewControl::find_free_hardpoint(unsigned int good, bool any)
{
	if (models == nullptr || good == 0)
		return nullptr;

	std::vector<const char*> found;
	Archetype::Gun* gun = nullptr;
	Archetype::ShieldGenerator* shield = nullptr;
	const int type = GetGoodHardpointType(good, gun, shield);

	Archetype::Ship* ship = Archetype::GetShipByName(shipID);
	HardpointSummary* summary = models->hardpoints;
	for (const Archetype::Ship::HpType& hp : ship->hpTypes)
	{
		const bool gunFits = type == HP_GUN && gun != nullptr && FitsType(gun, hp.type);
		const bool shieldFits = shield != nullptr && IsShieldGeneratorType(type) && FitsType(shield, hp.type);
		if (hp.type != type && !gunFits && !shieldFits)
			continue;

		for (const CacheString& name : hp.hardpoints)
		{
			for (int h = 0; summary != nullptr && h < summary->get_count(); h++)
			{
				const char* hardpoint = summary->get_name(h);
				if (hardpoint != nullptr && _stricmp(hardpoint, name.get_string()) == 0)
				{
					if (any)
						return hardpoint;
					if (models->get_instance(h) == -1)
					{
						if (!gunFits)
							return hardpoint;
						found.push_back(hardpoint);
					}
				}
			}
		}
		if (!gunFits && !shieldFits)
			break;
	}

	if (found.empty())
		return nullptr;
	if (found.size() == 1)
		return found[0];

	size_t best = 0;
	int bestIndex = 9999;
	const int listed = get_hardpoint_count();
	for (size_t i = 0; i < found.size(); i++)
	{
		for (int j = 0; j < listed; j++)
		{
			if (_stricmp(get_hardpoint(j)->name.c_str(), found[i]) == 0)
			{
				if (j < bestIndex)
				{
					bestIndex = j;
					best = i;
				}
				break;
			}
		}
	}
	return found[best];
}

// The box position -/+ viewSize (at the parent's hardpoint, plus the offset)
// through the interface camera; none if a corner is off the screen's top or
// left.
void ShipViewControl::update_rect(const Vector& position, bool camera)
{
	const Vector at = hardpointPos + viewOffset + position;
	Vector screen(0.0f, 0.0f, 0.0f);
	interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, at - viewSize);
	rect.x0 = static_cast<S32>(screen.x);
	rect.y0 = static_cast<S32>(screen.y);
	interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, at + viewSize);
	rect.x1 = static_cast<S32>(screen.x);
	rect.y1 = static_cast<S32>(screen.y);

	if (rect.x0 < 0 || rect.y0 < 0 || rect.x1 < 0 || rect.y1 < 0)
	{
		rect.x0 = rect.y0 = rect.x1 = rect.y1 = 0;
		return;
	}
	if (camera)
	{
		this->camera.set_pane(rect, true);
		this->camera.set_clip(0.1f, 10000.0f);
	}
}

int ShipViewControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case SHIPVIEW_SET_HARDPOINT_KIND:
		hardpointKind = static_cast<int>(arg1);
		return 0;
	case WIN_SET_RENDER_FLAGS:
		showWireframe = LOWORD(arg1) != 0;
		return 0;
	default:
		return WinControl::handle_message(message, arg1, arg2);
	}
}

bool ShipViewControl::has_type(int type)
{
	return std::find(types.begin(), types.end(), type) != types.end();
}

// The types of the ship archetype's hp_type lines that name the hardpoint.
void ShipViewControl::get_types(const char* hardpoint)
{
	types.clear();
	if (hardpoint == nullptr || shipID.IsEmpty())
		return;

	Archetype::Ship* ship = Archetype::GetShipByName(shipID);
	for (const Archetype::Ship::HpType& hp : ship->hpTypes)
	{
		for (const CacheString& name : hp.hardpoints)
		{
			if (_stricmp(hardpoint, name.get_string()) == 0)
				types.push_back(hp.type);
		}
	}
}

bool ShipViewControl::has_kind(int kind)
{
	for (HpAttachmentType type : types)
	{
		if (GetHardpointKind(type) == kind)
			return true;
	}
	return false;
}

void ShipViewControl::set_view_size(const Vector& size)
{
	viewSize = size;
}

void ShipViewControl::set_rot_speed(const Vector& speed)
{
	rotSpeed = speed;
}

void ShipViewControl::set_ypr(const Vector& ypr)
{
	this->ypr = ypr;
	orientation.set_orientation(this->ypr.y, this->ypr.z, this->ypr.x);
}

void ShipViewControl::set_hardpoint_pos(const Vector& pos)
{
	hardpointPos = pos;
}

void ShipViewControl::set_show_rect(bool show)
{
	showRect = show;
}

void ShipViewControl::set_show_wireframe(bool show)
{
	showWireframe = show;
}

void ShipViewControl::set_rect_color(const float* color)
{
	SetColor(rectColor, color[0], color[1], color[2], color[3]);
}

void ShipViewControl::set_wire_color(const float* color)
{
	SetColor(wireColor, color[0], color[1], color[2], color[3]);
}

// The ship's hardpoints that take typed equipment, each with the name of its
// best type (the largest of its types that the table names), ordered by the
// type's place in the table, then by name.
void ShipViewControl::list_hardpoints()
{
	hardpoints.clear();
	if (models == nullptr)
		return;

	HardpointSummary* summary = models->hardpoints;
	std::vector<ShipViewHardpoint> list;
	for (int i = 0; summary != nullptr && i < summary->get_count(); i++)
	{
		const char* name = summary->get_name(i);
		get_types(name);
		if (types.empty())
			continue;

		int best = -1;
		int bestType = 0;
		for (int j = 0; j < GetHardpointTypeCount(); j++)
		{
			const int type = hardpointTypes[j].type;
			for (HpAttachmentType allowed : types)
			{
				if (type == allowed && type > bestType)
				{
					bestType = type;
					best = j;
				}
			}
		}
		if (best >= 0)
		{
			list.push_back(ShipViewHardpoint(hardpointTypes[best].ids, name, GetHardpointKind(bestType),
				GetHardpointGroup(bestType), best));
		}
	}

	// Sorted last first (stable), then taken from the end: entries of the same
	// place and name come out in the reverse of their order, as shipped.
	std::stable_sort(list.begin(), list.end(), [](const ShipViewHardpoint& a, const ShipViewHardpoint& b)
	{
		return b.order < a.order || (b.order == a.order && _stricmp(b.name.c_str(), a.name.c_str()) < 0);
	});
	for (auto it = list.rbegin(); it != list.rend(); ++it)
		hardpoints.push_back(ShipViewHardpoint(it->ids, it->name, it->kind, it->group));
}

int ShipViewControl::get_hardpoint_count()
{
	return hardpoints.size();
}

ShipViewHardpoint* ShipViewControl::get_hardpoint(int index)
{
	if (index < 0 || index >= static_cast<int>(hardpoints.size()))
		return nullptr;
	return &hardpoints[index];
}
