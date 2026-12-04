#pragma once

#ifndef PACKETMATH_H
#define PACKETMATH_H

/*
 * PacketMath.h
 *
 * The vector and the quaternion as the packet classes hold them: they
 * construct to zero / identity (the game's Vector and Quaternion do not), and
 * they travel as their floats (12 / 16 bytes, w first). The stubs that fill
 * the packets and the handlers that read them copy component by component.
 */

struct PacketVector
{
	PacketVector() = default;

	PacketVector(float vx, float vy, float vz) : x(vx), y(vy), z(vz)
	{
	}

	float x = 0.0f;
	float y = 0.0f;
	float z = 0.0f;
};

struct PacketQuaternion
{
	PacketQuaternion() = default;

	PacketQuaternion(float qw, float qx, float qy, float qz) : w(qw), x(qx), y(qy), z(qz)
	{
	}

	float w = 1.0f;
	float x = 0.0f;
	float y = 0.0f;
	float z = 0.0f;
};

#endif // PACKETMATH_H
