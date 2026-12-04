/*
 * SoundMan.cpp
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * The Sound Manager on the SoundCommon engine (see SoundMan.h): archetypes,
 * instances, the listener, the per-update work and the DACOM component.
 *
 * The logic is soundmanager.dll's, function by function (the sound sources
 * see the same calls, but for the hardware buffer checks, which have nothing
 * to do here); where that library worked on DirectSound buffers this one keeps
 * the same settings per instance and hands them to its voice. Its defects are
 * fixed (most are listed in BUGS.md's soundmanager.dll section): the active
 * sounds are released at shutdown and the original reverb restored with its
 * values in their places, an empty loop region loops the whole sound, a
 * looping sound started late wraps within the region it loops, an archetype
 * that is gone or a sound past its end does not leak or crash, and a 3D sound
 * that does not answer for its position is at the ear (soundmanager.dll took
 * the ear mirrored in z for right handed coordinates, or garbage for a new
 * sound).
 */

#include <Windows.h>
#include <mmreg.h>
#include <dsound.h>		// DSBCAPS_* (the buffer flags ISoundManagerStatus reports) and DirectSound's ranges
#include <math.h>
#include <float.h>
#include <stdlib.h>
#include <string.h>
#include <algorithm>
#include <iterator>
#include <DACOM.h>
#include <FDump.h>
#include <TempStr.h>
#include <IProfileParser_Utility.h>
#include <Sound/EAX.h>

#include "SoundMan.h"

namespace
{
	// The device id when the ini file has none.
	const char* const ID_NullGuid = "{00000000-0000-0000-0000-000000000000}";

	// The speaker configuration of a device without one (and before startup).
	const U32 SM_SPEAKER_UNKNOWN = 12;

	// set_speaker_configuration's range: SM_SPEAKER_HEADPHONE .. 7.1 (which
	// has no SM_SPEAKER_ name).
	const U32 SM_SPEAKER_7POINT1 = SM_SPEAKER_NUM_SETTINGS;

	/*
	 * The wave loader's callback of SoundArchetype::init_from_file: takes the
	 * decoded samples, looping over the whole sound.
	 */
	struct WavLoadCallback : public IWavLoadCallback
	{
		SoundArchetype* archetype;
		DWORD bufferFlags;
		bool forceFreqControlToSoftware;
		U32 options;

		bool OnWaveData(const SoundFormat* format, BYTE* samples, DWORD length) override
		{
			U32 num_samples = (format->bytes_per_sample != 0) ? length / format->bytes_per_sample : 0;
			return archetype->init(format, length, 0, num_samples, samples, bufferFlags, forceFreqControlToSoftware, options) == GR_OK;
		}
	};

	// pow(2, frequency / 100) for a frequency (pitch shift in hundredths of an
	// octave) clamped to -100 .. 100.
	float calculate_frequency_factor(float frequency)
	{
		if (frequency < -100.0f)
		{
			frequency = -100.0f;
		}
		else if (frequency > 100.0f)
		{
			frequency = 100.0f;
		}
		return (float)pow(2.0, frequency * 0.01f);
	}

	// The length of an instance in ms, shortened or stretched by its pitch shift.
	int calculate_instance_duration(SOUND_ARCH* arch, ISoundSource* source)
	{
		int result = 0;
		if (arch)
		{
			U32 duration = arch->m_msDuration;
			result = duration;
			if (arch->m_bufferFlags & SM_ENABLE_FREQUENCY_CONTROL)
			{
				SINGLE frequency;
				if (source->get_frequency(&frequency) == GR_OK && frequency != 0)
				{
					float factor = calculate_frequency_factor(frequency);
					result = (int)(duration / factor);
				}
			}
		}
		return result;
	}

	bool is_hex_digit(char c)
	{
		return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
	}

	// "{xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx}" -> GUID. The text is read through
	// a zero-padded copy, so a malformed id gives a GUID of zeros where it
	// runs out.
	void parse_guid_string(const char* text, GUID* guid)
	{
		if (strcmp(text, ID_NullGuid) == 0)
		{
			memset(guid, 0, sizeof(GUID));
			return;
		}

		char copy[200] = {};
		strncpy(copy, text, sizeof(copy) - 64);
		const char* p = copy;

		while (*p != 0 && *p != '{')
		{
			p++;
		}
		p++;

		const char* start = p;
		while (*p != 0 && is_hex_digit(*p))
		{
			p++;
		}
		p++;
		U32 data1 = strtoul(start, nullptr, 16);

		start = p;
		while (*p != 0 && is_hex_digit(*p))
		{
			p++;
		}
		p++;
		U32 data2 = strtoul(start, nullptr, 16);

		start = p;
		while (*p != 0 && is_hex_digit(*p))
		{
			p++;
		}
		p++;
		WORD data3 = (WORD)strtoul(start, nullptr, 16);

		// two bytes, the dash, six bytes
		BYTE data4[8];
		char digits[3] = {};
		for (int i = 0; i < 8; i++)
		{
			if (i == 2)
			{
				p++;
			}
			digits[0] = *p++;
			digits[1] = *p++;
			data4[i] = (BYTE)strtoul(digits, nullptr, 16);
		}

		guid->Data1 = data1;
		guid->Data2 = (WORD)data2;
		guid->Data3 = data3;
		memcpy(guid->Data4, data4, 8);
	}

	// The instance of 'source' in 'list' (its 1-based position, 0 if there is
	// none); 'returnItr' gets the instance or the end of the list.
	U32 exists_in_list(const ISoundSource* source, SoundInstanceList& checkList, SoundInstanceList::iterator* returnItr = nullptr)
	{
		U32 position = 1;
		SoundInstanceList::iterator itr;

		for (itr = checkList.begin(); itr != checkList.end(); ++itr)
		{
			if (source == itr->soundSource)
			{
				if (returnItr)
				{
					*returnItr = itr;
				}
				return position;
			}
			++position;
		}

		if (returnItr)
		{
			*returnItr = itr;
		}
		return 0;
	}

	SOUND_VECTOR ToSound(const Vector& v)
	{
		return { v.x, v.y, v.z };
	}
}

//--------------------------------------------------------------------------//
// SoundInstance
//--------------------------------------------------------------------------//

SoundInstance::SoundInstance()
{
	soundSource = nullptr;
	m_archetype = nullptr;
	m_submitted_index = 0;
	m_internal_flags = 0;
	m_DSOUND_buffer_flags = 0;
	m_cachedDistanceSquared = 0;
	m_cachedMax = 0;
	m_cachedMaxSquared = 0;
	m_cachedMin = 0;
	m_cachedMinSquared = 0;
	m_cachedPositionV.set(0, 0, 0);
	m_cachedSoundPanV.set(0, 0, 0);
	m_is3D = false;
	m_startTime = 0;

	// A new DirectSound3D buffer's settings.
	m_frequencyRatio = 1.0f;
	m_volume = DSBVOLUME_MAX;
	m_pan = DSBPAN_CENTER;
	m_headRelative = false;
	m_coneInsideAngle = DS3D_DEFAULTCONEANGLE;
	m_coneOutsideAngle = DS3D_DEFAULTCONEANGLE;
	m_coneOrientation.set(0, 0, 1);
	m_coneOutsideVolume = DS3D_DEFAULTCONEOUTSIDEVOLUME;
	m_velocity.set(0, 0, 0);
	m_reverbMix = EAX_REVERBMIX_USEDISTANCE;
}

SoundInstance::SoundInstance(const SoundInstance& that)
{
	soundSource = nullptr;
	m_archetype = nullptr;
	*this = that;
}

SoundInstance::~SoundInstance()
{
	free();
}

SoundInstance& SoundInstance::operator=(const SoundInstance& that)
{
	if (this == &that)
	{
		return *this;
	}

	free();
	if ((soundSource = that.soundSource) != nullptr)
	{
		soundSource->AddRef();
	}
	if ((m_archetype = that.m_archetype) != nullptr)
	{
		m_archetype->AddRef();
	}
	m_voice = that.m_voice;
	m_submitted_index = that.m_submitted_index;
	m_internal_flags = that.m_internal_flags;
	m_DSOUND_buffer_flags = that.m_DSOUND_buffer_flags;
	m_cachedDistanceSquared = that.m_cachedDistanceSquared;
	m_cachedMax = that.m_cachedMax;
	m_cachedMaxSquared = that.m_cachedMaxSquared;
	m_cachedMin = that.m_cachedMin;
	m_cachedMinSquared = that.m_cachedMinSquared;
	m_cachedPositionV = that.m_cachedPositionV;
	m_cachedSoundPanV = that.m_cachedSoundPanV;
	m_is3D = that.m_is3D;
	m_startTime = that.m_startTime;
	m_frequencyRatio = that.m_frequencyRatio;
	m_volume = that.m_volume;
	m_pan = that.m_pan;
	m_headRelative = that.m_headRelative;
	m_coneInsideAngle = that.m_coneInsideAngle;
	m_coneOutsideAngle = that.m_coneOutsideAngle;
	m_coneOrientation = that.m_coneOrientation;
	m_coneOutsideVolume = that.m_coneOutsideVolume;
	m_velocity = that.m_velocity;
	m_reverbMix = that.m_reverbMix;
	return *this;
}

void SoundInstance::free()
{
	// The voice goes first: it reads the archetype's samples.
	m_voice.reset();
	if (m_archetype)
	{
		m_archetype->Release();
		m_archetype = nullptr;
	}
	if (soundSource)
	{
		soundSource->Release();
		soundSource = nullptr;
	}
}

//--------------------------------------------------------------------------//
// SoundArchetype
//--------------------------------------------------------------------------//

SoundArchetype::SoundArchetype() :
	m_loopStart(0),
	m_loopEnd(0),
	m_numSamples(0),
	m_baseAttenuation(0),
	m_msDuration(0),
	m_bufferFlags(0),
	m_dsFlags(0)
{
	memset(&m_format, 0, sizeof(m_format));
	memset(&m_waveFormat, 0, sizeof(m_waveFormat));
}

GENRESULT SoundArchetype::init_from_file(IFileSystem* file, DWORD bufferFlags, bool forceFreqControlToSoftware, U32 options)
{
	WavLoadCallback callback;
	callback.archetype = this;
	callback.bufferFlags = bufferFlags;
	callback.forceFreqControlToSoftware = forceFreqControlToSoftware;
	callback.options = options;
	if (wavlib_load(file, &callback))
	{
		return GR_OK;
	}

	char name[128];
	file->GetFileName(name, sizeof(name));
	GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't load wav file <%s>.\n", name));
	return GR_GENERIC;
}

GENRESULT SoundArchetype::init(const SoundFormat* format, U32 length, U32 loop_start, U32 loop_end, const void* samples, DWORD bufferFlags, bool forceFreqControlToSoftware, U32 options)
{
	m_bufferFlags = options;
	m_format = *format;
	m_loopStart = loop_start;
	m_loopEnd = loop_end;

	// What DirectSound makes a buffer of: 8 or 16 bit PCM, one or two
	// channels, at least DSBSIZE_MIN bytes.
	const U32 channels = m_format.num_channels;
	const U32 bits = (channels != 0) ? (8 * m_format.bytes_per_sample) / channels : 0;
	if ((channels != 1 && channels != 2) || (bits != 8 && bits != 16) || m_format.samples_per_sec < DSBFREQUENCY_MIN ||
		length < DSBSIZE_MIN || length > DSBSIZE_MAX || samples == nullptr)
	{
		return GR_GENERIC;
	}

	m_numSamples = length / m_format.bytes_per_sample;
	m_msDuration = (U32)(1000ull * m_numSamples / m_format.samples_per_sec);

	m_waveFormat.wFormatTag = WAVE_FORMAT_PCM;
	m_waveFormat.nChannels = (WORD)channels;
	m_waveFormat.nSamplesPerSec = m_format.samples_per_sec;
	m_waveFormat.wBitsPerSample = (WORD)bits;
	m_waveFormat.nBlockAlign = (WORD)(channels * bits / 8);
	m_waveFormat.nAvgBytesPerSec = m_waveFormat.nSamplesPerSec * m_waveFormat.nBlockAlign;
	m_waveFormat.cbSize = 0;

	// The flags of the DirectSound buffer.
	m_dsFlags = bufferFlags;
	if ((options & SM_ARCHETYPE_3D) && (options & SM_ARCHETYPE_PAN))
	{
		GENERAL_WARNING("SoundMgr:Archetype requested 3D and Pan controls, disabling pan.\n");
		m_bufferFlags &= ~SM_ARCHETYPE_PAN;
	}
	if (m_bufferFlags & SM_ARCHETYPE_3D)
	{
		m_dsFlags &= ~DSBCAPS_CTRLPAN;
		m_dsFlags |= DSBCAPS_CTRL3D;
	}
	else if (m_bufferFlags & SM_ARCHETYPE_PAN)
	{
		m_dsFlags &= ~DSBCAPS_CTRL3D;
		m_dsFlags |= DSBCAPS_CTRLPAN;
	}
	if (m_bufferFlags & SM_ENABLE_FREQUENCY_CONTROL)
	{
		m_dsFlags |= DSBCAPS_CTRLFREQUENCY;
		if (forceFreqControlToSoftware)
		{
			m_bufferFlags |= SM_ARCHETYPE_SOFTWARE;
		}
	}
	if ((m_bufferFlags & SM_MUTE_3D_AT_MAX_DISTANCE) && (m_dsFlags & DSBCAPS_CTRL3D))
	{
		m_dsFlags |= DSBCAPS_MUTE3DATMAXDISTANCE;
	}
	if ((m_bufferFlags & SM_ARCHETYPE_LOOP_REGION) && (m_loopStart || m_loopEnd < m_numSamples))
	{
		m_dsFlags |= DSBCAPS_CTRLPOSITIONNOTIFY | DSBCAPS_GETCURRENTPOSITION2;
	}
	if (m_bufferFlags & SM_ARCHETYPE_SOFTWARE)
	{
		m_dsFlags &= ~DSBCAPS_LOCDEFER;
		m_dsFlags |= DSBCAPS_LOCSOFTWARE;
	}

	// The voices play whole samples only.
	const BYTE* bytes = (const BYTE*)samples;
	m_samples.assign(bytes, bytes + m_numSamples * m_format.bytes_per_sample);
	return GR_OK;
}

void SoundArchetype::get_loop_region(U32& start, U32& end) const
{
	start = 0;
	end = m_numSamples;
	if (m_dsFlags & DSBCAPS_CTRLPOSITIONNOTIFY)
	{
		const U32 loopEnd = (m_loopEnd < m_numSamples) ? m_loopEnd : m_numSamples;
		if (m_loopStart < loopEnd)
		{
			start = m_loopStart;
			end = loopEnd;
		}
	}
}

void SoundArchetype::get_sound_format(SoundFormat* format)
{
	*format = m_format;
}

U32 SoundArchetype::get_samples(void* samples)
{
	unused(samples);

	GENERAL_ERROR("SoundManager: get_samples() function is not supported.");
	return 0;
}

U32 SoundArchetype::get_sample_count()
{
	return m_numSamples;
}

SINGLE SoundArchetype::get_base_attenuation()
{
	return m_baseAttenuation;
}

U32 SoundArchetype::get_num_channels()
{
	return m_format.num_channels;
}

U32 SoundArchetype::get_duration()
{
	return m_msDuration;
}

void SoundArchetype::set_samples(void* samples, U32 length)
{
	unused(samples);
	unused(length);

	GENERAL_ERROR("SoundManager: function set_samples() not supported.\n");
}

GENRESULT SoundArchetype::set_base_attenuation(SINGLE attenuation)
{
	if (attenuation > 0.0f)
	{
		attenuation = 0.0f;
	}
	else if (attenuation < -100.0f)
	{
		attenuation = -100.0f;
	}
	m_baseAttenuation = attenuation;
	return GR_OK;
}

bool SoundArchetype::is_loopable()
{
	return true;
}

void SoundArchetype::get_loop_params(U32* loop_start, U32* loop_end)
{
	*loop_start = m_loopStart;
	*loop_end = m_loopEnd;
}

//--------------------------------------------------------------------------//
// SoundManager: construction, the output format
//--------------------------------------------------------------------------//

SoundManager::SoundManager()
{
	profile_ready = false;
	memset(m_deviceName, 0, sizeof(m_deviceName));
	m_masterAttenuation = 0;
	m_currentTime = 0;
	m_maxChannels = 0;
	m_reverb.baseEnv = 0;
	m_reverb.damping = 0.0f;
	m_reverb.decay = 0.0f;
	m_reverb.vol = 0.0f;

	// The engine's reverb before anyone sets one (SoundCommon's startup).
	m_originalReverb.baseEnv = EAX_ENVIRONMENT_GENERIC;
	m_originalReverb.vol = 0.0f;
	m_originalReverb.decay = 1.0f;
	m_originalReverb.damping = 1.0f;

	m_requestedOptions = SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE | SM_USE_RIGHT_HANDED_SYSTEM | SM_USE_3D_SOFTWARE_LIGHT;
	m_deviceOptions = 0;
	m_sampleRate = 22050;
	m_channels = 2;
	m_bitsPerSample = 16;
	m_handedness = 1;
	m_earFront.set(0, 0, 1);
	m_earTop.set(0, 1, 0);
	m_earPosition.set(0, 0, 0);
	m_earVelocity.set(0, 0, 0);
	m_distanceFactor = 1;
	m_dopplerFactor = 1;
	m_rolloffFactor = 1;
	m_maxPan = 10000;
	m_hWnd = nullptr;
	m_bufferFlags = DSBCAPS_CTRLVOLUME | DSBCAPS_CTRL3D | DSBCAPS_LOCDEFER;
	m_forceFreqControl = true;
	m_neverSetStartPos = false;
	m_displayExtraDebugInfo = false;
	m_nextArchetype = 1;
	m_common = nullptr;
}

SoundManager::~SoundManager()
{
	shutdown();
}

GENRESULT SoundManager::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

GENRESULT SoundManager::Initialize()
{
	m_lpProfile.free();
	DACOM_Acquire()->QueryInterface(IID_IProfileParser, (void**)&m_lpProfile);
	profile_ready = true;
	return GR_OK;
}

/*
 * The output format is the device's (the engine mixes for it); the one set
 * here is kept and reported, as the primary buffer's format was.
 */
GENRESULT SoundManager::set_sound_format(SoundFormat* soundFormat)
{
	m_sampleRate = soundFormat->samples_per_sec;
	m_channels = soundFormat->num_channels;
	m_bitsPerSample = 8 * soundFormat->bytes_per_sample;
	return GR_OK;
}

GENRESULT SoundManager::get_sound_format(SoundFormat* soundFormat)
{
	soundFormat->samples_per_sec = (U16)m_sampleRate;
	soundFormat->num_channels = (U16)m_channels;
	soundFormat->bytes_per_sample = (U16)(m_bitsPerSample >> 3);
	soundFormat->bytes_per_channel = (U16)(soundFormat->bytes_per_sample / m_channels);
	return GR_OK;
}

GENRESULT SoundManager::set_master_attenuation(const SINGLE attenuation)
{
	m_masterAttenuation = attenuation;
	return GR_OK;
}

GENRESULT SoundManager::set_maximum_channels(const U32 numChannels)
{
	m_maxChannels = numChannels;
	return GR_OK;
}

/*
 * The engine plays to the speakers Windows is set up for; a valid
 * configuration is accepted (SM_SPEAKER_MONO is refused, as DirectSound's
 * sound manager did) but changes nothing.
 */
GENRESULT SoundManager::set_speaker_configuration(const U32 speakerConfiguration)
{
	if (m_common == nullptr || speakerConfiguration < SM_SPEAKER_HEADPHONE || speakerConfiguration > SM_SPEAKER_7POINT1)
	{
		return GR_GENERIC;
	}
	return GR_OK;
}

SINGLE SoundManager::get_master_attenuation()
{
	return m_masterAttenuation;
}

U32 SoundManager::get_maximum_channels()
{
	return m_maxChannels;
}

/*
 * The configuration of the device's channels, as DirectSound reports it
 * (stereo as the wide stereo arc).
 */
U32 SoundManager::get_speaker_configuration()
{
	if (m_common == nullptr)
	{
		return SM_SPEAKER_UNKNOWN;
	}

	switch (m_common->GetOutputChannels())
	{
	case 1:
		return SM_SPEAKER_MONO;
	case 2:
		return SM_SPEAKER_STEREO_WIDE;
	case 4:
		return SM_SPEAKER_QUAD;
	case 6:
		return SM_SPEAKER_5POINT1;
	case 8:
		return SM_SPEAKER_7POINT1;
	default:
		return SM_SPEAKER_UNKNOWN;
	}
}

//--------------------------------------------------------------------------//
// SoundManager: reverb and the listener
//--------------------------------------------------------------------------//

/*
 * The values are kept (clamped) once the engine runs; they reach the engine's
 * reverb when the application asked for EAX (useEAX), which makes EAX one of
 * the device's options.
 */
GENRESULT SoundManager::set_master_reverb(const U32 baseEnv, const SINGLE vol, const SINGLE decay, const SINGLE damping)
{
	if (m_common == nullptr)
	{
		return GR_GENERIC;
	}

	m_reverb.baseEnv = (baseEnv < EAX_ENVIRONMENT_COUNT) ? baseEnv : 0;
	m_reverb.vol = (vol < 0.0f) ? 0.0f : ((vol > 1.0f) ? 1.0f : vol);
	m_reverb.decay = (decay < 0.1f) ? 0.1f : ((decay > 100.0f) ? 100.0f : decay);
	m_reverb.damping = (damping < 0.0f) ? 0.0f : ((damping > 2.0f) ? 2.0f : damping);

	if ((m_requestedOptions & SM_USE_EAX) && m_common->SetReverb(m_reverb.baseEnv, m_reverb.vol, m_reverb.decay, m_reverb.damping))
	{
		m_deviceOptions |= SM_USE_EAX;
		return GR_OK;
	}
	return GR_GENERIC;
}

void SoundManager::get_master_reverb(U32* baseEnv, SINGLE* vol, SINGLE* decay, SINGLE* damping)
{
	*baseEnv = m_reverb.baseEnv;
	*vol = m_reverb.vol;
	*decay = m_reverb.decay;
	*damping = m_reverb.damping;
}

GENRESULT SoundManager::set_ear_orientation(const Matrix* orientation)
{
	Vector top = orientation->get_j();
	Vector front = orientation->get_k();

	return set_ear_orientation(&front, &top);
}

GENRESULT SoundManager::set_ear_orientation(const Vector* front, const Vector* top)
{
	m_earFront = front->negative();
	m_earFront.z *= m_handedness;
	m_earTop = *top;
	m_earTop.z *= m_handedness;
	return GR_OK;
}

GENRESULT SoundManager::set_ear_position(const Vector* position)
{
	m_earPosition = *position;
	m_earPosition.z *= m_handedness;
	return GR_OK;
}

GENRESULT SoundManager::set_ear_velocity(const Vector* velocity)
{
	m_earVelocity = *velocity;
	m_earVelocity.z *= m_handedness;
	return GR_OK;
}

GENRESULT SoundManager::set_ear_distance_factor(const SINGLE factor)
{
	m_distanceFactor = factor;
	return GR_OK;
}

GENRESULT SoundManager::set_ear_doppler_factor(const SINGLE factor)
{
	m_dopplerFactor = factor;
	return GR_OK;
}

GENRESULT SoundManager::set_ear_rolloff_factor(const SINGLE factor)
{
	m_rolloffFactor = factor;
	return GR_OK;
}

void SoundManager::get_ear_orientation(Matrix* orientation)
{
	Vector front;
	Vector top;
	Vector right;

	get_ear_orientation(&front, &top);

	if (m_requestedOptions & SM_USE_RIGHT_HANDED_SYSTEM)
	{
		right = cross_product(m_earFront, m_earTop);
	}
	else
	{
		right = cross_product(m_earTop, m_earFront);
	}

	right.z *= m_handedness;
	orientation->set_i(right);
	orientation->set_j(top);
	orientation->set_k(front);
}

void SoundManager::get_ear_orientation(Vector* front, Vector* top)
{
	*front = m_earFront;
	front->z *= m_handedness;
	*front = front->negative();
	*top = m_earTop;
	top->z *= m_handedness;
}

Vector SoundManager::get_ear_position()
{
	Vector position = m_earPosition;

	position.z *= m_handedness;
	return position;
}

Vector SoundManager::get_ear_velocity()
{
	Vector velocity = m_earVelocity;

	velocity.z *= m_handedness;
	return velocity;
}

SINGLE SoundManager::get_ear_distance_factor()
{
	return m_distanceFactor;
}

SINGLE SoundManager::get_ear_doppler_factor()
{
	return m_dopplerFactor;
}

SINGLE SoundManager::get_ear_rolloff_factor()
{
	return m_rolloffFactor;
}

void SoundManager::update_listener_parameters(ISoundListener* IEar)
{
	Vector front(0, 0, 1);
	Vector top(0, 1, 0);
	Vector vec(0, 0, 0);
	SINGLE factor = 1.0f;

	if (SUCCEEDED(IEar->get_ear_orientation(&front, &top)))
	{
		set_ear_orientation(&front, &top);
	}
	if (SUCCEEDED(IEar->get_ear_position(&vec)))
	{
		set_ear_position(&vec);
	}
	if (SUCCEEDED(IEar->get_ear_velocity(&vec)))
	{
		set_ear_velocity(&vec);
	}
	if (SUCCEEDED(IEar->get_ear_distance_factor(&factor)))
	{
		set_ear_distance_factor(factor);
	}
	if (SUCCEEDED(IEar->get_ear_doppler_factor(&factor)))
	{
		set_ear_doppler_factor(factor);
	}
	if (SUCCEEDED(IEar->get_ear_rolloff_factor(&factor)))
	{
		set_ear_rolloff_factor(factor);
	}
}

//--------------------------------------------------------------------------//
// SoundManager: property sets
//--------------------------------------------------------------------------//

/*
 * The DirectSound property sets (EAX and others, through IKsPropertySet) do
 * not exist on the engine: the per sound and global forms answer GR_GENERIC,
 * as soundmanager.dll does on a device without them. The EAX reverb is set
 * through set_master_reverb and the sounds' get_reverb_mix.
 */
GENRESULT SoundManager::get_property(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten)
{
	unused(sound);
	unused(propGUID);
	unused(propID);
	unused(propData);
	unused(sizeOfPropData);
	unused(sizeOfDataWritten);

	return GR_GENERIC;
}

GENRESULT SoundManager::set_property(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData)
{
	unused(sound);
	unused(propGUID);
	unused(propID);
	unused(propData);
	unused(sizeOfPropData);

	return GR_GENERIC;
}

GENRESULT SoundManager::get_global_property(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten)
{
	unused(propGUID);
	unused(propID);
	unused(propData);
	unused(sizeOfPropData);
	unused(sizeOfDataWritten);

	return GR_GENERIC;
}

GENRESULT SoundManager::set_global_property(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData)
{
	unused(propGUID);
	unused(propID);
	unused(propData);
	unused(sizeOfPropData);

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// SoundManager: archetypes
//--------------------------------------------------------------------------//

SOUND_ARCH_INDEX SoundManager::add_archetype(SOUND_ARCH* archetype)
{
	SOUND_ARCH_INDEX result = m_nextArchetype++;
	m_archetypes.insert(SoundArchetypeMap::value_type(result, archetype));
	return result;
}

SOUND_ARCH_INDEX SoundManager::create_archetype_from_raw_data(const SoundFormat& format, U32 length, U32 loop_start, U32 loop_end, void* sample_buffer, U32 options)
{
	SOUND_ARCH* nu = new SOUND_ARCH;

	if (m_common == nullptr || nu->init(&format, length, loop_start, loop_end, sample_buffer, m_bufferFlags, m_forceFreqControl, options) != GR_OK)
	{
		nu->Release();
		GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't create archetype %d.\n", m_nextArchetype));
		return SM_INVALID_ARCHETYPE;
	}

	return add_archetype(nu);
}

SOUND_ARCH_INDEX SoundManager::create_archetype_from_soundfile(const SoundFile& soundFile, U32 options)
{
	SOUND_ARCH* nu = new SOUND_ARCH;

	if (m_common == nullptr || nu->init(&soundFile.format, soundFile.length, soundFile.loop_start, soundFile.loop_end, soundFile.samples, m_bufferFlags, m_forceFreqControl, options) != GR_OK)
	{
		nu->Release();
		GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't create archetype %d.\n", m_nextArchetype));
		return SM_INVALID_ARCHETYPE;
	}

	return add_archetype(nu);
}

SOUND_ARCH_INDEX SoundManager::create_archetype(IFileSystem* sourceFile, U32 options)
{
	SOUND_ARCH* nu = new SOUND_ARCH;

	if (m_common == nullptr || nu->init_from_file(sourceFile, m_bufferFlags, m_forceFreqControl, options) != GR_OK)
	{
		nu->Release();
		GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't create archetype %d.\n", m_nextArchetype));
		return SM_INVALID_ARCHETYPE;
	}

	return add_archetype(nu);
}

GENRESULT SoundManager::destroy_archetype(SOUND_ARCH_INDEX archetype)
{
	SOUND_ARCH* dead = nullptr;
	SoundArchetypeMap::iterator it = m_archetypes.find(archetype);

	if (it != m_archetypes.end())
	{
		dead = it->second;
		m_archetypes.erase(it);
	}

	if (dead)
	{
		stop_instances_of_archetype(archetype);
		dead->Release();
		return GR_OK;
	}

	return GR_GENERIC;
}

bool SoundManager::query_archetype(SOUND_ARCH_INDEX archetype, SOUND_ARCH*& arch_ptr)
{
	if (archetype != SM_INVALID_ARCHETYPE)
	{
		SoundArchetypeMap::iterator it = m_archetypes.find(archetype);
		if (it != m_archetypes.end())
		{
			arch_ptr = it->second;
			arch_ptr->AddRef();
			return true;
		}
	}

	return false;
}

GENRESULT SoundManager::get_archetype_interface(SOUND_ARCH_INDEX archetype, void** archInterface)
{
	if (archInterface)
	{
		SOUND_ARCH* ar;
		if (query_archetype(archetype, ar))
		{
			if (ar->QueryInterface(IID_ISoundArchetype, archInterface) != GR_OK)
			{
				GENERAL_WARNING("Failed to query the IID_ISoundArchetype.\n");
				ar->Release();
				return GR_GENERIC;
			}

			ar->Release();
			return GR_OK;
		}

		*archInterface = nullptr;
	}

	return GR_GENERIC;
}

void SoundManager::stop_instances_of_archetype(SOUND_ARCH_INDEX archetype)
{
	SoundInstanceList::iterator it = m_playList.begin();
	while (it != m_playList.end())
	{
		if (archetype == it->soundSource->get_archetype())
		{
			it = m_playList.erase(it);
		}
		else
		{
			++it;
		}
	}
}

void SoundManager::destroy_all_archetypes()
{
	for (SoundArchetypeMap::value_type& entry : m_archetypes)
	{
		stop_instances_of_archetype(entry.first);
		entry.second->Release();
	}

	m_archetypes.clear();
}

//--------------------------------------------------------------------------//
// SoundManager: the list of sounds to play
//--------------------------------------------------------------------------//

GENRESULT SoundManager::add_active_sound(ISoundSource* sound, U32 index)
{
	if (sound == nullptr)
	{
		return GR_GENERIC;
	}

	sound->AddRef();

	if (index < m_activeSounds.size())
	{
		ActiveSoundList::iterator itr = m_activeSounds.begin();
		std::advance(itr, index);
		m_activeSounds.insert(itr, sound);
	}
	else
	{
		m_activeSounds.push_back(sound);
	}

	return GR_OK;
}

GENRESULT SoundManager::set_active_sounds(ISoundSource* sounds[], U32 count)
{
	for (ISoundSource* sound : m_activeSounds)
	{
		sound->Release();
	}
	m_activeSounds.clear();

	if (count)
	{
		for (U32 i = 0; i < count; i++)
		{
			// A null entry ends the list there, with GR_GENERIC.
			if (sounds[i] == nullptr)
			{
				return GR_GENERIC;
			}
			m_activeSounds.push_back(sounds[i]);
			sounds[i]->AddRef();
		}
	}
	else
	{
		m_playList.clear();
	}

	return GR_OK;
}

GENRESULT SoundManager::remove_active_sound(ISoundSource* sound)
{
	SoundInstanceList::iterator itr;
	if (exists_in_list(sound, m_playList, &itr))
	{
		m_playList.erase(itr);
	}

	ActiveSoundList::iterator activeItr = m_activeSounds.begin();
	while (activeItr != m_activeSounds.end())
	{
		if (*activeItr == sound)
		{
			(*activeItr)->Release();
			activeItr = m_activeSounds.erase(activeItr);
		}
		else
		{
			++activeItr;
		}
	}

	return GR_OK;
}

U32 SoundManager::get_active_sound_count()
{
	return (U32)m_activeSounds.size();
}

U32 SoundManager::get_playing_sound_count()
{
	return (U32)m_playList.size();
}

GENRESULT SoundManager::get_playing_sound_status(int which, SoundStatus& playingStatus)
{
	if (which < 0 || which >= (int)m_playList.size())
	{
		return GR_GENERIC;
	}

	SoundInstanceList::iterator it = m_playList.begin();
	std::advance(it, which);

	playingStatus.dsoundBufferFlags = it->m_DSOUND_buffer_flags;
	playingStatus.internalFlags = it->m_internal_flags;
	playingStatus.soundSource = it->soundSource;
	return GR_OK;
}

/*
 * Pausing stops the voice where it is; resuming starts it again from there.
 * The sound stays in the lists.
 */
GENRESULT SoundManager::pause_sound(ISoundSource* sound)
{
	SoundInstanceList::iterator itr;
	if (exists_in_list(sound, m_playList, &itr) && itr->voice())
	{
		m_common->Stop(itr->voice());
	}
	return GR_OK;
}

GENRESULT SoundManager::resume_sound(ISoundSource* sound)
{
	SoundInstanceList::iterator itr;
	if (exists_in_list(sound, m_playList, &itr) && itr->voice())
	{
		m_common->Start(itr->voice());
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// SoundManager: startup and shutdown
//--------------------------------------------------------------------------//

GENRESULT SoundManager::startup(HWND hWnd, U32 options)
{
	if (profile_ready == false)
	{
		Initialize();
	}

	m_hWnd = hWnd;
	if (options == 0)
	{
		GENERAL_ERROR("SoundManager: startup options must be non-zero.\n");
		return GR_GENERIC;
	}

	m_requestedOptions = options;
	if (m_requestedOptions & SM_USE_NO_HW)
	{
		m_requestedOptions &= ~(SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE);
	}

	U32 iniFileOption = 0;
	float iniFileFloat = 0;
	ICOManager* DACOM = DACOM_Acquire();

	opt_get_u32(DACOM, m_lpProfile, "AudioProperties", "useEAX", (m_requestedOptions & SM_USE_EAX), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions |= SM_USE_EAX;
	}
	else
	{
		m_requestedOptions &= ~SM_USE_EAX;
	}

	opt_get_u32(DACOM, m_lpProfile, "AudioProperties", "reverbBaseEnvironment", 0, &iniFileOption);
	m_reverb.baseEnv = iniFileOption;
	opt_get_float(DACOM, m_lpProfile, "AudioProperties", "reverbMasterVolume", 0.0f, &iniFileFloat);
	m_reverb.vol = iniFileFloat;
	opt_get_float(DACOM, m_lpProfile, "AudioProperties", "reverbDecayTime", 0.1f, &iniFileFloat);
	m_reverb.decay = iniFileFloat;
	opt_get_float(DACOM, m_lpProfile, "AudioProperties", "reverbDamping", 1.0f, &iniFileFloat);
	m_reverb.damping = iniFileFloat;

	// The device to use: kept and reported (the engine plays to Windows'
	// default device).
	opt_get_string(DACOM, m_lpProfile, "SoundManager", "deviceID", ID_NullGuid, m_deviceName, sizeof(m_deviceName));
	parse_guid_string(m_deviceName, &m_deviceGUID);

	// The software 3D algorithm: the one asked for unless the ini file names
	// one. Only NONE changes the sound: it makes pan buffers instead of 3D
	// ones (the algorithms were never handed to a buffer).
	const char* defaultAlgorithm;
	switch (m_requestedOptions & (SM_USE_3D_SOFTWARE_FULL | SM_USE_3D_SOFTWARE_LIGHT | SM_USE_3D_SOFTWARE_BASIC | SM_USE_3D_SOFTWARE_USER_DEFINED))
	{
	case SM_USE_3D_SOFTWARE_FULL:
		defaultAlgorithm = "FULL";
		break;
	case SM_USE_3D_SOFTWARE_LIGHT:
		defaultAlgorithm = "LIGHT";
		break;
	case SM_USE_3D_SOFTWARE_BASIC:
		defaultAlgorithm = "BASIC";
		break;
	default:
		defaultAlgorithm = "USER";
		break;
	}

	char SW_3D_type[32];
	opt_get_string(DACOM, m_lpProfile, "SoundManager", "3D_SW_Algorithm", defaultAlgorithm, SW_3D_type, sizeof(SW_3D_type));
	m_requestedOptions &= ~(SM_USE_3D_SOFTWARE_FULL | SM_USE_3D_SOFTWARE_LIGHT | SM_USE_3D_SOFTWARE_BASIC | SM_USE_3D_SOFTWARE_USER_DEFINED);
	if (!_stricmp("FULL", SW_3D_type))
	{
		m_requestedOptions |= SM_USE_3D_SOFTWARE_FULL;
		m_deviceOptions |= SM_USE_3D_SOFTWARE_FULL;
	}
	else if (!_stricmp("LIGHT", SW_3D_type))
	{
		m_requestedOptions |= SM_USE_3D_SOFTWARE_LIGHT;
		m_deviceOptions |= SM_USE_3D_SOFTWARE_LIGHT;
	}
	else if (!_stricmp("BASIC", SW_3D_type))
	{
		m_requestedOptions |= SM_USE_3D_SOFTWARE_BASIC;
		m_deviceOptions |= SM_USE_3D_SOFTWARE_BASIC;
	}
	else if (!_stricmp("USER", SW_3D_type))
	{
		m_requestedOptions |= SM_USE_3D_SOFTWARE_USER_DEFINED;
		m_deviceOptions |= SM_USE_3D_SOFTWARE_USER_DEFINED;
	}
	else if (!_stricmp("NONE", SW_3D_type))
	{
		m_bufferFlags &= ~DSBCAPS_CTRL3D;
		m_bufferFlags |= DSBCAPS_CTRLPAN;
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "useNoHW", (m_requestedOptions & SM_USE_NO_HW), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions &= ~(SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE);
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "rightHandedCoordinates", (m_requestedOptions & SM_USE_RIGHT_HANDED_SYSTEM), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions |= SM_USE_RIGHT_HANDED_SYSTEM;
		m_deviceOptions |= SM_USE_RIGHT_HANDED_SYSTEM;
		m_handedness = -1;
	}
	else
	{
		m_requestedOptions &= ~SM_USE_RIGHT_HANDED_SYSTEM;
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "createAll2DInSoftware", (m_requestedOptions & SM_CREATE_ALL_2D_IN_SOFTWARE), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions |= SM_CREATE_ALL_2D_IN_SOFTWARE;
		m_deviceOptions |= SM_CREATE_ALL_2D_IN_SOFTWARE;
	}
	else
	{
		m_requestedOptions &= ~SM_CREATE_ALL_2D_IN_SOFTWARE;
		m_deviceOptions &= ~SM_CREATE_ALL_2D_IN_SOFTWARE;
	}

	bool haveSpeakerConfiguration = false;
	U32 speakerConfiguration = 0;
	if (SUCCEEDED(opt_has_key(DACOM, m_lpProfile, "SoundManager", "speakerConfiguration")))
	{
		opt_get_u32(DACOM, m_lpProfile, "SoundManager", "speakerConfiguration", SM_SPEAKER_STEREO, &iniFileOption);
		haveSpeakerConfiguration = true;
		speakerConfiguration = iniFileOption;
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "maxSoundChannels", m_maxChannels, &iniFileOption);
	m_maxChannels = iniFileOption;

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "use2DHW", (m_requestedOptions & SM_USE_2D_HARDWARE), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions |= SM_USE_2D_HARDWARE;
	}
	else
	{
		m_requestedOptions &= ~SM_USE_2D_HARDWARE;
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "use3DHW", (m_requestedOptions & SM_USE_3D_HARDWARE), &iniFileOption);
	if (iniFileOption)
	{
		m_requestedOptions |= SM_USE_3D_HARDWARE;
	}
	else
	{
		m_requestedOptions &= ~SM_USE_3D_HARDWARE;
	}

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "FORCE_FREQ_CONTROL_TO_SW", m_forceFreqControl, &iniFileOption);
	m_forceFreqControl = iniFileOption != 0;
	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "NEVER_SET_START_POS", m_neverSetStartPos, &iniFileOption);
	m_neverSetStartPos = iniFileOption != 0;
	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "DISPLAY_EXTRA_DEBUG_INFO", m_displayExtraDebugInfo, &iniFileOption);
	m_displayExtraDebugInfo = iniFileOption != 0;

	opt_get_u32(DACOM, m_lpProfile, "SoundManager", "max3DPan", 100, &iniFileOption);
	m_maxPan = (float)(100 * iniFileOption);

	if (SUCCEEDED(initialize_engine()))
	{
		if (haveSpeakerConfiguration)
		{
			set_speaker_configuration(speakerConfiguration);
		}
		return GR_OK;
	}
	return GR_GENERIC;
}

GENRESULT SoundManager::initialize_engine()
{
	if (m_common != nullptr)
	{
		return GR_GENERIC;
	}

	AGGDESC commonDesc(CLSID_SoundCommon);
	if (DACOM_Acquire()->CreateInstance(&commonDesc, (void**)&m_common) != GR_OK || m_common == nullptr)
	{
		m_common = nullptr;
		GENERAL_WARNING("SoundManager: failed to acquire the SoundCommon engine.\n");
		return GR_GENERIC;
	}
	if (!m_common->Startup())
	{
		m_common->Release();
		m_common = nullptr;
		GENERAL_WARNING("SoundManager: failed to start the audio engine.\n");
		return GR_GENERIC;
	}

	// There are no hardware buffers. Without a number of channels from the
	// application or the ini file, 64 sounds play at once (soundmanager.dll
	// took the number of hardware buffers, at least 8, and on a device
	// without any played nothing).
	m_deviceOptions &= ~(SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE);
	if (m_maxChannels == 0)
	{
		m_maxChannels = 64;
	}

	set_master_reverb(m_reverb.baseEnv, m_reverb.vol, m_reverb.decay, m_reverb.damping);
	report_audio_options();
	return GR_OK;
}

void SoundManager::report_audio_options()
{
	GENERAL_NOTICE(TEMPSTR("SoundMgr:2D HW%s requested and %s with %d HW buffers available.\n", (m_requestedOptions & SM_USE_2D_HARDWARE) ? "" : " NOT", "DISABLED", 0));
	GENERAL_NOTICE(TEMPSTR("SoundMgr:3D HW%s requested and %s with %d 3D HW buffers available.\n", (m_requestedOptions & SM_USE_3D_HARDWARE) ? "" : " NOT", "DISABLED", 0));

	if (m_deviceOptions & SM_USE_3D_SOFTWARE_FULL)
	{
		GENERAL_NOTICE("SoundMgr:Using Full Algorithm for DSound3D SW buffers.\n");
	}
	else if (m_deviceOptions & SM_USE_3D_SOFTWARE_LIGHT)
	{
		GENERAL_NOTICE("SoundMgr:Using Light Algorithm for DSound3D SW buffers.\n");
	}
	else if (m_deviceOptions & SM_USE_3D_SOFTWARE_BASIC)
	{
		GENERAL_NOTICE("SoundMgr:Using Basic Algorithm for DSound3D SW buffers.\n");
	}
	else if (m_deviceOptions & SM_USE_3D_SOFTWARE_USER_DEFINED)
	{
		GENERAL_NOTICE("SoundMgr:Using User Default for DSound3D SW buffers.\n");
	}

	if (m_deviceOptions & SM_USE_RIGHT_HANDED_SYSTEM)
	{
		GENERAL_NOTICE("SoundMgr:Using Right Handed Coordinates.\n");
	}
	if (m_deviceOptions & SM_CREATE_ALL_2D_IN_SOFTWARE)
	{
		GENERAL_NOTICE("SoundMgr:Forcing all 2D buffers to SW.\n");
	}
	if (m_forceFreqControl)
	{
		GENERAL_NOTICE("SoundMgr:Forcing all frequency controlled buffers to SW.\n");
	}
	if (m_neverSetStartPos)
	{
		GENERAL_NOTICE("SoundMgr:Offsetting start times disabled.\n");
	}
	if (m_displayExtraDebugInfo)
	{
		GENERAL_NOTICE("SoundMgr:Extra debug info enabled.\n");
	}
	GENERAL_NOTICE(TEMPSTR("SoundMgr:EAX %s.\n", (m_deviceOptions & SM_USE_EAX) ? "ENABLED" : "DISABLED"));
	GENERAL_NOTICE(TEMPSTR("SoundMgr:Max channels set to %d.\n", m_maxChannels));
}

GENRESULT SoundManager::shutdown()
{
	for (ISoundSource* sound : m_activeSounds)
	{
		sound->Release();
	}
	m_activeSounds.clear();
	m_playList.clear();

	destroy_all_archetypes();

	if (m_deviceOptions & SM_USE_EAX)
	{
		set_master_reverb(m_originalReverb.baseEnv, m_originalReverb.vol, m_originalReverb.decay, m_originalReverb.damping);
	}

	if (m_common != nullptr)
	{
		m_common->Shutdown();
		m_common->Release();
		m_common = nullptr;
	}
	return GR_OK;
}

/*
 * There is no DirectSound device.
 */
GENRESULT SoundManager::get_directsound_interface(void** directsound)
{
	*directsound = nullptr;
	return GR_GENERIC;
}

U32 SoundManager::get_current_time_ms()
{
	return GetTickCount();
}

/*
 * A device without hardware buffers: the free counts are 0 (written, with
 * the ini file's device id, only while the engine runs).
 */
GENRESULT SoundManager::get_device_info(SM_DEVICEINFO* info)
{
	info->deviceOptionsUsed = m_deviceOptions;
	info->numHWChannels = m_maxChannels;
	info->numHW3DBuffers = 0;

	if (m_common)
	{
		info->numHWChannelsFree = 0;
		info->numHW3DBuffersFree = 0;
		info->deviceGUID = m_deviceGUID;
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// SoundManager: update
//--------------------------------------------------------------------------//

void SoundManager::update_cached_values(SoundInstance& instance)
{
	if (instance.soundSource->is_3D())
	{
		// A sound that does not give its position is at the ear (preset in
		// the application's coordinates, like the answer it would give).
		instance.m_cachedPositionV = m_earPosition;
		instance.m_cachedPositionV.z *= m_handedness;
		instance.m_cachedMin = 10.0f;
		instance.m_cachedMax = 500.0f;
		instance.soundSource->get_position(&instance.m_cachedPositionV);
		instance.soundSource->get_max_distance(&instance.m_cachedMax);
		instance.soundSource->get_min_distance(&instance.m_cachedMin);
		instance.m_cachedPositionV.z = m_handedness * instance.m_cachedPositionV.z;
		instance.m_cachedMaxSquared = instance.m_cachedMax * instance.m_cachedMax;
		instance.m_cachedMinSquared = instance.m_cachedMin * instance.m_cachedMin;
		instance.m_cachedSoundPanV = instance.m_cachedPositionV - m_earPosition;
		instance.m_cachedDistanceSquared = instance.m_cachedSoundPanV.magnitude_squared();
	}
}

bool SoundManager::in_range(SoundInstance& instance)
{
	if (!instance.soundSource->is_3D() || !(instance.m_DSOUND_buffer_flags & DSBCAPS_MUTE3DATMAXDISTANCE))
	{
		return true;
	}
	return instance.m_cachedDistanceSquared < instance.m_cachedMaxSquared;
}

bool SoundManager::finished(ISoundSource* source)
{
	if (source->is_looping())
	{
		return false;
	}

	bool stopped = true;
	SOUND_ARCH* arch;
	if (query_archetype(source->get_archetype(), arch))
	{
		stopped = m_currentTime > calculate_instance_duration(arch, source) + source->get_start_time();
		arch->Release();
	}
	return stopped;
}

bool SoundManager::need_to_play(ISoundSource* source)
{
	return !finished(source) && m_currentTime >= source->get_start_time();
}

GENRESULT SoundManager::create_instance(ISoundSource* source, SoundInstance* instance)
{
	SOUND_ARCH_INDEX index = source->get_archetype();
	SOUND_ARCH* arch;

	if (query_archetype(index, arch))
	{
		instance->free();

		HSOUNDVOICE voice = m_common->CreateVoice(&arch->m_waveFormat);
		if (voice != nullptr)
		{
			instance->m_voice = std::make_shared<VoiceHolder>(m_common, voice);
			instance->soundSource = source;
			source->AddRef();

			// The instance keeps the query's reference: its voice reads the
			// archetype's samples.
			instance->m_archetype = arch;
			instance->m_DSOUND_buffer_flags = arch->m_dsFlags;
			if (arch->m_dsFlags & DSBCAPS_CTRL3D)
			{
				instance->m_internal_flags |= SMI_BUFFER_HAS_3D;
				instance->m_is3D = true;
			}
			if (arch->m_dsFlags & DSBCAPS_CTRLFREQUENCY)
			{
				instance->m_internal_flags |= SMI_FREQUENCY_CONTROL;
			}
			if (arch->m_dsFlags & DSBCAPS_LOCSOFTWARE)
			{
				instance->m_internal_flags |= SMI_BUFFER_IN_SOFTWARE;
			}

			update_cached_values(*instance);
			return GR_OK;
		}

		GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't create a voice for archetype %d.\n", index));
		arch->Release();
	}

	if (index != SM_INVALID_ARCHETYPE)
	{
		GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't create an instance of archetype %d.\n", index));
	}
	return GR_GENERIC;
}

/*
 * Reads the sound's settings as soundmanager.dll did for its DirectSound
 * buffer and hands them to the voice: a 3D buffer is positioned through
 * Apply3D; a pan buffer of a 3D sound is attenuated by the distance and
 * panned by where the sound is to the listener's right; any other buffer
 * plays centred (pan buffers at their pan). The deferred and immediate apply
 * modes are the same here: everything takes effect at once.
 */
void SoundManager::apply_instance_parameters(SoundInstance* instance, const SOUND_LISTENER& listener)
{
	HSOUNDVOICE voice = instance->voice();
	if (voice == nullptr)
	{
		return;
	}

	S32 applyMode = 0;
	if (SUCCEEDED(instance->soundSource->get_apply_mode(&applyMode)) && applyMode != 0 && applyMode != 1)
	{
		GENERAL_WARNING("Invalid apply mode specified");
	}

	SINGLE attenuation = 0.0f;
	instance->soundSource->get_attenuation(&attenuation);

	bool was3D = instance->m_is3D;
	bool is3D = instance->soundSource->is_3D();
	instance->m_is3D = is3D;
	bool positioned = false;

	if (is3D)
	{
		if (instance->m_internal_flags & SMI_BUFFER_HAS_3D)
		{
			positioned = true;
			if (!was3D)
			{
				instance->m_headRelative = false;
			}

			S32 soundMode = 0;
			if (SUCCEEDED(instance->soundSource->get_sound_mode(&soundMode)))
			{
				switch (soundMode)
				{
				case 1:
					instance->m_headRelative = true;
					break;
				default:
					GENERAL_WARNING("Invalid sound mode specified.\n");
					[[fallthrough]];
				case 0:
					instance->m_headRelative = false;
					break;
				}
			}

			DWORD insideAngle = 360;
			DWORD outsideAngle = 360;
			if (SUCCEEDED(instance->soundSource->get_cone_angles(&insideAngle, &outsideAngle)))
			{
				instance->m_coneInsideAngle = (insideAngle > 360) ? 360 : insideAngle;
				instance->m_coneOutsideAngle = (outsideAngle > 360) ? 360 : outsideAngle;

				Vector orientation(0, 0, 0);
				instance->soundSource->get_cone_orientation(&orientation);
				orientation.z *= m_handedness;
				instance->m_coneOrientation = orientation;

				SINGLE outsideAttenuation = 0.0f;
				instance->soundSource->get_cone_outside_attenuation(&outsideAttenuation);
				outsideAttenuation *= 100.0f;
				if (outsideAttenuation < DSBVOLUME_MIN)
				{
					outsideAttenuation = DSBVOLUME_MIN;
				}
				else if (outsideAttenuation > DSBVOLUME_MAX)
				{
					outsideAttenuation = DSBVOLUME_MAX;
				}
				instance->m_coneOutsideVolume = (S32)outsideAttenuation;
			}

			Vector velocity;
			if (SUCCEEDED(instance->soundSource->get_velocity(&velocity)))
			{
				velocity.z *= m_handedness;
				instance->m_velocity = velocity;
			}

			instance->m_cachedMin = (instance->m_cachedMin < 1.0f) ? 1.0f : ((instance->m_cachedMin > 1000000000.0f) ? 1000000000.0f : instance->m_cachedMin);
			instance->m_cachedMax = (instance->m_cachedMax < 1.0f) ? 1.0f : ((instance->m_cachedMax > 1000000000.0f) ? 1000000000.0f : instance->m_cachedMax);
		}
		else
		{
			// No 3D buffer: the distance attenuation is computed here, and a
			// buffer with pan control is panned by where the sound is to the
			// listener's right.
			SINGLE distance = (SINGLE)sqrt(instance->m_cachedDistanceSquared);

			SINGLE distanceAttenuation = 0.0f;
			if (instance->m_cachedDistanceSquared > instance->m_cachedMinSquared)
			{
				SINGLE minDistance = instance->m_cachedMin;
				distanceAttenuation = (SINGLE)(10.0 * log10(minDistance / (((distance * m_distanceFactor) - minDistance) * m_rolloffFactor + minDistance)));
			}
			attenuation += distanceAttenuation;

			// A sound at the listener keeps its pan (it has no direction).
			if ((instance->m_DSOUND_buffer_flags & DSBCAPS_CTRLPAN) && distance > 0.0f)
			{
				Vector right = cross_product(m_earTop, m_earFront);
				instance->m_cachedSoundPanV /= distance;
				SINGLE dot = dot_product(instance->m_cachedSoundPanV, right);
				instance->m_pan = (S32)(dot * m_maxPan);
			}
		}
	}
	else if (instance->m_DSOUND_buffer_flags & DSBCAPS_CTRLPAN)
	{
		S32 pan;
		if (SUCCEEDED(instance->soundSource->get_pan(&pan)))
		{
			if (pan < DSBPAN_LEFT)
			{
				pan = DSBPAN_LEFT;
			}
			else if (pan > DSBPAN_RIGHT)
			{
				pan = DSBPAN_RIGHT;
			}
			instance->m_pan = pan;
		}
	}

	// The archetype of the sound gives the pitch and the base attenuation;
	// without one (the sound reports an archetype that is gone) both stay as
	// they were.
	SOUND_ARCH* arch = nullptr;
	if (query_archetype(instance->soundSource->get_archetype(), arch))
	{
		if (instance->m_internal_flags & SMI_FREQUENCY_CONTROL)
		{
			U32 baseFrequency = arch->m_format.samples_per_sec;
			SINGLE frequency;
			if (SUCCEEDED(instance->soundSource->get_frequency(&frequency)))
			{
				U32 newFrequency = (U32)(calculate_frequency_factor(frequency) * baseFrequency);
				if (newFrequency > DSBFREQUENCY_MAX)
				{
					newFrequency = DSBFREQUENCY_MAX;
				}
				else if (newFrequency < DSBFREQUENCY_MIN)
				{
					newFrequency = DSBFREQUENCY_MIN;
				}
				instance->m_frequencyRatio = (SINGLE)newFrequency / instance->m_archetype->m_format.samples_per_sec;
			}
		}

		SINGLE total = (arch->m_baseAttenuation + m_masterAttenuation + attenuation) * 100.0f;
		arch->Release();
		if (total > DSBVOLUME_MAX)
		{
			total = DSBVOLUME_MAX;
		}
		else if (total < DSBVOLUME_MIN)
		{
			total = DSBVOLUME_MIN;
		}
		instance->m_volume = (S32)total;
	}
	m_common->SetVolume(voice, instance->m_volume);

	// EAX reverb reaches 3D buffers only; a sound that does not give its mix
	// gets one by distance.
	SINGLE reverb = 0.0f;
	if (m_deviceOptions & SM_USE_EAX)
	{
		SINGLE reverbMix = 0.0f;
		if (instance->soundSource->get_reverb_mix(&reverbMix) == GR_OK)
		{
			instance->m_reverbMix = reverbMix;
		}
		reverb = instance->m_reverbMix;
	}

	const U32 channels = instance->m_archetype->m_format.num_channels;
	if (positioned)
	{
		SOUND_EMITTER emitter = {};
		emitter.position = ToSound(instance->m_cachedPositionV);
		emitter.velocity = ToSound(instance->m_velocity);
		emitter.channelCount = channels;
		emitter.minDistance = instance->m_cachedMin;
		emitter.maxDistance = instance->m_cachedMax;
		emitter.muteAtMaxDistance = (instance->m_DSOUND_buffer_flags & DSBCAPS_MUTE3DATMAXDISTANCE) ? TRUE : FALSE;
		emitter.headRelative = instance->m_headRelative ? TRUE : FALSE;
		emitter.coneInsideAngle = instance->m_coneInsideAngle;
		emitter.coneOutsideAngle = instance->m_coneOutsideAngle;
		emitter.coneOrientation = ToSound(instance->m_coneOrientation);
		emitter.coneOutsideVolume = instance->m_coneOutsideVolume;
		m_common->Apply3D(voice, &listener, &emitter, instance->m_frequencyRatio, reverb);
	}
	else
	{
		const S32 pan = (instance->m_DSOUND_buffer_flags & DSBCAPS_CTRLPAN) ? instance->m_pan : DSBPAN_CENTER;
		m_common->SetFrequencyRatio(voice, instance->m_frequencyRatio);
		m_common->SetPan(voice, pan, channels, 0.0f);
	}
}

bool SoundManager::update_position(SoundInstance* instance, U32& beginSample)
{
	beginSample = 0;

	U32 startTime;
	const bool playing = (instance->m_internal_flags & SMI_PLAYING) != 0;
	if (playing)
	{
		// A playing sound is restarted only when its start time changed.
		startTime = instance->soundSource->get_start_time();
		if (instance->m_startTime == startTime)
		{
			return false;
		}
	}
	else
	{
		instance->soundSource->start();
		startTime = instance->soundSource->get_start_time();
	}
	instance->m_startTime = startTime;

	// Without start offsets a sound starts at its beginning, and one that
	// plays goes on where it is.
	if (m_neverSetStartPos)
	{
		return !playing;
	}

	SOUND_ARCH* arch;
	if (!query_archetype(instance->soundSource->get_archetype(), arch))
	{
		return false;
	}

	U32 msecs = m_currentTime - startTime;
	if (instance->m_internal_flags & SMI_FREQUENCY_CONTROL)
	{
		SINGLE frequency;
		SINGLE factor = 1.0f;
		if (instance->soundSource->get_frequency(&frequency) == GR_OK)
		{
			factor = calculate_frequency_factor(frequency);
		}
		else
		{
			instance->m_internal_flags &= ~SMI_FREQUENCY_CONTROL;
		}
		msecs = (U32)(msecs * factor);
	}

	// The sample the sound has reached (computed at the x87 precision
	// soundmanager.dll had); a looping sound wraps within the region it loops.
	U32 offset = (U32)((double)msecs * (double)0.001f * arch->m_format.samples_per_sec);
	if (instance->soundSource->is_looping())
	{
		U32 loopStart;
		U32 loopEnd;
		arch->get_loop_region(loopStart, loopEnd);
		if (offset >= loopEnd)
		{
			offset = loopStart + (offset - loopStart) % (loopEnd - loopStart);
		}
	}

	const bool started = offset < arch->m_numSamples && offset < instance->m_archetype->m_numSamples;
	if (started && m_displayExtraDebugInfo && !instance->soundSource->is_looping())
	{
		GENERAL_NOTICE(TEMPSTR("Setting start offset %d for non-looping instance of %d.\n", offset * arch->m_format.bytes_per_sample, instance->soundSource->get_archetype()));
	}
	arch->Release();

	beginSample = offset;
	return started;
}

bool SoundManager::play_instance(SoundInstance* instance, U32 beginSample, bool looping)
{
	HSOUNDVOICE voice = instance->voice();
	SOUND_ARCH* arch = instance->m_archetype;

	m_common->Stop(voice);
	m_common->Flush(voice);

	SOUND_BUFFER buffer = {};
	buffer.data = arch->m_samples.data();
	buffer.byteCount = (U32)arch->m_samples.size();
	buffer.playBeginSample = beginSample;
	if (looping)
	{
		U32 loopStart;
		U32 loopEnd;
		arch->get_loop_region(loopStart, loopEnd);
		buffer.loopBeginSample = loopStart;
		buffer.loopLengthSamples = loopEnd - loopStart;
		buffer.loopCount = SOUND_LOOP_INFINITE;
	}
	else
	{
		buffer.endOfStream = TRUE;
	}

	if (!m_common->SubmitBuffer(voice, &buffer))
	{
		return false;
	}
	m_common->Start(voice);
	return true;
}

void SoundManager::update(ISoundListener* IEar)
{
	m_currentTime = GetTickCount();

	if (IEar)
	{
		update_listener_parameters(IEar);
	}

	// Drop the instances whose sound the application no longer lists.
	SoundInstanceList::iterator playItr = m_playList.begin();
	while (playItr != m_playList.end())
	{
		if (std::find(m_activeSounds.begin(), m_activeSounds.end(), playItr->soundSource) != m_activeSounds.end())
		{
			++playItr;
		}
		else
		{
			playItr = m_playList.erase(playItr);
		}
	}

	// The listed sounds, in order of priority: update what plays, make
	// instances of what should start, drop what must not play.
	SoundInstanceList newInstances;
	U32 playingSounds = 0;
	U32 list_index = 0;
	for (ISoundSource* sound : m_activeSounds)
	{
		if (playingSounds < m_maxChannels && sound->is_on() && need_to_play(sound))
		{
			if (exists_in_list(sound, m_playList, &playItr))
			{
				SoundInstance& instance = *playItr;
				update_cached_values(instance);

				if (in_range(instance))
				{
					++playingSounds;
					instance.m_submitted_index = list_index;
				}
				else
				{
					m_playList.erase(playItr);
				}
			}
			else
			{
				// A new sound: make an instance of it if it can be heard. A sound
				// that does not give its position is at the ear.
				bool audible = true;
				if (sound->is_3D())
				{
					SOUND_ARCH* arch;
					audible = false;
					if (query_archetype(sound->get_archetype(), arch))
					{
						if (arch->m_bufferFlags & SM_MUTE_3D_AT_MAX_DISTANCE)
						{
							Vector pos = m_earPosition;
							pos.z = m_handedness * pos.z;
							sound->get_position(&pos);
							pos.z = m_handedness * pos.z;
							SINGLE maxDistance = FLT_MAX;
							sound->get_max_distance(&maxDistance);
							audible = ((pos - m_earPosition).magnitude_squared() < maxDistance * maxDistance);
						}
						else
						{
							audible = true;
						}
						arch->Release();
					}
				}

				if (audible)
				{
					SoundInstance newInstance;
					if (create_instance(sound, &newInstance) == GR_OK)
					{
						++playingSounds;
						newInstance.m_submitted_index = list_index;
						newInstances.push_back(newInstance);
					}
				}
			}
		}
		else if (exists_in_list(sound, m_playList, &playItr))
		{
			m_playList.erase(playItr);
			if (m_displayExtraDebugInfo)
			{
				if (playingSounds < m_maxChannels)
				{
					GENERAL_NOTICE(TEMPSTR("Had to stop instance of arch %d because it is no longer playing.\n", sound->get_archetype()));
				}
				else
				{
					GENERAL_NOTICE(TEMPSTR("Had to stop instance of arch %d because max channels was exceeded.\n", sound->get_archetype()));
				}
			}
		}
		else if (m_displayExtraDebugInfo)
		{
			if (playingSounds < m_maxChannels)
			{
				GENERAL_NOTICE(TEMPSTR("Ignoring instance of arch %d because it is no longer playing.\n", sound->get_archetype()));
			}
			else
			{
				GENERAL_NOTICE(TEMPSTR("Ignoring instance of arch %d because max channels was exceeded.\n", sound->get_archetype()));
			}
		}
		++list_index;
	}

	// The new instances join the play list.
	m_playList.splice(m_playList.end(), newInstances);

	SOUND_LISTENER listener;
	listener.front = ToSound(m_earFront);
	listener.top = ToSound(m_earTop);
	listener.position = ToSound(m_earPosition);
	listener.velocity = ToSound(m_earVelocity);
	listener.distanceFactor = m_distanceFactor;
	listener.dopplerFactor = m_dopplerFactor;
	listener.rolloffFactor = m_rolloffFactor;
	for (SoundInstance& instance : m_playList)
	{
		apply_instance_parameters(&instance, listener);
	}

	// Start what should play.
	for (SoundInstance& instance : m_playList)
	{
		const bool looping = instance.soundSource->is_looping();
		U32 beginSample;
		if (!update_position(&instance, beginSample))
		{
			continue;
		}

		if (play_instance(&instance, beginSample, looping))
		{
			instance.m_internal_flags |= SMI_PLAYING;
			if (looping && (instance.m_DSOUND_buffer_flags & DSBCAPS_CTRLPOSITIONNOTIFY))
			{
				instance.m_internal_flags |= SMI_BUFFER_USING_NOTIFICATION;
			}
		}
		else
		{
			GENERAL_WARNING(TEMPSTR("SoundMgr:Couldn't start an instance of archetype %d.\n", instance.soundSource->get_archetype()));
		}
	}
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (Sound/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_soundManagerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the SoundManager component factory with the component manager.
	 */
	void Register_SoundManager()
	{
		g_soundManagerFactory = RegisterComponentFactory<DAComponentAggregate<SoundManager>>(DACOM_LIBRARY_NAME, "SoundManager", DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the SoundManager component factory.
	 */
	void Shutdown_SoundManager()
	{
		if (g_soundManagerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_soundManagerFactory, "SoundManager");
			g_soundManagerFactory = nullptr;
		}
	}
}
