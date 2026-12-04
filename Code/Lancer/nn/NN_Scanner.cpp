#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>

#include "cmn/Letterbox.h"
#include "cmn/Timing.h"
#include "Interface/Event.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "nn/NN_Inventory.h"
#include "nn/NN_Scanner.h"
#include "nn/NeuroNet.h"
#include "space/Space.h"

/*
 * nn/NN_Scanner.cpp
 *
 * The neural net's cargo scanner: the inventory window listing the cargo of
 * the scanned ship (the HUD's target window opens it with the target's
 * equipment and archetype). It closes - and does not open - while there is
 * no player's ship, a mission message or trade window is open, the neural
 * net is up, a dialog of the neural net is open, the game is suspended or
 * the letterbox is on; its close button and the cancel key close it.
 */

// The scanner: the inventory window with the scanned ship's cargo.
class NN_Scanner : public NN_Inventory, public Event::Handler
{
public:
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	bool is_scanner() override
	{
		return true;
	}

	bool handle(int event) override;

	EquipDescList cargo;		// the scanned ship's
};

namespace
{
	// The scanner's own messages.
	enum
	{
		SCANNER_SET_CARGO	= 0x49,		// arg1: the cargo (const EquipDescList *), arg2: the ship's archetype
		SCANNER_SHOW		= 0x4A		// the window shown
	};

	// The window's title (string resource).
	const int IDS_SCANNER_TITLE = 0xBCB;

	// Where the scanner opens.
	const Vector SCANNER_POSITION(0.0f, 0.076f, -1.288f);

	// The rows of the list.
	const unsigned int VISIBLE_ROWS = 5;

	WINFACTORY<NN_Scanner> factory("NN_Scanner");

	// The scanner may open / stay open.
	bool MayOpen()
	{
		return Space_GetPlayer() != nullptr && Win3D_Find("NeuroNetMissionMessage") == nullptr &&
			Win3D_Find("NN_Trade") == nullptr && !NeuroNet_IsWindowOpen() && !neuroNetDialogOpen &&
			!Timing_IsSuspended() && !Letterbox_IsOn();
	}
}

bool NN_Scanner::setup(Win3D* parent, MsgArg param)
{
	bool result = NN_Inventory::setup(parent, param);
	if (result)
	{
		// The inventory's controls the scanner does not use hidden.
		find_controls();
		if (title != nullptr)
			title->set_text_resource(IDS_SCANNER_TITLE);
		if (jettisonButton != nullptr)
			jettisonButton->handle_message(WIN_HIDE, 1, 0);
		if (cash != nullptr)
			cash->handle_message(WIN_HIDE, 1, 0);
		if (items.toggle != nullptr)
			items.toggle->handle_message(WIN_HIDE, 1, 0);
		if (cargoLabel != nullptr)
			cargoLabel->handle_message(WIN_HIDE, 1, 0);
		if (fullCargoBar != nullptr)
		{
			fullCargoBar->handle_message(WIN_HIDE, 1, 0);
			fullCargoBar = nullptr;
		}
		select_category(INVENTORY_COMMODITIES, true);
	}
	add(USER_CANCEL);
	return result;
}

void NN_Scanner::update()
{
	if (!MayOpen())
	{
		handle_command(WIN_COMMAND_HIDE, 0, 0);
		return;
	}

	Win3D::update();

	// The cargo listed; the first item listed is the one shown unless the
	// ship is.
	unsigned int listed = 0;
	const EquipDesc* found = nullptr;
	for (const EquipDesc& item : cargo.equip)
	{
		bool added = add_row(&listed, item.get_arch_id(), get_category(&item), item.get_count(), 0, 0, false,
			false, false, 1, 0, 0, false);
		if (found == nullptr && added)
			found = &item;
	}

	show_info(showShip ? items.archID : (found != nullptr ? found->get_arch_id() : 0), 0);
	update_rows(listed);

	if (listed != count)
	{
		// The list changed: nothing chosen, the scroll bar's range and
		// position, then the frame again.
		selected = -1;
		if (scrollBar != nullptr)
			scrollBar->handle_message(SCROLL_SET_RANGE, 0, listed - 1);
		if (first != 0 && first + VISIBLE_ROWS > listed)
		{
			if (listed > VISIBLE_ROWS)
				first = listed - VISIBLE_ROWS;
			else
				first = 0;
			if (scrollBar != nullptr)
				scrollBar->handle_message(SCROLL_SET_POS, first * 10, 0);
		}
		count = listed;
		update();
	}

	for (WinControl* damage : rowDamage)
		damage->hide();

	if (selected == -1)
		showShip = true;
}

int NN_Scanner::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			handle_command(WIN_COMMAND_HIDE, 0, 0);
			return 1;
		}
		break;

	case SCANNER_SET_CARGO:
		items.archID = static_cast<unsigned int>(arg2);
		cargo = *reinterpret_cast<const EquipDescList*>(arg1);
		update();
		break;

	case SCANNER_SHOW:
		show();
		break;
	}
	return NN_Inventory::handle_message(message, arg1, arg2);
}

bool NN_Scanner::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_HIDE)
	{
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_END_SCAN);
		close();
		return true;
	}
	return NN_Inventory::handle_command(command, arg1, arg2);
}

bool NN_Scanner::handle(int event)
{
	if (NeuroNet_IsUnavailable() || event != USER_CANCEL)
		return false;
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_END_SCAN);
	close();
	return true;
}

void NN_Scanner_Open(const EquipDescList& cargo, unsigned int archID)
{
	NeuroNet_CloseWindow();
	if (!MayOpen())
		return;

	Win3D* window = Win3D_CreateWindow("NN_Scanner", "NN_Scanner", nullptr, 0);
	if (window == nullptr)
		return;

	NN_Scanner* scanner = static_cast<NN_Scanner*>(window->as_control());
	if (scanner != nullptr)
	{
		scanner->move_to(SCANNER_POSITION);
		scanner->handle_message(SCANNER_SET_CARGO, reinterpret_cast<MsgArg>(&cargo), archID);
		scanner->handle_message(SCANNER_SHOW, 0, 0);
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_BEGIN_SCAN);
	}
}
