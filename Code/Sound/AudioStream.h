#pragma once

#ifndef __AUDIOSTREAM_H__
#define __AUDIOSTREAM_H__

#include <Sound/IStreamer.h>

#include "StreamSource.h"
#include "AudioDecoder.h"

#include <ISoundCommon.h>

/*
 * AudioStream.h
 *
 * A single open stream: the object behind an HSTREAM of the public interface.
 *
 * An AudioStream owns the file, its decoder, and one sound voice obtained from
 * the shared SoundCommon engine. A small ring of buffers, 'bufferSeconds' of
 * audio between them, is recycled as the engine finishes playing them; because
 * buffers are consumed in FIFO order, the oldest buffer is always the next one
 * free to refill. The SoundStreamer's background thread calls Update() once per
 * tick to start requested streams, keep the queue topped up and notice the end.
 *
 * The states and what they report follow Freelancer's streamer: a stream is
 * STOPPED until it is started and after Stop(), PLAYING while its data is being
 * queued and while the last of it plays out, then COMPLETED. Stop() pauses: the
 * queued audio stays and Restart() goes on from there; Restart() of a completed
 * stream plays it again from the beginning.
 *
 * All public methods are expected to be called while holding the SoundStreamer
 * critical section, so the stream needs no internal locking of its own.
 */
struct AudioStream
{
	enum class State
	{
		Open,		// open, never started
		Starting,	// opened with STRMFL_PLAY; the streaming thread starts it at its next tick
		Playing,	// the decoder still has data to queue
		Draining,	// all of the data is queued; the last of it plays out
		Completed,	// played to its end
		Stopped		// stopped (paused) by the caller
	};

	explicit AudioStream(ISoundCommon* common);
	~AudioStream();

	AudioStream(const AudioStream&) = delete;
	AudioStream& operator=(const AudioStream&) = delete;

	/*
	 * Opens the file, prepares the decoder and creates the sound voice.
	 * 'bufferSeconds' is how much audio the stream keeps queued (it must be
	 * positive). Returns true on success.
	 */
	bool Initialize(const char* filename, IFileSystem* parent, bool looping, float bufferSeconds);

	// Releases the voice, decoder, file and buffers. Called from the destructor.
	void Shutdown();

	// Asks the streaming thread to start the stream at its next tick.
	void RequestStart();

	// Playback control.
	void Stop();
	void Restart();

	// One tick of the streaming thread.
	void Update();

	/*
	 * Volume and pan in hundredths of a decibel (DirectSound units). As with
	 * DirectSound, a value out of range (volume -10000..0, pan -10000..10000)
	 * is refused and the stream keeps the one it has.
	 */
	void SetVolume(S32 centibels);
	S32 GetVolume() const { return m_volumeCentibels; }
	void SetPan(S32 centibels);
	S32 GetPan() const { return m_panCentibels; }

	// Returns the current playback status.
	IStreamer::STATUS GetStatus() const;

private:
	// Starts the voice: from the beginning, or where it was stopped.
	void Play();

	// Rewinds a completed stream to the beginning of its data.
	void Rewind();

	/*
	 * Tops up the voice's buffer queue with newly decoded audio while the
	 * stream is playing; at the end of the data, the stream drains.
	 */
	void Pump();

	// Applies the stored volume/pan values to the voice.
	void ApplyVolume();
	void ApplyPan();

	/*
	 * Fills 'want' bytes of 'dst' with PCM, transparently looping the source when
	 * STRMFL_LOOPING is set. Sets 'streamEof' when the (non-looping) stream has no
	 * more audio. Returns the number of bytes written.
	 */
	DWORD FillBuffer(BYTE* dst, DWORD want, bool& streamEof);

	static const int kBufferCount = 3;	// Number of buffers cycled through the voice.

	ISoundCommon* m_common = nullptr;	// Shared audio engine (not owned).
	StreamSource m_source;				// Backing file.
	AudioDecoder m_decoder;				// PCM/MP3 decoder over the file.
	HSOUNDVOICE m_voice = nullptr;
	WAVEFORMATEX m_format = {};			// PCM format delivered to the voice.

	BYTE* m_buffers[kBufferCount] = {};	// Recycled PCM buffers.
	DWORD m_bufferBytes = 0;			// Size of each buffer.
	int m_ringHead = 0;					// Index of the next buffer to fill and submit.

	State m_state = State::Open;
	bool m_looping = false;				// STRMFL_LOOPING was requested.
	bool m_decoderEof = false;			// The decoder has produced its final buffer.

	S32 m_volumeCentibels = 0;			// 0 = full volume.
	S32 m_panCentibels = 0;				// 0 = centered.
};

#endif // __AUDIOSTREAM_H__
