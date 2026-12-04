#include <bit>

#include <Common/RtcSlider.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Sound/ISoundManager.h>

#include "Config.h"
#include "cmn/OpenGL.h"
#include "gf/ScriptScene.h"

/*
 * gf/ScriptScene.cpp
 *
 * The scene entity of a script: the scenes' fog (one for all scenes; the
 * rooms set it on the render pipeline with SceneFog_Apply), the sound
 * manager's reverb and the scene's ambient light.
 */

namespace
{
	// The fog of the scenes; constant data, set before any code runs.
	struct SceneFog
	{
		void reset()
		{
			*this = SceneFog();
		}

		// On, the effects and the nebulae shown in the options, and table
		// fog only where the device does W fog.
		bool is_active() const
		{
			bool active = on && GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_NEBULA);
			if (active && table_mode != 0)
			{
				U32 w = 0;
				DALib::Pipeline->query_device_ability(RP_A_FOG_W, &w);
				active = w != 0;
			}
			return active;
		}

		void apply() const
		{
			const U32 active = is_active();
			if (active)
			{
				DALib::Pipeline->set_render_state(D3DRS_FOGENABLE, active);
				DALib::Pipeline->set_render_state(D3DRS_FOGCOLOR, color);
				DALib::Pipeline->set_render_state(D3DRS_FOGSTART, std::bit_cast<DWORD>(start));
				DALib::Pipeline->set_render_state(D3DRS_FOGEND, std::bit_cast<DWORD>(end));
				DALib::Pipeline->set_render_state(D3DRS_FOGDENSITY, std::bit_cast<DWORD>(density));
				DALib::Pipeline->set_render_state(D3DRS_FOGTABLEMODE, table_mode);
				DALib::Pipeline->set_render_state(D3DRS_FOGVERTEXMODE, vertex_mode);
			}
			else
			{
				glDisable(GL_FOG);
			}
		}

		bool		on = false;
		U32			color = 0;			// 0x00RRGGBB
		SINGLE		start = 0;
		SINGLE		end = 0;
		SINGLE		density = 0;
		U32			table_mode = 0;		// D3DFOGMODE (0: vertex fog)
		U32			vertex_mode = 0;
	};

	SceneFog fog;
}

Thorn_Scene::Thorn_Scene(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	ambient = static_cast<const ThornSceneEntity&>(entity).props.ambient;
}

GENRESULT Thorn_Scene::set_fog_on(bool on)
{
	const bool enabled = RtcSlider::is_enabled("fog");
	fog.on = on && enabled;
	return GR_OK;
}

// Whether the fog is active, not only on.
GENRESULT Thorn_Scene::get_fog_on(bool& on)
{
	on = fog.is_active();
	return GR_OK;
}

GENRESULT Thorn_Scene::set_fog_color(const LightRGB& color)
{
	fog.color = (color.r & 0xFF) << 16 | (color.g & 0xFF) << 8 | (color.b & 0xFF);
	return GR_OK;
}

GENRESULT Thorn_Scene::get_fog_color(LightRGB& color)
{
	color.r = (fog.color >> 16) & 0xFF;
	color.g = (fog.color >> 8) & 0xFF;
	color.b = fog.color & 0xFF;
	return GR_OK;
}

GENRESULT Thorn_Scene::set_fog_range(SINGLE start, SINGLE end, SINGLE density)
{
	fog.start = start;
	fog.end = end;
	fog.density = density;
	return GR_OK;
}

GENRESULT Thorn_Scene::get_fog_range(SINGLE& start, SINGLE& end, SINGLE& density)
{
	start = fog.start;
	end = fog.end;
	density = fog.density;
	return GR_OK;
}

// Table or vertex fog of that mode.
GENRESULT Thorn_Scene::set_fog_mode(bool table, U32 mode)
{
	if (table)
	{
		fog.table_mode = mode;
		fog.vertex_mode = 0;
	}
	else
	{
		fog.table_mode = 0;
		fog.vertex_mode = mode;
	}
	return GR_OK;
}

GENRESULT Thorn_Scene::get_fog_mode(bool& table, U32& mode)
{
	if (fog.vertex_mode != 0)
	{
		table = false;
		mode = fog.vertex_mode;
	}
	else
	{
		table = true;
		mode = fog.table_mode;
	}
	return GR_OK;
}

GENRESULT Thorn_Scene::set_fog_properties(const ThornFogProperties& props)
{
	set_fog_on(props.fogon);
	set_fog_color(props.fogcolor);
	set_fog_range(props.fogstart, props.fogend, props.fogdensity);
	set_fog_mode(props.fogtable, props.fogmode);
	return GR_OK;
}

GENRESULT Thorn_Scene::get_fog_properties(ThornFogProperties& props)
{
	get_fog_on(props.fogon);
	get_fog_color(props.fogcolor);
	get_fog_range(props.fogstart, props.fogend, props.fogdensity);
	get_fog_mode(props.fogtable, props.fogmode);
	return GR_OK;
}

GENRESULT Thorn_Scene::set_ambient(const LightRGB& ambient)
{
	this->ambient = ambient;
	return GR_OK;
}

GENRESULT Thorn_Scene::get_ambient(LightRGB& ambient)
{
	ambient = this->ambient;
	return GR_OK;
}

GENRESULT Thorn_Scene::set_reverb(U32 env, SINGLE vol, SINGLE decay, SINGLE damping)
{
	if (DALib::Sound != nullptr)
	{
		DALib::Sound->set_master_reverb(env, vol, decay, damping);
	}
	return GR_OK;
}

GENRESULT Thorn_Scene::get_reverb(U32& env, SINGLE& vol, SINGLE& decay, SINGLE& damping)
{
	if (DALib::Sound != nullptr)
	{
		DALib::Sound->get_master_reverb(&env, &vol, &decay, &damping);
	}
	return GR_OK;
}

void SceneFog_Reset()
{
	fog.reset();
}

bool SceneFog_IsOn()
{
	return fog.is_active();
}

void SceneFog_Apply()
{
	fog.apply();
}
