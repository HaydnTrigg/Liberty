#include "HTTPServer.h"

#include <stdio.h>
#include <string.h>

/*
 * HTTPServer.cpp
 *
 * debuglib.dll - the DACOM "HTTPServer" component.
 *
 * Ported from the shipped debuglib.dll. What this file does differently:
 *   - A stream is destroyed when its request has been answered. The shipped
 *     code never lets go of the reference a new stream is made with, and so
 *     leaves every one of them (some 8 KB) behind.
 *   - A connection that is lost before its request line has arrived is
 *     dropped. The shipped code keeps it until the server is closed, and
 *     with it the socket, if the connection ended in an error.
 *   - The request line is taken apart on the stack. The shipped code copies
 *     method and URI into the stream and writes both terminators at the
 *     negated index: in front of the strings, into what lies before them in
 *     the stream, instead of at their ends. Nothing reads the URI, and the
 *     method is only compared with "GET" when a request has no version -
 *     which, without its terminator, compares whatever the heap held behind
 *     it as well.
 *   - The version of a request line that can not be parsed for a zero
 *     character in it is 0. The shipped code leaves it as it is, and it was
 *     never set.
 *   - A handler entry that got no pattern has an id as well, and can be
 *     removed by it (in the shipped code its id is not set to anything).
 *   - After an Open that failed for the port, the listening socket is
 *     forgotten. The shipped code closes it and goes on using the handle, as
 *     the debug server does (see DebugServer.cpp); what a caller gets to see
 *     is the same.
 *   - A handler may remove itself, or add others, while it answers.
 */

// The longest request line that is taken, without its line feed.
#define REQUEST_LINE_SIZE	255

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

/*
 * Takes a request line apart - "method URI HTTP/major.minor" - as far as the
 * server cares: it has to be there, and the server wants to know the major
 * version. A request without a version is taken for HTTP/0.9, which only has
 * GET. Returns false when the line is malformed.
 *
 * Cuts the line off at its line feed.
 */
static bool ParseRequestLine(C8* line, S32& versionMajor)
{
	versionMajor = 0;

	C8* end = strchr(line, '\n');
	if (end == NULL)
	{
		// As shipped: a line that ends before its line feed, in a zero
		// character, is not looked at any closer.
		return true;
	}

	*end = 0;

	const C8* methodEnd = strchr(line, ' ');
	if (methodEnd == NULL)
	{
		return false;
	}

	// As shipped: a real HTTP/0.9 request ("GET URI", and nothing behind it)
	// stops here.
	const C8* uriEnd = strchr(methodEnd + 1, ' ');
	if (uriEnd == NULL)
	{
		return false;
	}

	S32 versionMinor;
	if (sscanf(uriEnd + 1, "HTTP/%d.%d", &versionMajor, &versionMinor) != 2)
	{
		if (methodEnd - line != 3 || _strnicmp(line, "GET", 3) != 0)
		{
			return false;
		}

		versionMajor = 0;
	}

	return true;
}

//--------------------------------------------------------------------------//
// HTTPServer
//--------------------------------------------------------------------------//

HTTPServer::HTTPServer()
{
	socket = INVALID_SOCKET;
	failed = false;
	nextID = 1;
}

HTTPServer::~HTTPServer()
{
	Close();
}

GENRESULT HTTPServer::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

/*
 * As shipped: an Open that fails because the port can not be had leaves the
 * server in a state of its own, in which Open and Update fail until Close()
 * has been called.
 */
GENRESULT HTTPServer::Open(U32 port)
{
	if (socket != INVALID_SOCKET || failed)
	{
		return GR_GENERIC;
	}

	socket = ::socket(AF_INET, SOCK_STREAM, 0);
	if (socket == INVALID_SOCKET)
	{
		return GR_GENERIC;
	}

	if (port == 0)
	{
		port = HTTP_DEFAULT_PORT;
	}

	sockaddr_in address;
	memset(&address, 0, sizeof(address));
	address.sin_family = AF_INET;
	address.sin_port = htons((U16)port);
	address.sin_addr.s_addr = INADDR_ANY;

	if (bind(socket, (sockaddr*)&address, sizeof(address)) == SOCKET_ERROR ||
		listen(socket, 5) == SOCKET_ERROR)
	{
		closesocket(socket);
		socket = INVALID_SOCKET;
		failed = true;
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT HTTPServer::Update(void)
{
	if (socket == INVALID_SOCKET)
	{
		return GR_GENERIC;
	}

	fd_set readSet;
	fd_set exceptSet;
	timeval timeout;

	FD_ZERO(&readSet);
	FD_SET(socket, &readSet);
	FD_ZERO(&exceptSet);
	FD_SET(socket, &exceptSet);
	timeout.tv_sec = 0;
	timeout.tv_usec = 0;

	int result = select(0, &readSet, NULL, &exceptSet, &timeout);

	if (result == SOCKET_ERROR)
	{
		return GR_GENERIC;
	}

	if (result != 0)
	{
		if (FD_ISSET(socket, &exceptSet))
		{
			return GR_GENERIC;
		}

		if (FD_ISSET(socket, &readSet))
		{
			sockaddr_in address;
			int length = sizeof(address);
			SOCKET accepted = accept(socket, (sockaddr*)&address, &length);

			if (accepted != INVALID_SOCKET)
			{
				CharStream* stream = new DAComponent<CharStream>;

				stream->attach(accepted);
				streams.push_back(stream);

				// The list keeps its own reference.
				stream->Release();
			}
		}
	}

	std::list<COMPTR<CharStream>>::iterator it = streams.begin();
	while (it != streams.end())
	{
		CharStream* stream = *it;
		C8 line[REQUEST_LINE_SIZE + 2];

		CharStream::STATUS status = stream->update();
		S32 length = stream->ReadLine(line, sizeof(line));

		if (length == 0 && status == CharStream::OK)
		{
			// Still waiting for the request line.
			++it;
			continue;
		}

		if (length > 0)
		{
			answer(stream, line);
		}
		else if (length < 0)
		{
			stream->WriteLine("HTTP/1.0 500 Internal Server Error");
		}

		// One request per connection.
		stream->close();
		stream->reset();
		it = streams.erase(it);
	}

	return GR_OK;
}

void HTTPServer::answer(CharStream* stream, C8* line)
{
	S32 versionMajor;

	if (!ParseRequestLine(line, versionMajor))
	{
		stream->WriteLine("HTTP/1.0 400 Bad Request");
		return;
	}

	if (versionMajor > 1)
	{
		stream->WriteLine("HTTP/1.0 501 Not Implemented");
		return;
	}

	// As shipped: what the patterns are matched against, and what a handler
	// is given, is not the URI but the request line, for HTTP/1.x from its
	// fifth character on - which is where the URI of a GET begins.
	const C8* request = line;
	if (versionMajor == 1)
	{
		request += 4;
	}

	// The handler that was added last comes first.
	for (std::list<Handler>::reverse_iterator it = handlers.rbegin(); it != handlers.rend(); ++it)
	{
		if (it->regexp != nullptr && it->regexp->Match(request))
		{
			// (The shipped code calls a NULL handler.)
			COMPTR<IHTTPRequestHandler> handler = it->handler;

			if (handler == nullptr || handler->HandleRequest(stream, request) != GR_OK)
			{
				stream->WriteLine("HTTP/1.0 404 File Not Found");
			}

			return;
		}
	}

	stream->WriteLine("HTTP/1.0 404 File Not Found");
}

GENRESULT HTTPServer::Close(void)
{
	for (COMPTR<CharStream>& stream : streams)
	{
		stream->close();
		stream->reset();
	}
	streams.clear();

	if (socket != INVALID_SOCKET)
	{
		closesocket(socket);
		socket = INVALID_SOCKET;
	}
	failed = false;

	return GR_OK;
}

/*
 * As shipped, this succeeds without DACOM's "RegExp" component as well: the
 * entry it adds has no pattern then, and no hold on the handler.
 */
GENRESULT HTTPServer::AddHandler(const C8* pattern, IHTTPRequestHandler* handler, U32* handlerID)
{
	Handler entry;
	DACOMDESC desc(CLSID_RegExp);

	entry.id = nextID;

	if (DACOM_Acquire()->CreateInstance(&desc, entry.regexp) == GR_OK)
	{
		entry.regexp->SetPattern(pattern);
		entry.handler = handler;
	}
	else
	{
		GENERAL_WARNING(TEMPSTR("HTTPServer: no '%s' component; nothing will match the handler of '%s'\n", CLSID_RegExp, pattern));
	}

	handlers.push_back(entry);
	*handlerID = nextID++;

	return GR_OK;
}

GENRESULT HTTPServer::RemoveHandler(U32 handlerID)
{
	for (std::list<Handler>::iterator it = handlers.begin(); it != handlers.end(); ++it)
	{
		if (it->id == handlerID)
		{
			handlers.erase(it);
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT HTTPServer::RemoveAllHandlers(void)
{
	handlers.clear();

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_httpServerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the HTTPServer component factory with the component manager.
	 */
	void Register_HTTPServer()
	{
		g_httpServerFactory = RegisterDebugLibComponent<HTTPServer>(CLSID_HTTPServer);
	}

	/*
	 * Unregisters the HTTPServer component factory.
	 */
	void Shutdown_HTTPServer()
	{
		if (g_httpServerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_httpServerFactory, CLSID_HTTPServer);
			g_httpServerFactory = nullptr;
		}
	}
}
