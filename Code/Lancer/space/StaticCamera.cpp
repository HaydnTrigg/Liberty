#include <Server/IServer.h>

#include "Interface/KeyMap.h"
#include "cmn/Letterbox.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/Space.h"
#include "space/StaticCamera.h"

/*
 * space/StaticCamera.cpp
 *
 * The static camera of space: the cut scene views the server places. While
 * it is the view the letterbox is on and the player's ship is invincible;
 * USER_CANCEL goes back to the player's view. (Space makes the camera and
 * places it.)
 */

bool StaticCamera::activate(const ViewRect* pane)
{
	bool result = GameCamera::activate(pane);
	Letterbox_Set(1.0f, 3.0f);
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		g_pServer->SPRequestInvincibility(player->get_id(), true, INVINCIBILITY_CUT_SCENE, clientID);
	}
	return result;
}

void StaticCamera::deactivate()
{
	GameCamera::deactivate();
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		g_pServer->SPRequestInvincibility(player->get_id(), false, INVINCIBILITY_CUT_SCENE, clientID);
	}
	Letterbox_Set(0.0f, 3.0f);
}

int StaticCamera::handle_key_event(const int* event)
{
	if (*event == USER_CANCEL)
	{
		Space_SetCamera("player");
	}
	return 0;
}
