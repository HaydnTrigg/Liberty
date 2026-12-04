#pragma once

#ifndef LANCER_NN_NN_SCANNER_H
#define LANCER_NN_NN_SCANNER_H

/*
 * nn/NN_Scanner.h
 *
 * The neural net's cargo scanner: an inventory window (NN_Scanner, private to
 * nn/NN_Scanner.cpp, derives from NN_Inventory) that lists the cargo of a
 * scanned ship. The HUD's target window opens it.
 */

class EquipDescList;

// The scanner opened with a ship's cargo and archetype - unless it may not
// open: no player's ship, a mission message or trade window open, the neural
// net up or one of its dialogs open, the game suspended, the letterbox on.
void NN_Scanner_Open(const EquipDescList& cargo, unsigned int archID);

#endif // LANCER_NN_NN_SCANNER_H
