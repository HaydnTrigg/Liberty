use crate::interface::Window3D;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LinkTreeBase<T: ?Sized> {
    pub parent: RefCell<Option<Weak<T>>>,
    pub next: RefCell<Option<Rc<T>>>,
    pub child: RefCell<Option<Rc<T>>>,
}

impl<T: ?Sized> Default for LinkTreeBase<T> {
    fn default() -> Self {
        Self::new()
    }
}

pub trait LinkTreeNode {
    fn link_tree_node(&self) -> &LinkTreeBase<Self>;
}

impl LinkTreeNode for dyn Window3D {
    fn link_tree_node(&self) -> &LinkTreeBase<Self> {
        &self.window3d_base().base
    }
}

impl<T: ?Sized> LinkTreeBase<T> {
    pub fn new() -> Self {
        Self {
            parent: RefCell::new(None),
            next: RefCell::new(None),
            child: RefCell::new(None),
        }
    }
}

impl<T: LinkTreeNode + ?Sized> LinkTreeBase<T> {
    pub fn link(&self, item: Rc<T>) {
        let mut last: Option<Rc<T>> = None;
        let mut node = self.child.borrow().clone();
        while let Some(current) = node {
            node = current.link_tree_node().next.borrow().clone();
            last = Some(current);
        }
        if let Some(last) = last {
            *last.link_tree_node().next.borrow_mut() = Some(item.clone());
            *item.link_tree_node().next.borrow_mut() = node;
        } else {
            let child = self.child.borrow().clone();
            *item.link_tree_node().next.borrow_mut() = child;
            *self.child.borrow_mut() = Some(item);
        }
    }

    pub fn unlink(&self, item: Option<&Rc<T>>) {
        let mut last: Option<Rc<T>> = None;
        let mut node = self.child.borrow().clone();
        while let Some(current) = node {
            let next = current.link_tree_node().next.borrow().clone();
            if item.is_some_and(|item| std::ptr::addr_eq(Rc::as_ptr(item), Rc::as_ptr(&current))) {
                match last {
                    Some(last) => *last.link_tree_node().next.borrow_mut() = next,
                    None => *self.child.borrow_mut() = next,
                }
                return;
            }
            last = Some(current);
            node = next;
        }
    }
}

pub trait LinkTree<T: ?Sized + 'static>: Any {
    fn link_tree_base(&self) -> &LinkTreeBase<T>;
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<T>>;
    fn link(&self, item: Rc<T>)
    where
        T: LinkTreeNode,
    {
        self.link_tree_base().link(item);
    }
    fn unlink(&self, item: Option<&Rc<T>>)
    where
        T: LinkTreeNode,
    {
        self.link_tree_base().unlink(item);
    }
}
