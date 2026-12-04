#include <Alchemy/IAlchemy.h>
#include <Common/CacheString.h>

#include "cmn/VisEffectArch.h"
#include "gf/ScriptPsys.h"
#include "gf/ShipObject.h"

/*
 * gf/ScriptPsys.cpp
 *
 * The particle system entities of a script: an Alchemy effect of a
 * [VisEffect] archetype in a frame of its own, started, stopped and advanced
 * by the script. The player's engine entity forwards to the engines of the
 * player's ship in the room.
 */

Thorn_Psys::Thorn_Psys(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	arch = nullptr;
	frame.set_identity();
	sparam = 0;
}

void Thorn_Psys::stop()
{
	stop_psys();
	if (arch != nullptr)
	{
		arch->Release();
	}
}

void Thorn_Psys::draw(ICamera* camera)
{
	effect.draw(camera);
}

void Thorn_Psys::set_effect(const char* name)
{
	arch = VisEffectArch_Find(CacheString(name));
	if (arch != nullptr)
	{
		arch->AddRef();
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Thorn_Psys: Failed to find [VisEffect] %s.", __FILE__, __LINE__, name);
	}
}

GENRESULT Thorn_Psys::set_position(const Vector& position)
{
	frame.pos = position;
	return GR_OK;
}

GENRESULT Thorn_Psys::set_orientation(const Matrix& orientation)
{
	frame.orient = orientation;
	return GR_OK;
}

GENRESULT Thorn_Psys::set_transform(const Transform& transform)
{
	frame.set_transform(transform);
	return GR_OK;
}

GENRESULT Thorn_Psys::get_position(Vector& position)
{
	position = frame.pos;
	return GR_OK;
}

GENRESULT Thorn_Psys::get_orientation(Matrix& orientation)
{
	orientation = frame.orient;
	return GR_OK;
}

GENRESULT Thorn_Psys::get_transform(Transform& transform)
{
	transform = frame.get_transform();
	return GR_OK;
}

GENRESULT Thorn_Psys::start_psys()
{
	if (arch != nullptr)
	{
		effect.start(arch);
	}
	return GR_OK;
}

GENRESULT Thorn_Psys::stop_psys()
{
	effect.stop();
	return GR_OK;
}

// The effect moved to the frame and advanced by the time step.
GENRESULT Thorn_Psys::update_psys(U32 deltaTime)
{
	const SINGLE seconds = static_cast<SINGLE>(static_cast<int>(deltaTime) * 0.001);
	if (effect.effect != nullptr)
	{
		const Transform transform = frame.get_transform();
		effect.effect->set_transform(1, &transform);
		effect.effect->update_transforms(seconds);
		effect.effect->update(seconds);
	}
	return GR_OK;
}

GENRESULT Thorn_Psys::set_sparam(SINGLE sparam)
{
	this->sparam = sparam;
	if (effect.effect != nullptr)
	{
		effect.effect->set_sparam(sparam);
	}
	return GR_OK;
}

GENRESULT Thorn_Psys::get_sparam(SINGLE& sparam)
{
	sparam = this->sparam;
	return GR_OK;
}

Thorn_PlayerEnginePsys::Thorn_PlayerEnginePsys(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	sparam = 0;
}

void Thorn_PlayerEnginePsys::stop()
{
	stop_psys();
}

// No instance of its own (the shipped code returned GR_NOT_IMPLEMENTED).
INSTANCE_INDEX Thorn_PlayerEnginePsys::get_instance()
{
	return -1;
}

GENRESULT Thorn_PlayerEnginePsys::start_psys()
{
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->start_engines();
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEnginePsys::stop_psys()
{
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->stop_engines();
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEnginePsys::set_sparam(SINGLE sparam)
{
	this->sparam = sparam;
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->set_engine_sparam(sparam);
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEnginePsys::get_sparam(SINGLE& sparam)
{
	sparam = this->sparam;
	return GR_OK;
}
