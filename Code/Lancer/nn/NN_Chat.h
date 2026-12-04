#pragma once

#ifndef LANCER_NN_NN_CHAT_H
#define LANCER_NN_NN_CHAT_H

#include <Server/FLNetTypes.h>

/*
 * nn/NN_Chat.h
 *
 * The neural net's chat as the rest of the client uses it: the log of chat
 * lines and the message window that shows the recent ones, the text input
 * ("CTID"), the group's members (their names and the columns of the chat
 * window's private list) with the group window's trade requests and invites,
 * the server's message of the day, and the caches of system, ship and base
 * names as display lists (the intro's character list sorts by them).
 *
 * The chat window (ChatControl), the group window and the log are the unit's
 * own.
 */

class RenderDisplayList;

// The messages on the group window's channel (CHATID_GROUP_CONTROL): what
// happened, about a player. The client sends the first three, the server the
// others (the same values as Server.dll's FLChatServer.cpp).
enum GroupMessage : int
{
	GROUP_INVITE			= 0,	// invite the player
	GROUP_LEAVE				= 1,	// leave the group (the player: this client)
	GROUP_JOIN				= 2,	// accept the player's invitation
	GROUP_INVITE_SENT		= 3,
	GROUP_INVITED			= 4,	// an invitation from the player
	GROUP_JOINED			= 5,	// in a group with the player
	GROUP_NEW_MEMBER		= 6,
	GROUP_LEFT				= 7,	// this client left its group
	GROUP_MEMBER_LEFT		= 8,
	GROUP_INVITE_SELF		= 9,
	GROUP_INVITE_FULL		= 10,
	GROUP_INVITE_MEMBER		= 11,
	GROUP_JOIN_SELF			= 12,
	GROUP_NOT_INVITED		= 13,
	GROUP_JOIN_MEMBER		= 14,
	GROUP_ON_MISSION		= 15,	// the player (this client: you) is on a mission
	GROUP_JOIN_FULL			= 16,
	GROUP_NOT_IN_GROUP		= 18,
	GROUP_MEMBER_DIED		= 20
};

// The chat set up (the text styles registered first, Chat_RegisterStyles):
// the name caches, the log, the message prefixes, the group's members, the
// group window.
void Chat_Startup();
// The windows, the members, the log and the name caches deleted.
void Chat_Shutdown();
// The chat's text styles registered with StyleCollection under their ids.
void Chat_RegisterStyles();

// The chat emptied (multiplayer; the server left, the intro): the group
// window's players and requests, the members but the special ids, the
// message window hidden, the text input closed, the log's lines freed; the
// chat sends to the system again.
void Chat_Reset();

// A chat message (IChatClient's chat): one on the group window's channel
// goes to the group window, the rest becomes a new line of the log.
void Chat_Receive(CHAT_ID from, const void* rdl, unsigned long size);
// A message from this client on the group window's channel: what (type, a
// GroupMessage) and about which player.
void Chat_SendGroupMessage(int type, CHAT_ID player);

// The display list of a new line of the log (a static one without a log).
RenderDisplayList* Chat_NewLogLine();
// The log rebuilt - the whole log and the recent lines.
void Chat_RebuildLog();

// The text input is open.
bool Chat_IsInputOpen();
// The message window shown or hidden.
void Chat_ShowMessageWindow(bool show);
// The message window placed and sized for one of its two layouts (0, 1).
void Chat_SetMessageWindowLayout(int layout);
// The message window made (once; multiplayer), shown.
void Chat_CreateMessageWindow();
void Chat_DestroyMessageWindow();

// ---- The group ----------------------------------------------------------

// A player joins the group: the name added to the members; announce: a log
// line ("joined" and the name).
void Chat_AddMember(const unsigned short* name, unsigned int player, bool announce);
// A player leaves: announce: a log line ("left" and the name); the member's
// name and row taken out.
void Chat_RemoveMember(unsigned int player, bool announce);
// A member's name (nullptr: not a member).
RenderDisplayList* Chat_GetMemberName(CHAT_ID client);
// A column of a member's row (MISCOBJUPDATE_4 / _3 / _5): the number in the
// first column (0: blank), the rank, the system.
void Chat_SetMemberValue(unsigned int client, unsigned int value);
void Chat_SetMemberRank(unsigned int client, unsigned int rank);
void Chat_SetMemberSystem(unsigned int client, unsigned int system);

// A trade request from the ship, to the group window; withdrawn (or
// answered): out of its list.
void Chat_AddTradeRequest(unsigned int ship);
void Chat_RemoveTradeRequest(unsigned int ship);

// ---- The message of the day ---------------------------------------------

// The server's message of the day (MISCOBJUPDATE): replaced, the change
// counted.
void Chat_SetMotd(const unsigned short* text);
RenderDisplayList* Chat_GetMotd();
// Changes when the message does.
int Chat_GetMotdVersion();

// ---- Names --------------------------------------------------------------

// A name as a display list, read once ("????" when it has none).
RenderDisplayList& Chat_GetSystemName(unsigned int system);
RenderDisplayList& Chat_GetShipName(unsigned int ship);
RenderDisplayList& Chat_GetBaseName(unsigned int base);

#endif // LANCER_NN_NN_CHAT_H
