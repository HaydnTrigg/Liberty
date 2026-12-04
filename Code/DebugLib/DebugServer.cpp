#include "DebugServer.h"

#include <iterator>
#include <string.h>

/*
 * DebugServer.cpp
 *
 * debuglib.dll - the DACOM "DebugServer" component.
 *
 * Ported from the shipped debuglib.dll. What this file does differently:
 *   - The listening socket is forgotten when it is closed. The shipped code
 *     keeps the dead handle as its mark of a server that was opened, and
 *     goes on to call select() on it in every Update and to close it again
 *     in Close and in the destructor - by which time the system may have
 *     given the same handle to another socket of the process. What a caller
 *     gets to see of a closed server is the same (see Open).
 *   - A failing accept() ends the accepting of that Update (the shipped
 *     code repeats it at once, for as long as it fails).
 *   - SetNotifier takes a NULL component (the shipped code crashes).
 */

#define DEFAULT_CONNECTIONS		4
#define MAX_CONNECTIONS			256

DebugServer::DebugServer()
{
	socket = INVALID_SOCKET;
	opened = false;
	maxConnections = DEFAULT_CONNECTIONS;
	port = 0;
}

DebugServer::~DebugServer()
{
	Close();
}

GENRESULT DebugServer::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

DebugServer::CONNECTION_LIST::iterator DebugServer::closeConnection(CONNECTION_LIST::iterator it)
{
	U32 id = (*it)->id;

	it = connections.erase(it);

	if (notifier)
	{
		notifier->Notify(DEBUGSERVER_DISCONNECTED, id);
	}

	return it;
}

/*
 * As shipped: a server is opened once. After Close() it stays what it was,
 * a server that has been opened, only without its socket and connections:
 * Open and Update fail, the other methods go on working on an empty server.
 */
GENRESULT DebugServer::Open(U16 _port, S32 _maxConnections)
{
	if (opened)
	{
		return GR_GENERIC;
	}

	if (_maxConnections > 0 && _maxConnections <= MAX_CONNECTIONS)
	{
		maxConnections = _maxConnections;
	}
	port = _port;

	socket = ::socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
	if (socket == INVALID_SOCKET)
	{
		ReportSocketError();
		return GR_GENERIC;
	}

	// As shipped: the address is asked to be reusable at the TCP level,
	// where Winsock has no such option. The call fails and changes nothing:
	// a port that is taken makes the bind fail.
	int reuse = 1;
	setsockopt(socket, IPPROTO_TCP, SO_REUSEADDR, (const char*)&reuse, sizeof(reuse));

	sockaddr_in address;
	memset(&address, 0, sizeof(address));
	address.sin_family = AF_INET;
	address.sin_port = htons((U16)port);
	address.sin_addr.s_addr = INADDR_ANY;

	if (bind(socket, (sockaddr*)&address, sizeof(address)) == SOCKET_ERROR ||
		listen(socket, 5) == SOCKET_ERROR)
	{
		ReportSocketError();
		closesocket(socket);
		socket = INVALID_SOCKET;
		return GR_GENERIC;
	}

	opened = true;

	return GR_OK;
}

GENRESULT DebugServer::Close(void)
{
	if (socket != INVALID_SOCKET)
	{
		if (closesocket(socket) == SOCKET_ERROR)
		{
			ReportSocketError();
		}
		socket = INVALID_SOCKET;

		CONNECTION_LIST::iterator it = connections.begin();
		while (it != connections.end())
		{
			it = closeConnection(it);
		}

		received.clear();
	}

	return GR_OK;
}

GENRESULT DebugServer::Update(void)
{
	if (socket == INVALID_SOCKET)
	{
		return GR_GENERIC;
	}

	// Accept what came in, for as long as there is room.
	while (connections.size() < maxConnections)
	{
		fd_set readSet;
		timeval timeout;

		FD_ZERO(&readSet);
		FD_SET(socket, &readSet);
		timeout.tv_sec = 0;
		timeout.tv_usec = 0;

		int result = select(0, &readSet, NULL, NULL, &timeout);

		if (result == SOCKET_ERROR)
		{
			ReportSocketError();
			Close();
			return GR_GENERIC;
		}

		if (result == 0)
		{
			break;
		}

		sockaddr_in address;
		int length = sizeof(address);
		SOCKET accepted = accept(socket, (sockaddr*)&address, &length);

		if (accepted == INVALID_SOCKET)
		{
			// Try again in the next update (the shipped code tries again
			// at once, and hangs in this loop when accept keeps failing).
			ReportSocketError();
			break;
		}

		connections.push_back(std::make_unique<DebugConnection>(accepted));
		U32 id = connections.back()->id;

		GENERAL_TRACE_1(TEMPSTR("DebugLib: Connection accepted from %s.\n", inet_ntoa(address.sin_addr)));

		if (notifier)
		{
			notifier->Notify(DEBUGSERVER_CONNECTED, id);
		}
	}

	// Pump the connections and collect what they received.
	CONNECTION_LIST::iterator it = connections.begin();
	while (it != connections.end())
	{
		DebugConnection* connection = it->get();

		if (!connection->update())
		{
			it = closeConnection(it);
		}
		else
		{
			COMPTR<IDebugMessage> message;

			while (connection->receive(message))
			{
				received.push_back(RECEIVED(message, connection->id));
			}

			++it;
		}
	}

	return GR_OK;
}

GENRESULT DebugServer::GetNumConnections(U32* count)
{
	if (!opened)
	{
		return GR_GENERIC;
	}

	*count = (U32)connections.size();
	return GR_OK;
}

GENRESULT DebugServer::GetConnectionID(S32 index, U32* connectionID)
{
	if (!opened)
	{
		return GR_GENERIC;
	}

	if (index < 0 || (U32)index >= connections.size())
	{
		return GR_GENERIC;
	}

	CONNECTION_LIST::iterator it = connections.begin();
	std::advance(it, index);

	*connectionID = (*it)->id;
	return GR_OK;
}

/*
 * A connection that is lost while sending is dropped; the others still get
 * the message, and the call succeeds.
 */
GENRESULT DebugServer::Send(IDebugMessage* message)
{
	if (!opened)
	{
		return GR_GENERIC;
	}

	CONNECTION_LIST::iterator it = connections.begin();
	while (it != connections.end())
	{
		if (!(*it)->send(message))
		{
			it = closeConnection(it);
		}
		else
		{
			++it;
		}
	}

	return GR_OK;
}

GENRESULT DebugServer::SendTo(IDebugMessage* message, U32 connectionID)
{
	if (!opened)
	{
		return GR_GENERIC;
	}

	for (CONNECTION_LIST::iterator it = connections.begin(); it != connections.end(); ++it)
	{
		if ((*it)->id == connectionID)
		{
			if (!(*it)->send(message))
			{
				closeConnection(it);
				return GR_GENERIC;
			}

			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT DebugServer::Receive(IDebugMessage** message)
{
	U32 connectionID;

	return ReceiveFrom(message, &connectionID);
}

/*
 * As shipped, a server that was never opened fails without storing NULL.
 */
GENRESULT DebugServer::ReceiveFrom(IDebugMessage** message, U32* connectionID)
{
	if (!opened)
	{
		return GR_GENERIC;
	}

	if (received.empty())
	{
		*message = NULL;
		return GR_GENERIC;
	}

	*message = received.front().first;
	(*message)->AddRef();
	*connectionID = received.front().second;
	received.pop_front();

	return GR_OK;
}

GENRESULT DebugServer::SetNotifier(IDAComponent* component, IDebugServerNotifier** previous)
{
	if ((*previous = notifier) != NULL)
	{
		(*previous)->AddRef();
	}

	// (The shipped code calls a NULL component.)
	if (component == NULL)
	{
		notifier.free();
		return GR_OK;
	}

	return component->QueryInterface(IID_IDebugServerNotifier, notifier);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_debugServerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the DebugServer component factory with the component manager.
	 */
	void Register_DebugServer()
	{
		g_debugServerFactory = RegisterDebugLibComponent<DebugServer>(CLSID_DebugServer);
	}

	/*
	 * Unregisters the DebugServer component factory.
	 */
	void Shutdown_DebugServer()
	{
		if (g_debugServerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_debugServerFactory, CLSID_DebugServer);
			g_debugServerFactory = nullptr;
		}
	}
}
