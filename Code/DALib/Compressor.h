#pragma once

#ifndef COMPRESSOR_H
#define COMPRESSOR_H

#include <zlib/zlib.h>

/*
 * Compressor.h
 *
 * zlib wrapper used to pack the DirectPlay message traffic: every block is a
 * complete zlib stream of its own. The server compresses what it sends
 * (CDPClientProxy), the client finds out by trying whether a block it
 * received is compressed (CDPClient).
 */

class Compressor
{
public:
	Compressor();
	~Compressor();

	Compressor(const Compressor&) = delete;
	Compressor& operator=(const Compressor&) = delete;

	// False when the result does not fit or the source is shorter than 32
	// bytes, which is not worth it.
	bool Compress(void* pSrc, uInt dwSrcSize, void* pDst, uInt dwDstSize);

	// False when the source is not a complete zlib stream or the result does
	// not fit.
	bool Decompress(void* pSrc, uInt dwSrcSize, void* pDst, uInt dwDstSize);

	// The number of bytes the last call wrote.
	uLong GetCompressedSize()
	{
		return m_dwCompressedSize;
	}

	uLong GetDecompressedSize()
	{
		return m_dwDecompressedSize;
	}

private:
	z_stream	m_deflate;
	z_stream	m_inflate;
	uLong		m_dwCompressedSize;
	uLong		m_dwDecompressedSize;
};

#endif // COMPRESSOR_H
