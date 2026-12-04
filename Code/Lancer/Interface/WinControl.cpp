#include <math.h>
#include <string.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <EngBase/IHardpoint.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "Interface/ButtonControl.h"
#include "Interface/CargoBarControl.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/ScrollControl.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/UIWin.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/ToolTip.h"

/*
 * Interface/WinControl.cpp
 *
 * The interface's control window: a window with a model, a mouse area and a
 * tool tip, hung on a hardpoint of its parent's model; the base of the
 * interface's controls, which its create functions make as its children.
 */

static WINFACTORY<WinControl> factory("WinControl");

WinControl::WinControl()
{
	offset = Vector(0.0f, 0.0f, 0.0f);
	size = WinSize(0.0f, 0.0f, 0.0f);
	hasCapture = false;
	zEnable = false;
	toolTip = 0;
	userData1 = 0;
	userData2 = 0;
	attached = true;
	mouseAreaUnrotated = true;
	mouseAreaOffset = Vector(0.0f, 0.0f, 0.0f);
	position = Vector(0.0f, 0.0f, 10000.0f);
	hardpointFound = false;
	modelFile[0] = 0;
	hardpoint[0] = 0;
	unknown2D2 = false;
}

// The mouse given up, the model and the children gone (what release_mouse
// and on_close do, without calling through the vtable from the destructor).
WinControl::~WinControl()
{
	if (hasCapture)
	{
		hasCapture = false;
		Win3D_ReleaseCapture(this);
	}

	object.release();
	while (child != nullptr)
	{
		Win3D* window = child;
		window->on_close();
		delete window;
	}
	Win3D::on_close();
}

void WinControl::on_close()
{
	object.release();
	while (child != nullptr)
	{
		Win3D* window = child;
		window->on_close();
		delete window;
	}
	Win3D::on_close();
}

void WinControl::set_model(const char* file, const char* materials)
{
	if (object.instance != -1 && _stricmp(modelFile, file) == 0)
		return;

	strcpy(modelFile, file);
	object.release();
	if (*file != 0)
		object.load(file, materials, false);
	if (object.instance != -1)
	{
		DALib::Engine->set_transform(object.instance, Transform(offset + transform.translation));
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
	update_hardpoint();
}

void WinControl::post_draw()
{
}

bool WinControl::has_name(const char* name)
{
	return strcmp(this->name, name) == 0;
}

void WinControl::read_ini(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false) || !ini.find_header("BaseFrame") || !ini.is_header("BaseFrame"))
		return;

	// "behavior" and "subcontrol" are known and not used.
	while (ini.read_value())
	{
		if (ini.is_value("mesh"))
		{
			set_model(ini.get_value_string(), nullptr);
		}
		else if (ini.is_value("offset"))
		{
			offset = ini.get_vector();
			if (object.is_valid())
			{
				DALib::Engine->set_position(object.get_instance(), offset + transform.translation);
				DALib::Engine->update_instance(object.get_instance(), 0, 0);
			}
		}
		else if (ini.is_value("mouse_size"))
		{
			size = ini.get_vector();
		}
		else if (ini.is_value("no_z_enable"))
		{
			zEnable = ini.value_num(0) != 0;
		}
		else if (ini.is_value("z_order"))
		{
			zOrder = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("tooltip"))
		{
			toolTip = static_cast<int>(ini.value_num(0));
		}
	}

	// Every further section is a child window; its factory's set-up reads the
	// rest of the section.
	while (ini.read_header())
	{
		char name[256];
		strcpy(name, ini.get_header_ptr());
		while (ini.read_value())
		{
			if (ini.is_value("class_name"))
			{
				Win3D_CreateWindow(name, ini.get_value_string(), this, reinterpret_cast<MsgArg>(&ini));
				break;
			}
		}
	}
}

void WinControl::write_ini(FILE* file)
{
}

void WinControl::unknown78(unsigned int unknown)
{
}

void WinControl::set_offset(const Vector& offset)
{
	Vector delta = offset - this->offset;
	this->offset = offset;
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		WinControl* control = window->as_control();
		if (control != nullptr)
			control->move_hardpoint(delta);
	}

	move_to(parent != nullptr ? parent->transform.translation : transform.translation);
}

void WinControl::capture_mouse()
{
	if (!hasCapture)
	{
		hasCapture = true;
		Win3D_SetCapture(this);
	}
}

void WinControl::release_mouse()
{
	if (hasCapture)
	{
		hasCapture = false;
		Win3D_ReleaseCapture(this);
	}
}

bool WinControl::hit_test(const Vector& mouse)
{
	Transform t;
	if (object.is_valid())
		t = DALib::Engine->get_transform(object.instance);
	else
		t.translation = transform.translation + offset;
	t.translation += mouseAreaOffset;
	if (mouseAreaUnrotated)
		t.Matrix::set_identity();

	bool hit = size.hit(t, mouse);
	if (hit)
	{
		if (parent != nullptr)
		{
			WinControl* control = parent->as_control();
			if (control != nullptr)
			{
				control->handle_message(WIN_MOUSE_OVER, reinterpret_cast<MsgArg>(as_control()), 0);
				if (toolTip == 0 ||
					control->handle_message(WIN_HANDLES_TOOLTIP, reinterpret_cast<MsgArg>(as_control()), 0))
				{
					return hit;
				}
			}
		}
		if (toolTip != 0 && active && visible)
			show_tool_tip();
	}
	return hit;
}

void WinControl::show_tool_tip()
{
	ToolTipInfo tip;
	tip.id = static_cast<int>(reinterpret_cast<intptr_t>(this));
	tip.ids = toolTip;
	ToolTip_Request(tip);
}

bool WinControl::on_mouse_button(const WinEvent* event)
{
	if (hasCapture && event->key == KEY_BUTTON0)
		return true;
	return hit_test(Win3D_GetMousePosition());
}

void WinControl::draw_model()
{
	if (GetConfigOption(CONFIG_DRAW_STATIC_CONTROLS) && object.is_valid())
	{
		glDisable(GL_DEPTH_TEST);
		object.set_color(colorLightBlueAlpha);
		object.draw(&interfaceCamera, false, 1.0f, 0);
		glDisable(GL_DEPTH_TEST);
	}
}

void WinControl::draw()
{
	draw_model();
	Win3D::draw();
	post_draw();
}

bool WinControl::handle_command(int command, MsgArg arg1, MsgArg arg2)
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
		hide();
		return true;
	}
	return false;
}

void WinControl::move_to(const Vector& position)
{
	transform.translation = position;
	if (object.instance != -1)
	{
		Vector at = attached ? transform.translation + offset : transform.translation;
		DALib::Engine->set_position(object.instance, at);
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
	for (Win3D* window = child; window != nullptr; window = window->next)
		window->move_to(transform.translation);
}

void WinControl::turn_to(const Matrix& orientation)
{
	static_cast<Matrix&>(transform) = orientation;
	if (object.is_valid())
	{
		DALib::Engine->set_orientation(object.instance, orientation);
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
	for (Win3D* window = child; window != nullptr; window = window->next)
		window->turn_to(orientation);
}

void WinControl::update_hardpoint()
{
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		WinControl* control = window->as_control();
		if (control != nullptr)
			control->update_hardpoint();
	}

	if (parent != nullptr)
	{
		hardpointTransform.set_identity();
		WinControl* control = parent->as_control();
		if (control != nullptr)
			hardpointFound = control->get_hardpoint_transform(hardpoint, hardpointTransform);
		parent->move_to(parent->transform.translation);
	}
}

// The archetype's reference is given back before the hardpoint is looked up
// with it (the instance keeps the archetype).
bool WinControl::get_hardpoint_transform(const char* hardpoint, Transform& transform)
{
	if (object.is_valid())
	{
		ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(object.instance);
		DALib::Engine->release_archetype(archetype);
		HardpointInfo info;
		if (DALib::Hardpoint->retrieve_hardpoint_info(archetype, PartName(hardpoint), info))
		{
			transform = Transform(info.orientation, info.point);
			transform.translation += offset;
			return true;
		}
	}
	transform.set_identity();
	transform.translation += offset;
	return false;
}

WinControl* WinControl::find_child(const char* name)
{
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		if (strcmp(window->name, name) == 0)
			return window->as_control();
	}
	return nullptr;
}

void WinControl::set_hidden(bool hidden)
{
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		WinControl* control = window->as_control();
		if (control != nullptr)
			control->handle_message(WIN_HIDE, hidden, 0);
	}

	if (hidden)
		hide();
	else
		show();
}

ButtonControl* WinControl::create_button_control(const char* name, const char* model, const char* mesh2,
	const char* sound, const char* eventName, const Vector& offset, const char* hardpoint, const Vector& size,
	bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2, int event)
{
	ButtonControl* control = static_cast<ButtonControl*>(Win3D_CreateWindow(name, "ButtonControl", this, 0));
	if (control != nullptr)
	{
		control->init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
			noColorChange, zEnable, toolTip, toolTip2, event);
	}
	return control;
}

WireButtonControl* WinControl::create_button(const char* name, const char* sound, const Vector& position,
	const Vector& size, bool white, bool zEnable, int toolTip, int command, int sides)
{
	WireButtonControl* control =
		static_cast<WireButtonControl*>(Win3D_CreateWindow(name, "WireButtonControl", this, 0));
	if (control != nullptr)
		control->init(sound, position, size, white, zEnable, toolTip, command, sides);
	return control;
}

WireStaticControl* WinControl::create_wire_static(const char* name, const Vector& position, const Vector& size,
	bool white, bool zEnable, int toolTip, int sides)
{
	WireStaticControl* control =
		static_cast<WireStaticControl*>(Win3D_CreateWindow(name, "WireStaticControl", this, 0));
	if (control != nullptr)
		control->init(position, size, white, zEnable, toolTip, sides);
	return control;
}

StaticControl* WinControl::create_static(const char* name, const char* model, const Vector& position,
	const char* hardpoint, const Vector& size, bool zEnable, bool zclear, bool noMeshRender, bool noWireRender,
	bool noColoring, bool renderToWindow, bool noClearRender, int forceRadius, int rotationSpeed,
	bool enableRotation, const Vector& start)
{
	StaticControl* control = static_cast<StaticControl*>(Win3D_CreateWindow(name, "StaticControl", this, 0));
	if (control != nullptr)
	{
		control->init(model, position, hardpoint, size, zEnable, zclear, noMeshRender, noWireRender, noColoring,
			renderToWindow, noClearRender, forceRadius, rotationSpeed, enableRotation, start);
	}
	return control;
}

TextControl* WinControl::create_text(const char* name, const char* font, const Vector& position,
	const char* hardpoint, float width, float height, float unused, int ids, int justification, int toolTip,
	bool topLeft)
{
	TextControl* control = static_cast<TextControl*>(Win3D_CreateWindow(name, "TextControl", this, 0));
	if (control != nullptr)
		control->init(font, position, hardpoint, width, height, unused, ids, justification, toolTip, topLeft);
	return control;
}

TextControl* WinControl::create_edit(const char* name, const char* font, const Vector& position,
	const char* hardpoint, float width, float height, float unused, int ids, int justification, int toolTip)
{
	TextControl* control = static_cast<TextControl*>(Win3D_CreateWindow(name, "EditControl", this, 0));
	if (control != nullptr)
		control->init(font, position, hardpoint, width, height, unused, ids, justification, toolTip, false);
	return control;
}

ScrollControl* WinControl::create_scroll_control(const char* name, const char* backMesh, const Vector& backOffset,
	const char* backHp, const Vector& backMouse, bool backNoMeshRender, const char* nextbMesh,
	const Vector& nextbOffset, const char* nextbHp, const Vector& nextbMouse, bool nextbNoMeshRender,
	const char* prevbMesh, const Vector& prevbOffset, const char* prevbHp, const Vector& prevbMouse,
	bool prevbNoMeshRender, const char* thumbMesh, const Vector& thumbOffset0, const Vector& thumbOffset1,
	const char* thumbHp0, const char* thumbHp1, const Vector& thumbMouse, bool thumbNoMeshRender, int minRange,
	int maxRange, int pageSize, bool sliderBehavior, bool zEnable)
{
	ScrollControl* control = static_cast<ScrollControl*>(Win3D_CreateWindow(name, "ScrollControl", this, 0));
	if (control != nullptr)
	{
		control->init(backMesh, backOffset, backHp, backMouse, backNoMeshRender, nextbMesh, nextbOffset, nextbHp,
			nextbMouse, nextbNoMeshRender, prevbMesh, prevbOffset, prevbHp, prevbMouse, prevbNoMeshRender,
			thumbMesh, thumbOffset0, thumbOffset1, thumbHp0, thumbHp1, thumbMouse, thumbNoMeshRender, minRange,
			maxRange, pageSize, sliderBehavior, zEnable);
	}
	return control;
}

ToggleButtonControl* WinControl::create_toggle_button(const char* name, const char* model, const char* mesh2,
	const char* sound, const char* eventName, const Vector& offset, const char* hardpoint, const Vector& size,
	bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2)
{
	ToggleButtonControl* control =
		static_cast<ToggleButtonControl*>(Win3D_CreateWindow(name, "ToggleButtonControl", this, 0));
	if (control != nullptr)
	{
		control->init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
			noColorChange, zEnable, toolTip, toolTip2);
	}
	return control;
}

ShipViewControl* WinControl::create_ship_view(const char* name, const Vector& rotSpeed, const Vector& offset,
	const Vector& ypr, const Vector& viewSize, const char* hardpoint, bool showRect, bool showWireframe,
	const RGBA& rectColor, const RGBA& wireColor)
{
	ShipViewControl* control = static_cast<ShipViewControl*>(Win3D_CreateWindow(name, "ShipViewControl", this, 0));
	if (control != nullptr)
		control->init(rotSpeed, offset, ypr, viewSize, hardpoint, showRect, showWireframe, rectColor, wireColor);
	return control;
}

CargoBarControl* WinControl::create_cargobar(const char* name, const char* model, const Vector& offset,
	const char* hardpointName, const Vector& mouseSize, bool horizontal, int labelIds, RGBA color, RGBA highlight)
{
	CargoBarControl* control = static_cast<CargoBarControl*>(Win3D_CreateWindow(name, "CargoBarControl", this, 0));
	if (control != nullptr)
		control->init(model, offset, hardpointName, mouseSize, horizontal, labelIds, color, highlight);
	return control;
}

RichTextWin* WinControl::create_rich_text(const char* name, float width, float height, const Vector& position,
	bool autoScrollBar)
{
	RichTextWin* window = static_cast<RichTextWin*>(Win3D_CreateWindow(name, "RichTextWin", this, 0));
	if (window != nullptr)
	{
		window->set_size(width, height);
		window->set_position(position);
		window->set_auto_scroll_bar(autoScrollBar);
	}
	return window;
}

bool WinSize::hit(const Transform& transform, const Vector& mouse) const
{
	if (x == 0.0f && y == 0.0f && z == 0.0f)
		return false;

	// The camera (the origin of the mouse's direction) and the mouse in the
	// box's space; the line between them against the box's three planes.
	Vector origin = -transform.translation;
	Vector at = transform.inverse_rotate_translate(mouse);
	Vector dir = at - origin;
	if (dir.x != 0.0f)
	{
		float t = -(origin.x / dir.x);
		if (t > 0.0f)
		{
			Vector p = dir * t + origin;
			if (fabsf(p.y) < y && fabsf(p.z) < z)
				return true;
		}
	}
	if (dir.y != 0.0f)
	{
		float t = -(origin.y / dir.y);
		if (t > 0.0f)
		{
			Vector p = dir * t + origin;
			if (fabsf(p.x) < x && fabsf(p.z) < z)
				return true;
		}
	}
	if (dir.z != 0.0f)
	{
		float t = -(origin.z / dir.z);
		if (t > 0.0f)
		{
			Vector p = dir * t + origin;
			if (fabsf(p.y) < y && fabsf(p.x) < x)
				return true;
		}
	}
	return false;
}

bool WinSize::set(const Object3D* model)
{
	float box[6];
	if (!model->get_bounding_box(box))
		return false;

	x = box[0];
	y = box[2];
	z = 0.0f;
	return true;
}

void WinControl::move_hardpoint(const Vector& delta)
{
	hardpointTransform.translation += delta;
}

int WinControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_HIDE:
		if (arg1 == 1)
			hide();
		else
			show();
		return 1;

	case WIN_DISABLE:
		active = arg1 == 0;
		return 1;

	case WIN_SET_POSITION:
		move_to(*reinterpret_cast<const Vector*>(arg1));
		return 1;

	case WIN_SET_OFFSET:
		offset = *reinterpret_cast<const Vector*>(arg1);
		if (object.instance != -1)
		{
			Vector at = attached ? offset + transform.translation : transform.translation;
			DALib::Engine->set_position(object.instance, at);
			DALib::Engine->update_instance(object.instance, 0, 0);
		}
		return 0;

	case WIN_GET_OFFSET:
		*reinterpret_cast<Vector*>(arg1) = offset;
		return 0;

	case WIN_SET_ORIENTATION:
		if (object.instance != -1)
		{
			Transform t(*reinterpret_cast<const Matrix*>(arg1), transform.translation + offset);
			DALib::Engine->set_transform(object.instance, t);
			DALib::Engine->update_instance(object.instance, 0, 0);
		}
		return 1;

	case WIN_SET_TOOLTIP:
		toolTip = static_cast<int>(arg1);
		return 1;

	case WIN_SET_UNKNOWN2D2:
		unknown2D2 = arg1 != 0;
		return 1;

	case WIN_SET_MODEL:
		set_model(reinterpret_cast<const char*>(arg1), reinterpret_cast<const char*>(arg2));
		return 1;

	case WIN_GET_MODEL_FILE:
		strncpy(reinterpret_cast<char*>(arg1), modelFile, arg2);
		return 0;

	case WIN_GET_INSTANCE:
		// (Nothing sends it. The int result keeps only the low half of the
		// instance on x64.)
		return static_cast<int>(object.instance);
	}
	return 0;
}

Matrix WinControl::get_hardpoint_orientation()
{
	if (parent != nullptr && hardpointFound && parent->as_control() != nullptr)
		return hardpointTransform;
	Matrix identity;
	identity.set_identity();
	return identity;
}

Vector WinControl::get_hardpoint_position()
{
	if (parent != nullptr && hardpointFound && parent->as_control() != nullptr)
		return hardpointTransform.translation;
	return Vector(0.0f, 0.0f, 0.0f);
}

UIScroll* WinControl::create_scroll(const char* name, const Vector& position, float width, float height, int first,
	int last, int page, bool horizontal)
{
	UIPage::ScrollParams desc;
	desc.height = height;
	desc.width = width;
	desc.first = static_cast<float>(first);
	desc.last = static_cast<float>(last);
	desc.page = static_cast<float>(page);
	desc.step = 1.0f;
	desc.horizontal = horizontal;
	UIScroll* scroll = static_cast<UIScroll*>(Win3D_CreateWindow(name, "UIScroll", this, reinterpret_cast<MsgArg>(&desc)));
	if (scroll != nullptr)
	{
		scroll->set_origin(position);
		scroll->set_pos(0.0f);
		scroll->set_horizontal(horizontal);
	}
	return scroll;
}

UICycle* WinControl::create_cycle(const char* name, const Vector& position, float width, float height, int first,
	int last, int page, bool horizontal)
{
	UIPage::ScrollParams desc;
	desc.height = height;
	desc.width = width;
	desc.first = static_cast<float>(first);
	desc.last = static_cast<float>(last);
	desc.page = static_cast<float>(page);
	desc.step = 1.0f;
	desc.horizontal = horizontal;
	UICycle* cycle = static_cast<UICycle*>(Win3D_CreateWindow(name, "UICycle", this, reinterpret_cast<MsgArg>(&desc)));
	if (cycle != nullptr)
	{
		cycle->set_origin(position);
		cycle->set_pos(0.0f);
		cycle->set_horizontal(horizontal);
	}
	return cycle;
}

UITextEdit* WinControl::create_text_edit(const char* name, const Vector& position, float width, float height,
	const wchar_t* text)
{
	UIPage::TextParams desc;
	desc.height = height;
	desc.width = width;
	desc.text = text;
	UITextEdit* edit = static_cast<UITextEdit*>(Win3D_CreateWindow(name, "UITextEdit", this,
		reinterpret_cast<MsgArg>(&desc)));
	if (edit != nullptr)
		edit->set_position(position);
	return edit;
}

RichTextWireButtonControl* WinControl::create_rich_text_button(const char* name, const char* sound,
	const Vector& position, const Vector& size, bool white, bool zEnable, int toolTip, unsigned int infocard,
	int command, int sides)
{
	RichTextWireButtonControl* control = static_cast<RichTextWireButtonControl*>(Win3D_CreateWindow(name,
		"RichTextWireButtonControl", this, 0));
	if (control != nullptr)
		control->init(sound, position, size, white, zEnable, toolTip, infocard, command, sides);
	return control;
}

void WinControl::unknown00(unsigned int unknown1, unsigned int unknown2)
{
}

void WinControl::unknown04(unsigned int unknown)
{
}
