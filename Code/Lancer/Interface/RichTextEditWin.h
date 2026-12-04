#pragma once

#ifndef LANCER_INTERFACE_RICHTEXTEDITWIN_H
#define LANCER_INTERFACE_RICHTEXTEDITWIN_H

#include <set>
#include <vector>

#include <Common/RenderDisplayList.h>
#include <Common/TextRenderAttributes.h>

#include "cmn/RGBA.h"
#include "Interface/Event.h"
#include "Interface/RichTextWin.h"

/*
 * Interface/RichTextEditWin.h
 *
 * The edit control (Interface/RichDisplay.cpp; the class name is the shipped
 * one): a line of text the user types into, drawn as rich text, with a
 * blinking cursor. While it has the focus it is the key map's first handler
 * (KeyMap_PushHandler) and gets the keys and characters typed; with an IME it
 * keeps an input box of Interface/FLIme.h. Interface/UIWin.h's UITextEdit
 * derives from it.
 */

struct FLImeInputBox;
struct KeyMapState;
struct WinEvent;

// A character of the text and what it is drawn with.
struct RichTextEditChar
{
	wchar_t ch;
	TextRenderAttributes attributes;
};

// How the characters typed are converted (set_case_mode).
enum
{
	RICHTEXT_CASE_NONE = 0,
	RICHTEXT_CASE_UPPER = 1,
	RICHTEXT_CASE_LOWER = 2
};

// What the edit control tells its parent (handle_command; arg1 the control).
enum
{
	RICHTEXTEDIT_CANCEL = 0xF003,		// escape
	RICHTEXTEDIT_ENTER = 0xF004			// return
};

class RichTextEditWin : public RichTextWin, public Event::Handler
{
public:
	RichTextEditWin();
	~RichTextEditWin() override;

	// RichTextWin's, then the cursor's blinking.
	void update() override;
	// BaseRichTextWin's, then the cursor.
	void draw() override;
	// The mouse's events are the parent's.
	bool on_mouse_button(const WinEvent* event) override;

	// Set up under the parent (setup) with the size.
	virtual void setup_edit(Win3D* parent, float width, float height);

	// A key went down (USER_KEY, while the control has the keys); true: taken.
	virtual bool handle_key(const KeyMapState* state);

	// A character typed (USER_CHAR).
	virtual bool handle_char(const KeyMapState* state);

	// Called by focus / unfocus; nothing here.
	virtual void on_focus()
	{
	}

	virtual void on_unfocus()
	{
	}

	// Event::Handler: USER_KEY, USER_CHAR, and a key's USER_CANCEL sent
	// again as an event of no key.
	bool handle(int event) override;

	void set_max_length(int length);				// characters (a negative value: unchanged)
	void set_use_style(bool value);					// the display lists rebuilt when it changes
	void set_password(bool value);					// the same
	void set_ime(bool value);						// the IME's input box made (and the text dropped) or deleted

	// While the control has the keys, it takes USER_CANCEL unless this is set.
	void set_pass_cancel(bool value);

	// The text dropped, the cursor and the selection at 0, a new input box
	// for the IME.
	void clear_text();

	// The text, with the control's case conversion, allowed characters and
	// length limit applied; color NULL: the control's own attributes.
	void set_text(const wchar_t* text, const RGBA* color);

	// At most size - 1 characters and the terminator; the count with the
	// terminator (the length if size is not positive).
	int get_text(wchar_t* buffer, int size);

	void focus();									// shown, the key map's first handler, on_focus
	void unfocus(bool hide);						// on_unfocus, the handler removed
	void set_case_mode(int mode);					// RICHTEXT_CASE_
	void set_whitelist(bool value);					// the characters of the set are the only ones kept

	// Characters added to the set (replaced, or with the whitelist the only
	// ones kept).
	void add_invalid_chars(const wchar_t* chars, int count);
	void set_replacement(wchar_t ch);				// what a character that is not allowed becomes

	// A text node of count characters from start appended to the text's list
	// (stars for a password).
	void append_text(int start, int count);

	void rebuild();									// the display lists made from the text again

	// The cursor (kept within the text); the attributes typed with become
	// those of the character before it.
	void set_cursor(int position);

	RenderDisplayList& get_prefix()
	{
		return prefix;
	}

	RenderDisplayList& get_style()
	{
		return style;
	}

	bool has_text() const
	{
		return text.get_element_count() != 0;
	}

	void reset_text(const wchar_t* value)
	{
		clear_text();
		set_text(value, nullptr);
	}

	int cursor;							// set_text: the three are the length
	int selectionStart;
	int selectionEnd;
	int unknown4A8;						// 4
	bool cursorOn;						// the cursor's blinking state
	float blinkTime;					// seconds until it changes (0.5)
	float blinkPeriod;					// 0.5
	RGBA cursorColor;					// white
	float cursorScale;					// 1: of the cursor's height
	bool passCancel;					// true (set_pass_cancel)
	std::vector<RichTextEditChar> chars;	// the text
	TextRenderAttributes attributes;	// what a character typed gets (set_text: when it has no colour)
	RenderDisplayList prefix;			// what is drawn in front of the text
	RenderDisplayList text;				// the characters as text nodes (rebuild)
	int styleKeys;						// -1: the parts of the attributes the keys may change: 1 Ctrl+B, 2 Ctrl+I,
										// 4 Ctrl+U, 0xF8 Ctrl+plus / minus
	bool useStyle;						// the text is drawn with the style list, not with its own attributes
	RenderDisplayList style;
	bool password;						// stars are shown
	int caseMode;
	int maxLength;						// 0: none
	std::set<wchar_t> charSet;			// the characters replaced (or, with the whitelist, the only ones kept)
	wchar_t replacement;				// '_'
	bool whitelist;
	bool imeEnabled;					// true
	FLImeInputBox* ime;					// the IME's input box, if there is an IME
};

#endif // LANCER_INTERFACE_RICHTEXTEDITWIN_H
