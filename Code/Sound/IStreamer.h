#pragma once

#ifndef ISTREAMER_H
#define ISTREAMER_H

#include <DACOM.h>

/*
 * IStreamer.h
 *
 * The public interfaces of soundstreamer.dll, the DACOM component
 * "SoundStreamer": it plays large RIFF/WAVE files (music, ambience, voices)
 * through DirectSound by streaming them from a memory mapped file into a
 * looping sound buffer, decoding compressed (MP3) data with the ACM on the
 * way. Callers query IStreamer2 from the system container (DALib), call
 * Init() once and Open() each file they wish to play.
 *
 * IStreamer is Digital Anvil's (Conquest's Streamer.h); IStreamer2 is
 * Freelancer's extension. The interface name strings are those of the shipped
 * DLL ("1.11_IStreamer", "1.11_IStreamer2"), every method is DACOM_API.
 */

struct IDirectSound;
struct IFileSystem;

/*
 * Opaque handle of one open stream. Open() returns null on failure and
 * (HSTREAM)-1 when the file system does not have the file; callers test both
 * before they use a handle.
 */
typedef struct AudioStream* HSTREAM;

/*
 * Descriptor passed to IStreamer::Init(). Init() checks 'size'.
 */
struct STREAMERDESC
{
	U32 size;
	struct IDirectSound* lpDSound;	// device to play on; null: Init() creates one of its own
	HWND hMainWindow;				// window for the cooperative level of a device Init() creates
	UINT uMsg;						// kept, never used
	SINGLE readBufferTime;			// never used
	SINGLE soundBufferTime;			// length of every stream's sound buffer in seconds; 0 selects 1.0

	STREAMERDESC(void)
	{
		memset(this, 0, sizeof(*this));
		size = sizeof(*this);
	}
};

// Flags for Open()
#define STRMFL_PLAY			0x00000001			// start the stream once it is open
#define STRMFL_LOOPING		0x00000002			// loop the entire stream

#define IID_IStreamer DACOM_MAKE_IID("IStreamer")

struct DACOM_NO_VTABLE IStreamer : IDAComponent
{
	enum STATUS
	{
		INVALID = 0,		// no such stream, or it failed
		PLAYING,
		STOPPED,			// open and not started, or stopped
		EOFREACHED,			// never reported
		COMPLETED,			// played to its end
		INITSUCCESS			// never reported
	};

	// Starts the streamer: takes or creates the DirectSound device and starts
	// the thread that keeps the streams' buffers filled. TRUE on success.
	DEFMETHOD_(BOOL32, Init) (STREAMERDESC* desc) = 0;

	// Opens 'filename' through 'parent' (null: 'filename' itself is opened as
	// the file system) and, with STRMFL_PLAY, starts it.
	DEFMETHOD_(HSTREAM, Open) (const char* filename, struct IFileSystem* parent, DWORD flags = STRMFL_PLAY) = 0;

	// Stops the stream and frees it; the handle is invalid afterwards.
	DEFMETHOD_(BOOL32, CloseHandle) (HSTREAM hStream) = 0;

	DEFMETHOD_(BOOL32, Stop) (HSTREAM hStream) = 0;

	// Starts a stream that is open, stopped or completed. A stopped stream
	// goes on where it stopped; a completed MP3 stream starts over (a completed
	// PCM stream does not: it plays what is left in its buffer, round and round).
	DEFMETHOD_(BOOL32, Restart) (HSTREAM hStream) = 0;

	// Volume in hundredths of a decibel (DirectSound: 0 is full volume,
	// -10000 silence).
	DEFMETHOD_(BOOL32, SetVolume) (HSTREAM hStream, S32 volume) = 0;
	DEFMETHOD_(BOOL32, GetVolume) (HSTREAM hStream, S32* volume) const = 0;

	DEFMETHOD_(STATUS, GetStatus) (HSTREAM hStream) const = 0;
};

#define IID_IStreamer2 DACOM_MAKE_IID("IStreamer2")

struct DACOM_NO_VTABLE IStreamer2 : IStreamer
{
	// Return two values of the component that nothing ever sets (always 0).
	DEFMETHOD_(DWORD, GetSomethingA) (void) = 0;
	DEFMETHOD_(DWORD, GetSomethingB) (void) = 0;

	// Pan in hundredths of a decibel (DirectSound: -10000 is full left,
	// 10000 full right, 0 centred).
	DEFMETHOD_(BOOL32, SetPan) (HSTREAM hStream, S32 pan) = 0;
	DEFMETHOD_(BOOL32, GetPan) (HSTREAM hStream, S32* pan) const = 0;
};

#endif // ISTREAMER_H
