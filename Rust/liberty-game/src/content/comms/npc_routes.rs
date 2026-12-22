use crate::common::ObjectId;
use crate::content::NpcShip;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::NothingBehavior;
use crate::content::meta_behaviors::PatrolBehavior;
use crate::content::meta_behaviors::RouteBehavior;
use crate::content::meta_behaviors::TradeBehavior;
use crate::content::meta_behaviors::WanderBehavior;
use std::any::Any;
use std::rc::Rc;

pub struct NpcRoutes;

impl NpcRoutes {
    pub fn get_route(npc: &Rc<NpcShip>, home: &mut ObjectId, destination: &mut ObjectId) {
        let mut home_base = None;
        let mut destination_base = None;
        npc.behavior
            .required()
            .get_route(home, destination, &mut home_base, &mut destination_base);
    }
    pub fn get_waypoints_left(npc: &Rc<NpcShip>) -> i32 {
        as_route_behavior(&npc.behavior.required()).get_waypoints_left()
    }
}

fn as_route_behavior(behavior: &Rc<dyn MetaBehavior>) -> Rc<dyn RouteBehavior> {
    let any = behavior.clone() as Rc<dyn Any>;
    let any = match any.downcast::<TradeBehavior>() {
        Ok(route) => return route,
        Err(any) => any,
    };
    let any = match any.downcast::<PatrolBehavior>() {
        Ok(route) => return route,
        Err(any) => any,
    };
    let any = match any.downcast::<WanderBehavior>() {
        Ok(route) => return route,
        Err(any) => any,
    };
    match any.downcast::<NothingBehavior>() {
        Ok(route) => route,
        Err(_) => panic!("Unable to cast object to type 'RouteBehavior'."),
    }
}
