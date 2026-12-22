use crate::bases::LocationMarket;
use crate::bases::MirrorDatabase;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::RoomId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocationBaseState {
    pub this: Weak<Self>,
    pub missions: Rc<MirrorDatabase<MissionVendorProperties>>,
    pub news: Rc<MirrorDatabase<NewsBroadcastProperties>>,
    pub market: Rc<LocationMarket>,
    pub start_room: Cell<RoomId>,
}

impl LocationBaseState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            missions: MirrorDatabase::new(),
            news: MirrorDatabase::new(),
            market: LocationMarket::new(),
            start_room: Cell::new(RoomId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
