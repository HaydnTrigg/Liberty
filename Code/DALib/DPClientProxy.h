#pragma once

#ifndef DPCLIENTPROXY_H
#define DPCLIENTPROXY_H

#include <windows.h>

#include "DALib.h"
#include "DirectPlay/dplay8.h"
#include "DPMsgHandler.h"
#include "DPMsgList.h"

/*
 * DPClientProxy.h
 *
 * The server's end of the connection to one client. CDPServer creates one
 * through CreateClientProxy() when a client asks to connect, delivers the
 * client's events to its IDPMsgHandler methods and deletes it when the client
 * is gone. The game derives its own client class from it.
 */

class CDPServer;

class DALIB_DEC CDPClientProxy : public IDPMsgHandler
{
public:
	CDPClientProxy();
	virtual ~CDPClientProxy();

	// Queues a copy of the data and sends what the queue holds, packed into
	// packets (SendMsgs).
	bool Send(void* pData, unsigned long dwSize);
	bool SendMsgs();
	bool Disconnect();

	bool GetConnectionStats(DPN_CONNECTION_INFO* pInfo);
	void OnMsgSent(unsigned long dwSendTime);

	// 0..1 and above: how full the send queue has been over the last three
	// seconds. UpdateQueueHistory() takes the samples; the server calls it for
	// every proxy when it dispatches.
	double GetLinkSaturation();
	void UpdateQueueHistory();

	// What waits here and in DirectPlay's own queue.
	unsigned int GetSendQSize();
	unsigned int GetSendQBytes();

	CDPServer*		m_pServer;
	DPNID			m_dpnid;
	DWORD			m_dwLastSendTime;
	CDPMsgList		m_sendQueue;
	DWORD			m_dwSendQBytes;
	DWORD			m_dwSendQSize;
	DWORD			m_dwQueueHistory[3];		// bytes queued, one sample a second, newest first
	DWORD			m_dwLastHistoryTime;
	double			m_dLinkSaturation;
	bool			m_bSendOK;					// cleared for good by the first send that fails
};

#endif // DPCLIENTPROXY_H
