#include <math.h>
#include <stdlib.h>
#include <wchar.h>

#include <list>
#include <string>
#include <vector>

#include <Common/CEqObj.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/Costume.h>
#include <Common/CostumeDescriptions.h>
#include <Common/INI_Reader.h>
#include <DACOM/FDump.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IEngine.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>
#include <Shading/IMaterialBatcher.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "PerfOptions.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/EngineCharacter.h"
#include "Interface/InterfaceSound.h"
#include "Interface/Object3D.h"
#include "Interface/TextControl.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/Letterbox.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "cmn/ShapeDB.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "cmn/Voice.h"
#include "cmn/WString.h"
#include "network/ServerConnect.h"
#include "nn/NN_NavMap.h"
#include "nn/NeuroNet.h"
#include "space/ClientHandlers.h"
#include "space/GameCamera.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUDItem.h"
#include "space/HUD_Comm.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/radio.h"

/*
 * space/HUD_Comm.cpp
 *
 * The HUD's comm window (HUD.ini's [Receiver]): it plays the comm messages
 * of the two inboxes (space/radio.h; the client's SENDCOMM fills them), the
 * player's on one speaker and everyone else's on another. A message is the
 * lines of a voice profile (cmn/Voice.h) in the order the message type's
 * string resource gives ("1, 3, 2"), panned from where the camera sees the
 * sender and attenuated by the sender's distance (chatter and walla fade out
 * with it). A message to the player from a ship with a costume opens the
 * player's speaker's view: a frame flying out of the comm button with the
 * sender's head in it (the costume's deformable, its voice's scripts
 * running), the comm static over it, and a text window with the pilot's,
 * the group's and the message's names; the music is ducked meanwhile. The
 * heads are made once per costume and kept until the window goes. Each
 * speaker's message is weighed against the next one in its inbox by their
 * voice lines' priorities: a lower one is dropped, a higher one cuts off a
 * message of negative priority. In single player the server is told when a
 * message has been said, cut off or dropped.
 */

namespace
{
	// What the server is told of a message (IServer::CommComplete).
	const CommResult COMM_SAID = static_cast<CommResult>(0);
	const CommResult COMM_CUT_OFF = static_cast<CommResult>(2);

	// The head's backdrop: the texture's extent and its depth before the
	// heads' camera.
	const float BACKDROP_U = 1.0f;
	const float BACKDROP_V = 1.0f;
	const float BACKDROP_DEPTH = -30.0f;

	// The static's brightness.
	const unsigned char STATIC_INTENSITY = 255;

	// The size of the frame drawn around the speaker's view.
	const float FRAME_SIZE = 0.207f;

	// The music ducked under the comm voices: the first voice playing ducks
	// it by ducking_comm_down_by, the last one let go lets it back up over
	// ducking_comm_up_time.
	struct CommDucking
	{
		void reset()
		{
			target = 0.0f;
			level = 0.0f;
			fadeTime = -1.0f;
			count = 0;
		}

		// A voice starts: the level fades down over ducking_comm_down_time.
		void hold()
		{
			if (count == 0)
			{
				target = duckingCommDownBy;
				fadeTime = duckingCommDownTime;
			}
			count++;
		}

		// A voice is done.
		void release()
		{
			count--;
			if (count == 0)
			{
				target = 0.0f;
				fadeTime = duckingCommUpTime;
			}
		}

		// The level moved on by dt towards the target; the level now (dB).
		float fade(float dt)
		{
			Sound_Fade(level, target, dt, &fadeTime, &level);
			return level;
		}

		float target = 0.0f;			// dB (0: not ducked)
		float level = 0.0f;				// dB
		float fadeTime = -1.0f;			// the fade's time left (below 0: none)
		int count = 0;					// the voices holding it
	};

	CommDucking commDucking;

	// The heads of the comm window, one per costume, shared by the speakers
	// that wear it.
	struct CommHeadCache
	{
		struct Entry
		{
			Costume costume;
			EngineCharacter* head;		// (nullptr: the costume has no body)
			int refs;					// the speakers that took it (never given back)
		};

		// The costume's head, one reference more (made the first time;
		// nullptr: it failed).
		EngineCharacter* add(const Costume& costume);

		// Every head deleted.
		void clear()
		{
			for (Entry& entry : heads)
				delete entry.head;
			heads.clear();
		}

		std::list<Entry> heads;
	};

	// Made on first use and never destroyed (the comm window empties it).
	CommHeadCache& HeadCache()
	{
		static CommHeadCache* cache = new CommHeadCache;
		return *cache;
	}

	EngineCharacter* CommHeadCache::add(const Costume& costume)
	{
		for (Entry& cached : heads)
		{
			if (Costume_is_equal(cached.costume, costume))
			{
				cached.refs++;
				return cached.head;
			}
		}
		Entry entry;
		entry.costume = costume;
		entry.head = new EngineCharacter;
		if (!entry.head->create(costume))
		{
			delete entry.head;
			entry.head = nullptr;
		}
		entry.refs = 1;
		heads.push_back(entry);
		return entry.head;
	}

	// What a speaker shows: a frame model (HUD.ini's corner) drawn at the four
	// corners of a window that flies out of the comm button, and the static
	// over the window.
	struct CommView
	{
		CommView()
		{
			reset();
		}

		~CommView()
		{
			if (object.is_valid())
				object.release();
		}

		// Closed, at HUD.ini's defaults.
		void reset()
		{
			shown = false;
			btnPos = Vector(0.0f, 0.0f, -2.0f);
			winPos = Vector(0.3f, 0.3f, -1.0f);
			opening = false;
			closing = false;
			progress = 0.0f;
			rect.left = 0;
			rect.top = 0;
			showStatic = true;
			flyTime = 0.5f;
			winWidth = 0.2f;
			winHeight = 0.2f;
			rect.right = 1;
			rect.bottom = 1;
		}

		// The opening or closing asked for done at once.
		void finish()
		{
			if (opening)
			{
				progress = 1.0f;
				opening = false;
				shown = true;
			}
			else if (closing)
			{
				progress = 0.0f;
				closing = false;
				shown = false;
			}
		}

		void open()
		{
			opening = true;
			closing = false;
			shown = true;
		}

		// Closing asked for (false: not shown, or closing already).
		bool close()
		{
			if (!shown || closing)
				return false;
			opening = false;
			closing = true;
			return true;
		}

		bool is_open() const
		{
			return shown && !closing;
		}

		// A value of HUD.ini's [Receiver] that is the view's (false: not one).
		bool read(INI_Reader& ini);

		// The corners and the static's rectangle laid out through the camera.
		void layout(EngineCamera* camera);

		void draw();

		bool shown;						// the comm window shows it
		RECT rect;						// where the static is drawn (screen)
		Vector winPos;					// win_pos
		Vector btnPos;					// btn_pos
		float winWidth;					// win_size
		float winHeight;
		float progress;					// how far it is open (0 - 1)
		float flyTime;					// fly_time (not used)
		bool opening;
		bool closing;
		bool showStatic;				// static
		Object3D object;				// corner: the frame's model
		Transform corners[4];
	};

	// A voice line of a message.
	struct CommLine
	{
		unsigned int id;
		Archetype::ISound* sound;
		bool loaded;					// a reference held on the sound (never set)
		Sound::Source* instance;
	};

	// The source stopped and let go of.
	void ReleaseSource(Sound::Source*& source)
	{
		if (source != nullptr)
		{
			source->stop();
			source->Release();
			source = nullptr;
		}
	}

	// The voice of a speaker: the object talking, its lines and the music's
	// ducking.
	struct CommVoice
	{
		CommVoice()
		{
			reset();
		}

		~CommVoice()
		{
			stop();
		}

		// No object, the state back to the start.
		void reset();

		// The lines stopped and let go of.
		void clear_lines();

		// Silenced: the lines and the static stopped, the ducking given back,
		// reset.
		void stop();

		// A line played (not played: the speaker waits three seconds).
		void play_line(CommLine& line);

		// The pan of the voice from where it is seen (x across, y ahead, z up):
		// none while it is too far above or below, or too close.
		float get_pan(float x, float y, float z);

		// It waits for an object, which is gone (after stop: true, as there is
		// none).
		bool object_lost()
		{
			return waitsForObject && object.get() == nullptr;
		}

		// The line playing panned and set to the volume, the next one played
		// when it is over (all over, or the object lost: stopped).
		void update_voice(float dt);

		// A message to speak: its lines (in the type's order) from the voice
		// profile, the sender watched, the first line played, the music ducked
		// and the comm static played as asked. The sender, the receiver and
		// the last line handed back.
		void play(const RadioMessage& message, bool playStatic, bool duck, bool pan, unsigned int& sender,
			unsigned int& receiver, unsigned int& lastLine);

		Watcher<CSimple> object;		// the sender
		bool waitsForObject;			// a sender was named
		Sound::Source* staticSource;	// the comm static
		float silentTime;				// a line that did not play: the time left before it stops
		bool ducking;					// holding commDucking
		bool streamed;					// the lines streamed
		float volume;					// the message's (dB)
		float level;					// the ducking's level (the others' speaker)
		bool panned;					// the lines panned from where the camera sees the sender
		std::vector<CommLine> lines;
		size_t current = 0;				// the line playing
	};

	struct HUD_Receiver;

	// A speaker of the comm window: its voice and what the window shows of it.
	struct CommSpeaker : public CommVoice
	{
		CommSpeaker()
		{
			head = nullptr;
			noHead = false;
			nameIds = 0;
			silence = 0.0f;
			speaking = false;
			sender = 0;
			receiver = 0;
			lastLine = 0;
			window = nullptr;
		}

		~CommSpeaker()
		{
			release();
		}

		// Let go of: the text window destroyed, the voice stopped, no head.
		void release();

		// A message played without the face.
		void play_voice(const RadioMessage& message, bool pan)
		{
			release();
			speak(message, false, false, pan);
		}

		// The face shown for a message from the object: the view opening, the
		// costume's head (USE_DYNAMIC_COMM_HEAD) turned by the speaker's
		// rotation at the offset of the costume's gender with the voice's
		// scripts running, and the text window with the pilot's name, the
		// ship's group (or the object's name) and the message's name.
		void show_face(CEqObj* from, const Costume& costume, unsigned int name, VoiceProfile* profile, Win3D* parent);

		// The voice this frame; true once the speaker is done: its view closed,
		// its voice over and the radio silence after it too (the server told).
		bool update_message(float dt);

		// The view opened or closed as asked, laid out, its pane handed to the
		// camera; the head moved on; the view closed once the voice is over.
		void update(float dt, EngineCamera* camera);

		// The message cut off: the view closing, the server told, silenced.
		void cut_off();

		// The frame around the view; the head in its pane.
		void draw_frame();
		void draw_head(ICamera* camera, EngineLight* light, IRP_TEXTUREHANDLE texture);

		// The view closing, the head and the text window let go of.
		void close_view()
		{
			if (view.close())
			{
				head = nullptr;
				if (window != nullptr)
					window->hide();
			}
		}

		// A message spoken, its radio silence kept.
		void speak(const RadioMessage& message, bool playStatic, bool duck, bool pan)
		{
			play(message, playStatic, duck, pan, sender, receiver, lastLine);
			silence = message.radioSilence;
		}

		CommView view;
		EngineCharacter* head;			// the head cache's
		bool noHead;					// shown without a head (USE_DYNAMIC_COMM_HEAD off): the low-end button
		Matrix rotate;					// speaker_rotate
		Vector maleOffset;				// male_speaker_offset
		Vector femaleOffset;			// female_speaker_offset
		unsigned int nameIds;			// the message's name
		float silence;					// the message's radio silence, counted down once it is over
		Win3D* window;					// the text window
		bool speaking;					// the server is told when it ends
		unsigned int sender;			// the message's (play fills these three)
		unsigned int receiver;
		unsigned int lastLine;
	};

	// An inbox of the comm window and the speaker it plays on.
	struct CommChannel
	{
		RadioInbox* inbox = nullptr;
		CommSpeaker* speaker = nullptr;
		int priority = 0;				// the message playing's
		bool playing = false;
		bool waiting = false;			// the next message waits for it (its priority above COMM_CONFLICT_PRIORITY_CUTOFF)
	};

	// The comm window.
	struct HUD_Receiver : public Win3D, public HUDItem
	{
		HUD_Receiver(INI_Reader& ini);
		~HUD_Receiver() override;

		// HUDItem: kept; the inboxes emptied.
		bool keep() override;

		// Win3D: the speakers and the channels each frame (also while not
		// active); the player's speaker's view, head and static drawn.
		void update() override;
		void update_disabled() override
		{
			update();
		}
		void draw() override;

		// The highest priority of the message's lines (-100: no voice, no
		// line).
		int get_priority(const RadioMessage& message);

		// The server told (single player) that the message is done, with its
		// result.
		void complete(const RadioMessage& message);

		// The message played on the channel.
		void play(CommChannel& channel, RadioMessage& message);

		// The message's volume by the sender's distance (false: it is
		// dropped).
		bool set_volume(RadioMessage& message);

		// The channel this frame: its speaker's voice, the next message
		// played, dropped or kept waiting.
		void update_channel(CommChannel& channel, float dt);

		CommSpeaker speakerPlayer;		// the player's (it shows the face)
		CommSpeaker speakerOther;		// the others'
		CommChannel player;
		CommChannel other;
		TextureRef backdrop;			// backdrop: behind the head
		Matrix rotate;					// speaker_rotate (Euler angles)
		Vector maleOffset;				// male_speaker_offset
		Vector femaleOffset;			// female_speaker_offset
		GameCamera camera;				// the heads' camera
		EngineLight* light;				// the heads' light
		Win3D* lowEndButton;			// shown while the view shows without a head
	};

	HUDFACTORY<HUD_Receiver> factory("Receiver");

	// The comm window (nullptr: none).
	HUD_Receiver* receiver = nullptr;

	// A string resource (empty: none).
	void LoadText(unsigned int ids, wchar_t* text)
	{
		if (!LoadResourceString(resourceModule, ids, text, 256))
			text[0] = 0;
	}

	// No part, no accessory.
	bool IsEmpty(const Costume& costume)
	{
		return costume.head == 0 && costume.body == 0 && costume.leftHand == 0 && costume.rightHand == 0 &&
			costume.accessories == 0;
	}

	// The comm static over a rectangle of the screen: HUD.ini's static_txm
	// ("static" until one is loaded), blended as static_blend says (none
	// else), at a random offset.
	void DrawStatic(const RECT& rect)
	{
		if (!staticTexture.texture)
			staticTexture.load("static");
		glOrthoScreen();
		glBindTexture(staticTexture.get_rp_handle(0));
		glDisable(GL_DEPTH_TEST);
		glDisable(GL_CULL_FACE);
		glEnable(GL_BLEND);
		glColor3ub(STATIC_INTENSITY, STATIC_INTENSITY, STATIC_INTENSITY);
		switch (staticBlend)
		{
			case 1:
				glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_INVSRCALPHA);
				break;

			case 2:
				glBlendFunc(D3DBLEND_SRCALPHA, D3DBLEND_ONE);
				break;

			case 3:
				glBlendFunc(D3DBLEND_SRCCOLOR, D3DBLEND_INVSRCALPHA);
				break;

			case 4:
				glBlendFunc(D3DBLEND_SRCCOLOR, D3DBLEND_ONE);
				break;

			case 5:
				glBlendFunc(D3DBLEND_ONE, D3DBLEND_INVSRCALPHA);
				break;

			case 6:
				glColor3ub(0x80, 0x80, 0x80);
				glBlendFunc(D3DBLEND_ONE, D3DBLEND_ONE);
				break;

			case 7:
				glDisable(GL_BLEND);
				glBlendFunc(D3DBLEND_SRCCOLOR, D3DBLEND_INVSRCCOLOR);
				break;

			default:
				return;
		}
		int r = rand();
		float u = (r & 0xFF) * (1.0f / 256.0f);
		float v = ((r >> 4) & 0xFC) * (1.0f / 256.0f);
		float left = static_cast<float>(rect.left);
		float top = static_cast<float>(rect.top);
		float right = static_cast<float>(rect.right);
		float bottom = static_cast<float>(rect.bottom);
		glBegin(GL_QUADS);
		glTexCoord2f(u, v);
		glVertex3f(left, top, 0.0f);
		glTexCoord2f(u + 1.0f, v);
		glVertex3f(right, top, 0.0f);
		glTexCoord2f(u + 1.0f, v + 1.0f);
		glVertex3f(right, bottom, 0.0f);
		glTexCoord2f(u, v + 1.0f);
		glVertex3f(left, bottom, 0.0f);
		glEnd();
	}
}

RadioInbox radioInboxPlayer;
RadioInbox radioInboxOther;

TextureRef staticTexture;
int staticBlend = 2;

// ---- The view ---------------------------------------------------------------

bool CommView::read(INI_Reader& ini)
{
	if (ini.is_value("corner"))
	{
		object.load(ini.get_value_string(), nullptr, false);
		object.set_color(colorLightBlue);
		return true;
	}
	if (ini.is_value("btn_pos"))
	{
		btnPos = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		return true;
	}
	if (ini.is_value("win_pos"))
	{
		winPos = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		return true;
	}
	if (ini.is_value("win_size"))
	{
		winWidth = ini.get_value_float(0);
		winHeight = ini.get_value_float(1);
		return true;
	}
	if (ini.is_value("fly_time"))
	{
		flyTime = ini.get_value_float(0);
		return true;
	}
	if (ini.is_value("static"))
	{
		showStatic = ini.get_value_float(0) != 0.0f;
		return true;
	}
	return false;
}

void CommView::layout(EngineCamera* camera)
{
	// On its way from the button to the window (there at 40 % of the
	// progress), its size growing with the progress.
	float along = progress * 2.5f;
	if (along < 0.0f)
		along = 0.0f;
	else if (along > 1.0f)
		along = 1.0f;
	float size = progress;
	if (size < 0.0f)
		size = 0.0f;
	else if (size > 1.0f)
		size = 1.0f;
	Vector position = btnPos + (winPos - btnPos) * along;
	float width = size * winWidth * 0.5f;
	float height = size * winHeight * 0.5f;

	// The model turned about y, x and both for the other corners.
	Transform transform;
	transform.translation = position + Vector(-width, height, 0.0f);
	corners[0] = transform;
	transform.set_orientation(EulerMatrix(Vector(0.0f, 180.0f, 0.0f)));
	transform.translation = position + Vector(width, height, 0.0f);
	corners[1] = transform;
	transform.set_orientation(EulerMatrix(Vector(180.0f, 0.0f, 0.0f)));
	transform.translation = position + Vector(-width, -height, 0.0f);
	corners[2] = transform;
	transform.set_orientation(EulerMatrix(Vector(180.0f, 180.0f, 0.0f)));
	transform.translation = position + Vector(width, -height, 0.0f);
	corners[3] = transform;

	Vector topLeft;
	Vector bottomRight;
	camera->vector_to_screen(topLeft, corners[0].translation);
	camera->vector_to_screen(bottomRight, corners[3].translation);
	rect.left = static_cast<int>(topLeft.x);
	rect.top = static_cast<int>(topLeft.y);
	rect.right = static_cast<int>(bottomRight.x);
	rect.bottom = static_cast<int>(bottomRight.y);
}

void CommView::draw()
{
	EngineLight::disable_all();
	RGB white = { 255, 255, 255 };
	EngineLight::set_ambient(white);
	if (object.is_valid())
	{
		glCamera(&interfaceCamera);
		for (int i = 0; i < 4; i++)
		{
			object.set_transform(corners[i]);
			object.ObjectHandle::draw(&interfaceCamera, RF_DONT_CULL_FRUSTUM);
		}
	}
}

// ---- The voice --------------------------------------------------------------

void CommVoice::reset()
{
	object = nullptr;
	waitsForObject = true;
	staticSource = nullptr;
	silentTime = 0.0f;
	ducking = false;
	streamed = false;
	volume = 0.0f;
	level = 0.0f;
	panned = true;
}

void CommVoice::clear_lines()
{
	for (CommLine& line : lines)
	{
		if (line.sound != nullptr && line.loaded)
		{
			line.sound->Release();
			line.loaded = false;
		}
		ReleaseSource(line.instance);
	}
	lines.clear();
}

void CommVoice::stop()
{
	ReleaseSource(staticSource);
	clear_lines();
	if (ducking)
	{
		Sound_DuckEnd();
		commDucking.release();
		ducking = false;
	}
	reset();
}

void CommVoice::play_line(CommLine& line)
{
	SoundParams params;
	params.streamed = streamed;
	params.volume = volume + level;
	if (Sound_Play(line.sound, &params, &line.instance, false))
	{
		line.instance->type = SOUND_VOICE;
		line.instance->set_volume(volume + level);
	}
	else
		silentTime = 3.0f;
}

float CommVoice::get_pan(float x, float y, float z)
{
	float distance = sqrtf(x * x + y * y);
	if (distance < fabsf(z * (PI / 18.0f)))
		return 0.0f;
	if (distance <= 0.1)
		return 0.0f;
	float scale = 1.0f / distance;
	x *= scale;
	y *= scale;
	if (y < 0.0)
		y = -y;
	float range = static_cast<float>(spaceflightDialoguePanRange * (1.0 / 180.0));
	float angle = static_cast<float>(atan2(-x, y)) * range;
	float s = static_cast<float>(-sin(angle));
	float c = static_cast<float>(cos(angle));
	float factor = spaceflightDialoguePanFactor;
	float minimum = static_cast<float>(factor * 0.01);
	if (c < minimum)
		c = minimum;
	return static_cast<float>(factor * s * 100.0 / c);
}

void CommVoice::update_voice(float dt)
{
	if (object_lost() || lines.empty())
	{
		stop();
		return;
	}

	// Panned from where the camera sees the sender (not under a script
	// camera).
	CommLine& line = lines[current];
	float pan = 0.0f;
	if (!Space_IsScriptCameraSet() && panned)
	{
		ICamera* camera = GetCurrentCamera();
		if (object.get() != nullptr && camera != nullptr)
		{
			Vector offset = object.get()->get_position() - camera->get_position();
			const Matrix& orientation = camera->get_orientation();
			float x = dot_product(offset, orientation.get_i());
			float y = -dot_product(offset, orientation.get_j());
			float z = dot_product(offset, orientation.get_k());
			pan = get_pan(x, y, z);
		}
	}
	if (line.instance != nullptr)
	{
		line.instance->set_pan(pan);
		line.instance->set_volume(level + volume);
	}

	if (line.instance != nullptr && line.instance->is_finished())
	{
		if (++current == lines.size())
			stop();
		else
			play_line(lines[current]);
	}
	else if (silentTime > 0.0f)
	{
		silentTime -= dt;
		if (silentTime < 0.0f)
			stop();
	}
}

void CommVoice::play(const RadioMessage& message, bool playStatic, bool duck, bool pan, unsigned int& sender,
	unsigned int& receiver, unsigned int& lastLine)
{
	streamed = false;
	sender = 0;
	receiver = 0;
	lastLine = 0;
	volume = message.volume;
	panned = pan;
	VoiceProfile* profile = Voice_Find(message.voice);
	clear_lines();

	// The order of the lines: the message type's string resource ("1, 3, 2"),
	// else the message's own.
	int order[16];
	int count = 0;
	if (message.type != 0)
	{
		wchar_t text[256];
		if (LoadResourceString(resourceModule, message.type, text, 256))
		{
			wchar_t* p = text;
			while (count < 16)
			{
				while (*p == L' ' || *p == L'\t' || *p == L',')
					p++;
				wchar_t* end;
				long index = wcstol(p, &end, 10);
				if (end <= p)
					break;
				order[count++] = index;
				p = end;
			}
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Error loading resource string %d\n",
				__FILE__, __LINE__, message.type);
		}
	}
	else
	{
		if (message.lineCount > 1)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: No permutation for comm, playing %d messages in order\n", __FILE__, __LINE__,
				message.lineCount);
		}
		for (int i = 0; i < message.lineCount; i++)
			order[i] = i;
		count = message.lineCount;
	}

	unsigned int last = 0;
	for (int i = 0; i < message.lineCount; i++)
	{
		if (i >= count)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: Comm message index %d is >= permutation size %d, skipping message part\n",
				__FILE__, __LINE__, i, count);
			continue;
		}
		int index = order[i];
		if (index < 0 || index >= message.lineCount)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: Ignoring comm sequence permutation index %d which is >= message count %d\n",
				__FILE__, __LINE__, index, message.lineCount);
			continue;
		}
		unsigned int id = message.lines[index];
		Archetype::ISound* sound = profile->find_line(id);
		if (sound == nullptr)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: invalid MSG id (%u) for voice profile (%s)\n", __FILE__, __LINE__, id,
				profile->get_name());
			continue;
		}
		CommLine line;
		line.id = id;
		line.sound = sound;
		line.instance = nullptr;
		line.loaded = false;
		lines.push_back(line);
		last = id;
	}

	if (lines.empty())
		return;

	sender = message.sender;
	receiver = message.receiver;
	lastLine = last;
	if (message.sender != 0)
	{
		object = CEqObj::cast(ObjDB_FindByID(message.sender, OBJDB_ANY));
		waitsForObject = true;
	}
	else
	{
		object = nullptr;
		waitsForObject = false;
	}
	silentTime = 0.0f;
	current = 0;
	play_line(lines[current]);
	if (duck)
	{
		Sound_DuckBegin();
		commDucking.hold();
		ducking = true;
	}
	if (playStatic)
	{
		Archetype::ISound* sound = SoundArch_Find(ID_String("comm_static_1"));
		if (Sound_Play(sound, nullptr, &staticSource, false))
			staticSource->type = SOUND_VOICE;
	}
}

// ---- The speaker ------------------------------------------------------------

void CommSpeaker::release()
{
	if (window != nullptr)
	{
		Win3D_Destroy(window);
		window = nullptr;
	}
	stop();
	head = nullptr;
	noHead = false;
	speaking = false;
	sender = 0;
	receiver = 0;
	lastLine = 0;
}

void CommSpeaker::show_face(CEqObj* from, const Costume& costume, unsigned int name, VoiceProfile* profile,
	Win3D* parent)
{
	release();
	object = from;
	nameIds = name;
	view.open();
	if (PerfOptions::GetEnumOption(PerfOptions::USE_DYNAMIC_COMM_HEAD) > 0.0f)
	{
		head = HeadCache().add(costume);
		noHead = false;
		if (head != nullptr)
		{
			Transform transform;
			transform.set_orientation(rotate);
			int gender = GetCostumeDescriptions()->get_costume_gender(costume);
			if (gender == 1)
				transform.translation = maleOffset;
			else if (gender == 2)
				transform.translation = femaleOffset;
			else
			{
				GENERAL_WARNING("Invalid gender for comm appearance\n");
				transform.translation = maleOffset;
			}
			head->set_floor_height(transform.translation.y);
			head->set_position(transform.translation);
			head->set_orientation(transform);

			// The scripts run a tenth of a second, then start again with a
			// transition.
			const std::list<std::string>* scripts = profile->get_scripts();
			for (const std::string& script : *scripts)
				head->play(script.c_str(), 0.0f, 0.0f, 1.0f, 0);
			head->advance(0.1f);
			head->stop();
			for (const std::string& script : *scripts)
				head->play(script.c_str(), 0.0f, 0.3f, 1.0f, 2);
		}
	}
	else
	{
		head = nullptr;
		noHead = true;
	}

	if (window == nullptr)
		window = Win3D_CreateWindow("CommText", "TextControl", parent, 0);
	if (window == nullptr)
		return;

	window->show();
	TextControl* control = static_cast<TextControl*>(window);
	control->init("Normal", Vector(-0.51f, 0.229f, -1.0f), nullptr, 0.129f, 0.06f, 1.0f, 0, 1, 0, true);
	control->get_block()->set_wrap(true);
	control->handle_message(WIN_SET_COLOR, reinterpret_cast<uintptr_t>(&colorLightBlueAlpha), 1);

	// The pilot's name, the ship's group or else the object's name, then the
	// message's name (two lines at most before it).
	wchar_t* text = NeuroNet_Text();
	text[0] = 0;
	int count = 0;
	CSimple* simple = object.get();
	if (simple != nullptr)
	{
		WString pilot;
		if (Ship_GetPilotName(simple, pilot))
		{
			wcscat(text, pilot.str);
			count++;
		}
		CShip* ship = CShip::cast(simple);
		if (ship != nullptr)
		{
			unsigned int group = ship->get_group_name();
			if (group != 0)
			{
				wchar_t buffer[256];
				LoadText(group, buffer);
				if (count > 0)
					wcscat(text, L"\n");
				wcscat(text, buffer);
				count++;
			}
		}
		if (count == 0)
		{
			unsigned int ids = Ship_GetObjectName(simple);
			if (ids != 0)
			{
				wchar_t buffer[256];
				LoadText(ids, buffer);
				wcscat(text, buffer);
				count++;
			}
		}
	}
	if (nameIds != 0 && count < 2)
	{
		if (count > 0)
			wcscat(text, L"\n");
		wchar_t buffer[256];
		LoadText(nameIds, buffer);
		wcscat(text, buffer);
		count++;
	}
	if (count > 0)
		control->set_text(text);
}

bool CommSpeaker::update_message(float dt)
{
	update_voice(dt);

	bool active = view.is_open();
	if (!object_lost())
		active = true;
	else if (!active)
	{
		if (silence > 0.0f)
			silence -= dt;
		active = silence > 0.0f;
	}

	if (speaking)
	{
		if (!active)
		{
			speaking = false;
			if (SinglePlayer())
				g_pServer->CommComplete(sender, receiver, lastLine, COMM_SAID);
		}
	}
	else if (active)
		speaking = true;
	return !active;
}

void CommSpeaker::update(float dt, EngineCamera* camera)
{
	if (!view.shown)
		return;
	view.finish();
	view.layout(&interfaceCamera);
	ViewRect pane = HUD_GetScreenRect(view.corners[0].translation, view.corners[3].translation);
	camera->set_pane(pane, true);
	if (!view.shown)
		return;

	if (head != nullptr)
		head->advance(dt);
	if (object_lost())
		close_view();
}

void CommSpeaker::cut_off()
{
	close_view();
	if (SinglePlayer())
		g_pServer->CommComplete(sender, receiver, lastLine, COMM_CUT_OFF);
	stop();
}

void CommSpeaker::draw_frame()
{
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_FOG);
	glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
	glCamera(&interfaceCamera);
	EngineLight::disable_all();
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
	DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
	Transform world(Vector(0.0f, 0.0f, 0.0f));
	glWorldTransform(nullptr, world);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_CULL_FACE);
	glDisable(GL_TEXTURE_2D);
	glEnable(GL_BLEND);
	glBlendFunc(D3DBLEND_ONE, D3DBLEND_ZERO);
	glBegin(GL_LINES);
	glColor4ubv(&colorLightBlueAlpha.r);
	Vector topLeft = view.winPos + Vector(-0.105f, 0.105f, 0.0f);
	Vector topRight = topLeft;
	topRight.x += FRAME_SIZE;
	Vector bottomLeft = topLeft;
	bottomLeft.y -= FRAME_SIZE;
	Vector bottomRight = topLeft;
	bottomRight.x += FRAME_SIZE;
	bottomRight.y -= FRAME_SIZE;
	glVertex3fv(topLeft);
	glVertex3fv(topRight);
	glVertex3fv(topRight);
	glVertex3fv(bottomRight);
	glVertex3fv(bottomRight);
	glVertex3fv(bottomLeft);
	glVertex3fv(bottomLeft);
	glVertex3fv(topLeft);
	glEnd();
}

void CommSpeaker::draw_head(ICamera* camera, EngineLight* light, IRP_TEXTUREHANDLE texture)
{
	// The backdrop, bluish grey, on a quad behind the head.
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_BLEND);
	glCamera(camera);
	glViewportCamera(camera, __FILE__, __LINE__);
	glDisable(GL_BLEND);
	glBindTexture(texture);
	glColor3ub(0x80, 0x80, 0xC8);
	glBegin(GL_QUADS);
	glTexCoord2f(0.0f, 0.0f);
	glVertex3f(-3.0f, 3.0f, BACKDROP_DEPTH);
	glTexCoord2f(BACKDROP_U, 0.0f);
	glVertex3f(3.0f, 3.0f, BACKDROP_DEPTH);
	glTexCoord2f(BACKDROP_U, BACKDROP_V);
	glVertex3f(3.0f, -3.0f, BACKDROP_DEPTH);
	glTexCoord2f(0.0f, BACKDROP_V);
	glVertex3f(-3.0f, -3.0f, BACKDROP_DEPTH);
	glEnd();

	// A dim ambient light (full without the lighting option) and the light.
	RGB dim = { 20, 20, 20 };
	EngineLight::set_ambient(dim);
	EngineLight::update_all(&light, 1, camera, nullptr);
	if (!GetConfigOption(CONFIG_LIGHTING))
	{
		RGB full = { 255, 255, 255 };
		EngineLight::set_ambient(full);
	}
	glEnable(GL_CULL_FACE);
	glEnable(GL_DEPTH_TEST);
	glDepthFunc(D3DCMP_LESSEQUAL);
	glDepthMask(1);
	if (head != nullptr && head->deformable != nullptr)
	{
		int meshIndex[5] = {};
		DALib::Deform->update(head->deformable, 0.0f, meshIndex);
		vis_state vis;
		DALib::Deform->render(head->deformable, camera, meshIndex, nullptr, vis, 0);
		DALib::MaterialBatcher->flush(TRUE);
	}
	EngineLight::disable_all();
}

// ---- The comm window --------------------------------------------------------

HUD_Receiver::HUD_Receiver(INI_Reader& ini)
{
	Win3D::setup(nullptr, 0);
	HUDItem::name = "RadioReceiver";
	light = nullptr;
	camera.set_clip(1.4f, 50.0f);
	while (ini.read_value())
	{
		if (speakerPlayer.view.read(ini))
			continue;
		if (ini.is_value("speaker_offset"))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: speaker_offset is obsolete in hud ini file %s, use male_speaker_offset or "
				"female_speaker_offset instead\n", __FILE__, __LINE__, ini.get_file_name());
		}
		else if (ini.is_value("male_speaker_offset"))
			maleOffset = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		else if (ini.is_value("female_speaker_offset"))
			femaleOffset = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		else if (ini.is_value("speaker_rotate"))
			rotate = EulerMatrix(Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2)));
		else if (ini.is_value("video_fovx"))
			camera.set_fovx(ini.get_value_float(0));
		else if (ini.is_value("backdrop"))
			backdrop.load(ini.get_value_string());
	}

	// The heads' light: grey, a point at (0.23, 0.31, -0.92).
	light = new EngineLight(EngineLight::INVALID);
	light->set_type(EngineLight::POINT, false);
	light->set_position(Vector(0.23f, 0.31f, -0.92f));
	RGB grey = { 128, 128, 128 };
	light->set_color(grey);
	light->set_falloff(1e9f);
	if (!light->enable())
	{
		delete light;
		light = nullptr;
	}

	// As shipped, the player's speaker's window position is fixed here,
	// whatever HUD.ini's win_pos says.
	speakerPlayer.rotate = rotate;
	speakerPlayer.maleOffset = maleOffset;
	speakerPlayer.femaleOffset = femaleOffset;
	speakerPlayer.view.winPos = Vector(-1.068f, 0.65f, -2.392f);
	player.inbox = &radioInboxPlayer;
	player.speaker = &speakerPlayer;
	other.inbox = &radioInboxOther;
	other.speaker = &speakerOther;
	commDucking.reset();
	receiver = this;

	lowEndButton = Win3D_CreateWindow("LowEndCommButton", "ButtonControl", this, 0);
	if (lowEndButton != nullptr)
	{
		static_cast<ButtonControl*>(lowEndButton)->init("interface\\HUD\\HUD_genericcomm.3db", nullptr, nullptr,
			nullptr, Vector(-0.1617f, 0.0986f, -0.362f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false,
			false, 0, 0, 0);
		lowEndButton->hide();
	}
}

HUD_Receiver::~HUD_Receiver()
{
	Win3D_Destroy(lowEndButton);
	backdrop.release();
	delete light;
	light = nullptr;
	HeadCache().clear();
	receiver = nullptr;
}

bool HUD_Receiver::keep()
{
	radioInboxPlayer.count = 0;
	radioInboxOther.count = 0;
	return true;
}

void HUD_Receiver::update()
{
	// The low-end button stands in for the head.
	if (lowEndButton != nullptr)
	{
		if (speakerPlayer.view.shown &&
			(!(PerfOptions::GetEnumOption(PerfOptions::USE_DYNAMIC_COMM_HEAD) > 0.0f) || speakerPlayer.noHead))
			lowEndButton->show();
		else
			lowEndButton->hide();
	}

	if (Timing_IsGameSuspended())
		return;
	Win3D::update();
	float dt = static_cast<float>(Timing_GetDelta());
	update_channel(player, dt);
	update_channel(other, dt);
	float level = commDucking.fade(dt);
	if (other.speaker != nullptr)
		other.speaker->level = level;
	speakerPlayer.update(dt, &camera);
}

void HUD_Receiver::draw()
{
	if (Letterbox_IsOn() || NavMap_IsOpen() || Win3D_Find("NN_Trade") != nullptr)
		return;

	IRP_TEXTUREHANDLE texture = backdrop.get_rp_handle(0);
	CommView& view = speakerPlayer.view;
	if (view.shown)
	{
		speakerPlayer.draw_frame();
		if (PerfOptions::GetEnumOption(PerfOptions::USE_DYNAMIC_COMM_HEAD) > 0.0f)
		{
			if (speakerPlayer.head != nullptr && speakerPlayer.head->deformable != nullptr)
			{
				speakerPlayer.draw_head(&camera, light, texture);
				glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
			}
			glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
			view.draw();
			glOrthoScreen();
			glDisable(GL_CULL_FACE);
			if (view.showStatic)
				DrawStatic(view.rect);
		}
		glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
		glCamera(&interfaceCamera);
	}
	Win3D::draw();
}

int HUD_Receiver::get_priority(const RadioMessage& message)
{
	int highest = -100;
	VoiceProfile* profile = Voice_Find(message.voice);
	if (profile != nullptr)
	{
		for (int i = 0; i < message.lineCount; i++)
		{
			Archetype::ISound* sound = profile->find_line(message.lines[i]);
			if (sound != nullptr && sound->get_priority() > highest)
				highest = sound->get_priority();
		}
	}
	return highest;
}

void HUD_Receiver::complete(const RadioMessage& message)
{
	if (SinglePlayer())
	{
		g_pServer->CommComplete(message.sender, message.receiver, message.lines[message.lineCount - 1],
			static_cast<CommResult>(message.result));
	}
}

bool HUD_Receiver::set_volume(RadioMessage& message)
{
	message.volume = 0.0f;
	if (target.get() == nullptr || message.sender == 0)
		return true;

	CEqObj* object = CEqObj::cast(ObjDB_FindByID(message.sender, OBJDB_ANY));
	if (object == nullptr)
		return false;
	if (message.from_player())
		return true;

	// The distance from the edge of the sender's bounding sphere to the ship
	// watched.
	float distance = (object->get_position() - target.get()->get_position()).magnitude() - object->get_radius();
	if (message.to_player())
	{
		// To the player: attenuated only beyond COMM_PLAYER_FAR_DIST.
		if (COMM_PLAYER_FAR_DIST > distance)
			message.volume = 0.0f;
		else
			message.volume = COMM_PLAYER_FAR_DIST_ATTEN;
		return true;
	}

	// Between others: chatter or walla, from their start attenuation up close
	// to the far one at the most distance, dropped beyond it.
	float maxDistance;
	float startAtten;
	float maxDistanceAtten;
	if (get_priority(message) > WALLA_PRIORITY_CUTOFF)
	{
		maxDistance = CHATTER_MAX_DIST;
		startAtten = CHATTER_START_ATTEN;
		maxDistanceAtten = CHATTER_MAX_DIST_ATTEN;
	}
	else
	{
		maxDistance = WALLA_MAX_DIST;
		startAtten = WALLA_START_ATTEN;
		maxDistanceAtten = WALLA_MAX_DIST_ATTEN;
	}
	if (distance <= 0.0f)
		message.volume = startAtten;
	else if (distance > maxDistance)
		return false;
	else
		message.volume = (maxDistanceAtten - startAtten) * (distance / maxDistance) + startAtten;
	return true;
}

void HUD_Receiver::play(CommChannel& channel, RadioMessage& message)
{
	VoiceProfile* profile = Voice_Find(message.voice);
	if (profile == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: invalid VOICE id (%u) attempted to speak\n",
			__FILE__, __LINE__, message.voice);
		return;
	}

	if (!set_volume(message))
	{
		message.result = COMM_CUT_OFF;
		complete(message);
		return;
	}

	channel.priority = get_priority(message);
	channel.playing = true;
	bool toPlayer = message.to_player();
	bool fromPlayer = message.from_player();
	if (!toPlayer && !fromPlayer)
	{
		// Between others: the voice alone.
		channel.speaker->play_voice(message, true);
		return;
	}

	// To the player from a ship with a costume: the face, the music ducked.
	bool letterbox = Letterbox_IsOn();
	if (toPlayer && !fromPlayer && !IsEmpty(message.costume) && !letterbox)
	{
		CommSpeaker* speaker = channel.speaker;
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_COMM_WINDOW);
		CEqObj* from = CEqObj::cast(ObjDB_FindByID(message.sender, OBJDB_ANY));
		speaker->show_face(from, message.costume, message.name, profile, this);
		speaker->speak(message, false, true, false);
	}
	else
		channel.speaker->play_voice(message, !letterbox);
}

void HUD_Receiver::update_channel(CommChannel& channel, float dt)
{
	bool done = channel.speaker->update_message(dt);
	if (done)
	{
		channel.priority = 0;
		channel.playing = false;
	}

	RadioMessage message;
	if (!channel.inbox->peek(message))
		return;

	// A message without a voice behind one playing at a higher priority is
	// dropped; one playing at a negative priority is cut off by a higher one.
	int priority = get_priority(message);
	bool dropped = false;
	if (priority < 0 && channel.playing && priority < channel.priority)
	{
		RadioMessage next;
		channel.inbox->pop(next);
		dropped = true;
		next.result = COMM_CUT_OFF;
		complete(next);
	}
	if (channel.playing && channel.priority < 0 && priority > channel.priority)
		channel.speaker->cut_off();
	if (dropped)
		return;

	if (done)
	{
		channel.inbox->pop(message);
		play(channel, message);
		channel.waiting = false;
	}
	else if (priority > COMM_CONFLICT_PRIORITY_CUTOFF)
		channel.waiting = true;
	else
	{
		RadioMessage next;
		channel.inbox->pop(next);
		next.result = COMM_CUT_OFF;
		complete(next);
	}
}

// ---- The inboxes ------------------------------------------------------------

bool RadioMessage::from_player() const
{
	GameObject* player = Space_GetPlayer();
	return player != nullptr && player->get_id() == sender;
}

bool RadioMessage::to_player() const
{
	GameObject* player = Space_GetPlayer();
	return player != nullptr && player->get_id() == receiver;
}

bool RadioInbox::pop(RadioMessage& message)
{
	if (count == 0)
		return false;
	message = messages[0];
	for (unsigned int i = 1; i < count; i++)
		messages[i - 1] = messages[i];
	count--;
	return true;
}

bool RadioInbox::peek(RadioMessage& message) const
{
	if (count == 0)
		return false;
	message = messages[0];
	return true;
}

// ---- What the other objects use ---------------------------------------------

bool HUD_Comm_IsSpeaker(unsigned int id)
{
	if (receiver == nullptr)
		return false;
	CSimple* object = receiver->speakerOther.object.get();
	if (object != nullptr && object->id == id)
		return true;
	object = receiver->speakerPlayer.object.get();
	return object != nullptr && object->id == id;
}

bool HUD_Comm_IsSpeakerShown()
{
	return receiver != nullptr && receiver->speakerPlayer.view.shown && !Letterbox_IsOn();
}

void HUD_Comm_PreloadHead(const Costume& costume)
{
	if (receiver != nullptr && HeadCache().add(costume) == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to load costume %d/%d\n",
			__FILE__, __LINE__, costume.body, costume.head);
	}
}
