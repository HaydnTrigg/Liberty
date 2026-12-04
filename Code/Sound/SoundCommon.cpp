#include "SoundCommon.h"

#include <xaudio2.h>
#include <xaudio2fx.h>
#include <x3daudio.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <math.h>
#include <mutex>

#include <DACOM.h>		// GENERAL_ERROR / diagnostics

/*
 * SoundCommon.cpp
 *
 * The XAudio2/X3DAudio backend behind ISoundCommon. Everything XAudio2-specific
 * lives here; the interface and its consumers never see these headers.
 *
 * The engine is a process-wide singleton shared by every SoundCommon instance.
 * Startup() and Shutdown() reference-count it, so the device is created once (by
 * the first consumer to start) and destroyed once (when the last consumer stops).
 *
 * The 3D solutions reproduce DirectSound3D's software 3D as current Windows
 * plays it (see Apply3D): its distance model, cones, stereo panning and level;
 * X3DAudio supplies the Doppler shift and the panning over more than two
 * speakers. EAX 1.0 reverb maps onto the XAudio2 reverb through the I3DL2
 * environment presets.
 */

namespace
{
	/*
	 * Clamps 'value' to the inclusive range [lo, hi].
	 */
	float ClampF(float value, float lo, float hi)
	{
		return value < lo ? lo : (value > hi ? hi : value);
	}

	/*
	 * Converts a DirectSound gain (hundredths of a decibel of attenuation) to the
	 * linear amplitude multiplier XAudio2 expects. -10000 (-100 dB) is treated as
	 * silence and 0 dB as full volume.
	 */
	float CentibelsToAmplitude(S32 centibels)
	{
		if (centibels <= -10000)
		{
			return 0.0f;
		}
		if (centibels >= 0)
		{
			return 1.0f;
		}
		return powf(10.0f, static_cast<float>(centibels) / 2000.0f);
	}

	/*
	 * Converts a backend-neutral SOUND_VECTOR to an X3DAudio vector.
	 */
	X3DAUDIO_VECTOR ToX3D(const SOUND_VECTOR& v)
	{
		X3DAUDIO_VECTOR out;
		out.x = v.x;
		out.y = v.y;
		out.z = v.z;
		return out;
	}

	X3DAUDIO_VECTOR Scale(const X3DAUDIO_VECTOR& v, float s)
	{
		return { v.x * s, v.y * s, v.z * s };
	}

	float Dot(const X3DAUDIO_VECTOR& a, const X3DAUDIO_VECTOR& b)
	{
		return a.x * b.x + a.y * b.y + a.z * b.z;
	}

	/*
	 * Makes 'front' unit length and 'top' a unit vector at right angles to it,
	 * as X3DAudio requires (DirectSound3D accepted any orientation). Falls back
	 * to +z front / +y top for degenerate input.
	 */
	void Orthonormalize(X3DAUDIO_VECTOR& front, X3DAUDIO_VECTOR& top)
	{
		float length = sqrtf(Dot(front, front));
		if (length < 1e-6f)
		{
			front = { 0.0f, 0.0f, 1.0f };
		}
		else
		{
			front = Scale(front, 1.0f / length);
		}

		X3DAUDIO_VECTOR up = top;
		const float along = Dot(up, front);
		up = { up.x - front.x * along, up.y - front.y * along, up.z - front.z * along };
		length = sqrtf(Dot(up, up));
		if (length < 1e-6f)
		{
			// Any direction at right angles to the front.
			up = (fabsf(front.y) < 0.9f) ? X3DAUDIO_VECTOR{ 0.0f, 1.0f, 0.0f } : X3DAUDIO_VECTOR{ 1.0f, 0.0f, 0.0f };
			const float a = Dot(up, front);
			up = { up.x - front.x * a, up.y - front.y * a, up.z - front.z * a };
			length = sqrtf(Dot(up, up));
		}
		top = Scale(up, 1.0f / length);
	}

	/*
	 * DirectSound3D's distance attenuation (an amplitude factor): full volume
	 * within the minimum distance, minDistance / (minDistance + rolloff *
	 * (distance - minDistance)) beyond it, held at the maximum distance (or
	 * silence beyond it for a sound muted there).
	 */
	float DistanceGain(float distance, const SOUND_EMITTER& emitter, float rolloff)
	{
		if (emitter.muteAtMaxDistance && distance > emitter.maxDistance)
		{
			return 0.0f;
		}
		if (distance > emitter.maxDistance)
		{
			distance = emitter.maxDistance;
		}
		if (distance <= emitter.minDistance || rolloff <= 0.0f)
		{
			return 1.0f;
		}
		return emitter.minDistance / (emitter.minDistance + rolloff * (distance - emitter.minDistance));
	}

	X3DAUDIO_VECTOR Cross(const X3DAUDIO_VECTOR& a, const X3DAUDIO_VECTOR& b)
	{
		return { a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x };
	}

	/*
	 * DirectSound3D's cone attenuation (an amplitude factor) for a sound at
	 * 'offset' from the listener: full volume within half the inside angle of
	 * the cone's orientation, the outside volume beyond half the outside
	 * angle, and between them a volume in decibels that changes linearly with
	 * the cosine of the angle. Both angles 360 (or no orientation) is no cone.
	 */
	float ConeGain(const X3DAUDIO_VECTOR& offset, float distance, const SOUND_EMITTER& emitter)
	{
		const U32 outsideAngle = (emitter.coneOutsideAngle < 360) ? emitter.coneOutsideAngle : 360;
		const U32 insideAngle = (emitter.coneInsideAngle < outsideAngle) ? emitter.coneInsideAngle : outsideAngle;
		const X3DAUDIO_VECTOR orientation = ToX3D(emitter.coneOrientation);
		const float length = sqrtf(Dot(orientation, orientation));
		if (insideAngle == 360 || length <= 0.0f || distance <= 0.0f)
		{
			return 1.0f;
		}

		// The cosine of the angle between the cone and the way to the listener.
		const float toListener = -Dot(orientation, offset) / (length * distance);
		const float degrees = X3DAUDIO_PI / 180.0f;
		const float insideCos = cosf(0.5f * insideAngle * degrees);
		const float outsideCos = cosf(0.5f * outsideAngle * degrees);
		if (toListener >= insideCos)
		{
			return 1.0f;
		}
		if (toListener <= outsideCos || insideCos <= outsideCos)
		{
			return CentibelsToAmplitude(emitter.coneOutsideVolume);
		}
		const float fraction = (insideCos - toListener) / (insideCos - outsideCos);
		return CentibelsToAmplitude((S32)(fraction * emitter.coneOutsideVolume));
	}

	// The level of a sound with 3D processing against the same sound without.
	const float THREE_D_LEVEL = 0.57735027f;

	// The speed of sound of DirectSound3D's Doppler shift, meters per second
	// (it shifts a little less than X3DAudio's 343.5 would).
	const float DS3D_SPEED_OF_SOUND = 359.0f;

	/*
	 * The number of channels Windows mixes the default output device in (its
	 * mix format, which DirectSound mixes to as well), and their speaker mask
	 * (0 if the format has none). 0 channels if it cannot be found out.
	 */
	UINT32 DeviceMixChannels(DWORD& mask)
	{
		UINT32 channels = 0;
		mask = 0;

		IMMDeviceEnumerator* enumerator = nullptr;
		if (SUCCEEDED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, __uuidof(IMMDeviceEnumerator), (void**)&enumerator)))
		{
			IMMDevice* device = nullptr;
			if (SUCCEEDED(enumerator->GetDefaultAudioEndpoint(eRender, eConsole, &device)))
			{
				IAudioClient* client = nullptr;
				if (SUCCEEDED(device->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, (void**)&client)))
				{
					WAVEFORMATEX* format = nullptr;
					if (SUCCEEDED(client->GetMixFormat(&format)))
					{
						channels = format->nChannels;
						if (format->wFormatTag == WAVE_FORMAT_EXTENSIBLE && format->cbSize >= sizeof(WAVEFORMATEXTENSIBLE) - sizeof(WAVEFORMATEX))
						{
							mask = reinterpret_cast<WAVEFORMATEXTENSIBLE*>(format)->dwChannelMask;
						}
						CoTaskMemFree(format);
					}
					client->Release();
				}
				device->Release();
			}
			enumerator->Release();
		}
		return channels;
	}

	// X3DAudio's volume curve: flat, the distance attenuation is DistanceGain's.
	X3DAUDIO_DISTANCE_CURVE_POINT flatCurvePoints[2] = { { 0.0f, 1.0f }, { 1.0f, 1.0f } };
	X3DAUDIO_DISTANCE_CURVE flatCurve = { flatCurvePoints, 2 };

	// The I3DL2 reverb of each EAX 1.0 environment (EAX_ENVIRONMENT_*, in the
	// same order). EAX's drugged, dizzy and psychotic environments modulate the
	// pitch, which the reverb cannot do; they take the generic room.
	const XAUDIO2FX_REVERB_I3DL2_PARAMETERS environmentPresets[] =
	{
		XAUDIO2FX_I3DL2_PRESET_GENERIC,
		XAUDIO2FX_I3DL2_PRESET_PADDEDCELL,
		XAUDIO2FX_I3DL2_PRESET_ROOM,
		XAUDIO2FX_I3DL2_PRESET_BATHROOM,
		XAUDIO2FX_I3DL2_PRESET_LIVINGROOM,
		XAUDIO2FX_I3DL2_PRESET_STONEROOM,
		XAUDIO2FX_I3DL2_PRESET_AUDITORIUM,
		XAUDIO2FX_I3DL2_PRESET_CONCERTHALL,
		XAUDIO2FX_I3DL2_PRESET_CAVE,
		XAUDIO2FX_I3DL2_PRESET_ARENA,
		XAUDIO2FX_I3DL2_PRESET_HANGAR,
		XAUDIO2FX_I3DL2_PRESET_CARPETEDHALLWAY,
		XAUDIO2FX_I3DL2_PRESET_HALLWAY,
		XAUDIO2FX_I3DL2_PRESET_STONECORRIDOR,
		XAUDIO2FX_I3DL2_PRESET_ALLEY,
		XAUDIO2FX_I3DL2_PRESET_FOREST,
		XAUDIO2FX_I3DL2_PRESET_CITY,
		XAUDIO2FX_I3DL2_PRESET_MOUNTAINS,
		XAUDIO2FX_I3DL2_PRESET_QUARRY,
		XAUDIO2FX_I3DL2_PRESET_PLAIN,
		XAUDIO2FX_I3DL2_PRESET_PARKINGLOT,
		XAUDIO2FX_I3DL2_PRESET_SEWERPIPE,
		XAUDIO2FX_I3DL2_PRESET_UNDERWATER,
		XAUDIO2FX_I3DL2_PRESET_GENERIC,
		XAUDIO2FX_I3DL2_PRESET_GENERIC,
		XAUDIO2FX_I3DL2_PRESET_GENERIC
	};

	const U32 NUM_ENVIRONMENTS = sizeof(environmentPresets) / sizeof(environmentPresets[0]);
}

/*
 * A single sound voice. Each voice owns its own scratch matrix so that pan/3D
 * solutions on different voices can run concurrently (the SoundManager updates
 * from the game thread while the SoundStreamer pumps from its own thread).
 * Voices have at most two channels; the matrix has room for any device.
 */
struct SoundVoice
{
	IXAudio2SourceVoice* voice = nullptr;
	float matrix[2 * XAUDIO2_MAX_AUDIO_CHANNELS] = {};
};

namespace
{
	/*
	 * AudioEngine
	 *
	 * The shared XAudio2 graph: the engine object, mastering voice, a mono reverb
	 * submix and an X3DAudio instance. A single instance (g_engine) is shared by
	 * every SoundCommon component and guarded by g_lock.
	 */
	struct AudioEngine
	{
		IXAudio2* xaudio2 = nullptr;
		IXAudio2MasteringVoice* masteringVoice = nullptr;
		IXAudio2SubmixVoice* reverbVoice = nullptr;	// Mono reverb return.
		X3DAUDIO_HANDLE x3dInstance = {};
		bool x3dReady = false;
		UINT32 outputChannels = 0;
		UINT32 channelMask = 0;
		LONG refCount = 0;

		bool Startup();
		void Shutdown();
		IXAudio2SourceVoice* CreateSourceVoice(const WAVEFORMATEX& format);
		bool SetReverb(U32 environment, SINGLE volume, SINGLE decayTime, SINGLE damping);
	};

	AudioEngine g_engine;
	std::mutex g_lock;		// Guards Startup()/Shutdown() reference counting.

	/*
	 * Creates the XAudio2 device, mastering voice, X3DAudio instance and reverb
	 * submix. Returns true once the graph is ready (or already running); on
	 * failure it tears down any partial state and returns false.
	 */
	bool AudioEngine::Startup()
	{
		if (xaudio2 != nullptr)
		{
			return true;
		}

		if (FAILED(XAudio2Create(&xaudio2, 0, XAUDIO2_DEFAULT_PROCESSOR)) || xaudio2 == nullptr)
		{
			xaudio2 = nullptr;
			GENERAL_ERROR("SoundCommon: XAudio2Create failed.");
			return false;
		}

		// The master mixes in the device's own channels, as DirectSound did (XAudio2's
		// default can be a speaker layout that Windows then folds down).
		DWORD deviceMask = 0;
		const UINT32 deviceChannels = DeviceMixChannels(deviceMask);
		if (FAILED(xaudio2->CreateMasteringVoice(&masteringVoice, deviceChannels ? deviceChannels : XAUDIO2_DEFAULT_CHANNELS)) || masteringVoice == nullptr)
		{
			GENERAL_ERROR("SoundCommon: CreateMasteringVoice failed.");
			Shutdown();
			return false;
		}

		XAUDIO2_VOICE_DETAILS masterDetails = {};
		masteringVoice->GetVoiceDetails(&masterDetails);
		outputChannels = masterDetails.InputChannels;

		DWORD mask = 0;
		masteringVoice->GetChannelMask(&mask);
		if (deviceMask != 0 && deviceChannels == outputChannels)
		{
			mask = deviceMask;
		}
		channelMask = mask != 0 ? mask : ((outputChannels == 1) ? SPEAKER_FRONT_CENTER : (SPEAKER_FRONT_LEFT | SPEAKER_FRONT_RIGHT));

		if (FAILED(X3DAudioInitialize(channelMask, DS3D_SPEED_OF_SOUND, x3dInstance)))
		{
			GENERAL_ERROR("SoundCommon: X3DAudioInitialize failed.");
			Shutdown();
			return false;
		}
		x3dReady = true;

		// Create a mono reverb return; it pairs naturally with X3DAudio's single
		// reverb send. Reverb is optional: if it cannot be created, voices simply
		// run dry.
		IUnknown* reverbEffect = nullptr;
		if (SUCCEEDED(XAudio2CreateReverb(&reverbEffect)))
		{
			XAUDIO2_EFFECT_DESCRIPTOR effectDescriptor = { reverbEffect, TRUE, 1 };
			XAUDIO2_EFFECT_CHAIN effectChain = { 1, &effectDescriptor };
			xaudio2->CreateSubmixVoice(&reverbVoice, 1, masterDetails.InputSampleRate, 0, 0, nullptr, &effectChain);
			reverbEffect->Release();

			// Silent until a consumer sets a reverb.
			SetReverb(0, 0.0f, 1.0f, 1.0f);
		}

		return true;
	}

	/*
	 * Destroys the reverb submix, mastering voice and XAudio2 device, and resets
	 * the cached device state. Safe to call on a partially constructed engine.
	 */
	void AudioEngine::Shutdown()
	{
		if (reverbVoice != nullptr)
		{
			reverbVoice->DestroyVoice();
			reverbVoice = nullptr;
		}
		if (masteringVoice != nullptr)
		{
			masteringVoice->DestroyVoice();
			masteringVoice = nullptr;
		}
		if (xaudio2 != nullptr)
		{
			xaudio2->Release();
			xaudio2 = nullptr;
		}

		x3dReady = false;
		outputChannels = 0;
		channelMask = 0;
	}

	/*
	 * Creates an XAudio2 source voice for the given PCM format, routed to both the
	 * dry (mastering) and wet (reverb) paths. Returns null on failure.
	 */
	IXAudio2SourceVoice* AudioEngine::CreateSourceVoice(const WAVEFORMATEX& format)
	{
		if (xaudio2 == nullptr)
		{
			return nullptr;
		}

		XAUDIO2_SEND_DESCRIPTOR sends[2];
		UINT32 sendCount = 0;
		sends[sendCount++] = { 0, masteringVoice };
		if (reverbVoice != nullptr)
		{
			sends[sendCount++] = { 0, reverbVoice };
		}
		XAUDIO2_VOICE_SENDS sendList = { sendCount, sends };

		IXAudio2SourceVoice* voice = nullptr;
		// Allow pitch head-room above 1.0 for Doppler on top of any app pitch.
		if (FAILED(xaudio2->CreateSourceVoice(&voice, &format, 0, 4.0f, nullptr, &sendList, nullptr)))
		{
			return nullptr;
		}

		// Nothing goes to the reverb until a send level is set.
		if (reverbVoice != nullptr)
		{
			float silent[2] = { 0.0f, 0.0f };
			voice->SetOutputMatrix(reverbVoice, format.nChannels, 1, silent);
		}
		return voice;
	}

	/*
	 * Configures the reverb submix as an EAX 1.0 listener: the I3DL2 preset of
	 * the environment with the given decay time and high frequency decay ratio
	 * (EAX's damping), returned at 'volume'. False if reverb is unavailable.
	 */
	bool AudioEngine::SetReverb(U32 environment, SINGLE volume, SINGLE decayTime, SINGLE damping)
	{
		if (reverbVoice == nullptr)
		{
			return false;
		}

		XAUDIO2FX_REVERB_I3DL2_PARAMETERS i3dl2 = environmentPresets[(environment < NUM_ENVIRONMENTS) ? environment : 0];
		i3dl2.DecayTime = ClampF(decayTime, 0.1f, 20.0f);
		i3dl2.DecayHFRatio = ClampF(damping, 0.1f, 2.0f);

		XAUDIO2FX_REVERB_PARAMETERS params = {};
		ReverbConvertI3DL2ToNative(&i3dl2, &params, FALSE);
		params.WetDryMix = 100.0f;		// The submix output is the wet signal.

		reverbVoice->SetEffectParameters(0, &params, sizeof(params));
		reverbVoice->SetVolume(ClampF(volume, 0.0f, 1.0f));
		return true;
	}
}

//--------------------------------------------------------------------------//
// ISoundCommon implementation (forwards to the shared engine).
//--------------------------------------------------------------------------//

/*
 * DACOM factory hook, called immediately after construction. Nothing to do here:
 * the engine is created lazily on the first Startup().
 */
GENRESULT SoundCommon::init(AGGDESC* /*desc*/)
{
	return GR_OK;
}

/*
 * IAggregateComponent initialization hook. No per-instance state to set up.
 */
GENRESULT SoundCommon::Initialize(void)
{
	return GR_OK;
}

/*
 * Adds a reference to the shared engine, creating it on the first call. Returns
 * TRUE if the engine is running on return.
 */
BOOL32 SoundCommon::Startup()
{
	// COM for the audio device: a thread that has it already in another
	// apartment can use it as it is.
	if (!m_coInitialized)
	{
		m_coInitialized = SUCCEEDED(CoInitialize(nullptr));
	}

	bool ok = true;
	{
		std::lock_guard<std::mutex> lock(g_lock);
		if (g_engine.refCount == 0)
		{
			ok = g_engine.Startup();
		}
		if (ok)
		{
			++g_engine.refCount;
		}
	}

	if (!ok && m_coInitialized)
	{
		CoUninitialize();
		m_coInitialized = false;
	}
	return ok ? TRUE : FALSE;
}

/*
 * Releases this consumer's reference to the engine, destroying it when the last
 * reference goes away.
 */
void SoundCommon::Shutdown()
{
	{
		std::lock_guard<std::mutex> lock(g_lock);
		if (g_engine.refCount > 0)
		{
			if (--g_engine.refCount == 0)
			{
				g_engine.Shutdown();
			}
		}
	}

	if (m_coInitialized)
	{
		CoUninitialize();
		m_coInitialized = false;
	}
}

/*
 * Returns the number of output channels on the device (0 until Startup()).
 */
U32 SoundCommon::GetOutputChannels()
{
	return g_engine.outputChannels;
}

/*
 * Creates a voice wrapping an XAudio2 source voice for the given PCM format.
 * Returns null if 'format' is null, has more than two channels, or the source
 * voice cannot be created.
 */
HSOUNDVOICE SoundCommon::CreateVoice(const WAVEFORMATEX* format)
{
	if (format == nullptr || format->nChannels == 0 || format->nChannels > 2)
	{
		return nullptr;
	}

	IXAudio2SourceVoice* xaVoice = g_engine.CreateSourceVoice(*format);
	if (xaVoice == nullptr)
	{
		return nullptr;
	}

	SoundVoice* voice = new SoundVoice();
	voice->voice = xaVoice;
	return voice;
}

/*
 * Stops, flushes and destroys a voice and its backing XAudio2 source voice.
 */
void SoundCommon::DestroyVoice(HSOUNDVOICE voice)
{
	if (voice == nullptr)
	{
		return;
	}
	if (voice->voice != nullptr)
	{
		voice->voice->Stop(0);
		voice->voice->FlushSourceBuffers();
		voice->voice->DestroyVoice();
	}
	delete voice;
}

/*
 * Queues a SOUND_BUFFER on a voice, translating it to an XAUDIO2_BUFFER. Returns
 * TRUE if the buffer was accepted.
 */
BOOL32 SoundCommon::SubmitBuffer(HSOUNDVOICE voice, const SOUND_BUFFER* buffer)
{
	if (voice == nullptr || voice->voice == nullptr || buffer == nullptr)
	{
		return FALSE;
	}

	XAUDIO2_BUFFER xb = {};
	xb.pAudioData = reinterpret_cast<const BYTE*>(buffer->data);
	xb.AudioBytes = buffer->byteCount;
	xb.PlayBegin = buffer->playBeginSample;
	xb.LoopBegin = buffer->loopBeginSample;
	xb.LoopLength = buffer->loopLengthSamples;
	xb.LoopCount = (buffer->loopCount >= SOUND_LOOP_INFINITE) ? XAUDIO2_LOOP_INFINITE : buffer->loopCount;
	if (buffer->endOfStream)
	{
		xb.Flags = XAUDIO2_END_OF_STREAM;
	}
	xb.pContext = voice;

	return SUCCEEDED(voice->voice->SubmitSourceBuffer(&xb)) ? TRUE : FALSE;
}

/*
 * Starts playback on a voice.
 */
void SoundCommon::Start(HSOUNDVOICE voice)
{
	if (voice != nullptr && voice->voice != nullptr)
	{
		voice->voice->Start(0);
	}
}

/*
 * Stops playback on a voice without discarding its queued buffers.
 */
void SoundCommon::Stop(HSOUNDVOICE voice)
{
	if (voice != nullptr && voice->voice != nullptr)
	{
		voice->voice->Stop(0);
	}
}

/*
 * Discards a voice's queued buffers.
 */
void SoundCommon::Flush(HSOUNDVOICE voice)
{
	if (voice != nullptr && voice->voice != nullptr)
	{
		voice->voice->FlushSourceBuffers();
	}
}

/*
 * Returns the number of buffers still queued on a voice.
 */
U32 SoundCommon::GetBuffersQueued(HSOUNDVOICE voice)
{
	if (voice == nullptr || voice->voice == nullptr)
	{
		return 0;
	}
	XAUDIO2_VOICE_STATE state = {};
	voice->voice->GetState(&state, XAUDIO2_VOICE_NOSAMPLESPLAYED);
	return state.BuffersQueued;
}

/*
 * Sets a voice's volume from a DirectSound centibel attenuation.
 */
void SoundCommon::SetVolume(HSOUNDVOICE voice, S32 centibels)
{
	if (voice != nullptr && voice->voice != nullptr)
	{
		voice->voice->SetVolume(CentibelsToAmplitude(centibels));
	}
}

/*
 * Sets a voice's pitch as a multiplier of its source sample rate.
 */
void SoundCommon::SetFrequencyRatio(HSOUNDVOICE voice, SINGLE ratio)
{
	if (voice != nullptr && voice->voice != nullptr)
	{
		voice->voice->SetFrequencyRatio(ratio);
	}
}

/*
 * Applies a stereo pan and reverb send to a voice by building its output matrix.
 * A positive pan attenuates the left channel and a negative pan the right; the
 * source's channels are folded down to the device's channel count.
 */
void SoundCommon::SetPan(HSOUNDVOICE voice, S32 panCentibels, U32 sourceChannels, SINGLE reverbSend)
{
	if (voice == nullptr || voice->voice == nullptr || sourceChannels == 0 || sourceChannels > 2)
	{
		return;
	}

	if (panCentibels < -10000) panCentibels = -10000;
	if (panCentibels > 10000) panCentibels = 10000;
	const float leftGain = panCentibels > 0 ? CentibelsToAmplitude(-panCentibels) : 1.0f;
	const float rightGain = panCentibels < 0 ? CentibelsToAmplitude(panCentibels) : 1.0f;

	const UINT32 src = sourceChannels;
	const UINT32 dst = g_engine.outputChannels;
	for (UINT32 i = 0; i < src * dst; ++i)
	{
		voice->matrix[i] = 0.0f;
	}

	auto setCoef = [&](UINT32 srcCh, UINT32 dstCh, float gain)
	{
		if (dstCh < dst)
		{
			voice->matrix[dstCh * src + srcCh] = gain;
		}
	};

	if (src == 1)
	{
		setCoef(0, 0, leftGain);
		setCoef(0, dst > 1 ? 1 : 0, rightGain);
	}
	else
	{
		setCoef(0, 0, leftGain);
		setCoef(1, dst > 1 ? 1 : 0, rightGain);
	}

	voice->voice->SetOutputMatrix(g_engine.masteringVoice, src, dst, voice->matrix);

	if (g_engine.reverbVoice != nullptr)
	{
		const float level = ClampF(reverbSend, 0.0f, 1.0f);
		float reverbMatrix[2] = { level, level };
		voice->voice->SetOutputMatrix(g_engine.reverbVoice, src, 1, reverbMatrix);
	}
}

/*
 * Runs a DirectSound3D solution for a voice, as DirectSound's software 3D
 * (the default algorithm) plays it:
 *
 *   - level: a 3D sound is 1/sqrt(3) (-4.8 dB) of the same sound played
 *     without 3D processing, times the distance attenuation (DistanceGain) and
 *     the cone attenuation (ConeGain);
 *   - stereo panning: constant power, the near speaker's share of it
 *     2 ^ (angle / 90 degrees - 1) for the angle of the sound off the
 *     listener's median plane (half at the front or back, all of it at the
 *     side: the near speaker's level in decibels grows linearly with the angle);
 *   - more than two speakers: X3DAudio's panning, brought to the same power;
 *   - Doppler shift: X3DAudio's (DirectSound's formula), with the
 *     velocities in meters per second and DirectSound's speed of sound.
 *
 * (Measured from DirectSound on a stereo device through loopback capture: the
 * levels agree within half a decibel, the Doppler shift within 0.1%.) Does
 * nothing until the engine and its X3DAudio instance are ready.
 */
void SoundCommon::Apply3D(HSOUNDVOICE voice, const SOUND_LISTENER* listener, const SOUND_EMITTER* emitter, SINGLE frequencyRatio, SINGLE reverbSend)
{
	if (voice == nullptr || voice->voice == nullptr || listener == nullptr || emitter == nullptr || !g_engine.x3dReady ||
		emitter->channelCount == 0 || emitter->channelCount > 2)
	{
		return;
	}

	// Velocities in meters per second for the Doppler shift.
	const float metersPerUnit = listener->distanceFactor > 0.0f ? listener->distanceFactor : 1.0f;

	// A head-relative sound is placed in the listener's own frame: the listener
	// is at the origin, facing +z with +y up, and does not move.
	X3DAUDIO_LISTENER x3dListener = {};
	x3dListener.OrientFront = { 0.0f, 0.0f, 1.0f };
	x3dListener.OrientTop = { 0.0f, 1.0f, 0.0f };
	if (!emitter->headRelative)
	{
		x3dListener.OrientFront = ToX3D(listener->front);
		x3dListener.OrientTop = ToX3D(listener->top);
		Orthonormalize(x3dListener.OrientFront, x3dListener.OrientTop);
		x3dListener.Position = ToX3D(listener->position);
		x3dListener.Velocity = Scale(ToX3D(listener->velocity), metersPerUnit);
	}

	X3DAUDIO_EMITTER x3dEmitter = {};
	static FLOAT32 s_channelAzimuths[2] = { 0.0f, 0.0f };
	x3dEmitter.ChannelCount = emitter->channelCount;
	if (x3dEmitter.ChannelCount > 1)
	{
		x3dEmitter.pChannelAzimuths = s_channelAzimuths;
	}
	x3dEmitter.OrientFront = { 0.0f, 0.0f, 1.0f };
	x3dEmitter.OrientTop = { 0.0f, 1.0f, 0.0f };
	x3dEmitter.Position = ToX3D(emitter->position);
	x3dEmitter.Velocity = Scale(ToX3D(emitter->velocity), metersPerUnit);
	x3dEmitter.pVolumeCurve = &flatCurve;
	// X3DAudio's default reverb curve falls linearly to nothing at the maximum distance.
	x3dEmitter.CurveDistanceScaler = emitter->maxDistance > 0.0f ? emitter->maxDistance : 1.0f;
	x3dEmitter.DopplerScaler = ClampF(listener->dopplerFactor, 0.0f, 10.0f);

	X3DAUDIO_DSP_SETTINGS dsp = {};
	dsp.SrcChannelCount = x3dEmitter.ChannelCount;
	dsp.DstChannelCount = g_engine.outputChannels;
	dsp.pMatrixCoefficients = voice->matrix;

	UINT32 flags = X3DAUDIO_CALCULATE_MATRIX | X3DAUDIO_CALCULATE_DOPPLER;
	if (g_engine.reverbVoice != nullptr)
	{
		flags |= X3DAUDIO_CALCULATE_REVERB;
	}
	X3DAudioCalculate(g_engine.x3dInstance, &x3dListener, &x3dEmitter, flags, &dsp);

	// Where the sound is: its distance, and the sine of its angle towards the
	// listener's right.
	const X3DAUDIO_VECTOR offset = { x3dEmitter.Position.x - x3dListener.Position.x, x3dEmitter.Position.y - x3dListener.Position.y, x3dEmitter.Position.z - x3dListener.Position.z };
	const float distance = sqrtf(Dot(offset, offset));
	const X3DAUDIO_VECTOR right = Cross(x3dListener.OrientTop, x3dListener.OrientFront);
	const float side = (distance > 0.0f) ? ClampF(Dot(offset, right) / distance, -1.0f, 1.0f) : 0.0f;

	const float level = THREE_D_LEVEL * DistanceGain(distance, *emitter, ClampF(listener->rolloffFactor, 0.0f, 10.0f)) * ConeGain(offset, distance, *emitter);

	const UINT32 src = dsp.SrcChannelCount;
	const UINT32 dst = dsp.DstChannelCount;
	if (dst == 2)
	{
		const float nearPower = powf(2.0f, asinf(fabsf(side)) / (0.5f * X3DAUDIO_PI) - 1.0f);
		const float nearGain = sqrtf(ClampF(nearPower, 0.0f, 1.0f));
		const float farGain = sqrtf(ClampF(1.0f - nearPower, 0.0f, 1.0f));
		const float leftGain = level * ((side < 0.0f) ? nearGain : farGain) / src;
		const float rightGain = level * ((side < 0.0f) ? farGain : nearGain) / src;
		for (UINT32 i = 0; i < src; ++i)
		{
			voice->matrix[0 * src + i] = leftGain;
			voice->matrix[1 * src + i] = rightGain;
		}
	}
	else
	{
		// Each source channel at the level's power.
		for (UINT32 i = 0; i < src; ++i)
		{
			float power = 0.0f;
			for (UINT32 o = 0; o < dst; ++o)
			{
				power += voice->matrix[o * src + i] * voice->matrix[o * src + i];
			}
			const float scale = (power > 0.0f) ? level / (sqrtf(power) * src) : 0.0f;
			for (UINT32 o = 0; o < dst; ++o)
			{
				voice->matrix[o * src + i] *= scale;
			}
		}
	}

	voice->voice->SetOutputMatrix(g_engine.masteringVoice, src, dst, voice->matrix);
	voice->voice->SetFrequencyRatio(frequencyRatio * dsp.DopplerFactor);

	if (g_engine.reverbVoice != nullptr)
	{
		const float reverb = (reverbSend < 0.0f) ? dsp.ReverbLevel : ClampF(reverbSend, 0.0f, 1.0f);
		float reverbMatrix[2] = { reverb, reverb };
		voice->voice->SetOutputMatrix(g_engine.reverbVoice, src, 1, reverbMatrix);
	}
}

/*
 * Updates the shared environmental reverb. Forwards to the engine.
 */
BOOL32 SoundCommon::SetReverb(U32 environment, SINGLE volume, SINGLE decayTime, SINGLE damping)
{
	return g_engine.SetReverb(environment, volume, decayTime, damping) ? TRUE : FALSE;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (Sound/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_soundCommonFactory = nullptr;

extern "C"
{
	/*
	 * Registers the SoundCommon component factory with the component manager.
	 */
	void Register_SoundCommon()
	{
		g_soundCommonFactory = RegisterComponentFactory<DAComponentAggregate<SoundCommon>>(DACOM_LIBRARY_NAME, CLSID_SoundCommon, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the SoundCommon component factory.
	 */
	void Shutdown_SoundCommon()
	{
		if (g_soundCommonFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_soundCommonFactory, CLSID_SoundCommon);
			g_soundCommonFactory = nullptr;
		}
	}
}
