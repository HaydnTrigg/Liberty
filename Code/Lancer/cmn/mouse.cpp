#define DIRECTINPUT_VERSION 0x0800

#include <Core/Immortal.h>
#include <math.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>

#include <list>

#include <windows.h>
#include <dinput.h>

#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>

#include "Config.h"
#include "Main.h"
#include "PerfOptions.h"
#include "Interface/KeyMap.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "cmn/ShapeDB.h"
#include "cmn/Timing.h"
#include "nn/NeuroNet.h"

/*
 * cmn/mouse.cpp
 *
 * The mouse: the cursors of mouse.ini ([Cursor]: nickname, shape - a shape
 * of the cursors' ShapeDB, the same file -, hotspot, blend, color, anim,
 * angle, spin, scale), the one shown (Mouse_SetCursor; "DEFAULT" stands for
 * the name last remembered) and drawn each frame, the DirectInput mouse
 * (its state or buffered data turned into the position, the buttons and the
 * key map's mouse events) and its speed option (mouse_speed).
 */

POINT MousePosition = { 0, 0 };
int mouseWheel = 0;
int mouseButtons = 0;

namespace
{
	// The most cursors mouse.ini can name.
	const unsigned int MAX_CURSORS = 20;

	// DirectInput's buffer of events, items.
	const unsigned int MOUSE_BUFFER_SIZE = 128;

	// The wheel's notches per DirectInput unit.
	const float WHEEL_SCALE = 1.0f / 120.0f;

	// dinput.h's DIMOFS_X / DIMOFS_Y / DIMOFS_Z with the standard offsetof (its
	// FIELD_OFFSET is not a constant expression to MSVC).
	const DWORD MOUSE_OFFSET_X = offsetof(DIMOUSESTATE, lX);
	const DWORD MOUSE_OFFSET_Y = offsetof(DIMOUSESTATE, lY);
	const DWORD MOUSE_OFFSET_Z = offsetof(DIMOUSESTATE, lZ);

	// The wheel's button (its key is KEY_WHEEL).
	const int WHEEL_BUTTON = 8;

	// A second press counts as a double click within this many pixels.
	const int DOUBLE_CLICK_DISTANCE = 4;

	int mouseZ = 0;						// the wheel's position

	float mouseSpeed = 1.0f;			// mouse_speed: 0.25 - 2
	int lastClickX = -777;				// the position of the last button press
	int lastClickY = -777;
	bool mouseEnabled = true;

	// The speed of the mouse: the value clamped to 0 - 1, scaled to 0.25 -
	// 2.
	struct MouseSpeedOption : public PerfOptions::CallbackClass
	{
		MouseSpeedOption() : CallbackClass("mouse_speed")
		{
			ids_name = 1501;
		}

		void apply(float v) override
		{
			float speed = v;
			if (v < 0.0f)
			{
				speed = 0.0f;
			}
			else if (v > 1.0f)
			{
				speed = 1.0f;
			}

			mouseSpeed = speed * 1.75f + 0.25f;
		}
	};

	PerfOptions::Registrar mouseSpeedOption(new MouseSpeedOption);

	// A cursor of mouse.ini.
	struct Cursor
	{
		// The colour, each component clamped to 0 - 255.
		void set_color(int r, int g, int b, int a)
		{
			red = ClampComponent(r);
			green = ClampComponent(g);
			blue = ClampComponent(b);
			alpha = ClampComponent(a);
		}

		// The corners of the cursor's quad at a position (false, with a
		// warning: no shape).
		bool get_corners(float* corners, int x, int y);

		// Each frame: the animation's frame (its shape's name), the shape
		// found, the spin.
		void update(ShapeMap* shapes, float time);

		static unsigned char ClampComponent(int value)
		{
			if (value < 0)
			{
				value = 0;
			}
			else if (value > 255)
			{
				value = 255;
			}

			return static_cast<unsigned char>(value);
		}

		TString<32> name;				// nickname
		Shape* shape = nullptr;			// found by shapeName
		TString<24> shapeName;			// shape
		float hotspotX = 0.0f;			// hotspot
		float hotspotY = 0.0f;
		// color (alpha 255 when 0); glColor4ubv reads the four bytes.
		unsigned char red = 255;
		unsigned char green = 255;
		unsigned char blue = 255;
		unsigned char alpha = 255;
		int blend = 1;					// blend
		float scale = 1.0f;				// scale
		float angle = 0.0f;				// angle
		float spin = 0.0f;				// spin
		unsigned int frames = 0;		// anim's second value: the frames
		unsigned int frame = 0;			// the frame shown
		float fps = 0.0f;				// anim's third value
		TString<32> animName;			// anim's name: a format of the frame (the frames' shape names)
	};

	// A mouse event: the key map's event and the mouse's own.
	struct MouseEvent : public KeyMapState
	{
		MouseEvent() : KeyMapState(), moved(false), button(0)
		{
		}

		// A button's press / release (8: the wheel).
		MouseEvent(int button, bool pressed, bool doubleClick) : KeyMapState(), moved(false), button(button)
		{
			static const int keys[9] =
			{
				KEY_BUTTON0, KEY_BUTTON1, KEY_BUTTON2, KEY_BUTTON3, KEY_BUTTON4, KEY_BUTTON5, KEY_BUTTON6, KEY_BUTTON7, KEY_WHEEL
			};

			if (static_cast<unsigned int>(button) >= 9)
			{
				key = 0;
			}
			else
			{
				key = keys[button];
				down = pressed;
				repeat = false;
				dblclick = doubleClick;
			}
		}

		bool moved;						// a move (no button)
		int button;
	};

	// The screen's move for a DirectInput unit at the mouse's speed.
	float MoveScale()
	{
		return static_cast<float>(screenWidth * 0.00125) * mouseSpeed;
	}

	bool IsButtonDown(int button)
	{
		return (mouseButtons & (1 << button)) != 0;
	}

	// The DirectInput mouse.
	struct MouseDevice
	{
		MouseDevice()
		{
			memset(pressTime, 0, sizeof(pressTime));
		}

		// The events dropped, the device unacquired.
		void unacquire()
		{
			if (device != nullptr)
			{
				device->Unacquire();
			}

			acquired = false;
			exclusive = false;
			events.clear();
		}

		// DirectInput let go.
		void release()
		{
			if (device)
			{
				device->Unacquire();
				device->Release();
				device = nullptr;
			}

			if (input)
			{
				input->Release();
				input = nullptr;
			}
		}

		bool set_buffer_size(unsigned int size);
		bool set_exclusive();
		bool acquire();
		void push_move();
		void push_button(int button, bool pressed, bool doubleClick);
		bool clip(int dx, int dy);
		void press(int button, DWORD time, bool& doubleClick);
		void update_buttons(DWORD time);
		bool read_buffer();
		bool read_state();
		void init(HWND window, bool buffer);
		void set_active(bool on);
		void update();

		// An axis' value to a position: relative - the value less the delta,
		// at the factor; else a move at the factor, the fraction kept.
		void axis(LONG& position, float& fraction, int value, int delta, float factor)
		{
			if (relative)
			{
				value -= delta;
				position = static_cast<LONG>(value * factor);
			}
			else
			{
				const float move = value * factor + fraction;
				const int whole = static_cast<int>(move);
				fraction = move - whole;
				position += whole;
			}
		}

		void axis(int& position, float& fraction, int value, int delta, float factor)
		{
			LONG p = position;
			axis(p, fraction, value, delta, factor);
			position = p;
		}

		std::list<MouseEvent> events;
		IDirectInput8A* input = nullptr;
		IDirectInputDevice8A* device = nullptr;
		bool active = false;
		bool relative = false;			// the state's values are moves from the position
		bool acquired = false;
		bool exclusive = false;			// the cooperative level set
		bool noClip = false;			// leaving the screen is not clipped (full screen)
		bool poll = false;
		bool buffered = false;
		int deltaX = 0;					// the position's distance from the state's
		int deltaY = 0;
		int deltaZ = 0;
		unsigned int bufferSize = 0;
		DIDEVICEOBJECTDATA* buffer = nullptr;
		DIMOUSESTATE2 state = {};
		DWORD doubleClickTime = 0;
		DWORD pressTime[8];				// the time each button was pressed last
		float fractionX = 0.0f;			// the moves' fractions
		float fractionY = 0.0f;
		float fractionZ = 0.0f;
		bool moved = false;
	};

	bool mouseDeviceReady = false;
	bool cursorsLoaded = false;
	Cursor* currentCursor = nullptr;
	bool mouseActive = false;

	TString<32> cursorName;				// the name "DEFAULT" stands for
	unsigned int cursorCount = 0;
	Cursor* cursors[MAX_CURSORS];
	ShapeMap cursorShapes;				// mouse.ini's ShapeDB

	// The DirectInput mouse, made when first asked for.
	MouseDevice& GetMouse()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<MouseDevice> mouseStorage;
		static MouseDevice& mouse = mouseStorage;
		if (!mouseDeviceReady)
		{
			mouseDeviceReady = true;
			mouse.init(mainWindow, true);
		}

		return mouse;
	}

	bool MouseDevice::set_buffer_size(unsigned int size)
	{
		bool done = false;
		if (bufferSize != size)
		{
			unacquire();

			DIPROPDWORD prop;
			prop.diph.dwSize = sizeof(DIPROPDWORD);
			prop.diph.dwHeaderSize = sizeof(DIPROPHEADER);
			prop.diph.dwObj = 0;
			prop.diph.dwHow = DIPH_DEVICE;
			prop.dwData = size;
			if (SUCCEEDED(device->SetProperty(DIPROP_BUFFERSIZE, &prop.diph)))
			{
				done = true;
				bufferSize = size;
				delete[] buffer;
				buffer = nullptr;
				if (bufferSize != 0)
				{
					buffer = new DIDEVICEOBJECTDATA[bufferSize];
				}
			}
		}

		return done;
	}

	bool MouseDevice::set_exclusive()
	{
		if (!exclusive)
		{
			unacquire();
			exclusive = device->SetCooperativeLevel(mainWindow, DISCL_EXCLUSIVE | DISCL_FOREGROUND) >= 0;
		}

		return exclusive;
	}

	// The device acquired while the game's window is in front (the deltas
	// of the state's values); whether it is.
	bool MouseDevice::acquire()
	{
		if (!acquired && GetForegroundWindow() == mainWindow)
		{
			HRESULT result = DIERR_INPUTLOST;
			for (int i = 0; i < 100; i++)
			{
				result = device->Acquire();
				if (result != DIERR_INPUTLOST)
				{
					break;
				}
			}

			acquired = result >= 0;
			if (acquired && relative && device->GetDeviceState(sizeof(state), &state) >= 0)
			{
				deltaX = state.lX - MousePosition.x;
				deltaY = state.lY - MousePosition.y;
				deltaZ = state.lZ - mouseZ;
			}
		}

		return acquired;
	}

	void MouseDevice::push_move()
	{
		MouseEvent event;
		event.moved = true;
		events.push_back(event);
	}

	void MouseDevice::push_button(int button, bool pressed, bool doubleClick)
	{
		events.push_back(MouseEvent(button, pressed, doubleClick));
	}

	// The position kept on the screen (dx / dy: the axes moved); true if it
	// left the screen while not clipped. (As shipped, x is clamped before y
	// is looked at even when x left the screen.)
	bool MouseDevice::clip(int dx, int dy)
	{
		const bool out = !noClip;
		bool left = false;
		if (dx)
		{
			if (MousePosition.x < 0)
			{
				if (out)
				{
					left = true;
				}
				else
				{
					MousePosition.x = 0;
				}
			}
			else if (MousePosition.x >= screenWidth)
			{
				if (out)
				{
					left = true;
				}
				else
				{
					MousePosition.x = screenWidth - 1;
				}
			}
		}

		if (dy)
		{
			if (MousePosition.y < 0)
			{
				if (out)
				{
					return true;
				}

				MousePosition.y = 0;
			}
			else if (MousePosition.y >= screenHeight)
			{
				if (out)
				{
					return true;
				}

				MousePosition.y = screenHeight - 1;
			}
		}

		return left;
	}

	// A button pressed: whether it is a double click - pressed again soon
	// enough, near the last press (the time and the position remembered).
	void MouseDevice::press(int button, DWORD time, bool& doubleClick)
	{
		DWORD elapsed = 0;
		if (time > pressTime[button])
		{
			elapsed = time - pressTime[button];
		}

		const int dx = MousePosition.x - lastClickX;
		const int dy = MousePosition.y - lastClickY;
		lastClickX = MousePosition.x;
		lastClickY = MousePosition.y;

		doubleClick = elapsed < doubleClickTime && abs(dx) <= DOUBLE_CLICK_DISTANCE && abs(dy) <= DOUBLE_CLICK_DISTANCE;

		// A third press does not make another double click.
		if (doubleClick)
		{
			pressTime[button] = time - doubleClickTime;
		}
		else
		{
			pressTime[button] = time;
		}
	}

	// DirectInput's buffered data: the moves, the wheel and the buttons'
	// events; false if it could not be read.
	bool MouseDevice::read_buffer()
	{
		DWORD count = bufferSize;
		const bool ok = device->GetDeviceData(sizeof(DIDEVICEOBJECTDATA), buffer, &count, 0) >= 0;
		if (!ok)
		{
			return ok;
		}

		for (DWORD i = 0; i < count; i++)
		{
			const DIDEVICEOBJECTDATA& data = buffer[i];
			switch (data.dwOfs)
			{
			case DIMOFS_BUTTON0:
			case DIMOFS_BUTTON1:
			case DIMOFS_BUTTON2:
			case DIMOFS_BUTTON3:
			case DIMOFS_BUTTON4:
			case DIMOFS_BUTTON5:
			case DIMOFS_BUTTON6:
			case DIMOFS_BUTTON7:
				{
					const int button = data.dwOfs - DIMOFS_BUTTON0;
					const bool pressed = (data.dwData & 0x80) != 0;
					if (pressed)
					{
						mouseButtons |= 1 << button;
					}
					else
					{
						mouseButtons &= ~(1 << button);
					}

					bool doubleClick = false;
					if (pressed)
					{
						press(button, data.dwTimeStamp, doubleClick);
					}

					push_button(button, pressed, doubleClick);
				}
				break;

			// The moves are taken from the buffer only while the state is
			// not read as well.
			case MOUSE_OFFSET_X:
				if (!buffered)
				{
					axis(MousePosition.x, fractionX, data.dwData, deltaX, MoveScale());
				}
				break;

			case MOUSE_OFFSET_Y:
				if (!buffered)
				{
					axis(MousePosition.y, fractionY, data.dwData, deltaY, MoveScale());
				}
				break;

			case MOUSE_OFFSET_Z:
				if (!buffered)
				{
					axis(mouseZ, fractionZ, data.dwData, deltaZ, WHEEL_SCALE);
				}
				break;
			}
		}

		return ok;
	}

	// The state's buttons: each that changed recorded and its event pushed.
	void MouseDevice::update_buttons(DWORD time)
	{
		for (int button = 0; button < 8; button++)
		{
			const bool pressed = (state.rgbButtons[button] & 0x80) != 0;
			if (pressed == IsButtonDown(button))
			{
				continue;
			}

			if (pressed)
			{
				mouseButtons |= 1 << button;
			}
			else
			{
				mouseButtons &= ~(1 << button);
			}

			bool doubleClick = false;
			if (pressed)
			{
				press(button, time, doubleClick);
			}

			push_button(button, pressed, doubleClick);
		}
	}

	// DirectInput's state: the position, the wheel and the buttons' events;
	// false if it could not be read.
	bool MouseDevice::read_state()
	{
		const bool ok = device->GetDeviceState(sizeof(state), &state) >= 0;
		if (ok)
		{
			axis(MousePosition.x, fractionX, state.lX, deltaX, MoveScale());
			axis(MousePosition.y, fractionY, state.lY, deltaY, MoveScale());
			axis(mouseZ, fractionZ, state.lZ, deltaZ, WHEEL_SCALE);
			update_buttons(Timing_GetFrameTime());
		}

		return ok;
	}

	// DirectInput's mouse made ('buffer': buffered data as well).
	void MouseDevice::init(HWND window, bool buffer)
	{
		doubleClickTime = GetDoubleClickTime();
		DirectInput8Create(GetModuleHandleA(nullptr), DIRECTINPUT_VERSION, IID_IDirectInput8A, reinterpret_cast<void**>(&input), nullptr);
		input->CreateDevice(GUID_SysMouse, &device, nullptr);
		device->SetDataFormat(&c_dfDIMouse2);
		poll = true;
		buffered = buffer;
		if (buffered)
		{
			set_buffer_size(MOUSE_BUFFER_SIZE);
		}
	}

	// The mouse taken by the game (the position from the system's cursor in
	// a window, which is hidden; clamped to the screen) or given back (the
	// events dropped, the system's cursor shown where the game's was).
	void MouseDevice::set_active(bool on)
	{
		if (on)
		{
			active = true;
			fractionY = 0.0f;
			fractionX = 0.0f;

			POINT point;
			if (clientConfig.display.width > 0 && clientConfig.display.height > 0 && !clientConfig.display.fullscreen &&
				GetCursorPos(&point) && ScreenToClient(mainWindow, &point))
			{
				MousePosition = point;
				mouseZ = 0;
			}

			if (MousePosition.x < 0)
			{
				MousePosition.x = 0;
			}
			else if (MousePosition.x >= screenWidth)
			{
				MousePosition.x = screenWidth - 1;
			}

			if (MousePosition.y < 0)
			{
				MousePosition.y = 0;
			}
			else if (MousePosition.y >= screenHeight)
			{
				MousePosition.y = screenHeight - 1;
			}

			while (ShowCursor(FALSE) >= 0)
			{
			}
		}
		else
		{
			active = false;
			unacquire();
			if (device)
			{
				device->SetCooperativeLevel(mainWindow, DISCL_NONEXCLUSIVE | DISCL_FOREGROUND);
				exclusive = false;
			}

			CURSORINFO info;
			info.cbSize = sizeof(info);
			GetCursorInfo(&info);
			if (!(info.flags & CURSOR_SHOWING))
			{
				POINT point = MousePosition;
				if (ClientToScreen(mainWindow, &point))
				{
					SetCursorPos(point.x, point.y);
				}

				while (ShowCursor(TRUE) <= 0)
				{
				}
			}
		}
	}

	// Each frame: the device read while the game has it - the position, the
	// wheel and the events.
	void MouseDevice::update()
	{
		if (!device || !active || !set_exclusive() || !acquire())
		{
			return;
		}

		if (poll)
		{
			device->Poll();
		}

		const int x = MousePosition.x;
		const int y = MousePosition.y;
		const int z = mouseZ;
		if (!buffered)
		{
			acquired = bufferSize ? read_buffer() : read_state();
		}
		else
		{
			// The buttons from the buffer, the moves from the state.
			acquired = read_buffer();
			acquired = read_state();
		}

		const int dx = MousePosition.x - x;
		const int dy = MousePosition.y - y;
		int dz = mouseZ - z;
		if (dx == 0 && dy == 0)
		{
			moved = false;
		}
		else
		{
			moved = true;
			if (clip(dx, dy))
			{
				set_active(false);
			}

			push_move();
		}

		// One event per notch of the wheel (down: towards the user).
		mouseWheel = dz;
		if (dz < 0)
		{
			dz = -dz;
		}

		for (; dz > 0; dz--)
		{
			push_button(WHEEL_BUTTON, mouseWheel < 0, false);
		}
	}

	bool Cursor::get_corners(float* corners, int x, int y)
	{
		// The cursors are sized for a screen 800 pixels wide.
		const float s = screenWidth / 800.0f;
		if (!shape)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: missing shape (%s)\n", __FILE__, __LINE__, static_cast<const char*>(name));
			return false;
		}

		const float w = static_cast<float>(shape->width);
		const float h = static_cast<float>(shape->height);
		const float sn = static_cast<float>(sin(angle)) * scale * s;
		const float cs = static_cast<float>(cos(angle)) * scale * s;
		const float x0 = x - cs * hotspotX + sn * hotspotY;
		const float y0 = y - sn * hotspotX - cs * hotspotY;

		corners[0] = x0;
		corners[1] = y0;
		corners[2] = x0 + cs * w;
		corners[3] = y0 + sn * w;
		corners[4] = x0 + cs * w - sn * h;
		corners[5] = y0 + sn * w + cs * h;
		corners[6] = x0 - sn * h;
		corners[7] = y0 + cs * h;
		return true;
	}

	void Cursor::update(ShapeMap* shapes, float time)
	{
		if (animName.len && (frames > 1 || !shapeName.len))
		{
			if (fps != 0.0f && frames)
			{
				frame = static_cast<unsigned int>(static_cast<int>(time * fps)) % frames;
			}

			shapeName.format(animName, frame);
			shape = nullptr;
		}

		if (!shape)
		{
			shape = shapes->find_shape(shapeName);
			if (!shape)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: missing cursor shape (%s)\n", __FILE__, __LINE__, static_cast<const char*>(shapeName));
			}
		}

		if (spin != 0.0f)
		{
			angle = time * spin;
		}
	}

	// The cursor of that name ("DEFAULT": the one remembered; null: none).
	Cursor* FindCursor(const char* name)
	{
		if (!name)
		{
			return nullptr;
		}

		const char* find = name;
		if (!_stricmp(name, "DEFAULT"))
		{
			find = cursorName;
		}

		for (unsigned int i = 0; i < cursorCount; i++)
		{
			if (!_stricmp(cursors[i]->name, find))
			{
				return cursors[i];
			}
		}

		return nullptr;
	}

	// A new cursor of that name, added to the list (null: the list is full).
	Cursor* NewCursor(const char* name)
	{
		if (cursorCount >= MAX_CURSORS)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many cursors, %s skipped\n", __FILE__, __LINE__, name);
			return nullptr;
		}

		Cursor* cursor = new Cursor;
		cursor->name = name;
		cursors[cursorCount++] = cursor;
		return cursor;
	}

	// The [Cursor] sections of a file ('dir': its directory; null: the path
	// as it is).
	void LoadCursors(const char* file, IFileSystem* dir)
	{
		char path[MAX_PATH];
		if (dir)
		{
			char directory[MAX_PATH];
			dir->GetFileName(directory, sizeof(directory));
			_makepath(path, nullptr, directory, file, nullptr);
		}
		else
		{
			strcpy(path, file);
		}

		INI_Reader ini;
		if (!ini.open(path, false))
		{
			return;
		}

		while (ini.read_header())
		{
			if (!ini.is_header("Cursor"))
			{
				continue;
			}

			// The values before the nickname are skipped.
			Cursor* cursor = nullptr;
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					cursor = NewCursor(ini.get_value_string(0));
					break;
				}
			}

			if (!cursor)
			{
				continue;
			}

			while (ini.read_value())
			{
				if (ini.is_value("shape"))
				{
					cursor->shapeName = ini.get_value_string(0);
				}
				else if (ini.is_value("hotspot"))
				{
					cursor->hotspotX = static_cast<float>(ini.value_num(0));
					cursor->hotspotY = static_cast<float>(ini.value_num(1));
				}
				else if (ini.is_value("blend"))
				{
					cursor->blend = static_cast<int>(ini.value_num(0));
				}
				else if (ini.is_value("color"))
				{
					const int r = static_cast<int>(ini.value_num(0));
					const int g = static_cast<int>(ini.value_num(1));
					const int b = static_cast<int>(ini.value_num(2));
					int a = static_cast<int>(ini.value_num(3));
					if (a == 0)
					{
						a = 255;
					}

					cursor->set_color(r, g, b, a);
				}
				else if (ini.is_value("anim"))
				{
					cursor->animName = ini.get_value_string(0);
					cursor->frames = static_cast<int>(ini.value_num(1));
					cursor->fps = static_cast<float>(ini.value_num(2));
				}
				else if (ini.is_value("angle"))
				{
					cursor->angle = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("spin"))
				{
					cursor->spin = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("scale"))
				{
					cursor->scale = static_cast<float>(ini.value_num(0));
				}
			}
		}
	}

	// A mouse event to the key map: a move sends USER_MOVE; a button's goes
	// to the key map, and a left press nobody took to the neural net.
	void HandleEvent(const MouseEvent& event)
	{
		if (event.moved)
		{
			KeyMap_SendEvent(USER_MOVE, false);
		}
		else if (event.key && !KeyMap_MouseEvent(&event) && !event.button && event.down)
		{
			NeuroNet_OnClick(WM_LBUTTONDOWN, 0, 0);
		}
	}
}

bool Mouse_IsEnabled()
{
	return mouseEnabled;
}

void Mouse_SetEnabled(bool enabled)
{
	mouseEnabled = enabled;
}

bool Mouse_IsArrowCursor()
{
	return currentCursor && !_stricmp(currentCursor->name, "Arrow");
}

void Mouse_SetCursor(const char* name, bool remember)
{
	if (remember)
	{
		cursorName = name;
	}

	if (!cursorsLoaded)
	{
		return;
	}

	if (currentCursor && !_stricmp(currentCursor->name, name))
	{
		return;
	}

	Cursor* cursor = FindCursor(name);
	if (!cursor && name && *name && _stricmp(name, "DEFAULT"))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: missing cursor (%s)\n", __FILE__, __LINE__, name);
	}

	if (cursor != currentCursor)
	{
		currentCursor = cursor;
		if (cursor && cursor->frames > 0)
		{
			cursor->frame = 0;
		}
	}
}

void Mouse_LoadCursors()
{
	cursorShapes.load("mouse.ini", DALib::Data);
	LoadCursors("mouse.ini", DALib::Data);
	cursorsLoaded = true;
	Mouse_SetCursor("DEFAULT", false);
}

void Mouse_Shutdown()
{
	GetMouse().release();

	currentCursor = nullptr;
	for (unsigned int i = 0; i < cursorCount; i++)
	{
		delete cursors[i];
		cursors[i] = nullptr;
	}

	cursorCount = 0;
	cursorShapes.unload();
	cursorsLoaded = false;
}

void Mouse_Reactivate(WPARAM wParam, LPARAM lParam)
{
	if (mouseActive)
	{
		GetMouse().set_active(true);
	}
}

void Mouse_Activate()
{
	GetMouse().set_active(true);
	mouseActive = true;
}

void Mouse_Deactivate()
{
	GetMouse().set_active(false);
	mouseActive = false;
}

void Mouse_HandleEvents()
{
	MouseDevice& mouse = GetMouse();
	while (!mouse.events.empty())
	{
		const MouseEvent event = mouse.events.front();
		mouse.events.pop_front();
		HandleEvent(event);
	}
}

void Mouse_Update()
{
	if (!cursorsLoaded)
	{
		return;
	}

	GetMouse().update();

	if (!Mouse_IsEnabled())
	{
		return;
	}

	if (currentCursor)
	{
		currentCursor->update(&cursorShapes, static_cast<float>(Timing_GetTotalTime()));
	}

	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_DRAW_MOUSE))
	{
		return;
	}

	Cursor* cursor = currentCursor;
	if (!cursor)
	{
		return;
	}

	Shape* shape = cursor->shape;
	if (!shape)
	{
		return;
	}

	glOrthoScreen();
	ScopedRenderState zenable(DALib::Pipeline, D3DRS_ZENABLE, 0);
	ScopedRenderState cullmode(DALib::Pipeline, D3DRS_CULLMODE, D3DCULL_NONE);
	ScopedRenderState alphatest(DALib::Pipeline, D3DRS_ALPHATESTENABLE, 0);
	glBindTexture(shape->get_rp_handle(0));

	GLTextureClamp clamp;

	glColor4ubv(&cursor->red);

	U32 src = D3DBLEND_ONE;
	U32 dst = D3DBLEND_ZERO;
	switch (cursor->blend)
	{
	case 1:
		src = D3DBLEND_ONE;
		dst = D3DBLEND_ONE;
		break;

	case 2:
		src = D3DBLEND_ONE;
		dst = D3DBLEND_INVSRCCOLOR;
		break;

	case 3:
		src = D3DBLEND_SRCALPHA;
		dst = D3DBLEND_ONE;
		break;

	case 4:
		src = D3DBLEND_SRCALPHA;
		dst = D3DBLEND_INVSRCALPHA;
		break;

	case 5:
		src = D3DBLEND_SRCALPHA;
		dst = D3DBLEND_INVSRCCOLOR;
		break;
	}

	ScopedRenderState srcblend(DALib::Pipeline, D3DRS_SRCBLEND, src);
	ScopedRenderState destblend(DALib::Pipeline, D3DRS_DESTBLEND, dst);
	ScopedRenderState alphablend(DALib::Pipeline, D3DRS_ALPHABLENDENABLE, cursor->blend != 0);

	float corners[8];
	if (cursor->get_corners(corners, MousePosition.x, MousePosition.y))
	{
		glBegin(GL_QUADS);
		glTexCoord2f(shape->u0, shape->v0);
		glVertex3f(corners[0], corners[1], 0.0f);
		glTexCoord2f(shape->u1, shape->v0);
		glVertex3f(corners[2], corners[3], 0.0f);
		glTexCoord2f(shape->u1, shape->v1);
		glVertex3f(corners[4], corners[5], 0.0f);
		glTexCoord2f(shape->u0, shape->v1);
		glVertex3f(corners[6], corners[7], 0.0f);
		glEnd();
	}
}

void Mouse_SetWindowActive(bool active, int width, int height, bool fullscreen)
{
	if (!active)
	{
		GetMouse().set_active(false);
		mouseActive = false;
		return;
	}

	if (fullscreen || GetFocus() == mainWindow)
	{
		GetMouse().noClip = fullscreen;
		GetMouse().set_active(true);
		mouseActive = true;
	}
}
