#include <stdlib.h>
#include <windows.h>

#include <string>

#include <Common/Common.h>
#include <Common/JustifyNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TextPtrNode.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "cmn/ResourceString.h"
#include "Interface/ButtonControl.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "Main.h"
#include "Product.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "gf/Environment.h"
#include "network/ServerConnect.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/NN_LoadSave.h"
#include "nn/NN_Pause.h"
#include "nn/NeuroNet.h"

/*
 * nn/NN_GeneralDialogs.cpp
 *
 * The neural net's general dialogs. Each is modal (win3DModalCount) and has
 * the key focus while it is open; all but the prompt also stop the game's
 * time and pause it (Pause_Suspend) until they close.
 *
 * - NN_NetworkOperation: a text while the client waits for the server's
 *   answer (LoginMgr); escape closes it.
 * - BlockingDialog: an invisible window over the screen while a single
 *   player answer is waited for.
 * - NN_Error: an error's text with an OK button; for a fatal error with a
 *   title.
 * - NN_Prompt: a text with OK (and an edit box for a text to enter), yes /
 *   no, or a choice of two, and a close button.
 *
 * The functions that wait for a dialog run their own loop until it closes.
 */

namespace
{
	// The dialogs' draw order and layer.
	const unsigned int DIALOG_Z_ORDER = 110;
	const unsigned int DIALOG_LAYER = 6;

	// The texts' strings: the network operation's until another is given,
	// the OK, yes and no buttons'; the OK button's default tool tip.
	const unsigned int IDS_NETWORK_OPERATION = 0x736;
	const unsigned int IDS_OK_TIP = 0xD48;

	// The prompt's text's style (the text to enter).
	const unsigned int STYLE_PROMPT = 0x5C12;

	// The prompt's text window and text entry: their sizes and places.
	const float PROMPT_TEXT_WIDTH = 0.7f;
	const float PROMPT_TEXT_HEIGHT = 0.15f;
	const float PROMPT_TEXT_X = -0.35f;
	const float PROMPT_TEXT_Y = 0.12f;
	const float PROMPT_EDIT_WIDTH = 0.6f;
	const float PROMPT_EDIT_HEIGHT = 0.03f;
	const float PROMPT_EDIT_X = -0.3f;
	const float PROMPT_EDIT_Y = -0.015f;

	// The prompt's kinds.
	enum
	{
		PROMPT_TEXT		= 0,		// a text to enter, OK
		PROMPT_YES_NO	= 1,
		PROMPT_CHOICE	= 2			// a choice of two texts
	};

	// The prompt's answers.
	enum
	{
		ANSWER_NO		= 0,		// no, cancel, closed
		ANSWER_YES		= 1,		// yes, OK
		ANSWER_FIRST	= 2,		// the choice's first text
		ANSWER_SECOND	= 3			// its second
	};

	// What NN_Prompt::setup gets from Win3D_CreateWindow (its param).
	struct PromptSetup
	{
		unsigned int firstTip;		// the first button's tool tip (0: none, the OK's default)
		unsigned int secondTip;		// the second's
		int kind;					// PROMPT_*
	};

	const Vector ORIGIN(0.0f, 0.0f, 0.0f);

	// A dialog moved to its offset (WIN_VENDOR_SHOW_AT).
	void MoveDialog(WinControl* dialog, MsgArg offset)
	{
		dialog->set_offset(*reinterpret_cast<const Vector*>(offset));
		dialog->move_to(dialog->transform.translation);
	}

	// A dialog placed at the origin.
	void PlaceDialog(WinControl* dialog)
	{
		dialog->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&ORIGIN), 0);
	}

	class NN_NetworkOperation : public WinControl, private Event::Handler
	{
	public:
		NN_NetworkOperation()
		{
			Timing_Pause();
			win3DModalCount++;
		}

		~NN_NetworkOperation() override
		{
			win3DModalCount--;
			Win3D_SetFocus(nullptr);
			KeyMap_RemoveHandler(this);
			Timing_Unpause();
		}

		// The frame and the text, the arrow cursor, the game paused, the
		// keys taken (cancel, enter).
		bool setup(Win3D* parent, MsgArg param) override
		{
			Mouse_SetCursor("Arrow", false);
			create_static("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", Vector(0.0f, 0.0f, -1.0f),
				nullptr, ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
			text = create_text("ExitText", "Normal", Vector(0.0f, 0.059f, -1.0f), nullptr, 0.36f, 0.03f, 1.25f,
				IDS_NETWORK_OPERATION, 1, 0, false);
			text->block->set_wrap(true);
			zOrder = DIALOG_Z_ORDER;
			layer = DIALOG_LAYER;
			paused = Pause_Suspend();
			Win3D_SetFocus(this);
			KeyMap_PushHandler(this);
			add(USER_CANCEL);
			add(USER_ENTER);
			return WinControl::setup(parent, param);
		}

		void draw() override
		{
			NeuroNet_FlushControls();
			WinControl::draw();
		}

		// Escape (released) closes it.
		bool on_key(int key, const WinKey& state) override
		{
			if (!state.down && key == VK_ESCAPE)
			{
				close();
				return true;
			}
			return false;
		}

		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override
		{
			if (message == WIN_VENDOR_SHOW_AT)
				MoveDialog(this, arg1);
			return 0;
		}

		// Cancel closes it; enter is taken.
		bool handle(int event) override
		{
			switch (event)
			{
			case USER_CANCEL:
				close();
				return true;
			case USER_ENTER:
				return true;
			}
			return false;
		}

		// Closed: the pause resumed, the dialog destroyed.
		void close()
		{
			Pause_Resume(paused);
			release_mouse();
			Win3D_Destroy(this);
		}

		bool paused;				// Pause_Suspend's answer
		TextControl* text;
	};

	class BlockingDialog : public WinControl
	{
	public:
		BlockingDialog()
		{
			mouseShown = true;
			Timing_Pause();
			win3DModalCount++;
		}

		~BlockingDialog() override
		{
			win3DModalCount--;
			Win3D_SetFocus(nullptr);
			Timing_Unpause();
		}

		// The arrow cursor, the game paused, the keys taken, the mouse area
		// over the screen.
		bool setup(Win3D* parent, MsgArg param) override
		{
			Mouse_SetCursor("Arrow", false);
			zOrder = 100;
			layer = DIALOG_LAYER;
			mouseShown = Pause_Suspend();
			Win3D_SetFocus(this);
			size = WinSize(2.0f, 2.0f, 0.0f);
			return WinControl::setup(parent, param);
		}

		void draw() override
		{
			NeuroNet_FlushControls();
			WinControl::draw();
		}

		bool mouseShown;			// Pause_Suspend's answer
	};

	class NN_Error : public WinControl, private Event::Handler
	{
	public:
		NN_Error()
		{
			Timing_Pause();
			win3DModalCount++;
		}

		~NN_Error() override
		{
			win3DModalCount--;
			Win3D_SetFocus(nullptr);
			KeyMap_RemoveHandler(this);
			Timing_Unpause();
		}

		// The frame, the text, the OK button and its text, the title; the
		// arrow cursor, the game paused, the keys taken (cancel, enter).
		bool setup(Win3D* parent, MsgArg param) override
		{
			Mouse_SetCursor("Arrow", false);
			create_static("Frame", "Interface\\NeuroNet\\errorexplanation.cmp", Vector(0.0f, 0.0f, -1.7f), nullptr,
				ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
			text = create_text("Text", "SubHeader", Vector(0.0f, 0.0f, -1.0f), nullptr, 0.53f, 0.1335f, 1.25f, 0, 1, 0,
				false);
			text->block->set_wrap(true);
			button = create_button("ErrorOkayButton", "ui_select_item", Vector(-0.012f, -0.075f, -1.0f),
				Vector(0.133f, 0.026f, 0.0f), false, false, 0, 0, 0);
			okText = create_text("ErrorOkayText", "ButtonText", Vector(-0.023f, -0.09f, -1.0f), nullptr, 0.158f,
				0.06f, 1.25f, IDS_OK, 1, 0, false);
			title = create_text("ErrorDialogTitle", "PageHeader", Vector(-0.231f, 0.117f, -1.0f), nullptr, 0.45f,
				0.06f, 1.2f, 1000, 1, 0, true);
			title->block->set_wrap(true);
			title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(PRODUCT_ERROR_TITLE), 0);
			zOrder = DIALOG_Z_ORDER;
			layer = DIALOG_LAYER;
			paused = Pause_Suspend();
			Win3D_SetFocus(this);
			KeyMap_PushHandler(this);
			add(USER_CANCEL);
			add(USER_ENTER);
			return WinControl::setup(parent, param);
		}

		void draw() override
		{
			NeuroNet_FlushControls();
			WinControl::draw();
		}

		// Escape or return closes it.
		bool on_key(int key, const WinKey& state) override
		{
			if (state.down && (key == VK_ESCAPE || key == VK_RETURN))
			{
				close();
				return true;
			}
			return false;
		}

		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override
		{
			switch (message)
			{
			case WIN_CLICKED:
				if (arg1 == reinterpret_cast<MsgArg>(button))
					close();
				break;
			case WIN_VENDOR_SHOW_AT:
				MoveDialog(this, arg1);
				break;
			}
			return 0;
		}

		// Cancel or enter closes it.
		bool handle(int event) override
		{
			switch (event)
			{
			case USER_CANCEL:
			case USER_ENTER:
				close();
				return true;
			}
			return false;
		}

		// Closed: the parent told (as a confirmation dialog's "no"), the pause
		// resumed, the dialog destroyed.
		void close()
		{
			if (parent != nullptr)
				parent->handle_command(CONFIRM_ANSWERED, 0, 0);
			Pause_Resume(paused);
			release_mouse();
			Win3D_Destroy(this);
		}

		bool paused;				// Pause_Suspend's answer
		TextControl* text;
		WireButtonControl* button;	// OK
		TextControl* okText;
		TextControl* title;			// the product's error title: hidden for an error, shown for a fatal one
	};

	class NN_Prompt : public WinControl, private Event::Handler
	{
	public:
		NN_Prompt()
		{
			win3DModalCount++;
		}

		~NN_Prompt() override
		{
			win3DModalCount--;
			Win3D_SetFocus(nullptr);
		}

		// The frame, the text window, for a text the edit box, the buttons of
		// the kind (OK; yes / no; the two choices), the close button; the keys
		// of the kind taken. param: a PromptSetup.
		bool setup(Win3D* parent, MsgArg param) override
		{
			if (!WinControl::setup(parent, 0))
				return false;

			const PromptSetup* prompt = reinterpret_cast<const PromptSetup*>(param);
			Mouse_SetCursor("Arrow", false);
			kind = prompt->kind;
			create_static("PromptFrame", "Interface\\NeuroNet\\errorexplanation.cmp", Vector(0.0f, 0.0f, -1.7f),
				nullptr, ORIGIN, false, false, false, true, true, false, true, 0, 0, false, ORIGIN);
			text = create_rich_text("PromptText", PROMPT_TEXT_WIDTH, PROMPT_TEXT_HEIGHT,
				Vector(PROMPT_TEXT_X, PROMPT_TEXT_Y, -1.0f), true);

			if (kind == PROMPT_TEXT)
				edit = static_cast<RichTextEditWin*>(Win3D_CreateWindow("PromptEdit", "RichTextEditWin", this, 0));
			if (edit != nullptr)
			{
				edit->set_size(PROMPT_EDIT_WIDTH, PROMPT_EDIT_HEIGHT);
				edit->set_position(Vector(PROMPT_EDIT_X, PROMPT_EDIT_Y, -1.0f));
				edit->set_outline(false);
				edit->set_password(true);
				edit->set_use_style(true);
				edit->set_ime(false);
				edit->get_style().nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
				RenderDisplayList& prefix = edit->get_prefix();
				prefix.nodes.clear();
				prefix.nodes.push_back(JustifyNode(JUSTIFY_CENTER));
				prefix.nodes.push_back(TextPtrNode(reinterpret_cast<const unsigned short*>(L" "), -1));
				edit->rebuild();
				edit->focus();
			}

			unsigned int firstTip = kind == PROMPT_TEXT ? IDS_OK_TIP : 0;
			if (prompt->firstTip != 0)
				firstTip = prompt->firstTip;
			unsigned int secondTip = prompt->secondTip;

			const Vector buttonSize(0.05f, 0.017f, 0.0f);
			if (kind == PROMPT_TEXT)
			{
				first = create_rich_text_button("PromptOk", "ui_select_item", Vector(0.0f, -0.065f, -1.0f), buttonSize,
					false, false, firstTip, IDS_OK, 0, 0);
			}
			else if (kind == PROMPT_YES_NO || kind == PROMPT_CHOICE)
			{
				// The choice's texts come from set_choice.
				bool yesNo = kind == PROMPT_YES_NO;
				first = create_rich_text_button("PromptYes", "ui_select_item", Vector(-0.07f, -0.065f, -1.0f),
					buttonSize, false, false, firstTip, yesNo ? IDS_YES : 0, 0, 0);
				second = create_rich_text_button("PromptNo", "ui_select_item", Vector(0.07f, -0.065f, -1.0f),
					buttonSize, false, false, secondTip, yesNo ? IDS_NO : 0, 0, 0);
			}

			cancel = create_button_control("PromptExit", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
				"ui_select_item", nullptr, Vector(0.345f, 0.105f, -1.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false,
				false, false, false, 0, 0, 0);
			zOrder = DIALOG_Z_ORDER;
			layer = DIALOG_LAYER;
			switch (kind)
			{
			case PROMPT_YES_NO:
				add(USER_YES);
				add(USER_NO);
				add(USER_CANCEL);
				break;
			case PROMPT_CHOICE:
				add(USER_CANCEL);
				break;
			}
			Win3D_SetFocus(this);
			return true;
		}

		void draw() override
		{
			NeuroNet_FlushControls();
			WinControl::draw();
		}

		// The edit box's return (OK) and escape (cancel).
		bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
		{
			switch (command)
			{
			case RICHTEXTEDIT_ENTER:
				close(ANSWER_YES);
				return true;
			case RICHTEXTEDIT_CANCEL:
				close(ANSWER_NO);
				return true;
			}
			return WinControl::handle_command(command, arg1, arg2);
		}

		// The buttons: close, the second (no, or the choice's second), the
		// first (OK / yes, or the choice's first).
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override
		{
			switch (message)
			{
			case WIN_CLICKED:
				if (arg1 == reinterpret_cast<MsgArg>(cancel))
					close(ANSWER_NO);
				else if (arg1 == reinterpret_cast<MsgArg>(second))
					close(kind == PROMPT_CHOICE ? ANSWER_SECOND : ANSWER_NO);
				else if (arg1 == reinterpret_cast<MsgArg>(first))
					close(kind == PROMPT_CHOICE ? ANSWER_FIRST : ANSWER_YES);
				break;
			case WIN_VENDOR_SHOW_AT:
				MoveDialog(this, arg1);
				break;
			}
			return 0;
		}

		bool handle(int event) override
		{
			switch (event)
			{
			case USER_YES:
				close(ANSWER_YES);
				return true;
			case USER_CANCEL:
			case USER_NO:
				close(ANSWER_NO);
				return true;
			}
			return false;
		}

		// The text: the string resource's infocard in the style.
		void set_text(unsigned int ids, unsigned int style)
		{
			if (text != nullptr && ids != 0)
			{
				RenderDisplayList list;
				list.nodes.push_back(StyleNode(style));
				if (RichText_ReadInfocard(ids, list))
				{
					text->clear();
					text->append(list);
				}
			}
		}

		// The text: a display list in the style.
		void set_text(const RenderDisplayList& list, unsigned int style)
		{
			if (text != nullptr)
			{
				text->clear();
				text->append(StyleNode(style));
				text->append(list);
			}
		}

		// The first (0) or the second (1) choice's text, centred.
		void set_choice(int which, const RenderDisplayList& list)
		{
			RichTextWireButtonControl* button = which == 0 ? first : which == 1 ? second : nullptr;
			if (button == nullptr)
				return;
			RichTextWin* buttonText = *button->richTextRef;
			buttonText->clear();
			buttonText->append(StyleNode(RICHTEXT_BUTTON_STYLE));
			buttonText->append(JustifyNode(JUSTIFY_CENTER));
			buttonText->append(list);
		}

		// The text entered kept, the answer given, the dialog closed.
		void close(int answer)
		{
			if (edit != nullptr && value != nullptr)
			{
				wchar_t buffer[1024];
				edit->get_text(buffer, 1024);
				*value = buffer;
			}
			if (result != nullptr)
				*result = answer;
			release_mouse();
			Win3D_Destroy(this);
		}

		int* result = nullptr;					// where the answer goes
		std::wstring* value = nullptr;			// where the text entered goes
		int kind = PROMPT_TEXT;
		RichTextWin* text = nullptr;
		RichTextEditWin* edit = nullptr;
		ButtonControl* cancel = nullptr;		// the close button
		RichTextWireButtonControl* second = nullptr;
		RichTextWireButtonControl* first = nullptr;
	};

	WINFACTORY<NN_NetworkOperation> networkOperationFactory("NN_NetworkOperation");
	WINFACTORY<BlockingDialog> blockingDialogFactory("BlockingDialog");
	WINFACTORY<NN_Error> errorFactory("NN_Error");
	WINFACTORY<NN_Prompt> promptFactory("NN_Prompt");

	// The error dialog under the parent, at the origin (nullptr: it could
	// not be made).
	NN_Error* CreateError(Win3D* parent)
	{
		NN_Error* dialog = static_cast<NN_Error*>(Win3D_CreateWindow("NN_Error", "NN_Error", parent, 0));
		if (dialog != nullptr)
			PlaceDialog(dialog);
		return dialog;
	}

	// The open prompt, or a new one of the setup, at the origin (nullptr:
	// it could not be made).
	NN_Prompt* OpenPrompt(const PromptSetup& setup)
	{
		Win3D* window = Win3D_FindByType("NN_Prompt");
		if (window == nullptr)
			window = Win3D_CreateWindow("NN_Prompt", "NN_Prompt", nullptr, reinterpret_cast<MsgArg>(&setup));
		NN_Prompt* prompt = static_cast<NN_Prompt*>(window);
		if (prompt != nullptr)
			PlaceDialog(prompt);
		return prompt;
	}

	// The loop of a prompt: until it closes the game time advanced, the
	// messages pumped, the server updated (online) or given its run
	// permission, the windows and the environment updated. False: the
	// program is quitting.
	bool WaitForPrompt(bool online)
	{
		int exitCode = 0;
		while (Win3D_FindByType("NN_Prompt") != nullptr)
		{
			Sleep(10);
			UpdateGameTime();
			if (!Main_PumpMessages(&exitCode))
				return false;
			if (online)
			{
				if (g_pServer != nullptr)
					g_pServer->Update();
			}
			else
			{
				WaitForClientRunPermission();
			}
			double dt = Timing_GetDelta();
			Win3D_Update(dt);
			if (currentEnvironment != nullptr)
				currentEnvironment->update(static_cast<float>(dt));
			if (!online)
				GiveServerRunPermission();
		}
		return true;
	}
}

void NN_GeneralDialogs_OpenNetworkOperation(unsigned int ids)
{
	if (Win3D_FindByType("NN_NetworkOperation") != nullptr)
		return;

	NN_NetworkOperation* dialog = static_cast<NN_NetworkOperation*>(
		Win3D_CreateWindow("NN_NetworkOperation", "NN_NetworkOperation", nullptr, 0));
	if (dialog != nullptr)
	{
		PlaceDialog(dialog);
		if (dialog->text != nullptr)
			dialog->text->set_text_resource(ids);
		dialog->capture_mouse();
	}
}

void NN_GeneralDialogs_CloseNetworkOperation()
{
	NN_NetworkOperation* dialog = static_cast<NN_NetworkOperation*>(Win3D_FindByType("NN_NetworkOperation"));
	if (dialog != nullptr)
		dialog->close();
}

bool NN_GeneralDialogs_IsNetworkOperationOpen()
{
	return Win3D_FindByType("NN_NetworkOperation") != nullptr;
}

void NN_GeneralDialogs_OpenError(unsigned int ids, Win3D* parent)
{
	if (Win3D_FindByType("NN_Error") != nullptr)
		return;

	NN_Error* dialog = CreateError(parent);
	if (dialog != nullptr)
	{
		if (dialog->title != nullptr)
			dialog->title->hide();
		if (dialog->text != nullptr)
			dialog->text->set_text_resource(ids);
		dialog->capture_mouse();
	}
}

Win3D* NN_GeneralDialogs_GetError()
{
	return Win3D_FindByType("NN_Error");
}

void NN_GeneralDialogs_ShowError(unsigned int ids, bool online, Win3D* parent)
{
	NN_GeneralDialogs_OpenError(ids, parent);

	// Until it closes: the messages pumped, the server updated (online) or
	// given its run permission, the windows updated and drawn.
	int exitCode = 0;
	while (Win3D_FindByType("NN_Error") != nullptr)
	{
		Sleep(10);
		if (!Main_PumpMessages(&exitCode))
			break;
		if (online)
		{
			if (g_pServer != nullptr)
				g_pServer->Update();
		}
		else
		{
			WaitForClientRunPermission();
		}
		Win3D_Update(Timing_GetDelta());
		if (RenderMgr_BeginScene())
		{
			Win3D_Draw();
			RenderMgr_EndScene();
			RenderMgr_SwapBuffers();
		}
		if (!online)
			GiveServerRunPermission();
	}
}

bool NN_GeneralDialogs_ShowFatalError(const char* message)
{
	if (Win3D_FindByType("NN_Error") != nullptr)
		return true;

	NN_Error* dialog = CreateError(nullptr);
	if (dialog != nullptr)
	{
		if (dialog->title != nullptr)
			dialog->title->show();
		wchar_t text[1024];
		mbstowcs(text, message, 1024);
		if (dialog->text != nullptr)
			dialog->text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		dialog->capture_mouse();
	}

	// Until it closes only the dialog is drawn.
	int exitCode = 0;
	Sleep(10);
	while (Main_PumpMessages(&exitCode))
	{
		Win3D_Update(Timing_GetDelta());
		Win3D* window = Win3D_FindByType("NN_Error");
		if (window == nullptr)
			break;
		if (RenderMgr_BeginScene())
		{
			Win3D_BeginDraw();
			window->draw();
			NeuroNet_FlushControls();
			Mouse_Update();
			RenderMgr_EndScene();
			RenderMgr_SwapBuffers();
		}
		Sleep(10);
	}
	return true;
}

bool NN_GeneralDialogs_PromptText(unsigned int ids, std::wstring* text, bool online, unsigned int okTip)
{
	PromptSetup setup = { okTip, 0, PROMPT_TEXT };
	int result = ANSWER_NO;
	NN_Prompt* prompt = OpenPrompt(setup);
	if (prompt != nullptr)
	{
		prompt->set_text(ids, STYLE_PROMPT);
		if (prompt->edit != nullptr)
			prompt->edit->set_text(text->c_str(), nullptr);
		prompt->value = text;
		prompt->result = &result;
		prompt->capture_mouse();
	}

	if (!WaitForPrompt(online))
		return false;
	return result == ANSWER_YES;
}

bool NN_GeneralDialogs_PromptYesNo(unsigned int ids, unsigned int style, bool online, int yesTip, int noTip)
{
	PromptSetup setup = { static_cast<unsigned int>(yesTip), static_cast<unsigned int>(noTip), PROMPT_YES_NO };
	int result = ANSWER_NO;
	NN_Prompt* prompt = OpenPrompt(setup);
	if (prompt != nullptr)
	{
		prompt->set_text(ids, style);
		prompt->result = &result;
		prompt->capture_mouse();
	}

	if (!WaitForPrompt(online))
		return false;
	return result == ANSWER_YES;
}

bool NN_GeneralDialogs_PromptChoice(RenderDisplayList* text, unsigned int style, RenderDisplayList* choice1,
	RenderDisplayList* choice2, int* choice, bool online)
{
	PromptSetup setup = { 0, 0, PROMPT_CHOICE };
	int result = ANSWER_NO;
	NN_Prompt* prompt = OpenPrompt(setup);
	if (prompt != nullptr)
	{
		prompt->set_text(*text, style);
		prompt->result = &result;
		prompt->set_choice(0, *choice1);
		prompt->set_choice(1, *choice2);
		prompt->capture_mouse();
	}

	if (!WaitForPrompt(online))
		return false;

	if (result == ANSWER_NO)
		return false;
	if (result == ANSWER_FIRST)
		*choice = 0;
	else if (result == ANSWER_SECOND)
		*choice = 1;
	return true;
}

void NN_GeneralDialogs_OpenBlocking()
{
	if (Win3D_FindByType("BlockingDialog") != nullptr)
		return;

	BlockingDialog* dialog = static_cast<BlockingDialog*>(
		Win3D_CreateWindow("BlockingDialog", "BlockingDialog", nullptr, 0));
	if (dialog != nullptr)
	{
		PlaceDialog(dialog);
		dialog->capture_mouse();
	}
}

void NN_GeneralDialogs_CloseBlocking()
{
	BlockingDialog* dialog = static_cast<BlockingDialog*>(Win3D_FindByType("BlockingDialog"));
	if (dialog != nullptr)
	{
		// The mouse is left hidden while a letterbox is on.
		if (Letterbox_IsOn())
			dialog->mouseShown = false;
		Pause_Resume(dialog->mouseShown);
		dialog->release_mouse();
		Win3D_Destroy(dialog);
	}
}
