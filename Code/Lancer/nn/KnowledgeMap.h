#pragma once

#ifndef LANCER_NN_KNOWLEDGEMAP_H
#define LANCER_NN_KNOWLEDGEMAP_H

#include <Common/FmtStr.h>

/*
 * nn/KnowledgeMap.h
 *
 * The knowledge map: what the player learns by reading. Each string the
 * map knows names objects (systems, bases, factions ...) with visited state
 * flags; a text read by the player (a mission's, a news item's, a rollover)
 * marks the objects of its string and of its values' names as visited.
 */

// The map made (the neural net's set-up) and freed.
void KnowledgeMap_Create();
void KnowledgeMap_Destroy();

// The objects of a string learnt.
void KnowledgeMap_Learn(unsigned int string);
// The objects of a text learnt: of its string and of its values' names.
void KnowledgeMap_LearnText(const FmtStr& text);

// The first object a text tells of and its flags (false: none).
bool KnowledgeMap_FindObject(const FmtStr& text, int& id, unsigned char& flags);

#endif // LANCER_NN_KNOWLEDGEMAP_H
