#pragma once

#ifndef DEBUGSERVER_H
#define DEBUGSERVER_H

#include "DebugLib.h"
#include "DebugConnection.h"
#include "IDebug.h"

#include <TSmartPointer.h>		// COMPTR

#include <list>
#include <memory>
#include <utility>

/*
 * DebugServer.h
 *
 * The DACOM "DebugServer" component: listens on a TCP port for debug clients
 * and exchanges messages with them (see IDebug.h). A plain DACOM component
 * (the IDAComponent plumbing is supplied by the DAComponent<> wrapper); the
 * registration hooks are Register_/Shutdown_DebugServer in DebugServer.cpp.
 */

struct DebugServer : public IDebugServer, public IDebugServer2
{
	// As shipped, there is no entry for IID_IDAComponent.
	BEGIN_DACOM_MAP_INBOUND(DebugServer)
	DACOM_INTERFACE_ENTRY2(IID_IDebugServer, IDebugServer)
	DACOM_INTERFACE_ENTRY2(IID_IDebugServer2, IDebugServer2)
	END_DACOM_MAP()

	DebugServer();
	~DebugServer();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IDebugServer methods ***

	DEFMETHOD(Open)(U16 port, S32 maxConnections) override;
	DEFMETHOD(Close)(void) override;
	DEFMETHOD(Update)(void) override;
	DEFMETHOD(GetNumConnections)(U32* count) override;
	DEFMETHOD(Send)(IDebugMessage* message) override;
	DEFMETHOD(Receive)(IDebugMessage** message) override;

	// *** IDebugServer2 methods ***

	DEFMETHOD(GetConnectionID)(S32 index, U32* connectionID) override;
	DEFMETHOD(SendTo)(IDebugMessage* message, U32 connectionID) override;
	DEFMETHOD(ReceiveFrom)(IDebugMessage** message, U32* connectionID) override;
	DEFMETHOD(SetNotifier)(IDAComponent* component, IDebugServerNotifier** previous) override;

protected:

	typedef std::list<std::unique_ptr<DebugConnection>> CONNECTION_LIST;

	// A received message and the id of the connection it came from.
	typedef std::pair<COMPTR<IDebugMessage>, U32> RECEIVED;

	// Drops a connection and tells the notifier about it. Returns the
	// connection that followed it in the list.
	CONNECTION_LIST::iterator closeConnection(CONNECTION_LIST::iterator it);

	SOCKET							socket;				// listens for clients; INVALID_SOCKET when the server is not listening
	bool							opened;				// Open() has succeeded once; see there
	CONNECTION_LIST					connections;
	U32								maxConnections;
	U32								port;
	std::list<RECEIVED>				received;			// messages that Receive() has not handed out yet
	COMPTR<IDebugServerNotifier>	notifier;
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_DebugServer();
	DEBUGLIB_DEC void Shutdown_DebugServer();
}

#endif // DEBUGSERVER_H
