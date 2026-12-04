#include <DACOM.h>
#include <TSmartPointer.h>

#include "DPServer.h"
#include "DPClientProxy.h"
#include "DPMessage.h"
#include "Internal.h"

#include <windows.h>
#include <mmsystem.h>
#include <string.h>

#include <list>
#include <mutex>

#include <Core/Utf16.h>

/*
 * DPServer.cpp
 *
 * DirectPlay server (session host).
 *
 * DirectPlay calls HandleDPServerMsg() on its own threads; apart from
 * creating the proxy of a client that asks to connect, it only queues what
 * happened. DispatchMsgs(), on the thread of the game, hands the queue to the
 * client proxies and deletes the proxies of the clients that are gone.
 */

namespace
{
	// Every client proxy that exists, whether it is a player already or not.
	std::mutex g_proxiesLock;
	std::list<CDPClientProxy*> g_proxies;

	void ForgetProxy(CDPClientProxy* pProxy)
	{
		std::lock_guard<std::mutex> lock(g_proxiesLock);
		g_proxies.remove(pProxy);
	}

	// Copies a session name or password, cut to what the buffer holds. (The
	// shipped code copies text of any length.)
	void CopyText(WCHAR (&dest)[MAX_PATH], const unsigned short* pwszSource)
	{
		wcsncpy(dest, AsWide(pwszSource), MAX_PATH - 1);
		dest[MAX_PATH - 1] = 0;
	}
}

DWORD CDPServer::m_dwLastMsgReceivedTime = timeGetTime();
CDPServer* CDPServer::m_pServer = nullptr;

// DirectPlay's message handler. Runs on DirectPlay's threads: everything is
// queued for DispatchMsgs().
long __stdcall CDPServer::HandleDPServerMsg(void* pvUserContext, unsigned long dwMessageType, void* pMessage)
{
	HRESULT hResult = S_OK;
	CDPServer* pServer = (CDPServer*)pvUserContext;

	switch (dwMessageType)
	{
	case DPN_MSGID_CREATE_PLAYER:
		{
			DPNMSG_CREATE_PLAYER* pCreate = (DPNMSG_CREATE_PLAYER*)pMessage;
			CDPClientProxy* pProxy = (CDPClientProxy*)pCreate->pvPlayerContext;

			if (pProxy == nullptr)
			{
				// No context: this is the server's own player.
				pServer->m_dpnidLocal = pCreate->dpnidPlayer;
			}
			else
			{
				pProxy->m_dpnid = pCreate->dpnidPlayer;

				CDPMessage* pMsg = new CDPMessage;

				pMsg->m_dwType = DPMSG_CONNECT;
				pMsg->m_pContext = pProxy;
				pServer->m_msgList.Add(pMsg);
			}
		}
		break;

	case DPN_MSGID_DESTROY_PLAYER:
		{
			DPNMSG_DESTROY_PLAYER* pDestroy = (DPNMSG_DESTROY_PLAYER*)pMessage;
			CDPClientProxy* pProxy = (CDPClientProxy*)pDestroy->pvPlayerContext;

			if (pProxy == nullptr)
			{
				pServer->m_dpnidLocal = 0;
			}
			else
			{
				CDPMessage* pMsg = new CDPMessage;

				pMsg->m_dwType = DPMSG_DISCONNECT;
				pMsg->m_pContext = pProxy;
				pServer->m_msgList.Add(pMsg);
			}
		}
		break;

	case DPN_MSGID_INDICATE_CONNECT:
		{
			DPNMSG_INDICATE_CONNECT* pConnect = (DPNMSG_INDICATE_CONNECT*)pMessage;
			CDPClientProxy* pProxy = pServer->CreateClientProxy();

			pProxy->m_pServer = pServer;
			pConnect->pvPlayerContext = pProxy;

			std::lock_guard<std::mutex> lock(g_proxiesLock);
			g_proxies.push_back(pProxy);
		}
		break;

	case DPN_MSGID_INDICATED_CONNECT_ABORTED:
		{
			DPNMSG_INDICATED_CONNECT_ABORTED* pAborted = (DPNMSG_INDICATED_CONNECT_ABORTED*)pMessage;
			CDPClientProxy* pProxy = (CDPClientProxy*)pAborted->pvPlayerContext;

			if (pProxy != nullptr)
			{
				CDPMessage* pMsg = new CDPMessage;

				pMsg->m_pContext = pProxy;
				pMsg->m_dwType = DPMSG_CONNECT_ABORTED;
				pServer->m_msgList.Add(pMsg);
			}
		}
		break;

	case DPN_MSGID_RECEIVE:
		{
			DPNMSG_RECEIVE* pReceive = (DPNMSG_RECEIVE*)pMessage;
			CDPClientProxy* pProxy = (CDPClientProxy*)pReceive->pvPlayerContext;

			if (pProxy != nullptr)
			{
				CDPMessage* pMsg = new CDPMessage;

				pMsg->m_dpnidSender = pReceive->dpnidSender;
				pMsg->m_dwSize = pReceive->dwReceiveDataSize;
				pMsg->m_pData = pReceive->pReceiveData;
				pMsg->m_hBuffer = pReceive->hBufferHandle;
				pMsg->m_pContext = pProxy;
				pServer->m_msgList.Add(pMsg);

				m_dwLastMsgReceivedTime = timeGetTime();

				// The buffer stays ours until DispatchMsgs() returns it.
				hResult = DPNSUCCESS_PENDING;
			}
		}
		break;

	case DPN_MSGID_ENUM_HOSTS_QUERY:
		{
			DPNMSG_ENUM_HOSTS_QUERY* pQuery = (DPNMSG_ENUM_HOSTS_QUERY*)pMessage;

			pQuery->pvResponseData = pServer->m_dwEnumResponseSize != 0 ? pServer->m_enumResponse : nullptr;
			pQuery->dwResponseDataSize = pServer->m_dwEnumResponseSize;
		}
		break;

	case DPN_MSGID_SEND_COMPLETE:
		{
			DPNMSG_SEND_COMPLETE* pComplete = (DPNMSG_SEND_COMPLETE*)pMessage;
			CDPClientProxy* pProxy = (CDPClientProxy*)pComplete->pvUserContext;

			if (pProxy != nullptr)
			{
				pProxy->OnMsgSent(pComplete->dwSendTime);
			}
		}
		break;
	}

	return hResult;
}

void CDPServer::DispatchMsgs()
{
	if (!m_bHosting)
	{
		return;
	}

	CDPMsgList msgs;

	msgs.Lock();
	msgs.CopyList(m_msgList);

	CDPMessage* pMsg;

	while ((pMsg = msgs.GetNextMsg()) != nullptr)
	{
		CDPClientProxy* pProxy = (CDPClientProxy*)pMsg->m_pContext;

		switch (pMsg->m_dwType)
		{
		case DPMSG_RECEIVE:
			if (pMsg->GetSize() == 1)
			{
				// A single byte is a ping: answer with the quality of the
				// link.
				double dSaturation = pProxy->GetLinkSaturation();

				if (dSaturation > 1.0)
				{
					dSaturation = 1.0;
				}

				BYTE quality = 255 - (BYTE)(dSaturation * 255.0);

				SendTo(pProxy, &quality, sizeof(quality));
			}
			else
			{
				pProxy->OnReceive(pMsg->GetData(), pMsg->GetSize());
			}

			if (pMsg->m_hBuffer != 0)
			{
				m_pDP->ReturnBuffer(pMsg->m_hBuffer, 0);
			}
			break;

		case DPMSG_CONNECT:
			pProxy->OnConnect(S_OK);
			break;

		case DPMSG_DISCONNECT:
			pProxy->OnDisconnect();

			ForgetProxy(pProxy);
			delete pProxy;
			break;

		case DPMSG_CONNECT_ABORTED:
			ForgetProxy(pProxy);
			delete pProxy;
			break;
		}

		delete pMsg;
	}

	msgs.Unlock();

	std::lock_guard<std::mutex> lock(g_proxiesLock);

	for (CDPClientProxy* pProxy : g_proxies)
	{
		pProxy->UpdateQueueHistory();
	}
}

CDPServer::CDPServer()
{
	m_pDP = nullptr;
	m_bHosting = false;
	m_dwEnumResponseSize = 0;
	m_dwNumHostAddresses = 0;
	m_pServer = this;

	if (CoCreateInstance(CLSID_DirectPlay8Server, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Server, (LPVOID*)&m_pDP) != S_OK)
	{
		ReportCriticalWarning(DALIB_WARNING_DIRECTPLAY_MISSING);
		return;
	}

	if (m_pDP != nullptr)
	{
		m_pDP->Initialize(this, HandleDPServerMsg, 0);

		ZeroMemory(&m_appDesc, sizeof(m_appDesc));
		m_appDesc.dwSize = sizeof(m_appDesc);
		m_appDesc.dwFlags = DPNSESSION_CLIENT_SERVER;
		m_appDesc.dwMaxPlayers = 16;
		m_appDesc.pwszSessionName = m_wszSessionName;

		SetSessionName(AsU16(L"DPServer Generic"));

		m_appDesc.pwszPassword = nullptr;
		m_appDesc.dwFlags &= ~DPNSESSION_REQUIREPASSWORD;
		UpdateDescription();

		m_appDesc.guidApplication = DALib::APPLICATION_GUID;

		DPN_CAPS caps;

		caps.dwSize = sizeof(caps);
		caps.dwFlags = 0;
		caps.dwConnectTimeout = 1000;
		caps.dwConnectRetries = 5;
		caps.dwTimeoutUntilKeepAlive = 1000;
		m_pDP->SetCaps(&caps, 0);
	}
}

CDPServer::~CDPServer()
{
	m_bHosting = false;
	m_msgList.SetEmptyEvent();

	ReleaseHostAddresses();

	if (m_pDP != nullptr)
	{
		m_pDP->Close(0);
		m_pDP->Release();
		m_pDP = nullptr;
	}

	m_pServer = nullptr;
}

void CDPServer::UpdateDescription()
{
	if (m_pDP != nullptr)
	{
		m_pDP->SetApplicationDesc(&m_appDesc, 0);
	}
}

void CDPServer::SetGUID(GUID& guidApplication)
{
	m_appDesc.guidApplication = guidApplication;
}

void CDPServer::SetSessionName(const unsigned short* pwszName)
{
	CopyText(m_wszSessionName, pwszName);
	UpdateDescription();
}

void CDPServer::SetMaxPlayers(int nMaxPlayers)
{
	// The server itself is a player, too.
	m_appDesc.dwMaxPlayers = nMaxPlayers + 1;
	UpdateDescription();
}

void CDPServer::SetPassword(const unsigned short* pwszPassword)
{
	if (*pwszPassword == 0)
	{
		m_appDesc.pwszPassword = nullptr;
		m_appDesc.dwFlags &= ~DPNSESSION_REQUIREPASSWORD;
	}
	else
	{
		CopyText(m_wszPassword, pwszPassword);
		m_appDesc.pwszPassword = m_wszPassword;
		m_appDesc.dwFlags |= DPNSESSION_REQUIREPASSWORD;
	}

	UpdateDescription();
}

// Fetches the addresses the session is hosted on.
void CDPServer::GetHostAddresses()
{
	if (m_pDP != nullptr && m_dwNumHostAddresses == 0)
	{
		m_dwNumHostAddresses = DPSERVER_MAX_HOST_ADDRESSES;

		if (m_pDP->GetLocalHostAddresses(m_pHostAddresses, &m_dwNumHostAddresses, 0) != S_OK)
		{
			m_dwNumHostAddresses = 0;
			return;
		}

		for (DWORD i = 0; i < m_dwNumHostAddresses; i++)
		{
			char szURL[1024];
			DWORD dwSize = sizeof(szURL);

			// (The shipped code prints the buffer whether it was filled or
			// not.)
			if (m_pHostAddresses[i]->GetURLA(szURL, &dwSize) != S_OK)
			{
				szURL[0] = 0;
			}

			OutputDebugStringA("\n");
			OutputDebugStringA("HOSTING URL: ");
			OutputDebugStringA(szURL);
			OutputDebugStringA("\n\n");
		}
	}
}

void CDPServer::ReleaseHostAddresses()
{
	for (DWORD i = 0; i < m_dwNumHostAddresses; i++)
	{
		m_pHostAddresses[i]->Release();
		m_pHostAddresses[i] = nullptr;
	}

	m_dwNumHostAddresses = 0;
}

CDPClientProxy* CDPServer::CreateClientProxy()
{
	return new CDPClientProxy;
}

bool CDPServer::BeginHosting(unsigned int nPort)
{
	if (m_pDP == nullptr)
	{
		return false;
	}

	if (!m_bHosting)
	{
		COMPTR<IDirectPlay8Address> deviceAddress;

		// (The shipped code uses the address without looking whether it was
		// created.)
		if (CoCreateInstance(CLSID_DirectPlay8Address, nullptr, CLSCTX_INPROC_SERVER, IID_IDirectPlay8Address, deviceAddress) != S_OK)
		{
			return false;
		}

		deviceAddress->SetSP(&CLSID_DP8SP_TCPIP);

		if (nPort != 0)
		{
			deviceAddress->AddComponent(DPNA_KEY_PORT, &nPort, sizeof(DWORD), DPNA_DATATYPE_DWORD);
		}

		IDirectPlay8Address* pDeviceAddress = deviceAddress;

		if (m_pDP->Host(&m_appDesc, &pDeviceAddress, 1, nullptr, nullptr, nullptr, 0) != S_OK)
		{
			return false;
		}

		m_bHosting = true;
		GetHostAddresses();
	}

	return true;
}

// As shipped: the server still counts as hosting afterwards.
void CDPServer::StopHosting()
{
	if (m_pDP != nullptr)
	{
		m_pDP->Close(0);
	}
}

void CDPServer::GetPort(std::vector<unsigned long>& ports)
{
	for (DWORD i = 0; i < m_dwNumHostAddresses; i++)
	{
		DWORD dwSize = sizeof(DWORD);
		DWORD dwType = DPNA_DATATYPE_DWORD;
		DWORD dwPort = 0;

		m_pHostAddresses[i]->GetComponentByName(DPNA_KEY_PORT, &dwPort, &dwSize, &dwType);

		ports.push_back(dwPort);
	}
}

bool CDPServer::SendTo(CDPClientProxy* pProxy, void* pData, unsigned long dwSize)
{
	if (m_pDP != nullptr && pProxy != nullptr)
	{
		DPNHANDLE hAsync = 0;
		DPN_BUFFER_DESC desc;

		desc.dwBufferSize = dwSize;
		desc.pBufferData = (BYTE*)pData;

		const HRESULT hResult = m_pDP->SendTo(pProxy->m_dpnid, &desc, 1, 0, pProxy, &hAsync, DPNSEND_GUARANTEED | DPNSEND_COALESCE);

		if (hResult == S_OK || hResult == DPNSUCCESS_PENDING)
		{
			return true;
		}
	}

	return false;
}

void CDPServer::DisconnectClient(unsigned long dpnid)
{
	if (m_pDP != nullptr)
	{
		m_pDP->DestroyClient(dpnid, nullptr, 0, 0);
	}
}

bool CDPServer::GetConnectionStats(CDPClientProxy* pProxy, DPN_CONNECTION_INFO* pInfo)
{
	if (m_pDP != nullptr && pProxy != nullptr && pInfo != nullptr)
	{
		pInfo->dwSize = sizeof(DPN_CONNECTION_INFO);
		return m_pDP->GetConnectionInfo(pProxy->m_dpnid, pInfo, 0) == S_OK;
	}

	return false;
}

bool CDPServer::GetConnectionStats(DPN_CONNECTION_INFO* pInfo)
{
	if (m_pDP != nullptr && pInfo != nullptr)
	{
		pInfo->dwSize = sizeof(DPN_CONNECTION_INFO);
		return m_pDP->GetConnectionInfo(m_dpnidLocal, pInfo, 0) == S_OK;
	}

	return false;
}

unsigned int CDPServer::GetSendQSize(CDPClientProxy* pProxy)
{
	if (m_pDP != nullptr && pProxy != nullptr)
	{
		DWORD dwNumMsgs = 0;
		DWORD dwNumBytes = 0;

		m_pDP->GetSendQueueInfo(pProxy->m_dpnid, &dwNumMsgs, &dwNumBytes, DPNGETSENDQUEUEINFO_PRIORITY_NORMAL);

		return dwNumMsgs;
	}

	return 0;
}

unsigned int CDPServer::GetSendQBytes(CDPClientProxy* pProxy)
{
	if (m_pDP != nullptr && pProxy != nullptr)
	{
		DWORD dwNumMsgs = 0;
		DWORD dwNumBytes = 0;

		m_pDP->GetSendQueueInfo(pProxy->m_dpnid, &dwNumMsgs, &dwNumBytes, DPNGETSENDQUEUEINFO_PRIORITY_NORMAL);

		return dwNumBytes;
	}

	return 0;
}

bool CDPServer::SetEnumResponse(void* pData, unsigned long dwSize)
{
	if (dwSize > DPSERVER_MAX_ENUM_RESPONSE)
	{
		return false;
	}

	if (pData != nullptr)
	{
		memcpy(m_enumResponse, pData, dwSize);
		m_dwEnumResponseSize = dwSize;
	}
	else
	{
		m_dwEnumResponseSize = 0;
	}

	return true;
}

unsigned long CDPServer::GetLastMsgTimestamp()
{
	return m_dwLastMsgReceivedTime;
}

void CDPServer::CrashCleanup()
{
	if (m_pServer != nullptr)
	{
		m_pServer->StopHosting();
	}
}
