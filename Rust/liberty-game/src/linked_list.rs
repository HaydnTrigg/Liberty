use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

pub struct LinkedListNode<T> {
    value: RefCell<T>,
    next: RefCell<Option<Rc<LinkedListNode<T>>>>,
    previous: RefCell<Weak<LinkedListNode<T>>>,
    list: RefCell<Weak<ListState<T>>>,
}

impl<T: Clone> LinkedListNode<T> {
    pub fn value(&self) -> T {
        self.value.borrow().clone()
    }
}

impl<T> LinkedListNode<T> {
    pub fn new(value: T) -> Rc<LinkedListNode<T>> {
        Rc::new(LinkedListNode {
            value: RefCell::new(value),
            next: RefCell::new(None),
            previous: RefCell::new(Weak::new()),
            list: RefCell::new(Weak::new()),
        })
    }

    pub fn set_value(&self, value: T) {
        *self.value.borrow_mut() = value;
    }

    pub fn with_value<R>(&self, f: impl FnOnce(&mut T) -> R) -> R {
        f(&mut self.value.borrow_mut())
    }

    pub fn next(&self) -> Option<Rc<LinkedListNode<T>>> {
        self.next.borrow().clone()
    }

    pub fn previous(&self) -> Option<Rc<LinkedListNode<T>>> {
        self.previous.borrow().upgrade()
    }

    pub fn is_in_list(&self) -> bool {
        self.list.borrow().upgrade().is_some()
    }
}

struct ListState<T> {
    head: RefCell<Option<Rc<LinkedListNode<T>>>>,
    tail: RefCell<Weak<LinkedListNode<T>>>,
    count: Cell<i32>,
}

pub struct LinkedList<T> {
    state: Rc<ListState<T>>,
}

impl<T> Default for LinkedList<T> {
    fn default() -> Self {
        LinkedList::new()
    }
}

impl<T> LinkedList<T> {
    pub fn new() -> LinkedList<T> {
        LinkedList {
            state: Rc::new(ListState {
                head: RefCell::new(None),
                tail: RefCell::new(Weak::new()),
                count: Cell::new(0),
            }),
        }
    }

    pub fn count(&self) -> i32 {
        self.state.count.get()
    }

    pub fn first(&self) -> Option<Rc<LinkedListNode<T>>> {
        self.state.head.borrow().clone()
    }

    pub fn last(&self) -> Option<Rc<LinkedListNode<T>>> {
        self.state.tail.borrow().upgrade()
    }

    fn owns(&self, node: &LinkedListNode<T>) -> bool {
        node.list
            .borrow()
            .upgrade()
            .is_some_and(|list| Rc::ptr_eq(&list, &self.state))
    }

    fn adopt(&self, node: &Rc<LinkedListNode<T>>) {
        assert!(
            !node.is_in_list(),
            "The LinkedList node already belongs to a LinkedList."
        );
        *node.list.borrow_mut() = Rc::downgrade(&self.state);
        self.state.count.set(self.state.count.get() + 1);
    }

    fn link_after(&self, previous: Option<&Rc<LinkedListNode<T>>>, node: &Rc<LinkedListNode<T>>) {
        self.adopt(node);
        let next = match previous {
            Some(previous) => previous.next.borrow_mut().replace(node.clone()),
            None => self.state.head.borrow_mut().replace(node.clone()),
        };
        *node.previous.borrow_mut() = previous.map(Rc::downgrade).unwrap_or_default();
        match &next {
            Some(next) => *next.previous.borrow_mut() = Rc::downgrade(node),
            None => *self.state.tail.borrow_mut() = Rc::downgrade(node),
        }
        *node.next.borrow_mut() = next;
    }

    pub fn add_last(&self, value: T) -> Rc<LinkedListNode<T>> {
        let node = LinkedListNode::new(value);
        self.add_last_node(&node);
        node
    }

    pub fn add_last_node(&self, node: &Rc<LinkedListNode<T>>) {
        let last = self.last();
        self.link_after(last.as_ref(), node);
    }

    pub fn add_first(&self, value: T) -> Rc<LinkedListNode<T>> {
        let node = LinkedListNode::new(value);
        self.add_first_node(&node);
        node
    }

    pub fn add_first_node(&self, node: &Rc<LinkedListNode<T>>) {
        self.link_after(None, node);
    }

    pub fn add_before(&self, node: &Rc<LinkedListNode<T>>, value: T) -> Rc<LinkedListNode<T>> {
        assert!(
            self.owns(node),
            "The LinkedList node does not belong to current LinkedList."
        );
        let new_node = LinkedListNode::new(value);
        let previous = node.previous();
        self.link_after(previous.as_ref(), &new_node);
        new_node
    }

    pub fn add_after(&self, node: &Rc<LinkedListNode<T>>, value: T) -> Rc<LinkedListNode<T>> {
        assert!(
            self.owns(node),
            "The LinkedList node does not belong to current LinkedList."
        );
        let new_node = LinkedListNode::new(value);
        self.link_after(Some(node), &new_node);
        new_node
    }

    pub fn remove_node(&self, node: &Rc<LinkedListNode<T>>) {
        assert!(
            self.owns(node),
            "The LinkedList node does not belong to current LinkedList."
        );
        let next = node.next.borrow_mut().take();
        let previous = node.previous();
        match &previous {
            Some(previous) => *previous.next.borrow_mut() = next.clone(),
            None => *self.state.head.borrow_mut() = next.clone(),
        }
        match &next {
            Some(next) => {
                *next.previous.borrow_mut() =
                    previous.as_ref().map(Rc::downgrade).unwrap_or_default()
            }
            None => {
                *self.state.tail.borrow_mut() =
                    previous.as_ref().map(Rc::downgrade).unwrap_or_default()
            }
        }
        *node.previous.borrow_mut() = Weak::new();
        *node.list.borrow_mut() = Weak::new();
        self.state.count.set(self.state.count.get() - 1);
    }

    pub fn remove_first(&self) {
        let first = self.first().expect("The LinkedList is empty.");
        self.remove_node(&first);
    }

    pub fn remove_last(&self) {
        let last = self.last().expect("The LinkedList is empty.");
        self.remove_node(&last);
    }

    pub fn clear(&self) {
        while let Some(first) = self.first() {
            self.remove_node(&first);
        }
    }

    pub fn nodes(&self) -> Vec<Rc<LinkedListNode<T>>> {
        let mut nodes = Vec::new();
        let mut node = self.first();
        while let Some(current) = node {
            node = current.next();
            nodes.push(current);
        }
        nodes
    }

    pub fn find_by(&self, mut matches: impl FnMut(&T) -> bool) -> Option<Rc<LinkedListNode<T>>> {
        self.nodes()
            .into_iter()
            .find(|node| matches(&node.value.borrow()))
    }
}

impl<T: Clone> LinkedList<T> {
    pub fn values(&self) -> Vec<T> {
        self.nodes().iter().map(|node| node.value()).collect()
    }
}
