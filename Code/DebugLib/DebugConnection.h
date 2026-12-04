#pragma once

#ifndef DEBUGCONNECTION_H
#define DEBUGCONNECTION_H

#include "DebugLib.h"
#include "IDebug.h"

#include <TSmartPointer.h>		// COMPTR

#include <list>
#include <memory>

/*
 * DebugConnection.h
 *
 * One end of a debug connection: what a debug server keeps for each of its
 * clients, and a debug client for its server. It moves messages over a
 * connected socket without ever waiting for it.
 *
 * On the wire a message is
 *
 *		DebugHeader		magic, version and their complement
 *		DebugLengths	the lengths of the two parts that follow
 *		name			the class name of the message, zero terminated
 *		data
 *
 * with all numbers in the byte order of the PC. A receiver that finds
 * something else where a header should be skips a byte at a time until it
 * has one; a header of another version loses the connection.
 */

#define DEBUG_MAGIC		0xDEAD
#define DEBUG_VERSION	4

struct DebugHeader
{
	U16 magic;
	U16 version;
	U32 check;				// complement of the four bytes before it

	void set(void);
	bool valid(void) const;
};

struct DebugLengths
{
	U16 nameLength;			// with the terminator
	U16 dataLength;
};

struct DebugConnection
{
	// Takes over a connected socket, and closes it when it goes.
	explicit DebugConnection(SOCKET _socket);
	~DebugConnection();

	DebugConnection(const DebugConnection&) = delete;
	DebugConnection& operator=(const DebugConnection&) = delete;

	// Sends what is left of the outgoing message and reads as much of the
	// incoming one as has arrived; at most one message is completed per
	// call. Returns false when the connection is lost.
	bool update(void);

	// Hands out the oldest message that was received, with a reference for
	// the caller. Returns false when there is none.
	bool receive(IDebugMessage** message);

	// Starts sending a message; what the socket does not take at once goes
	// out in update(). While a message is on its way out, another one is
	// left out and counts as sent. Returns false when the message can not be
	// sent or the connection is lost.
	bool send(IDebugMessage* message);

	U32 id;					// unique in the process

private:

	// What update() is reading.
	enum STATE
	{
		READ_HEADER,
		READ_LENGTHS,
		READ_NAME,
		READ_DATA
	};

	// A message has arrived completely: makes the message object and queues
	// it.
	bool createMessage(void);

	SOCKET								socket;
	std::list<COMPTR<IDebugMessage>>	received;

	// The message that is coming in.
	STATE								state;
	DebugHeader							header;
	DebugLengths						lengths;
	U32									count;			// bytes of the current part read so far
	std::unique_ptr<C8[]>				name;
	std::unique_ptr<C8[]>				data;

	// The message that is going out.
	std::unique_ptr<C8[]>				sendBuffer;
	S32									sendSize;
	S32									sendCount;		// bytes sent so far

	static U32							nextID;
};

#endif // DEBUGCONNECTION_H
