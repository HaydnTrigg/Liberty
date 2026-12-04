#pragma once

#ifndef MD5HASH_H
#define MD5HASH_H

#include "DALib.h"

/*
 * MD5Hash.h
 *
 * MD5 message digest (RSA Data Security, Inc. MD5 Message-Digest Algorithm).
 *
 * Feed the message with AddData(), finish with CalcValue(); the digest is
 * then in the state: GetStatePtr() are its 16 bytes, AsString() its four
 * words in hexadecimal ("%08x-%08x-%08x-%08x"). Note that this is not the
 * usual way of writing an MD5 digest: the bytes of each word come out
 * reversed.
 */

class DALIB_DEC MD5Hash
{
public:
	MD5Hash();
	virtual ~MD5Hash();

	unsigned char* GetStatePtr()
	{
		return (unsigned char*)m_state;
	}

	bool AddData(void* const pData, unsigned long dwSize);
	bool CalcValue();

	// The result is valid until the next call.
	const char* AsString();

	// Sets the digest from the form AsString() returns.
	void FromString(const char* pszHash);

	bool Compare(MD5Hash& other);

protected:
	void Transform(unsigned char* block);
	void Encode(unsigned char* output, unsigned long* input, unsigned long len);
	void Decode(unsigned long* output, unsigned char* input, unsigned long len);

	unsigned long	m_state[4];			// state (ABCD)
	unsigned long	m_count[2];			// number of bits, modulo 2^64 (lsb first)
	unsigned char	m_buffer[64];		// input buffer
	char			m_string[128];		// AsString() result
};

#endif // MD5HASH_H
