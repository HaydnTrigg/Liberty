#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialBatcher.h>

#include "cmn/MaterialBatcher.h"
#include "gf/RoomControl.h"

/*
 * cmn/MaterialBatcher.cpp
 *
 * The material batcher's callback while a room is drawn: before each batched
 * draw it turns the fog off and lets the room light the object the draw
 * belongs to (the batcher's client values: the object, the room).
 */

#define IID_IMaterialBatcherEvents DACOM_MAKE_IID("IMaterialBatcherEvents")

struct BatcherEventHandler : public IMaterialBatcherCallback
{
	BEGIN_DACOM_MAP_INBOUND(BatcherEventHandler)
		DACOM_INTERFACE_ENTRY2(IID_IMaterialBatcherEvents, IMaterialBatcherCallback)
	END_DACOM_MAP()

	DEFMETHOD(begin_bin)(U32) override
	{
		return GR_OK;
	}

	DEFMETHOD(end_bin)(U32) override
	{
		return GR_OK;
	}

	// object: the room's object the draw belongs to; room: the room.
	DEFMETHOD(begin_primitive)(IMaterial*, uintptr_t object, uintptr_t room) override
	{
		DALib::Pipeline->set_render_state(D3DRS_FOGENABLE, FALSE);
		if (object != 0)
		{
			reinterpret_cast<RoomObject*>(room)->light_object(reinterpret_cast<SupportObject*>(object));
		}
		return GR_OK;
	}

	DEFMETHOD(end_primitive)(IMaterial*, uintptr_t, uintptr_t) override
	{
		return GR_OK;
	}
};

static DAComponent<BatcherEventHandler> batcherEvents;

void BatcherEvents_Enable()
{
	if (DALib::MaterialBatcher != nullptr)
	{
		DALib::MaterialBatcher->set_bin_priority(1, 1);
		DALib::MaterialBatcher->set_callback(&batcherEvents);
	}
}

void BatcherEvents_Disable()
{
	if (DALib::MaterialBatcher != nullptr)
	{
		DALib::MaterialBatcher->flush(TRUE);
		DALib::MaterialBatcher->set_callback(nullptr);
		DALib::MaterialBatcher->set_bin_priority(1, -1);
	}
}

void BatcherEvents_SetObject(RoomObject* room, SupportObject* object)
{
	if (DALib::MaterialBatcher != nullptr)
	{
		DALib::MaterialBatcher->set_client_value0(reinterpret_cast<uintptr_t>(object));
		DALib::MaterialBatcher->set_client_value1(reinterpret_cast<uintptr_t>(room));
	}
}

void BatcherEvents_ClearObject()
{
	if (DALib::MaterialBatcher != nullptr)
	{
		DALib::MaterialBatcher->set_client_value0(0);
		DALib::MaterialBatcher->set_client_value1(0);
	}
}
