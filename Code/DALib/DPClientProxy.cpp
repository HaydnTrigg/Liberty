#include "DPClientProxy.h"
#include "DPServer.h"
#include "DPMessage.h"
#include "Compressor.h"

#include <windows.h>
#include <mmsystem.h>
#include <stdlib.h>
#include <string.h>

/*
 * DPClientProxy.cpp
 *
 * The server's end of the connection to one client.
 */

namespace
{
	// Messages are collected into packets of this size before they are
	// compressed and sent.
	const DWORD PACKET_SIZE = 1024;

	// Room for a packet that grows when it is compressed.
	const DWORD PACKED_SIZE = 2048;

	// Messages from this size on are sent as they are.
	const DWORD MAX_COMPRESSED_MESSAGE_SIZE = 0x7FFF;

	// Milliseconds between two samples of the queue history.
	const DWORD HISTORY_INTERVAL = 1000;
}

CDPClientProxy::CDPClientProxy()
{
	m_pServer = nullptr;
	m_dpnid = 0;
	m_dwLastSendTime = timeGetTime();
	m_dwSendQBytes = 0;
	m_dwSendQSize = 0;
	m_dLinkSaturation = 0.0;
	m_bSendOK = true;

	for (int i = 0; i < 3; i++)
	{
		m_dwQueueHistory[i] = 1000;
	}

	m_dwLastHistoryTime = m_dwLastSendTime;
}

CDPClientProxy::~CDPClientProxy()
{
	m_pServer = nullptr;
	m_dpnid = 0;
}

// Sends the queued messages: as many as fit go into one packet, and the
// packet is compressed when that makes it smaller. A message that is too big
// for a packet is sent on its own.
bool CDPClientProxy::SendMsgs()
{
	static Compressor compressor;

	if (!m_bSendOK)
	{
		return false;
	}

	// Sends a block compressed if that works and does not make it bigger,
	// else as it is.
	const auto sendPacked = [this](void* pData, DWORD dwSize, void* pPacked, DWORD dwPackedSize)
	{
		if (compressor.Compress(pData, dwSize, pPacked, dwPackedSize) && compressor.GetCompressedSize() <= dwSize)
		{
			m_bSendOK = m_pServer->SendTo(this, pPacked, compressor.GetCompressedSize());
		}
		else
		{
			m_bSendOK = m_pServer->SendTo(this, pData, dwSize);
		}
	};

	m_sendQueue.Lock();

	if (m_sendQueue.PeekNextMsg() != nullptr)
	{
		BYTE packet[PACKET_SIZE];
		BYTE packed[PACKED_SIZE];
		DWORD dwPacketSize = 0;

		m_dwLastSendTime = timeGetTime();

		while (m_bSendOK)
		{
			CDPMessage* pMsg = m_sendQueue.PeekNextMsg();

			if (pMsg == nullptr)
			{
				break;
			}

			if (pMsg->GetSize() + dwPacketSize <= PACKET_SIZE)
			{
				memcpy(&packet[dwPacketSize], pMsg->GetData(), pMsg->GetSize());
				dwPacketSize += pMsg->GetSize();

				m_dwSendQBytes -= pMsg->GetSize();
				m_dwSendQSize--;
			}
			else if (dwPacketSize != 0)
			{
				// The packet is full: send it and look at this message again.
				sendPacked(packet, dwPacketSize, packed, PACKED_SIZE);
				dwPacketSize = 0;
				continue;
			}
			else
			{
				// Too big for a packet.
				m_dwSendQBytes -= pMsg->GetSize();
				m_dwSendQSize--;

				if (pMsg->GetSize() < MAX_COMPRESSED_MESSAGE_SIZE)
				{
					// The most a block can grow to (zlib's bound).
					const DWORD dwBufferSize = pMsg->GetSize() * 101 / 100 + 13;
					void* pBuffer = malloc(dwBufferSize);

					// As shipped: the packet, which is empty here, is sent
					// first, as a message without data. What it returns is
					// replaced by the result of the send that follows.
					sendPacked(packet, dwPacketSize, packed, PACKED_SIZE);

					if (pBuffer != nullptr)
					{
						sendPacked(pMsg->GetData(), pMsg->GetSize(), pBuffer, dwBufferSize);
						free(pBuffer);
					}
					else
					{
						m_bSendOK = m_pServer->SendTo(this, pMsg->GetData(), pMsg->GetSize());
					}
				}
				else
				{
					m_bSendOK = m_pServer->SendTo(this, pMsg->GetData(), pMsg->GetSize());
				}
			}

			m_sendQueue.GetNextMsg();
			free(pMsg->GetData());
			delete pMsg;
		}

		if (m_bSendOK && dwPacketSize != 0)
		{
			sendPacked(packet, dwPacketSize, packed, PACKED_SIZE);
		}
	}

	m_sendQueue.Unlock();

	return true;
}

bool CDPClientProxy::Send(void* pData, unsigned long dwSize)
{
	CDPMessage* pMsg = new CDPMessage;

	pMsg->m_dpnidSender = m_dpnid;
	pMsg->m_pData = (BYTE*)malloc(dwSize);
	pMsg->m_dwSize = dwSize;
	memcpy(pMsg->m_pData, pData, dwSize);

	m_sendQueue.Lock();
	m_dwSendQBytes += dwSize;
	m_dwSendQSize++;
	m_sendQueue.Add(pMsg);
	m_sendQueue.Unlock();

	SendMsgs();

	return true;
}

bool CDPClientProxy::Disconnect()
{
	m_pServer->DisconnectClient(m_dpnid);
	return true;
}

bool CDPClientProxy::GetConnectionStats(DPN_CONNECTION_INFO* pInfo)
{
	if (m_pServer == nullptr)
	{
		return false;
	}

	return m_pServer->GetConnectionStats(this, pInfo);
}

void CDPClientProxy::OnMsgSent(unsigned long dwSendTime)
{
}

double CDPClientProxy::GetLinkSaturation()
{
	return m_dLinkSaturation;
}

void CDPClientProxy::UpdateQueueHistory()
{
	const DWORD dwTime = timeGetTime();

	if (dwTime - m_dwLastHistoryTime > HISTORY_INTERVAL)
	{
		m_dwLastHistoryTime = dwTime;

		const DWORD dwBytes = GetSendQBytes();
		DWORD dwTotal = dwBytes;

		for (int i = 1; i >= 0; i--)
		{
			m_dwQueueHistory[i + 1] = m_dwQueueHistory[i];
			dwTotal += m_dwQueueHistory[i];
		}

		m_dwQueueHistory[0] = dwBytes;

		// 2000 bytes waiting on average is a saturated link.
		m_dLinkSaturation = (double)(dwTotal / 3) * 0.0005;
	}
}

unsigned int CDPClientProxy::GetSendQSize()
{
	return m_pServer->GetSendQSize(this) + m_dwSendQSize;
}

unsigned int CDPClientProxy::GetSendQBytes()
{
	return m_pServer->GetSendQBytes(this) + m_dwSendQBytes;
}
