#include <string.h>

#include <Common/Common.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialBatcher.h>

#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/Font.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "Interface/ButtonControl.h"
#include "Interface/Event.h"
#include "Interface/FLIme.h"
#include "Interface/KeyMap.h"
#include "Interface/ModelCache.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"

/*
 * Interface/Win3D.cpp
 *
 * The interface's windows as a whole: the camera they are seen through, the
 * list of the open windows, the window factories, the way of the user's
 * events to the windows (the mouse: the window under it, or the window that
 * has the capture; the keys: the window that has the focus, else every
 * window until one takes them) and what happens to all windows every frame
 * (update, draw).
 *
 * The open windows are a list whose closed entries are emptied at once and
 * taken out at the next update, so that a window can close itself or others
 * while the list is being walked. The lists are plain pointers, valid
 * before any constructor runs and after every destructor: windows and
 * factories that are static objects of other units may be opened, closed or
 * registered at any time.
 */

int win3DCount = 0;
int win3DModalCount = 0;
bool neuroNetDialogOpen = false;
EngineCamera interfaceCamera;

namespace
{
	// How long the blinking stays in one state, seconds.
	const float BLINK_PERIOD = 0.3f;

	// The interface camera's horizontal field of view (degrees, half angle).
	const float INTERFACE_FOVX = 27.216f;

	// The layers the windows of a frame are drawn in.
	const unsigned int WINDOW_LAYERS = 8;

	// An entry of the open windows. A closed window's entry is emptied and
	// put on the chain of the closed entries, which the next update frees.
	struct WindowNode
	{
		WindowNode* prev;
		WindowNode* next;
		Win3D* window;				// nullptr: closed
		WindowNode* nextClosed;
	};

	WindowNode* openHead = nullptr;
	WindowNode* openTail = nullptr;
	WindowNode* closedHead = nullptr;

	WinFactory* factories = nullptr;

	Win3D* mouseOverWindow = nullptr;
	Win3D* focusWindow = nullptr;
	Win3D* captureWindow = nullptr;		// the top of the capture stack (Win3D::nextCapture)

	bool blinkState = false;
	float blinkTime = 0.0f;

	// The direction from the interface camera to the mouse.
	Vector mousePosition(0.0f, 0.0f, -1.0f);

	MaterialLibEntry* interfaceMaterials = nullptr;

	WindowNode* FindNode(Win3D* window)
	{
		for (WindowNode* node = openHead; node != nullptr; node = node->next)
		{
			if (node->window == window)
				return node;
		}
		return nullptr;
	}

	void AppendNode(Win3D* window)
	{
		WindowNode* node = new WindowNode{openTail, nullptr, window, nullptr};
		if (openTail != nullptr)
			openTail->next = node;
		else
			openHead = node;
		openTail = node;
	}

	// The entries of the windows closed since the last time taken out.
	void RemoveClosed()
	{
		WindowNode* node = closedHead;
		closedHead = nullptr;
		while (node != nullptr)
		{
			WindowNode* nextClosed = node->nextClosed;
			if (node->prev != nullptr)
				node->prev->next = node->next;
			else
				openHead = node->next;
			if (node->next != nullptr)
				node->next->prev = node->prev;
			else
				openTail = node->prev;
			delete node;
			node = nextClosed;
		}
	}

	// The direction from the interface camera to the mouse.
	void UpdateMousePosition()
	{
		Vector point = interfaceCamera.screen_to_view(static_cast<float>(MousePosition.x),
			static_cast<float>(MousePosition.y));
		Vector direction = static_cast<const Matrix&>(interfaceCamera.transform) * point;
		direction.normalize();
		mousePosition = direction;
	}

	// The window and the windows it is in are visible.
	bool IsShown(Win3D* window)
	{
		for (Win3D* w = window; w != nullptr; w = w->parent)
		{
			if (!w->visible)
				return false;
		}
		return true;
	}

	// A window's order among the windows under the mouse: its own, else how
	// deep it is in the tree.
	int GetOrder(Win3D* window)
	{
		int order = window->get_pick_order();
		if (order == 0)
		{
			for (Win3D* w = window; w != nullptr; w = w->parent)
				order++;
		}
		return order;
	}

	// The window the mouse is on: of the highest order, the nearest of those.
	// As shipped: a window whose order is -1 is compared with the best one
	// before there is one.
	Win3D* FindWindow(const Vector& mouse)
	{
		Win3D* found = nullptr;
		int foundOrder = -1;
		for (WindowNode* node = openHead; node != nullptr; node = node->next)
		{
			Win3D* window = node->window;
			if (window == nullptr || !window->active || !window->visible || !window->pickable)
				continue;
			if (!IsShown(window))
				continue;

			int order = GetOrder(window);
			if (order > foundOrder ||
				(order == foundOrder && window->transform.translation.z > found->transform.translation.z))
			{
				if (window->hit_test(mouse))
				{
					found = window;
					foundOrder = order;
				}
			}
		}
		return found;
	}

	// The same among the owner and the windows below it. As shipped, only a
	// window of a higher order is asked whether it and the windows it is in
	// are visible; a nearer one of the same order is taken without that test.
	Win3D* FindWindow(Win3D* owner, const Vector& mouse)
	{
		Win3D* found = nullptr;
		int foundOrder = -1;
		for (WindowNode* node = openHead; node != nullptr; node = node->next)
		{
			Win3D* window = node->window;
			if (window == nullptr || !window->active || !window->visible || !window->pickable)
				continue;
			if (!window->is_descendant_of(owner) && window != owner)
				continue;

			int order = GetOrder(window);
			if (order > foundOrder)
			{
				if (!IsShown(window))
					continue;
				if (window->hit_test(mouse))
				{
					found = window;
					foundOrder = order;
				}
			}
			else if (order == foundOrder && window->transform.translation.z > found->transform.translation.z)
			{
				if (window->hit_test(mouse))
				{
					found = window;
					foundOrder = order;
				}
			}
		}
		return found;
	}

	// The window under the mouse: among those of the window that has the
	// capture (that window itself if none), else among all.
	Win3D* FindMouseWindow()
	{
		if (captureWindow == nullptr)
			return FindWindow(mousePosition);

		Win3D* window = FindWindow(captureWindow, mousePosition);
		if (window == nullptr)
			window = captureWindow;
		return window;
	}

	// The window under the mouse: the one the mouse left and the one it
	// entered are told; the one it is over each time.
	void SetMouseOver(Win3D* window)
	{
		if (mouseOverWindow != window)
		{
			if (mouseOverWindow != nullptr)
				mouseOverWindow->on_mouse_leave(mousePosition);
			mouseOverWindow = window;
			if (window != nullptr)
				window->on_mouse_enter(mousePosition);
		}
		if (window != nullptr)
			window->on_mouse_over(mousePosition);
	}

	// A key went down or up: to the window that has the focus, else to every
	// window until one takes it.
	bool KeyEvent(const KeyMapState* state)
	{
		WinKey key;
		key.down = state->down;
		key.up = !state->down;
		key.shift = (state->modifiers & (KEYMOD_SHIFT | KEYMOD_SHIFT << 1)) != 0;
		key.control = (state->modifiers & (KEYMOD_CONTROL | KEYMOD_CONTROL << 1)) != 0;
		key.alt = (state->modifiers & (KEYMOD_ALT | KEYMOD_ALT << 1)) != 0;

		if (focusWindow != nullptr)
			return focusWindow->on_key(state->key, key);

		for (WindowNode* node = openHead; node != nullptr; node = node->next)
		{
			if (node->window != nullptr && node->window->on_key(state->key, key))
				return true;
		}
		return false;
	}

	// The windows of a frame in the order they are drawn: by zOrder, those of
	// the same one by their z (those of no order are drawn at once; those
	// past a full list not at all).
	struct DrawList
	{
		static const int MAX_WINDOWS = 1024;

		void add(Win3D* window)
		{
			unsigned int order = window->zOrder;
			if (order == 0)
			{
				window->draw();
				return;
			}
			if (count >= MAX_WINDOWS)
				return;

			if (count != 0 && order <= windows[count - 1]->zOrder)
			{
				int i = 0;
				for (; i < count; i++)
				{
					Win3D* other = windows[i];
					if (order < other->zOrder)
						break;
					if (order == other->zOrder && window->transform.translation.z < other->transform.translation.z)
						break;
				}
				if (count > i)
					memmove(&windows[i + 1], &windows[i], (count - i) * sizeof(windows[0]));
				windows[i] = window;
			}
			else
				windows[count] = window;
			count++;
		}

		int count = 0;
		Win3D* windows[MAX_WINDOWS];
	};

	// The user's events passed on to the windows.
	struct WinEvents final : public Event::Handler
	{
		WinEvents()
		{
			static const int events[] =
			{
				USER_MOVE, USER_WHEEL, USER_BUTTON0, USER_BUTTON1, USER_BUTTON2, USER_BUTTON3, USER_BUTTON4,
				USER_BUTTON5, USER_BUTTON6, USER_BUTTON7, USER_KEY, USER_CHAR
			};
			for (int event : events)
				add(event);
		}

		~WinEvents()
		{
			remove_all();
		}

		bool handle(int event) override
		{
			switch (event)
			{
			case USER_BUTTON0:
			case USER_BUTTON1:
			case USER_BUTTON2:
			case USER_BUTTON3:
			case USER_BUTTON4:
			case USER_BUTTON5:
			case USER_BUTTON6:
			case USER_BUTTON7:
				return button(event);

			case USER_MOVE:
				return move();

			case USER_WHEEL:
				return wheel();

			case USER_KEY:
				return KeyEvent(KeyMap_GetState());

			case USER_CHAR:
				return character();
			}
			return false;
		}

		// A mouse button went down or up: to the window under the mouse,
		// first among those of each window in the capture stack, then among
		// all.
		bool button(int event)
		{
			WinEvent e;
			e.key = KEY_BUTTON0 - (event - USER_BUTTON0);
			if (KeyMap_GetState()->down)
				e.type = KeyMap_GetState()->dblclick ? WINEVENT_DOUBLE_CLICKED : WINEVENT_PRESSED;
			else
				e.type = WINEVENT_RELEASED;

			bool handled = false;
			Win3D* window = captureWindow;
			while (window != nullptr && !handled)
			{
				Win3D* next = window->nextCapture;
				Win3D* target = FindWindow(window, mousePosition);
				if (target != nullptr)
					handled = target->on_mouse_button(&e);
				if (!handled && target != window)
					handled = window->on_mouse_button(&e);
				window = next;
			}
			if (!handled)
			{
				Win3D* target = FindWindow(mousePosition);
				if (target != nullptr)
					handled = target->on_mouse_button(&e);
			}
			return handled;
		}

		// The mouse moved: the direction to it, the window under it.
		bool move()
		{
			UpdateMousePosition();
			Win3D* window = FindMouseWindow();
			SetMouseOver(window);
			return window != nullptr;
		}

		// The wheel turned: to the window that has the capture, else to the
		// one under the mouse.
		bool wheel()
		{
			if (captureWindow != nullptr)
				return captureWindow->on_mouse_wheel(mouseWheel);

			Win3D* window = FindWindow(mousePosition);
			if (window != nullptr)
				return window->on_mouse_wheel(mouseWheel);
			return false;
		}

		// A character was typed: to the window that has the focus, else to
		// every window until one takes it.
		bool character()
		{
			unsigned int wParam = static_cast<unsigned int>(KeyMap_GetState()->wParam);
			long lParam = static_cast<long>(KeyMap_GetState()->lParam);
			if (focusWindow != nullptr)
				return focusWindow->on_char(wParam, lParam);

			for (WindowNode* node = openHead; node != nullptr; node = node->next)
			{
				if (node->window != nullptr && node->window->on_char(wParam, lParam))
					return true;
			}
			return false;
		}
	};

	// Registered with the key map from Win3D_Init to Win3D_Shutdown. (The
	// shipped game had it as a static object, registered before main; made
	// here so that it does not depend on the key map's statics being
	// constructed first and destroyed last.)
	WinEvents* winEvents = nullptr;
}

bool Win3D_GetBlink()
{
	return blinkState;
}

float Win3D_GetBlinkTime()
{
	return blinkTime / BLINK_PERIOD;
}

void Win3D_ResetBlink()
{
	blinkState = false;
	blinkTime = BLINK_PERIOD * 0.5f;
}

void Win3D_Init(int width, int height)
{
	ViewRect pane;
	pane.x0 = 0;
	pane.x1 = width - 1;
	pane.y0 = 0;
	pane.y1 = height - 1;
	interfaceCamera.set_viewport(pane);
	interfaceCamera.set_clip(interfaceZNear, interfaceZFar);
	interfaceCamera.set_fovx(INTERFACE_FOVX);

	if (winEvents == nullptr)
		winEvents = new WinEvents;

	Mouse_LoadCursors();
	WireControls_Startup();

	DAFILEDESC desc("interface\\interface.generic.vms");
	COMPTR<IFileSystem> fs;
	if (DALib::Data->CreateInstance(&desc, fs) >= GR_OK)
		interfaceMaterials = MaterialLib_LoadFrom(fs, desc.lpFileName, true, -1);
}

void Win3D_Shutdown()
{
	focusWindow = nullptr;
	captureWindow = nullptr;
	RemoveClosed();

	WindowNode* node = openHead;
	while (node != nullptr)
	{
		WindowNode* next = node->next;
		if (node->window != nullptr)
			Win3D_Close(node->window);
		node = next;
	}
	RemoveClosed();
	while (openHead != nullptr)
	{
		WindowNode* next = openHead->next;
		delete openHead;
		openHead = next;
	}
	openTail = nullptr;

	modelCache.release();
	MaterialLib_Release(&interfaceMaterials);
	Mouse_Shutdown();
	WireControls_Shutdown();

	delete winEvents;
	winEvents = nullptr;
}

void Win3D_SetFocus(Win3D* window)
{
	focusWindow = window;
}

// The windows that asked for the capture are a stack linked through
// nextCapture; a window already in the stack is taken out first.
void Win3D_SetCapture(Win3D* window)
{
	Win3D_ReleaseCapture(window);
	window->nextCapture = captureWindow;
	captureWindow = window;
}

void Win3D_ReleaseCapture(Win3D* window)
{
	Win3D* last = nullptr;
	for (Win3D* node = captureWindow; node != nullptr; node = node->nextCapture)
	{
		if (node == window)
		{
			if (last != nullptr)
				last->nextCapture = window->nextCapture;
			else
				captureWindow = window->nextCapture;
			window->nextCapture = nullptr;
			return;
		}
		last = node;
	}
}

Win3D* Win3D_GetCapture()
{
	return captureWindow;
}

Win3D* Win3D_FindByType(const char* type)
{
	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		Win3D* window = node->window;
		if (window != nullptr && window->type != nullptr && _stricmp(window->type, type) == 0)
			return window;
	}
	return nullptr;
}

Win3D* Win3D_Find(const char* name)
{
	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		if (node->window != nullptr && _stricmp(node->window->name, name) == 0)
			return node->window;
	}
	return nullptr;
}

Win3D* Win3D_GetFirst()
{
	if (openHead != nullptr)
		return openHead->window;
	return nullptr;
}

ICamera* Win3D_GetCamera()
{
	return &interfaceCamera;
}

Vector Win3D_GetMousePosition()
{
	return mousePosition;
}

Win3D* Win3D_GetMouseOver()
{
	return mouseOverWindow;
}

void Win3D_AddFactory(WinFactory* factory)
{
	factory->next = factories;
	factories = factory;
}

void Win3D_RemoveFactory(WinFactory* factory)
{
	WinFactory* last = nullptr;
	for (WinFactory* node = factories; node != nullptr; node = node->next)
	{
		if (node == factory)
		{
			if (last != nullptr)
				last->next = node->next;
			else
				factories = node->next;
			factory->next = nullptr;
			return;
		}
		last = node;
	}
}

Win3D* Win3D_CreateWindow(const char* name, const char* type, Win3D* parent, MsgArg param)
{
	if (type == nullptr)
		return nullptr;

	for (WinFactory* factory = factories; factory != nullptr; factory = factory->next)
	{
		if (strcmp(factory->name, type) == 0)
		{
			Win3D* window = factory->create(parent, param);
			if (window != nullptr)
				window->name = name;
			return window;
		}
	}
	return nullptr;
}

bool Win3D_Open(Win3D* window)
{
	AppendNode(window);
	return true;
}

bool Win3D_Close(Win3D* window)
{
	if (window->closed)
		return true;
	window->closed = true;

	if (focusWindow == window)
		focusWindow = nullptr;
	if (captureWindow == window)
		captureWindow = nullptr;
	if (mouseOverWindow == window)
		mouseOverWindow = nullptr;

	WindowNode* node = FindNode(window);
	if (node == nullptr)
		return false;

	Win3D_SetParent(window, nullptr);
	node->window = nullptr;
	node->nextClosed = closedHead;
	closedHead = node;
	return true;
}

void Win3D_Resize(int width, int height)
{
	ViewRect pane;
	pane.x0 = 0;
	pane.y0 = 0;
	pane.x1 = width - 1;
	pane.y1 = height - 1;
	interfaceCamera.set_pane(pane, true);
}

void Win3D_SetParent(Win3D* window, Win3D* parent)
{
	if (window != nullptr && window->parent != parent)
	{
		if (window->parent != nullptr)
			window->parent->unlink(window);
		window->parent = parent;
		if (parent != nullptr)
			parent->link(window);
	}
}

bool Win3D_Broadcast(int command, MsgArg arg1, MsgArg arg2)
{
	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		if (node->window != nullptr && node->window->handle_command(command, arg1, arg2))
			return true;
	}
	return false;
}

void Win3D_Update(double dt)
{
	blinkTime += static_cast<float>(dt);
	while (blinkTime > BLINK_PERIOD)
	{
		blinkTime -= BLINK_PERIOD;
		blinkState = !blinkState;
	}

	ToolTip_Update(dt);
	Rollover_Update(dt);

	// The window under the mouse, without the mouse-over call for the window
	// the mouse stays over (the mouse's own move does that).
	Win3D* window = nullptr;
	if (Mouse_IsEnabled())
		window = FindMouseWindow();
	if (mouseOverWindow != window)
	{
		if (mouseOverWindow != nullptr)
			mouseOverWindow->on_mouse_leave(mousePosition);
		mouseOverWindow = window;
		if (window != nullptr)
		{
			window->on_mouse_enter(mousePosition);
			window->on_mouse_over(mousePosition);
		}
	}

	// A modal dialog: only the first open window whose control has the mouse
	// capture.
	if (win3DModalCount != 0)
	{
		for (WindowNode* node = openHead; node != nullptr; node = node->next)
		{
			if (node->window == nullptr)
				continue;
			WinControl* control = node->window->as_control();
			if (control != nullptr && control->hasCapture)
			{
				if (node->window->active)
					node->window->update();
				else
					node->window->update_disabled();
				RemoveClosed();
				return;
			}
		}
	}

	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		Win3D* top = node->window;
		if (top != nullptr && top->parent == nullptr)
		{
			if (top->active)
				top->update();
			else
				top->update_disabled();
		}
	}
	RemoveClosed();
}

void Win3D_Draw()
{
	Win3D_BeginDraw();
	WireControls_Begin();
	ButtonControl_Load();

	DrawList list;
	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		Win3D* window = node->window;
		if (window != nullptr && window->parent == nullptr && window->visible)
			list.add(window);
	}
	for (unsigned int layer = 0; layer < WINDOW_LAYERS; layer++)
	{
		for (int i = 0; i < list.count; i++)
		{
			if (list.windows[i]->layer == layer)
				list.windows[i]->draw();
		}
	}

	ButtonControl_Flush();
	WireControls_Flush();
	Font_Flush();
	FLIme_Draw();
	Mouse_Update();
	Win3D_EndDraw();
}

void Win3D_BeginDraw()
{
	glDisable(GL_LIGHTING);
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_CULL_FACE);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_FOG);
	glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
	glCamera(&interfaceCamera);
	DALib::MaterialBatcher->set_bin_priority(1, -1);
	EngineLight::disable_all();
	DALib::Pipeline->set_render_state(D3DRS_AMBIENT, 0xFFFFFFFF);
	DALib::Pipeline->set_render_state(D3DRS_DITHERENABLE, FALSE);
}

void Win3D_EndDraw()
{
	DALib::MaterialBatcher->set_bin_priority(1, 1);
}

void Win3D::draw()
{
	DrawList list;
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		if (window->visible)
			list.add(window);
	}
	for (int i = 0; i < list.count; i++)
		list.windows[i]->draw();
}

bool Win3D_HasCapture()
{
	for (WindowNode* node = openHead; node != nullptr; node = node->next)
	{
		if (node->window == nullptr)
			continue;
		WinControl* control = node->window->as_control();
		if (control != nullptr && control->hasCapture)
			return true;
	}
	return false;
}

void Win3D_DrawChildren(Win3D* window)
{
	window->Win3D::draw();
}
