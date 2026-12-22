use crate::simulation::*;

pub trait MovementTypeExtensions {
    fn is_simulated(&self) -> bool;
    fn can_collide(&self) -> bool;
    fn is_moving(&self) -> bool;
}

impl MovementTypeExtensions for MovementType {
    fn is_simulated(&self) -> bool {
        *self < MovementType::NotSimulated
    }

    fn can_collide(&self) -> bool {
        matches!(
            self,
            MovementType::Moving
                | MovementType::Slow
                | MovementType::Calm
                | MovementType::StaticPhantom
                | MovementType::GetMinDistances
        )
    }

    fn is_moving(&self) -> bool {
        self.can_collide()
    }
}
