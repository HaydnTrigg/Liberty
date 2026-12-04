#pragma once

#ifndef IHTTP_H
#define IHTTP_H

#include <DACOM.h>

#include "ICharStream.h"

/*
 * IHTTP.h
 *
 * Public DACOM interfaces of the embedded HTTP server of debuglib.dll: a
 * minimal HTTP/1.0 server that lets a program answer requests from a browser
 * with pages of its own making.
 *
 * The server reads the request line of every connection and hands the
 * request to the handler whose pattern matches it. It does not read the
 * request headers and does not write a response by itself (except for the
 * errors): a handler writes status line, headers and body to the stream. The
 * connection is closed as soon as the handler returns.
 *
 * Nothing here blocks or runs on a thread of its own: everything happens
 * inside IHTTPServer::Update().
 *
 * The original header did not ship; the interface names are the ones the DLL
 * answers to, the method names go by what the methods do.
 */

#define CLSID_HTTPServer			"HTTPServer"

// A sample handler that answers with the current date and time. As shipped,
// the component name is misspelt.
#define CLSID_TimeRequestHandler	"TimeReqeustHandler"

//--------------------------------------------------------------------------//
// IHTTPRequestHandler
//--------------------------------------------------------------------------//

#define IID_IHTTPRequestHandler DACOM_MAKE_IID("IHTTPRequestHandler")
DACOM_INTERFACE(IHTTPRequestHandler, IID_IHTTPRequestHandler);

// Answers the requests that match the pattern it was added with.
struct DACOM_NO_VTABLE IHTTPRequestHandler : public IDAComponent
{
	// Writes the response to the stream. Any result but GR_OK makes the
	// server add the line "HTTP/1.0 404 File Not Found".
	//
	// As shipped, request is not the URI but the request line without its
	// line feed, and for an HTTP/1.x request without its first four
	// characters: "GET /index.html HTTP/1.0" arrives as
	// "/index.html HTTP/1.0", with the carriage return a client sent still
	// at its end.
	DEFMETHOD(HandleRequest)(ICharStream* stream, const C8* request) = 0;
};

//--------------------------------------------------------------------------//
// IHTTPServer
//--------------------------------------------------------------------------//

#define IID_IHTTPServer DACOM_MAKE_IID("IHTTPServer")
DACOM_INTERFACE(IHTTPServer, IID_IHTTPServer);

#define HTTP_DEFAULT_PORT	80

struct DACOM_NO_VTABLE IHTTPServer : public IDAComponent
{
	// Starts listening on the port (0 stands for HTTP_DEFAULT_PORT), on
	// every address of the machine. Fails when the server is open or the
	// port is taken.
	//
	// As shipped: after an Open that failed because of the port, the server
	// has to be closed before it can be opened again.
	DEFMETHOD(Open)(U32 port) = 0;

	// Accepts one connection, if one came in, and answers the requests
	// whose request line has arrived.
	DEFMETHOD(Update)(void) = 0;

	// Stops listening and drops every connection. The handlers stay.
	DEFMETHOD(Close)(void) = 0;

	// Adds a handler for the requests that match the pattern, a regular
	// expression (see IHTTPRequestHandler::HandleRequest for what it is
	// matched against). When several patterns match a request, the handler
	// that was added last gets it. Stores the id to remove the handler by.
	DEFMETHOD(AddHandler)(const C8* pattern, IHTTPRequestHandler* handler, U32* handlerID) = 0;

	DEFMETHOD(RemoveHandler)(U32 handlerID) = 0;
	DEFMETHOD(RemoveAllHandlers)(void) = 0;
};

#endif // IHTTP_H
