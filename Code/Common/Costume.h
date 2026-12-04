#pragma once

#ifndef COSTUME_H
#define COSTUME_H

#include "Common.h"

/*
 * Costume.h
 *
 * What a character wears: the ids of head, body and hands and up to eight
 * accessories. A new costume has no parts and no accessories; assigning one
 * copies only the accessories that are there.
 */

struct Costume
{
	Costume() : head(0), body(0), leftHand(0), rightHand(0), accessories(0)
	{
	}

	Costume(const Costume& other) = default;

	Costume& operator=(const Costume& other)
	{
		head = other.head;
		body = other.body;
		leftHand = other.leftHand;
		rightHand = other.rightHand;
		accessories = other.accessories;
		for (int i = 0; i < accessories; i++)
		{
			accessory[i] = other.accessory[i];
		}
		return *this;
	}

	// The same parts and the same accessories in the same order (as
	// Costume_is_equal).
	bool operator==(const Costume& other) const
	{
		if (head != other.head || body != other.body || leftHand != other.leftHand || rightHand != other.rightHand ||
			accessories != other.accessories)
		{
			return false;
		}
		for (int i = 0; i < accessories; i++)
		{
			if (accessory[i] != other.accessory[i])
			{
				return false;
			}
		}
		return true;
	}

	// Adds an accessory; returns its index. (There is no room check.)
	int add_accessory(unsigned int id)
	{
		accessory[accessories] = id;
		return accessories++;
	}

	unsigned int head;
	unsigned int body;
	unsigned int leftHand;
	unsigned int rightHand;
	unsigned int accessory[8];
	int accessories;
};

// Whether a part's gender fits the costume's: a part without one fits
// either way; the first gender given sets the costume's.
COMMON_DEC bool CostumeGenderAdjust(int* gender, int partGender);

COMMON_DEC bool Costume_is_equal(const Costume& a, const Costume& b);

#endif // COSTUME_H
