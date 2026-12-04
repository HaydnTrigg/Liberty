#include "CharStream.h"

#include <algorithm>
#include <string.h>

/*
 * CharStream.cpp
 *
 * debuglib.dll - the character stream of an HTTP connection (see
 * CharStream.h).
 *
 * Ported from the shipped debuglib.dll. What this file does differently:
 *   - Read hands out the characters that lie past the wrap of the receive
 *     buffer. The shipped code copies that piece the wrong way round: from
 *     the caller's buffer over the characters in the stream, which the
 *     caller then gets counted as read.
 *   - ReadLine writes within the size it was given: a line has to fit with
 *     its line feed and the terminator. The shipped code takes a line of up
 *     to size characters and writes two more.
 *   - ReadLine fails when the line can not be read after all, because the
 *     connection is lost in that moment. The shipped code returns the length
 *     of the line then, with nothing in the buffer.
 *   - A negative size reads and writes nothing (the shipped code copies).
 */

//--------------------------------------------------------------------------//
// CharBuffer
//--------------------------------------------------------------------------//

void CharBuffer::reset(void)
{
	head = tail = 0;
}

S32 CharBuffer::count(void) const
{
	if (head < tail)
	{
		return head - tail + CHARSTREAM_BUFFER_SIZE;
	}

	return head - tail;
}

S32 CharBuffer::run(void) const
{
	if (tail > head)
	{
		return CHARSTREAM_BUFFER_SIZE - tail;
	}

	return head - tail;
}

S32 CharBuffer::room(void) const
{
	if (head < tail)
	{
		return tail - head;
	}

	return CHARSTREAM_BUFFER_SIZE - head;
}

S32 CharBuffer::put(const C8* source, S32 size)
{
	// The room up to tail or to the end of the buffer, and then what there
	// is in front of tail at its start.
	S32 first = std::clamp(size, 0, room());
	S32 second = (head < tail) ? 0 : std::clamp(size - first, 0, tail);

	memcpy(data + head, source, first);
	memcpy(data, source + first, second);
	added(first + second);

	return first + second;
}

S32 CharBuffer::get(C8* target, S32 size)
{
	S32 first = std::clamp(size, 0, run());
	S32 second = std::clamp(size - first, 0, count() - run());

	memcpy(target, data + tail, first);
	memcpy(target + first, data, second);
	taken(first + second);

	return first + second;
}

void CharBuffer::added(S32 size)
{
	head = (head + size) % CHARSTREAM_BUFFER_SIZE;
}

void CharBuffer::taken(S32 size)
{
	tail = (tail + size) % CHARSTREAM_BUFFER_SIZE;
}

//--------------------------------------------------------------------------//
// CharStream
//--------------------------------------------------------------------------//

CharStream::CharStream()
{
	reset();
}

CharStream::~CharStream()
{
	close();
}

void CharStream::attach(SOCKET _socket)
{
	reset();
	socket = _socket;
}

void CharStream::close(void)
{
	if (socket != INVALID_SOCKET)
	{
		closesocket(socket);
	}
	socket = INVALID_SOCKET;
}

void CharStream::reset(void)
{
	socket = INVALID_SOCKET;
	in.reset();
	out.reset();
}

CharStream::STATUS CharStream::update(void)
{
	if (socket == INVALID_SOCKET)
	{
		return OK;
	}

	fd_set readSet;
	fd_set writeSet;
	fd_set exceptSet;
	timeval timeout;

	FD_ZERO(&readSet);
	FD_SET(socket, &readSet);
	FD_ZERO(&writeSet);
	FD_SET(socket, &writeSet);
	FD_ZERO(&exceptSet);
	FD_SET(socket, &exceptSet);
	timeout.tv_sec = 0;
	timeout.tv_usec = 0;

	int result = select(0, &readSet, &writeSet, &exceptSet, &timeout);

	if (result == SOCKET_ERROR)
	{
		return FAILED;
	}

	if (result != 0)
	{
		if (FD_ISSET(socket, &exceptSet))
		{
			close();
			return CLOSED;
		}

		if (FD_ISSET(socket, &readSet))
		{
			STATUS status = receive();
			if (status != OK)
			{
				return status;
			}
		}

		if (FD_ISSET(socket, &writeSet))
		{
			if (transmit() != OK)
			{
				return FAILED;
			}
		}
	}

	return OK;
}

// Called when the socket has something to read: a read that comes back with
// nothing is the end of the connection.
CharStream::STATUS CharStream::receive(void)
{
	int result = recv(socket, in.data + in.head, in.room(), 0);

	if (result == SOCKET_ERROR)
	{
		return FAILED;
	}

	if (result == 0)
	{
		close();
		return CLOSED;
	}

	in.added(result);
	return OK;
}

// Called when the socket takes something. What lies past the wrap of the
// buffer goes out the next time.
CharStream::STATUS CharStream::transmit(void)
{
	S32 size = out.run();
	if (size == 0)
	{
		return OK;
	}

	int result = send(socket, out.data + out.tail, size, 0);

	if (result == SOCKET_ERROR)
	{
		return FAILED;
	}

	out.taken(result);
	return OK;
}

S32 CharStream::Read(C8* buffer, S32 size)
{
	if (update() != OK)
	{
		return -1;
	}

	return in.get(buffer, size);
}

/*
 * Looks for the line in what has been received so far. Taking it out goes
 * through Read, which lets the socket deliver more first.
 */
S32 CharStream::ReadLine(C8* buffer, S32 size)
{
	const C8* start = in.data + in.tail;
	S32 first = in.run();
	S32 second = in.count() - first;
	S32 length;				// of the line, without its line feed

	const C8* end = (const C8*)memchr(start, '\n', first);
	if (end != NULL)
	{
		length = S32(end - start);
	}
	else
	{
		// Not before the wrap of the buffer; behind it, then?
		end = (const C8*)memchr(in.data, '\n', second);
		if (end == NULL)
		{
			return 0;
		}

		length = first + S32(end - in.data);
	}

	// The line, its line feed and the terminator.
	if (length + 2 > size)
	{
		return -1;
	}

	if (Read(buffer, length + 1) != length + 1)
	{
		return -1;
	}

	buffer[length + 1] = 0;
	return length + 1;
}

S32 CharStream::Write(const C8* buffer, S32 size)
{
	S32 count = out.put(buffer, size);

	if (update() != OK)
	{
		return -1;
	}

	return count;
}

S32 CharStream::WriteLine(const C8* string)
{
	S32 length = (S32)strlen(string);

	if (CHARSTREAM_BUFFER_SIZE - out.count() < length + 2)
	{
		return 0;
	}

	Write(string, length);
	Write("\r\n", 2);

	return length + 2;
}
