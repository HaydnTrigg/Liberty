#pragma once

#ifndef CHARSTREAM_H
#define CHARSTREAM_H

#include "DebugLib.h"
#include "ICharStream.h"

/*
 * CharStream.h
 *
 * The character stream of debuglib.dll (see ICharStream.h): two buffers
 * between a connected socket and the reader / writer of the stream, moved
 * along whenever the socket is ready, so that neither side ever waits for
 * the other. The HTTP server makes one for each of its connections; the
 * class is not registered with DACOM.
 */

#define CHARSTREAM_BUFFER_SIZE	4096

// A ring buffer: characters are added at head and taken from tail.
//
// As shipped, the two being equal means that the buffer is empty, and
// nothing keeps head from catching up with tail: a buffer that is filled
// up completely is empty again, and what was in it is gone.
struct CharBuffer
{
	C8	data[CHARSTREAM_BUFFER_SIZE];
	S32	head;
	S32	tail;

	void reset(void);

	// The number of characters in the buffer.
	S32 count(void) const;

	// How many of them lie in one piece from tail on. The others, if any,
	// are at the start of the buffer.
	S32 run(void) const;

	// The free room that lies in one piece from head on.
	S32 room(void) const;

	// Adds up to size characters and returns how many there was room for.
	S32 put(const C8* source, S32 size);

	// Takes up to size characters and returns how many there were.
	S32 get(C8* target, S32 size);

	// For whoever filled room() or emptied run() directly: moves head or
	// tail along.
	void added(S32 size);
	void taken(S32 size);
};

struct CharStream : public ICharStream
{
	BEGIN_DACOM_MAP_INBOUND(CharStream)
	DACOM_INTERFACE_ENTRY2(IID_ICharStream, ICharStream)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, ICharStream)
	END_DACOM_MAP()

	// What update() found.
	enum STATUS
	{
		OK,
		FAILED,			// a socket call failed; the socket is still there
		CLOSED			// the connection is gone, and the socket is closed
	};

	CharStream();
	~CharStream();

	// Starts over with a connected socket, which belongs to the stream from
	// here on.
	void attach(SOCKET _socket);

	// Closes the socket. What was received before can still be read.
	void close(void);

	// Empties the buffers and forgets the socket, without closing it.
	void reset(void);

	// Moves what it can between the socket and the buffers. A stream
	// without a socket has nothing to move, and is fine.
	STATUS update(void);

	// *** ICharStream methods ***

	DEFMETHOD_(S32, Read)(C8* buffer, S32 size) override;
	DEFMETHOD_(S32, ReadLine)(C8* buffer, S32 size) override;
	DEFMETHOD_(S32, Write)(const C8* buffer, S32 size) override;
	DEFMETHOD_(S32, WriteLine)(const C8* string) override;

protected:

	STATUS receive(void);
	STATUS transmit(void);

	SOCKET		socket;
	CharBuffer	in;
	CharBuffer	out;
};

#endif // CHARSTREAM_H
