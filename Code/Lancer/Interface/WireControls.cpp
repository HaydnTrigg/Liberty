#include <math.h>
#include <string.h>

#include <string>

#include <Common/ID_String.h>
#include <Common/JustifyNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <DALib/DALib.h>
#include <RP9/RPDraw.h>
#include <RP9/RPIndexBuffer.h>
#include <RP9/RPVertexBuffer.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferDesc.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderStates.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/RichTextWin.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/ToolTip.h"

/*
 * Interface/WireControls.cpp
 *
 * The interface's wire frames: a rectangle of lines round a window
 * (WireStaticControl), the same as a button (WireButtonControl) and a button
 * with a rich text in it (RichTextWireButtonControl). The lines are quads
 * with soft edges collected in two batches (the interface camera's space,
 * the screen's pixels) that Win3D.cpp, the neural net and the HUD empty and
 * draw.
 */

static WINFACTORY<WireStaticControl> wireStaticControlFactory("WireStaticControl");
static WINFACTORY<WireButtonControl> wireButtonControlFactory("WireButtonControl");
static WINFACTORY<RichTextWireButtonControl> richTextWireButtonControlFactory("RichTextWireButtonControl");

namespace
{
	// A quarter turn (the shipped literal).
	const double HALF_PI = 1.57079632675;

	// The half width of a frame's lines.
	const float FRAME_LINE_WIDTH = 0.003f;

	// A corner of a line's quads.
	struct LineVertex
	{
		Vector pos;
		DWORD color;
	};

	// The lines of the frames: each is two quads side by side (eight
	// vertices, the line's colour along the middle, the edge's colour along
	// both sides), kept as a triangle list until they are drawn. The batches
	// are plain data (constant initialised, no destructor): Startup / Shutdown
	// make and free the buffers.
	struct LineBatch
	{
		static const int MAX_VERTICES = 0xC00;
		static const int MAX_INDICES = 0x1800;

		void add(const Vector& from, const Vector& to, DWORD color, DWORD edgeColor, float width);
		void init();
		void release();
		void flush();

		// Emptied again once it has been drawn.
		void begin()
		{
			if (flushed)
			{
				flushed = false;
				numVertices = 0;
				numIndices = 0;
				vertex = vertices;
				index = indices;
			}
		}

		IRPVertexBuffer* vertexBuffer = nullptr;
		IRPIndexBuffer* indexBuffer = nullptr;
		IRPDraw* draw = nullptr;
		LineVertex* vertices = nullptr;
		U16* indices = nullptr;
		LineVertex* vertex = nullptr;		// the next one
		U16* index = nullptr;
		int numVertices = 0;
		int numIndices = 0;
		bool flushed = true;				// drawn: the next begin empties it
		bool ortho = false;					// the lines are in the pixels of the interface camera's pane
	};

	constinit LineBatch lines;				// the frames'
	constinit LineBatch screenLines;		// the HUD's (WireControls_AddScreenLine)

	// A colour of the render pipeline (A8R8G8B8).
	DWORD PackColor(BYTE a, BYTE r, BYTE g, BYTE b)
	{
		return (((a << 8 | r) << 8 | g) << 8) | b;
	}

	// A line of the width on each side (both batches drawn first when this
	// one is full).
	void LineBatch::add(const Vector& from, const Vector& to, DWORD color, DWORD edgeColor, float width)
	{
		if (numIndices + 12 >= MAX_INDICES || numVertices + 8 >= MAX_VERTICES)
		{
			WireControls_Flush();
			WireControls_Begin();
		}

		static const U16 quadIndices[12] = { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };
		for (U16 i : quadIndices)
			*index++ = static_cast<U16>(numVertices + i);
		numIndices += 12;
		numVertices += 8;

		float angle = static_cast<float>(atan2(to.x - from.x, to.y - from.y));
		float s = static_cast<float>(sin(angle + HALF_PI));
		float c = static_cast<float>(cos(angle + HALF_PI));
		Vector side(s * width, c * width, 0.0f);

		*vertex++ = { from, color };
		*vertex++ = { Vector(from.x + side.x, from.y + side.y, from.z), edgeColor };
		*vertex++ = { to, color };
		*vertex++ = { Vector(to.x + side.x, to.y + side.y, to.z), edgeColor };
		*vertex++ = { from, color };
		*vertex++ = { Vector(from.x - side.x, from.y - side.y, from.z), edgeColor };
		*vertex++ = { to, color };
		*vertex++ = { Vector(to.x - side.x, to.y - side.y, to.z), edgeColor };
	}

	// The buffers and the render pipeline's interfaces.
	void LineBatch::init()
	{
		vertices = new LineVertex[MAX_VERTICES];
		indices = new U16[MAX_INDICES];
		numVertices = 0;
		numIndices = 0;
		if (vertexBuffer == nullptr)
			DALib::Pipeline->QueryInterface(IID_IRPVertexBuffer, reinterpret_cast<void**>(&vertexBuffer));
		if (indexBuffer == nullptr)
			DALib::Pipeline->QueryInterface(IID_IRPIndexBuffer, reinterpret_cast<void**>(&indexBuffer));
		if (draw == nullptr)
			DALib::Pipeline->QueryInterface(IID_IRPDraw, reinterpret_cast<void**>(&draw));
	}

	void LineBatch::release()
	{
		delete[] vertices;
		vertices = nullptr;
		delete[] indices;
		indices = nullptr;
		if (vertexBuffer != nullptr)
		{
			vertexBuffer->Release();
			vertexBuffer = nullptr;
		}
		if (indexBuffer != nullptr)
		{
			indexBuffer->Release();
			indexBuffer = nullptr;
		}
		if (draw != nullptr)
		{
			draw->Release();
			draw = nullptr;
		}
	}

	// Drawn blended, unlit, untextured, the colours from the vertices.
	void LineBatch::flush()
	{
		flushed = true;
		if (numVertices == 0)
			return;

		if (!ortho)
		{
			glCamera(&interfaceCamera);
			glDisable(GL_LIGHTING);
			glDisable(GL_DEPTH_TEST);
			glDisable(GL_CULL_FACE);
			glDisable(GL_TEXTURE_2D);
			glEnable(GL_BLEND);
			glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
		}
		else
		{
			glDisable(GL_LIGHTING);
			glDisable(GL_TEXTURE_2D);
			glDisable(GL_CULL_FACE);
			glDisable(GL_DEPTH_TEST);
			glDisable(GL_FOG);
			DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
			glOrthoCamera(&interfaceCamera);
			DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
			glEnable(GL_BLEND);
			glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
		}

		VertexBufferDesc desc;
		memset(&desc, 0, sizeof(desc));
		desc.flags = VBD_F_AOS;
		desc.Ps.data = &vertices->pos;
		desc.Ps.size = sizeof(Vector);
		desc.Ps.stride = sizeof(LineVertex);
		desc.C0s.data = &vertices->color;
		desc.C0s.size = sizeof(DWORD);
		desc.C0s.stride = sizeof(LineVertex);
		desc.vertex_format = D3DFVF_XYZ | D3DFVF_DIFFUSE;
		desc.num_vertices = numVertices;

		set_render_states(DALib::Pipeline, vertex_color_states);
		{
			ScopedRenderState lighting(DALib::Pipeline, D3DRS_LIGHTING, FALSE);
			set_texture_stage_states(DALib::Pipeline, 0, disabled_stage_states);
			set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);

			U32 firstVertex = 0;
			U32 firstIndex = 0;
			if (vertexBuffer->copy_vertices(IRP_INVALID_VB_HANDLE, &firstVertex, &desc, 0, numVertices) == GR_OK &&
				indexBuffer->copy_indices(IRP_INVALID_IB_HANDLE, &firstIndex, indices, numIndices) == GR_OK &&
				vertexBuffer->select_vb(IRP_INVALID_VB_HANDLE) == GR_OK &&
				indexBuffer->select_ib(IRP_INVALID_IB_HANDLE, firstVertex, 0, 0) == GR_OK)
			{
				draw->draw_indexed_primitive(D3DPT_TRIANGLELIST, 0, numVertices, firstIndex, numIndices);
			}

			set_render_states(DALib::Pipeline, no_vertex_color_states);
		}
		if (ortho)
			glCamera(&interfaceCamera);
	}
}

void WireControls_AddScreenLine(const Vector& from, const Vector& to, DWORD color, DWORD edgeColor, float width)
{
	screenLines.add(from, to, color, edgeColor, width);
}

void WireControls_Startup()
{
	lines.init();
	screenLines.init();
	screenLines.ortho = true;
}

void WireControls_Shutdown()
{
	lines.release();
	screenLines.release();
}

void WireControls_Begin()
{
	lines.begin();
	screenLines.begin();
}

void WireControls_Flush()
{
	lines.flush();
	screenLines.flush();
}

WireStaticControl::WireStaticControl()
{
	mouseOver = false;
	highlight = false;
	down = false;
	white = false;
	selected = false;
	yellowDown = true;
	blinkOver = true;
	showDisabled = false;
	sound = 0;
	hasColor = false;
	flush = false;
	blink = false;
	blinkOff = false;
	blinkTime = 0.0f;
}

void WireStaticControl::init(const Vector& position, const Vector& size, bool white, bool zEnable, int toolTip,
	int sides)
{
	if (sides == 0)
		sides = WIRE_ALL_SIDES;
	this->sides = sides;
	offset = position;
	center.translation = offset + transform.translation;
	this->size = size;
	this->white = white;
	this->zEnable = zEnable;
	this->toolTip = toolTip;
}

// The frame's lines added to the batch in the colour of its state, while the
// interface and the neural net are drawn (debug options).
void WireStaticControl::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_NEURONET))
		return;
	if (!visible)
		return;
	if (!showDisabled && !active)
		return;
	if (blink && blinkOff)
		return;

	Win3D::draw();

	bool wasSelected = selected;
	RGBA lineColor;
	if (!active)
	{
		down = false;
		selected = false;
		lineColor = RGBA(128, 128, 128, 255);
	}
	else if (wasSelected || (yellowDown && down))
	{
		lineColor = RGBA(255, 255, 0, 255);
	}
	else if (highlight || (mouseOver && blinkOver))
	{
		lineColor = BlinkColor();
	}
	else
	{
		lineColor = colorLightBlue;
	}
	if (white)
		lineColor = RGBA(255, 255, 255, 255);
	if (hasColor)
		lineColor = color;

	Vector pos = get_position();
	center.translation = pos;
	DWORD inner = PackColor(lineColor.a, lineColor.r, lineColor.g, lineColor.b);
	DWORD outer = PackColor(0, lineColor.r, lineColor.g, lineColor.b);

	// The corners round the position: lower left, lower right, upper right,
	// upper left.
	Vector lowerLeft(-size.x, -size.y, -size.z);
	Vector lowerRight(size.x, -size.y, -size.z);
	Vector upperRight(size.x, size.y, -size.z);
	Vector upperLeft(-size.x, size.y, -size.z);
	if (has_side(WIRE_BOTTOM))
		lines.add(lowerLeft + pos, lowerRight + pos, inner, outer, FRAME_LINE_WIDTH);
	if (has_side(WIRE_RIGHT))
		lines.add(lowerRight + pos, upperRight + pos, inner, outer, FRAME_LINE_WIDTH);
	if (has_side(WIRE_TOP))
		lines.add(upperRight + pos, upperLeft + pos, inner, outer, FRAME_LINE_WIDTH);
	if (has_side(WIRE_LEFT))
		lines.add(upperLeft + pos, lowerLeft + pos, inner, outer, FRAME_LINE_WIDTH);

	selected = wasSelected;
	post_draw();
	if (flush)
	{
		WireControls_Flush();
		WireControls_Begin();
	}
}

// The position plus the parent's hardpoint's when attached; the frame's
// centre at it plus the offset.
void WireStaticControl::move_to(const Vector& position)
{
	this->position = position;
	hardpointFound = true;
	WinControl::move_to(attached ? position + get_hardpoint_position() : position);
	center.translation = attached ? offset + transform.translation : transform.translation;
}

// On the parent's hardpoint.
void WireStaticControl::turn_to(const Matrix& orientation)
{
	hardpointFound = true;
	Matrix m = orientation * get_hardpoint_orientation();
	static_cast<Matrix&>(transform) = m;
	static_cast<Matrix&>(center) = m;
}

// The blinking frame goes on and off each second.
void WireStaticControl::update()
{
	WinControl::update();
	if (blink)
	{
		blinkTime = static_cast<float>(blinkTime + Timing_GetDelta());
		while (blinkTime > 1.0f)
		{
			blinkTime -= 1.0f;
			blinkOff = !blinkOff;
		}
	}
}

int WireStaticControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_BLINK:
		blink = arg1 != 0;
		return 0;

	case WIN_SET_DRAW_DISABLED:
		showDisabled = arg1 != 0;
		return 0;

	case WIN_SET_COLOR:
		color = *reinterpret_cast<const RGBA*>(arg1);
		hasColor = arg2 == 1;
		return 0;

	case WIN_SET_SELECTED:
		selected = arg1 != 0;
		return 0;

	case WIN_MOUSE_ENTER:
		highlight = true;
		return 0;

	case WIN_MOUSE_LEAVE:
		highlight = false;
		return 0;
	}
	return WinControl::handle_message(message, arg1, arg2);
}

void WireStaticControl::show_tool_tip()
{
	ToolTipInfo tip;
	tip.ids = tip.id = toolTip;
	tip.command = tipCommand;
	tip.pos = center.get_position();
	tip.offset = size;
	tip.hasPos = true;
	ToolTip_Request(tip);
}

// The parent places its children.
bool WireStaticControl::setup(Win3D* parent, MsgArg param)
{
	Win3D::setup(parent, param);
	if (this->parent != nullptr)
		this->parent->move_to(this->parent->transform.translation);
	return true;
}

WireButtonControl::WireButtonControl()
{
	pressed = false;
	enabled = true;
	command = 0;
}

WireButtonControl::~WireButtonControl()
{
	if (pressed)
		Win3D_ReleaseCapture(this);
}

void WireButtonControl::click()
{
	if (command != 0)
	{
		KeyMap_SendEvent(command, false);
		return;
	}
	notify_parent(WIN_CLICKED, 0);
}

void WireButtonControl::init(const char* sound, const Vector& position, const Vector& size, bool white,
	bool zEnable, int toolTip, int command, int sides)
{
	WireStaticControl::init(position, size, white, zEnable, toolTip, sides);
	this->command = command;
	if (sound != nullptr && *sound != 0)
	{
		soundName = sound;
		this->sound = InterfaceSound_Find(soundName.c_str());
	}
}

// The blinking colours start again.
void WireButtonControl::notify_enter()
{
	if (parent != nullptr)
	{
		Win3D_ResetBlink();
		notify_parent(WIN_MOUSE_ENTER, 0);
	}
}

void WireButtonControl::notify_leave()
{
	notify_parent(WIN_MOUSE_LEAVE, 0);
}

// While the button is pressed, the frame is down only while the mouse is on
// it (the parent's control told of the changes).
void WireButtonControl::update()
{
	WireStaticControl::update();
	if (!pressed)
		return;

	Vector dir;
	PixelDirection(dir);
	if (hit_test(dir))
	{
		if (!down)
		{
			down = true;
			notify_parent(WIN_DRAGGED_IN, 0);
			notify_enter();
		}
	}
	else if (down)
	{
		down = false;
		notify_parent(WIN_DRAGGED_OUT, 0);
		notify_leave();
	}
}

bool WireButtonControl::hit_test(const Vector& mouse)
{
	return WinControl::hit_test(mouse);
}

// The rollover sound.
void WireButtonControl::on_mouse_enter(const Vector& mouse)
{
	notify_enter();
	mouseOver = true;
	if (enabled)
		InterfaceSound_PlayRollover();
}

void WireButtonControl::on_mouse_leave(const Vector& mouse)
{
	if (toolTip != 0)
		ToolTip_Hide();
	notify_leave();
	mouseOver = false;
}

// Not while another window has the mouse capture and the parent's control
// has not. The left button down on the button: pressed (the mouse captured);
// released on it: the click's sound and the click (after a double click the
// parent's control is asked first); released off it: cancelled.
bool WireButtonControl::on_mouse_button(const WinEvent* event)
{
	if (!enabled)
		return false;

	if (parent != nullptr && Win3D_HasCapture())
	{
		WinControl* modal = parent->as_control();
		if (modal != nullptr && !modal->hasCapture)
			return false;
	}

	if (pressed)
	{
		if (event->key != KEY_BUTTON0 || event->type != WINEVENT_RELEASED)
			return false;

		down = false;
		pressed = false;
		Win3D_ReleaseCapture(this);

		Vector dir;
		MouseDirection(dir);
		if (hit_test(dir))
		{
			if (sound != -1)
				InterfaceSound_PlayOrRestart(sound);
			else
				Sound_PlayOnce(SoundArch_Find(ID_String(soundName.c_str())), nullptr, nullptr);

			if (!doubleClick)
			{
				click();
			}
			else if (parent != nullptr)
			{
				WinControl* control = parent->as_control();
				if (control != nullptr &&
					!control->handle_message(WIN_DOUBLE_CLICKED, reinterpret_cast<MsgArg>(as_control()), 0))
				{
					control->handle_message(WIN_CLICKED, reinterpret_cast<MsgArg>(as_control()), 0);
				}
			}
		}
		else
		{
			notify_parent(WIN_RELEASED_OUTSIDE, 0);
			mouseOver = false;
		}
		return true;
	}

	if (event->key == KEY_BUTTON0 && (event->type == WINEVENT_PRESSED || event->type == WINEVENT_DOUBLE_CLICKED))
	{
		doubleClick = event->type == WINEVENT_DOUBLE_CLICKED;
		notify_parent(WIN_PRESSED, 0);
		down = true;
		pressed = true;
		notify_enter();
		Win3D_SetCapture(this);
		return true;
	}
	return false;
}

int WireButtonControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_GET_COMMAND)
	{
		*reinterpret_cast<int*>(arg1) = command;
		return 0;
	}
	return WireStaticControl::handle_message(message, arg1, arg2);
}

// With the key of the button's command.
void WireButtonControl::show_tool_tip()
{
	ToolTipInfo tip;
	tip.ids = tip.id = toolTip;
	tip.command = command;
	tip.pos = center.get_position();
	tip.offset = size;
	tip.hasPos = true;
	ToolTip_Request(tip);
}

void RichTextWireButtonControl::init(const char* sound, const Vector& position, const Vector& size, bool white,
	bool zEnable, int toolTip, unsigned int infocard, int command, int sides)
{
	WireButtonControl::init(sound, position, size, white, zEnable, toolTip, command, sides);

	std::string text = static_cast<const char*>(name);
	text += "Text";
	richText = static_cast<RichTextWin*>(Win3D_CreateWindow(text.c_str(), "RichTextWin", this, 0));
	if (richText == nullptr)
		return;

	richText->set_position(Vector(offset.x - this->size.x, offset.y + this->size.y, offset.z));
	richText->set_size(this->size.x * 2, this->size.y * 2);
	richText->set_auto_scroll_bar(false);
	richText->set_no_hit(true);
	richText->set_vertical_align(RICHTEXT_ALIGN_CENTER);
	if (infocard != 0)
	{
		RenderDisplayList list;
		list.nodes.push_back(StyleNode(RICHTEXT_BUTTON_STYLE));
		list.nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		RichText_ReadInfocard(infocard, list);
		richText->append(list);
	}
}

// A column's buttons: a button that is highlighted or under the mouse keeps
// its top and bottom unless the neighbour there is selected; the others draw
// no bottom (the next button's top is that line) and no top under a lit or
// selected one. A coloured button takes over the line between it and an
// uncoloured one above.
void WireControls_ShareSides(WireButtonControl** buttons, int count)
{
	WireButtonControl* prev = nullptr;
	for (int i = 0; i < count; i++)
	{
		WireButtonControl* button = buttons[i];
		WireButtonControl* next = i + 1 != count ? buttons[i + 1] : nullptr;

		bool lit = button->highlight || button->mouseOver;
		bool over = lit && !(next != nullptr && next->selected) && !(prev != nullptr && prev->selected);

		if (next != nullptr && next->visible && next->active && !button->selected && !over)
		{
			if (lit)
			{
				button->sides = WIRE_RIGHT | WIRE_LEFT;
				if (prev == nullptr || !prev->selected)
					button->sides = WIRE_TOP | WIRE_RIGHT | WIRE_LEFT;
				if (!next->selected)
					button->sides |= WIRE_BOTTOM;
			}
			else if (prev != nullptr && (prev->mouseOver || prev->highlight || prev->selected))
			{
				button->sides = WIRE_RIGHT | WIRE_LEFT;
			}
			else
			{
				button->sides = WIRE_TOP | WIRE_RIGHT | WIRE_LEFT;
			}
		}
		else
		{
			button->sides = WIRE_ALL_SIDES;
		}

		if (prev != nullptr && !prev->has_side(WIRE_BOTTOM) && button->has_side(WIRE_TOP) && !prev->hasColor &&
			button->hasColor)
		{
			prev->sides |= WIRE_BOTTOM;
			button->sides &= ~WIRE_TOP;
		}
		prev = button;
	}
}
