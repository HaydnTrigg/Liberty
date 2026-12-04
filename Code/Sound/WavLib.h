#pragma once

#ifndef SOUND_WAVLIB_H
#define SOUND_WAVLIB_H

#include <Windows.h>
#include <FileSys.h>

/*
 * WavLib.h
 *
 * The sound data formats of the Digital Anvil Sound Manager and the wave file
 * reader of soundmanager.dll (Digital Anvil's wavlib; Sound's WaveReader.cpp).
 *
 * The reader takes a RIFF/WAVE file through an IFileSystem (as a mapped view)
 * and hands its samples to a callback object as PCM. Uncompressed PCM is
 * passed on as it is; any other format (the game's MPEG layer 3 sounds) is
 * decoded with the Windows ACM first. Conquest's LoadWAV / SaveWAV (which
 * filled a SoundFile) are not part of this library.
 */

/*
 * The format of a sound's samples (8 bytes).
 */
struct SoundFormat
{
	unsigned short num_channels;		// channels per sample
	unsigned short bytes_per_channel;	// 1 for 8 bits per channel, 2 for 16 bits
	unsigned short samples_per_sec;		// sample rate, Hz
	unsigned short bytes_per_sample;	// num_channels * bytes_per_channel
};

/*
 * A sound in memory, as ISoundManager::create_archetype_from_soundfile takes
 * it (0x1C bytes). The sound manager reads the format, the loop region, the
 * length and the samples; num_samples is not read.
 */
struct SoundFile
{
	SoundFormat		format;			// format of the samples
	unsigned int	loop_start;		// start of the loop region, in samples
	unsigned int	loop_end;		// end of the loop region, in samples (<= num_samples)
	unsigned int	num_samples;	// number of samples
	unsigned int	length;			// length of the samples in bytes (num_samples * format.bytes_per_sample)
	void*			samples;		// the samples, 'length' bytes
};

/*
 * The object that receives the samples of a wave file: OnWaveData is called
 * once with the PCM format, the samples and their length in bytes, and
 * returns true when it took the sound.
 */
struct IWavLoadCallback
{
	virtual bool OnWaveData(const SoundFormat* format, BYTE* samples, DWORD length) = 0;
};

// Reads the whole file (from its start) and passes its samples to 'callback'.
// False if the file is not a usable wave file, the decoding failed or the
// callback refused the sound.
bool wavlib_load(IFileSystem* file, IWavLoadCallback* callback);

#endif // SOUND_WAVLIB_H
