#include "GunWrapper.h"

#include <windows.h>
#include <mmsystem.h>
#include <stdlib.h>
#include <string.h>

#include <list>
#include <mutex>

#include <Core/Utf16.h>

/*
 * GunWrapper.cpp
 *
 * Connection to the global server list (GUN, gundll.dll).
 */

namespace
{
	// {EEEEEE21-85EA-40F7-8157-CD07A138B49F}
	const GUID IID_IGunConnection = { 0xeeeeee21, 0x85ea, 0x40f7, { 0x81, 0x57, 0xcd, 0x07, 0xa1, 0x38, 0xb4, 0x9f } };

	// {76633332-52A2-4460-B089-3541A8443C9A}
	const GUID CLSID_GunConnection = { 0x76633332, 0x52a2, 0x4460, { 0xb0, 0x89, 0x35, 0x41, 0xa8, 0x44, 0x3c, 0x9a } };

	// {EEEEEE27-85EA-40F7-8157-CD07A138B49F}
	const GUID IID_IGunBrowser = { 0xeeeeee27, 0x85ea, 0x40f7, { 0x81, 0x57, 0xcd, 0x07, 0xa1, 0x38, 0xb4, 0x9f } };

	// {EEEEEE26-85EA-40F7-8157-CD07A138B49F}
	const GUID IID_IGunHost = { 0xeeeeee26, 0x85ea, 0x40f7, { 0x81, 0x57, 0xcd, 0x07, 0xa1, 0x38, 0xb4, 0x9f } };

	typedef HRESULT (__stdcall* DLLGETCLASSOBJECT)(REFCLSID rclsid, REFIID riid, LPVOID* ppv);

	const char GET_CLASS_OBJECT[] = "DllGetClassObject";

	// Milliseconds before a failed connection is tried again.
	const DWORD RETRY_INTERVAL = 10000;

	/*
	 * What is left of a wrapper when it is destroyed. Closing the connection
	 * can take a while, so a thread does it.
	 */
	struct GunCleanup
	{
		HMODULE			hGunDll;
		IGunConnection*	pConnection;
		IGunHost*		pHost;
		IGunBrowser*	pBrowser;

		void Run()
		{
			// Without the DLL (or with one that is something else) there is
			// nothing that could be called.
			if (GetProcAddress(hGunDll, GET_CLASS_OBJECT) == nullptr)
			{
				return;
			}

			if (pHost != nullptr)
			{
				pHost->Release();
			}

			if (pBrowser != nullptr)
			{
				pBrowser->Release();
			}

			if (pConnection != nullptr)
			{
				pConnection->Disconnect();
				pConnection->Release();
			}

			FreeLibrary(hGunDll);
		}
	};

	// The cleanup threads that were started. (The shipped code does not
	// guard the list.)
	std::mutex g_threadsLock;
	std::list<HANDLE> g_threads;

	DWORD WINAPI CleanupThread(LPVOID pParam)
	{
		GunCleanup* pCleanup = (GunCleanup*)pParam;
		const HRESULT hResult = CoInitialize(nullptr);

		if (hResult == S_OK || hResult == S_FALSE)
		{
			pCleanup->Run();
			CoUninitialize();
		}

		delete pCleanup;

		return 0;
	}
}

void CGunWrapper::Shutdown()
{
	std::list<HANDLE> threads;

	{
		std::lock_guard<std::mutex> lock(g_threadsLock);
		threads.swap(g_threads);
	}

	for (HANDLE hThread : threads)
	{
		WaitForSingleObject(hThread, INFINITE);
		CloseHandle(hThread);
	}
}

CGunWrapper::CGunWrapper(const char* pszGunDll, GUID& guidApplication, const char* pszServer, unsigned long dwPort, unsigned short* pwszCDKey)
{
	m_hGunDll = nullptr;
	m_pConnection = nullptr;
	m_pHost = nullptr;
	m_pBrowser = nullptr;
	m_bUnknown08 = false;
	m_pszServer = _strdup(pszServer);
	m_dwPort = dwPort;
	m_status = IGunConnection::STATUS_IDLE;
	m_dwRetryTime = 0;

	m_hGunDll = LoadLibraryA(pszGunDll);

	if (m_hGunDll == nullptr)
	{
		return;
	}

	DLLGETCLASSOBJECT pfnGetClassObject = (DLLGETCLASSOBJECT)GetProcAddress(m_hGunDll, GET_CLASS_OBJECT);

	if (pfnGetClassObject == nullptr)
	{
		return;
	}

	IClassFactory* pFactory = nullptr;

	if (pfnGetClassObject(CLSID_GunConnection, IID_IClassFactory, (LPVOID*)&pFactory) != S_OK)
	{
		return;
	}

	// (The shipped code keeps its reference to the factory when the
	// connection cannot be created.)
	const HRESULT hResult = pFactory->CreateInstance(nullptr, IID_IGunConnection, (LPVOID*)&m_pConnection);

	pFactory->Release();

	if (hResult != S_OK)
	{
		return;
	}

	if (m_pConnection->Initialize(&guidApplication, pwszCDKey != nullptr ? pwszCDKey : AsU16(L"0"), nullptr, AsU16(L"CD-KEY")) == S_OK)
	{
		m_pConnection->Connect(pszServer, (unsigned short)dwPort);
	}
}

CGunWrapper::~CGunWrapper()
{
	GunCleanup* pCleanup = new GunCleanup;

	pCleanup->hGunDll = m_hGunDll;
	pCleanup->pConnection = m_pConnection;
	pCleanup->pHost = m_pHost;
	pCleanup->pBrowser = m_pBrowser;

	m_hGunDll = nullptr;
	m_pConnection = nullptr;
	m_pHost = nullptr;
	m_pBrowser = nullptr;

	DWORD dwThreadId;
	HANDLE hThread = CreateThread(nullptr, 0, CleanupThread, pCleanup, CREATE_SUSPENDED, &dwThreadId);

	if (hThread == nullptr)
	{
		// No thread: do it here.
		pCleanup->Run();
		delete pCleanup;
	}
	else
	{
		{
			std::lock_guard<std::mutex> lock(g_threadsLock);
			g_threads.push_back(hThread);
		}

		ResumeThread(hThread);
	}

	if (m_pszServer != nullptr)
	{
		free(m_pszServer);
		m_pszServer = nullptr;
	}

	m_bUnknown08 = false;
}

HRESULT CGunWrapper::Read(Gun2::GUNQueueMessage* pMessage)
{
	return S_OK;
}

IGunConnection::ConnectStatus CGunWrapper::GetStatus()
{
	return m_status;
}

void CGunWrapper::Update()
{
	IGunConnection::ConnectStatus status = IGunConnection::STATUS_IDLE;

	if (m_pConnection == nullptr)
	{
		return;
	}

	m_pConnection->GetStatus(&status);

	// A failed connection is looked at for as long as it stays failed.
	if (status != IGunConnection::STATUS_FAILED && m_status == status)
	{
		return;
	}

	m_status = status;

	switch (status)
	{
	case IGunConnection::STATUS_LOST:
	case IGunConnection::STATUS_FAILED:
		if (timeGetTime() > m_dwRetryTime)
		{
			m_pConnection->Connect(m_pszServer, (unsigned short)m_dwPort);
			m_pConnection->GetStatus(&status);

			if (status == IGunConnection::STATUS_FAILED)
			{
				m_dwRetryTime = timeGetTime() + RETRY_INTERVAL;
			}
			else
			{
				m_dwRetryTime = 0;
			}
		}
		break;

	case IGunConnection::STATUS_CONNECTED:
		if (m_pHost == nullptr)
		{
			m_pConnection->QueryInterface(IID_IGunHost, (LPVOID*)&m_pHost);
		}

		if (m_pBrowser == nullptr)
		{
			m_pConnection->QueryInterface(IID_IGunBrowser, (LPVOID*)&m_pBrowser);
		}
		break;

	default:
		break;
	}
}

IGunConnection* CGunWrapper::GetConnection()
{
	return m_pConnection;
}

IGunHost* CGunWrapper::GetHost()
{
	return m_pHost;
}

IGunBrowser* CGunWrapper::GetBrowser()
{
	return m_pBrowser;
}

void CGunWrapper::DispatchQueue()
{
	if (m_pConnection != nullptr)
	{
		m_pConnection->DispatchQueue(this);
	}
}
