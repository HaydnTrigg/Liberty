#include <Common/BaseWatcher.h>
#include <Common/Common.h>
#include <Common/IObjRW.h>
#include <DACOM/DACOM.h>
#include <DACOM/TComponent.h>
#include <DALib/DALib.h>
#include <Server/IServer.h>
#include <THORN/ThornInterface.h>
#include <x86math/3dMath.h>

#include "cmn/Letterbox.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/Space.h"
#include "space/scriptcam.h"

/*
 * space/scriptcam.cpp
 *
 * The camera of space that a Thorn script moves (thorn.dll's IScriptEngine,
 * made when the camera becomes the view): the script's camera entity (the
 * monitor) is bound to a control that keeps the position and orientation the
 * script sets, its "main_object" entity to a control that reports a game
 * object's position and orientation in the script's frame. While it is the
 * view the letterbox is on and the player's ship is invincible; the view is
 * done when the script is complete.
 */

struct DACom_GTC : public IGeoTransformControl
{
	BEGIN_DACOM_MAP_INBOUND(DACom_GTC)
	DACOM_INTERFACE_ENTRY2(IID_IGeoTransformControl, IGeoTransformControl)
	END_DACOM_MAP()
};

// What the script sets: the camera's position and orientation in the
// script's frame.
struct SCGeoTransformControl final : public DAComponent<DACom_GTC>
{
	DEFMETHOD(set_position)(const Vector& value) override
	{
		position = value;
		return GR_OK;
	}

	DEFMETHOD(set_orientation)(const Matrix& value) override
	{
		orientation = value;
		return GR_OK;
	}

	DEFMETHOD(get_position)(Vector& value) override
	{
		value = position;
		return GR_OK;
	}

	DEFMETHOD(get_orientation)(Matrix& value) override
	{
		value = orientation;
		return GR_OK;
	}

	Vector position;
	Matrix orientation;
};

// A game object as the script sees it, in the script's frame. The script
// cannot move it.
struct GameObjectGeoTransformControl final : public DAComponent<DACom_GTC>
{
	DEFMETHOD(set_position)(const Vector& value) override
	{
		return GR_OK;
	}

	DEFMETHOD(set_orientation)(const Matrix& value) override
	{
		return GR_OK;
	}

	DEFMETHOD(get_position)(Vector& value) override
	{
		if (object.get() != nullptr)
		{
			world.translation = object.get()->get_position();
		}
		value = frame.inverse_rotate_translate(world.translation);
		return GR_OK;
	}

	DEFMETHOD(get_orientation)(Matrix& value) override
	{
		if (object.get() != nullptr)
		{
			static_cast<Matrix&>(world) = object.get()->get_orientation();
		}
		value = static_cast<const Matrix&>(frame).get_transpose() * static_cast<const Matrix&>(world);
		return GR_OK;
	}

	Watcher<IObjRW> object;
	Transform frame;					// the script's frame in the world
	Transform world;					// the object's, as last seen
};

ScriptCamera::ScriptCamera()
{
	engine = nullptr;
	camera_control = new SCGeoTransformControl;
	object_control = new GameObjectGeoTransformControl;
	camera_entity = -1;
	object_entity = -1;
}

ScriptCamera::~ScriptCamera()
{
	delete camera_control;
	delete object_control;
}

void ScriptCamera::release_script()
{
	if (engine == nullptr)
	{
		return;
	}

	if (camera_entity != -1)
	{
		engine->release_entity(camera_entity);
		camera_entity = -1;
	}
	if (object_entity != -1)
	{
		engine->release_entity(object_entity);
		object_entity = -1;
	}
	engine->Release();
	engine = nullptr;
	name = "";
	object_control->object.clear();
}

void ScriptCamera::set_script(const char* script, IObjRW* object, const Transform* script_frame)
{
	release_script();
	object_control->object = object;
	name = script;
	if (script_frame != nullptr)
	{
		frame = *script_frame;
	}
}

// The script is loaded and started; false (the view stays as it was) if it
// cannot be loaded.
bool ScriptCamera::activate(const ViewRect* pane)
{
	IDAComponent* component = nullptr;
	AGGDESC desc(CLSID_ScriptEngine);
	DALib::Dacom->CreateInstance(&desc, reinterpret_cast<void**>(&component));
	component->QueryInterface(IID_IScriptEngine, reinterpret_cast<void**>(&engine));
	component->Release();

	object_control->frame = frame;
	const char* file = GetFullFilename(name);
	if (engine->load_script(file) != GR_OK)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: ScriptCamera load failed: %s\n", __FILE__, __LINE__, file);
		return false;
	}

	int count = engine->get_entity_count();
	for (int i = 0; i < count; i++)
	{
		if (engine->get_entity_data_by_index(i)->m_entityType == K_ENTITY_MONITOR)
		{
			engine->bind_entity(i, camera_control);
			camera_entity = i;
		}
		if (ThornGetUserString(engine, i, "main_object") != nullptr)
		{
			engine->bind_entity(i, object_control);
			object_entity = i;
		}
	}
	engine->start(0);

	bool result = GameCamera::activate(pane);
	Letterbox_Set(1.0f, 3.0f);
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		g_pServer->SPRequestInvincibility(player->get_id(), true, INVINCIBILITY_CUT_SCENE, clientID);
	}
	return result;
}

void ScriptCamera::deactivate()
{
	release_script();
	GameCamera::deactivate();
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		g_pServer->SPRequestInvincibility(player->get_id(), false, INVINCIBILITY_CUT_SCENE, clientID);
	}
	Letterbox_Set(0.0f, 3.0f);
}

// The camera where the script has it.
void ScriptCamera::update(float dt)
{
	if (engine == nullptr)
	{
		return;
	}

	engine->update(static_cast<S32>(dt * 1000.0));
	Vector position;
	camera_control->get_position(position);
	Matrix orientation;
	camera_control->get_orientation(orientation);
	set_transform(frame * Transform(orientation, position));
}

bool ScriptCamera::is_finished()
{
	if (engine == nullptr)
	{
		return true;
	}
	return engine->get_current_state() == K_THORN_COMPLETE;
}
