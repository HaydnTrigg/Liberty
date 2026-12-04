#include <stdio.h>
#include <wchar.h>

#include <bit>
#include <iterator>

#include <Common/INI_Reader.h>

#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "Interface/CargoBarControl.h"
#include "Interface/Colors.h"
#include "Interface/WinFactory.h"
#include "nn/ToolTip.h"

/*
 * Interface/CargoBarControl.cpp
 *
 * The cargo bar: a capacity's bar filled to an amount, horizontal or
 * vertical, drawn as quads in the box of the control's mouse area at its
 * position plus its offset, with a highlighted part at each end of the
 * amount and a frame; its tool tip shows "used/capacity", after a label if
 * it has one.
 */

static WINFACTORY<CargoBarControl> factory("CargoBarControl");

namespace
{
	// A quad of the bar in the colour.
	void DrawQuad(float left, float bottom, float right, float top, const RGBA& color, BYTE alpha)
	{
		glColor4ub(color.r, color.g, color.b, alpha);
		glBegin(GL_QUADS);
		glVertex3f(left, bottom, 0.0f);
		glVertex3f(right, bottom, 0.0f);
		glVertex3f(right, top, 0.0f);
		glVertex3f(left, top, 0.0f);
		glEnd();
	}

	// The tool tip of a text (its id: the control).
	void RequestTip(const wchar_t* text, const CargoBarControl* control)
	{
		ToolTipInfo tip;
		tip.text = text;
		tip.id = static_cast<int>(reinterpret_cast<intptr_t>(control));
		tip.ids = 0;
		ToolTip_Request(tip);
	}
}

CargoBarControl::CargoBarControl()
{
	capacity = 0.0f;
	used = 0.0f;
	endHighlight = 0.0f;
	startHighlight = 0.0f;
	horizontal = false;
	mouseOver = false;
	flash = false;
	hasTip = false;
	labelIds = 0;
	frame = true;
	barVisible = true;
	highlight = RGBA(255, 255, 0, 255);
}

// WinControl's without its test of hardpointFound.
Matrix CargoBarControl::get_hardpoint_orientation()
{
	if (parent != nullptr && parent->as_control() != nullptr)
		return hardpointTransform;
	Matrix identity;
	identity.set_identity();
	return identity;
}

Vector CargoBarControl::get_hardpoint_position()
{
	if (parent != nullptr && parent->as_control() != nullptr)
		return hardpointTransform.translation;
	return Vector(0.0f, 0.0f, 0.0f);
}

// The keys of the window's section (param: the INI_Reader at the section's
// values, or 0). As shipped, "mesh" is not part of the else-if chain, and
// the hardpoint is looked up but not marked found.
bool CargoBarControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);
	bool result = WinControl::setup(parent, 0);
	if (ini == nullptr || !result)
		return result;

	while (ini->read_value())
	{
		if (ini->is_value("mesh"))
			set_model(ini->get_value_string(), nullptr);

		if (ini->is_value("offset"))
		{
			offset = ini->get_vector();
		}
		else if (ini->is_value("hardpoint"))
		{
			get_parent_hardpoint(ini->get_value_string(), hardpointTransform);
		}
		else if (ini->is_value("mouse_size"))
		{
			size = ini->get_vector();
		}
		else if (ini->is_value("horizontal"))
		{
			horizontal = ini->value_num(0) != 0.0;
		}
		else if (ini->is_value("tooltip"))
		{
			hasTip = ini->value_num(0) != 0.0;
		}
		else if (ini->is_value("tooltip2"))
		{
			labelIds = static_cast<int>(ini->value_num(0));
			hasTip = true;
		}
		else if (ini->is_value("color"))
		{
			color = RGBA(static_cast<BYTE>(ini->value_num(0)), static_cast<BYTE>(ini->value_num(1)),
				static_cast<BYTE>(ini->value_num(2)), static_cast<BYTE>(ini->value_num(3)));
		}
		else if (ini->is_value("color_highlight"))
		{
			highlight = RGBA(static_cast<BYTE>(ini->value_num(0)), static_cast<BYTE>(ini->value_num(1)),
				static_cast<BYTE>(ini->value_num(2)), static_cast<BYTE>(ini->value_num(3)));
		}
	}
	return result;
}

// As shipped, the hardpoint is looked up but not marked found.
void CargoBarControl::init(const char* model, const Vector& offset, const char* hardpointName,
	const Vector& mouseSize, bool horizontal, int labelIds, RGBA color, RGBA highlight)
{
	set_model(model, nullptr);
	this->offset = offset;
	if (hardpointName != nullptr)
		get_parent_hardpoint(hardpointName, hardpointTransform);
	size = mouseSize;
	this->horizontal = horizontal;
	hasTip = labelIds != 0;
	this->labelIds = labelIds;
	this->color = color;
	this->highlight = highlight;
}

// The bar from the box's lower left corner: the highlight at the start, the
// highlight that ends at the amount, the amount between them; then the frame.
void CargoBarControl::draw()
{
	if (!barVisible)
		return;

	WinControl::draw();

	Transform world(transform, transform.translation + offset);
	glWorldTransform(nullptr, world);
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_DEPTH_TEST);

	if (capacity != 0.0f)
	{
		float width = size.x * 2.0f;
		float height = size.y * 2.0f;
		float left = -size.x;
		float bottom = -size.y;
		float length = horizontal ? width : height;
		if (length != 0.0f)
		{
			float start = 0.0f;
			if (startHighlight != 0.0f)
			{
				start = startHighlight / capacity * length;
				if (horizontal)
					DrawQuad(left, bottom, left + start, bottom + height, highlight, 255);
				else
					DrawQuad(left, bottom, left + width, bottom + start, highlight, 255);
			}

			float scale = 1.0f / capacity;
			float filled = scale * used * length;
			float end = 0.0f;
			if (endHighlight != 0.0f)
			{
				end = scale * endHighlight * length;
				float from = filled - (horizontal ? size.x : size.y) - end;
				if (horizontal)
					DrawQuad(from, bottom, from + end, bottom + height, highlight, 255);
				else
					DrawQuad(left, from, left + width, from + end, highlight, 255);
			}

			float amount = filled - start - end;
			if (horizontal)
				DrawQuad(start - size.x, bottom, start - size.x + amount, bottom + height, color, color.a);
			else
				DrawQuad(left, start - size.y, left + width, start - size.y + amount, color, color.a);
		}
	}

	if (frame)
	{
		glColor4ub(colorLightBlueAlpha.r, colorLightBlueAlpha.g, colorLightBlueAlpha.b, colorLightBlueAlpha.a);
		glBegin(GL_LINE_LOOP);
		glVertex3f(-size.x, -size.y, 0.0f);
		glVertex3f(size.x, -size.y, 0.0f);
		glVertex3f(size.x, size.y, 0.0f);
		glVertex3f(-size.x, size.y, 0.0f);
		glEnd();
	}

	post_draw();
}

// The hardpoint's position added.
void CargoBarControl::move_to(const Vector& position)
{
	WinControl::move_to(get_hardpoint_position() + position);
}

// Turned by the hardpoint's orientation.
void CargoBarControl::turn_to(const Matrix& orientation)
{
	WinControl::turn_to(mul(orientation, get_hardpoint_orientation()));
}

// The tool tip requested while the mouse is over the bar: the label and
// "used/capacity", the control's own tool tip, or "used/capacity".
void CargoBarControl::update()
{
	if (hasTip && mouseOver)
	{
		int amount = static_cast<int>(used);
		int total = static_cast<int>(capacity);
		if (labelIds != 0)
		{
			wchar_t label[256];
			wchar_t text[256];
			LoadResourceString(resourceModule, labelIds, label, 255);
			swprintf(text, std::size(text), L"%ls %d/%d", label, amount, total);
			RequestTip(text, this);
		}
		else if (toolTip != 0)
		{
			ToolTipInfo tip;
			tip.id = tip.ids = toolTip;
			ToolTip_Request(tip);
		}
		else
		{
			wchar_t text[128];
			swprintf(text, std::size(text), L"%d/%d", amount, total);
			RequestTip(text, this);
		}
	}
	WinControl::update();
}

void CargoBarControl::on_mouse_enter(const Vector& mouse)
{
	mouseOver = true;
	notify_parent(WIN_MOUSE_ENTER, 0);
}

void CargoBarControl::on_mouse_leave(const Vector& mouse)
{
	mouseOver = false;
	notify_parent(WIN_MOUSE_LEAVE, 0);
}

bool CargoBarControl::hit_test(const Vector& mouse)
{
	Transform world(transform, transform.translation + offset);
	return size.hit(world, mouse);
}

// Every message answers 0; the others of WinControl are not passed on.
int CargoBarControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_RENDER_FLAGS:
		frame = (arg1 & 0xFFFF0000) == 0;
		break;

	case WIN_MOUSE_ENTER:
		flash = true;
		break;

	case WIN_MOUSE_LEAVE:
		flash = false;
		break;

	case CARGOBAR_SET_COLOR:
		color = std::bit_cast<RGBA>(static_cast<unsigned int>(arg1));
		break;

	case CARGOBAR_SET_AMOUNT:
		capacity = static_cast<float>(arg1);
		used = static_cast<float>(arg2);
		break;

	case CARGOBAR_SET_HIGHLIGHTS:
		endHighlight = static_cast<float>(arg1);
		startHighlight = static_cast<float>(arg2);
		break;

	case WIN_SET_TOOLTIP:
		toolTip = static_cast<int>(arg1);
		hasTip = arg1 != 0;
		break;

	case WIN_HIDE:
		if (arg1 != 0)
			hide();
		else
			show();
		break;

	case CARGOBAR_SET_INVISIBLE:
		barVisible = arg1 == 0;
		break;
	}
	return 0;
}
