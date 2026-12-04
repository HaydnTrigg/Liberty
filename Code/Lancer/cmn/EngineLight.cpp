#include <string.h>

#include <Common/Common.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RP9/RenderPipeline.h>
#include <x86math/Transform.h>

#include "Config.h"
#include "cmn/EngineLight.h"
#include "cmn/GraphLibrary.h"
#include "cmn/RGBA.h"
#include "cmn/Timing.h"

/*
 * cmn/EngineLight.cpp
 *
 * The game's lights and the list of the lights that are on in the device,
 * which update_all rebuilds every frame from the lights that reach the
 * viewer (the ambient lights add to the pipeline's ambient colour instead).
 */

// The lights on in the device, in the order they were turned on.
struct EngineLightList
{
	EngineLight* first = nullptr;
	EngineLight* last = nullptr;
	int count = 0;
};

static EngineLightList activeLights;

// The pipeline's RP_VIEWSPACE_LIGHTS (-1: not asked yet). With view-space
// lights the game hands the pipeline each light's view-space values every
// frame; without them it adds the lights to the pipeline, which transforms
// them itself.
static int viewspaceLights = -1;

// Too dark to light anything (less than one step of a colour byte in all).
static bool IsBlack(const Vector& color)
{
	return color.x + color.y + color.z < 1.0f / 255.0f;
}

// The pipeline's (left-handed) vector of a world vector.
static void SetD3DVector(D3DVECTOR& d, const Vector& v)
{
	d.x = v.x;
	d.y = v.y;
	d.z = -v.z;
}

static Vector ValueVector(const char* value)
{
	return Vector(static_cast<float>(ValueNum(value, 0)), static_cast<float>(ValueNum(value, 1)), static_cast<float>(ValueNum(value, 2)));
}

// A graph of the graph library for one of the light's curves (released
// first); a message box if there is no graph of that name.
static IGraph* FindCurve(IGraph*& curve, const char* name)
{
	if (curve != nullptr)
	{
		curve->Release();
		curve = nullptr;
	}
	IGraph* graph = GraphLib_Find(name);
	if (graph == nullptr)
	{
		MessageBoxA(nullptr, name, "Error: unknown graph name", MB_OK);
	}
	return graph;
}

void EngineLight::disable_all()
{
	for (EngineLight* light = activeLights.first; light != nullptr; light = light->next)
	{
		DALib::Pipeline->set_light_enable(&light->light, FALSE);
		light->active = false;
	}
	activeLights = EngineLightList();
}

void EngineLight::set_ambient(const RGB& color)
{
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, D3DCOLOR_XRGB(color.r, color.g, color.b));
}

void EngineLight::get_ambient(U8 color[3])
{
	if (color != nullptr)
	{
		U32 value;
		DALib::Pipeline->get_render_state(D3DRS_AMBIENT, &value);
		color[0] = static_cast<U8>(value >> 16);
		color[1] = static_cast<U8>(value >> 8);
		color[2] = static_cast<U8>(value);
	}
}

// The lights of the frame (lighting off without config option 24). The
// ambient lights add to the pipeline's ambient colour.
void EngineLight::update_all(EngineLight** lights, unsigned int count, ICamera* camera, const Vector* viewer)
{
	if (!GetConfigOption(24))
	{
		disable_all();
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
		return;
	}

	U8 rgb[3];
	get_ambient(rgb);
	Vector ambient = RGBA(rgb[0], rgb[1], rgb[2], 255).get_vector();

	disable_all();
	for (unsigned int i = 0; i < count; i++)
	{
		lights[i]->update(camera, viewer, &ambient);
	}

	RGBA color;
	color.set(ambient.x, ambient.y, ambient.z, 1.0f);
	set_ambient(color);
}

void EngineLight::set_active(bool _on)
{
	active = _on;
	if (active)
	{
		EngineLight* last = activeLights.last;
		activeLights.last = this;
		if (last == nullptr)
		{
			activeLights.first = this;
		}
		else
		{
			last->next = this;
		}
		prev = last;
		next = nullptr;
		activeLights.count++;
		DALib::Pipeline->set_light_enable(&light, TRUE);
	}
	else
	{
		if (prev == nullptr)
		{
			activeLights.first = next;
		}
		else
		{
			prev->next = next;
		}
		if (next == nullptr)
		{
			activeLights.last = prev;
		}
		else
		{
			next->prev = prev;
		}
		activeLights.count--;
		DALib::Pipeline->set_light_enable(&light, FALSE);
	}
}

// An ambient light's share of a colour at a distance: its curve over the
// range (all of it without one).
void EngineLight::add_ambient_share(Vector& ambient, const Vector& c, float distance) const
{
	float f = 1.0f;
	if (ambient_curve != nullptr)
	{
		const IGraph::Range range(true, 0.0f, light.Range);
		f = ambient_curve->get_value(distance, &range);
	}
	ambient += c * f;
}

// The light for a viewer at 'viewer' (its colour, the view-space values);
// adds an ambient light's colour to 'ambient'. Whether it lights anything
// (it is then on in the device).
bool EngineLight::update(ICamera* camera, const Vector* viewer, Vector* ambient)
{
	bool lit = false;

	if (on)
	{
		Vector direction;
		if (fixed)
		{
			direction = get_direction(nullptr, nullptr);
			lit = true;
		}
		else
		{
			float distance = -1.0f;
			direction = get_direction(viewer, &distance);
			if (animated && (type == DIRECTIONAL || type == SPOT))
			{
				set_direction(direction);
			}

			Vector c;
			if (get_color(distance, c))
			{
				light.Diffuse.r = c.x;
				light.Diffuse.g = c.y;
				light.Diffuse.b = c.z;
				light.Diffuse.a = 1.0f;
				update_light();
			}
			if (type == AMBIENT)
			{
				add_ambient_share(*ambient, c, distance);
			}
			lit = !IsBlack(c);
		}

		if (viewspaceLights != FALSE)
		{
			if (type != DIRECTIONAL)
			{
				SetD3DVector(light.Position, camera->get_inverse_transform().rotate_translate(transform.translation));
			}
			if (type != POINT)
			{
				SetD3DVector(light.Direction, camera->get_inverse_transform().rotate(direction));
			}
			DALib::Pipeline->set_light(&light, &light);
		}
	}

	if (active != lit)
	{
		set_active(lit);
	}
	return lit;
}

// The colour through the colour curve (by the time) and the attenuation
// curve (by the distance).
bool EngineLight::get_color(float distance, Vector& c) const
{
	bool changed = false;

	c = color;
	if (color_curve != nullptr)
	{
		const IGraph::Range range(false, 0.0f, color_period);
		const float time = static_cast<float>(Timing_GetTotalTime());
		const DWORD value = color_curve->get_packed(time, &range);
		c.x *= static_cast<float>(static_cast<U8>(value >> 16) * (1.0 / 255.0));
		c.y *= static_cast<float>(static_cast<U8>(value >> 8) * (1.0 / 255.0));
		c.z *= static_cast<float>(static_cast<U8>(value) * (1.0 / 255.0));
		changed = true;
	}
	if (atten_curve != nullptr)
	{
		const IGraph::Range range(true, 0.0f, light.Range);
		const float f = atten_curve->get_value(distance, &range);
		c.x = f * c.x;
		c.y = f * c.y;
		c.z = f * c.z;
		return true;
	}
	return changed;
}

// The light at 'point': the direction towards it, its colour and an ambient
// light's share.
bool EngineLight::illuminate(const Vector& point, Vector& direction, Vector& ambient, Vector& c) const
{
	if (!on)
	{
		return false;
	}

	float distance;
	direction = get_direction(&point, &distance);
	get_color(distance, c);
	if (type == AMBIENT)
	{
		add_ambient_share(ambient, c, distance);
	}
	return true;
}

// Whether the light reaches a sphere.
bool EngineLight::reaches(const Vector& point, float radius) const
{
	if (!on)
	{
		return false;
	}
	if (type == DIRECTIONAL && !animated)
	{
		return true;
	}

	const Vector d = point - transform.translation;
	const float r = light.Range + radius;
	return d.magnitude_squared() < r * r;
}

EngineLight::~EngineLight()
{
	if (added)
	{
		if (active)
		{
			set_active(false);
		}
		if (viewspaceLights == FALSE)
		{
			DALib::Pipeline->remove_light(&light);
		}
		else
		{
			DALib::Pipeline->destroy_light(&light);
		}
		added = false;
	}
}

EngineLight::EngineLight(int _type)
{
	memset(&light, 0, sizeof(light));
	light.Attenuation1 = 1.0f;
	set_type(_type, false);
	if (viewspaceLights == -1)
	{
		viewspaceLights = TRUE;
		DALib::Pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, reinterpret_cast<U32*>(&viewspaceLights));
	}
	color = Vector(1.0f, 1.0f, 1.0f);
	ambient_curve = nullptr;
	atten_curve = nullptr;
	color_curve = nullptr;
	color_period = 0.0f;
}

bool EngineLight::enable()
{
	if (!added)
	{
		added = true;
		if (viewspaceLights == FALSE)
		{
			DALib::Pipeline->add_light(&light);
		}
	}
	on = true;
	return on;
}

void EngineLight::disable()
{
	on = false;
	if (active)
	{
		set_active(false);
	}
}

void EngineLight::update_light()
{
	if (viewspaceLights == FALSE && added)
	{
		DALib::Pipeline->update_light(&light);
	}
}

void EngineLight::set_position(const Vector& _position)
{
	transform.set_position(_position);
	if (type != DIRECTIONAL)
	{
		SetD3DVector(light.Position, transform.translation);
	}
	update_light();
}

void EngineLight::set_orientation(const Matrix& _orientation)
{
	transform.set_orientation(_orientation);
	if (type != POINT)
	{
		SetD3DVector(light.Direction, get_direction(nullptr, nullptr));
	}
	update_light();
}

void EngineLight::set_transform(const Transform& _transform)
{
	set_position(_transform.translation);
	set_orientation(_transform);
}

void EngineLight::set_type(int _type, bool _flag)
{
	flag = _flag;
	switch (_type)
	{
	case POINT:
	case SPOT:
	case DIRECTIONAL:
		light.Type = static_cast<D3DLIGHTTYPE>(_type);
		type = _type;
		break;
	case AMBIENT:
		type = _type;
		break;
	default:
		type = INVALID;
		break;
	}
}

// The pipeline's values as they are (the type only while the light is not in
// the pipeline).
void EngineLight::set_light(const D3DLIGHT8& values)
{
	fixed = true;
	if (!added)
	{
		set_type(values.Type, false);
	}
	light.Diffuse = values.Diffuse;
	light.Specular = values.Specular;
	light.Ambient = values.Ambient;
	light.Range = values.Range;
	light.Falloff = values.Falloff;
	light.Attenuation0 = values.Attenuation0;
	light.Attenuation1 = values.Attenuation1;
	light.Attenuation2 = values.Attenuation2;
	light.Theta = values.Theta;
	light.Phi = values.Phi;
	color.x = light.Diffuse.r;
	color.y = light.Diffuse.g;
	color.z = light.Diffuse.b;
	if (light.Type != D3DLIGHT_DIRECTIONAL)
	{
		if (light.Phi > PI)
		{
			GENERAL_WARNING("invalid light detected: phi > pi");
			light.Phi = PI;
		}
		if (light.Attenuation0 <= 0.0f && light.Attenuation1 <= 0.0f && light.Attenuation2 <= 0.0f)
		{
			GENERAL_WARNING("invalid light detected: atten all zero");
			light.Attenuation0 = 0.1f;
		}
	}
	update_light();
}

void EngineLight::set_range(float range)
{
	light.Range = range;
}

void EngineLight::set_attenuation(float constant, float linear, float quadratic)
{
	light.Attenuation0 = constant;
	light.Attenuation1 = linear;
	light.Attenuation2 = quadratic;
}

void EngineLight::set_falloff(float range)
{
	light.Range = range;
	light.Attenuation0 = 1.0f;
	light.Attenuation1 = 0.0f;
	light.Attenuation2 = 16.0f / (range * range);
	update_light();
}

// From 'point' towards the light (a positional light, or an animated spot /
// directional one), else the light's direction reversed; the distance to
// 'point' as well.
Vector EngineLight::get_direction(const Vector* point, float* distance) const
{
	const bool positional = type == POINT || (animated && (type == DIRECTIONAL || type == SPOT));

	if (point != nullptr && (positional || distance != nullptr))
	{
		const Vector d = *point - transform.translation;
		const float length = d.magnitude();
		if (distance != nullptr)
		{
			*distance = length;
		}
		if (positional)
		{
			return d * static_cast<float>(1.0 / length);
		}
	}
	return -transform.get_k();
}

void EngineLight::set_direction(const Vector& direction)
{
	if (type != POINT)
	{
		SetD3DVector(light.Direction, direction);
	}
	transform.set_k(-direction);
	update_light();
}

void EngineLight::set_color(const RGBA& c)
{
	color = c.get_vector();
	light.Diffuse.r = color.x;
	light.Diffuse.g = color.y;
	light.Diffuse.b = color.z;
	light.Diffuse.a = 1.0f;
	update_light();
}

void EngineLight::set_color(const RGB& c)
{
	set_color(RGBA(c.r, c.g, c.b, 255));
}

void EngineLight::set_cone(float angle)
{
	light.Falloff = 1.0f;
	light.Phi = angle * MUL_DEG_TO_RAD;
	light.Theta = light.Phi * 0.5f;
}

bool EngineLight::read(const char* name, const char* value)
{
	if (_stricmp(name, "pos") == 0)
	{
		set_position(ValueVector(value));
	}
	else if (_stricmp(name, "range") == 0)
	{
		set_range(static_cast<float>(ValueNum(value, 0)));
	}
	else if (_stricmp(name, "color") == 0)
	{
		set_color(RGBA(ValueVector(value)));
	}
	else if (_stricmp(name, "type") == 0)
	{
		set_type(type_from_name(value), false);
	}
	else if (_stricmp(name, "attenuation") == 0)
	{
		const Vector a = ValueVector(value);
		set_attenuation(a.x, a.y, a.z);
	}
	else if (_stricmp(name, "direction") == 0)
	{
		Vector direction = ValueVector(value);
		direction.normalize();
		set_direction(direction);
	}
	else if (_stricmp(name, "ambient_curve") == 0)
	{
		set_ambient_curve(value);
	}
	else if (_stricmp(name, "atten_curve") == 0)
	{
		// The curve, optionally followed by the light's type.
		const char* type_name = StringIndex(value, 1);
		if (type_name != nullptr && *type_name != 0)
		{
			set_type(type_from_name(type_name), false);
		}
		set_curve(StringIndex(value, 0));
	}
	else if (_stricmp(name, "color_curve") == 0)
	{
		const TString<128> curve(StringIndex(value, 0));
		set_color_curve(curve, static_cast<float>(ValueNum(value, 1)));
	}
	else
	{
		return false;
	}
	return true;
}

int EngineLight::type_from_name(const char* name)
{
	if (_stricmp(name, "AMBIENT") == 0)
	{
		return AMBIENT;
	}
	if (_stricmp(name, "POINT") == 0)
	{
		return POINT;
	}
	if (_stricmp(name, "CONE") == 0)
	{
		return SPOT;
	}
	if (_stricmp(name, "DIRECTIONAL") == 0)
	{
		return DIRECTIONAL;
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: invalid [LightSource] type = '%s'", __FILE__, __LINE__, name);
	return INVALID;
}

void EngineLight::set_ambient_curve(const char* name)
{
	IGraph* graph = FindCurve(ambient_curve, name);
	if (graph != nullptr)
	{
		ambient_curve = graph;
		animated = true;
	}
}

// The attenuation curve of a positional light.
void EngineLight::set_atten_curve(const char* name)
{
	IGraph* graph = FindCurve(atten_curve, name);
	if (graph != nullptr)
	{
		if (type != POINT && type != SPOT && type != DIRECTIONAL)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid dynamic light type (%s)", __FILE__, __LINE__, name);
		}
		atten_curve = graph;
		animated = true;
	}
}

void EngineLight::set_curve(const char* name)
{
	if (type == AMBIENT)
	{
		set_ambient_curve(name);
	}
	else
	{
		set_atten_curve(name);
	}
}

void EngineLight::set_color_curve(const char* name, float period)
{
	IGraph* graph = FindCurve(color_curve, name);
	if (graph != nullptr)
	{
		color_curve = graph;
		color_period = period;
		animated = true;
	}
}
