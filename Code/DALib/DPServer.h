#pragma once

#ifndef DPSERVER_H
#define DPSERVER_H

#include <windows.h>

#include <vector>

#include "DALib.h"
#include "DirectPlay/dplay8.h"
#include "DPMsgList.h"

/*
 * DPServer.h
 *
 * DirectPlay server: hosts a client / server session and keeps a
 * CDPClientProxy for every client. The game derives from it to create its own
 * kind of client proxy.
 *
 * Without DirectPlay on the machine the constructor reports
 * DALIB_WARNING_DIRECTPLAY_MISSING and BeginHosting() fails.
 */

class CDPClientProxy;

#define DPSERVER_MAX_HOST_ADDRESSES		64
#define DPSERVER_MAX_ENUM_RESPONSE		1024

class DALIB_DEC CDPServer
{
public:
	CDPServer();
	virtual ~CDPServer();

	// Called on a DirectPlay thread for every client that asks to connect.
	// The server deletes the proxy when the client is gone.
	virtual CDPClientProxy* CreateClientProxy();

	// Delivers the queued events to the client proxies. Call it once a frame.
	void DispatchMsgs();

	// Session description. Name and password are cut to MAX_PATH - 1
	// characters.
	void SetGUID(GUID& guidApplication);
	void SetSessionName(const unsigned short* pwszName);
	void SetMaxPlayers(int nMaxPlayers);
	void SetPassword(const unsigned short* pwszPassword);		// "": no password

	// The data a client gets back from CDPClient::EnumerateHost(); at most
	// DPSERVER_MAX_ENUM_RESPONSE bytes.
	bool SetEnumResponse(void* pData, unsigned long dwSize);

	bool BeginHosting(unsigned int nPort);						// 0: any port
	void StopHosting();

	// Appends the port of every address the server is hosting on.
	void GetPort(std::vector<unsigned long>& ports);

	bool SendTo(CDPClientProxy* pProxy, void* pData, unsigned long dwSize);
	void DisconnectClient(unsigned long dpnid);

	bool GetConnectionStats(CDPClientProxy* pProxy, DPN_CONNECTION_INFO* pInfo);
	bool GetConnectionStats(DPN_CONNECTION_INFO* pInfo);		// of the server's own player
	unsigned int GetSendQSize(CDPClientProxy* pProxy);
	unsigned int GetSendQBytes(CDPClientProxy* pProxy);

	static unsigned long GetLastMsgTimestamp();

	// For the crash handler: takes the session down without any cleaning up.
	static void CrashCleanup();

protected:
	void UpdateDescription();
	void GetHostAddresses();
	void ReleaseHostAddresses();

	static long __stdcall HandleDPServerMsg(void* pvUserContext, unsigned long dwMessageType, void* pMessage);

	IDirectPlay8Server*		m_pDP;
	DPN_APPLICATION_DESC	m_appDesc;
	WCHAR					m_wszSessionName[MAX_PATH];
	WCHAR					m_wszPassword[MAX_PATH];
	IDirectPlay8Address*	m_pHostAddresses[DPSERVER_MAX_HOST_ADDRESSES];
	DWORD					m_dwNumHostAddresses;
	bool					m_bHosting;
	DPNID					m_dpnidLocal;			// the server's own player
	CDPMsgList				m_msgList;				// filled by HandleDPServerMsg
	BYTE					m_enumResponse[DPSERVER_MAX_ENUM_RESPONSE];
	DWORD					m_dwEnumResponseSize;

	static DWORD			m_dwLastMsgReceivedTime;
	static CDPServer*		m_pServer;				// the one server of the process
};

#endif // DPSERVER_H
