#pragma once

#ifndef IDEBUG_H
#define IDEBUG_H

#include <DACOM.h>

/*
 * IDebug.h
 *
 * Public DACOM interfaces of the remote debugging components of debuglib.dll:
 * a debug server that listens on a TCP port, a debug client that connects to
 * one, and the messages the two exchange.
 *
 * A message is a block of data under a class name. The receiving side makes
 * the message object with that name through DACOM, so that a tool and the
 * game can share message classes of their own; a name nobody has registered
 * arrives as a "GenericDebugMessage", which just keeps the data.
 *
 * Nothing here blocks or runs on a thread of its own: connections are
 * accepted and messages move only inside the Update() calls.
 *
 * The original header did not ship; the interface names are the ones the DLL
 * answers to, the method names go by what the methods do.
 */

#define CLSID_DebugServer			"DebugServer"
#define CLSID_DebugClient			"DebugClient"
#define CLSID_GenericDebugMessage	"GenericDebugMessage"

//--------------------------------------------------------------------------//
// IDebugMessage
//--------------------------------------------------------------------------//

#define IID_IDebugMessage DACOM_MAKE_IID("IDebugMessage")
DACOM_INTERFACE(IDebugMessage, IID_IDebugMessage);

// A message that travels over a debug connection. Name and data may be up to
// 65535 characters each (the name with its terminator).
struct DACOM_NO_VTABLE IDebugMessage : public IDAComponent
{
	// The component name the receiving side creates the message by.
	DEFMETHOD_(const C8*, GetName)(void) = 0;

	// The size of the data, in bytes.
	DEFMETHOD(GetSize)(U32* size) = 0;

	// Copies the data to the buffer and stores its size. Fails with
	// GR_OUT_OF_SPACE, and stores nothing, when the buffer is too small.
	DEFMETHOD(GetData)(void* buffer, U32 bufferSize, U32* size) = 0;

	// Replaces the data with a copy of the given block.
	DEFMETHOD(SetData)(const void* data, U32 size) = 0;
};

//--------------------------------------------------------------------------//
// IDebugServerNotifier
//--------------------------------------------------------------------------//

#define IID_IDebugServerNotifier DACOM_MAKE_IID("IDebugServerNotifier")
DACOM_INTERFACE(IDebugServerNotifier, IID_IDebugServerNotifier);

// The events a debug server reports.
#define DEBUGSERVER_CONNECTED		0
#define DEBUGSERVER_DISCONNECTED	1

// Implemented by the user of a debug server to hear about its connections.
struct DACOM_NO_VTABLE IDebugServerNotifier : public IDAComponent
{
	DEFMETHOD(Notify)(U32 event, U32 connectionID) = 0;
};

//--------------------------------------------------------------------------//
// IDebugServer
//--------------------------------------------------------------------------//

#define IID_IDebugServer DACOM_MAKE_IID("IDebugServer")
DACOM_INTERFACE(IDebugServer, IID_IDebugServer);

// As shipped, the server does not answer to IID_IDAComponent: it is asked
// for IDebugServer or IDebugServer2.
struct DACOM_NO_VTABLE IDebugServer : public IDAComponent
{
	// Starts listening on the port, on every address of the machine. A
	// maxConnections outside of 1 .. 256 leaves the limit as it is (4 to
	// begin with). Fails when the server was opened before or the port is
	// taken.
	//
	// As shipped: a server that was closed can not be opened again.
	DEFMETHOD(Open)(U16 port, S32 maxConnections) = 0;

	// Stops listening and drops every connection, with the messages that
	// were received and not fetched.
	DEFMETHOD(Close)(void) = 0;

	// Accepts the connections that came in, up to the limit, sends what is
	// still on its way out and collects the messages that have arrived.
	// Connections that were lost are dropped.
	DEFMETHOD(Update)(void) = 0;

	DEFMETHOD(GetNumConnections)(U32* count) = 0;

	// Sends the message to every connection. A connection takes one message
	// at a time: while one is still on its way out, the next is left out
	// without an error.
	DEFMETHOD(Send)(IDebugMessage* message) = 0;

	// Hands out the oldest message that was received and not fetched yet,
	// with a reference for the caller. Fails, and stores NULL, when there is
	// none (as shipped, a server that was never opened stores nothing).
	DEFMETHOD(Receive)(IDebugMessage** message) = 0;
};

//--------------------------------------------------------------------------//
// IDebugServer2
//--------------------------------------------------------------------------//

#define IID_IDebugServer2 DACOM_MAKE_IID("IDebugServer2")
DACOM_INTERFACE(IDebugServer2, IID_IDebugServer2);

// The same server, connection by connection. A connection id is unique for
// as long as the process runs; ids are counted up over all servers and
// clients.
struct DACOM_NO_VTABLE IDebugServer2 : public IDAComponent
{
	// The id of the connection with the given index (0 is the oldest).
	DEFMETHOD(GetConnectionID)(S32 index, U32* connectionID) = 0;

	// Sends the message to one connection. Fails when there is no such
	// connection or it was lost.
	DEFMETHOD(SendTo)(IDebugMessage* message, U32 connectionID) = 0;

	// As IDebugServer::Receive, and stores the id of the connection the
	// message came from.
	DEFMETHOD(ReceiveFrom)(IDebugMessage** message, U32* connectionID) = 0;

	// Makes the IDebugServerNotifier of the component the one that hears
	// about connections, and hands out the one that did so far (NULL when
	// there was none). A component without that interface, or NULL, leaves
	// the server without a notifier.
	DEFMETHOD(SetNotifier)(IDAComponent* component, IDebugServerNotifier** previous) = 0;
};

//--------------------------------------------------------------------------//
// IDebugClient
//--------------------------------------------------------------------------//

#define IID_IDebugClient DACOM_MAKE_IID("IDebugClient")
DACOM_INTERFACE(IDebugClient, IID_IDebugClient);

struct DACOM_NO_VTABLE IDebugClient : public IDAComponent
{
	// Connects to a debug server; host is a name or a dotted address. This
	// is the one call that waits: for the name lookup and the connection.
	// Fails when the client is connected already.
	DEFMETHOD(Connect)(const C8* host, U16 port) = 0;

	DEFMETHOD(Disconnect)(void) = 0;

	// Sends what is still on its way out and reads what has arrived. Fails
	// when there is no connection or it was lost; the client is disconnected
	// then.
	DEFMETHOD(Update)(void) = 0;

	// See IDebugServer::Send. A connection that was lost leaves the client
	// disconnected.
	DEFMETHOD(Send)(IDebugMessage* message) = 0;

	// Hands out the oldest message that was received and not fetched yet,
	// with a reference for the caller. Fails, and stores nothing, when there
	// is none.
	DEFMETHOD(Receive)(IDebugMessage** message) = 0;
};

#endif // IDEBUG_H
