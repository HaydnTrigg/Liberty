#pragma once

#ifndef LANCER_NN_NN_PREFERENCES_H
#define LANCER_NN_NN_PREFERENCES_H

#include <vector>

#include "Interface/KeyMap.h"
#include "Interface/WinControl.h"

/*
 * nn/NN_Preferences.h
 *
 * The options window of the neural net (and of the intro's options page):
 * the key map page, the options pages read from interface\optlist.ini
 * ([Interface], [Audio], [Video] - each "option = " line a row of a slider or
 * a check box bound to a PerfOptions option), the video page's display modes
 * and the credits. The window slides in, applies the rows' values as they are
 * changed (asking before a display change is kept) and saves them to
 * PerfOptions.ini when it is accepted.
 *
 * NN_Preferences_ApplyDefaults sets the options' defaults through a window
 * that is never shown, when PerfOptions.ini could not be read.
 */

class BaseRichTextWin;
class INI_Reader;
class UIScroll;
struct ButtonControl;
struct DisplayMode;
struct StaticControl;
struct TextControl;
struct WinEvent;
struct WinKey;
struct WireButtonControl;
struct WireStaticControl;

// A row of the options pages: read from one "option = " line of the pages'
// sections.
struct PreferenceOption
{
	PreferenceOption() : ids(-1), toolTip(-1), percent(-1), detailFrom(-1), detailTo(-1), slider(false),
		greyInGame(false), single(false)
	{
	}

	// Reads the row from the line: the string id, then (more than one value)
	// two numbers, the value in percent and two flags, then (more than five)
	// two numbers more; with 'apply' the option's value is set.
	void read(INI_Reader& ini, bool apply);

	int ids;								// the option's string id (PerfOptions::FindCallback)
	int toolTip;							// the row's tool tip (a string resource)
	int percent;							// its default value in percent
	int detailFrom;							// the graphics detail from which the video page's option is on / at its lowest
	int detailTo;							// and up to which / from which at its highest (-1: not set by the detail)
	bool slider;							// a slider (else a check box)
	bool greyInGame;						// greyed in the game (the view is not refreshed there)
	bool single;							// the line names the option only
};

// A resolution of the video page's list.
struct PreferenceResolution
{
	unsigned int width;
	unsigned int height;
	int depth;								// 16 / 32
};

// A row of the controls page: read from the key map file's [Group] and [Key]
// blocks into the window's three lists (one by group).
struct PreferenceKey
{
	KeyBinding first;						// the keys
	KeyBinding second;
	int ids;								// the key's name (a string resource)
	int info;								// its description (a string resource)
	int id;									// the command
	int kind;								// 0: no command; 1: the first key only, 2: both, 3: none
	bool changeable;						// false: not to be changed (the pause key, the header row)
};

class NN_Preferences : public WinControl
{
public:
	// The set-up (menu 0: in the game - the game paused, the black plane, the
	// box and the close button; else the short box with the credits tab).
	bool setup(Win3D* parent, MsgArg menu) override;
	// Every frame: the slide in / out and the model's turn.
	void update() override;
	// The children drawn with the neural net's render states.
	void draw() override;
	// While a key is awaited every event is taken but a click refused.
	bool on_mouse_button(const WinEvent* event) override;
	bool handle_command(int message, MsgArg arg1, MsgArg arg2) override;
	// The window's messages: tool tips, the question's answers, the buttons,
	// the rows' sliders and check boxes, the key map's rows and groups.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	// A key: taken while one is awaited; escape cancels or closes.
	bool on_key(int key, const WinKey& state) override;

	// A key pressed while one is awaited set for the awaited row (false for
	// the reserved keys); a command that has it already is asked about.
	bool take_key(int key, int modifiers);
	// The shown page's rows hidden (true) or shown.
	void hide_rows(bool hide);
	// The question's / waiting texts shown.
	void show_prompt();
	// The pages shown (by tab: 0 the key map, 1 - 3 the options pages, 4 the
	// credits); the first call only chooses the page.
	void show_page0();
	void show_page1();
	void show_page2();
	void show_page3();
	void show_page4();
	// The pages hidden, their tab light blue; while the page has changes the
	// question is asked instead.
	void hide_page0();
	void hide_page1();
	void hide_page2();
	void hide_page3();
	// A group of keys chosen: its rows filled, its tab yellow.
	void choose_key_group(int group);
	// The button pressed (button): the tabs, accept, close.
	void press_button();
	// The page's rows' values read back from their controls.
	void read_row_values();
	// The options page's rows laid out - every row, or only the option of the
	// string id (-1: all).
	void layout_rows(int ids);
	// The page's rows set back to the values read; with 'show' the controls too.
	void restore_row_values(bool show);
	// The key map page's groups read from the file.
	void read_key_groups(const char* file);
	// A row of the key map for the command added to a group's list.
	void add_key_row(int id, int group);
	// The key map page's thirteen rows filled from the key 'first' of the group
	// shown.
	void fill_key_rows(int first);
	// Cancel: the page's values (the key map, the display mode) back.
	void cancel();
	// Whether the page changed - the cancel button by it.
	void set_changed(bool changed);
	// A controls row's key to be changed (its second key for 'second').
	void await_key(int row, bool second);
	// Whether anything on the page changed (for the option of the string id
	// given its value against 'value').
	void update_changed(int ids, float value);
	// A copy of a group's key rows (0 - 2; another: none) / of the group shown.
	std::vector<PreferenceKey> get_group_keys(int group);
	std::vector<PreferenceKey> get_shown_group_keys();
	// The options pages' rows read from the file (false: not found).
	bool read_options(const char* file);
	// The mode's size from the device's display modes (false: none).
	bool find_display_mode(DisplayMode* mode, unsigned int width, unsigned int height, int bits);
	// The display mode changed to the listed resolution of the width at 32
	// (deep) or 16 bits (false: no such resolution).
	bool set_resolution(unsigned int width, bool deep);
	// The video page's resolutions the display offers.
	void find_resolutions();
	// The page's options (nullptr off the options pages) and how many of them
	// the page offers; the page's rows show them from firstOption on.
	const std::vector<PreferenceOption>* page_options() const;
	int page_rows() const;
	// The options page's rows scrolled to show the option 'first' first.
	void scroll_options(int first);
	// The options shown, the graphics detail (percent) with them.
	void show_options(int detail);
	// A slider's option set and applied (row: its row, -1 none).
	void set_slider_option(int ids, int value, int row);
	// A check box's option set and applied (row: its row).
	void set_check_option(int ids, int value, int row);
	// The question shown or hidden.
	void show_question(bool show);
	// A row's tool tip.
	void show_row_tip(int row);

	bool closed;							// the window was closed (press_button)
	bool inGame;							// opened in the game (setup's menu 0): no slide, no turn, no credits
	bool apply;								// read_options' rows apply their values as read (the defaults' window)
	unsigned int chosenWidth;				// the display mode chosen (cancel: the one in use again)
	bool chosenDeep;						// 32 bits chosen
	StaticControl* box;						// the window's model (out of the game; update slides and turns it)
	TextControl* screenTitle;				// the page's title (hidden with every page)
	Win3D* closeButton;						// in the game: the close button (accepts, as mainMenuButton)
	ButtonControl* keymapButton;			// the tabs' buttons (press_button disables them while sliding out)
	ButtonControl* interfaceButton;
	ButtonControl* videoButton;
	ButtonControl* audioButton;
	Win3D* creditsButton;					// out of the game
	ButtonControl* mainMenuButton;			// accepts
	TextControl* tabs[4];					// the pages' tabs (the shown one yellow)
	TextControl* creditsText;				// the credits' tab (out of the game)
	TextControl* mainMenuText;				// "main menu" / "return to game"; slides with the tabs
	TextControl* commandTexts[13];			// the key map page's rows: the command
	TextControl* keyTexts[13];				// its first key (clickable)
	TextControl* altKeyTexts[13];			// its second key (clickable)
	WireStaticControl* rowFrames[14];		// the key map's rows' frames
	WireButtonControl* keyButtons[13];		// the keys' buttons (enabled while the group has the row)
	WireButtonControl* altKeyButtons[13];
	UIScroll* keymapScroll;					// the key map's scroll bar
	Win3D* keymapColumn1;					// the columns' heads
	Win3D* keymapColumn2;
	WireButtonControl* groupButtons[3];		// the key map's groups (chosen by a click)
	TextControl* groupTexts[3];				// the groups' tabs (the chosen one yellow)
	Win3D* setKeyFrame;						// the prompt (a key awaited, a key taken, a change to keep): its frame
	TextControl* setKeyText1;				// its three lines (show_prompt)
	TextControl* setKeyText2;
	TextControl* setKeyText3;
	WireButtonControl* setKeyOverwriteButton;	// its first button (continue / clear / yes) and its text
	WireButtonControl* setKeyCancelButton;		// its second button (cancel / no) and its text
	WinControl* setKeyOverwriteText;
	WinControl* setKeyCancelText;
	std::vector<PreferenceOption> interfaceOptions;	// [Interface] (15 rows)
	std::vector<PreferenceOption> audioOptions;		// [Audio]
	std::vector<PreferenceOption> videoOptions;		// [Video]
	WinControl* videoMode[4];				// the display mode's controls: its cycle (a slider of the modes offered),
											// two frames and its text
	TextControl* optTitleTexts[14];			// the options pages' rows: a line naming the option only
	TextControl* optTexts[14];				// the option's name (clickable)
	ButtonControl* optToggles[14];			// a check box (ToggleButtonControl)
	TextControl* optToggleTexts[14];		// its "enabled" / "disabled"
	UIScroll* optScrolls[14];				// a slider
	TextControl* optScrollTextsLeft[14];	// the slider's ends
	TextControl* optScrollTextsRight[14];
	TextControl* optSmallTexts[14];			// the slider's value as text
	WireButtonControl* optSmallButtons[14];	// a small button (the display mode's "apply")
	TextControl* optSmallButtonTexts[14];	// its text
	Win3D* optStaticBar;					// shown with the video page
	WireButtonControl* cancelButton;
	TextControl* cancelText;
	WireButtonControl* defaultsButton;
	TextControl* defaultsText;
	std::vector<float> rowValues;			// the page's options' values as read when it was shown (read_row_values), by option
	UIScroll* optionsScroll;				// the options pages' scroll bar (shown when the page has more options than rows)
	int firstOption;						// the option shown in the first row
	BaseRichTextWin* creditsMessage;		// the credits (shown with page 4; update scrolls it)
	int page;								// the page shown
	int button;								// the button pressed (press_button)
	std::vector<PreferenceKey> keyGroups[3];	// the key map's groups (read_key_groups)
	int groupNames[3];						// the groups' string ids ([Group] name)
	int group;								// the group shown
	double slide;							// the tabs' slide (update: below 1 coming in; accept clears it to go out)
	bool pageChanged;						// the page changed (set_changed): leaving it asks first
	bool settingUp;							// show_question does nothing while set (the set-up)
	bool questionShown;						// the question about the page's changes shown
	bool mouseShown;						// Pause_Suspend's answer, given back to Pause_Resume
	bool awaitingKey;						// a key awaited (on_mouse_button: the next one taken)
	bool confirmingDisplay;					// a display change to be confirmed
	PreferenceKey awaitedKey;				// the row whose key is awaited
	bool awaitingAltKey;					// its second key awaited
	bool foundAltKey;						// the key found is the command's second (take_key)
	bool keyFound;							// a command found having the key
	int foundRow;							// its row (-1: none)
	int foundGroup;							// its group
	int foundCommand;						// the command
	double turn;							// the model's turn, degrees (update)
	double turnSpeed;						// its speed, degrees a second
	bool pageChosen;						// a page chosen and not shown yet (the pages: the first call only chooses)
	bool turnedOver;						// the model turned half way (update)
	bool slidingOut;						// accepted: sliding out
	double creditsScroll;					// the credits' scroll
	double creditsSpeed;					// its speed
	unsigned int displayWidth;				// the display mode in use (set_resolution)
	bool displayDeep;						// 32 bits in use
	double confirmTime;						// the seconds left to confirm a display change
	bool spreadingDetail;					// the graphics detail spread over the video page (set_slider_option)
	PreferenceResolution resolutions[10];	// 800 x 600 - 1600 x 1200 at 16 bits, then at 32
	bool available[10];
	int offered;							// the resolutions offered (find_resolutions)
	int offeredIndex[10];					// each one's place among them (-1: not offered)
	bool deepModes;							// the 32-bit ones offered too
};

// The options' defaults (when PerfOptions.ini was not read): the rows of
// interface\optlist.ini applied, the graphics detail of the device and the
// machine set, the window that did it deleted. False: no detail.
bool NN_Preferences_ApplyDefaults();

#endif // LANCER_NN_NN_PREFERENCES_H
