#include <math.h>
#include <stdlib.h>

#include <Common/FastInvSqrt.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "cmn/Wireframe.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/ScrollControl.h"
#include "Interface/WinFactory.h"

/*
 * Interface/ScrollControl.cpp
 *
 * The neural net's scroll bar / slider: four models - the back, the next and
 * the prev button and the thumb -, each on a hardpoint of the parent's model.
 * The thumb sits between its two end positions; the buttons step a line, a
 * click on the back pages towards the mouse (or, as a slider, drags the thumb
 * there), all repeating every 0.3 s while held. The parent's control is told
 * every change (SCROLL_CHANGED).
 */

static WINFACTORY<ScrollControl> factory("ScrollControl");

// How long a button or the back has to be held before it steps again.
static constexpr double REPEAT_TIME = 0.3;

// A part's model placed at the transform.
static void PlaceModel(Object3D& mesh, const Transform& transform)
{
	if (mesh.instance != -1)
	{
		DALib::Engine->set_transform(mesh.get_instance(), transform);
		DALib::Engine->update_instance(mesh.get_instance(), 0, 0);
	}
}

// A part's model moved to the position.
static void MoveModel(Object3D& mesh, const Vector& position)
{
	if (mesh.instance != -1)
	{
		DALib::Engine->set_position(mesh.get_instance(), position);
		DALib::Engine->update_instance(mesh.get_instance(), 0, 0);
	}
}

// The screen point measured along the line from one point to another as the
// interface camera shows them: its distance from the first point times the
// cosine of its angle to the line ('along'), and the line's length on the
// screen. False when a point is off the screen or one of the two lengths is 0.
static bool MeasureAlong(const Vector& from, const Vector& to, float x, float y, float& along, float& length)
{
	Vector fromScreen;
	Vector toScreen;
	if (!interfaceCamera.point_to_screen(fromScreen.x, fromScreen.y, fromScreen.z, from) ||
		!interfaceCamera.point_to_screen(toScreen.x, toScreen.y, toScreen.z, to))
	{
		return false;
	}

	Vector d = toScreen - fromScreen;
	const float dLength = fast_length(d);
	Vector e = Vector(x, y, 0.0f) - fromScreen;
	const float eLength = fast_length(e);
	if (dLength == 0.0f || eLength == 0.0f)
		return false;

	d = d / dLength;
	e = e / eLength;
	along = dot_product(d, e) * eLength;
	length = dLength;
	return true;
}

ScrollControl::ScrollControl()
{
	backOffset = Vector(0.0f, 0.0f, 0.0f);
	backTransform.set_identity();
	backMouse = WinSize(0.0f, 0.0f, 0.0f);
	backNoMeshRender = false;
	nextbOffset = Vector(0.0f, 0.0f, 0.0f);
	nextbTransform.set_identity();
	nextbMouse = WinSize(0.0f, 0.0f, 0.0f);
	nextbNoMeshRender = false;
	prevbOffset = Vector(0.0f, 0.0f, 0.0f);
	prevbTransform.set_identity();
	prevbMouse = WinSize(0.0f, 0.0f, 0.0f);
	prevbNoMeshRender = false;
	thumbTransform0.set_identity();
	thumbTransform1.set_identity();
	thumbOffset0 = Vector(0.0f, 0.0f, 0.0f);
	thumbOffset1 = Vector(0.0f, 0.0f, 0.0f);
	thumbTransform.set_identity();
	thumbMouse = WinSize(0.0f, 0.0f, 0.0f);
	thumbNoMeshRender = false;
	minRange = 0;
	maxRange = 0;
	pageSize = 1;
	scrollPosition = 0;
	lineSize = 1;
	sliderBehavior = false;
	zEnable = false;
	thumbVisible = false;
	dragging = false;
	paging = false;
	nextbPressed = false;
	prevbPressed = false;
	thumbHover = false;
	nextbHover = false;
	prevbHover = false;
}

ScrollControl::~ScrollControl()
{
	backMesh.release();
	prevbMesh.release();
	nextbMesh.release();
	thumbMesh.release();
	if (dragging || paging || nextbPressed || prevbPressed)
		Win3D_ReleaseCapture(this);
}

void ScrollControl::update_thumb()
{
	if (minRange < maxRange && minRange <= scrollPosition && maxRange >= scrollPosition)
	{
		thumbVisible = true;
		thumbTransform = thumbTransform0;
		const float t = static_cast<float>(scrollPosition - minRange) / (maxRange - minRange);
		thumbTransform.translation = thumbTransform0.translation +
			(thumbTransform1.translation - thumbTransform0.translation) * t;
		PlaceModel(thumbMesh, thumbTransform);
	}
	else
	{
		thumbVisible = false;
	}
}

// The parts are placed only with a parent that is a control; the models are
// handed their transforms either way.
void ScrollControl::place_parts()
{
	if (parent != nullptr && parent->as_control() != nullptr)
	{
		const Vector position = transform.translation + offset;
		backTransform = backHp;
		backTransform.translation += backOffset + position;
		nextbTransform = nextbHp;
		nextbTransform.translation += nextbOffset + position;
		prevbTransform = prevbHp;
		prevbTransform.translation += prevbOffset + position;
		thumbTransform0 = thumbHp0;
		thumbTransform0.translation += thumbOffset0 + position;
		thumbTransform1 = thumbHp1;
		thumbTransform1.translation += thumbOffset1 + position;
	}

	PlaceModel(backMesh, backTransform);
	PlaceModel(nextbMesh, nextbTransform);
	PlaceModel(prevbMesh, prevbTransform);
	update_thumb();
}

// The click pages back when the point lies between the thumb and the end it
// is measured from, measured from the end the thumb is farther from; back
// also when that cannot be told.
void ScrollControl::set_page_direction(unsigned int x, unsigned int y)
{
	const Vector thumb = thumbTransform * Vector(0.0f, 0.0f, 0.0f);
	float along;
	float length;

	if (abs(maxRange - scrollPosition) < abs(minRange - scrollPosition))
	{
		const Vector first = thumbTransform0 * Vector(0.0f, 0.0f, 0.0f);
		if (MeasureAlong(first, thumb, static_cast<float>(x), static_cast<float>(y), along, length))
			pageBack = along < length;
		else
			pageBack = true;
	}
	else
	{
		const Vector last = thumbTransform1 * Vector(0.0f, 0.0f, 0.0f);
		if (MeasureAlong(last, thumb, static_cast<float>(x), static_cast<float>(y), along, length))
			pageBack = !(along < length);
		else
			pageBack = true;
	}
}

void ScrollControl::step_back(int step)
{
	scrollPosition -= step;
	if (scrollPosition < minRange)
		scrollPosition = minRange;
	update_thumb();
	notify();
}

void ScrollControl::step_forward(int step)
{
	scrollPosition += step;
	if (scrollPosition > maxRange)
		scrollPosition = maxRange;
	update_thumb();
	notify();
}

void ScrollControl::page()
{
	const Vector thumb = thumbTransform * Vector(0.0f, 0.0f, 0.0f);
	const Vector end = (pageBack ? thumbTransform0 : thumbTransform1) * Vector(0.0f, 0.0f, 0.0f);
	float along;
	float length;
	if (MeasureAlong(end, thumb, static_cast<float>(MousePosition.x), static_cast<float>(MousePosition.y), along,
		length) && along < length)
	{
		if (pageBack)
			step_back(pageSize);
		else
			step_forward(pageSize);
	}
}

void ScrollControl::drag(unsigned int x, unsigned int y)
{
	const Vector first = thumbTransform0 * Vector(0.0f, 0.0f, 0.0f);
	const Vector last = thumbTransform1 * Vector(0.0f, 0.0f, 0.0f);
	float along;
	float length;
	if (MeasureAlong(first, last, static_cast<float>(x), static_cast<float>(y), along, length))
	{
		const float t = along / length;
		scrollPosition = minRange + static_cast<int>(floor(t * (maxRange - minRange) + 0.5));
		if (scrollPosition > maxRange)
			scrollPosition = maxRange;
		if (scrollPosition < minRange)
			scrollPosition = minRange;
		update_thumb();
		notify();
	}
}

void ScrollControl::notify()
{
	notify_parent(SCROLL_CHANGED, scrollPosition);
}

void ScrollControl::set_mesh(const char* file, Object3D& mesh, const Transform& transform)
{
	mesh.release();
	if (*file)
		mesh.load(file, nullptr, false);
	PlaceModel(mesh, transform);
	update_hardpoint();
}

bool ScrollControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);

	Win3D::setup(parent, param);

	if (ini != nullptr)
	{
		while (ini->read_value())
		{
			if (ini->is_value("back_mesh"))
			{
				set_mesh(ini->get_value_string(), backMesh, backTransform);
			}
			else if (ini->is_value("back_offset"))
			{
				backOffset = ini->get_vector();
				place_parts();
				MoveModel(backMesh, backTransform.translation);
			}
			else if (ini->is_value("back_hp"))
			{
				get_parent_hardpoint(ini->get_value_string(), backHp);
			}
			else if (ini->is_value("back_mouse"))
			{
				backMouse = ini->get_vector();
			}
			else if (ini->is_value("back_no_mesh_render"))
			{
				backNoMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("nextb_mesh"))
			{
				set_mesh(ini->get_value_string(), nextbMesh, nextbTransform);
			}
			else if (ini->is_value("nextb_offset"))
			{
				nextbOffset = ini->get_vector();
				place_parts();
				MoveModel(nextbMesh, nextbTransform.translation);
			}
			else if (ini->is_value("nextb_hp"))
			{
				get_parent_hardpoint(ini->get_value_string(), nextbHp);
			}
			else if (ini->is_value("nextb_mouse"))
			{
				nextbMouse = ini->get_vector();
			}
			else if (ini->is_value("nextb_no_mesh_render"))
			{
				nextbNoMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("prevb_mesh"))
			{
				set_mesh(ini->get_value_string(), prevbMesh, prevbTransform);
			}
			else if (ini->is_value("prevb_offset"))
			{
				prevbOffset = ini->get_vector();
				place_parts();
				MoveModel(prevbMesh, prevbTransform.translation);
			}
			else if (ini->is_value("prevb_hp"))
			{
				get_parent_hardpoint(ini->get_value_string(), prevbHp);
			}
			else if (ini->is_value("prevb_mouse"))
			{
				prevbMouse = ini->get_vector();
			}
			else if (ini->is_value("prevb_no_mesh_render"))
			{
				prevbNoMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("thumb_mesh"))
			{
				set_mesh(ini->get_value_string(), thumbMesh, thumbTransform);
			}
			else if (ini->is_value("thumb_offset0"))
			{
				thumbOffset0 = ini->get_vector();
				place_parts();
				MoveModel(thumbMesh, thumbTransform.translation);
			}
			else if (ini->is_value("thumb_offset1"))
			{
				thumbOffset1 = ini->get_vector();
				place_parts();
				MoveModel(thumbMesh, thumbTransform.translation);
			}
			else if (ini->is_value("thumb_hp0"))
			{
				get_parent_hardpoint(ini->get_value_string(), thumbHp0);
			}
			else if (ini->is_value("thumb_hp1"))
			{
				get_parent_hardpoint(ini->get_value_string(), thumbHp1);
			}
			else if (ini->is_value("thumb_mouse"))
			{
				thumbMouse = ini->get_vector();
			}
			else if (ini->is_value("thumb_no_mesh_render"))
			{
				thumbNoMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("min_range"))
			{
				minRange = static_cast<int>(ini->value_num(0));
			}
			else if (ini->is_value("max_range"))
			{
				maxRange = static_cast<int>(ini->value_num(0));
			}
			else if (ini->is_value("page_size"))
			{
				pageSize = static_cast<int>(ini->value_num(0));
			}
			else if (ini->is_value("slider_behavior"))
			{
				sliderBehavior = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_z_enable"))
			{
				zEnable = ini->value_num(0) != 0;
			}
		}
	}

	if (this->parent != nullptr)
		this->parent->move_to(this->parent->transform.translation);
	return true;
}

void ScrollControl::init(const char* backMesh, const Vector& backOffset, const char* backHp, const Vector& backMouse,
	bool backNoMeshRender, const char* nextbMesh, const Vector& nextbOffset, const char* nextbHp,
	const Vector& nextbMouse, bool nextbNoMeshRender, const char* prevbMesh, const Vector& prevbOffset,
	const char* prevbHp, const Vector& prevbMouse, bool prevbNoMeshRender, const char* thumbMesh,
	const Vector& thumbOffset0, const Vector& thumbOffset1, const char* thumbHp0, const char* thumbHp1,
	const Vector& thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize,
	bool sliderBehavior, bool zEnable)
{
	if (backMesh != nullptr)
		set_mesh(backMesh, this->backMesh, backTransform);
	this->backOffset = backOffset;
	place_parts();
	MoveModel(this->backMesh, backTransform.translation);
	if (backHp != nullptr)
		get_parent_hardpoint(backHp, this->backHp);
	this->backMouse = backMouse;
	this->backNoMeshRender = backNoMeshRender;

	if (nextbMesh != nullptr)
		set_mesh(nextbMesh, this->nextbMesh, nextbTransform);
	this->nextbOffset = nextbOffset;
	place_parts();
	MoveModel(this->nextbMesh, nextbTransform.translation);
	if (nextbHp != nullptr)
		get_parent_hardpoint(nextbHp, this->nextbHp);
	this->nextbMouse = nextbMouse;
	this->nextbNoMeshRender = nextbNoMeshRender;

	// The prev button's other arguments are taken only with a model.
	if (prevbMesh != nullptr)
	{
		set_mesh(prevbMesh, this->prevbMesh, prevbTransform);
		this->prevbOffset = prevbOffset;
		place_parts();
		MoveModel(this->prevbMesh, prevbTransform.translation);
		if (prevbHp != nullptr)
			get_parent_hardpoint(prevbHp, this->prevbHp);
		this->prevbMouse = prevbMouse;
		this->prevbNoMeshRender = prevbNoMeshRender;
	}

	if (thumbMesh != nullptr)
		set_mesh(thumbMesh, this->thumbMesh, thumbTransform);
	this->thumbOffset0 = thumbOffset0;
	place_parts();
	MoveModel(this->thumbMesh, thumbTransform.translation);
	this->thumbOffset1 = thumbOffset1;
	place_parts();
	MoveModel(this->thumbMesh, thumbTransform.translation);
	if (thumbHp0 != nullptr)
		get_parent_hardpoint(thumbHp0, this->thumbHp0);
	if (thumbHp1 != nullptr)
		get_parent_hardpoint(thumbHp1, this->thumbHp1);
	this->thumbMouse = thumbMouse;
	this->thumbNoMeshRender = thumbNoMeshRender;
	this->minRange = minRange;
	this->maxRange = maxRange;
	this->pageSize = pageSize;
	this->sliderBehavior = sliderBehavior;
	this->zEnable = zEnable;
}

// Each part's model in its colour and the back's and the thumb's wire frames
// (nothing without a thumb); a button is highlighted while pressed or under
// the mouse, the thumb's wire frame while dragged or under the mouse.
void ScrollControl::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_NEURONET))
		return;

	Win3D::draw();
	if (!thumbVisible)
		return;

	const RGBA color = colorLightBlue;
	const RGBA highlight(245, 234, 82, 255);
	const RGBA wire = colorLightBlue;
	const RGBA wireHighlight(245, 234, 82, 255);

	if (backMesh.instance != -1)
	{
		if (!backNoMeshRender)
		{
			backMesh.set_color(color);
			backMesh.draw(&interfaceCamera, false, 1.0f, 0);
		}
		glDisable(GL_DEPTH_TEST);
		Wireframe_Draw(&interfaceCamera, backMesh.instance, true, &wire, true, 1.0f, 0);
	}

	if (nextbMesh.instance != -1)
	{
		if (!nextbNoMeshRender)
		{
			nextbMesh.set_color(nextbPressed || nextbHover ? highlight : color);
			nextbMesh.draw(&interfaceCamera, false, 1.0f, 0);
		}
		glDisable(GL_DEPTH_TEST);
	}

	if (prevbMesh.instance != -1)
	{
		if (!prevbNoMeshRender)
		{
			prevbMesh.set_color(prevbPressed || prevbHover ? highlight : color);
			prevbMesh.draw(&interfaceCamera, false, 1.0f, 0);
		}
		glDisable(GL_DEPTH_TEST);
	}

	if (thumbMesh.instance != -1)
	{
		if (!thumbNoMeshRender)
		{
			thumbMesh.set_color(color);
			thumbMesh.draw(&interfaceCamera, false, 1.0f, 0);
			glDisable(GL_DEPTH_TEST);
		}
		const RGBA thumbWire = dragging || thumbHover ? wireHighlight : wire;
		Wireframe_Draw(&interfaceCamera, thumbMesh.instance, true, &thumbWire, true, 1.0f, 0);
		glDisable(GL_DEPTH_TEST);
	}
}

void ScrollControl::move_to(const Vector& position)
{
	WinControl::move_to(position);
	place_parts();
}

void ScrollControl::turn_to(const Matrix& orientation)
{
	static_cast<Matrix&>(transform) = orientation;
	place_parts();
}

// Every frame: the thumb follows the mouse while dragged; a held button or the
// held back steps again every REPEAT_TIME. Without a thumb whatever was held
// is let go.
void ScrollControl::update()
{
	Win3D::update();

	if (!thumbVisible)
	{
		Win3D_ReleaseCapture(this);
		dragging = false;
		paging = false;
		nextbPressed = false;
		prevbPressed = false;
		return;
	}

	if (dragging)
	{
		drag(MousePosition.x, MousePosition.y);
	}
	else if (paging)
	{
		if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
		{
			page();
			repeatTime = static_cast<float>(Timing_GetTotalTime());
		}
	}
	else if (nextbPressed)
	{
		if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
		{
			if (scrollPosition < maxRange)
				step_forward(lineSize);
			repeatTime = static_cast<float>(Timing_GetTotalTime());
		}
	}
	else if (prevbPressed)
	{
		if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
		{
			if (scrollPosition > minRange)
				step_back(lineSize);
			repeatTime = static_cast<float>(Timing_GetTotalTime());
		}
	}
}

// Released: what was held is let go. Pressed (the mouse's direction tried
// against each part's mouse area): the thumb is dragged, a button steps a
// line, the back pages towards the mouse or - as a slider - takes the thumb
// there. Every event is taken while the thumb is shown.
bool ScrollControl::on_mouse_button(const WinEvent* event)
{
	if (!thumbVisible)
		return false;

	const bool released = event->key == KEY_BUTTON0 && event->type == WINEVENT_RELEASED;
	if (dragging || nextbPressed || prevbPressed || paging)
	{
		if (released)
		{
			Win3D_ReleaseCapture(this);
			if (dragging)
				dragging = false;
			else if (nextbPressed)
				nextbPressed = false;
			else if (prevbPressed)
				prevbPressed = false;
			else
				paging = false;
		}
		return true;
	}

	if (event->key != KEY_BUTTON0 || event->type != WINEVENT_PRESSED)
		return true;

	Vector direction;
	PixelDirection(direction);

	if (thumbMouse.hit(thumbTransform, direction))
	{
		Win3D_SetCapture(this);
		dragging = true;
		drag(MousePosition.x, MousePosition.y);
	}
	else if (nextbMouse.hit(nextbTransform, direction))
	{
		Win3D_SetCapture(this);
		if (scrollPosition < maxRange)
			step_forward(lineSize);
		nextbPressed = true;
		repeatTime = static_cast<float>(Timing_GetTotalTime());
	}
	else if (prevbMouse.hit(prevbTransform, direction))
	{
		Win3D_SetCapture(this);
		if (scrollPosition > minRange)
			step_back(lineSize);
		prevbPressed = true;
		repeatTime = static_cast<float>(Timing_GetTotalTime());
	}
	else if (backMouse.hit(backTransform, direction))
	{
		Win3D_SetCapture(this);
		if (sliderBehavior)
		{
			dragging = true;
			drag(MousePosition.x, MousePosition.y);
		}
		else
		{
			paging = true;
			repeatTime = static_cast<float>(Timing_GetTotalTime());
			set_page_direction(MousePosition.x, MousePosition.y);
			page();
		}
	}
	return true;
}

// Which part the mouse is over; the thumb comes before the buttons.
void ScrollControl::on_mouse_enter(const Vector& mouse)
{
	nextbHover = nextbMouse.hit(nextbTransform, mouse);
	prevbHover = prevbMouse.hit(prevbTransform, mouse);
	thumbHover = false;
	if (thumbVisible)
	{
		thumbHover = thumbMouse.hit(thumbTransform, mouse);
		if (thumbHover)
		{
			nextbHover = false;
			prevbHover = false;
		}
	}
}

void ScrollControl::on_mouse_over(const Vector& mouse)
{
	on_mouse_enter(mouse);
}

void ScrollControl::on_mouse_leave(const Vector& mouse)
{
	on_mouse_enter(mouse);
}

bool ScrollControl::hit_test(const Vector& mouse)
{
	return backMouse.hit(backTransform, mouse) || nextbMouse.hit(nextbTransform, mouse) ||
		prevbMouse.hit(prevbTransform, mouse) || (thumbVisible && thumbMouse.hit(thumbTransform, mouse));
}

int ScrollControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_OFFSET:
		offset = *reinterpret_cast<const Vector*>(arg1);
		place_parts();
		return 0;

	case SCROLL_SET_RANGE:
		minRange = static_cast<int>(arg1);
		maxRange = static_cast<int>(arg2);
		if (static_cast<int>(arg1) > static_cast<int>(arg2))
		{
			maxRange = static_cast<int>(arg1);
			minRange = static_cast<int>(arg2);
		}
		if (scrollPosition > maxRange)
			scrollPosition = maxRange;
		if (scrollPosition < minRange)
			scrollPosition = minRange;
		update_thumb();
		notify();
		return 0;

	case SCROLL_SET_POS:
		scrollPosition = static_cast<int>(arg1);
		if (scrollPosition < minRange)
			scrollPosition = minRange;
		if (scrollPosition > maxRange && maxRange > minRange)
			scrollPosition = maxRange;
		update_thumb();
		return 0;

	case SCROLLCONTROL_GET_MAX:
		return maxRange;

	case SCROLLCONTROL_GET_MIN:
		return minRange;

	case SCROLL_GET_POS:
		return scrollPosition;

	case SCROLLCONTROL_SET_PAGE_SIZE:
		pageSize = static_cast<int>(arg1);
		lineSize = arg2 != 0 ? static_cast<int>(arg2) : 1;
		return 0;

	case SCROLLCONTROL_GET_PAGE_SIZE:
		return pageSize;

	default:
		return WinControl::handle_message(message, arg1, arg2);
	}
}

void ScrollControl::move_hardpoint(const Vector& delta)
{
	backHp.translation += delta;
	nextbHp.translation += delta;
	prevbHp.translation += delta;
	thumbHp0.translation += delta;
	thumbHp1.translation += delta;
}

void ScrollControl::update_hardpoint()
{
}
