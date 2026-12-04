#include <DACOM.h>
#include <TSmartPointer.h>

#include "DPClient.h"
#include "DPMessage.h"
#include "Compressor.h"
#include "Internal.h"

#include <windows.h>
#include <mmsystem.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <Core/Utf16.h>

/*
 * DPClient.cpp
 *
 * DirectPlay client connection.
 *
 * DirectPlay calls HandleClientMsg() on its own threads; it only queues what
 * happened. DispatchMsgs(), on the thread of the game, hands the queue to the
 * handler methods.
 *
 * The data of the server arrives in blocks that may or may not be zlib
 * streams (see CDPClientProxy::SendMsgs); a single byte is the server's
 * answer to a ping.
 */

namespace
{
	// A received block unpacks to less than this.
	const DWORD MAX_UNPACKED_SIZE = 0x8000;

	// Milliseconds between two pings.
	const DWORD PING_INTERVAL = 1000;
}

DWORD CDPClient::m_dwLinkQuality = 255;
DWORD CDPClient::m_dwLastMsgReceivedTime = timeGetTime();
DWORD CDPClient::m_dwPingSendTime = 0;
DWORD CDPClient::m_dwPingReceiveTime = 0;
DWORD CDPClient::m_dwPingSendCount = 0;
DWORD CDPClient::m_dwPingReceiveCount = 0;
DWORD CDPClient::m_dwPingLastTime = 0;
DWORD CDPClient::m_dwRoundTripTime = 0;
DWORD CDPClient::m_dwSourcePort = 0;

// The client the static functions talk to: the one created last.
static CDPClient* g_pClient = nullptr;

//-----------------------------------------------------------------------------
// The answer of a server to an enumeration. DirectPlay's structure is gone
// when the message handler returns, so the queue gets a copy of what the
// game reads: the address of the sender, the response data and, of the
// application description, everything but the password and the reserved
// data.
//-----------------------------------------------------------------------------

static DPNMSG_ENUM_HOSTS_RESPONSE* CopyEnumHostsResponse(const DPNMSG_ENUM_HOSTS_RESPONSE* pResponse)
{
	pResponse->pAddressSender->AddRef();

	DPNMSG_ENUM_HOSTS_RESPONSE* pCopy = (DPNMSG_ENUM_HOSTS_RESPONSE*)malloc(sizeof(DPNMSG_ENUM_HOSTS_RESPONSE));

	pCopy->dwSize = sizeof(DPNMSG_ENUM_HOSTS_RESPONSE);
	pCopy->pAddressSender = pResponse->pAddressSender;
	pCopy->pAddressDevice = nullptr;

	if (pResponse->pvResponseData != nullptr)
	{
		pCopy->pvResponseData = malloc(pResponse->dwResponseDataSize);
		pCopy->dwResponseDataSize = pResponse->dwResponseDataSize;
		memcpy(pCopy->pvResponseData, pResponse->pvResponseData, pCopy->dwResponseDataSize);
	}
	else
	{
		pCopy->pvResponseData = nullptr;
		pCopy->dwResponseDataSize = 0;
	}

	pCopy->pvUserContext = pResponse->pvUserContext;
	pCopy->dwRoundTripLatencyMS = pResponse->dwRoundTripLatencyMS;

	const DPN_APPLICATION_DESC* pDesc = pResponse->pApplicationDescription;
	DPN_APPLICATION_DESC* pDescCopy = (DPN_APPLICATION_DESC*)malloc(sizeof(DPN_APPLICATION_DESC));

	pDescCopy->dwSize = sizeof(DPN_APPLICATION_DESC);
	pDescCopy->dwFlags = pDesc->dwFlags;
	pDescCopy->guidInstance = pDesc->guidInstance;
	pDescCopy->guidApplication = pDesc->guidApplication;
	pDescCopy->dwMaxPlayers = pDesc->dwMaxPlayers;
	pDescCopy->dwCurrentPlayers = pDesc->dwCurrentPlayers;

	const size_t nameSize = (wcslen(pDesc->pwszSessionName) + 1) * sizeof(WCHAR);

	pDescCopy->pwszSessionName = (WCHAR*)malloc(nameSize);
	memcpy(pDescCopy->pwszSessionName, pDesc->pwszSessionName, nameSize);
	pDescCopy->pwszPassword = nullptr;
	pDescCopy->pvReservedData = nullptr;
	pDescCopy->dwReservedDataSize = 0;
	pDescCopy->pvApplicationReservedData = nullptr;
	pDescCopy->dwApplicationReservedDataSize = 0;

	pCopy->pApplicationDescription = pDescCopy;

	return pCopy;
}

static void FreeEnumHostsResponse(DPNMSG_ENUM_HOSTS_RESPONSE* pResponse)
{
	pResponse->pAddressSender->Release();
	free(pResponse->pApplicationDescription->pwszSessionName);
	free((void*)pResponse->pApplicationDescription);
	if (pResponse->pvResponseData != nullptr)
	{
		free(pResponse->pvResponseData);
	}
	free(pResponse);
}

//-----------------------------------------------------------------------------

// DirectPlay's message handler. Runs on DirectPlay's threads: everything is
// queued for DispatchMsgs().
long __stdcall CDPClient::HandleClientMsg(void* pvUserContext, unsigned long dwMessageType, void* pMessage)
{
	HRESULT hResult = S_OK;
	CDPClient* pClient = (CDPClient*)pvUserContext;

	switch (dwMessageType)
	{
	case DPN_MSGID_RECEIVE:
		{
			DPNMSG_RECEIVE* pReceive = (DPNMSG_RECEIVE*)pMessage;
			DPN_CONNECTION_INFO info = {};

			info.dwSize = sizeof(info);
			pClient->m_pDP->GetConnectionInfo(&info, 0);

			m_dwLastMsgReceivedTime = timeGetTime();

			if (pReceive->dwReceiveDataSize > 1)
			{
				CDPMessage* pMsg = new CDPMessage;

				pMsg->m_dpnidSender = pReceive->dpnidSender;
				pMsg->m_dwSize = pReceive->dwReceiveDataSize;
				pMsg->m_pData = pReceive->pReceiveData;
				pMsg->m_hBuffer = pReceive->hBufferHandle;
				pMsg->m_pContext = pClient;
				pClient->m_msgList.Add(pMsg);

				// The buffer stays ours until DispatchMsgs() returns it.
				hResult = DPNSUCCESS_PENDING;
			}
			else
			{
				// A single byte is the server's answer to our ping: its link
				// quality.
				m_dwPingReceiveTime = m_dwLastMsgReceivedTime;
				m_dwLinkQuality = *pReceive->pReceiveData;
				m_dwPingReceiveCount++;
			}

			m_dwRoundTripTime = info.dwRoundTripLatencyMS;
		}
		break;

	case DPN_MSGID_CONNECT_COMPLETE:
		if (pClient != nullptr)
		{
			DPNMSG_CONNECT_COMPLETE* pComplete = (DPNMSG_CONNECT_COMPLETE*)pMessage;

			m_dwLastMsgReceivedTime = timeGetTime();

			CDPMessage* pMsg = new CDPMessage;

			pMsg->m_pContext = pClient;
			pMsg->m_dwType = DPMSG_CONNECT;
			pMsg->m_hResult = pComplete->hResultCode;
			pClient->m_msgList.Add(pMsg);
		}
		break;

	case DPN_MSGID_ASYNC_OP_COMPLETE:
		if (pClient != nullptr)
		{
			DPNMSG_ASYNC_OP_COMPLETE* pComplete = (DPNMSG_ASYNC_OP_COMPLETE*)pMessage;

			if (pComplete->hAsyncOp == pClient->m_hEnumHosts)
			{
				pClient->m_hEnumHosts = 0;
			}
		}
		break;

	case DPN_MSGID_TERMINATE_SESSION:
		if (pClient != nullptr)
		{
			m_dwLastMsgReceivedTime = timeGetTime();

			CDPMessage* pMsg = new CDPMessage;

			pMsg->m_pContext = pClient;
			pMsg->m_dwType = DPMSG_DISCONNECT;
			pClient->m_msgList.Add(pMsg);
		}
		break;

	case DPN_MSGID_ENUM_HOSTS_RESPONSE:
		if (pClient != nullptr)
		{
			CDPMessage* pMsg = new CDPMessage;

			pMsg->m_pContext = pClient;
			pMsg->m_dwType = DPMSG_ENUM_HOSTS_RESPONSE;
			pMsg->m_pData = (BYTE*)CopyEnumHostsResponse((DPNMSG_ENUM_HOSTS_RESPONSE*)pMessage);
			pMsg->m_dwSize = sizeof(DPNMSG_ENUM_HOSTS_RESPONSE);
			pClient->m_msgList.Add(pMsg);
		}
		break;
	}

	return hResult;
}

void CDPClient::DispatchMsgs(unsigned long dwTime)
{
	// One ping a second, as long as the last one was answered. The time and
	// the count are set before the ping goes out: the answer arrives on a
	// DirectPlay thread and may be there before Send() returns.
	if (m_bConnected && m_dwPingSendCount == m_dwPingReceiveCount)
	{
		if (timeGetTime() - m_dwPingSendTime >= PING_INTERVAL)
		{
			m_dwPingSendTime = timeGetTime();
			m_dwPingSendCount++;

			BYTE ping = 1;

			Send(&ping, sizeof(ping));
		}
	}

	m_dispatchList.Lock();
	m_dispatchList.CopyList(m_msgList);

	CDPMessage* pMsg;

	while ((pMsg = m_dispatchList.GetNextMsg()) != nullptr)
	{
		switch (pMsg->m_dwType)
		{
		case DPMSG_RECEIVE:
			{
				static Compressor compressor;
				BYTE buffer[MAX_UNPACKED_SIZE];

				// A block that does not unpack was sent as it is.
				if (compressor.Decompress(pMsg->GetData(), pMsg->GetSize(), buffer, sizeof(buffer) - 1))
				{
					OnReceive(buffer, compressor.GetDecompressedSize());
				}
				else
				{
					OnReceive(pMsg->GetData(), pMsg->GetSize());
				}

				if (pMsg->m_hBuffer != 0)
				{
					GetClient()->ReturnBuffer(pMsg->m_hBuffer, 0);
				}
			}
			break;

		case DPMSG_CONNECT:
			if (pMsg->m_hResult == S_OK)
			{
				m_bConnected = true;
				m_connectAttempts.clear();
			}

			// A failure is reported once the last address was tried.
			if (m_connectAttempts.size() == 0 || !ProcessConnectAttempt())
			{
				m_hConnectResult = pMsg->m_hResult;
				OnConnect(pMsg->m_hResult);
			}
			break;

		case DPMSG_DISCONNECT:
			m_dwPingSendTime = timeGetTime();
			m_dwPingReceiveTime = 0;
			m_dwPingSendCount = 0;
			m_dwPingReceiveCount = 0;
			m_dwPingLastTime = 0;

			OnDisconnect();
			m_bConnected = false;
			break;

		case DPMSG_ENUM_HOSTS_RESPONSE:
			{
				DPNMSG_ENUM_HOSTS_RESPONSE* pResponse = (DPNMSG_ENUM_HOSTS_RESPONSE*)pMsg->m_pData;

				OnAddHost(pResponse);
				FreeEnumHostsResponse(pResponse);
			}
			break;
		}

		delete pMsg;
	}

	m_dispatchList.Unlock();
}

CDPClient::CDPClient()
{
	g_pClient = this;

	m_pDP = nullptr;
	m_bConnected = false;
	m_dwUnknown0C = 0;
	m_hEnumHosts = 0;

	// As shipped: whatever CoInitialize() returns, Cleanup() balances it.
	m_bCoInitialized = true;

	CoInitialize(nullptr);

	if (CoCreateInstance(CLSID_DirectPlay8Client, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Client, (LPVOID*)&m_pDP) != S_OK)
	{
		ReportCriticalWarning(DALIB_WARNING_DIRECTPLAY_MISSING);
		return;
	}

	if (m_pDP != nullptr)
	{
		m_pDP->Initialize(this, HandleClientMsg, 0);

		DPN_CAPS caps;

		caps.dwSize = sizeof(caps);
		caps.dwFlags = 0;
		caps.dwConnectTimeout = 3000;
		caps.dwConnectRetries = 1;
		caps.dwTimeoutUntilKeepAlive = 5000;
		m_pDP->SetCaps(&caps, 0);
	}
}

CDPClient::~CDPClient()
{
	if (g_pClient == this)
	{
		g_pClient = nullptr;
	}

	Cleanup();
}

IDirectPlay8Client* CDPClient::GetClient()
{
	return m_pDP;
}

void CDPClient::Cleanup()
{
	if (m_pDP != nullptr)
	{
		m_pDP->CancelAsyncOperation(0, DPNCANCEL_ALL_OPERATIONS);
		m_pDP->Close(0);
		m_pDP->Release();
		m_pDP = nullptr;
	}

	if (m_bCoInitialized)
	{
		CoUninitialize();
		m_bCoInitialized = false;
	}
}

bool CDPClient::AddConnectAttempt(const unsigned short* pwszURL, unsigned short* pwszPassword)
{
	if (m_bConnected)
	{
		return false;
	}

	ConnectAttempt attempt;

	attempt.first = AsWide(pwszURL);
	attempt.second = pwszPassword != nullptr ? AsWide(pwszPassword) : L"";

	m_connectAttempts.push_back(attempt);

	return true;
}

// Starts connecting to the next address of the list.
bool CDPClient::ProcessConnectAttempt()
{
	if (m_connectAttempts.size() == 0)
	{
		return false;
	}

	ConnectAttempt& attempt = m_connectAttempts.front();

	const bool bResult = ConnectToServer(AsU16(attempt.first.c_str()), attempt.second.size() != 0 ? AsU16(attempt.second.c_str()) : nullptr);

	m_connectAttempts.pop_front();

	return bResult;
}

bool CDPClient::ConnectToServer(const unsigned short* pwszURL, const unsigned short* pwszPassword)
{
	// (The shipped code calls into the missing client.)
	if (m_pDP == nullptr)
	{
		return false;
	}

	COMPTR<IDirectPlay8Address> hostAddress;
	COMPTR<IDirectPlay8Address> deviceAddress;

	m_dwPingSendTime = timeGetTime();
	m_dwPingReceiveTime = 0;
	m_dwPingSendCount = 0;
	m_dwPingReceiveCount = 0;
	m_dwPingLastTime = 0;

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Address, hostAddress) != S_OK)
	{
		return false;
	}

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Address, deviceAddress) != S_OK)
	{
		return false;
	}

	hostAddress->BuildFromURLW((WCHAR*)pwszURL);
	hostAddress->SetSP(&CLSID_DP8SP_TCPIP);
	deviceAddress->SetSP(&CLSID_DP8SP_TCPIP);

	if (m_dwSourcePort != 0)
	{
		deviceAddress->AddComponent(DPNA_KEY_PORT, &m_dwSourcePort, sizeof(DWORD), DPNA_DATATYPE_DWORD);
	}

	DPN_APPLICATION_DESC desc;

	ZeroMemory(&desc, sizeof(desc));
	desc.dwSize = sizeof(desc);
	desc.guidApplication = m_guidApplication;

	if (pwszPassword != nullptr)
	{
		desc.dwFlags |= DPNSESSION_REQUIREPASSWORD;
		desc.pwszPassword = (WCHAR*)pwszPassword;
	}

	DPNHANDLE hAsync = 0;

	m_hConnectResult = DPNSUCCESS_PENDING;

	// The result arrives as DPN_MSGID_CONNECT_COMPLETE. (The shipped code
	// keeps its references to the two addresses when the call fails.)
	const HRESULT hResult = m_pDP->Connect(&desc, hostAddress, deviceAddress, nullptr, nullptr, nullptr, 0, nullptr, &hAsync, 0);

	return hResult == S_OK || hResult == DPNSUCCESS_PENDING;
}

void CDPClient::Close()
{
	if (m_pDP != nullptr)
	{
		m_pDP->CancelAsyncOperation(0, DPNCANCEL_ALL_OPERATIONS);
		m_pDP->Close(0);
	}
}

void CDPClient::CancelEnums()
{
	if (m_pDP != nullptr)
	{
		m_pDP->CancelAsyncOperation(0, DPNCANCEL_ENUM);
	}
}

bool CDPClient::Send(unsigned char* pData, unsigned long dwSize)
{
	if (!m_bConnected)
	{
		return false;
	}

	DPNHANDLE hAsync = 0;
	DPN_BUFFER_DESC desc;

	desc.dwBufferSize = dwSize;
	desc.pBufferData = pData;

	const HRESULT hResult = m_pDP->Send(&desc, 1, 0, nullptr, &hAsync, DPNSEND_GUARANTEED | DPNSEND_COALESCE);

	return hResult == S_OK || hResult == DPNSUCCESS_PENDING;
}

void CDPClient::SetGUID(GUID& guidApplication)
{
	m_guidApplication = guidApplication;
}

// Searches the local network for servers of our application, until
// CancelEnums().
bool CDPClient::EnumerateHosts()
{
	if (m_pDP == nullptr)
	{
		return false;
	}

	DPN_APPLICATION_DESC desc;

	ZeroMemory(&desc, sizeof(desc));
	desc.dwSize = sizeof(desc);
	desc.guidApplication = m_guidApplication;

	// (The shipped code keeps its reference to the device address when
	// SetSP() fails on the host address.)
	COMPTR<IDirectPlay8Address> hostAddress;
	COMPTR<IDirectPlay8Address> deviceAddress;

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_ALL, IID_IDirectPlay8Address, hostAddress) != S_OK)
	{
		return false;
	}

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_ALL, IID_IDirectPlay8Address, deviceAddress) != S_OK)
	{
		return false;
	}

	if (hostAddress->SetSP(&CLSID_DP8SP_TCPIP) != S_OK)
	{
		return false;
	}

	if (deviceAddress->SetSP(&CLSID_DP8SP_TCPIP) != S_OK)
	{
		return false;
	}

	const HRESULT hResult = m_pDP->EnumHosts(&desc, hostAddress, deviceAddress, nullptr, 0, INFINITE, 0, 0, nullptr, &m_hEnumHosts, 0);

	return hResult == S_OK || hResult == DPNSUCCESS_PENDING;
}

// Asks one server for its description.
bool CDPClient::EnumerateHost(const unsigned short* pwszHostName, unsigned long dwPort, unsigned long dwEnumCount, unsigned long dwRetryInterval, unsigned long dwTimeOut)
{
	if (m_pDP == nullptr)
	{
		return false;
	}

	DPN_APPLICATION_DESC desc;
	DPNHANDLE hAsync = 0;

	ZeroMemory(&desc, sizeof(desc));
	desc.dwSize = sizeof(desc);
	desc.guidApplication = m_guidApplication;

	// (The shipped code keeps its references to the two addresses on every
	// failure below.)
	COMPTR<IDirectPlay8Address> hostAddress;
	COMPTR<IDirectPlay8Address> deviceAddress;

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Address, hostAddress) != S_OK)
	{
		return false;
	}

	if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Address, deviceAddress) != S_OK)
	{
		return false;
	}

	// A host name that does not fit is refused. (The shipped code writes
	// past the buffer.)
	WCHAR wszURL[1024];

	const int nLength = _snwprintf(wszURL, _countof(wszURL), DPNA_HEADER DPNA_KEY_HOSTNAME L"=%ls", AsWide(pwszHostName));

	if (nLength < 0 || nLength >= (int)_countof(wszURL))
	{
		return false;
	}

	if (hostAddress->BuildFromURLW(wszURL) != S_OK)
	{
		return false;
	}

	if (hostAddress->SetSP(&CLSID_DP8SP_TCPIP) != S_OK)
	{
		return false;
	}

	if (deviceAddress->SetSP(&CLSID_DP8SP_TCPIP) != S_OK)
	{
		return false;
	}

	if (dwPort != 0)
	{
		if (hostAddress->AddComponent(DPNA_KEY_PORT, &dwPort, sizeof(DWORD), DPNA_DATATYPE_DWORD) != S_OK)
		{
			return false;
		}
	}

	const HRESULT hResult = m_pDP->EnumHosts(&desc, hostAddress, deviceAddress, nullptr, 0, dwEnumCount, dwRetryInterval, dwTimeOut, this, &hAsync, DPNENUMHOSTS_NOBROADCASTFALLBACK);

	return hResult == S_OK || hResult == DPNSUCCESS_PENDING;
}

unsigned long CDPClient::GetLastMsgTimestamp()
{
	return m_dwLastMsgReceivedTime;
}

unsigned long CDPClient::GetPingDelay()
{
	if (m_dwPingSendCount == 0)
	{
		return 0;
	}

	if (m_dwPingSendCount == m_dwPingReceiveCount)
	{
		m_dwPingLastTime = m_dwPingReceiveTime - m_dwPingSendTime;
		return m_dwPingLastTime;
	}

	// Still waiting for the answer.
	const DWORD dwElapsed = timeGetTime() - m_dwPingSendTime;

	if (dwElapsed > m_dwPingLastTime)
	{
		return dwElapsed;
	}

	return m_dwPingLastTime;
}

unsigned long CDPClient::GetSendQueueSize()
{
	DWORD dwNumMsgs = 0;

	if (g_pClient != nullptr && g_pClient->m_pDP != nullptr)
	{
		g_pClient->m_pDP->GetSendQueueInfo(&dwNumMsgs, nullptr, DPNGETSENDQUEUEINFO_PRIORITY_NORMAL);
	}

	return dwNumMsgs;
}

bool CDPClient::IsPingOutstanding()
{
	return m_dwPingReceiveCount < m_dwPingSendCount;
}

void CDPClient::SetSourcePort(unsigned long dwPort)
{
	m_dwSourcePort = dwPort;
}

unsigned long CDPClient::GetLinkQuality()
{
	return m_dwLinkQuality;
}
