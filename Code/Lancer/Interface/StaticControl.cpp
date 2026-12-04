#include <math.h>
#include <string.h>

#include <bit>

#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "cmn/Wireframe.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/WinFactory.h"
#include "nn/ToolTip.h"

/*
 * Interface/StaticControl.cpp
 *
 * The interface's static control: a model shown in a window, white or in its
 * colours, its wire frame over it, optionally turning or drawn into a pane of
 * its own through its camera.
 */

static WINFACTORY<StaticControl> factory("StaticControl");

namespace
{
	// Where render_to_window puts the model in front of its camera.
	const Vector RENDER_TO_WINDOW_POSITION(0.0f, 0.0f, -87.0f);

	// render_to_window's camera's vertical field of view (degrees, half
	// angle).
	const float RENDER_TO_WINDOW_FOVY = 35.0f;

	// The rows of a matrix turned about one axis (the matrix times the
	// rotation; angles in radians).
	void RotateX(Matrix& m, float angle)
	{
		float c = cosf(angle);
		float s = sinf(angle);
		for (int i = 0; i < 3; i++)
		{
			float y = m.d[i][1];
			m.d[i][1] = c * y + s * m.d[i][2];
			m.d[i][2] = c * m.d[i][2] - s * y;
		}
	}

	void RotateY(Matrix& m, float angle)
	{
		float c = cosf(angle);
		float s = sinf(angle);
		for (int i = 0; i < 3; i++)
		{
			float x = m.d[i][0];
			m.d[i][0] = c * x - s * m.d[i][2];
			m.d[i][2] = c * m.d[i][2] + s * x;
		}
	}

	void RotateZ(Matrix& m, float angle)
	{
		float c = cosf(angle);
		float s = sinf(angle);
		for (int i = 0; i < 3; i++)
		{
			float x = m.d[i][0];
			m.d[i][0] = c * x + s * m.d[i][1];
			m.d[i][1] = c * m.d[i][1] - s * x;
		}
	}

	// The instance's transform turned from one angle to another about an
	// axis (Matrix's x / y / z_rotate_right).
	void TurnInstance(INSTANCE_INDEX instance, void (Matrix::*rotate)(const SINGLE), float from, float to)
	{
		Transform t = DALib::Engine->get_transform(instance);
		(t.*rotate)(-from);
		(t.*rotate)(to);
		DALib::Engine->set_transform(instance, t);
		DALib::Engine->update_instance(instance, 0, 0);
	}
}

StaticControl::StaticControl()
{
	start = Vector(0.0f, 0.0f, 0.0f);
	noMeshRender = false;
	noWireRender = false;
	noColoring = false;
	selected = false;
	forceRadius = 0.0f;
	customColors = false;
	renderToWindow = false;
	yaw = pitch = roll = 0.0f;
	enableRotation = false;
	rotationSpeed = 0.0f;
	zclear = false;
	noClearRender = true;
}

// The keys of the window's section (param: the INI_Reader at the section's
// values, or 0).
bool StaticControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);

	Win3D::setup(parent, param);

	if (ini != nullptr)
	{
		while (ini->read_value())
		{
			if (ini->is_value("mesh"))
			{
				set_model(ini->get_value_string(), nullptr);
			}
			else if (ini->is_value("mouse_size"))
			{
				size = ini->get_vector();
			}
			else if (ini->is_value("offset"))
			{
				offset = ini->get_vector();
				if (object.instance != -1)
				{
					DALib::Engine->set_transform(object.instance, Transform(offset + transform.translation));
					DALib::Engine->update_instance(object.instance, 0, 0);
				}
			}
			else if (ini->is_value("hardpoint"))
			{
				strcpy(hardpoint, ini->get_value_string());
				hardpointTransform.set_identity();
				if (parent != nullptr)
				{
					WinControl* control = parent->as_control();
					if (control != nullptr)
						hardpointFound = control->get_hardpoint_transform(ini->get_value_string(), hardpointTransform);
				}
			}
			else if (ini->is_value("no_z_enable"))
			{
				zEnable = ini->value_num(0) != 0;
			}
			else if (ini->is_value("zclear"))
			{
				zclear = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_mesh_render"))
			{
				noMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_wire_render"))
			{
				noWireRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_coloring"))
			{
				noColoring = ini->value_num(0) != 0;
			}
			else if (ini->is_value("render_to_window"))
			{
				renderToWindow = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_clear_render"))
			{
				noClearRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("force_radius"))
			{
				forceRadius = static_cast<float>(ini->value_num(0));
			}
			else if (ini->is_value("rotation_speed"))
			{
				rotationSpeed = static_cast<float>(ini->value_num(0));
			}
			else if (ini->is_value("enable_rotation"))
			{
				enableRotation = ini->value_num(0) != 0;
			}
			else if (ini->is_value("starting_yaw_pitch_roll"))
			{
				start = ini->get_vector();
				yaw = start.x;
				pitch = start.y;
				roll = start.z;
			}
		}
	}

	if (this->parent != nullptr)
		this->parent->move_to(this->parent->transform.translation);
	return true;
}

void StaticControl::init(const char* model, const Vector& position, const char* hardpoint, const Vector& size,
	bool zEnable, bool zclear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow,
	bool noClearRender, int forceRadius, int rotationSpeed, bool enableRotation, const Vector& start)
{
	if (model != nullptr)
		set_model(model, nullptr);
	this->size = size;
	offset = position;
	if (object.instance != -1)
	{
		DALib::Engine->set_transform(object.instance, Transform(offset + transform.translation));
		DALib::Engine->update_instance(object.instance, 0, 0);
	}

	if (hardpoint != nullptr)
	{
		strcpy(this->hardpoint, hardpoint);
		hardpointTransform.set_identity();
		if (parent != nullptr)
		{
			WinControl* control = parent->as_control();
			if (control != nullptr)
				hardpointFound = control->get_hardpoint_transform(hardpoint, hardpointTransform);
		}
	}

	this->zEnable = zEnable;
	this->zclear = zclear;
	this->noMeshRender = noMeshRender;
	this->noWireRender = noWireRender;
	this->noColoring = noColoring;
	this->renderToWindow = renderToWindow;
	this->noClearRender = noClearRender;
	this->forceRadius = static_cast<float>(forceRadius);
	this->rotationSpeed = static_cast<float>(rotationSpeed);
	this->enableRotation = enableRotation;
	this->start = start;
	yaw = this->start.x;
	pitch = this->start.y;
	roll = this->start.z;
}

// The children first; then, while the interface's static controls are drawn
// (debug options), the mesh in its colour scaled to force_radius and its wire
// frame. With render_to_window the model's box (its position -/+ the size)
// projected through the interface camera is the pane of the control's
// camera, and the model is moved in front of that camera meanwhile.
void StaticControl::draw()
{
	Win3D::draw();
	if (!GetConfigOption(CONFIG_NEURONET) || !GetConfigOption(CONFIG_INTERFACE) ||
		!GetConfigOption(CONFIG_DRAW_STATIC_CONTROLS))
	{
		return;
	}

	EngineLight::disable_all();
	if (object.instance != -1)
	{
		RGBA color;
		RGBA wire;
		if (customColors)
		{
			color = meshColor;
			wire = wireColor;
		}
		else
		{
			color = wire = colorLightBlue;
		}
		if (!active)
			wire = colorGrey;
		if (noColoring)
			color = RGBA(255, 255, 255, 255);

		float radius;
		Vector center;
		DALib::Engine->get_instance_bounding_sphere(object.instance, 0, &radius, &center);
		float scale = 1.0f;
		if (forceRadius != 0.0f)
			scale = forceRadius / radius;

		ICamera* view = &interfaceCamera;
		int viewport[4];
		Vector position;
		if (renderToWindow)
		{
			glGetIntegerv(GL_VIEWPORT, viewport);
			position = object.get_position();

			Vector screen;
			ViewRect pane;
			interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, position - size);
			pane.x0 = static_cast<int>(screen.x);
			pane.y1 = static_cast<int>(screen.y);
			interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, position + size);
			pane.x1 = static_cast<int>(screen.x);
			pane.y0 = static_cast<int>(screen.y);
			if (pane.x0 < 0 || pane.y0 < 0 || pane.x1 < 0 || pane.y1 < 0)
				pane.x0 = pane.y0 = pane.x1 = pane.y1 = 0;
			pane.x0 += 2;
			pane.x1 -= 2;
			pane.y0 += 2;
			pane.y1 -= 2;
			if (pane.y0 >= screenHeight || pane.y1 >= screenHeight || pane.x0 >= screenWidth ||
				pane.x1 >= screenWidth)
			{
				return;
			}
			if (pane.x0 < 0 || pane.x1 < 0 || pane.y0 < 0 || pane.y1 < 0)
				return;

			object.set_position(RENDER_TO_WINDOW_POSITION);
			DALib::Engine->update_instance(object.instance, 0, 0);
			camera.set_pane(pane, true);
			camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
			camera.set_fovy(RENDER_TO_WINDOW_FOVY);
			glViewportCamera(&camera, __FILE__, __LINE__);
			glPerspectiveCamera(&camera);
			view = &camera;
		}

		if (!noMeshRender)
		{
			object.set_color(color);
			if (!zEnable)
			{
				glDisable(GL_DEPTH_TEST);
				object.draw(view, false, scale, 0);
			}
			else if (zclear)
			{
				glEnable(GL_DEPTH_TEST);
				DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
				DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
				Transform modifier;
				modifier.scale(scale);
				DALib::Renderer->render_instance(view, object.instance, 1.0f, RF_TRANSLATE_FIRST | RF_TRANSFORM_LOCAL,
					&modifier, nullptr);
			}
			else
			{
				glEnable(GL_DEPTH_TEST);
				object.draw(view, true, scale, 0);
			}
		}
		glDisable(GL_DEPTH_TEST);

		if (!noWireRender)
		{
			if (zEnable)
				Wireframe_Draw(view, object.instance, true, &wire, false, scale, 0);
			else
				Wireframe_DrawHiddenLine(view, object.instance, true, &wire, scale, 0);
		}

		if (renderToWindow)
		{
			glCamera(&interfaceCamera);
			glViewport(viewport[0], viewport[1], viewport[2], viewport[3], __FILE__, __LINE__);
			object.set_position(position);
		}
		glDisable(GL_DEPTH_TEST);
	}
	post_draw();
}

// On the parent's hardpoint; the model turned by pitch, yaw and roll.
void StaticControl::turn_to(const Matrix& orientation)
{
	Matrix m = orientation * get_hardpoint_orientation();
	static_cast<Matrix&>(transform) = m;
	if (object.instance != -1)
	{
		RotateX(m, pitch);
		RotateY(m, yaw);
		RotateZ(m, roll);
		DALib::Engine->set_orientation(object.instance, m);
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
}

// Turning (yaw at rotation_speed), or back to the starting angles.
void StaticControl::update()
{
	WinControl::update();
	if (object.instance != -1 && rotationSpeed != 0.0f)
	{
		Matrix identity;
		identity.set_identity();
		if (enableRotation)
		{
			yaw = static_cast<float>(yaw + Timing_GetDelta() * rotationSpeed);
			turn_to(identity);
		}
		else if (!start.equal(Vector(yaw, pitch, roll), 0.01f))
		{
			yaw = start.x;
			pitch = start.y;
			roll = start.z;
			turn_to(identity);
		}
	}
}

// A left button event tells the parent's control (a double click:
// STATIC_DOUBLE_CLICKED, anything else STATIC_CLICKED).
bool StaticControl::on_mouse_button(const WinEvent* event)
{
	if (event->key != KEY_BUTTON0)
		return false;

	notify_parent(event->type == WINEVENT_DOUBLE_CLICKED ? STATIC_DOUBLE_CLICKED : STATIC_CLICKED, 0);
	return true;
}

// The float messages carry the float's bits.
int StaticControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case STATIC_SET_FORCE_RADIUS:
		forceRadius = static_cast<float>(arg1);
		return 0;

	case WIN_SET_RENDER_FLAGS:
		noMeshRender = LOWORD(arg1) != 0;
		noWireRender = HIWORD(arg1) != 0;
		zEnable = LOWORD(arg2) != 0;
		noColoring = HIWORD(arg2) != 0;
		return 0;

	case WIN_SET_SELECTED:
		selected = arg1 != 0;
		return 0;

	case STATIC_SET_INSTANCE:
	{
		object.release();
		object.instance = static_cast<INSTANCE_INDEX>(arg1);
		yaw = pitch = roll = 0.0f;
		start = Vector(0.0f, 0.0f, 0.0f);
		if (object.instance != -1)
		{
			Transform t;
			t.set_identity();
			t.translation = offset + transform.get_position();
			DALib::Engine->set_transform(object.instance, t);
			DALib::Engine->update_instance(object.instance, 0, 0);
		}
		return 0;
	}

	case STATIC_SET_COLORS:
		customColors = true;
		meshColor = *reinterpret_cast<const RGBA*>(arg1);
		wireColor = *reinterpret_cast<const RGBA*>(arg2);
		return 0;

	case STATIC_SET_ROLL:
		if (object.instance != -1)
			TurnInstance(object.instance, &Matrix::z_rotate_right, roll,
				std::bit_cast<float>(static_cast<unsigned int>(arg1)));
		start.z = roll = std::bit_cast<float>(static_cast<unsigned int>(arg1));
		return 0;

	case STATIC_GET_ROLL:
		return std::bit_cast<int>(roll);

	case STATIC_SET_PITCH:
		if (object.instance != -1)
			TurnInstance(object.instance, &Matrix::x_rotate_right, pitch,
				std::bit_cast<float>(static_cast<unsigned int>(arg1)));
		start.y = pitch = std::bit_cast<float>(static_cast<unsigned int>(arg1));
		return 0;

	case STATIC_GET_PITCH:
		return std::bit_cast<int>(pitch);

	case STATIC_SET_YAW:
		if (object.instance != -1)
			TurnInstance(object.instance, &Matrix::y_rotate_right, yaw,
				std::bit_cast<float>(static_cast<unsigned int>(arg1)));
		start.x = yaw = std::bit_cast<float>(static_cast<unsigned int>(arg1));
		return 0;

	case STATIC_GET_YAW:
		return std::bit_cast<int>(yaw);

	case STATIC_ENABLE_ROTATION:
		enableRotation = arg1 == 1;
		if (!enableRotation)
		{
			Matrix identity;
			identity.set_identity();
			turn_to(identity);
		}
		return 0;
	}
	return WinControl::handle_message(message, arg1, arg2);
}

// The position plus the parent's hardpoint's when attached; the model at it
// (plus the offset when attached), the children moved to it.
void StaticControl::move_to(const Vector& position)
{
	this->position = position;
	transform.translation = attached ? get_hardpoint_position() + position : position;
	if (object.instance != -1)
	{
		Vector at = attached ? transform.translation + offset : transform.translation;
		DALib::Engine->set_position(object.instance, at);
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
	for (Win3D* window = child; window != nullptr; window = window->next)
		window->move_to(transform.translation);
}

// The tool tip at the model's position.
void StaticControl::show_tool_tip()
{
	ToolTipInfo tip;
	tip.ids = tip.id = toolTip;
	if (object.instance != -1)
		tip.pos = DALib::Engine->get_transform(object.instance).get_position();
	else
		tip.pos = offset + transform.get_position();
	tip.offset = size;
	tip.hasPos = true;
	ToolTip_Request(tip);
}
