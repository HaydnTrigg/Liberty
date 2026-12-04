#include <Common/Common.h>
#include <x86math/3dMath.h>

#include "cmn/FadeToBlack.h"
#include "cmn/Letterbox.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/Space.h"
#include "space/StaticDockingCamera.h"

/*
 * space/StaticDockingCamera.cpp
 *
 * The camera of a dock: it stands where the dock's camera hardpoint is and
 * looks at the player's ship, with the letterbox in. Started for a time
 * (fade_out), it fades to black that long before the time is up - the fade
 * takes fadeTime.
 */

StaticDockingCamera::StaticDockingCamera()
{
	fading = false;
	duration = 0.0f;
	elapsed = 0.0f;
}

bool StaticDockingCamera::activate(const ViewRect* pane)
{
	bool result = GameCamera::activate(pane);
	Letterbox_Set(1.0f, 3.0f);
	fading = false;
	return result;
}

void StaticDockingCamera::deactivate()
{
	GameCamera::deactivate();
	Letterbox_Set(0.0f, 3.0f);
	fading = false;
}

// The HUD's steering is reset with the view.
void StaticDockingCamera::set_target(IObjRW* object)
{
	HUD_ResetDirection();
	HUD_StrafeBurst(0);
	target = object;
}

void StaticDockingCamera::update(float dt)
{
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		Vector position = player->get_position();
		Matrix orientation = LookMatrixYup(position - get_position());
		set_transform(Transform(orientation, get_position()));
	}

	if (fading)
	{
		elapsed += dt;
		if (duration - elapsed < fadeTime)
		{
			fading = false;
			FadeToBlack_FadeOut();
		}
	}
}

void StaticDockingCamera::fade_out(float time)
{
	fading = true;
	duration = time;
	elapsed = 0.1f;
}
