#include "Compressor.h"

/*
 * Compressor.cpp
 *
 * zlib wrapper used to pack the DirectPlay message traffic.
 */

Compressor::Compressor()
{
	m_deflate.zalloc = Z_NULL;
	m_deflate.zfree = Z_NULL;
	m_deflate.opaque = Z_NULL;
	deflateInit(&m_deflate, 6);

	m_inflate.zalloc = Z_NULL;
	m_inflate.zfree = Z_NULL;
	m_inflate.opaque = Z_NULL;
	m_inflate.next_in = Z_NULL;
	m_inflate.avail_in = 0;
	inflateInit(&m_inflate);

	m_dwDecompressedSize = 0;
	m_dwCompressedSize = 0;
}

Compressor::~Compressor()
{
	deflateEnd(&m_deflate);
	inflateEnd(&m_inflate);
}

bool Compressor::Compress(void* pSrc, uInt dwSrcSize, void* pDst, uInt dwDstSize)
{
	if (dwSrcSize < 32)
	{
		return false;
	}

	m_deflate.next_in = (Bytef*)pSrc;
	m_deflate.avail_in = dwSrcSize;
	m_deflate.next_out = (Bytef*)pDst;
	m_deflate.avail_out = dwDstSize;

	const int result = deflate(&m_deflate, Z_FINISH);
	m_dwCompressedSize = m_deflate.total_out;
	deflateReset(&m_deflate);

	return result == Z_STREAM_END;
}

bool Compressor::Decompress(void* pSrc, uInt dwSrcSize, void* pDst, uInt dwDstSize)
{
	m_inflate.next_in = (Bytef*)pSrc;
	m_inflate.avail_in = dwSrcSize;
	m_inflate.next_out = (Bytef*)pDst;
	m_inflate.avail_out = dwDstSize;

	const int result = inflate(&m_inflate, Z_FINISH);
	m_dwDecompressedSize = m_inflate.total_out;
	inflateReset(&m_inflate);

	return result == Z_STREAM_END;
}
