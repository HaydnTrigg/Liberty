#pragma once

#ifndef LANCER_INTERFACE_SERVERFILTER_H
#define LANCER_INTERFACE_SERVERFILTER_H

/*
 * Interface/ServerFilter.h
 *
 * The filter of the multiplayer server list and the dialog that edits it
 * (Interface/ServerFilter.cpp; the class names are the shipped ones). The
 * intro's server page holds a ServerFilter and hands it to
 * CLoginMgr::GetServerList. The dialog has five rows of a check box and a
 * label (ping with an edit box for the highest ping, login, version, password,
 * local network); cancel puts the filter back as it was.
 */

struct ServerInfo;
struct Win3D;

// What tells whether a server is listed.
class IServerFilter
{
public:
	virtual bool matches(const ServerInfo* server) = 0;
};

class ServerFilter : public IServerFilter
{
public:
	// Nothing filtered; the values the tests would compare with.
	ServerFilter();

	ServerFilter& operator=(const ServerFilter& other);

	// The server passes every test that is switched on.
	bool matches(const ServerInfo* server) override;

	bool filterPing;					// ServerInfo::ping within minPing ... maxPing
	bool filterLogin;					// CLoginMgr::HasLogin(server) is hasLogin
	bool filterVersion;					// ServerInfo::version within minVersion ... maxVersion
	bool filterNewPlayers;				// ServerInfo::allowNewPlayers is allowNewPlayers (the dialog has no row for it)
	bool filterPassword;				// ServerInfo::password is password
	bool filterLan;						// ServerInfo::lan is lan
	unsigned int minPing;				// 0
	unsigned int maxPing;				// 1000 (the dialog's edit box)
	bool hasLogin;						// true
	unsigned int minVersion;			// clientVersion
	unsigned int maxVersion;			// clientVersion
	bool allowNewPlayers;				// true
	bool password;						// false
	bool lan;							// true
};

// The dialog (a window of the type "ServerFilterDialog" under the parent)
// that edits the filter, run until it is closed; false: the game was told to
// quit meanwhile.
bool ServerFilterDialog_Run(Win3D* parent, ServerFilter* filter);

#endif // LANCER_INTERFACE_SERVERFILTER_H
