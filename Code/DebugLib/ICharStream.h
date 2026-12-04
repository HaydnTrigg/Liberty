#pragma once

#ifndef ICHARSTREAM_H
#define ICHARSTREAM_H

#include <DACOM.h>

/*
 * ICharStream.h
 *
 * Public DACOM interface of the character streams of debuglib.dll: the
 * connection of an HTTP client, as a request handler (IHTTP.h) and the nodes
 * of an HTML document (IHTML.h) get to see it.
 *
 * A stream has no component name of its own: the HTTP server makes one for
 * every connection it accepts. Nothing blocks: reading returns what has
 * arrived, and writing goes into a buffer of 4096 characters that is sent as
 * the connection takes it.
 *
 * The original header did not ship; the interface name is the one the DLL
 * answers to, the method names go by what the methods do.
 */

#define IID_ICharStream DACOM_MAKE_IID("ICharStream")
DACOM_INTERFACE(ICharStream, IID_ICharStream);

struct DACOM_NO_VTABLE ICharStream : public IDAComponent
{
	// Copies up to size characters that have arrived to the buffer. Returns
	// their number (0 when there are none), or -1 when the connection failed
	// or was closed by the other side.
	DEFMETHOD_(S32, Read)(C8* buffer, S32 size) = 0;

	// Copies the next line, with its line feed and a terminator, to the
	// buffer of size characters and returns its length (line feed included).
	// 0 when no complete line has arrived yet, -1 when the line does not fit
	// or the connection was lost.
	DEFMETHOD_(S32, ReadLine)(C8* buffer, S32 size) = 0;

	// Queues up to size characters for sending. Returns the number accepted,
	// which is less than size when the buffer has no room for all of them,
	// or -1 when the connection failed.
	//
	// As shipped: a buffer that is exactly full counts as empty. A write
	// that fills it up is accepted in full, and nothing of what is in the
	// buffer then (these characters included) is sent.
	DEFMETHOD_(S32, Write)(const C8* buffer, S32 size) = 0;

	// Queues the string and a line break (CR LF). Returns the number of
	// characters queued, or 0 when there is no room for all of them (nothing
	// is queued then).
	DEFMETHOD_(S32, WriteLine)(const C8* string) = 0;
};

#endif // ICHARSTREAM_H
