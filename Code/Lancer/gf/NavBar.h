#pragma once

#ifndef LANCER_GF_NAVBAR_H
#define LANCER_GF_NAVBAR_H

/*
 * gf/NavBar.h
 *
 * The bases' navigation bar (gf/NavBar.cpp): the buttons of a base's rooms
 * and vendors. Its window is "NavBar"; the functions here act on the open
 * bar and do nothing without one.
 */

class CharacterObject;

// The bar opened (made unless it is open).
void NavBar_Open();

// The bar's window destroyed and the room's numbered controls deleted.
void NavBar_Close();

// The buttons' moves finished, the vendor entries back and the inventory's
// item shown (nn/NN_ShipTrader).
void NavBar_ShowInventoryItem(int item);

// The entry of that kind chosen (not while the bar is busy).
void NavBar_SelectEntry(int kind);

// A vendor's window closed: the first entry waiting for its panel opened
// (notify_vendors: the vendors' open windows are told first).
void NavBar_ResumePendingEntry(bool notify_vendors);

// The bar is open with a vendor's window over it (repair, ship dealer, news,
// mission vendor).
bool NavBar_IsVendorOpen();

// The bar's buttons still move or scale.
bool NavBar_IsAnimating();

// The repair entry (dis)abled.
void NavBar_SetRepairDisabled(bool disable);

// The entry of the dealer character's kind opened (false: none).
bool NavBar_OpenDealer(CharacterObject* character, int kind);

// The commodity entries back.
void NavBar_RestoreEntries();

#endif // LANCER_GF_NAVBAR_H
