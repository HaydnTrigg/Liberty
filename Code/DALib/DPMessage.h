#pragma once

#ifndef DPMESSAGE_H
#define DPMESSAGE_H

#include <windows.h>

#include "DALib.h"
#include "DirectPlay/dplay8.h"

/*
 * DPMessage.h
 *
 * One DirectPlay event, queued by the DirectPlay worker threads for the game
 * thread (CDPClient / CDPServer), or one block of data waiting to be sent
 * (CDPClientProxy).
 */

// CDPMessage::m_dwType
enum
{
	DPMSG_RECEIVE = 0,				// m_pData / m_dwSize / m_hBuffer: data from m_dpnidSender
	DPMSG_CONNECT,					// client: connect attempt completed (m_hResult), server: player created
	DPMSG_CONNECT_ABORTED,			// server: an indicated connection never became a player
	DPMSG_DISCONNECT,				// client: session terminated, server: player destroyed
	DPMSG_ENUM_HOSTS_RESPONSE		// client: m_pData is a copy of the DPNMSG_ENUM_HOSTS_RESPONSE
};

class DALIB_DEC CDPMessage
{
public:
	CDPMessage();
	virtual ~CDPMessage();

	unsigned char* const GetData()
	{
		return m_pData;
	}

	const unsigned long GetSize()
	{
		return m_dwSize;
	}

	DWORD		m_dwType;
	BYTE*		m_pData;			// not owned by the message: whoever queued it knows where it came from
	DWORD		m_dwSize;
	DPNHANDLE	m_hBuffer;			// DirectPlay's buffer to give back with ReturnBuffer()
	DPNID		m_dpnidSender;
	void*		m_pContext;			// the CDPClient / CDPClientProxy the message is for
	HRESULT		m_hResult;			// DPMSG_CONNECT of a client only; not initialized otherwise
};

#endif // DPMESSAGE_H
