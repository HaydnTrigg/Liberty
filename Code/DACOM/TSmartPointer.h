#ifndef TSMARTPOINTER_H
#define TSMARTPOINTER_H
//--------------------------------------------------------------------------//
//                                                                          //
//                              TSmartPointer.H                             //
//                                                                          //
//--------------------------------------------------------------------------//
/*
    $Author: Rmarr $
*/			    
//---------------------------------------------------------------------------
/*
	Use a smart pointer in place of a raw component pointer.

 */

#ifndef DACOM_H
#include "DACOM.h"
#endif

//-------------------------------------------------------------------
//-------------------------------------------------------------------
//-------------------------------------------------------------------
//
template <class Type>
class COMPTR
{
public:
	Type *ptr;

	COMPTR (void)
	{
		ptr = 0;
	}

	COMPTR (Type *_ptr)
	{
		if ((ptr = _ptr) != 0)
			ptr->AddRef();
	}

	COMPTR (const COMPTR<Type> & new_ptr)
	{
		if ((ptr = new_ptr.ptr) != 0)
			ptr->AddRef();
	}

	~COMPTR (void)
	{
		free();
	}

	void free (void)
	{
		if (ptr)
		{
			ptr->Release();
			ptr = 0;
		}
	}

	Type * operator = (Type *new_ptr)
	{
		if (ptr != new_ptr)
		{
			free();
			if ((ptr = new_ptr) != 0)
				ptr->AddRef();
		} 
		return (Type *) ptr;
	}

	const COMPTR & operator = (const COMPTR<Type> & new_ptr)
	{
		free();
		if ((ptr = new_ptr.ptr) != 0)
			ptr->AddRef();

		return *this;
	}

	operator void ** (void)
	{
		free();
		return (void **) &ptr;
	}

	operator Type ** (void)
	{
		free();
		return (Type **) &ptr;
	}
	
	operator Type * (void) const
	{
	 	return (Type *) ptr;
	}

	Type * operator -> (void) const
	{
	 	return (Type *) ptr;
	}

	// Compared with pointers only: any pointer type (converted as the language
	// converts pointers, so base classes are adjusted), or the null pointer
	// (nullptr, NULL, 0).
	template <class Other>
	bool operator == (Other *cmp) const
	{
		return (ptr == cmp);
	}

	template <class Other>
	bool operator != (Other *cmp) const
	{
		return (ptr != cmp);
	}

	bool operator == (std::nullptr_t) const
	{
		return (ptr == nullptr);
	}

	bool operator != (std::nullptr_t) const
	{
		return (ptr != nullptr);
	}

	// Non-const on purpose: for a non-const COMPTR it must win over the
	// non-const operator void** / Type** (which release the pointer) when the
	// COMPTR is tested as a condition.
	operator bool (void)
	{
		return (ptr != 0);
	}

	bool operator ! (void) const
	{
		return (ptr==0);
	}
};

#endif
