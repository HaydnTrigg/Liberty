#pragma once

#ifndef METALIST_H
#define METALIST_H

#include "Common.h"

/*
 * MetaList.h
 *
 * The game's own doubly linked list of pointers. A MetaList does not own what
 * its nodes point to; an OwnerList deletes it when it frees its nodes. A list
 * made with use_heap keeps freed nodes for the next insertion. Lists are not
 * copied: copying one yields an empty list.
 *
 * Common.dll exports the instantiations for GoodDesc and
 * pub::SpaceObj::CargoDesc; every other module instantiates its own.
 */

template <class T>
class MetaNode
{
public:
	MetaNode<T>* next = nullptr;
	MetaNode<T>* prev = nullptr;
	T* data = nullptr;
};

template <class T>
class MetaList
{
public:
	MetaList(bool use_node_heap = false)
	{
		head = nullptr;
		tail = nullptr;
		heap = nullptr;
		use_heap = use_node_heap;
	}

	virtual ~MetaList()
	{
		free();
		free_heap();
	}

	void prepend(T* item)
	{
		MetaNode<T>* const node = alloc_node();
		node->next = head;
		node->prev = nullptr;
		node->data = item;
		if (head != nullptr)
		{
			head->prev = node;
		}
		else
		{
			tail = node;
		}
		head = node;
	}

	void append(T* item)
	{
		MetaNode<T>* const node = alloc_node();
		node->prev = tail;
		node->next = nullptr;
		node->data = item;
		if (tail != nullptr)
		{
			tail->next = node;
		}
		else
		{
			head = node;
		}
		tail = node;
	}

	// Moves the nodes of 'list' to the end of this one.
	void append(MetaList<T>& list)
	{
		if (list.head != nullptr)
		{
			if (tail != nullptr)
			{
				tail->next = list.head;
				list.head->prev = tail;
			}
			else
			{
				head = list.head;
			}
			tail = list.tail;
			list.tail = nullptr;
			list.head = nullptr;
		}
	}

	// Inserts after 'node'; at the front when 'node' is null.
	void insert_after(MetaNode<T>* node, T* item)
	{
		if (node == nullptr)
		{
			prepend(item);
		}
		else if (node == tail)
		{
			append(item);
		}
		else
		{
			MetaNode<T>* const created = alloc_node();
			created->data = item;
			created->prev = node;
			created->next = node->next;
			node->next = created;
			created->next->prev = created;
		}
	}

	// Frees 'node' and sets it to the node in front of it (null for the
	// first), so that traverse() continues with the node after it.
	void remove(MetaNode<T>*& node)
	{
		if (node == nullptr)
		{
			return;
		}
		if (node == head)
		{
			head = node->next;
			if (head != nullptr)
			{
				head->prev = nullptr;
			}
			else
			{
				tail = nullptr;
			}
		}
		else if (node == tail)
		{
			tail = node->prev;
			if (tail != nullptr)
			{
				tail->next = nullptr;
			}
			else
			{
				head = nullptr;
			}
		}
		else
		{
			node->prev->next = node->next;
			node->next->prev = node->prev;
		}
		MetaNode<T>* const prev = node->prev;
		free_node(node);
		node = prev;
	}

	// Steps to the next (or previous) node; from no node to the first (or
	// last). Returns false at the end.
	bool traverse(MetaNode<T>*& node, bool forward = true) const
	{
		if (node == nullptr)
		{
			node = forward ? head : tail;
		}
		else if (forward)
		{
			node = node->next;
		}
		else
		{
			node = node->prev;
		}
		return node != nullptr;
	}

	MetaNode<T>* get_head() const
	{
		return head;
	}

	MetaNode<T>* get_tail() const
	{
		return tail;
	}

	unsigned int count() const
	{
		unsigned int n = 0;
		for (MetaNode<T>* node = head; node != nullptr; node = node->next)
		{
			n++;
		}
		return n;
	}

	// Removes all nodes.
	void free()
	{
		MetaNode<T>* node = head;
		while (node != nullptr)
		{
			MetaNode<T>* const old = node;
			node = node->next;
			free_node(old);
		}
		head = nullptr;
		tail = nullptr;
	}

	// Gives the kept nodes back.
	void free_heap()
	{
		MetaNode<T>* node = heap;
		while (node != nullptr)
		{
			MetaNode<T>* const old = node;
			node = node->next;
			delete old;
		}
		heap = nullptr;
	}

protected:
	MetaList(const MetaList<T>&)
	{
		head = nullptr;
		tail = nullptr;
		heap = nullptr;
		use_heap = false;
	}

	void operator=(const MetaList<T>&)
	{
	}

	MetaNode<T>* alloc_node()
	{
		if (use_heap && heap != nullptr)
		{
			MetaNode<T>* const node = heap;
			heap = heap->next;
			return node;
		}
		return new MetaNode<T>;
	}

	void free_node(MetaNode<T>* node)
	{
		if (node == nullptr)
		{
			return;
		}
		if (use_heap)
		{
			node->next = heap;
			heap = node;
		}
		else
		{
			delete node;
		}
	}

	MetaNode<T>* head;
	MetaNode<T>* tail;
	bool use_heap;
	MetaNode<T>* heap;			// the kept nodes, linked by next
};

template <class T>
class OwnerList : public MetaList<T>
{
public:
	OwnerList()
	{
	}

	OwnerList(const OwnerList<T>& other) : MetaList<T>(other)
	{
	}

	OwnerList<T>& operator=(const OwnerList<T>&)
	{
		return *this;
	}

	virtual ~OwnerList()
	{
		free();
	}

	// Deletes what the nodes point to, and the nodes.
	void free()
	{
		MetaNode<T>* node = nullptr;
		while (this->traverse(node, true))
		{
			delete node->data;
			node->data = nullptr;
		}
		MetaList<T>::free();
	}
};

#endif // METALIST_H
