/*
 * WaveReader.cpp
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * The wave file reader of the sound manager: wavlib_load (declared in
 * <Sound/WavLib.h>). The whole file is read into memory and walked as
 * RIFF/WAVE chunks; uncompressed PCM is handed on as it is, any other format
 * (the game's sounds are MPEG layer 3) is decoded to PCM with the Windows ACM
 * first. The fact chunk limits a decoded sound to its sample count and the
 * trim chunk skips the encoder's delay at its start.
 *
 * Differences from soundmanager.dll's reader: RIFF chunks of odd size are
 * followed by their pad byte; the data chunk is clamped to the file and the
 * format chunk must hold the whole format; the ACM picks the MP3 decoder
 * itself (the shipped reader searched for the "Fraunhofer IIS MPEG Layer-3
 * Codec (advanced)" driver, which current Windows does not have, and reported
 * an error for every compressed sound); the file is read, not left mapped.
 */

#include <Windows.h>
#include <mmsystem.h>
#include <mmreg.h>
#include <msacm.h>
#include <string.h>
#include <vector>
#include <DACOM.h>
#include <FDump.h>

#include <Sound/WavLib.h>

namespace
{
	// One chunk of a RIFF file: its id and size; the chunk's data follows.
	struct RiffChunk
	{
		DWORD id;
		DWORD size;
	};

	// A chunk id: the four characters read as a little endian DWORD.
	constexpr DWORD RiffId(char a, char b, char c, char d)
	{
		return (DWORD)(BYTE)a | ((DWORD)(BYTE)b << 8) | ((DWORD)(BYTE)c << 16) | ((DWORD)(BYTE)d << 24);
	}

	// The whole file, read from its start. Empty if it cannot be read.
	std::vector<BYTE> read_file(IFileSystem* file)
	{
		std::vector<BYTE> contents;
		const DWORD size = file->GetFileSize();
		if (size == 0 || size == INVALID_FILE_SIZE)
		{
			return contents;
		}

		contents.resize(size);
		DWORD read = 0;
		file->SetFilePointer(0, 0, nullptr, FILE_BEGIN);
		if (!file->ReadFile(0, contents.data(), size, &read) || read != size)
		{
			contents.clear();
		}
		return contents;
	}

	/*
	 * Decodes ACM compressed samples to PCM and hands them to the callback;
	 * the first skip_samples are skipped and at most num_samples kept (both
	 * ignored when not positive).
	 */
	bool decompress(const WAVEFORMATEX* src, const BYTE* samples, DWORD length, int skip_samples, int num_samples, IWavLoadCallback* callback)
	{
		WAVEFORMATEX dst = {};
		dst.wFormatTag = WAVE_FORMAT_PCM;
		if (acmFormatSuggest(nullptr, const_cast<WAVEFORMATEX*>(src), &dst, sizeof(dst), ACM_FORMATSUGGESTF_WFORMATTAG) != 0)
		{
			return false;
		}

		HACMSTREAM stream = nullptr;
		if (acmStreamOpen(&stream, nullptr, const_cast<WAVEFORMATEX*>(src), &dst, nullptr, 0, 0, ACM_STREAMOPENF_NONREALTIME) != 0)
		{
			return false;
		}

		// A sound shorter than one block is decoded as one block.
		std::vector<BYTE> source(samples, samples + length);
		if (source.size() < src->nBlockAlign)
		{
			source.resize(src->nBlockAlign, 0);
		}

		bool result = false;
		DWORD outputLength = 0;
		if (acmStreamSize(stream, (DWORD)source.size(), &outputLength, ACM_STREAMSIZEF_SOURCE) == 0)
		{
			std::vector<BYTE> output(outputLength + 0x2000);

			ACMSTREAMHEADER header = {};
			header.cbStruct = sizeof(header);
			header.pbSrc = source.data();
			header.cbSrcLength = (DWORD)source.size();
			header.pbDst = output.data();
			header.cbDstLength = (DWORD)output.size();

			if (acmStreamPrepareHeader(stream, &header, 0) == 0)
			{
				if (acmStreamConvert(stream, &header, ACM_STREAMCONVERTF_END) == 0 && header.cbDstLengthUsed != 0)
				{
					if (header.cbSrcLength != header.cbSrcLengthUsed)
					{
						GENERAL_ERROR("WavLib: did not decode entire sound.\n");
					}
					else
					{
						if (header.cbDstLengthUsed == header.cbDstLength)
						{
							GENERAL_WARNING("WavLib: possible incomplete ACM decode.\n");
						}

						const BYTE* out = header.pbDst;
						DWORD out_length = header.cbDstLengthUsed;
						const int sample_bytes = dst.nChannels * dst.wBitsPerSample / 8;
						if (skip_samples > 0)
						{
							const DWORD skip_bytes = (DWORD)skip_samples * sample_bytes;
							if (skip_bytes < out_length)
							{
								out += skip_bytes;
								out_length -= skip_bytes;
							}
						}
						if (num_samples > 0)
						{
							const DWORD keep_bytes = (DWORD)num_samples * sample_bytes;
							if (out_length > keep_bytes)
							{
								out_length = keep_bytes;
							}
						}

						SoundFormat format;
						format.num_channels = dst.nChannels;
						format.bytes_per_channel = dst.wBitsPerSample >> 3;
						format.samples_per_sec = (unsigned short)dst.nSamplesPerSec;
						format.bytes_per_sample = (unsigned short)(format.bytes_per_channel * dst.nChannels);
						result = callback->OnWaveData(&format, const_cast<BYTE*>(out), out_length);
					}
				}
				else
				{
					GENERAL_ERROR("WavLib: failed to decompress sound.\n");
				}
				acmStreamUnprepareHeader(stream, &header, 0);
			}
		}

		acmStreamClose(stream, 0);
		return result;
	}
}

bool wavlib_load(IFileSystem* file, IWavLoadCallback* callback)
{
	if (file == nullptr)
	{
		return false;
	}

	std::vector<BYTE> contents = read_file(file);
	const DWORD size = (DWORD)contents.size();
	if (size < 12)
	{
		return false;
	}

	const DWORD* riff = (const DWORD*)contents.data();
	if (riff[0] != RiffId('R', 'I', 'F', 'F') || riff[2] != RiffId('W', 'A', 'V', 'E'))
	{
		return false;
	}

	// The chunks (the last of each kind counts), each padded to a word.
	RiffChunk* fmt = nullptr;
	RiffChunk* fact = nullptr;
	RiffChunk* trim = nullptr;
	RiffChunk* data = nullptr;
	DWORD offset = 12;
	while (size - offset >= sizeof(RiffChunk))
	{
		RiffChunk* chunk = (RiffChunk*)(contents.data() + offset);
		switch (chunk->id)
		{
		case RiffId('f', 'm', 't', ' '):
			fmt = chunk;
			break;
		case RiffId('d', 'a', 't', 'a'):
			data = chunk;
			break;
		case RiffId('f', 'a', 'c', 't'):
			fact = chunk;
			break;
		case RiffId('t', 'r', 'i', 'm'):
			trim = chunk;
			break;
		}

		const DWORD remaining = size - offset - sizeof(RiffChunk);
		if (chunk->size >= remaining)
		{
			break;
		}
		offset += sizeof(RiffChunk) + chunk->size + (chunk->size & 1);
	}
	if (!fmt || !data)
	{
		return false;
	}

	// The size of a chunk's data within the file.
	auto chunk_size = [&](const RiffChunk* chunk)
	{
		const DWORD start = (DWORD)((const BYTE*)(chunk + 1) - contents.data());
		return (chunk->size < size - start) ? chunk->size : size - start;
	};

	const WAVEFORMATEX* wf = (const WAVEFORMATEX*)(fmt + 1);
	const DWORD fmtSize = chunk_size(fmt);
	if (fmtSize < sizeof(PCMWAVEFORMAT))
	{
		return false;
	}
	if (wf->wFormatTag != WAVE_FORMAT_PCM && (fmtSize < sizeof(WAVEFORMATEX) || fmtSize < sizeof(WAVEFORMATEX) + wf->cbSize))
	{
		return false;
	}

	// The fact chunk's sample count and the trim chunk's samples to skip
	// (the encoder's delay) limit the decoded sound.
	int num_samples = -1;
	if (fact && chunk_size(fact) >= 4)
	{
		num_samples = ((const int*)(fact + 1))[0];
	}
	int skip_samples = -1;
	if (trim && trim->size == 4 && chunk_size(trim) == 4)
	{
		skip_samples = ((const int*)(trim + 1))[0];
	}

	BYTE* samples = (BYTE*)(data + 1);
	const DWORD length = chunk_size(data);
	if (wf->wFormatTag == WAVE_FORMAT_PCM)
	{
		SoundFormat format;
		format.num_channels = wf->nChannels;
		format.bytes_per_channel = wf->wBitsPerSample >> 3;
		format.samples_per_sec = (unsigned short)wf->nSamplesPerSec;
		format.bytes_per_sample = (unsigned short)(format.num_channels * format.bytes_per_channel);
		return callback->OnWaveData(&format, samples, length);
	}

	return decompress(wf, samples, length, skip_samples, num_samples, callback);
}
