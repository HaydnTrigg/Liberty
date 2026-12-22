use std::rc::Rc;

use crate::materials::freelancer::{
    BackdropMaterial, CloakMaterial, ColorizeMaterial, EngineGlowMaterial, EnvironmentMapMaterial,
    ExclusionZoneMaterial, GlassMaterial, HudAnimationMaterial, HudIconMaterial, NomadMaterial,
    PlanetWaterMaterial, ShadowMaterial, ThickWireMaterial, VisibleCounterMaterial, WireMaterial,
};
use crate::materials::shading::{
    AtmosphereMaterial, BtDetailMapMaterial, BtDetailMapTwoMaterial, DcDtEtMaterial,
    DetailMap2Dm1Msk2PassMaterial, DetailMapMaterial, EcEtMaterial, EcEtTwoMaterial,
    IllumDetailMapMaterial, LightMapMaterial, Masked2DetailMapMaterial, NebulaMaterial,
    NebulaTwoMaterial, NullMaterial, SinglePassMaterial, SinglePassTwoMaterial,
};
use crate::materials::{EyeMaterial, MaterialRef};

pub struct MaterialTypes;

impl MaterialTypes {
    pub fn create(type_name: &str) -> Option<MaterialRef> {
        let material: MaterialRef = match type_name {
            "SinglePassMaterial" => Rc::new(SinglePassMaterial::new()),
            "DcDtEcOcOt" => Rc::new(SinglePassMaterial::new()),
            "DcDtEcOcOtTwo" => Rc::new(SinglePassTwoMaterial::new()),
            "DcDtEc" => Rc::new(SinglePassMaterial::new()),
            "DcDtEcTwo" => Rc::new(SinglePassTwoMaterial::new()),
            "DcDtEt" => Rc::new(DcDtEtMaterial::new()),
            "DcDt" => Rc::new(SinglePassMaterial::new()),
            "DcDtTwo" => Rc::new(SinglePassTwoMaterial::new()),
            "DcDtOcOt" => Rc::new(SinglePassMaterial::new()),
            "DcDtOcOtTwo" => Rc::new(SinglePassTwoMaterial::new()),
            "EcEt" => Rc::new(EcEtMaterial::new()),
            "EcEtTwo" => Rc::new(EcEtTwoMaterial::new()),
            "AtmosphereMaterial" => Rc::new(AtmosphereMaterial::new()),
            "Nebula" => Rc::new(NebulaMaterial::new()),
            "NebulaTwo" => Rc::new(NebulaTwoMaterial::new()),
            "NullMaterial" => Rc::new(NullMaterial::new()),
            "LightMap" => Rc::new(LightMapMaterial::new()),
            "DetailMapMaterial" => Rc::new(DetailMapMaterial::new()),
            "DetailMap2Dm1Msk2PassMaterial" => Rc::new(DetailMap2Dm1Msk2PassMaterial::new()),
            "Masked2DetailMapMaterial" => Rc::new(Masked2DetailMapMaterial::new()),
            "IllumDetailMapMaterial" => Rc::new(IllumDetailMapMaterial::new()),
            "BtDetailMapMaterial" => Rc::new(BtDetailMapMaterial::new()),
            "BtDetailMapTwoMaterial" => Rc::new(BtDetailMapTwoMaterial::new()),

            "NomadMaterial" => Rc::new(NomadMaterial::new()),
            "NomadMaterialNoBendy" => Rc::new(NomadMaterial::new()),
            "HUDIconMaterial" => Rc::new(HudIconMaterial::new()),
            "HUDAnimMaterial" => Rc::new(HudAnimationMaterial::new()),
            "ColorizeMaterial" => Rc::new(ColorizeMaterial::new()),
            "CloakMaterial" => Rc::new(CloakMaterial::new()),
            "WireMaterial" => Rc::new(WireMaterial::new()),
            "WireMaterial2" => Rc::new(ThickWireMaterial::new()),
            "ExclusionZoneMaterial" => Rc::new(ExclusionZoneMaterial::new()),
            "GlassMaterial" => Rc::new(GlassMaterial::new()),
            "HighGlassMaterial" => Rc::new(GlassMaterial::new()),
            "GFGlassMaterial" => Rc::new(GlassMaterial::new()),
            "EnvMapMaterial" => Rc::new(EnvironmentMapMaterial::new()),
            "BackdropMaterial" => Rc::new(BackdropMaterial::new(true)),
            "StarsphereMaterial" => Rc::new(BackdropMaterial::new(false)),
            "ShadowMaterial" => Rc::new(ShadowMaterial::new()),
            "EngineGlowMaterial" => Rc::new(EngineGlowMaterial::new()),
            "VisibleCounterMaterial" => Rc::new(VisibleCounterMaterial::new()),
            "PlanetWaterMaterial" => Rc::new(PlanetWaterMaterial::new()),

            EyeMaterial::TYPE => Rc::new(EyeMaterial::new()),
            _ => return None,
        };
        Some(material)
    }
}
