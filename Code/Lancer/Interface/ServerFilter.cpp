#include <stdlib.h>
#include <windows.h>

#include <Common/JustifyNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>
#include <Core/TempStr.h>
#include <x86math/3dMath.h>

#include "LoginMgr.h"
#include "Main.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/Environment.h"
#include "nn/ToolTip.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/ServerFilter.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"

/*
 * Interface/ServerFilter.cpp
 *
 * The filter of the multiplayer server list and the dialog that edits it:
 * five rows of a check box (a toggle button) and a label (an infocard) - the
 * first row also has an edit box for the highest ping -, an OK and a close
 * button. The intro's server page runs it (ServerFilterDialog_Run) until it
 * is closed; the close button, the escape key and the edit box's escape put
 * the filter back as it was.
 */

namespace
{
	const char DIALOG_TYPE[] = "ServerFilterDialog";

	// The dialog's layout.
	constexpr float ROW_HEIGHT = 0.03f;
	constexpr float LABEL_WIDTH_SHORT = 0.28f;		// a row with an edit box
	constexpr float LABEL_WIDTH = 0.38f;
	constexpr float TITLE_X = -0.15f;
	constexpr float TITLE_Y = 0.19f;
	constexpr float TITLE_WIDTH = 0.3f;
	constexpr float TITLE_HEIGHT = 0.04f;
	constexpr float CHECK_X = -0.2f;
	constexpr float ROW_Z = 0.0f;
	constexpr float DATA_WIDTH = 0.1f;
	constexpr float LABEL_X = CHECK_X + 0.03f;
	constexpr float DATA_X = LABEL_X + LABEL_WIDTH_SHORT + 0.03f;

	// The dialog's texts: the title's infocard, the close button's tool tip,
	// the OK button's tool tip and its infocard.
	const unsigned int IDS_TITLE = 0x60079;			// "SELECT FILTER OPTIONS"
	const int IDS_ACCEPT = 0xBDB;					// "Accept"

	// The characters of the edit box.
	const int PING_LENGTH = 4;

	// What a row of the dialog is made of.
	struct FilterDesc
	{
		float y;					// the row
		float z;
		float checkX;				// the check box
		float labelX;				// the label's left edge
		float dataX;				// the edit box's left edge
		bool hasData;				// the row has an edit box (its label is shorter)
		unsigned int label;			// the label's infocard
		int toolTip;				// the check box's and the label's tool tip (a string resource)
	};

	// The rows, in the order of ServerFilterDialog::read: ping ("hide servers
	// with ping times above"), login ("never used"), version ("incompatible
	// builds"), password ("locked") and local network ("Internet servers").
	constexpr FilterDesc filters[] =
	{
		{ 0.12f, ROW_Z, CHECK_X, LABEL_X, 0.12f, true, 0x60078, 7000 },
		{ 0.06f, ROW_Z, CHECK_X, LABEL_X, DATA_X, false, 0x60074, 7001 },
		{ 0.0f, ROW_Z, CHECK_X, LABEL_X, DATA_X, false, 0x60073, 7002 },
		{ -0.06f, ROW_Z, CHECK_X, LABEL_X, DATA_X, false, 0x60077, 7004 },
		{ -0.12f, ROW_Z, CHECK_X, LABEL_X, DATA_X, false, 0x60075, 7005 }
	};

	constexpr int FILTER_COUNT = _countof(filters);

	// Numbers the rows' windows.
	int itemCount = 1;

	// A row of the dialog. Its windows are the dialog's children and go with
	// it.
	struct FilterItem
	{
		// The row's windows made under the dialog: the check box, the label
		// (the infocard, centred in the row's height) and, if the row has
		// one, the edit box (four characters, no IME, outlined).
		void init(WinControl* parent, const FilterDesc* desc);

		// The edit box takes the keys / gives them back.
		void focus()
		{
			if (data != nullptr)
			{
				data->focus();
			}
		}

		void unfocus()
		{
			if (data != nullptr)
			{
				data->unfocus(false);
			}
		}

		// A click: the edit box takes the keys if the mouse is on it or on
		// the label (true), else it gives them back.
		bool click()
		{
			if (data != nullptr)
			{
				data->unfocus(false);
				if (data->hit_test(Win3D_GetMousePosition()) || label->hit_test(Win3D_GetMousePosition()))
				{
					data->focus();
					return true;
				}
			}
			return false;
		}

		ToggleButtonControl* check = nullptr;
		RichTextWin* label = nullptr;
		RichTextEditWin* data = nullptr;		// (nullptr: none)
	};

	class ServerFilterDialog : public WinControl
	{
	public:
		// The background, the title, the two buttons and the rows; the filter
		// (param) kept and copied, its values shown, the mouse captured.
		bool setup(Win3D* parent, MsgArg param) override;
		// A click: the first row whose edit box takes it gets the keys.
		bool on_mouse_button(const WinEvent* event) override;
		// The escape key cancels.
		bool on_key(int key, const WinKey& state) override;
		// The edit box: return takes the ping, escape cancels.
		bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
		// The buttons (OK takes the controls' values, close puts the filter
		// back; both close the dialog), and a check box changed.
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		// The filter set from the controls (a check box's state 0 is "on").
		void read();
		// The controls set from the filter.
		void write();

		void close()
		{
			release_mouse();
			Win3D_Destroy(this);
		}

		// The filter as it was when the dialog opened.
		void restore()
		{
			*filter = saved;
		}

		RichTextWireButtonControl* okButton = nullptr;
		ButtonControl* cancelButton = nullptr;
		RichTextWin* title = nullptr;
		FilterItem items[FILTER_COUNT];
		ServerFilter* filter = nullptr;			// the filter the dialog edits
		ServerFilter saved;						// its copy from before
	};

	WINFACTORY<ServerFilterDialog> factory(DIALOG_TYPE);
}

ServerFilter::ServerFilter()
{
	filterPing = false;
	filterLogin = false;
	filterVersion = false;
	filterNewPlayers = false;
	filterPassword = false;
	filterLan = false;
	minPing = 0;
	maxPing = 1000;
	hasLogin = true;
	minVersion = clientVersion;
	maxVersion = clientVersion;
	allowNewPlayers = true;
	password = false;
	lan = true;
}

ServerFilter& ServerFilter::operator=(const ServerFilter& other)
{
	filterPing = other.filterPing;
	filterLogin = other.filterLogin;
	filterVersion = other.filterVersion;
	filterNewPlayers = other.filterNewPlayers;
	filterPassword = other.filterPassword;
	filterLan = other.filterLan;
	minPing = other.minPing;
	maxPing = other.maxPing;
	hasLogin = other.hasLogin;
	minVersion = other.minVersion;
	maxVersion = other.maxVersion;
	allowNewPlayers = other.allowNewPlayers;
	password = other.password;
	lan = other.lan;
	return *this;
}

bool ServerFilter::matches(const ServerInfo* server)
{
	if (filterPing && (server->ping > maxPing || server->ping < minPing))
	{
		return false;
	}
	if (filterLogin && loginMgr.HasLogin(server) != hasLogin)
	{
		return false;
	}
	if (filterVersion && (server->version > maxVersion || server->version < minVersion))
	{
		return false;
	}
	if (filterNewPlayers && server->allowNewPlayers != allowNewPlayers)
	{
		return false;
	}
	if (filterPassword && server->password != password)
	{
		return false;
	}
	if (filterLan && server->lan != lan)
	{
		return false;
	}
	return true;
}

void FilterItem::init(WinControl* parent, const FilterDesc* desc)
{
	check = parent->create_toggle_button(TempStr("FilterCheck%d", itemCount),
		"Interface\\NeuroNet\\Inventory\\check.3db", "Interface\\NeuroNet\\Inventory\\repairblackbox.3db",
		"ui_shipview_select", nullptr, Vector(desc->checkX, desc->y, desc->z), nullptr, Vector(0.012f, 0.012f, 0.0f),
		false, false, false, false, desc->toolTip, desc->toolTip);
	check->handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);

	label = static_cast<RichTextWin*>(Win3D_CreateWindow(TempStr("FilterLabel%d", itemCount), "RichTextWin", parent, 0));
	{
		RenderDisplayList text;
		RichText_ReadInfocard(desc->label, text);
		label->clear();
		label->append(StyleNode(RICHTEXT_LABEL_STYLE));
		label->append(text);
	}
	label->set_position(Vector(desc->labelX, ROW_HEIGHT * 0.5f + desc->y, desc->z) + parent->offset);
	label->set_size(desc->hasData ? LABEL_WIDTH_SHORT : LABEL_WIDTH, ROW_HEIGHT);
	label->get_tool_tip()->ids = desc->toolTip;
	label->set_has_tip(true);
	label->set_vertical_align(RICHTEXT_ALIGN_CENTER);

	if (desc->hasData)
	{
		data = static_cast<RichTextEditWin*>(Win3D_CreateWindow(TempStr("FilterData%d", itemCount), "RichTextEditWin",
			parent, 0));
		data->set_position(Vector(desc->dataX, ROW_HEIGHT * 0.5f + desc->y, desc->z) + parent->offset);
		data->set_size(DATA_WIDTH, ROW_HEIGHT);
		data->set_use_style(true);
		data->set_ime(false);
		data->get_style().nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		data->get_prefix().nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		data->get_prefix().nodes.push_back(TextNode(reinterpret_cast<const unsigned short*>(L" "), -1));
		data->set_max_length(PING_LENGTH);
		data->set_outline(true);
		data->set_outline_color(colorLightBlueAlpha);
		data->set_vertical_align(RICHTEXT_ALIGN_CENTER);
	}
	else
	{
		data = nullptr;
	}
	itemCount++;
}

void ServerFilterDialog::read()
{
	if (filter != nullptr)
	{
		int state;
		items[0].check->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		filter->filterPing = state == 0;
		items[1].check->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		filter->filterLogin = state == 0;
		items[2].check->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		filter->filterVersion = state == 0;
		items[3].check->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		filter->filterPassword = state == 0;
		items[4].check->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		filter->filterLan = state == 0;

		wchar_t text[16];
		items[0].data->get_text(text, _countof(text));
		filter->maxPing = _wtoi(text);
		filter->minPing = 0;
	}
}

void ServerFilterDialog::write()
{
	if (filter != nullptr)
	{
		items[0].check->handle_message(TOGGLE_SET_STATE, filter->filterPing, 0);
		items[1].check->handle_message(TOGGLE_SET_STATE, filter->filterLogin, 0);
		items[2].check->handle_message(TOGGLE_SET_STATE, filter->filterVersion, 0);
		items[3].check->handle_message(TOGGLE_SET_STATE, filter->filterPassword, 0);
		items[4].check->handle_message(TOGGLE_SET_STATE, filter->filterLan, 0);

		wchar_t text[16];
		_ultow(filter->maxPing, text, 10);
		items[0].data->set_text(text, nullptr);
	}
}

bool ServerFilterDialog::setup(Win3D* parent, MsgArg param)
{
	if (!WinControl::setup(parent, 0))
	{
		return false;
	}

	offset.z = -1.0f;
	set_model("Interface\\NeuroNet\\MISC_bigblackplane.3db", nullptr);
	create_static("Filter_BG", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp",
		offset + Vector(0.0f, 0.0f, 0.01f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false,
		true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));

	filter = reinterpret_cast<ServerFilter*>(param);
	saved = *filter;

	title = static_cast<RichTextWin*>(Win3D_CreateWindow("FilterTitle", "RichTextWin", this, 0));
	title->set_position(Vector(TITLE_X, TITLE_Y, 0.0f) + offset);
	title->set_size(TITLE_WIDTH, TITLE_HEIGHT);
	{
		RenderDisplayList text;
		RichText_ReadInfocard(IDS_TITLE, text);
		title->clear();
		title->append(StyleNode(RICHTEXT_TEXT_STYLE));
		title->append(StyleNode(RICHTEXT_TITLE_STYLE));
		title->append(text);
	}

	cancelButton = create_button_control("FilterCancel", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.225f, 0.175f, -1.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);
	okButton = create_rich_text_button("FilterOk", "ui_select_item", Vector(0.0f, -0.17f, -1.0f),
		Vector(0.05f, 0.017f, 0.0f), false, false, IDS_ACCEPT, IDS_OK, 0, 0);

	for (int i = 0; i < FILTER_COUNT; i++)
	{
		items[i].init(this, &filters[i]);
	}

	write();
	capture_mouse();
	items[0].focus();
	return true;
}

bool ServerFilterDialog::on_key(int key, const WinKey& state)
{
	if (!state.down && key == VK_ESCAPE)
	{
		restore();
		close();
		return true;
	}
	return false;
}

bool ServerFilterDialog::on_mouse_button(const WinEvent* event)
{
	if (event->type == WINEVENT_PRESSED)
	{
		for (int i = 0; i < FILTER_COUNT; i++)
		{
			if (items[i].click())
			{
				break;
			}
		}
	}
	return true;
}

bool ServerFilterDialog::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == RICHTEXTEDIT_ENTER)
	{
		if (items[0].data == reinterpret_cast<RichTextEditWin*>(arg1))
		{
			items[0].unfocus();
			read();
			return true;
		}
	}
	else if (command == RICHTEXTEDIT_CANCEL)
	{
		restore();
		close();
		return true;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

int ServerFilterDialog::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED)
	{
		if (arg1 == reinterpret_cast<MsgArg>(okButton))
		{
			read();
			close();
			return 0;
		}
		if (arg1 == reinterpret_cast<MsgArg>(cancelButton))
		{
			restore();
			close();
			return 0;
		}
	}
	else if (message == TOGGLE_CHANGED)
	{
		read();
		return 0;
	}
	return WinControl::handle_message(message, arg1, arg2);
}

bool ServerFilterDialog_Run(Win3D* parent, ServerFilter* filter)
{
	WinControl* dialog = static_cast<WinControl*>(Win3D_CreateWindow(DIALOG_TYPE, DIALOG_TYPE, parent,
		reinterpret_cast<MsgArg>(filter)));
	bool result = true;

	if (dialog != nullptr)
	{
		Vector position(0.0f, 0.0f, 0.0f);
		// (The vendors' message; this dialog leaves it to WinControl, which
		// ignores it.)
		dialog->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
		dialog->capture_mouse();

		// The game goes on while the dialog is open.
		int exitCode = 0;
		while (result && Win3D_FindByType(DIALOG_TYPE))
		{
			if (!Main_PumpMessages(&exitCode))
			{
				result = false;
			}
			else
			{
				double dt = Timing_GetDelta();
				Win3D_Update(dt);
				if (currentEnvironment != nullptr)
				{
					currentEnvironment->update(static_cast<float>(dt));
				}
			}
		}
	}
	return result;
}
