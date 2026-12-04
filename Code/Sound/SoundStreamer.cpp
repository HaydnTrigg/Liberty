#include "SoundStreamer.h"

#include <DACOM.h>
#include <algorithm>

/*
 * SoundStreamer.cpp
 *
 * Implementation of the SoundStreamer DACOM component on top of the shared
 * SoundCommon engine. See SoundStreamer.h and AudioStream.h for the design.
 *
 * No stream opens before Init() has started the thread, and every method fails
 * on a handle that is not an open stream of this streamer (Freelancer's
 * streamer took any handle on trust).
 */

// The component is a process-wide singleton, mirroring the original Digital
// Anvil implementation. init() publishes the instance here and refuses a second
// one.
static SoundStreamer* g_soundStreamer = nullptr;

// Audio each stream keeps queued when STREAMERDESC::soundBufferTime is 0.
static const float kDefaultBufferSeconds = 1.0f;

// The streaming thread's period.
static const DWORD kUpdateIntervalMs = 40;

// How long Init() waits for the streaming thread to come up.
static const DWORD kThreadStartTimeoutMs = 5000;

//--------------------------------------------------------------------------//
// Background streaming thread
//--------------------------------------------------------------------------//

/*
 * Win32 thread entry thunk: forwards to the SoundStreamer's RunStreamingThread().
 */
static DWORD WINAPI StreamingThreadThunk(LPVOID parameter)
{
	return static_cast<DWORD>(reinterpret_cast<SoundStreamer*>(parameter)->RunStreamingThread());
}

/*
 * Background thread loop. Once per tick it updates every open stream: starts
 * those that were opened to play, tops up the queues of the playing ones and
 * completes those that have played out. Returns 0 on exit.
 */
int SoundStreamer::RunStreamingThread()
{
	// Let Init() know the thread is up and running.
	SetEvent(m_threadReady);

	while (m_stopRequested == 0)
	{
		EnterCriticalSection(&m_lock);
		for (AudioStream* stream : m_streams)
		{
			stream->Update();
		}
		LeaveCriticalSection(&m_lock);

		Sleep(kUpdateIntervalMs);
	}

	return 0;
}

//--------------------------------------------------------------------------//
// Construction / teardown
//--------------------------------------------------------------------------//

SoundStreamer::SoundStreamer()
{
	InitializeCriticalSection(&m_lock);
}

SoundStreamer::~SoundStreamer()
{
	Quiesce();
	DeleteCriticalSection(&m_lock);

	if (g_soundStreamer == this)
	{
		g_soundStreamer = nullptr;
	}
}

/*
 * Stops and joins the streaming thread (waiting up to two seconds) and closes its
 * handles. Safe to call when no thread is running.
 */
void SoundStreamer::StopStreamingThread()
{
	if (m_thread != nullptr)
	{
		InterlockedExchange(&m_stopRequested, 1);
		WaitForSingleObject(m_thread, 2000);
		::CloseHandle(m_thread);
		m_thread = nullptr;
	}

	if (m_threadReady != nullptr)
	{
		::CloseHandle(m_threadReady);
		m_threadReady = nullptr;
	}
}

/*
 * Tears the component down: stops the thread, deletes every open stream and
 * releases the shared engine and the MP3 codec. Idempotent.
 */
void SoundStreamer::Quiesce()
{
	StopStreamingThread();

	// The thread is gone, so the stream list can be torn down without racing it.
	EnterCriticalSection(&m_lock);
	for (AudioStream* stream : m_streams)
	{
		delete stream;
	}
	m_streams.clear();
	LeaveCriticalSection(&m_lock);

	if (m_common != nullptr)
	{
		AudioDecoder::CloseCodec();

		m_common->Shutdown();
		m_common->Release();
		m_common = nullptr;
	}
}

//--------------------------------------------------------------------------//
// DACOM lifecycle
//--------------------------------------------------------------------------//

/*
 * DACOM factory hook, called immediately after construction. Records the
 * singleton instance pointer; fails if a streamer already exists.
 */
GENRESULT SoundStreamer::init(AGGDESC* /*desc*/)
{
	if (g_soundStreamer != nullptr)
	{
		return GR_GENERIC;	// Only one streamer instance is supported.
	}

	g_soundStreamer = this;
	Initialize();
	return GR_OK;
}

/*
 * IAggregateComponent initialization hook. The audio engine and streaming thread
 * are created later, in Init(), once the streaming parameters are known.
 */
GENRESULT SoundStreamer::Initialize(void)
{
	return GR_OK;
}

/*
 * Performs the one-time setup the host requests through IStreamer: validates the
 * descriptor, acquires and starts the shared engine, opens the MP3 codec and
 * launches the background streaming thread. Returns FALSE (cleaning up any
 * partial state) on failure. A second call only takes the new buffer time.
 */
BOOL32 SoundStreamer::Init(STREAMERDESC* desc)
{
	if (desc == nullptr || desc->size != sizeof(STREAMERDESC))
	{
		GENERAL_ERROR("SoundStreamer - Invalid parameters.");
		return FALSE;
	}

	// lpDSound, hMainWindow and uMsg belong to DirectSound; the XAudio2 engine
	// needs none of them. readBufferTime was never used. A negative
	// soundBufferTime makes every Open() fail, as it always did.
	m_bufferSeconds = desc->soundBufferTime != 0.0f ? desc->soundBufferTime : kDefaultBufferSeconds;

	if (m_thread != nullptr)
	{
		return TRUE;
	}

	// Acquire the shared audio engine through DACOM and start it.
	AGGDESC commonDesc(CLSID_SoundCommon);
	ICOManager* manager = DACOM_Acquire();
	if (manager == nullptr || manager->CreateInstance(&commonDesc, reinterpret_cast<void**>(&m_common)) != GR_OK || m_common == nullptr)
	{
		m_common = nullptr;
		GENERAL_ERROR("SoundStreamer: failed to acquire the SoundCommon engine.");
		return FALSE;
	}
	if (!m_common->Startup())
	{
		m_common->Release();
		m_common = nullptr;
		return FALSE;
	}

	AudioDecoder::OpenCodec();

	m_stopRequested = 0;
	m_threadReady = CreateEventA(nullptr, TRUE, FALSE, nullptr);
	if (m_threadReady != nullptr)
	{
		m_thread = CreateThread(nullptr, 0, &StreamingThreadThunk, this, 0, nullptr);
	}
	if (m_thread == nullptr)
	{
		GENERAL_ERROR("SoundStreamer - failed to Create thread.");
		Quiesce();
		return FALSE;
	}

	SetThreadPriority(m_thread, THREAD_PRIORITY_HIGHEST);

	// Wait for the thread to come up before returning; one that does not is
	// stopped again.
	if (WaitForSingleObject(m_threadReady, kThreadStartTimeoutMs) != WAIT_OBJECT_0)
	{
		GENERAL_ERROR("SoundStreamer - failed to Activate thread.");
		Quiesce();
		return FALSE;
	}

	return TRUE;
}

//--------------------------------------------------------------------------//
// Stream management
//--------------------------------------------------------------------------//

// A handle is valid while its AudioStream is in the open-stream list.
AudioStream* SoundStreamer::FindStream(HSTREAM stream) const
{
	if (stream == nullptr)
	{
		return nullptr;
	}

	auto it = std::find(m_streams.begin(), m_streams.end(), stream);
	return it != m_streams.end() ? *it : nullptr;
}

/*
 * Opens a file for streaming and adds it to the open-stream list; with
 * STRMFL_PLAY the streaming thread starts it at its next tick. Returns the new
 * stream handle; (HSTREAM)-1 if 'parent' does not have the file; null on any
 * other failure. Without 'parent', 'filename' is opened through a file system
 * of its own.
 */
HSTREAM SoundStreamer::Open(const char* filename, IFileSystem* parent, DWORD flags)
{
	if (m_thread == nullptr || filename == nullptr)
	{
		return nullptr;
	}

	if (parent != nullptr)
	{
		const DWORD attributes = parent->GetFileAttributes(filename);
		if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & FILE_ATTRIBUTE_DIRECTORY) != 0)
		{
			return reinterpret_cast<HSTREAM>(-1);
		}
	}

	AudioStream* stream = new AudioStream(m_common);
	if (!stream->Initialize(filename, parent, (flags & STRMFL_LOOPING) != 0, m_bufferSeconds))
	{
		delete stream;
		return nullptr;
	}

	if (flags & STRMFL_PLAY)
	{
		stream->RequestStart();
	}

	EnterCriticalSection(&m_lock);
	m_streams.push_back(stream);
	LeaveCriticalSection(&m_lock);

	return stream;
}

/*
 * Stops a stream and frees its resources. Returns FALSE if the handle is not an
 * open stream.
 */
BOOL32 SoundStreamer::CloseHandle(HSTREAM hStream)
{
	EnterCriticalSection(&m_lock);
	AudioStream* stream = FindStream(hStream);
	if (stream != nullptr)
	{
		m_streams.erase(std::find(m_streams.begin(), m_streams.end(), stream));
	}
	LeaveCriticalSection(&m_lock);

	if (stream == nullptr)
	{
		return FALSE;
	}

	// Destroy outside the lock: DestroyVoice() can block, and the stream is no
	// longer reachable by the streaming thread.
	delete stream;
	return TRUE;
}

/*
 * Stops (pauses) a playing stream; Restart() resumes it.
 */
BOOL32 SoundStreamer::Stop(HSTREAM hStream)
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	if (AudioStream* stream = FindStream(hStream))
	{
		stream->Stop();
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Starts a stream that is open or stopped, or plays a completed one again.
 */
BOOL32 SoundStreamer::Restart(HSTREAM hStream)
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	if (AudioStream* stream = FindStream(hStream))
	{
		stream->Restart();
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Sets a stream's volume (DirectSound centibels).
 */
BOOL32 SoundStreamer::SetVolume(HSTREAM hStream, S32 volume)
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	if (AudioStream* stream = FindStream(hStream))
	{
		stream->SetVolume(volume);
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Retrieves a stream's volume. Returns FALSE on a null pointer or invalid handle.
 */
BOOL32 SoundStreamer::GetVolume(HSTREAM hStream, S32* volume) const
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	AudioStream* stream = FindStream(hStream);
	if (volume != nullptr && stream != nullptr)
	{
		*volume = stream->GetVolume();
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Returns a stream's current playback status, or INVALID for an unknown handle.
 */
SoundStreamer::STATUS SoundStreamer::GetStatus(HSTREAM hStream) const
{
	STATUS status = INVALID;
	EnterCriticalSection(&m_lock);
	if (AudioStream* stream = FindStream(hStream))
	{
		status = stream->GetStatus();
	}
	LeaveCriticalSection(&m_lock);
	return status;
}

/*
 * Sets a stream's stereo pan (DirectSound centibels).
 */
BOOL32 SoundStreamer::SetPan(HSTREAM hStream, S32 pan)
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	if (AudioStream* stream = FindStream(hStream))
	{
		stream->SetPan(pan);
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Retrieves a stream's stereo pan. Returns FALSE on a null pointer or invalid
 * handle.
 */
BOOL32 SoundStreamer::GetPan(HSTREAM hStream, S32* pan) const
{
	BOOL32 result = FALSE;
	EnterCriticalSection(&m_lock);
	AudioStream* stream = FindStream(hStream);
	if (pan != nullptr && stream != nullptr)
	{
		*pan = stream->GetPan();
		result = TRUE;
	}
	LeaveCriticalSection(&m_lock);
	return result;
}

/*
 * Two values the original component reported and never set: always 0.
 */
DWORD SoundStreamer::GetSomethingA()
{
	return 0;
}

DWORD SoundStreamer::GetSomethingB()
{
	return 0;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_soundStreamerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the SoundStreamer component factory with the component manager.
	 */
	void Register_SoundStreamer()
	{
		g_soundStreamerFactory = RegisterComponentFactory<DAComponentAggregate<SoundStreamer>>(DACOM_LIBRARY_NAME, CLSID_SoundStreamer, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the SoundStreamer component factory.
	 */
	void Shutdown_SoundStreamer()
	{
		if (g_soundStreamerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_soundStreamerFactory, CLSID_SoundStreamer);
			g_soundStreamerFactory = nullptr;
		}
	}
}
