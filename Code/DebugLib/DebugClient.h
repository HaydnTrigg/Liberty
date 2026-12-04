#pragma once

#ifndef DEBUGCLIENT_H
#define DEBUGCLIENT_H

#include "DebugLib.h"
#include "DebugConnection.h"
#include "IDebug.h"

#include <memory>

/*
 * DebugClient.h
 *
 * The DACOM "DebugClient" component: connects to a debug server and
 * exchanges messages with it (see IDebug.h). A plain DACOM component (the
 * IDAComponent plumbing is supplied by the DAComponent<> wrapper); the
 * registration hooks are Register_/Shutdown_DebugClient in DebugClient.cpp.
 */

struct DebugClient : public IDebugClient
{
	BEGIN_DACOM_MAP_INBOUND(DebugClient)
	DACOM_INTERFACE_ENTRY2(IID_IDebugClient, IDebugClient)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IDebugClient)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IDebugClient methods ***

	DEFMETHOD(Connect)(const C8* host, U16 port) override;
	DEFMETHOD(Disconnect)(void) override;
	DEFMETHOD(Update)(void) override;
	DEFMETHOD(Send)(IDebugMessage* message) override;
	DEFMETHOD(Receive)(IDebugMessage** message) override;

protected:

	std::unique_ptr<DebugConnection> connection;	// NULL when not connected
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_DebugClient();
	DEBUGLIB_DEC void Shutdown_DebugClient();
}

#endif // DEBUGCLIENT_H
