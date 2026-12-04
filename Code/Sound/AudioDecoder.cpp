#include "AudioDecoder.h"

#include <string.h>

#include <DACOM.h>		// GENERAL_ERROR / diagnostics

/*
 * AudioDecoder.cpp
 *
 * RIFF/WAVE parsing and PCM/MP3 decoding. See AudioDecoder.h for the contract.
 */

namespace
{
	/*
	 * Packs four characters into a little-endian FourCC, matching the byte order
	 * of RIFF chunk identifiers on disk.
	 */
	constexpr DWORD MakeFourCC(char a, char b, char c, char d)
	{
		return static_cast<DWORD>(static_cast<BYTE>(a))
			| (static_cast<DWORD>(static_cast<BYTE>(b)) << 8)
			| (static_cast<DWORD>(static_cast<BYTE>(c)) << 16)
			| (static_cast<DWORD>(static_cast<BYTE>(d)) << 24);
	}

	constexpr DWORD kFourCC_RIFF = MakeFourCC('R', 'I', 'F', 'F');
	constexpr DWORD kFourCC_WAVE = MakeFourCC('W', 'A', 'V', 'E');
	constexpr DWORD kFourCC_fmt = MakeFourCC('f', 'm', 't', ' ');
	constexpr DWORD kFourCC_data = MakeFourCC('d', 'a', 't', 'a');
	constexpr DWORD kFourCC_fact = MakeFourCC('f', 'a', 'c', 't');
	constexpr DWORD kFourCC_trim = MakeFourCC('t', 'r', 'i', 'm');

	// Number of compressed bytes buffered between ACM conversions.
	constexpr DWORD kSourceBufferBytes = 16 * 1024;

	// Largest 'fmt ' chunk accepted (a WAVEFORMATEX plus cbSize bytes).
	constexpr DWORD kMaxFormatBytes = sizeof(WAVEFORMATEX) + 0xFFFF;

	/*
	 * The MP3 codec MP3 data is decoded with; null if it is not installed (the
	 * ACM then picks any driver that converts the format). See OpenCodec().
	 */
	HACMDRIVER g_mp3Driver = nullptr;

	struct DriverSearch
	{
		const char* name;		// ACMDRIVERDETAILS::szLongName
		HACMDRIVERID found;
	};

	BOOL CALLBACK FindDriver(HACMDRIVERID hadid, DWORD_PTR instance, DWORD /*support*/)
	{
		DriverSearch* search = reinterpret_cast<DriverSearch*>(instance);

		ACMDRIVERDETAILSA details = {};
		details.cbStruct = sizeof(details);
		if (acmDriverDetailsA(hadid, &details, 0) == MMSYSERR_NOERROR && strcmp(search->name, details.szLongName) == 0)
		{
			search->found = hadid;
			return FALSE;	// Found: stop the enumeration.
		}
		return TRUE;
	}

	/*
	 * The driver for 'format': the MP3 codec for MP3, else none (the ACM
	 * chooses).
	 */
	HACMDRIVER DriverFor(const WAVEFORMATEX* format)
	{
		return format->wFormatTag == WAVE_FORMAT_MPEGLAYER3 ? g_mp3Driver : nullptr;
	}
}

/*
 * Opens the Fraunhofer IIS MP3 codec. Freelancer looked for it under the name
 * of its "advanced" edition only; current Windows installs it as the "decode
 * only" edition, so both names are accepted.
 */
void AudioDecoder::OpenCodec()
{
	if (g_mp3Driver != nullptr)
	{
		return;
	}

	static const char* const kDriverNames[] =
	{
		"Fraunhofer IIS MPEG Layer-3 Codec (advanced)",
		"Fraunhofer IIS MPEG Layer-3 Codec (decode only)",
	};

	for (const char* name : kDriverNames)
	{
		DriverSearch search = { name, nullptr };
		if (acmDriverEnum(FindDriver, reinterpret_cast<DWORD_PTR>(&search), 0) == MMSYSERR_NOERROR && search.found != nullptr)
		{
			if (acmDriverOpen(&g_mp3Driver, search.found, 0) == MMSYSERR_NOERROR)
			{
				return;
			}
			g_mp3Driver = nullptr;
		}
	}

	GENERAL_ERROR("StreamingSound: missing MP3 codec?");
}

void AudioDecoder::CloseCodec()
{
	if (g_mp3Driver != nullptr)
	{
		acmDriverClose(g_mp3Driver, 0);
		g_mp3Driver = nullptr;
	}
}

AudioDecoder::~AudioDecoder()
{
	Close();
}

/*
 * Parses the WAVE header from 'source' and sets up the decode path: a direct
 * passthrough for PCM, or an ACM conversion stream for compressed data. Returns
 * true on success, leaving the decoder positioned at the start of the audio
 * data.
 */
bool AudioDecoder::Open(StreamSource* source)
{
	Close();

	if (source == nullptr || !source->IsOpen())
	{
		return false;
	}

	m_source = source;

	if (!ParseWaveHeader())
	{
		m_source = nullptr;
		return false;
	}

	const WORD formatTag = m_sourceFormat->wFormatTag;
	if (formatTag == WAVE_FORMAT_PCM || formatTag == WAVE_FORMAT_IEEE_FLOAT)
	{
		// Uncompressed: stream the data chunk straight to the device.
		m_pcmFormat = *m_sourceFormat;
		m_pcmFormat.cbSize = 0;
		m_needsDecode = false;
	}
	else
	{
		// Compressed: set up an ACM conversion stream to linear PCM. Should
		// the preferred driver not take the format, the ACM chooses one.
		HACMDRIVER driver = DriverFor(m_sourceFormat);

		ZeroMemory(&m_pcmFormat, sizeof(m_pcmFormat));
		m_pcmFormat.wFormatTag = WAVE_FORMAT_PCM;
		MMRESULT result = acmFormatSuggest(driver, m_sourceFormat, &m_pcmFormat, sizeof(WAVEFORMATEX), ACM_FORMATSUGGESTF_WFORMATTAG);
		if (result != MMSYSERR_NOERROR && driver != nullptr)
		{
			driver = nullptr;
			result = acmFormatSuggest(nullptr, m_sourceFormat, &m_pcmFormat, sizeof(WAVEFORMATEX), ACM_FORMATSUGGESTF_WFORMATTAG);
		}
		if (result == MMSYSERR_NOERROR)
		{
			result = acmStreamOpen(&m_acmStream, driver, m_sourceFormat, &m_pcmFormat, nullptr, 0, 0, ACM_STREAMOPENF_NONREALTIME);
			if (result != MMSYSERR_NOERROR && driver != nullptr)
			{
				result = acmStreamOpen(&m_acmStream, nullptr, m_sourceFormat, &m_pcmFormat, nullptr, 0, 0, ACM_STREAMOPENF_NONREALTIME);
			}
		}
		if (result != MMSYSERR_NOERROR)
		{
			GENERAL_ERROR(TEMPSTR("StreamingSound: Error initializing ACM for WAV file  '%s'\n", m_source->Name()));
			m_acmStream = nullptr;
			m_source = nullptr;
			return false;
		}

		// Size the destination buffer to the worst case for our source block.
		m_srcCapacity = kSourceBufferBytes;
		if (acmStreamSize(m_acmStream, m_srcCapacity, &m_pcmCapacity, ACM_STREAMSIZEF_SOURCE) != MMSYSERR_NOERROR || m_pcmCapacity == 0)
		{
			// Fall back to roughly one second of PCM.
			m_pcmCapacity = m_pcmFormat.nAvgBytesPerSec != 0 ? m_pcmFormat.nAvgBytesPerSec : (m_srcCapacity * 16);
		}

		m_srcBuffer = new BYTE[m_srcCapacity];
		m_pcmBuffer = new BYTE[m_pcmCapacity];

		ZeroMemory(&m_acmHeader, sizeof(m_acmHeader));
		m_acmHeader.cbStruct = sizeof(m_acmHeader);
		m_acmHeader.pbSrc = m_srcBuffer;
		m_acmHeader.cbSrcLength = m_srcCapacity;
		m_acmHeader.pbDst = m_pcmBuffer;
		m_acmHeader.cbDstLength = m_pcmCapacity;
		if (acmStreamPrepareHeader(m_acmStream, &m_acmHeader, 0) != MMSYSERR_NOERROR)
		{
			GENERAL_ERROR(TEMPSTR("StreamingSound: Error initializing ACM for WAV file  '%s'\n", m_source->Name()));
			Close();
			return false;
		}
		m_headerPrepared = true;
		m_needsDecode = true;
	}

	SeekToStart();
	return true;
}

/*
 * Releases the ACM stream and buffers and resets all decode state.
 */
void AudioDecoder::Close()
{
	if (m_acmStream != nullptr)
	{
		if (m_headerPrepared)
		{
			acmStreamUnprepareHeader(m_acmStream, &m_acmHeader, 0);
			m_headerPrepared = false;
		}
		acmStreamClose(m_acmStream, 0);
		m_acmStream = nullptr;
	}

	delete[] m_srcBuffer;
	m_srcBuffer = nullptr;
	delete[] m_pcmBuffer;
	m_pcmBuffer = nullptr;

	m_source = nullptr;
	m_sourceFormat = nullptr;
	m_sourceFormatStorage.clear();
	m_needsDecode = false;
	m_totalSamples = -1;
	m_trimSamples = 0;
	m_srcCapacity = m_srcLength = 0;
	m_pcmCapacity = m_pcmHead = m_pcmAvailable = 0;
	m_srcExhausted = false;
	m_restartConversion = true;
	m_skipRemaining = 0;
	m_passBytes = 0;
}

/*
 * Walks the RIFF/WAVE chunk list until the 'fmt ', 'data' and 'fact' chunks
 * have been seen or the file ends, capturing the format, the data chunk's
 * position and the optional 'fact' length and 'trim' delay (a 'trim' chunk
 * after all three is not seen). Returns true if there is a usable format and a
 * data chunk.
 */
bool AudioDecoder::ParseWaveHeader()
{
	// RIFF header: "RIFF" <fileSize> "WAVE".
	DWORD riffHeader[3] = {};
	if (!m_source->Seek(0) || m_source->Read(riffHeader, sizeof(riffHeader)) != sizeof(riffHeader))
	{
		return false;
	}
	if (riffHeader[0] != kFourCC_RIFF || riffHeader[2] != kFourCC_WAVE)
	{
		return false;
	}

	bool haveFormat = false;
	bool haveData = false;
	bool haveFact = false;
	DWORD formatSize = 0;
	LONG position = static_cast<LONG>(sizeof(riffHeader));

	while (!haveFormat || !haveData || !haveFact)
	{
		struct { DWORD id; DWORD size; } chunk = {};
		if (m_source->Read(&chunk, sizeof(chunk)) != sizeof(chunk))
		{
			break;
		}
		const LONG bodyStart = position + static_cast<LONG>(sizeof(chunk));

		if (chunk.id == kFourCC_fmt)
		{
			// The whole chunk, and never less than a WAVEFORMATEX (a
			// PCMWAVEFORMAT on disk has no cbSize).
			if (chunk.size > kMaxFormatBytes)
			{
				return false;
			}
			m_sourceFormatStorage.assign(chunk.size > sizeof(WAVEFORMATEX) ? chunk.size : sizeof(WAVEFORMATEX), 0);
			if (m_source->Read(m_sourceFormatStorage.data(), chunk.size) != chunk.size)
			{
				return false;
			}
			m_sourceFormat = reinterpret_cast<WAVEFORMATEX*>(m_sourceFormatStorage.data());
			formatSize = chunk.size;
			haveFormat = true;
		}
		else if (chunk.id == kFourCC_data)
		{
			m_dataOffset = static_cast<DWORD>(bodyStart);
			m_dataSize = chunk.size;
			haveData = true;
		}
		else if (chunk.id == kFourCC_fact)
		{
			DWORD samples = 0;
			if (chunk.size >= sizeof(samples) && m_source->Read(&samples, sizeof(samples)) == sizeof(samples))
			{
				m_totalSamples = static_cast<int>(samples);
			}
			haveFact = true;
		}
		else if (chunk.id == kFourCC_trim && chunk.size == sizeof(DWORD))
		{
			m_source->Read(&m_trimSamples, sizeof(m_trimSamples));
		}

		// RIFF chunks are word-aligned.
		position = bodyStart + static_cast<LONG>(chunk.size + (chunk.size & 1));
		if (!m_source->Seek(position))
		{
			break;
		}
	}

	if (!haveFormat || !haveData)
	{
		return false;
	}

	// A PCM format needs at least a PCMWAVEFORMAT, any other a WAVEFORMATEX.
	if (m_sourceFormat->wFormatTag == WAVE_FORMAT_PCM)
	{
		if (formatSize < sizeof(PCMWAVEFORMAT))
		{
			return false;
		}
		if (formatSize < sizeof(WAVEFORMATEX))
		{
			m_sourceFormat->cbSize = 0;
		}
	}
	else if (formatSize < sizeof(WAVEFORMATEX))
	{
		return false;
	}

	return true;
}

/*
 * Reads more source bytes from the data chunk into m_srcBuffer, marking the
 * source exhausted once the data chunk has been fully consumed.
 */
void AudioDecoder::FillSourceBuffer()
{
	if (m_srcExhausted)
	{
		return;
	}

	const DWORD space = m_srcCapacity - m_srcLength;
	if (space == 0)
	{
		return;
	}

	const DWORD want = __min(space, m_dataRemaining);
	if (want == 0)
	{
		m_srcExhausted = true;
		return;
	}

	const DWORD got = m_source->Read(m_srcBuffer + m_srcLength, want);
	m_srcLength += got;
	m_dataRemaining -= got;
	if (got < want || m_dataRemaining == 0)
	{
		m_srcExhausted = true;
	}
}

/*
 * Runs one ACM conversion pass over the buffered source bytes, leaving the
 * decoded PCM in m_pcmBuffer and carrying any unconsumed source to the front of
 * m_srcBuffer. Returns false if the conversion fails.
 */
bool AudioDecoder::ConvertBlock()
{
	m_acmHeader.cbSrcLength = m_srcLength;
	m_acmHeader.cbSrcLengthUsed = 0;
	m_acmHeader.cbDstLengthUsed = 0;

	DWORD flags = 0;
	if (m_restartConversion)
	{
		flags |= ACM_STREAMCONVERTF_START;
		m_restartConversion = false;
	}
	// While more source is coming, only convert whole blocks and carry the
	// remainder. Once the data chunk is exhausted, flush the final partial block.
	if (!m_srcExhausted)
	{
		flags |= ACM_STREAMCONVERTF_BLOCKALIGN;
	}

	if (acmStreamConvert(m_acmStream, &m_acmHeader, flags) != MMSYSERR_NOERROR)
	{
		return false;
	}

	const DWORD srcUsed = m_acmHeader.cbSrcLengthUsed;
	m_pcmHead = 0;
	m_pcmAvailable = m_acmHeader.cbDstLengthUsed;

	// Carry any unconverted source bytes to the front of the buffer.
	if (srcUsed < m_srcLength)
	{
		memmove(m_srcBuffer, m_srcBuffer + srcUsed, m_srcLength - srcUsed);
	}
	m_srcLength -= srcUsed;

	return true;
}

/*
 * Delivers the PCM of the pass: what ReadDecoded() gives, less the decoder
 * delay at its front and anything past the 'fact' length.
 */
DWORD AudioDecoder::ReadPcm(BYTE* dst, DWORD dstBytes, bool& endOfStream)
{
	endOfStream = false;

	if (dst == nullptr || dstBytes == 0)
	{
		return 0;
	}

	DWORD limit = MAXDWORD;
	if (m_totalSamples != -1)
	{
		limit = static_cast<DWORD>(m_totalSamples) * (m_pcmFormat.nChannels * m_pcmFormat.wBitsPerSample / 8);
	}

	DWORD total = 0;
	while (total < dstBytes)
	{
		if (m_passBytes >= limit)
		{
			endOfStream = true;
			break;
		}

		bool eof = false;
		DWORD got = ReadDecoded(dst + total, dstBytes - total, eof);
		const DWORD decoded = got;

		if (m_skipRemaining > 0)
		{
			const DWORD skip = __min(got, m_skipRemaining);
			memmove(dst + total, dst + total + skip, got - skip);
			got -= skip;
			m_skipRemaining -= skip;
		}

		if (got > limit - m_passBytes)
		{
			got = limit - m_passBytes;
		}
		m_passBytes += got;
		total += got;

		if (eof || m_passBytes >= limit)
		{
			endOfStream = true;
			break;
		}
		if (decoded == 0)
		{
			break;		// No progress without the end; try again later.
		}
	}

	return total;
}

/*
 * Delivers decoded PCM to the caller. PCM sources are copied straight from the
 * data chunk; MP3 sources are decoded block by block, draining leftover PCM from
 * the previous conversion first. Sets 'endOfStream' when no more audio remains.
 */
DWORD AudioDecoder::ReadDecoded(BYTE* dst, DWORD dstBytes, bool& endOfStream)
{
	endOfStream = false;

	// Uncompressed passthrough.
	if (!m_needsDecode)
	{
		if (m_dataRemaining == 0)
		{
			endOfStream = true;
			return 0;
		}

		const DWORD want = __min(dstBytes, m_dataRemaining);
		const DWORD got = m_source->Read(dst, want);
		m_dataRemaining -= got;
		if (got < want || m_dataRemaining == 0)
		{
			endOfStream = true;
		}
		return got;
	}

	// MP3 decode.
	DWORD produced = 0;
	while (produced < dstBytes)
	{
		// Deliver any PCM left over from the previous conversion first.
		if (m_pcmAvailable > 0)
		{
			const DWORD n = __min(dstBytes - produced, m_pcmAvailable);
			memcpy(dst + produced, m_pcmBuffer + m_pcmHead, n);
			m_pcmHead += n;
			m_pcmAvailable -= n;
			produced += n;
			continue;
		}

		if (m_srcExhausted && m_srcLength == 0)
		{
			endOfStream = true;
			break;
		}

		FillSourceBuffer();
		if (m_srcLength == 0)
		{
			endOfStream = true;
			break;
		}

		const DWORD srcBefore = m_srcLength;
		if (!ConvertBlock())
		{
			endOfStream = true;
			break;
		}

		// Guard against a stall: the converter produced nothing and consumed
		// nothing. If we cannot supply more source, give up; otherwise loop to top
		// up the buffer and try again.
		if (m_pcmAvailable == 0 && m_srcLength == srcBefore)
		{
			if (m_srcExhausted || m_srcLength == m_srcCapacity)
			{
				endOfStream = true;
				break;
			}
		}
	}

	return produced;
}

/*
 * Rewinds to the first byte of the audio data and clears the decode buffers so
 * playback can restart or loop. The next conversion starts the decoder afresh,
 * and an MP3 pass again loses its decoder delay.
 */
void AudioDecoder::SeekToStart()
{
	if (m_source != nullptr)
	{
		m_source->Seek(static_cast<LONG>(m_dataOffset));
	}

	m_dataRemaining = m_dataSize;
	m_srcLength = 0;
	m_srcExhausted = false;
	m_pcmHead = 0;
	m_pcmAvailable = 0;
	m_restartConversion = true;

	m_passBytes = 0;
	m_skipRemaining = 0;
	if (m_sourceFormat != nullptr && m_sourceFormat->wFormatTag == WAVE_FORMAT_MPEGLAYER3)
	{
		m_skipRemaining = m_trimSamples * (m_pcmFormat.nChannels * m_pcmFormat.wBitsPerSample / 8);
	}
}
