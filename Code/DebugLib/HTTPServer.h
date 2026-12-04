#pragma once

#ifndef HTTPSERVER_H
#define HTTPSERVER_H

#include "DebugLib.h"
#include "CharStream.h"
#include "IHTTP.h"

#include <TSmartPointer.h>		// COMPTR

#include <list>

/*
 * HTTPServer.h
 *
 * The DACOM "HTTPServer" component: a minimal HTTP/1.0 server (see IHTTP.h).
 * A plain DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponent<> wrapper); the registration hooks are
 * Register_/Shutdown_HTTPServer in HTTPServer.cpp.
 */

// The component the server matches requests with: DACOM's "RegExp", of
// which this is as much as the server uses. It is created by its component
// name and taken for an IRegExp as it comes.
#define CLSID_RegExp "RegExp"

struct DACOM_NO_VTABLE IRegExp : public IDAComponent
{
	DEFMETHOD(SetPattern)(const C8* pattern) = 0;
	DEFMETHOD_(BOOL32, Match)(const C8* string) = 0;
};

struct HTTPServer : public IHTTPServer
{
	BEGIN_DACOM_MAP_INBOUND(HTTPServer)
	DACOM_INTERFACE_ENTRY2(IID_IHTTPServer, IHTTPServer)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IHTTPServer)
	END_DACOM_MAP()

	HTTPServer();
	~HTTPServer();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IHTTPServer methods ***

	DEFMETHOD(Open)(U32 port) override;
	DEFMETHOD(Update)(void) override;
	DEFMETHOD(Close)(void) override;
	DEFMETHOD(AddHandler)(const C8* pattern, IHTTPRequestHandler* handler, U32* handlerID) override;
	DEFMETHOD(RemoveHandler)(U32 handlerID) override;
	DEFMETHOD(RemoveAllHandlers)(void) override;

protected:

	// A request handler and the pattern of the requests it answers. Without
	// a "RegExp" component there is neither, and the entry answers nothing.
	struct Handler
	{
		COMPTR<IRegExp>				regexp;
		COMPTR<IHTTPRequestHandler>	handler;
		U32							id;
	};

	// Answers the request whose request line has arrived on a stream.
	void answer(CharStream* stream, C8* line);

	SOCKET							socket;			// listens for clients; INVALID_SOCKET when the server is not open
	bool							failed;			// the last Open() could not get its port; see there
	std::list<COMPTR<CharStream>>	streams;		// the connections that have not sent their request line yet
	std::list<Handler>				handlers;
	U32								nextID;			// id of the next handler
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_HTTPServer();
	DEBUGLIB_DEC void Shutdown_HTTPServer();
}

#endif // HTTPSERVER_H
