#include "AudioStream.h"

/*
 * AudioStream.cpp
 *
 * Implementation of a single streamed sound. See AudioStream.h for the design.
 * All audio backend work is delegated to the shared SoundCommon engine through
 * the ISoundCommon interface; this file owns only the decode/stream logic.
 */

// The ranges DirectSound accepts for a buffer's volume and pan.
static const S32 kMinVolume = -10000;
static const S32 kMaxVolume = 0;
static const S32 kMinPan = -10000;
static const S32 kMaxPan = 10000;

AudioStream::AudioStream(ISoundCommon* common) :
	m_common(common)
{
}

AudioStream::~AudioStream()
{
	Shutdown();
}

/*
 * Opens the source file, prepares the decoder, creates a voice for the decoded
 * PCM format and allocates the ring of streaming buffers. Returns true on
 * success.
 */
bool AudioStream::Initialize(const char* filename, IFileSystem* parent, bool looping, float bufferSeconds)
{
	if (m_common == nullptr || filename == nullptr || bufferSeconds <= 0.0f)
	{
		return false;
	}

	m_looping = looping;

	// A file that is not there is not reported (the caller has checked the
	// parent for it); one that cannot be played is.
	if (!m_source.Open(filename, parent))
	{
		return false;
	}
	if (!m_decoder.Open(&m_source))
	{
		GENERAL_ERROR(TEMPSTR("StreamingSound: Error reading WAV file  '%s'\n", filename));
		return false;
	}

	m_format = m_decoder.PcmFormat();

	m_voice = m_common->CreateVoice(&m_format);
	if (m_voice == nullptr)
	{
		GENERAL_ERROR(TEMPSTR("StreamingSound: '%s': failed to create a voice", filename));
		return false;
	}

	// The ring holds 'bufferSeconds' of audio, split into kBufferCount buffers
	// of whole sample frames.
	DWORD bytesPerSecond = m_format.nAvgBytesPerSec;
	if (bytesPerSecond == 0)
	{
		bytesPerSecond = m_format.nSamplesPerSec * m_format.nBlockAlign;
	}

	DWORD bufferBytes = static_cast<DWORD>(static_cast<double>(bytesPerSecond) * bufferSeconds / kBufferCount);
	if (m_format.nBlockAlign != 0)
	{
		bufferBytes -= bufferBytes % m_format.nBlockAlign;
		if (bufferBytes == 0)
		{
			bufferBytes = m_format.nBlockAlign;
		}
	}
	if (bufferBytes == 0)
	{
		bufferBytes = 4096;
	}
	m_bufferBytes = bufferBytes;

	for (int i = 0; i < kBufferCount; ++i)
	{
		m_buffers[i] = new BYTE[m_bufferBytes];
	}

	ApplyVolume();
	ApplyPan();

	m_state = State::Open;
	return true;
}

/*
 * Destroys the voice and releases the decoder, file and buffers.
 */
void AudioStream::Shutdown()
{
	if (m_voice != nullptr && m_common != nullptr)
	{
		m_common->DestroyVoice(m_voice);
		m_voice = nullptr;
	}

	m_decoder.Close();
	m_source.Close();

	for (int i = 0; i < kBufferCount; ++i)
	{
		delete[] m_buffers[i];
		m_buffers[i] = nullptr;
	}
}

void AudioStream::RequestStart()
{
	if (m_state == State::Open || m_state == State::Stopped || m_state == State::Completed)
	{
		m_state = State::Starting;
	}
}

/*
 * Pauses playback, leaving the queued buffers in place. A stream that is not
 * playing (open, completed or stopped) is left as it is.
 */
void AudioStream::Stop()
{
	switch (m_state)
	{
	case State::Starting:
		m_state = State::Stopped;
		break;

	case State::Playing:
	case State::Draining:
		m_common->Stop(m_voice);
		m_state = State::Stopped;
		break;

	default:
		break;
	}
}

/*
 * Starts the stream: an open or stopped one where it is, a completed one from
 * the beginning. A playing stream plays on.
 */
void AudioStream::Restart()
{
	switch (m_state)
	{
	case State::Completed:
		Rewind();
		Play();
		break;

	case State::Open:
	case State::Starting:
	case State::Stopped:
		Play();
		break;

	default:
		break;
	}
}

/*
 * Queues what there is room for and starts the voice.
 */
void AudioStream::Play()
{
	if (m_voice == nullptr)
	{
		return;
	}

	m_state = m_decoderEof ? State::Draining : State::Playing;
	Pump();
	m_common->Start(m_voice);
}

void AudioStream::Rewind()
{
	m_common->Stop(m_voice);
	m_common->Flush(m_voice);

	m_decoder.SeekToStart();
	m_decoderEof = false;
	m_ringHead = 0;
}

void AudioStream::Update()
{
	switch (m_state)
	{
	case State::Starting:
		Play();
		break;

	case State::Playing:
		Pump();
		break;

	case State::Draining:
		// The end: everything queued has been played.
		if (m_common->GetBuffersQueued(m_voice) == 0)
		{
			m_common->Stop(m_voice);
			m_state = State::Completed;
		}
		break;

	default:
		break;
	}
}

/*
 * Keeps the voice's queue topped up: while it holds fewer than kBufferCount
 * buffers, decode the next chunk into the oldest free buffer and submit it. The
 * buffer that reaches the end of the stream is marked as its last, and the
 * stream drains.
 */
void AudioStream::Pump()
{
	if (m_voice == nullptr || m_state != State::Playing)
	{
		return;
	}

	int queued = static_cast<int>(m_common->GetBuffersQueued(m_voice));
	while (queued < kBufferCount)
	{
		BYTE* buffer = m_buffers[m_ringHead];

		bool streamEof = false;
		const DWORD filled = FillBuffer(buffer, m_bufferBytes, streamEof);
		if (filled > 0)
		{
			SOUND_BUFFER soundBuffer = {};
			soundBuffer.data = buffer;
			soundBuffer.byteCount = filled;
			soundBuffer.endOfStream = streamEof ? TRUE : FALSE;
			if (!m_common->SubmitBuffer(m_voice, &soundBuffer))
			{
				break;
			}

			m_ringHead = (m_ringHead + 1) % kBufferCount;
			++queued;
		}

		if (streamEof)
		{
			m_decoderEof = true;
			m_state = State::Draining;
			break;
		}
		if (filled == 0)
		{
			break;
		}
	}
}

/*
 * Decodes up to 'want' bytes into 'dst'. For a looping stream the source is
 * rewound and reading continues; for a non-looping stream 'streamEof' is set once
 * the source is exhausted. Returns the number of bytes written.
 */
DWORD AudioStream::FillBuffer(BYTE* dst, DWORD want, bool& streamEof)
{
	streamEof = false;

	DWORD total = 0;
	while (total < want)
	{
		bool eof = false;
		const DWORD got = m_decoder.ReadPcm(dst + total, want - total, eof);
		total += got;

		if (!eof)
		{
			if (got == 0)
			{
				break;		// No progress without EOF; stop to avoid spinning.
			}
			continue;
		}

		if (!m_looping)
		{
			streamEof = true;
			break;
		}

		// Looping: rewind and keep filling. Guard against a zero-length source.
		if (got == 0 && total == 0)
		{
			streamEof = true;
			break;
		}
		m_decoder.SeekToStart();
	}

	return total;
}

void AudioStream::SetVolume(S32 centibels)
{
	if (centibels < kMinVolume || centibels > kMaxVolume)
	{
		return;
	}

	m_volumeCentibels = centibels;
	ApplyVolume();
}

void AudioStream::SetPan(S32 centibels)
{
	if (centibels < kMinPan || centibels > kMaxPan)
	{
		return;
	}

	m_panCentibels = centibels;
	ApplyPan();
}

/*
 * Pushes the stored volume to the voice.
 */
void AudioStream::ApplyVolume()
{
	if (m_voice != nullptr)
	{
		m_common->SetVolume(m_voice, m_volumeCentibels);
	}
}

/*
 * Pushes the stored pan to the voice. Music is not spatialized: pan only, with no
 * reverb send.
 */
void AudioStream::ApplyPan()
{
	if (m_voice != nullptr)
	{
		m_common->SetPan(m_voice, m_panCentibels, m_format.nChannels, 0.0f);
	}
}

IStreamer::STATUS AudioStream::GetStatus() const
{
	if (m_voice == nullptr)
	{
		return IStreamer::INVALID;
	}

	switch (m_state)
	{
	case State::Playing:
	case State::Draining:
		return IStreamer::PLAYING;

	case State::Completed:
		return IStreamer::COMPLETED;

	default:
		return IStreamer::STOPPED;
	}
}
