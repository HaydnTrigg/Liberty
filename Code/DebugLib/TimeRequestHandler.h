#pragma once

#ifndef TIMEREQUESTHANDLER_H
#define TIMEREQUESTHANDLER_H

#include "DebugLib.h"
#include "IHTTP.h"

/*
 * TimeRequestHandler.h
 *
 * The DACOM "TimeReqeustHandler" component (the name is misspelt in the
 * shipped DLL): a sample request handler for the HTTP server (see IHTTP.h)
 * that answers every request with the current date and time. A plain DACOM
 * component (the IDAComponent plumbing is supplied by the DAComponent<>
 * wrapper); the registration hooks are Register_/Shutdown_TimeRequestHandler
 * in TimeRequestHandler.cpp.
 */

struct TimeRequestHandler : public IHTTPRequestHandler
{
	BEGIN_DACOM_MAP_INBOUND(TimeRequestHandler)
	DACOM_INTERFACE_ENTRY2(IID_IHTTPRequestHandler, IHTTPRequestHandler)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IHTTPRequestHandler)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IHTTPRequestHandler methods ***

	DEFMETHOD(HandleRequest)(ICharStream* stream, const C8* request) override;
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_TimeRequestHandler();
	DEBUGLIB_DEC void Shutdown_TimeRequestHandler();
}

#endif // TIMEREQUESTHANDLER_H
