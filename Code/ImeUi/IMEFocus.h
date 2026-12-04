#pragma once

#ifndef IMEFOCUS_H
#define IMEFOCUS_H

#include <windows.h>

#include "ImeUi.h"
#include "InputBox.h"

/*
 * IMEFocus.h
 *
 * The keyboard focus and window message dispatcher of the IME aware input
 * boxes of imeui.dll. The application derives from IMEFocus to supply the two
 * drawing primitives and creates the one instance (IMEFocus::GetSingleton);
 * every IMEInputBox registers itself with it.
 *
 * As with the input boxes, the layout, the order of the virtual methods and
 * the exported names are those of the shipped class.
 */

/*
 * The registered input boxes, in the order they were registered. The shipped
 * member is a std::list<IMEInputBox*> of the compiler the application was
 * built with; this takes its place and keeps its layout: the (empty)
 * allocator, the head node of a circular list and the element count.
 */
class InputBoxList
{
public:
	struct Node
	{
		Node*			next;
		Node*			prev;
		IMEInputBox*	box;
	};

	InputBoxList();
	InputBoxList(const InputBoxList& other);
	~InputBoxList();

	InputBoxList& operator=(const InputBoxList& other);

	// Iteration: from begin(), following Node::next, up to end().
	Node* begin() const		{ return head->next; }
	Node* end() const		{ return head; }
	U32 size() const		{ return count; }

	void push_back(IMEInputBox* box);
	void erase(Node* node);
	void clear();

private:
	U8		allocator;
	Node*	head;
	U32		count;
};

struct IMEUI_DEC IMEFocus
{
	// Sets the ImeUi library up for the window.
	IMEFocus(HWND hwnd);
	virtual ~IMEFocus();

	static IMEFocus* GetSingleton();

	// Draws the input boxes and the IME user interface.
	void Draw(void* context);

	CImeUiFont_Base* GetSymbolFont();
	void SetSupportLevel(int level);

	// Draws the composition string attributes underneath the text of the
	// boxes instead of on top of it.
	void RevertLevel3Drawing(bool revert);
	bool IsImeAvailable() const				{ return ime_available; }
	bool HasRevertedLevel3Drawing() const	{ return revert_level3_drawing; }

	// True for a key press the IME uses itself; to be asked before
	// TranslateMessage.
	bool IgnoreHotKey(const MSG* msg) const;

	// The first box registered gets the focus.
	IMEInputBox* RegisterInputBox(IMEInputBox* box);
	IMEInputBox* GetFocus() const;
	int NumInputBoxes() const;
	IMEInputBox* GetInputBox(int index) const;
	IMEInputBox* RemoveInputBox(int index);
	IMEInputBox* RemoveInputBox(IMEInputBox* box);

	// To be called with every message of the window. Returns true when the
	// message is not to go on to DefWindowProc; *out_result is then its
	// result.
	bool WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam, int* out_result);

	// The look of the IME user interface, as set in the string resources of
	// the DLL.
	const IMEUI_APPEARANCE* GetDefaultAppearance();

	// The drawing primitives of the application: a filled rectangle, and the
	// IME indicator (a triangle fan and the character to put on it).
	virtual void DrawRect(int x1, int y1, int x2, int y2, DWORD color) = 0;
	virtual void DrawSymbol(const WCHAR* text, DWORD color, const IMEUI_VERTEX* vertices, UINT count) = 0;

	virtual void OnSize(HWND hwnd, UINT wParam, LONG lParam);
	virtual void OnSetFocus();
	virtual void OnKillFocus();
	virtual bool OnMouseMove(HWND hwnd, UINT wParam, LONG lParam);
	virtual bool OnLButtonDown(HWND hwnd, UINT wParam, LONG lParam);
	virtual bool OnLButtonUp(HWND hwnd, UINT wParam, LONG lParam);
	virtual bool OnChar(UINT ch);
	virtual bool OnKeyDown(UINT key);
	virtual void SetFocus(IMEInputBox* box, bool force);

	InputBoxList	input_boxes;
	IMEInputBox*	focus;
	bool			unused;					// only ever cleared
	bool			revert_level3_drawing;
	bool			unicode_window;
	bool			ime_available;
};

#endif // IMEFOCUS_H
