use super::{
    FLBeamAppearance, FLBeamField, FLDustAppearance, FLDustField, FxAirField, FxAppearance,
    FxAppearanceKind, FxBasicAppearance, FxCollideField, FxConeEmitter, FxCubeEmitter, FxEmitter,
    FxEmitterShape, FxField, FxGravityField, FxMeshAppearance, FxNode, FxNodeKind, FxNodeRef,
    FxOrientedAppearance, FxParticleAppearance, FxPerpAppearance, FxRadialField, FxRectAppearance,
    FxSphereEmitter, FxTurbulenceField,
};

pub(crate) struct FxNodeClasses;

impl FxNodeClasses {
    fn emitter(shape: FxEmitterShape) -> Option<FxNodeRef> {
        Some(FxNode::new(FxNodeKind::Emitter(FxEmitter::new(shape))))
    }

    fn field(field: FxField) -> Option<FxNodeRef> {
        Some(FxNode::new(FxNodeKind::Field(field)))
    }

    fn appearance(kind: FxAppearanceKind) -> Option<FxNodeRef> {
        Some(FxNode::new(FxNodeKind::Appearance(FxAppearance::new(kind))))
    }

    pub fn try_create(class_name: &str) -> Option<Option<FxNodeRef>> {
        Some(match class_name {
            "FxNodeLibrary"
            | "FxAnimatedTransform"
            | "FxAnimatedSingle"
            | "FxRampSingle"
            | "FxRampColor"
            | "FxAnimatedSingleRamp"
            | "FxRampSingleRamp"
            | "FxRampColorRamp"
            | "FxEffectArchetype"
            | "FxEffect"
            | "FxEffectLibrary"
            | "FxNodePropertySet" => None,
            "FxNode" => Some(FxNode::new(FxNodeKind::Node)),
            "FxSphereEmitter" => Self::emitter(FxEmitterShape::Sphere(FxSphereEmitter::new())),
            "FxConeEmitter" => Self::emitter(FxEmitterShape::Cone(FxConeEmitter::new())),
            "FxCubeEmitter" => Self::emitter(FxEmitterShape::Cube(FxCubeEmitter::new())),
            "FxAirField" => Self::field(FxField::Air(FxAirField::new())),
            "FxGravityField" => Self::field(FxField::Gravity(FxGravityField::new())),
            "FxCollideField" | "FxColideField" => {
                Self::field(FxField::Collide(FxCollideField::new()))
            }
            "FxRadialField" => Self::field(FxField::Radial(FxRadialField::new())),
            "FxTurbulenceField" => Self::field(FxField::Turbulence(FxTurbulenceField::new())),
            "FLDustField" => Self::field(FxField::FLDust(FLDustField::new())),
            "FLBeamField" => Self::field(FxField::FLBeam(FLBeamField::new())),
            "FxBasicAppearance" => {
                Self::appearance(FxAppearanceKind::Basic(FxBasicAppearance::new()))
            }
            "FxParticleAppearance" => {
                Self::appearance(FxAppearanceKind::Particle(FxParticleAppearance::new()))
            }
            "FxRectAppearance" => Self::appearance(FxAppearanceKind::Rect(FxRectAppearance::new())),
            "FxPerpAppearance" => Self::appearance(FxAppearanceKind::Perp(FxPerpAppearance::new())),
            "FxMeshAppearance" => Self::appearance(FxAppearanceKind::Mesh(FxMeshAppearance::new())),
            "FxOrientedAppearance" => {
                Self::appearance(FxAppearanceKind::Oriented(FxOrientedAppearance::new()))
            }
            "FLDustAppearance" => {
                Self::appearance(FxAppearanceKind::FLDust(FLDustAppearance::new()))
            }
            "FLBeamAppearance" => {
                Self::appearance(FxAppearanceKind::FLBeam(FLBeamAppearance::new()))
            }
            _ => return None,
        })
    }
}
