#include <math.h>

#include <string>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/EngineCamera.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/WinFactory.h"
#include "Interface/WinListBox.h"
#include "nn/NeuroNet.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"

/*
 * nn/NN_ToolTip.cpp
 *
 * The interface's tool tip: one window, made through its factory. The
 * controls under the mouse request their tips every frame (ToolTip_Request);
 * a tip shows once the mouse has rested for showDelay - or at once while the
 * delay of the tip shown before runs - in the "ToolTip" font on a dark box
 * with a light blue frame, at the mouse or at the control's position, kept
 * on the screen. Its text is the control's (or a string resource) with the
 * name of the key of the control's command in brackets. A mouse button
 * dismisses it until another tip is requested; PerfOptions' enable_tooltips
 * turns the tips off.
 */

ToolTip* toolTipWindow = nullptr;

namespace
{
	// The tip's colours: the box, its frame's inner colour, the text.
	constexpr RGBA TIP_BACK_COLOR(0x43, 0x61, 0x70, 0xFF);
	constexpr RGBA TIP_FRAME_COLOR(0x87, 0xC3, 0xE0, 0x19);
	constexpr RGBA TIP_TEXT_COLOR(0xB9, 0xF7, 0xFF, 0xFF);

	// The text's size and its width on the screen (units at the window's
	// distance).
	const float TIP_TEXT_SIZE = 0.0011f;
	const float TIP_TEXT_WIDTH = 0.35f;

	WINFACTORY<ToolTip> factory("ToolTip");

	// Where the mouse was in the last frame.
	POINT lastMousePosition = { 0, 0 };

	// A pixel of the screen as a point of the camera's near plane, in the
	// camera's world (MouseRay.h's PixelToWorld with the factors in another
	// order).
	Vector CornerToWorld(const EngineCamera& camera, int x, int y)
	{
		Vector v;
		v.x = camera.znear * ((x - camera.center_x) / camera.hpc);
		v.y = camera.znear * ((y - camera.center_y) / camera.vpc);
		v.z = -camera.znear;
		return mul(Matrix(camera.transform), v);
	}
}

ToolTip::~ToolTip()
{
	if (toolTipWindow == this)
		toolTipWindow = nullptr;
}

void ToolTip::init()
{
	zOrder = 10;
	delay = 0.0f;
	hoverTime = 0.0f;
	wasShown = false;
	dismissed = false;
	requested = false;
	showDelay = 0.25f;
	unknownEC = 4.0f;
	lineHeight = -42.0f;
	text.set_font(Font::FindFont("ToolTip"));
	text.set_wrap(true);
}

bool ToolTip::setup(Win3D* parent, MsgArg param)
{
	TextWin::setup(parent, param);
	visible = false;
	layer = 7;
	return true;
}

void ToolTip::set(const ToolTipInfo& tip)
{
	info.id = tip.id;
	info.ids = tip.ids;
	info.pos = tip.pos;
	info.offset = tip.offset;
	info.hasPos = tip.hasPos;

	backColor = TIP_BACK_COLOR;
	background = true;
	unknownE0 = true;
	unknownD4 = TIP_FRAME_COLOR;
	color = TIP_TEXT_COLOR;
	size = TIP_TEXT_SIZE;

	std::wstring str;
	if (tip.text.str == nullptr)
	{
		wchar_t buffer[128];
		if (!LoadResourceString(resourceModule, info.ids, buffer, 128))
			buffer[0] = 0;
		str = buffer;
	}
	else
		str = tip.text.str;

	// A tip of a single space is none.
	if (str == L" ")
	{
		hide();
		return;
	}

	KeyBinding binding;
	if (tip.command != 0 && KeyMap_FindBinding(tip.command, &binding) && binding.key != 0)
	{
		wchar_t name[256];
		KeyMap_GetKeyName(&binding, name, 256);
		str += L" (";
		str += name;
		str += L")";
	}

	set_text(str.c_str());
	place(tip);
}

void ToolTip::place(const ToolTipInfo& tip)
{
	// Everything at z = -1 in the interface's space: the screen's corners and
	// the mouse projected there, the text's width (and 4 pixels) in units of
	// the near plane.
	const ViewRect* pane = interfaceCamera.get_pane();
	Vector topLeft = ScreenToWorld(interfaceCamera, static_cast<float>(pane->x0), static_cast<float>(pane->y0));
	Vector bottomRight = CornerToWorld(interfaceCamera, pane->x1, pane->y1);
	Vector pos = Win3D_GetMousePosition();

	pos = pos * (-1.0f / pos.z);
	topLeft = topLeft * (-1.0f / topLeft.z);
	bottomRight = bottomRight * (-1.0f / bottomRight.z);

	if (tip.hasPos)
	{
		pos = tip.pos;
		pos.x -= tip.offset.x;
		pos.y -= tip.offset.y;
		pos = pos * (-1.0f / pos.z);
		pos.x += 0.004f;
		pos.y -= 0.03f;
	}

	text.set_size(TIP_TEXT_WIDTH, transform.translation.z);
	unsigned int pixels = text.get_size().width + 4;
	float w = pixels / (interfaceCamera.get_hpc() * interfaceCamera.get_znear());
	if (pos.x + w > bottomRight.x)
		pos.x = bottomRight.x - w;
	if (pos.x < topLeft.x)
		pos.x = topLeft.x + 0.004f;

	// Near the screen's bottom the tip goes above the mouse.
	float h = lineHeight * size;
	if (pos.y + h < bottomRight.y)
		pos.y -= h * 1.5f;

	move_to(pos);
}

void ToolTip::tick(double dt)
{
	if (!requested)
		hide();
	requested = false;

	if (!Mouse_IsEnabled())
	{
		hide();
		return;
	}

	if (!visible)
	{
		active = false;
		if (delay > 0.0f)
		{
			delay -= static_cast<float>(dt);
			if (delay < 0.0f)
				delay = 0.0f;
		}
	}
	else
		delay = showDelay;

	wasShown = visible;
	visible = false;

	if (lastMousePosition.x == MousePosition.x && lastMousePosition.y == MousePosition.y)
		hoverTime += static_cast<float>(dt);
	else
	{
		lastMousePosition = MousePosition;
		hoverTime = 0.0f;
	}

	// The left or the right button.
	if (mouseButtons & 3)
		dismissed = true;
}

void ToolTip::request(const ToolTipInfo& tip)
{
	requested = true;
	if (!Mouse_IsEnabled())
	{
		hide();
		return;
	}

	Rollover_Request(tip);
	if (PerfOptions::FindCallback("enable_tooltips")->applied < 0.999)
		return;

	if (dismissed && is_same(tip))
	{
		visible = false;
		return;
	}
	if (dismissed)
	{
		dismissed = false;
		delay = 0.0f;
		hoverTime = 0.0f;
	}

	if (is_same(tip) && wasShown)
	{
		show();
		return;
	}
	if (delay > 0.0f || hoverTime >= showDelay)
	{
		set(tip);
		show();
	}
}

void ToolTip::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_DRAW_TEXT_CONTROLS) || !visible ||
		Letterbox_IsOn())
		return;

	NeuroNet_FlushControls();
	glDepthMask(0);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_CULL_FACE);

	// As shipped: the box's corners are set from the last frame's size.
	text.set_size(TIP_TEXT_WIDTH, transform.translation.z);
	left = 0.0f;
	top = 0.0f;
	right = width;
	bottom = -height;
	TextSize textSize = text.get_size();
	width = static_cast<float>(textSize.width);
	height = static_cast<float>(textSize.height);

	ScreenPoint p = Font::ToScreen(transform.translation);
	if (background)
		ToolTip_DrawBox(floorf(p.x), floorf(p.y), width + 3.0f, height + 2.0f, backColor);

	Font::SetColor(color);
	TextBox box;
	box.x = p.x + 1.0f;
	box.y = p.y;
	box.w = get_width();
	box.h = get_height();
	box.halign = TextBox::ALIGN_CENTER;
	box.valign = TextBox::ALIGN_NEAR;
	box.draw(&text, 0.0f, 0.0f);

	glEnable(GL_DEPTH_TEST);
	glDepthMask(1);
}

void ToolTip_DrawBox(float x, float y, float width, float height, const RGBA& color)
{
	glMatrixMode(GL_PROJECTION);
	glPushProjection();
	glOrthoScreen();

	glColor4ubv(&color.r);
	glDisable(GL_TEXTURE_2D);
	glBegin(GL_QUADS);
	glVertex3f(x, y, 0.0f);
	glVertex3f(x + width, y, 0.0f);
	glVertex3f(x + width, y + height, 0.0f);
	glVertex3f(x, y + height, 0.0f);
	glEnd();

	glColor4ubv(&colorLightBlueAlpha.r);
	glBegin(GL_LINE_LOOP);
	glVertex3f(x, y, 0.0f);
	glVertex3f(x + width, y, 0.0f);
	glVertex3f(x + width, y + height, 0.0f);
	glVertex3f(x, y + height, 0.0f);
	glEnd();

	glMatrixMode(GL_PROJECTION);
	glPopProjection();
}

void ToolTip_Update(double dt)
{
	if (toolTipWindow != nullptr)
		toolTipWindow->tick(dt);
}

bool ToolTip_IsRequested()
{
	if (toolTipWindow != nullptr)
		return toolTipWindow->requested;
	return false;
}

bool ToolTip_GetInfo(ToolTipInfo* tip)
{
	if (toolTipWindow == nullptr)
		return false;

	tip->id = toolTipWindow->info.id;
	tip->ids = toolTipWindow->info.ids;
	tip->pos = toolTipWindow->info.pos;
	tip->offset = toolTipWindow->info.offset;
	tip->hasPos = toolTipWindow->info.hasPos;
	return true;
}

void ToolTip_Request(const ToolTipInfo& tip)
{
	if (toolTipWindow != nullptr)
		toolTipWindow->request(tip);
}

void ToolTip_Hide()
{
	if (toolTipWindow != nullptr)
		toolTipWindow->hide();
}
