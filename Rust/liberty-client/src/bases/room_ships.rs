use crate::bases::LocationMarket;
use crate::bases::RoomObject;
use crate::bases::RoomShip;
use crate::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::PartName;
use liberty_game::common::ArchetypeId;
use liberty_game::common::Csys;
use liberty_game::common::GoodType;
use liberty_game::common::RtcSlider;
use liberty_game::common::ShipPlacementInfo;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ROOM_SHIPS_LANDING: Cell<bool> = Cell::new(Default::default());
}

#[derive(Default)]
pub struct RoomShips {
    pub this: Weak<Self>,
    pub ships: RefCell<Vec<Rc<RoomShip>>>,
    pub count: Cell<i32>,
    pub player: Cell<i32>,
}

impl RoomShips {
    pub fn static_landing() -> bool {
        ROOM_SHIPS_LANDING.with(Cell::get)
    }
    pub fn set_static_landing(value: bool) {
        ROOM_SHIPS_LANDING.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ships: RefCell::new(Default::default()),
            count: Cell::new(Default::default()),
            player: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn ship(&self, slot: i32) -> Rc<RoomShip> {
        self.ships.borrow()[slot as usize].clone()
    }
    fn find_slot(&self, accepts: fn(&ShipPlacementInfo) -> bool) -> i32 {
        for slot in 0..self.count.get() {
            let ship = self.ship(slot);
            if ship.ship.borrow().is_none()
                && ship.dealer_ship.borrow().is_none()
                && accepts(&ship.place.borrow())
            {
                return slot;
            }
        }
        -1
    }
    pub fn find_player_slot(&self) -> i32 {
        self.find_slot(|place| place.player.get())
    }
    pub fn find_sale_slot(&self) -> i32 {
        self.find_slot(|place| place.for_sale.get())
    }
    pub fn mount_instance(instance: &Rc<EngineInstance>, csys: &Rc<Csys>) {
        let hardpoint = instance
            .archetype()
            .try_get_hardpoint(&PartName::from_name("HpMount"));
        let (point, orientation) = hardpoint.map_or(
            (Vector::new(0.0, 0.0, 0.0), Matrix3::identity()),
            |hardpoint| (hardpoint.point, hardpoint.orientation),
        );
        let mount = Transform::new(orientation, point);
        instance.set_transform(csys.get_transform() * mount.inverse());
        instance.update_joints();
    }
    pub fn create_slots(&self, room: &Rc<RoomObject>) {
        let placements = room.room_data().ship_placements.clone();
        self.count.set(placements.count());
        {
            let mut ships = self.ships.borrow_mut();
            ships.truncate(self.count.get().max(0) as usize);
            while (ships.len() as i32) < self.count.get() {
                let place = placements.get(ships.len() as i32);
                ships.push(RoomShip::new(room, place));
            }
        }
        for slot in 0..self.count.get() {
            self.ship(slot).init(room, placements.get(slot));
        }
    }
    pub fn set_landing(landing: bool) {
        Self::set_static_landing(landing);
    }
    pub fn has_landing_script(&self) -> bool {
        if self.player.get() == -1 {
            return false;
        }
        let place = self.ship(self.player.get()).place.borrow().clone();
        place.landing_script.borrow().is_some()
    }
    pub fn play_landing_script(&self) -> bool {
        if !Self::static_landing() || self.player.get() == -1 {
            return false;
        }
        self.ship(self.player.get()).play_script()
    }
    pub fn init(&self, room: &Rc<RoomObject>, market: &Rc<LocationMarket>) {
        self.create_slots(room);
        self.player.set(self.find_player_slot());
        if self.player.get() != -1
            && Player::ship_archetype() != ArchetypeId::none()
            && RtcSlider::is_enabled(Some("player_ship"))
        {
            self.ship(self.player.get()).create_player_ship();
        }
        let mut goods = Vec::new();
        market.find_goods(&mut goods, GoodType::Ship);
        for good in goods {
            let slot = self.find_sale_slot();
            if slot != -1 {
                self.ship(slot).create_dealer_ship(good.entry.good_id.get());
            }
        }
    }
}
