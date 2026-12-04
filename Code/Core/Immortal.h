#pragma once

#ifndef IMMORTAL_H
#define IMMORTAL_H

#include <new>
#include <utility>

/*
 * Immortal.h
 *
 * Immortal<T>: an object made on first use that is never destroyed. Declared
 * as a function-local static, it lives in static storage, so its memory is
 * zero-filled before the constructor runs exactly as for an ordinary static
 * object (members the constructor does not set start at 0), but no destructor
 * is registered for the end of the program: code that runs at exit (the
 * client's Main_Shutdown, an atexit handler) may still use it.
 *
 *     static Immortal<TypeSelect> typeSelect;
 *     return typeSelect.get();
 */

template <class T>
class Immortal
{
public:
	template <class... Args>
	explicit Immortal(Args&&... args)
	{
		new (storage) T(std::forward<Args>(args)...);
	}

	Immortal(const Immortal&) = delete;
	Immortal& operator=(const Immortal&) = delete;

	T& get()
	{
		return *reinterpret_cast<T*>(storage);
	}

	operator T&()
	{
		return get();
	}

private:
	alignas(T) unsigned char storage[sizeof(T)];
};

#endif // IMMORTAL_H
