#pragma once

#ifndef LANCER_INTERFACE_IMAGE_H
#define LANCER_INTERFACE_IMAGE_H

#include <DACOM/TSmartPointer.h>
#include <ximage/IBigImage.h>

/*
 * Interface/Image.h
 *
 * The full screen pictures of the intro and the loading screen
 * (Interface/Intro.cpp; the class names are the shipped ones): a .tga or a
 * .bmp shown through ximage.dll's BigImage, stretched over the screen.
 * main.cpp's start-up shows its startup screen with one;
 * Interface/LoadingScreen.cpp keeps one made by Intro_CreateImage.
 */

struct IImage
{
	virtual ~IImage()
	{
	}

	virtual bool load(const char* file) = 0;
	virtual void draw() = 0;
};

struct Image : public IImage
{
	Image()
	{
	}

	~Image() override;

	// By the file's extension (.bmp, else .tga); true if loaded (or one was
	// loaded already).
	bool load(const char* file) override;
	void draw() override;

	void release();
	bool load_bmp(const char* file);
	bool load_tga(const char* file);

	COMPTR<IBigImage> image;
};

#endif // LANCER_INTERFACE_IMAGE_H
