#pragma once

#ifndef LANCER_INTERFACE_SCROLLCONTROL_H
#define LANCER_INTERFACE_SCROLLCONTROL_H

#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"

/*
 * Interface/ScrollControl.h
 *
 * The neural net's scroll bar or slider made of four models - the back, the
 * two buttons (next, prev) and the thumb - each on a hardpoint of the
 * parent's model. The thumb moves between its two end positions with the
 * position in the range. WinControl::create_scroll_control makes one (init);
 * a window section gives the keys (named as the members) to setup(). It
 * takes and sends the scroll messages of Interface/UIScroll.h (the range and
 * the position as ints, the range swapped if needed, the position kept in
 * it) and the messages below.
 */

// ScrollControl's own messages (handle_message).
enum
{
	SCROLLCONTROL_GET_MAX		= 0x39,		// returns the last position
	SCROLLCONTROL_GET_MIN		= 0x3A,		// returns the first position
	SCROLLCONTROL_SET_PAGE_SIZE	= 0x3C,		// arg1: the step of a click on the back; arg2: a button's step (0: 1)
	SCROLLCONTROL_GET_PAGE_SIZE	= 0x3D		// returns the page size
};

struct ScrollControl : public WinControl
{
	ScrollControl();
	~ScrollControl() override;

	bool hit_test(const Vector& mouse) override;		// the mouse on one of the parts
	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;
	void draw() override;
	void on_mouse_over(const Vector& mouse) override;
	void on_mouse_enter(const Vector& mouse) override;	// the parts under the mouse
	void on_mouse_leave(const Vector& mouse) override;
	bool on_mouse_button(const WinEvent* event) override;
	void update_hardpoint() override;					// nothing
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	void move_hardpoint(const Vector& delta) override;	// every part's hardpoint moved

	// The thumb placed between its end positions (hidden when the range is
	// empty or the position outside it).
	void update_thumb();
	// Every part placed: its hardpoint's transform moved by its offset, the
	// control's position and offset.
	void place_parts();
	// Whether a click on the back at the screen point pages towards the first
	// position.
	void set_page_direction(unsigned int x, unsigned int y);
	// A page step towards the mouse, while the mouse is on that side of the
	// thumb.
	void page();
	// The position from the screen point the thumb is dragged to.
	void drag(unsigned int x, unsigned int y);
	// SCROLL_CHANGED to the parent's control.
	void notify();
	// WinControl::create_scroll_control's set-up (the arguments as the keys).
	void init(const char* backMesh, const Vector& backOffset, const char* backHp, const Vector& backMouse,
		bool backNoMeshRender, const char* nextbMesh, const Vector& nextbOffset, const char* nextbHp,
		const Vector& nextbMouse, bool nextbNoMeshRender, const char* prevbMesh, const Vector& prevbOffset,
		const char* prevbHp, const Vector& prevbMouse, bool prevbNoMeshRender, const char* thumbMesh,
		const Vector& thumbOffset0, const Vector& thumbOffset1, const char* thumbHp0, const char* thumbHp1,
		const Vector& thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize,
		bool sliderBehavior, bool zEnable);
	// A step towards the first / the last position (a button's line, the
	// back's page): the thumb placed and the parent told.
	void step_back(int step);
	void step_forward(int step);
	// A part's model loaded from the file and placed.
	void set_mesh(const char* file, Object3D& mesh, const Transform& transform);

	Object3D backMesh;				// back_mesh
	Vector backOffset;				// back_offset
	Transform backTransform;		// where the back is: backHp moved by the offsets and the position
	WinSize backMouse;				// back_mouse: the half extents of its mouse area
	bool backNoMeshRender;			// back_no_mesh_render
	Transform backHp;				// back_hp: the parent's hardpoint

	Object3D nextbMesh;				// nextb_mesh
	Vector nextbOffset;				// nextb_offset
	Transform nextbTransform;
	WinSize nextbMouse;				// nextb_mouse
	bool nextbNoMeshRender;			// nextb_no_mesh_render
	Transform nextbHp;				// nextb_hp

	Object3D prevbMesh;				// prevb_mesh
	Vector prevbOffset;				// prevb_offset
	Transform prevbTransform;
	WinSize prevbMouse;				// prevb_mouse
	bool prevbNoMeshRender;			// prevb_no_mesh_render
	Transform prevbHp;				// prevb_hp

	Object3D thumbMesh;				// thumb_mesh
	Transform thumbTransform0;		// the thumb at the first position
	Transform thumbTransform1;		// the thumb at the last position
	Vector thumbOffset0;			// thumb_offset0
	Vector thumbOffset1;			// thumb_offset1
	Transform thumbTransform;		// where the thumb is
	WinSize thumbMouse;				// thumb_mouse
	bool thumbNoMeshRender;			// thumb_no_mesh_render
	Transform thumbHp0;				// thumb_hp0
	Transform thumbHp1;				// thumb_hp1

	int minRange;					// min_range
	int maxRange;					// max_range
	int pageSize;					// page_size (1): the step of a click on the back
	int scrollPosition;				// the position in the range (SCROLL_SET_POS)
	int lineSize;					// the step of a button (1; SCROLLCONTROL_SET_PAGE_SIZE's arg2)
	bool sliderBehavior;			// slider_behavior: a click on the back drags the thumb there
	bool thumbVisible;				// the range is not empty and the position in it (update_thumb)
	float repeatTime;				// when a held button or the back stepped last (the total time)
	bool dragging;					// the thumb is dragged
	bool paging;					// the back is held
	bool nextbPressed;
	bool prevbPressed;
	bool thumbHover;				// the mouse is over the part (on_mouse_enter)
	bool nextbHover;
	bool prevbHover;
	bool pageBack;					// the back pages towards the first position (set_page_direction)
};

#endif // LANCER_INTERFACE_SCROLLCONTROL_H
