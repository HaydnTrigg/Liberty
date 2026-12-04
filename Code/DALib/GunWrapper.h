#pragma once

#ifndef GUNWRAPPER_H
#define GUNWRAPPER_H

#include <windows.h>
#include <unknwn.h>

#include "DALib.h"

/*
 * GunWrapper.h
 *
 * Connection to the global server list (GUN, gundll.dll): the dedicated
 * server announces itself there and the game fetches the list of servers
 * from it.
 *
 * gundll.dll is a COM server without registration: the wrapper loads the DLL
 * and calls its DllGetClassObject directly. Without the DLL the wrapper has
 * no connection and its status stays STATUS_IDLE.
 */

//-----------------------------------------------------------------------------
// The interfaces of gundll.dll, as far as they are used. Methods nobody calls
// are named by their offset in the virtual table.
//-----------------------------------------------------------------------------

namespace Gun2
{
	// A game server of a page of the server list (the texts are UTF-16).
	struct GUNServer
	{
		int unknown00;
		int unknown04;
		const unsigned short* name;
		const unsigned short* description;
		const unsigned short* version;
		const unsigned short* data;			// "ports:max players:password:a:b:key:id", the ports comma-separated
		const unsigned short* address;
	};

	// What a received message carries.
	struct GUNMessageData
	{
		int unknown00;
		bool success;
		unsigned int type;					// 0x7204: a page of the server list
		int unknown0C[6];
		unsigned int count;					// of the servers
		GUNServer** servers;
	};

	// A received message (IGUNQueueHandler::Read).
	struct GUNQueueMessage
	{
		int unknown00[4];
		GUNMessageData* data;
	};

	// Receiver of IGunConnection::DispatchQueue().
	struct IGUNQueueHandler
	{
		virtual HRESULT __stdcall Read(GUNQueueMessage* pMessage) = 0;
	};
}

struct IGunConnection : public IUnknown
{
	enum ConnectStatus
	{
		STATUS_IDLE = 0,
		STATUS_CONNECTING,
		STATUS_CONNECTED,
		STATUS_LOST,
		STATUS_FAILED
	};

	virtual HRESULT __stdcall Initialize(GUID* pguidApplication, const unsigned short* pwszKey, void* pReserved, const unsigned short* pwszKeyName) = 0;
	virtual HRESULT __stdcall Connect(const char* pszServer, unsigned short wPort) = 0;
	virtual HRESULT __stdcall Disconnect() = 0;
	virtual HRESULT __stdcall GetStatus(ConnectStatus* pStatus) = 0;
	virtual HRESULT __stdcall unknown1C() = 0;

	// Calls pHandler->Read() for every message that was received.
	virtual HRESULT __stdcall DispatchQueue(Gun2::IGUNQueueHandler* pHandler) = 0;
};

// Announces a game server. Available once the connection is up.
struct IGunHost : public IUnknown
{
	virtual HRESULT __stdcall HostGame(const wchar_t* pwszName) = 0;
	virtual HRESULT __stdcall unknown10() = 0;
	virtual HRESULT __stdcall unknown14() = 0;
	virtual HRESULT __stdcall unknown18() = 0;
	virtual HRESULT __stdcall unknown1C() = 0;
	virtual HRESULT __stdcall unknown20() = 0;

	// A named property of the hosted game, for the server browsers to read.
	virtual HRESULT __stdcall SetProperty(int nIndex, const char* pszName, const wchar_t* pwszValue) = 0;
};

// Lists the announced game servers. Available once the connection is up.
struct IGunBrowser : public IUnknown
{
	virtual HRESULT __stdcall unknown0C() = 0;
	virtual HRESULT __stdcall unknown10() = 0;

	// Asks for a page of the server list (type 0x65); the answer arrives as a
	// message of type 0x7204.
	virtual HRESULT __stdcall RequestList(unsigned int type, unsigned int page, void* unknown1, void* unknown2, void* unknown3) = 0;
};

//-----------------------------------------------------------------------------

class DALIB_DEC CGunWrapper : public Gun2::IGUNQueueHandler
{
public:
	// Loads 'pszGunDll' and starts connecting to the list server. 'pwszCDKey'
	// may be NULL.
	CGunWrapper(const char* pszGunDll, GUID& guidApplication, const char* pszServer, unsigned long dwPort, unsigned short* pwszCDKey);

	// Closing the connection can take a while, so the destructor leaves it to
	// a thread.
	virtual ~CGunWrapper();

	// Waits for the connections that are still being closed. Call it before
	// the process ends.
	static void Shutdown();

	// IGUNQueueHandler: the game overrides this to get the messages of the
	// list server.
	virtual HRESULT __stdcall Read(Gun2::GUNQueueMessage* pMessage);

	// The state of the connection as the last Update() saw it.
	IGunConnection::ConnectStatus GetStatus();

	// Follows the state of the connection: fetches the host / browser
	// interfaces once it is up and connects again when it was lost. Call it
	// regularly.
	void Update();

	IGunConnection* GetConnection();
	IGunHost* GetHost();				// NULL until the connection is up
	IGunBrowser* GetBrowser();			// NULL until the connection is up

	// Has the connection call Read() for every message it received.
	void DispatchQueue();

protected:
	HMODULE			m_hGunDll;
	bool			m_bUnknown08;		// cleared and never used
	IGunConnection*	m_pConnection;
	IGunHost*		m_pHost;
	IGunBrowser*	m_pBrowser;
	IGunConnection::ConnectStatus	m_status;
	char*			m_pszServer;
	DWORD			m_dwPort;
	DWORD			m_dwRetryTime;		// when to try a failed connection again
};

#endif // GUNWRAPPER_H
