#pragma once

#ifndef DPCLIENT_H
#define DPCLIENT_H

#include <windows.h>

#include <list>
#include <string>

#include "DALib.h"
#include "DirectPlay/dplay8.h"
#include "DPMsgHandler.h"
#include "DPMsgList.h"

/*
 * DPClient.h
 *
 * DirectPlay client connection: connects to a server, sends to it and
 * delivers what arrives to the IDPMsgHandler methods, which the game
 * overrides; also searches for servers.
 *
 * Once connected, the client pings the server once a second. The ping
 * statistics and the other static members describe the one connection a
 * process has.
 *
 * Without DirectPlay on the machine the constructor reports
 * DALIB_WARNING_DIRECTPLAY_MISSING and GetClient() stays NULL; connecting
 * and searching fail then.
 */

class DALIB_DEC CDPClient : public IDPMsgHandler
{
public:
	CDPClient();
	virtual ~CDPClient();

	// Delivers the queued events to the handler methods and keeps the ping
	// going. Call it once a frame.
	void DispatchMsgs(unsigned long dwTime);

	IDirectPlay8Client* GetClient();

	// Closes the connection and lets go of DirectPlay.
	void Cleanup();

	// Connecting. The attempts are tried one after the other until one
	// succeeds; OnConnect() is called with the result of the one that did, or
	// of the last one. 'pwszURL' is a DirectPlay address.
	bool AddConnectAttempt(const unsigned short* pwszURL, unsigned short* pwszPassword);
	bool ProcessConnectAttempt();

	long GetConnectResult()
	{
		return m_hConnectResult;
	}

	void Close();

	bool Send(unsigned char* pData, unsigned long dwSize);

	// Server browsing; the answers arrive through OnAddHost().
	void SetGUID(GUID& guidApplication);
	bool EnumerateHosts();				// the local network
	bool EnumerateHost(const unsigned short* pwszHostName, unsigned long dwPort, unsigned long dwEnumCount, unsigned long dwRetryInterval, unsigned long dwTimeOut);
	void CancelEnums();

	static unsigned long GetLastMsgTimestamp();
	static unsigned long GetPingDelay();		// milliseconds the server took (or is taking) to answer the ping
	static unsigned long GetSendQueueSize();
	static bool IsPingOutstanding();
	static void SetSourcePort(unsigned long dwPort);
	static unsigned long GetLinkQuality();

protected:
	bool ConnectToServer(const unsigned short* pwszURL, const unsigned short* pwszPassword);

	static long __stdcall HandleClientMsg(void* pvUserContext, unsigned long dwMessageType, void* pMessage);

	// Address (DirectPlay URL) and password of a server to try.
	struct ConnectAttempt
	{
		std::wstring	first;
		std::wstring	second;
	};

	IDirectPlay8Client*		m_pDP;
	bool					m_bConnected;
	DWORD					m_dwUnknown0C;				// set to zero and never used
	CDPMsgList				m_msgList;					// filled by HandleClientMsg
	CDPMsgList				m_dispatchList;				// what DispatchMsgs is working on
	GUID					m_guidApplication;
	DPNHANDLE				m_hEnumHosts;
	HRESULT					m_hConnectResult;
	std::list<ConnectAttempt>	m_connectAttempts;
	bool					m_bCoInitialized;

	static DWORD			m_dwLinkQuality;			// 0..255, what the server sent with its last ping reply
	static DWORD			m_dwLastMsgReceivedTime;
	static DWORD			m_dwPingSendTime;
	static DWORD			m_dwPingReceiveTime;
	static DWORD			m_dwPingSendCount;
	static DWORD			m_dwPingReceiveCount;
	static DWORD			m_dwPingLastTime;
	static DWORD			m_dwRoundTripTime;
	static DWORD			m_dwSourcePort;
};

#endif // DPCLIENT_H
