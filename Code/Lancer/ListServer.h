#pragma once

#ifndef LANCER_LISTSERVER_H
#define LANCER_LISTSERVER_H

/*
 * ListServer.h
 *
 * Joining a server and logging in (ListServer.cpp; loginMgr, the CLoginMgr
 * object, is declared in LoginMgr.h). Joining loads the server's DLL
 * (network/ServerConnect.h: the local server for single player,
 * RemoteServer.dll on line), starts it with the game ini file's path and
 * connects; logging in sends the account. A failure is reported in a message
 * box and the server is left again.
 */

struct CommandLine;

// The server left: the chat closed, the login ended, the server shut down and
// its DLL unloaded (unless the intro is to be entered with a mode, see
// Intro_SetReturnMode); the client's databases cleaned up.
void ListServer_Disconnect();

// A server joined (its DLL started with the ini file's path).
bool ListServer_Join(const char* iniFile);

// Logged in (single player: once more as a new player when the server asks
// for one); the chat opened.
bool ListServer_Login();

// Both of them.
bool ListServer_JoinAndLogin(const char* iniFile);

// The login settings of a file: [Freelancer] local_server, AppGUID;
// [ListServer] hostname, port; [Login] name, pwd, char. (The command line is
// not read.)
void ListServer_LoadSettings(const CommandLine& commandLine, const char* file);

#endif // LANCER_LISTSERVER_H
