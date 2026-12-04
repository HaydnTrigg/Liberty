#include <Common/ObjectType.h>

#include "ContentClasses.h"
#include "GcsClasses.h"
#include "PlayerClasses.h"

/*
 * TradelaneActivate.cpp
 *
 * SpaceSupport's answers to a ship's request for a trade lane ring
 * (CONTROLLER_MSG_LANE_REQUEST) and to its end (CONTROLLER_MSG_LANE_CANCEL).
 * The lane responses are the numbers of the dock responses.
 */

void SpaceSupport::deactivate_lane(LaneRequestMessage* request)
{
	pub::SpaceObj::Activate(request->target, false, request->ship);
}

// DOCK (no answer) if the object is not a trade lane ring, ACCESS_DENIED if
// the player may not fly that part of the lane; otherwise PROCEED_DOCK, the
// lane's comm sequence and the ring switched on.
void SpaceSupport::request_lane(LaneRequestMessage* request)
{
	unsigned int type;
	pub::SpaceObj::GetType(request->target, type);

	int response = DOCK;
	if (type & OBJ_TRADELANE_RING)
	{
		MPlayer* player = FindPlayerByShip(request->ship);
		if (player != nullptr)
		{
			const int result = player->check_trade_lane(request->target, request->param);
			if (result == 1 || result == 2)
			{
				response = ACCESS_DENIED;
			}
		}

		if (response == DOCK)
		{
			response = PROCEED_DOCK;
			GcsDockEvent event(GetSystemInfo(request->system), request->target, request->ship, response);
			GcsManager::instance.handle(&event);
		}
	}

	pub::SpaceObj::LaneResponse(request->ship, response);
	if (response == PROCEED_DOCK)
	{
		pub::SpaceObj::Activate(request->target, true, request->ship);
	}
}
