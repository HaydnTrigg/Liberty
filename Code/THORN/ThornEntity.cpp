#include <DACOM.h>

#include "Thorn.h"
#include "ThornEntity.h"
#include "ThornUtil.h"

#include <string.h>

#include <algorithm>

/*
 * ThornEntity.cpp
 *
 * The entity classes (one per kind of ThornEntityType, ThornEntity.h) the
 * script engine instantiates from the data of a script.
 *
 * What differs from the shipped DLL: a camera that gives up its links gives
 * up all of them. The shipped loop skips every other one, which leaves a
 * camera of two or more monitors with pointers to entities that may be gone.
 */

//--------------------------------------------------------------------------//
// ScriptEntity
//--------------------------------------------------------------------------//

bool ScriptEntity::NoCaseLess::operator()(const std::string& a, const std::string& b) const
{
	const int order = _memicmp(a.data(), b.data(), (std::min)(a.size(), b.size()));

	return order < 0 || (order == 0 && a.size() < b.size());
}

ScriptEntity::ScriptEntity(const ThornEntity& entity)
{
	state = K_THORN_INVALID;
	bound = false;
	scene = NULL;
	scene_up = NULL;
	scene_front = NULL;

	assign_string(label, entity.m_label);
	assign_string(template_name, entity.m_templateName);

	initial_position = entity.m_position;
	initial_orientation = entity.m_orientation;
}

ThornEntityType ScriptEntity::get_type(void)
{
	return get_data()->m_entityType;
}

const char* ScriptEntity::get_label(void) const
{
	return label.c_str();
}

const char* ScriptEntity::get_template_name(void) const
{
	return template_name.c_str();
}

void ScriptEntity::set_position(const Vector& position)
{
	get_data()->m_position = position;

	if (geo_control)
	{
		Vector pos = position;

		if (scene)
		{
			pos = *scene * position;
		}

		geo_control->set_position(pos);
	}
}

const Vector& ScriptEntity::get_position(void)
{
	ThornEntity* data = get_data();

	if (geo_control)
	{
		geo_control->get_position(data->m_position);

		if (scene)
		{
			const Transform inverse = scene->get_inverse();

			data->m_position = inverse * data->m_position;
		}
	}

	return data->m_position;
}

void ScriptEntity::set_orientation(const Matrix& orientation)
{
	get_data()->m_orientation = orientation;

	if (geo_control)
	{
		Matrix orient = orientation;

		if (scene)
		{
			orient = scene->get_orientation() * orientation;
		}

		geo_control->set_orientation(orient);
	}
}

const Matrix& ScriptEntity::get_orientation(void)
{
	ThornEntity* data = get_data();

	if (geo_control)
	{
		geo_control->get_orientation(data->m_orientation);

		if (scene)
		{
			const Transform inverse = scene->get_inverse();

			data->m_orientation = inverse.get_orientation() * data->m_orientation;
		}
	}

	return data->m_orientation;
}

// The two names are kept in strings of the entity: what comes in points into
// strings of whoever made the entity.
void ScriptEntity::set_common_data(const ThornEntity& entity)
{
	ThornEntity* data = get_data();

	data->m_entityType = entity.m_entityType;
	data->m_orientation = entity.m_orientation;
	data->m_position = entity.m_position;
	data->m_lightGroup = entity.m_lightGroup;
	data->m_sortGroup = entity.m_sortGroup;
	data->m_userFlag = entity.m_userFlag;
	data->m_thornFlags = entity.m_thornFlags;
	data->m_label = NULL;
	data->m_templateName = NULL;

	data->m_label = assign_string(label, entity.m_label);
	data->m_templateName = assign_string(template_name, entity.m_templateName);

	if (scene)
	{
		const Transform inverse = scene->get_inverse();

		data->m_position = inverse * data->m_position;
		data->m_orientation = inverse.get_orientation() * data->m_orientation;
	}

	initial_position = data->m_position;
	initial_orientation = data->m_orientation;
}

GENRESULT ScriptEntity::finish_bind(GENRESULT result)
{
	bound = (result == GR_OK);
	state = K_THORN_READY;

	return result;
}

// Whether set_data takes what a struct has behind ThornEntity.
static bool has_properties(const ThornEntity& entity, ThornEntityType type)
{
	return !(entity.m_thornFlags & THORN_ENTITY_REFERENCE) && entity.m_entityType == type;
}

//--------------------------------------------------------------------------//
// CompoundEntity
//--------------------------------------------------------------------------//

CompoundEntity::CompoundEntity(const ThornEntity& entity) : ScriptEntity(entity), data()
{
	data.floor_height = 0;

	set_data(entity);
	set_floor_height(data.floor_height);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

void CompoundEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_DEFORMABLE) || has_properties(entity, K_ENTITY_COMPOUND))
	{
		data.floor_height = static_cast<const ThornCompoundEntity&>(entity).floor_height;
	}
}

void CompoundEntity::set_floor_height(SINGLE height)
{
	floor_height = height;
}

GENRESULT CompoundEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_ICompoundControl, compound_control, result);
	query(component, IID_IIKControl, ik_control, result);
	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);
	query(component, IID_ISubtitleControl, subtitle_control, result);

	return finish_bind(result);
}

void CompoundEntity::release(void)
{
	geo_control.free();
	ik_control.free();
	compound_control.free();
	user_event_control.free();
	subtitle_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// CameraEntity
//--------------------------------------------------------------------------//

CameraEntity::CameraEntity(const ThornEntity& entity) : ScriptEntity(entity), data(), props()
{
	data.props.h_fov = 60.0f;
	data.props.near_plane = 0.1f;
	data.props.far_plane = 100000.0f;
	data.props.hvaspect = 4.0f / 3.0f;

	set_data(entity);
	set_properties(data.props);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

// As shipped: a monitor never takes the camera properties of what it is made
// from.
void CameraEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	remove_links();

	if (has_properties(entity, K_ENTITY_CAMERA))
	{
		data.props = static_cast<const ThornCameraEntity&>(entity).props;
	}
}

// A camera takes the monitors that show it along.
void CameraEntity::set_position(const Vector& position)
{
	ScriptEntity::set_position(position);

	if (data.m_entityType != K_ENTITY_MONITOR)
	{
		for (CameraEntity* link : links)
		{
			link->set_position(position);
		}
	}
}

void CameraEntity::set_orientation(const Matrix& orientation)
{
	ScriptEntity::set_orientation(orientation);

	if (data.m_entityType != K_ENTITY_MONITOR)
	{
		for (CameraEntity* link : links)
		{
			link->set_orientation(orientation);
		}
	}
}

void CameraEntity::set_properties(const ThornCameraProperties& p)
{
	props = p;

	if (camera_control)
	{
		camera_control->set_h_fov(props.h_fov);
		camera_control->set_v_to_h_aspect_ratio(props.hvaspect);
		camera_control->set_near_plane_distance(props.near_plane);
		camera_control->set_far_plane_distance(props.far_plane);
	}

	if (data.m_entityType != K_ENTITY_MONITOR)
	{
		for (CameraEntity* link : links)
		{
			link->set_properties(props);
		}
	}
}

bool CameraEntity::add_link(CameraEntity* entity)
{
	if (std::find(links.begin(), links.end(), entity) != links.end())
	{
		return false;
	}

	links.push_back(entity);

	return true;
}

bool CameraEntity::remove_link(CameraEntity* entity)
{
	const auto it = std::find(links.begin(), links.end(), entity);

	if (it == links.end())
	{
		return false;
	}

	links.erase(it);

	return true;
}

void CameraEntity::remove_links(void)
{
	for (CameraEntity* link : links)
	{
		link->remove_link(this);
	}

	links.clear();
}

GENRESULT CameraEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_ICameraControl, camera_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);
	query(component, IID_ISubtitleControl, subtitle_control, result);

	return finish_bind(result);
}

void CameraEntity::release(void)
{
	remove_links();

	camera_control.free();
	geo_control.free();
	user_event_control.free();
	subtitle_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// LightEntity
//--------------------------------------------------------------------------//

void init_light_entity(ThornLightEntity* entity)
{
	ThornLightProperties& props = entity->props;

	props.cutoff = 180.0f;
	props.on = TRUE;
	props.infinite = FALSE;
	props.range = 1000.0f;
	props.direction = Vector(0.0f, 0.0f, 1.0f);
	props.color.r = 255;
	props.color.g = 255;
	props.color.b = 255;

	D3DLIGHT8& light = props.d3d_light;

	memset(&light, 0, sizeof(light));

	light.Type = D3DLIGHT_SPOT;
	light.Diffuse.r = 1.0f;
	light.Diffuse.g = 1.0f;
	light.Diffuse.b = 1.0f;
	light.Diffuse.a = 1.0f;
	light.Range = props.range;
	light.Falloff = 1.0f;
	light.Phi = PI;
	light.Theta = PI * 0.8f;
	light.Attenuation0 = 0.0f;
	light.Attenuation1 = 0.0f;
	light.Attenuation2 = (SINGLE)(100.0 / (props.range * props.range));
}

LightEntity::LightEntity(const ThornEntity& entity) : ScriptEntity(entity), data(), props()
{
	init_light_entity(&data);

	set_data(entity);
	set_properties(data.props);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

void LightEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_LIGHT))
	{
		data.props = static_cast<const ThornLightEntity&>(entity).props;
	}
}

const ThornLightProperties& LightEntity::get_properties(void)
{
	if (d3d_light_control)
	{
		d3d_light_control->get_light(props.d3d_light);
		d3d_light_control->get_on(props.on);
		d3d_light_control->get_direction(props.direction);
	}
	else if (light_control)
	{
		light_control->get_color(props.color);
		light_control->get_direction(props.direction);
		light_control->get_range(props.range);
		light_control->get_cutoff(props.cutoff);
		light_control->get_infinite(props.infinite);
		light_control->get_on(props.on);

		compute_d3d_light(&props, &props.d3d_light);
	}

	return props;
}

// As shipped: what ILightControl gets is taken from the Direct3D light, and
// its cutoff is Phi times pi / 180 although Phi is in radians already.
void LightEntity::set_properties(const ThornLightProperties& p)
{
	props = p;

	if (d3d_light_control)
	{
		d3d_light_control->set_on(props.on);
		d3d_light_control->set_direction(props.direction);
		d3d_light_control->set_light(props.d3d_light);
	}

	if (light_control)
	{
		LightRGB color;

		color.r = (int)(props.d3d_light.Diffuse.r * 255.0);
		color.g = (int)(props.d3d_light.Diffuse.g * 255.0);
		color.b = (int)(props.d3d_light.Diffuse.b * 255.0);

		light_control->set_color(color);
		light_control->set_direction(props.direction);
		light_control->set_range(props.d3d_light.Range);

		if (props.d3d_light.Type == D3DLIGHT_POINT)
		{
			light_control->set_cutoff(-1.0f);
		}
		else
		{
			light_control->set_cutoff(props.d3d_light.Phi * MUL_DEG_TO_RAD);
		}

		light_control->set_infinite(props.d3d_light.Type == D3DLIGHT_DIRECTIONAL);
		light_control->set_on(props.on);
	}
}

GENRESULT LightEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_ILightControl, light_control, result);
	query(component, IID_ID3DLightControl, d3d_light_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);

	return finish_bind(result);
}

void LightEntity::release(void)
{
	light_control.free();
	d3d_light_control.free();
	geo_control.free();
	user_event_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// MarkerEntity
//--------------------------------------------------------------------------//

MarkerEntity::MarkerEntity(const ThornEntity& entity) : ScriptEntity(entity), data()
{
	set_data(entity);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

void MarkerEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);
}

GENRESULT MarkerEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);

	return finish_bind(result);
}

void MarkerEntity::release(void)
{
	geo_control.free();
	user_event_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// SoundEntity
//--------------------------------------------------------------------------//

SoundEntity::SoundEntity(const ThornEntity& entity) : ScriptEntity(entity), data(), props()
{
	data.props.attenuation = 0.0f;
	data.props.pan = 0.0f;
	data.props.dmin = 1.0f;
	data.props.dmax = 1.0e9f;
	data.props.ain = 360;
	data.props.aout = 360;
	data.props.atout = 0.0f;
	data.props.rmix = 0.0f;

	set_data(entity);
	set_properties(data.props);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

void SoundEntity::set_properties(const ThornAudioProperties& p)
{
	props = p;

	if (sound_control)
	{
		sound_control->set_properties(props, 0xFFFFFFFF);
	}
}

void SoundEntity::get_properties(ThornAudioProperties& p)
{
	if (sound_control)
	{
		sound_control->get_properties(props, 0xFFFFFFFF);
	}

	p = props;
}

void SoundEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_SOUND))
	{
		data.props = static_cast<const ThornSoundEntity&>(entity).props;
	}
}

GENRESULT SoundEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_ISoundControl, sound_control, result);
	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);
	query(component, IID_ISubtitleControl, subtitle_control, result);

	return finish_bind(result);
}

void SoundEntity::release(void)
{
	geo_control.free();
	sound_control.free();
	user_event_control.free();
	subtitle_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// MotionPathEntity
//--------------------------------------------------------------------------//

MotionPathEntity::MotionPathEntity(const ThornEntity& entity) : ScriptEntity(entity), data()
{
	data.props.path_type = NULL;
	data.props.path = NULL;
	props.path_type = NULL;
	props.path = NULL;

	set_data(entity);
	set_properties(data.props);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

MotionPathEntity::~MotionPathEntity(void)
{
	if (props.path)
	{
		props.path->Release();
	}

	if (data.props.path)
	{
		data.props.path->Release();
	}
}

// Takes over a path type and a counted reference to a path.
static void assign_path(MotionPathProps& dst, std::string& type, const MotionPathProps& src)
{
	dst.path_type = assign_string(type, src.path_type);

	// (the new path is counted first: it may be the old one)
	if (src.path)
	{
		src.path->AddRef();
	}

	if (dst.path)
	{
		dst.path->Release();
	}

	dst.path = src.path;
}

void MotionPathEntity::set_properties(const MotionPathProps& p)
{
	assign_path(props, path_type, p);

	if (props.path)
	{
		props.path->QueryInterface(IID_IMotionPath, motion_path);
	}
}

void MotionPathEntity::set_initial_properties(const MotionPathProps& p)
{
	assign_path(data.props, initial_path_type, p);
}

void MotionPathEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_MOTION_PATH))
	{
		set_initial_properties(static_cast<const ThornMotionPathEntity&>(entity).props);
	}
}

// As shipped: binding a component that is no path itself takes the path of
// the script away from the entity.
GENRESULT MotionPathEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_IMotionPath, motion_path, result);
	query(component, IID_IUserEventControl, user_event_control, result);

	return finish_bind(result);
}

void MotionPathEntity::release(void)
{
	motion_path.free();
	geo_control.free();
	user_event_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// SceneEntity
//--------------------------------------------------------------------------//

SceneEntity::SceneEntity(const ThornEntity& entity) : ScriptEntity(entity), data(), props()
{
	data.props.up = (Axis)K_AXIS_UNDEFINED;
	data.props.front = (Axis)K_AXIS_UNDEFINED;

	set_data(entity);
	set_properties(data.props, true);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

// As shipped: a sub-scene never takes the scene properties of what it is made
// from.
void SceneEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_SCENE))
	{
		data.props = static_cast<const ThornSceneEntity&>(entity).props;
		set_properties(data.props, true);
	}
}

const LightRGB& SceneEntity::get_ambient(void)
{
	if (light_control)
	{
		light_control->get_color(props.ambient);
	}

	return props.ambient;
}

void SceneEntity::set_fog(U32 fog_mask)
{
	if (fog_control)
	{
		if (fog_mask & (1 << K_FOG_ON))
		{
			fog_control->set_fog_on(props.fog.fogon);
		}

		if (fog_mask & ((1 << K_FOG_TABLE) | (1 << K_FOG_MODE)))
		{
			fog_control->set_fog_mode(props.fog.fogtable, props.fog.fogmode);
		}

		if (fog_mask & ((1 << K_FOG_START) | (1 << K_FOG_END) | (1 << K_FOG_DENSITY)))
		{
			fog_control->set_fog_range(props.fog.fogstart, props.fog.fogend, props.fog.fogdensity);
		}

		if (fog_mask & (1 << K_FOG_COLOR))
		{
			fog_control->set_fog_color(props.fog.fogcolor);
		}
	}
}

// The "up" and the "front" of a scene entity are those of the whole script.
void SceneEntity::set_properties(const SceneEntityProperties& p, bool ambient)
{
	props = p;

	if (scene_up)
	{
		*scene_up = props.up;
	}

	if (scene_front)
	{
		*scene_front = props.front;
	}

	if (light_control && ambient)
	{
		light_control->set_color(props.ambient);
	}
}

GENRESULT SceneEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_ILightControl, light_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);
	query(component, IID_IScriptControl, script_control, result);
	query(component, IID_IFogControl, fog_control, result);
	query(component, IID_IReverbControl, reverb_control, result);
	query(component, IID_ISubtitleControl, subtitle_control, result);

	result = finish_bind(result);

	if (data.props.front == (Axis)K_AXIS_UNDEFINED)
	{
		data.props.front = kNZAxis;
		props.front = kNZAxis;
	}

	if (data.props.up == (Axis)K_AXIS_UNDEFINED)
	{
		data.props.up = kYAxis;
		props.up = kYAxis;
	}

	return result;
}

// As shipped: the reverb control stays.
void SceneEntity::release(void)
{
	geo_control.free();
	light_control.free();
	user_event_control.free();
	script_control.free();
	fog_control.free();
	subtitle_control.free();
	bound = false;
}

//--------------------------------------------------------------------------//
// PSysEntity
//--------------------------------------------------------------------------//

PSysEntity::PSysEntity(const ThornEntity& entity) : ScriptEntity(entity), data()
{
	data.sparam = 0.0f;
	sparam = 0.0f;

	set_data(entity);

	set_position(initial_position);
	set_orientation(initial_orientation);
}

void PSysEntity::set_sparam(SINGLE value)
{
	sparam = value;

	if (psys_control)
	{
		psys_control->set_sparam(sparam);
	}
}

void PSysEntity::set_data(const ThornEntity& entity)
{
	set_common_data(entity);

	if (has_properties(entity, K_ENTITY_PSYS))
	{
		data.sparam = static_cast<const ThornPSysEntity&>(entity).sparam;
	}
}

GENRESULT PSysEntity::bind(IDAComponent* component)
{
	GENRESULT result = GR_GENERIC;

	query(component, IID_IGeoTransformControl, geo_control, result);
	query(component, IID_IPSysControl, psys_control, result);
	query(component, IID_IUserEventControl, user_event_control, result);

	return finish_bind(result);
}

void PSysEntity::release(void)
{
	geo_control.free();
	psys_control.free();
	user_event_control.free();
	bound = false;
}
