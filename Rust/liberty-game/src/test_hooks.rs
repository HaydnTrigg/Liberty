use crate::common::ObjectId;
use std::cell::RefCell;
use std::rc::Rc;

pub type ShipHandler = Rc<dyn Fn(ObjectId)>;
pub type ScanHandler = Rc<dyn Fn(ObjectId, bool)>;
pub type MunitionHitHandler = Rc<dyn Fn(ObjectId, ObjectId, u16)>;

thread_local! {
    static TEST_HOOKS_SHIP_LAUNCHED: RefCell<Vec<ShipHandler>> = RefCell::new(Vec::new());
    static TEST_HOOKS_SHIP_HAILED: RefCell<Vec<ShipHandler>> = RefCell::new(Vec::new());
    static TEST_HOOKS_SCAN_RESOLVED: RefCell<Vec<ScanHandler>> = RefCell::new(Vec::new());
    static TEST_HOOKS_MUNITION_HIT: RefCell<Vec<MunitionHitHandler>> = RefCell::new(Vec::new());
}

pub struct TestHooks;

impl TestHooks {
    pub fn add_ship_launched(handler: ShipHandler) {
        TEST_HOOKS_SHIP_LAUNCHED.with(|list| list.borrow_mut().push(handler));
    }
    pub fn remove_ship_launched(handler: &ShipHandler) {
        TEST_HOOKS_SHIP_LAUNCHED.with(|list| {
            let mut list = list.borrow_mut();
            if let Some(index) = list.iter().rposition(|item| Rc::ptr_eq(item, handler)) {
                list.remove(index);
            }
        });
    }
    pub fn ship_launched_handlers() -> Vec<ShipHandler> {
        TEST_HOOKS_SHIP_LAUNCHED.with(|list| list.borrow().clone())
    }
    pub fn add_ship_hailed(handler: ShipHandler) {
        TEST_HOOKS_SHIP_HAILED.with(|list| list.borrow_mut().push(handler));
    }
    pub fn remove_ship_hailed(handler: &ShipHandler) {
        TEST_HOOKS_SHIP_HAILED.with(|list| {
            let mut list = list.borrow_mut();
            if let Some(index) = list.iter().rposition(|item| Rc::ptr_eq(item, handler)) {
                list.remove(index);
            }
        });
    }
    pub fn ship_hailed_handlers() -> Vec<ShipHandler> {
        TEST_HOOKS_SHIP_HAILED.with(|list| list.borrow().clone())
    }
    pub fn add_scan_resolved(handler: ScanHandler) {
        TEST_HOOKS_SCAN_RESOLVED.with(|list| list.borrow_mut().push(handler));
    }
    pub fn remove_scan_resolved(handler: &ScanHandler) {
        TEST_HOOKS_SCAN_RESOLVED.with(|list| {
            let mut list = list.borrow_mut();
            if let Some(index) = list.iter().rposition(|item| Rc::ptr_eq(item, handler)) {
                list.remove(index);
            }
        });
    }
    pub fn scan_resolved_handlers() -> Vec<ScanHandler> {
        TEST_HOOKS_SCAN_RESOLVED.with(|list| list.borrow().clone())
    }
    pub fn add_munition_hit(handler: MunitionHitHandler) {
        TEST_HOOKS_MUNITION_HIT.with(|list| list.borrow_mut().push(handler));
    }
    pub fn remove_munition_hit(handler: &MunitionHitHandler) {
        TEST_HOOKS_MUNITION_HIT.with(|list| {
            let mut list = list.borrow_mut();
            if let Some(index) = list.iter().rposition(|item| Rc::ptr_eq(item, handler)) {
                list.remove(index);
            }
        });
    }
    pub fn munition_hit_handlers() -> Vec<MunitionHitHandler> {
        TEST_HOOKS_MUNITION_HIT.with(|list| list.borrow().clone())
    }
    pub fn raise_ship_launched(ship: ObjectId) {
        for handler in TestHooks::ship_launched_handlers() {
            handler(ship);
        }
    }
    pub fn raise_ship_hailed(ship: ObjectId) {
        for handler in TestHooks::ship_hailed_handlers() {
            handler(ship);
        }
    }
    pub fn raise_scan_resolved(ship: ObjectId, satisfied: bool) {
        for handler in TestHooks::scan_resolved_handlers() {
            handler(ship, satisfied);
        }
    }
    pub fn raise_munition_hit(attacker: ObjectId, target: ObjectId, sub_object: u16) {
        for handler in TestHooks::munition_hit_handlers() {
            handler(attacker, target, sub_object);
        }
    }
}
