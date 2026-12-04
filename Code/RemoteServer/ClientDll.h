#pragma once

#ifndef CLIENTDLL_H
#define CLIENTDLL_H

class IClient;

/*
 * ClientDll.h
 *
 * The client DLL the startup information of the server names
 * (SStartupInfo::clientDll): it is loaded with the server and asked for its
 * client interface (the counterpart of what RPCLocal.dll does inline). There
 * is one at a time.
 */

// Loads the DLL and returns its client; null if either is missing.
IClient* LoadClientDll(const char* name);

// Unloads the DLL.
void FreeClientDll();

#endif // CLIENTDLL_H
