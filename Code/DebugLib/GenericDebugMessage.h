#pragma once

#ifndef GENERICDEBUGMESSAGE_H
#define GENERICDEBUGMESSAGE_H

#include "DebugLib.h"
#include "IDebug.h"

#include <memory>

/*
 * GenericDebugMessage.h
 *
 * The DACOM "GenericDebugMessage" component: the message class a debug
 * connection falls back to when no component of the name of an incoming
 * message is registered (see IDebug.h). It just keeps the data, and goes
 * back out under its own name. A plain DACOM component (the IDAComponent
 * plumbing is supplied by the DAComponent<> wrapper); the registration hooks
 * are Register_/Shutdown_GenericDebugMessage in GenericDebugMessage.cpp.
 */

struct GenericDebugMessage : public IDebugMessage
{
	BEGIN_DACOM_MAP_INBOUND(GenericDebugMessage)
	DACOM_INTERFACE_ENTRY2(IID_IDebugMessage, IDebugMessage)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDebugMessage)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IDebugMessage methods ***

	DEFMETHOD_(const C8*, GetName)(void) override;
	DEFMETHOD(GetSize)(U32* size) override;
	DEFMETHOD(GetData)(void* buffer, U32 bufferSize, U32* size) override;
	DEFMETHOD(SetData)(const void* data, U32 size) override;

protected:

	std::unique_ptr<C8[]>	data;
	U32						size = 0;
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_GenericDebugMessage();
	DEBUGLIB_DEC void Shutdown_GenericDebugMessage();
}

#endif // GENERICDEBUGMESSAGE_H
