#include "DebugConnection.h"

#include <string.h>

/*
 * DebugConnection.cpp
 *
 * debuglib.dll - one end of a debug connection (see DebugConnection.h).
 *
 * Ported from the shipped debuglib.dll. What this file does differently:
 *   - The name of an incoming message gets a terminator of its own. The
 *     shipped code takes the sender's word for it that the name ends within
 *     the length it announced, and looks a name without one up as it runs on
 *     in the heap.
 */

U32 DebugConnection::nextID;

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// A read or a write has failed. True when that is only because the socket
// was not ready for it (nothing has arrived yet, or it takes no more right
// now); any other error is reported and means that the connection is lost.
static bool NotReady(void)
{
	int error = WSAGetLastError();
	if (error == WSAEWOULDBLOCK)
	{
		return true;
	}

	ReportSocketError(error);
	return false;
}

//--------------------------------------------------------------------------//
// DebugHeader
//--------------------------------------------------------------------------//

void DebugHeader::set(void)
{
	magic = DEBUG_MAGIC;
	version = DEBUG_VERSION;
	check = ~(magic | (U32(version) << 16));
}

// The version is not part of this: a header of another version is a header.
bool DebugHeader::valid(void) const
{
	return magic == DEBUG_MAGIC && check == ~(magic | (U32(version) << 16));
}

//--------------------------------------------------------------------------//
// DebugConnection
//--------------------------------------------------------------------------//

DebugConnection::DebugConnection(SOCKET _socket)
{
	socket = _socket;
	state = READ_HEADER;
	header = {};
	lengths = {};
	count = 0;
	sendSize = 0;
	sendCount = 0;
	id = nextID++;

	u_long nonBlocking = 1;
	if (ioctlsocket(socket, FIONBIO, &nonBlocking) == SOCKET_ERROR)
	{
		ReportSocketError();
	}
}

DebugConnection::~DebugConnection()
{
	if (socket != INVALID_SOCKET)
	{
		if (closesocket(socket) == SOCKET_ERROR)
		{
			ReportSocketError();
		}
		socket = INVALID_SOCKET;
	}
}

/*
 * The object is made by the name of the message, so that it is of the class
 * the sender meant when that class is registered here. Any other name gets a
 * GenericDebugMessage. A component of that name which is no message at all is
 * created and let go again, and the message is lost.
 */
bool DebugConnection::createMessage(void)
{
	bool result = false;

	ICOManager* DACOM = DACOM_Acquire();
	COMPTR<IDAComponent> component;
	DACOMDESC desc(name.get());

	if (DACOM->CreateInstance(&desc, component) != GR_OK)
	{
		desc = DACOMDESC(CLSID_GenericDebugMessage);
		DACOM->CreateInstance(&desc, component);
	}

	if (component != nullptr)
	{
		COMPTR<IDebugMessage> message;

		if (component->QueryInterface(IID_IDebugMessage, message) == GR_OK)
		{
			if (message->SetData(data.get(), lengths.dataLength) == GR_OK)
			{
				received.push_back(message);
				result = true;
			}
		}
	}

	name.reset();
	data.reset();

	return result;
}

bool DebugConnection::update(void)
{
	int result;

	if (socket == INVALID_SOCKET)
	{
		return false;
	}

	if (sendBuffer != nullptr)
	{
		result = ::send(socket, sendBuffer.get() + sendCount, sendSize - sendCount, 0);
		if (result == SOCKET_ERROR)
		{
			if (!NotReady())
			{
				return false;
			}
		}
		else
		{
			sendCount += result;
			if (sendCount >= sendSize)
			{
				sendBuffer.reset();
				sendSize = 0;
				sendCount = 0;
			}
		}
	}

	// Every part is looked at before it is taken, so that a header or a
	// pair of lengths is never read in pieces.
	while (state == READ_HEADER)
	{
		result = recv(socket, (char*)&header, sizeof(header), MSG_PEEK);
		if (result == SOCKET_ERROR)
		{
			return NotReady();
		}
		if (result == 0)
		{
			// Closed by the other side.
			return false;
		}
		if (result < (int)sizeof(header))
		{
			return true;
		}

		if (header.valid())
		{
			result = recv(socket, (char*)&header, sizeof(header), 0);
			if (result == SOCKET_ERROR)
			{
				// It was there a moment ago: the connection is gone.
				NotReady();
				return false;
			}
			if (result != (int)sizeof(header))
			{
				return false;
			}

			if (header.valid())
			{
				state = READ_LENGTHS;
			}
		}
		else
		{
			// Out of step with the sender: skip a byte and look again.
			char skipped;

			result = recv(socket, &skipped, 1, 0);
			if (result == SOCKET_ERROR)
			{
				ReportSocketError();
				return false;
			}
			if (result == 0)
			{
				return false;
			}
		}
	}

	if (state == READ_LENGTHS)
	{
		if (header.version != DEBUG_VERSION)
		{
			return false;
		}

		result = recv(socket, (char*)&lengths, sizeof(lengths), MSG_PEEK);
		if (result == SOCKET_ERROR)
		{
			return NotReady();
		}
		if (result == 0)
		{
			return false;
		}

		if (result >= (int)sizeof(lengths))
		{
			result = recv(socket, (char*)&lengths, sizeof(lengths), 0);
			if (result == SOCKET_ERROR)
			{
				NotReady();
				return false;
			}
			if (result != (int)sizeof(lengths))
			{
				return false;
			}

			// The name is given a terminator past its announced length
			// (the shipped code relies on the one the sender put in).
			name = std::make_unique<C8[]>(lengths.nameLength + 1);
			data = std::make_unique<C8[]>(lengths.dataLength);
			count = 0;
			state = READ_NAME;
		}
	}

	// As shipped: a part of length zero is read as well. Such a read fails
	// for as long as nothing has arrived and then comes back with nothing,
	// which is what the end of the connection looks like. So a message
	// without data never arrives, and the connection is lost as soon as
	// anything follows it.
	if (state == READ_NAME)
	{
		result = recv(socket, name.get() + count, lengths.nameLength - count, 0);
		if (result == SOCKET_ERROR)
		{
			return NotReady();
		}
		if (result == 0)
		{
			return false;
		}

		count += result;
		if (count >= lengths.nameLength)
		{
			count = 0;
			state = READ_DATA;
		}
	}

	if (state == READ_DATA)
	{
		result = recv(socket, data.get() + count, lengths.dataLength - count, 0);
		if (result == SOCKET_ERROR)
		{
			return NotReady();
		}
		if (result == 0)
		{
			return false;
		}

		count += result;
		if (count == lengths.dataLength)
		{
			createMessage();
			state = READ_HEADER;
		}
	}

	return true;
}

bool DebugConnection::receive(IDebugMessage** message)
{
	if (socket == INVALID_SOCKET || received.empty())
	{
		return false;
	}

	*message = received.front();
	(*message)->AddRef();
	received.pop_front();

	return true;
}

/*
 * As shipped, the lengths on the wire are 16 bits wide and nothing checks
 * that name and data fit: the message is asked to put its data into a buffer
 * of the size that is left of its length after the cut. A
 * GenericDebugMessage of 64K or more refuses, so that the message can not
 * be sent.
 */
bool DebugConnection::send(IDebugMessage* message)
{
	if (socket == INVALID_SOCKET)
	{
		return false;
	}

	if (sendBuffer != nullptr)
	{
		// One at a time.
		return true;
	}

	const C8* messageName = message->GetName();
	if (messageName == NULL)
	{
		return false;
	}

	U32 nameLength = (U32)strlen(messageName) + 1;
	U32 dataLength;

	if (message->GetSize(&dataLength) != GR_OK)
	{
		return false;
	}

	sendSize = sizeof(DebugHeader) + sizeof(DebugLengths) + nameLength + dataLength;
	sendBuffer = std::make_unique<C8[]>(sendSize);
	sendCount = 0;

	DebugHeader* _header = (DebugHeader*)sendBuffer.get();
	DebugLengths* _lengths = (DebugLengths*)(_header + 1);
	C8* _name = (C8*)(_lengths + 1);

	_header->set();
	_lengths->nameLength = (U16)nameLength;
	_lengths->dataLength = (U16)dataLength;
	memcpy(_name, messageName, nameLength);

	bool result = false;
	U32 written;

	if (message->GetData(_name + nameLength, _lengths->dataLength, &written) == GR_OK)
	{
		int sent = ::send(socket, sendBuffer.get(), sendSize, 0);

		if (sent == SOCKET_ERROR)
		{
			if (NotReady())
			{
				// The socket takes nothing right now: all of it goes out
				// in update().
				return true;
			}
		}
		else
		{
			sendCount += sent;
			if (sendCount < sendSize)
			{
				// The rest goes out in update().
				return true;
			}

			result = true;
		}
	}

	sendBuffer.reset();
	sendSize = 0;
	sendCount = 0;

	return result;
}
