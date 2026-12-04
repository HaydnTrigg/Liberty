#include "DebugClient.h"

#include <string.h>

/*
 * DebugClient.cpp
 *
 * debuglib.dll - the DACOM "DebugClient" component.
 *
 * Ported from the shipped debuglib.dll.
 */

GENRESULT DebugClient::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

GENRESULT DebugClient::Connect(const C8* host, U16 port)
{
	if (connection != nullptr)
	{
		return GR_GENERIC;
	}

	// A dotted address, or else a name to look up.
	U32 ip = inet_addr(host);
	if (ip == INADDR_NONE)
	{
		hostent* entry = gethostbyname(host);
		if (entry == NULL)
		{
			ReportSocketError();
			return GR_GENERIC;
		}

		ip = *(U32*)entry->h_addr_list[0];
	}

	sockaddr_in address;
	memset(&address, 0, sizeof(address));
	address.sin_family = AF_INET;
	address.sin_port = htons(port);
	address.sin_addr.s_addr = ip;

	SOCKET s = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
	if (s == INVALID_SOCKET)
	{
		ReportSocketError();
		return GR_GENERIC;
	}

	if (connect(s, (sockaddr*)&address, sizeof(address)) == SOCKET_ERROR)
	{
		ReportSocketError();
		closesocket(s);
		return GR_GENERIC;
	}

	connection = std::make_unique<DebugConnection>(s);
	return GR_OK;
}

GENRESULT DebugClient::Disconnect(void)
{
	connection.reset();

	return GR_OK;
}

GENRESULT DebugClient::Update(void)
{
	if (connection == nullptr)
	{
		return GR_GENERIC;
	}

	if (!connection->update())
	{
		connection.reset();
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT DebugClient::Send(IDebugMessage* message)
{
	if (connection == nullptr)
	{
		return GR_GENERIC;
	}

	if (!connection->send(message))
	{
		connection.reset();
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT DebugClient::Receive(IDebugMessage** message)
{
	if (connection == nullptr)
	{
		return GR_GENERIC;
	}

	return connection->receive(message) ? GR_OK : GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_debugClientFactory = nullptr;

extern "C"
{
	/*
	 * Registers the DebugClient component factory with the component manager.
	 */
	void Register_DebugClient()
	{
		g_debugClientFactory = RegisterDebugLibComponent<DebugClient>(CLSID_DebugClient);
	}

	/*
	 * Unregisters the DebugClient component factory.
	 */
	void Shutdown_DebugClient()
	{
		if (g_debugClientFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_debugClientFactory, CLSID_DebugClient);
			g_debugClientFactory = nullptr;
		}
	}
}
