use crate::bases::DealerShipDescription;
use crate::bases::DealerShipObject;
use crate::bases::RoomObject;
use crate::bases::ShipDescription;
use crate::bases::ShipObject;
use crate::bases::SupportObject;
use crate::screens::Player;
use liberty_game::common::Archetype;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::ShipPlacementInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomShip {
    pub this: Weak<Self>,
    pub room: RefCell<Weak<RoomObject>>,
    pub place: RefCell<Rc<ShipPlacementInfo>>,
    pub ship: RefCell<Option<Rc<ShipObject>>>,
    pub dealer_ship: RefCell<Option<Rc<DealerShipObject>>>,
}

impl RoomShip {
    pub fn new(room: &Rc<RoomObject>, place: Rc<ShipPlacementInfo>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            room: RefCell::new(Rc::downgrade(room)),
            place: RefCell::new(place),
            ship: RefCell::new(None),
            dealer_ship: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn room(&self) -> Rc<RoomObject> {
        self.room.borrow().upgrade().expect("The room is gone.")
    }
    pub fn init(&self, owner: &Rc<RoomObject>, placement: Rc<ShipPlacementInfo>) {
        *self.room.borrow_mut() = Rc::downgrade(owner);
        *self.place.borrow_mut() = placement;
    }
    pub fn delete(&self) {
        let ship = self.ship.borrow().clone();
        if let Some(ship) = ship {
            ship.delete();
        }
        *self.ship.borrow_mut() = None;
        let dealer_ship = self.dealer_ship.borrow().clone();
        if let Some(dealer_ship) = dealer_ship {
            dealer_ship.delete();
        }
        *self.dealer_ship.borrow_mut() = None;
    }
    pub fn create_dealer_ship(&self, good: GoodId) {
        let package = GoodList::require(good);
        let place = self.place.borrow().clone();
        let description = DealerShipDescription::new(
            Archetype::require_ship(
                GoodList::require(package.hull_good_id.get())
                    .ship_archetype_id
                    .get(),
            ),
            package.loadout.clone(),
            place.csys.position.get(),
            place.csys.orientation.get(),
            true,
            place.csys.position.get().y,
        );
        let room = self.room();
        let dealer_ship = DealerShipObject::new(Some(&room), &description);
        *self.dealer_ship.borrow_mut() = Some(dealer_ship);
    }
    pub fn create_player_ship(&self) {
        let place = self.place.borrow().clone();
        let description = ShipDescription::new(
            Archetype::require_ship(Player::ship_archetype()),
            Player::equipment(),
            place.csys.position.get(),
            place.csys.orientation.get(),
            true,
            place.csys.position.get().y,
        );
        *description.launch_script.borrow_mut() = place.launching_script.borrow().clone();
        let room = self.room();
        let ship = ShipObject::new(Some(&room), &description);
        *self.ship.borrow_mut() = Some(ship);
    }
    pub fn play_script(&self) -> bool {
        let place = self.place.borrow().clone();
        let script = place.landing_script.borrow().clone();
        let ship = self.ship.borrow().clone();
        let (Some(script), Some(ship)) = (script, ship) else {
            return false;
        };
        ship.play_landing_script(Some(&script));
        true
    }
}
