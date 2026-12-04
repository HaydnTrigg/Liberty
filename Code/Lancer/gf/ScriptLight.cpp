#include "gf/ScriptLight.h"
#include "gf/ScriptSequence.h"

/*
 * gf/ScriptLight.cpp
 *
 * The light entities of a script and the table of their scene lights: up to
 * 64, each on or off as its script sets it. The rooms light their objects
 * with the lights that are on (GetSceneLight). A light reference forwards to
 * the light entity of its name in the running script sequences.
 */

namespace
{
	constexpr int MAX_SCENE_LIGHTS = 64;

	// The table; plain data, zero before any code runs.
	struct SceneLights
	{
		// The first free entry (-1: the table is full).
		int add(SceneLight* scene_light, bool lit)
		{
			for (int i = 0; i < MAX_SCENE_LIGHTS; i++)
			{
				if (light[i] == nullptr)
				{
					light[i] = scene_light;
					on[i] = lit;
					return i;
				}
			}
			return -1;
		}

		SceneLight*		light[MAX_SCENE_LIGHTS];
		bool			on[MAX_SCENE_LIGHTS];
	};

	SceneLights sceneLights;
}

int GetSceneLightCount()
{
	return MAX_SCENE_LIGHTS;
}

SceneLight* GetSceneLight(int index)
{
	if (sceneLights.on[index])
	{
		return sceneLights.light[index];
	}
	return nullptr;
}

Thorn_Light::Thorn_Light(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	const ThornLightProperties& props = static_cast<const ThornLightEntity&>(entity).props;
	Csys frame;
	frame.init(entity.m_position, entity.m_orientation);

	light = CreateSceneLight(frame, props.d3d_light, props.direction, entity.m_lightGroup);
	orientation = frame.orient;
	direction = props.direction;
	slot = sceneLights.add(light, props.on != 0);
}

void Thorn_Light::stop()
{
	if (slot != -1)
	{
		sceneLights.light[slot] = nullptr;
		sceneLights.on[slot] = false;
		slot = -1;
	}
	DestroySceneLight(light);
}

GENRESULT Thorn_Light::set_position(const Vector& position)
{
	if (light->light != nullptr)
	{
		light->light->set_position(position);
	}
	return GR_OK;
}

GENRESULT Thorn_Light::set_orientation(const Matrix& orientation)
{
	this->orientation = orientation;
	orient_light();
	return GR_OK;
}

GENRESULT Thorn_Light::set_transform(const Transform& transform)
{
	if (light->light != nullptr)
	{
		light->light->set_position(transform.translation);
	}
	orientation = transform;
	orient_light();
	return GR_OK;
}

GENRESULT Thorn_Light::get_position(Vector& position)
{
	if (light->light != nullptr)
	{
		position = light->light->transform.translation;
	}
	return GR_OK;
}

GENRESULT Thorn_Light::get_orientation(Matrix& orientation)
{
	orientation = this->orientation;
	return GR_OK;
}

GENRESULT Thorn_Light::get_transform(Transform& transform)
{
	if (light->light != nullptr)
	{
		transform.translation = light->light->transform.translation;
	}
	static_cast<Matrix&>(transform) = orientation;
	return GR_OK;
}

GENRESULT Thorn_Light::set_on(BOOL32 on)
{
	if (slot != -1)
	{
		sceneLights.on[slot] = on != 0;
	}
	return GR_OK;
}

GENRESULT Thorn_Light::set_direction(const Vector& direction)
{
	this->direction = direction;
	orient_light();
	return GR_OK;
}

GENRESULT Thorn_Light::set_light(const D3DLIGHT8& values)
{
	if (light->light != nullptr)
	{
		light->light->set_light(values);
	}
	return GR_OK;
}

GENRESULT Thorn_Light::get_on(BOOL32& on)
{
	on = FALSE;
	if (slot != -1)
	{
		on = sceneLights.on[slot];
	}
	return GR_OK;
}

GENRESULT Thorn_Light::get_direction(Vector& direction)
{
	direction = this->direction;
	return GR_OK;
}

GENRESULT Thorn_Light::get_light(D3DLIGHT8& values)
{
	if (light->light != nullptr)
	{
		values = light->light->light;
	}
	return GR_OK;
}

Thorn_LightReference::Thorn_LightReference(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	reference = scriptSequences.find(K_ENTITY_LIGHT, entity.m_label);
	if (reference == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: invalid light reference to name %s", __FILE__, __LINE__, entity.m_label);
	}
}

INSTANCE_INDEX Thorn_LightReference::get_instance()
{
	if (reference != nullptr)
	{
		return reference->get_instance();
	}
	return -1;
}

GENRESULT Thorn_LightReference::get_position(Vector& position)
{
	if (reference != nullptr)
	{
		return reference->get_position(position);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::get_orientation(Matrix& orientation)
{
	if (reference != nullptr)
	{
		return reference->get_orientation(orientation);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::set_on(BOOL32 on)
{
	if (reference != nullptr)
	{
		return reference->set_on(on);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::set_direction(const Vector& direction)
{
	if (reference != nullptr)
	{
		return reference->set_direction(direction);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::set_light(const D3DLIGHT8& values)
{
	if (reference != nullptr)
	{
		return reference->set_light(values);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::get_on(BOOL32& on)
{
	if (reference != nullptr)
	{
		return reference->get_on(on);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::get_direction(Vector& direction)
{
	if (reference != nullptr)
	{
		return reference->get_direction(direction);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_LightReference::get_light(D3DLIGHT8& values)
{
	if (reference != nullptr)
	{
		return reference->get_light(values);
	}
	return GR_GENERIC;
}
