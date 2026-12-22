#![allow(non_snake_case, unused_variables, unused_parens, clippy::all)]
use super::special::*;
use liberty_game::common::AttackWeapons;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::FormattedTextNavigationMarker;
use liberty_game::common::LootPreference;
use liberty_game::common::ai::DirectionWeights;
use liberty_game::content::BaseObjective;
use liberty_game::content::BribeRecord;
use liberty_game::content::ControlledObjectComm;
use liberty_game::content::Dialog;
use liberty_game::content::DialogLine;
use liberty_game::content::DirectiveList;
use liberty_game::content::Formation;
use liberty_game::content::FormationPosition;
use liberty_game::content::GoodCount;
use liberty_game::content::IdsObjective;
use liberty_game::content::KnowRecord;
use liberty_game::content::MissionAmbientScene;
use liberty_game::content::MissionFormation;
use liberty_game::content::MissionInvulnerable;
use liberty_game::content::MissionLoot;
use liberty_game::content::MissionLootBase;
use liberty_game::content::MissionOwnedObject;
use liberty_game::content::MissionRandomEncounter;
use liberty_game::content::MissionReputationChangeRequest;
use liberty_game::content::MissionRtc;
use liberty_game::content::MissionShip;
use liberty_game::content::MissionShipBase;
use liberty_game::content::MissionSolar;
use liberty_game::content::MissionSolarBase;
use liberty_game::content::MissionStoredEncounter;
use liberty_game::content::MissionTimer;
use liberty_game::content::MissionVibe;
use liberty_game::content::MissionWingGroup;
use liberty_game::content::NavMarkerObjective;
use liberty_game::content::NpcCharacter;
use liberty_game::content::NpcCharacterBase;
use liberty_game::content::NpcMission;
use liberty_game::content::NumberObjective;
use liberty_game::content::ObjectObjective6;
use liberty_game::content::OwnedObjectiveList;
use liberty_game::content::RandomEncounterParameters;
use liberty_game::content::RandomEncounterParametersShipGroup;
use liberty_game::content::ReputationInstanceObjective;
use liberty_game::content::RumorRecord;
use liberty_game::content::SceneActor;
use liberty_game::content::SceneInfo;
use liberty_game::content::SceneString;
use liberty_game::content::SpaceAttackParameters;
use liberty_game::content::SpaceNpc;
use liberty_game::content::TextObjective;
use liberty_game::content::TradeLaneAttackParameters;
use liberty_game::content::TradeLaneException;
use liberty_game::content::bases::NpcRecord;
use liberty_game::content::directives::NpcAvoidanceDirective;
use liberty_game::content::directives::NpcBreakFormationDirective;
use liberty_game::content::directives::NpcCancelObjectiveDirective;
use liberty_game::content::directives::NpcDelayDirective;
use liberty_game::content::directives::NpcDirective;
use liberty_game::content::directives::NpcDockDirective;
use liberty_game::content::directives::NpcFaceDirective;
use liberty_game::content::directives::NpcFollowObjectDirective;
use liberty_game::content::directives::NpcFollowPlayerDirective;
use liberty_game::content::directives::NpcGotoPositionDirective;
use liberty_game::content::directives::NpcGotoShipDirective;
use liberty_game::content::directives::NpcGotoSplineDirective;
use liberty_game::content::directives::NpcGuideDirective;
use liberty_game::content::directives::NpcGuideShipDirective;
use liberty_game::content::directives::NpcIdleDirective;
use liberty_game::content::directives::NpcInstantTradelaneDirective;
use liberty_game::content::directives::NpcLaunchDirective;
use liberty_game::content::directives::NpcMakeNewFormationDirective;
use liberty_game::content::directives::NpcSetLifeTimeDirective;
use liberty_game::content::directives::NpcSetPriorityDirective;
use liberty_game::content::directives::NpcStayInRangeDirective;
use liberty_game::content::directives::NpcStayOutOfRangeDirective;
use liberty_game::content::directives::NpcTractorBeamDirective;
use liberty_game::content::directives::NpcTrailDirective;
use liberty_game::content::directives::NpcWaitForPlayerManeuverDirective;
use liberty_game::content::meta_behaviors::DockGuideDefinition;
use liberty_game::content::meta_behaviors::GotoGuideDefinitionBase;
use liberty_game::content::meta_behaviors::MetaBehaviorDefinition;
use liberty_game::content::mission_scripts::ActivateTriggerAction;
use liberty_game::content::mission_scripts::AddAmbientAction;
use liberty_game::content::mission_scripts::AddCutsceneAction;
use liberty_game::content::mission_scripts::AdjustAccountAction;
use liberty_game::content::mission_scripts::AdjustHealthAction;
use liberty_game::content::mission_scripts::BaseEnterCondition;
use liberty_game::content::mission_scripts::BaseExitCondition;
use liberty_game::content::mission_scripts::CallThornAction;
use liberty_game::content::mission_scripts::CargoScannedCondition;
use liberty_game::content::mission_scripts::ChangeStateAction;
use liberty_game::content::mission_scripts::CharacterSelectCondition;
use liberty_game::content::mission_scripts::CloakAction;
use liberty_game::content::mission_scripts::CommCompleteCondition;
use liberty_game::content::mission_scripts::CompareToPlaneCondition;
use liberty_game::content::mission_scripts::CutsceneDoneCondition;
use liberty_game::content::mission_scripts::DeactivateTriggerAction;
use liberty_game::content::mission_scripts::DebugMessageAction;
use liberty_game::content::mission_scripts::DestroyAction;
use liberty_game::content::mission_scripts::DestroyedCondition;
use liberty_game::content::mission_scripts::DisableEncounterAction;
use liberty_game::content::mission_scripts::DisableFriendlyFireAction;
use liberty_game::content::mission_scripts::DisableTradelaneAction;
use liberty_game::content::mission_scripts::DistanceCircleCondition;
use liberty_game::content::mission_scripts::DistanceToPositionCondition;
use liberty_game::content::mission_scripts::DistanceToPositionLabelCondition;
use liberty_game::content::mission_scripts::DistanceToShipCondition;
use liberty_game::content::mission_scripts::DockRequestAction;
use liberty_game::content::mission_scripts::EnableEncounterAction;
use liberty_game::content::mission_scripts::EnableManeuverAction;
use liberty_game::content::mission_scripts::EncounterLaunchedCondition;
use liberty_game::content::mission_scripts::EtherCommAction;
use liberty_game::content::mission_scripts::ForceLandAction;
use liberty_game::content::mission_scripts::GcsClampAction;
use liberty_game::content::mission_scripts::GiveMetaBehaviorAction;
use liberty_game::content::mission_scripts::GiveNeuroNetObjectivesAction;
use liberty_game::content::mission_scripts::GiveObjectiveListAction;
use liberty_game::content::mission_scripts::HasMissionCondition;
use liberty_game::content::mission_scripts::HealthDecreasedCondition;
use liberty_game::content::mission_scripts::HostileClampAction;
use liberty_game::content::mission_scripts::InSpaceCondition;
use liberty_game::content::mission_scripts::InTradelaneCondition;
use liberty_game::content::mission_scripts::InZoneCondition;
use liberty_game::content::mission_scripts::InvulnerableAction;
use liberty_game::content::mission_scripts::JumpInCompleteCondition;
use liberty_game::content::mission_scripts::JumperAction;
use liberty_game::content::mission_scripts::JumpgateActivatedCondition;
use liberty_game::content::mission_scripts::LaunchCompleteCondition;
use liberty_game::content::mission_scripts::LightFuseAction;
use liberty_game::content::mission_scripts::LocationEnterCondition;
use liberty_game::content::mission_scripts::LocationExitCondition;
use liberty_game::content::mission_scripts::LockDockAction;
use liberty_game::content::mission_scripts::LockManeuversAction;
use liberty_game::content::mission_scripts::LootAcquiredCondition;
use liberty_game::content::mission_scripts::MarkObjectAction;
use liberty_game::content::mission_scripts::MissionDistanceNag;
use liberty_game::content::mission_scripts::MissionGreetNag;
use liberty_game::content::mission_scripts::MissionNag;
use liberty_game::content::mission_scripts::MissionNagList;
use liberty_game::content::mission_scripts::MissionResponseCondition;
use liberty_game::content::mission_scripts::MissionTrigger;
use liberty_game::content::mission_scripts::MovePlayerAction;
use liberty_game::content::mission_scripts::NagClampAction;
use liberty_game::content::mission_scripts::NagDistanceLeavingAction;
use liberty_game::content::mission_scripts::NagDistanceTowardsAction;
use liberty_game::content::mission_scripts::NagGreetAction;
use liberty_game::content::mission_scripts::NagOffAction;
use liberty_game::content::mission_scripts::NeuroNetIdsAction;
use liberty_game::content::mission_scripts::NeuroNetPathAction;
use liberty_game::content::mission_scripts::NpcSystemEnterCondition;
use liberty_game::content::mission_scripts::NpcSystemEntry;
use liberty_game::content::mission_scripts::NpcSystemExitCondition;
use liberty_game::content::mission_scripts::PilotParametersAction;
use liberty_game::content::mission_scripts::PlayMusicAction;
use liberty_game::content::mission_scripts::PlayNeuroNetAction;
use liberty_game::content::mission_scripts::PlaySoundEffectAction;
use liberty_game::content::mission_scripts::PlayerCanDockAction;
use liberty_game::content::mission_scripts::PlayerCanTradelaneAction;
use liberty_game::content::mission_scripts::PlayerEnemyClampAction;
use liberty_game::content::mission_scripts::PlayerFormationAction;
use liberty_game::content::mission_scripts::PlayerLaunchCondition;
use liberty_game::content::mission_scripts::PlayerManeuverCondition;
use liberty_game::content::mission_scripts::PlayerObjectIdleAction;
use liberty_game::content::mission_scripts::PopUpDialogAction;
use liberty_game::content::mission_scripts::PopUpDialogCondition;
use liberty_game::content::mission_scripts::ProjectileHitCondition;
use liberty_game::content::mission_scripts::ProjectileHitShipToLabelCondition;
use liberty_game::content::mission_scripts::RandomPopulationAction;
use liberty_game::content::mission_scripts::RandomPopulationAttackClampAction;
use liberty_game::content::mission_scripts::RandomPopulationSphereAction;
use liberty_game::content::mission_scripts::RandomPopulationTradelaneAttacksAction;
use liberty_game::content::mission_scripts::RelocateFormationAction;
use liberty_game::content::mission_scripts::RelocateShipAction;
use liberty_game::content::mission_scripts::RemoveAmbientAction;
use liberty_game::content::mission_scripts::RemoveCargoAction;
use liberty_game::content::mission_scripts::RemoveCutsceneAction;
use liberty_game::content::mission_scripts::ReputationChangeRequestAction;
use liberty_game::content::mission_scripts::RevertCameraAction;
use liberty_game::content::mission_scripts::RumorHeardCondition;
use liberty_game::content::mission_scripts::SaveAction;
use liberty_game::content::mission_scripts::SendCommAction;
use liberty_game::content::mission_scripts::SetFleeAction;
use liberty_game::content::mission_scripts::SetInitialPlayerPositionAction;
use liberty_game::content::mission_scripts::SetLifetimeAction;
use liberty_game::content::mission_scripts::SetNeuroNetHiddenAction;
use liberty_game::content::mission_scripts::SetNeuroNetObjectiveAction;
use liberty_game::content::mission_scripts::SetNeuroNetStateAction;
use liberty_game::content::mission_scripts::SetOfferAction;
use liberty_game::content::mission_scripts::SetOrientationAction;
use liberty_game::content::mission_scripts::SetPriorityAction;
use liberty_game::content::mission_scripts::SetReputationAction;
use liberty_game::content::mission_scripts::SetShipAndLoadoutAction;
use liberty_game::content::mission_scripts::SetTitleAction;
use liberty_game::content::mission_scripts::SetVibeAction;
use liberty_game::content::mission_scripts::SetVibeLabelAction;
use liberty_game::content::mission_scripts::SetVibeLabelToShipAction;
use liberty_game::content::mission_scripts::SetVibeOfferBaseHackAction;
use liberty_game::content::mission_scripts::SetVibeShipToLabelAction;
use liberty_game::content::mission_scripts::SpaceEnterCondition;
use liberty_game::content::mission_scripts::SpaceExitCondition;
use liberty_game::content::mission_scripts::SpawnFormationAction;
use liberty_game::content::mission_scripts::SpawnLootAction;
use liberty_game::content::mission_scripts::SpawnShipAction;
use liberty_game::content::mission_scripts::SpawnShipRelativeAction;
use liberty_game::content::mission_scripts::SpawnSolarAction;
use liberty_game::content::mission_scripts::StartDialogAction;
use liberty_game::content::mission_scripts::StaticCameraAction;
use liberty_game::content::mission_scripts::SystemEnterCondition;
use liberty_game::content::mission_scripts::SystemExitCondition;
use liberty_game::content::mission_scripts::TetherBrokeCondition;
use liberty_game::content::mission_scripts::TimerCondition;
use liberty_game::content::mission_scripts::TradelaneEnteredCondition;
use liberty_game::content::mission_scripts::TradelaneExitedCondition;
use liberty_game::content::mission_scripts::TriggerAction;
use liberty_game::content::mission_scripts::TriggerCondition;
use liberty_game::content::mission_scripts::TrueCondition;
use liberty_game::content::mission_scripts::WatchTriggerCondition;
use liberty_game::content::mission_scripts::WatchVibeCondition;
use liberty_game::content::missions::Mission01a;
use liberty_game::content::missions::Mission01b;
use liberty_game::content::missions::Mission02;
use liberty_game::content::missions::Mission03;
use liberty_game::content::missions::Mission04;
use liberty_game::content::missions::Mission05;
use liberty_game::content::missions::Mission06;
use liberty_game::content::missions::Mission07;
use liberty_game::content::missions::Mission08;
use liberty_game::content::missions::Mission09;
use liberty_game::content::missions::Mission10;
use liberty_game::content::missions::Mission11;
use liberty_game::content::missions::Mission12;
use liberty_game::content::missions::Mission13;
use liberty_game::content::missions::MissionNavPath;
use liberty_game::content::missions::MissionObjective;
use liberty_game::content::missions::MissionPlayer;
use liberty_game::content::missions::ObjectObjectiveBase;
use liberty_game::server::ClientAudioMusicSet;
use liberty_game::server::DialogButtons;
use liberty_game::server::ObjectiveState;
use liberty_game::server::ShipAiDelayDirective;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiFaceDirective;
use liberty_game::server::ShipAiFollowDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiGuideDirective;
use liberty_game::server::ShipAiIdleDirective;
use liberty_game::server::ShipAiInstantTradelaneDirective;
use liberty_game::server::ShipAiLaunchDirective;
use liberty_game::server::ShipAiPathSpline;
use liberty_game::server::ShipAiPersonality;
use liberty_game::server::ShipAiPersonalityBuzzHeadTowardUse;
use liberty_game::server::ShipAiPersonalityBuzzPassByUse;
use liberty_game::server::ShipAiPersonalityCountermeasureUse;
use liberty_game::server::ShipAiPersonalityDamageReactionSettings;
use liberty_game::server::ShipAiPersonalityEngineKillUse;
use liberty_game::server::ShipAiPersonalityEvadeBreakUse;
use liberty_game::server::ShipAiPersonalityEvadeDodgeUse;
use liberty_game::server::ShipAiPersonalityFormationUse;
use liberty_game::server::ShipAiPersonalityGunUse;
use liberty_game::server::ShipAiPersonalityJobSettings;
use liberty_game::server::ShipAiPersonalityJobSettingsAttackOrder;
use liberty_game::server::ShipAiPersonalityMineUse;
use liberty_game::server::ShipAiPersonalityMissileReactionSettings;
use liberty_game::server::ShipAiPersonalityMissileUse;
use liberty_game::server::ShipAiPersonalityRepairUse;
use liberty_game::server::ShipAiPersonalityStrafeUse;
use liberty_game::server::ShipAiPersonalityTrailUse;
use liberty_game::server::ShipAiSetFlagParameters;
use liberty_game::server::ShipAiSetZoneBehaviorParameters;
use liberty_game::server::ShipAiTractorBeamDirective;
use liberty_game::server::ShipAiTrailDirective;
use liberty_game::server::ShipAiWaitForPlayerManeuverDirective;
use liberty_game::server::players::PlayerMissionObjective;
use liberty_game::server::space::SpaceObjectsLootInfo;
use std::any::Any;
use std::rc::Rc;

pub fn s_Mission01a(v: &Mission01a, o: &mut String) {
    o.push_str("Mission01a{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v1) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v1.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v1.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v2 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v3) in (&*v2).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v3), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v4 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v4) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v5 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v6) in (&*v5).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v6));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v7 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v7) { "true" } else { "false" });
    o.push_str(" docked=");
    let v8 = (&v.docked).get();
    o.push_str(if *(&v8) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v9 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v10) in (&*v9).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v10, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v11 = (&v.base.base.ended).get();
    o.push_str(if *(&v11) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v12 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v13) in (&*v12).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v13), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v14 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v15) in (&*v14).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v15));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v16 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v16).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v17 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v18) in (&*v17).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v18), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v19 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v19), o);
    o.push_str(" jump_in_timer=");
    let v20 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v20).to_bits()));
    o.push_str(" jump_system=");
    let v21 = (&v.base.base.jump_system).get();
    sp_SystemId((&v21), o);
    o.push_str(" jumpers=");
    {
        let v22 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v23) in (&*v22).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v23), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v24 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v24) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v25 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v26) in (&*v25).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v26, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v27 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v28) in (&*v27).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v28));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v29 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v30, v31)) in (&*v29).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v30));
            o.push_str(", ");
            o.push('[');
            for (i, v32) in v31.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v32, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v33 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v33).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v34 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v34).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v35 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v36, v37)) in (&*v35).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v36));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v38 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v39, v40)) in (&*v38).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v39, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v41 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v42, v43)) in (&*v41).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v42));
            o.push_str(", ");
            s_SpaceNpc((&**v43), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v44 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v45, v46)) in (&*v44).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v45));
            o.push_str(", ");
            s_DirectiveList((&**v46), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v47 = (&v.base.base.owner_client).get();
    sp_ClientId((&v47), o);
    o.push_str(" owner_player=");
    {
        let v48 = (&v.base.base.owner_player).borrow();
        match (&*v48) {
            Some(v49) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v50 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v51, v52)) in (&*v50).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v51));
            o.push_str(", ");
            o.push_str(&format!("{}", v52));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v53 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v54) in (&*v53).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v54, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v55 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v56, v57)) in (&*v55).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v56, o);
            o.push_str(", ");
            s_MissionPlayer((&**v57), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v58 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v59) in (&*v58).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v59), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v60 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v60).to_bits()));
    o.push_str(" result_text=");
    let v61 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v61).0 as i64));
    o.push_str(" reward=");
    let v62 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v62)));
    o.push_str(" room_id=");
    let v63 = (&v.base.room_id).get();
    sp_RoomId((&v63), o);
    o.push_str(" rtcs=");
    {
        let v64 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v65) in (&*v64).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v65), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v66 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v66).0 as i64));
    o.push_str(" save_trigger=");
    let v67 = (&v.base.save_trigger).get();
    sp_IdString((&v67), o);
    o.push_str(" script_time=");
    let v68 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v68).to_bits()));
    o.push_str(" solars=");
    {
        let v69 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v70) in (&*v69).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v70, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v71 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v72, v73)) in (&*v71).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v72));
            o.push_str(", ");
            o.push_str(&format!("{}", v73));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v74 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v74).0 as i64));
    o.push_str(" state_loaded=");
    let v75 = (&v.base.state_loaded).get();
    o.push_str(if *(&v75) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v76 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v77) in (&*v76).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v77), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v78 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v79) in (&*v78).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v79), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v80 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v81) in (&*v80).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v81));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v82) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v83 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v83).0 as i64));
    o.push_str(" timers=");
    {
        let v84 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v85) in (&*v84).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v85), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v86 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v87, v88)) in (&*v86).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v87));
            o.push_str(", ");
            s_MissionTrigger((&**v88), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v89 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v90) in (&*v89).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v90));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v91 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v92) in (&*v91).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v92), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission01b(v: &Mission01b, o: &mut String) {
    o.push_str("Mission01b{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v93) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v93.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v93.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v94 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v95) in (&*v94).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v95), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v96 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v96) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v97 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v98) in (&*v97).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v98));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v99 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v99) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v100 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v101) in (&*v100).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v101, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v102 = (&v.base.base.ended).get();
    o.push_str(if *(&v102) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v103 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v104) in (&*v103).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v104), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v105 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v106) in (&*v105).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v106));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v107 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v107).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v108 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v109) in (&*v108).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v109), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v110 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v110), o);
    o.push_str(" jump_in_timer=");
    let v111 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v111).to_bits()));
    o.push_str(" jump_system=");
    let v112 = (&v.base.base.jump_system).get();
    sp_SystemId((&v112), o);
    o.push_str(" jumpers=");
    {
        let v113 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v114) in (&*v113).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v114), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v115 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v115) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v116 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v117) in (&*v116).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v117, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v118 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v119) in (&*v118).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v119));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v120 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v121, v122)) in (&*v120).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v121));
            o.push_str(", ");
            o.push('[');
            for (i, v123) in v122.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v123, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v124 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v124).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v125 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v125).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v126 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v127, v128)) in (&*v126).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v127));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v129 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v130, v131)) in (&*v129).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v130, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v132 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v133, v134)) in (&*v132).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v133));
            o.push_str(", ");
            s_SpaceNpc((&**v134), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v135 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v136, v137)) in (&*v135).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v136));
            o.push_str(", ");
            s_DirectiveList((&**v137), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v138 = (&v.base.base.owner_client).get();
    sp_ClientId((&v138), o);
    o.push_str(" owner_player=");
    {
        let v139 = (&v.base.base.owner_player).borrow();
        match (&*v139) {
            Some(v140) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v141 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v142, v143)) in (&*v141).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v142));
            o.push_str(", ");
            o.push_str(&format!("{}", v143));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v144 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v145) in (&*v144).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v145, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v146 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v147, v148)) in (&*v146).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v147, o);
            o.push_str(", ");
            s_MissionPlayer((&**v148), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v149 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v150) in (&*v149).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v150), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v151 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v151).to_bits()));
    o.push_str(" result_text=");
    let v152 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v152).0 as i64));
    o.push_str(" reward=");
    let v153 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v153)));
    o.push_str(" room_id=");
    let v154 = (&v.base.room_id).get();
    sp_RoomId((&v154), o);
    o.push_str(" rtcs=");
    {
        let v155 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v156) in (&*v155).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v156), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v157 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v157).0 as i64));
    o.push_str(" save_trigger=");
    let v158 = (&v.base.save_trigger).get();
    sp_IdString((&v158), o);
    o.push_str(" script_time=");
    let v159 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v159).to_bits()));
    o.push_str(" solars=");
    {
        let v160 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v161) in (&*v160).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v161, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v162 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v163, v164)) in (&*v162).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v163));
            o.push_str(", ");
            o.push_str(&format!("{}", v164));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" started=");
    let v165 = (&v.started).get();
    o.push_str(if *(&v165) { "true" } else { "false" });
    o.push_str(" state=");
    let v166 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v166).0 as i64));
    o.push_str(" state_loaded=");
    let v167 = (&v.base.state_loaded).get();
    o.push_str(if *(&v167) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v168 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v169) in (&*v168).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v169), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v170 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v171) in (&*v170).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v171), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v172 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v173) in (&*v172).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v173));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v174) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v175 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v175).0 as i64));
    o.push_str(" timers=");
    {
        let v176 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v177) in (&*v176).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v177), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v178 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v179, v180)) in (&*v178).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v179));
            o.push_str(", ");
            s_MissionTrigger((&**v180), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v181 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v182) in (&*v181).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v182));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v183 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v184) in (&*v183).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v184), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission02(v: &Mission02, o: &mut String) {
    o.push_str("Mission02{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v185) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v185.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v185.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v186 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v187) in (&*v186).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v187), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v188 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v188) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v189 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v190) in (&*v189).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v190));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v191 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v191) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v192 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v193) in (&*v192).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v193, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v194 = (&v.base.base.ended).get();
    o.push_str(if *(&v194) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v195 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v196) in (&*v195).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v196), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v197 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v198) in (&*v197).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v198));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v199 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v199).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v200 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v201) in (&*v200).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v201), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v202 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v202), o);
    o.push_str(" jump_in_timer=");
    let v203 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v203).to_bits()));
    o.push_str(" jump_system=");
    let v204 = (&v.base.base.jump_system).get();
    sp_SystemId((&v204), o);
    o.push_str(" jumpers=");
    {
        let v205 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v206) in (&*v205).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v206), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v207 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v207) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v208 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v209) in (&*v208).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v209, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v210 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v211) in (&*v210).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v211));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v212 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v213, v214)) in (&*v212).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v213));
            o.push_str(", ");
            o.push('[');
            for (i, v215) in v214.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v215, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v216 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v216).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v217 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v217).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v218 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v219, v220)) in (&*v218).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v219));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v221 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v222, v223)) in (&*v221).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v222, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v224 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v225, v226)) in (&*v224).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v225));
            o.push_str(", ");
            s_SpaceNpc((&**v226), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v227 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v228, v229)) in (&*v227).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v228));
            o.push_str(", ");
            s_DirectiveList((&**v229), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v230 = (&v.base.base.owner_client).get();
    sp_ClientId((&v230), o);
    o.push_str(" owner_player=");
    {
        let v231 = (&v.base.base.owner_player).borrow();
        match (&*v231) {
            Some(v232) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v233 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v234, v235)) in (&*v233).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v234));
            o.push_str(", ");
            o.push_str(&format!("{}", v235));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v236 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v237) in (&*v236).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v237, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v238 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v239, v240)) in (&*v238).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v239, o);
            o.push_str(", ");
            s_MissionPlayer((&**v240), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v241 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v242) in (&*v241).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v242), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v243 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v243).to_bits()));
    o.push_str(" result_text=");
    let v244 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v244).0 as i64));
    o.push_str(" reward=");
    let v245 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v245)));
    o.push_str(" room_id=");
    let v246 = (&v.base.room_id).get();
    sp_RoomId((&v246), o);
    o.push_str(" rtcs=");
    {
        let v247 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v248) in (&*v247).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v248), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v249 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v249).0 as i64));
    o.push_str(" save_trigger=");
    let v250 = (&v.base.save_trigger).get();
    sp_IdString((&v250), o);
    o.push_str(" script_time=");
    let v251 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v251).to_bits()));
    o.push_str(" solars=");
    {
        let v252 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v253) in (&*v252).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v253, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v254 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v255, v256)) in (&*v254).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v255));
            o.push_str(", ");
            o.push_str(&format!("{}", v256));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v257 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v257).0 as i64));
    o.push_str(" state_loaded=");
    let v258 = (&v.base.state_loaded).get();
    o.push_str(if *(&v258) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v259 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v260) in (&*v259).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v260), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v261 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v262) in (&*v261).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v262), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v263 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v264) in (&*v263).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v264));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v265) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v266 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v266).0 as i64));
    o.push_str(" timers=");
    {
        let v267 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v268) in (&*v267).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v268), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v269 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v270, v271)) in (&*v269).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v270));
            o.push_str(", ");
            s_MissionTrigger((&**v271), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v272 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v273) in (&*v272).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v273));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v274 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v275) in (&*v274).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v275), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission03(v: &Mission03, o: &mut String) {
    o.push_str("Mission03{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v276) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v276.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v276.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v277 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v278) in (&*v277).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v278), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v279 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v279) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v280 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v281) in (&*v280).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v281));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v282 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v282) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v283 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v284) in (&*v283).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v284, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v285 = (&v.base.base.ended).get();
    o.push_str(if *(&v285) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v286 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v287) in (&*v286).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v287), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v288 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v289) in (&*v288).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v289));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v290 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v290).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v291 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v292) in (&*v291).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v292), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v293 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v293), o);
    o.push_str(" jump_in_timer=");
    let v294 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v294).to_bits()));
    o.push_str(" jump_system=");
    let v295 = (&v.base.base.jump_system).get();
    sp_SystemId((&v295), o);
    o.push_str(" jumpers=");
    {
        let v296 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v297) in (&*v296).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v297), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v298 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v298) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v299 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v300) in (&*v299).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v300, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v301 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v302) in (&*v301).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v302));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v303 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v304, v305)) in (&*v303).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v304));
            o.push_str(", ");
            o.push('[');
            for (i, v306) in v305.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v306, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v307 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v307).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v308 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v308).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v309 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v310, v311)) in (&*v309).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v310));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v312 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v313, v314)) in (&*v312).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v313, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v315 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v316, v317)) in (&*v315).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v316));
            o.push_str(", ");
            s_SpaceNpc((&**v317), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v318 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v319, v320)) in (&*v318).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v319));
            o.push_str(", ");
            s_DirectiveList((&**v320), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v321 = (&v.base.base.owner_client).get();
    sp_ClientId((&v321), o);
    o.push_str(" owner_player=");
    {
        let v322 = (&v.base.base.owner_player).borrow();
        match (&*v322) {
            Some(v323) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v324 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v325, v326)) in (&*v324).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v325));
            o.push_str(", ");
            o.push_str(&format!("{}", v326));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v327 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v328) in (&*v327).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v328, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v329 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v330, v331)) in (&*v329).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v330, o);
            o.push_str(", ");
            s_MissionPlayer((&**v331), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v332 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v333) in (&*v332).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v333), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v334 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v334).to_bits()));
    o.push_str(" result_text=");
    let v335 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v335).0 as i64));
    o.push_str(" reward=");
    let v336 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v336)));
    o.push_str(" room_id=");
    let v337 = (&v.base.room_id).get();
    sp_RoomId((&v337), o);
    o.push_str(" rtcs=");
    {
        let v338 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v339) in (&*v338).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v339), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v340 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v340).0 as i64));
    o.push_str(" save_trigger=");
    let v341 = (&v.base.save_trigger).get();
    sp_IdString((&v341), o);
    o.push_str(" script_time=");
    let v342 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v342).to_bits()));
    o.push_str(" solars=");
    {
        let v343 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v344) in (&*v343).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v344, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v345 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v346, v347)) in (&*v345).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v346));
            o.push_str(", ");
            o.push_str(&format!("{}", v347));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v348 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v348).0 as i64));
    o.push_str(" state_loaded=");
    let v349 = (&v.base.state_loaded).get();
    o.push_str(if *(&v349) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v350 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v351) in (&*v350).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v351), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v352 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v353) in (&*v352).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v353), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v354 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v355) in (&*v354).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v355));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v356) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v357 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v357).0 as i64));
    o.push_str(" timers=");
    {
        let v358 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v359) in (&*v358).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v359), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v360 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v361, v362)) in (&*v360).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v361));
            o.push_str(", ");
            s_MissionTrigger((&**v362), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v363 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v364) in (&*v363).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v364));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v365 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v366) in (&*v365).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v366), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission04(v: &Mission04, o: &mut String) {
    o.push_str("Mission04{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v367) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v367.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v367.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v368 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v369) in (&*v368).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v369), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v370 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v370) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v371 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v372) in (&*v371).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v372));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v373 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v373) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v374 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v375) in (&*v374).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v375, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v376 = (&v.base.base.ended).get();
    o.push_str(if *(&v376) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v377 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v378) in (&*v377).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v378), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v379 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v380) in (&*v379).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v380));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v381 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v381).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v382 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v383) in (&*v382).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v383), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v384 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v384), o);
    o.push_str(" jump_in_timer=");
    let v385 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v385).to_bits()));
    o.push_str(" jump_system=");
    let v386 = (&v.base.base.jump_system).get();
    sp_SystemId((&v386), o);
    o.push_str(" jumpers=");
    {
        let v387 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v388) in (&*v387).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v388), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v389 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v389) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v390 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v391) in (&*v390).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v391, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v392 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v393) in (&*v392).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v393));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v394 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v395, v396)) in (&*v394).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v395));
            o.push_str(", ");
            o.push('[');
            for (i, v397) in v396.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v397, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v398 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v398).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v399 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v399).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v400 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v401, v402)) in (&*v400).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v401));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v403 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v404, v405)) in (&*v403).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v404, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v406 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v407, v408)) in (&*v406).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v407));
            o.push_str(", ");
            s_SpaceNpc((&**v408), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v409 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v410, v411)) in (&*v409).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v410));
            o.push_str(", ");
            s_DirectiveList((&**v411), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v412 = (&v.base.base.owner_client).get();
    sp_ClientId((&v412), o);
    o.push_str(" owner_player=");
    {
        let v413 = (&v.base.base.owner_player).borrow();
        match (&*v413) {
            Some(v414) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v415 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v416, v417)) in (&*v415).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v416));
            o.push_str(", ");
            o.push_str(&format!("{}", v417));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v418 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v419) in (&*v418).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v419, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v420 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v421, v422)) in (&*v420).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v421, o);
            o.push_str(", ");
            s_MissionPlayer((&**v422), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v423 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v424) in (&*v423).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v424), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v425 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v425).to_bits()));
    o.push_str(" result_text=");
    let v426 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v426).0 as i64));
    o.push_str(" reward=");
    let v427 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v427)));
    o.push_str(" room_id=");
    let v428 = (&v.base.room_id).get();
    sp_RoomId((&v428), o);
    o.push_str(" rtcs=");
    {
        let v429 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v430) in (&*v429).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v430), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v431 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v431).0 as i64));
    o.push_str(" save_trigger=");
    let v432 = (&v.base.save_trigger).get();
    sp_IdString((&v432), o);
    o.push_str(" script_time=");
    let v433 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v433).to_bits()));
    o.push_str(" solars=");
    {
        let v434 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v435) in (&*v434).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v435, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v436 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v437, v438)) in (&*v436).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v437));
            o.push_str(", ");
            o.push_str(&format!("{}", v438));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v439 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v439).0 as i64));
    o.push_str(" state_loaded=");
    let v440 = (&v.base.state_loaded).get();
    o.push_str(if *(&v440) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v441 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v442) in (&*v441).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v442), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v443 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v444) in (&*v443).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v444), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v445 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v446) in (&*v445).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v446));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v447) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v448 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v448).0 as i64));
    o.push_str(" timers=");
    {
        let v449 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v450) in (&*v449).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v450), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v451 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v452, v453)) in (&*v451).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v452));
            o.push_str(", ");
            s_MissionTrigger((&**v453), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v454 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v455) in (&*v454).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v455));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v456 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v457) in (&*v456).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v457), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission05(v: &Mission05, o: &mut String) {
    o.push_str("Mission05{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v458) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v458.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v458.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v459 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v460) in (&*v459).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v460), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v461 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v461) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v462 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v463) in (&*v462).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v463));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v464 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v464) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v465 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v466) in (&*v465).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v466, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v467 = (&v.base.base.ended).get();
    o.push_str(if *(&v467) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v468 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v469) in (&*v468).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v469), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v470 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v471) in (&*v470).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v471));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v472 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v472).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v473 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v474) in (&*v473).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v474), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v475 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v475), o);
    o.push_str(" jump_in_timer=");
    let v476 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v476).to_bits()));
    o.push_str(" jump_system=");
    let v477 = (&v.base.base.jump_system).get();
    sp_SystemId((&v477), o);
    o.push_str(" jumpers=");
    {
        let v478 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v479) in (&*v478).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v479), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v480 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v480) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v481 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v482) in (&*v481).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v482, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v483 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v484) in (&*v483).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v484));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v485 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v486, v487)) in (&*v485).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v486));
            o.push_str(", ");
            o.push('[');
            for (i, v488) in v487.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v488, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v489 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v489).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v490 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v490).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v491 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v492, v493)) in (&*v491).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v492));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v494 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v495, v496)) in (&*v494).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v495, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v497 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v498, v499)) in (&*v497).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v498));
            o.push_str(", ");
            s_SpaceNpc((&**v499), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v500 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v501, v502)) in (&*v500).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v501));
            o.push_str(", ");
            s_DirectiveList((&**v502), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v503 = (&v.base.base.owner_client).get();
    sp_ClientId((&v503), o);
    o.push_str(" owner_player=");
    {
        let v504 = (&v.base.base.owner_player).borrow();
        match (&*v504) {
            Some(v505) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v506 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v507, v508)) in (&*v506).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v507));
            o.push_str(", ");
            o.push_str(&format!("{}", v508));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v509 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v510) in (&*v509).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v510, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v511 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v512, v513)) in (&*v511).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v512, o);
            o.push_str(", ");
            s_MissionPlayer((&**v513), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v514 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v515) in (&*v514).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v515), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v516 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v516).to_bits()));
    o.push_str(" result_text=");
    let v517 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v517).0 as i64));
    o.push_str(" reward=");
    let v518 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v518)));
    o.push_str(" room_id=");
    let v519 = (&v.base.room_id).get();
    sp_RoomId((&v519), o);
    o.push_str(" rtcs=");
    {
        let v520 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v521) in (&*v520).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v521), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v522 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v522).0 as i64));
    o.push_str(" save_trigger=");
    let v523 = (&v.base.save_trigger).get();
    sp_IdString((&v523), o);
    o.push_str(" script_time=");
    let v524 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v524).to_bits()));
    o.push_str(" solars=");
    {
        let v525 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v526) in (&*v525).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v526, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v527 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v528, v529)) in (&*v527).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v528));
            o.push_str(", ");
            o.push_str(&format!("{}", v529));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v530 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v530).0 as i64));
    o.push_str(" state_loaded=");
    let v531 = (&v.base.state_loaded).get();
    o.push_str(if *(&v531) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v532 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v533) in (&*v532).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v533), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v534 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v535) in (&*v534).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v535), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v536 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v537) in (&*v536).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v537));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v538) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v539 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v539).0 as i64));
    o.push_str(" timers=");
    {
        let v540 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v541) in (&*v540).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v541), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v542 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v543, v544)) in (&*v542).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v543));
            o.push_str(", ");
            s_MissionTrigger((&**v544), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v545 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v546) in (&*v545).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v546));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v547 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v548) in (&*v547).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v548), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission06(v: &Mission06, o: &mut String) {
    o.push_str("Mission06{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v549) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v549.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v549.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v550 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v551) in (&*v550).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v551), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v552 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v552) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v553 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v554) in (&*v553).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v554));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v555 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v555) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v556 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v557) in (&*v556).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v557, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v558 = (&v.base.base.ended).get();
    o.push_str(if *(&v558) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v559 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v560) in (&*v559).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v560), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v561 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v562) in (&*v561).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v562));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v563 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v563).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v564 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v565) in (&*v564).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v565), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v566 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v566), o);
    o.push_str(" jump_in_timer=");
    let v567 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v567).to_bits()));
    o.push_str(" jump_system=");
    let v568 = (&v.base.base.jump_system).get();
    sp_SystemId((&v568), o);
    o.push_str(" jumpers=");
    {
        let v569 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v570) in (&*v569).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v570), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v571 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v571) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v572 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v573) in (&*v572).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v573, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v574 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v575) in (&*v574).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v575));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v576 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v577, v578)) in (&*v576).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v577));
            o.push_str(", ");
            o.push('[');
            for (i, v579) in v578.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v579, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v580 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v580).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v581 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v581).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v582 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v583, v584)) in (&*v582).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v583));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v585 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v586, v587)) in (&*v585).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v586, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v588 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v589, v590)) in (&*v588).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v589));
            o.push_str(", ");
            s_SpaceNpc((&**v590), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v591 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v592, v593)) in (&*v591).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v592));
            o.push_str(", ");
            s_DirectiveList((&**v593), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v594 = (&v.base.base.owner_client).get();
    sp_ClientId((&v594), o);
    o.push_str(" owner_player=");
    {
        let v595 = (&v.base.base.owner_player).borrow();
        match (&*v595) {
            Some(v596) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v597 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v598, v599)) in (&*v597).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v598));
            o.push_str(", ");
            o.push_str(&format!("{}", v599));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v600 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v601) in (&*v600).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v601, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v602 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v603, v604)) in (&*v602).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v603, o);
            o.push_str(", ");
            s_MissionPlayer((&**v604), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v605 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v606) in (&*v605).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v606), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v607 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v607).to_bits()));
    o.push_str(" result_text=");
    let v608 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v608).0 as i64));
    o.push_str(" reward=");
    let v609 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v609)));
    o.push_str(" room_id=");
    let v610 = (&v.base.room_id).get();
    sp_RoomId((&v610), o);
    o.push_str(" rtcs=");
    {
        let v611 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v612) in (&*v611).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v612), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v613 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v613).0 as i64));
    o.push_str(" save_trigger=");
    let v614 = (&v.base.save_trigger).get();
    sp_IdString((&v614), o);
    o.push_str(" script_time=");
    let v615 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v615).to_bits()));
    o.push_str(" solars=");
    {
        let v616 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v617) in (&*v616).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v617, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v618 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v619, v620)) in (&*v618).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v619));
            o.push_str(", ");
            o.push_str(&format!("{}", v620));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v621 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v621).0 as i64));
    o.push_str(" state_loaded=");
    let v622 = (&v.base.state_loaded).get();
    o.push_str(if *(&v622) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v623 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v624) in (&*v623).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v624), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v625 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v626) in (&*v625).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v626), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v627 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v628) in (&*v627).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v628));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v629) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v630 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v630).0 as i64));
    o.push_str(" timers=");
    {
        let v631 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v632) in (&*v631).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v632), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v633 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v634, v635)) in (&*v633).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v634));
            o.push_str(", ");
            s_MissionTrigger((&**v635), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v636 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v637) in (&*v636).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v637));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v638 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v639) in (&*v638).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v639), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission07(v: &Mission07, o: &mut String) {
    o.push_str("Mission07{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v640) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v640.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v640.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v641 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v642) in (&*v641).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v642), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v643 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v643) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v644 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v645) in (&*v644).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v645));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v646 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v646) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v647 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v648) in (&*v647).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v648, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v649 = (&v.base.base.ended).get();
    o.push_str(if *(&v649) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v650 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v651) in (&*v650).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v651), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v652 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v653) in (&*v652).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v653));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v654 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v654).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v655 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v656) in (&*v655).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v656), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v657 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v657), o);
    o.push_str(" jump_in_timer=");
    let v658 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v658).to_bits()));
    o.push_str(" jump_system=");
    let v659 = (&v.base.base.jump_system).get();
    sp_SystemId((&v659), o);
    o.push_str(" jumpers=");
    {
        let v660 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v661) in (&*v660).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v661), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v662 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v662) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v663 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v664) in (&*v663).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v664, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v665 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v666) in (&*v665).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v666));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v667 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v668, v669)) in (&*v667).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v668));
            o.push_str(", ");
            o.push('[');
            for (i, v670) in v669.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v670, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v671 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v671).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v672 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v672).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v673 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v674, v675)) in (&*v673).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v674));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v676 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v677, v678)) in (&*v676).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v677, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v679 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v680, v681)) in (&*v679).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v680));
            o.push_str(", ");
            s_SpaceNpc((&**v681), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v682 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v683, v684)) in (&*v682).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v683));
            o.push_str(", ");
            s_DirectiveList((&**v684), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v685 = (&v.base.base.owner_client).get();
    sp_ClientId((&v685), o);
    o.push_str(" owner_player=");
    {
        let v686 = (&v.base.base.owner_player).borrow();
        match (&*v686) {
            Some(v687) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v688 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v689, v690)) in (&*v688).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v689));
            o.push_str(", ");
            o.push_str(&format!("{}", v690));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v691 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v692) in (&*v691).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v692, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v693 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v694, v695)) in (&*v693).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v694, o);
            o.push_str(", ");
            s_MissionPlayer((&**v695), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v696 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v697) in (&*v696).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v697), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v698 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v698).to_bits()));
    o.push_str(" result_text=");
    let v699 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v699).0 as i64));
    o.push_str(" reward=");
    let v700 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v700)));
    o.push_str(" room_id=");
    let v701 = (&v.base.room_id).get();
    sp_RoomId((&v701), o);
    o.push_str(" rtcs=");
    {
        let v702 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v703) in (&*v702).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v703), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v704 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v704).0 as i64));
    o.push_str(" save_trigger=");
    let v705 = (&v.base.save_trigger).get();
    sp_IdString((&v705), o);
    o.push_str(" script_time=");
    let v706 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v706).to_bits()));
    o.push_str(" solars=");
    {
        let v707 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v708) in (&*v707).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v708, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v709 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v710, v711)) in (&*v709).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v710));
            o.push_str(", ");
            o.push_str(&format!("{}", v711));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v712 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v712).0 as i64));
    o.push_str(" state_loaded=");
    let v713 = (&v.base.state_loaded).get();
    o.push_str(if *(&v713) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v714 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v715) in (&*v714).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v715), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v716 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v717) in (&*v716).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v717), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v718 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v719) in (&*v718).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v719));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v720) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v721 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v721).0 as i64));
    o.push_str(" timers=");
    {
        let v722 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v723) in (&*v722).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v723), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v724 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v725, v726)) in (&*v724).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v725));
            o.push_str(", ");
            s_MissionTrigger((&**v726), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v727 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v728) in (&*v727).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v728));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v729 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v730) in (&*v729).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v730), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission08(v: &Mission08, o: &mut String) {
    o.push_str("Mission08{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v731) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v731.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v731.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v732 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v733) in (&*v732).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v733), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v734 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v734) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v735 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v736) in (&*v735).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v736));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v737 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v737) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v738 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v739) in (&*v738).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v739, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v740 = (&v.base.base.ended).get();
    o.push_str(if *(&v740) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v741 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v742) in (&*v741).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v742), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v743 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v744) in (&*v743).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v744));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v745 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v745).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v746 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v747) in (&*v746).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v747), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v748 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v748), o);
    o.push_str(" jump_in_timer=");
    let v749 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v749).to_bits()));
    o.push_str(" jump_system=");
    let v750 = (&v.base.base.jump_system).get();
    sp_SystemId((&v750), o);
    o.push_str(" jumpers=");
    {
        let v751 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v752) in (&*v751).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v752), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v753 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v753) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v754 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v755) in (&*v754).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v755, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v756 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v757) in (&*v756).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v757));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v758 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v759, v760)) in (&*v758).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v759));
            o.push_str(", ");
            o.push('[');
            for (i, v761) in v760.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v761, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v762 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v762).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v763 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v763).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v764 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v765, v766)) in (&*v764).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v765));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v767 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v768, v769)) in (&*v767).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v768, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v770 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v771, v772)) in (&*v770).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v771));
            o.push_str(", ");
            s_SpaceNpc((&**v772), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v773 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v774, v775)) in (&*v773).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v774));
            o.push_str(", ");
            s_DirectiveList((&**v775), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v776 = (&v.base.base.owner_client).get();
    sp_ClientId((&v776), o);
    o.push_str(" owner_player=");
    {
        let v777 = (&v.base.base.owner_player).borrow();
        match (&*v777) {
            Some(v778) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v779 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v780, v781)) in (&*v779).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v780));
            o.push_str(", ");
            o.push_str(&format!("{}", v781));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v782 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v783) in (&*v782).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v783, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v784 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v785, v786)) in (&*v784).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v785, o);
            o.push_str(", ");
            s_MissionPlayer((&**v786), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v787 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v788) in (&*v787).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v788), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v789 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v789).to_bits()));
    o.push_str(" result_text=");
    let v790 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v790).0 as i64));
    o.push_str(" reward=");
    let v791 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v791)));
    o.push_str(" room_id=");
    let v792 = (&v.base.room_id).get();
    sp_RoomId((&v792), o);
    o.push_str(" rtcs=");
    {
        let v793 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v794) in (&*v793).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v794), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v795 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v795).0 as i64));
    o.push_str(" save_trigger=");
    let v796 = (&v.base.save_trigger).get();
    sp_IdString((&v796), o);
    o.push_str(" script_time=");
    let v797 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v797).to_bits()));
    o.push_str(" solars=");
    {
        let v798 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v799) in (&*v798).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v799, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v800 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v801, v802)) in (&*v800).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v801));
            o.push_str(", ");
            o.push_str(&format!("{}", v802));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v803 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v803).0 as i64));
    o.push_str(" state_loaded=");
    let v804 = (&v.base.state_loaded).get();
    o.push_str(if *(&v804) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v805 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v806) in (&*v805).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v806), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v807 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v808) in (&*v807).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v808), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v809 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v810) in (&*v809).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v810));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v811) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v812 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v812).0 as i64));
    o.push_str(" timers=");
    {
        let v813 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v814) in (&*v813).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v814), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v815 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v816, v817)) in (&*v815).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v816));
            o.push_str(", ");
            s_MissionTrigger((&**v817), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v818 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v819) in (&*v818).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v819));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v820 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v821) in (&*v820).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v821), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission09(v: &Mission09, o: &mut String) {
    o.push_str("Mission09{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v822) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v822.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v822.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v823 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v824) in (&*v823).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v824), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v825 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v825) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v826 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v827) in (&*v826).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v827));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v828 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v828) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v829 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v830) in (&*v829).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v830, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v831 = (&v.base.base.ended).get();
    o.push_str(if *(&v831) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v832 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v833) in (&*v832).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v833), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v834 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v835) in (&*v834).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v835));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v836 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v836).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v837 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v838) in (&*v837).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v838), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v839 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v839), o);
    o.push_str(" jump_in_timer=");
    let v840 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v840).to_bits()));
    o.push_str(" jump_system=");
    let v841 = (&v.base.base.jump_system).get();
    sp_SystemId((&v841), o);
    o.push_str(" jumpers=");
    {
        let v842 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v843) in (&*v842).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v843), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v844 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v844) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v845 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v846) in (&*v845).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v846, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v847 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v848) in (&*v847).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v848));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v849 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v850, v851)) in (&*v849).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v850));
            o.push_str(", ");
            o.push('[');
            for (i, v852) in v851.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v852, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v853 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v853).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v854 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v854).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v855 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v856, v857)) in (&*v855).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v856));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v858 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v859, v860)) in (&*v858).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v859, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v861 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v862, v863)) in (&*v861).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v862));
            o.push_str(", ");
            s_SpaceNpc((&**v863), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v864 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v865, v866)) in (&*v864).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v865));
            o.push_str(", ");
            s_DirectiveList((&**v866), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v867 = (&v.base.base.owner_client).get();
    sp_ClientId((&v867), o);
    o.push_str(" owner_player=");
    {
        let v868 = (&v.base.base.owner_player).borrow();
        match (&*v868) {
            Some(v869) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v870 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v871, v872)) in (&*v870).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v871));
            o.push_str(", ");
            o.push_str(&format!("{}", v872));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v873 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v874) in (&*v873).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v874, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v875 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v876, v877)) in (&*v875).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v876, o);
            o.push_str(", ");
            s_MissionPlayer((&**v877), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v878 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v879) in (&*v878).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v879), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v880 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v880).to_bits()));
    o.push_str(" result_text=");
    let v881 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v881).0 as i64));
    o.push_str(" reward=");
    let v882 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v882)));
    o.push_str(" room_id=");
    let v883 = (&v.base.room_id).get();
    sp_RoomId((&v883), o);
    o.push_str(" rtcs=");
    {
        let v884 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v885) in (&*v884).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v885), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v886 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v886).0 as i64));
    o.push_str(" save_trigger=");
    let v887 = (&v.base.save_trigger).get();
    sp_IdString((&v887), o);
    o.push_str(" script_time=");
    let v888 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v888).to_bits()));
    o.push_str(" solars=");
    {
        let v889 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v890) in (&*v889).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v890, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v891 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v892, v893)) in (&*v891).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v892));
            o.push_str(", ");
            o.push_str(&format!("{}", v893));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v894 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v894).0 as i64));
    o.push_str(" state_loaded=");
    let v895 = (&v.base.state_loaded).get();
    o.push_str(if *(&v895) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v896 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v897) in (&*v896).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v897), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v898 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v899) in (&*v898).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v899), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v900 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v901) in (&*v900).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v901));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v902) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v903 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v903).0 as i64));
    o.push_str(" timers=");
    {
        let v904 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v905) in (&*v904).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v905), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v906 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v907, v908)) in (&*v906).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v907));
            o.push_str(", ");
            s_MissionTrigger((&**v908), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v909 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v910) in (&*v909).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v910));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v911 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v912) in (&*v911).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v912), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission10(v: &Mission10, o: &mut String) {
    o.push_str("Mission10{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v913) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v913.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v913.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v914 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v915) in (&*v914).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v915), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v916 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v916) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v917 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v918) in (&*v917).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v918));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v919 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v919) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v920 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v921) in (&*v920).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v921, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v922 = (&v.base.base.ended).get();
    o.push_str(if *(&v922) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v923 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v924) in (&*v923).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v924), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v925 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v926) in (&*v925).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v926));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v927 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v927).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v928 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v929) in (&*v928).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v929), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v930 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v930), o);
    o.push_str(" jump_in_timer=");
    let v931 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v931).to_bits()));
    o.push_str(" jump_system=");
    let v932 = (&v.base.base.jump_system).get();
    sp_SystemId((&v932), o);
    o.push_str(" jumpers=");
    {
        let v933 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v934) in (&*v933).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v934), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v935 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v935) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v936 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v937) in (&*v936).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v937, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v938 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v939) in (&*v938).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v939));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v940 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v941, v942)) in (&*v940).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v941));
            o.push_str(", ");
            o.push('[');
            for (i, v943) in v942.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v943, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v944 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v944).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v945 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v945).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v946 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v947, v948)) in (&*v946).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v947));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v949 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v950, v951)) in (&*v949).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v950, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v952 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v953, v954)) in (&*v952).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v953));
            o.push_str(", ");
            s_SpaceNpc((&**v954), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v955 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v956, v957)) in (&*v955).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v956));
            o.push_str(", ");
            s_DirectiveList((&**v957), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v958 = (&v.base.base.owner_client).get();
    sp_ClientId((&v958), o);
    o.push_str(" owner_player=");
    {
        let v959 = (&v.base.base.owner_player).borrow();
        match (&*v959) {
            Some(v960) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v961 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v962, v963)) in (&*v961).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v962));
            o.push_str(", ");
            o.push_str(&format!("{}", v963));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v964 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v965) in (&*v964).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v965, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v966 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v967, v968)) in (&*v966).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v967, o);
            o.push_str(", ");
            s_MissionPlayer((&**v968), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v969 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v970) in (&*v969).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v970), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v971 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v971).to_bits()));
    o.push_str(" result_text=");
    let v972 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v972).0 as i64));
    o.push_str(" reward=");
    let v973 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v973)));
    o.push_str(" room_id=");
    let v974 = (&v.base.room_id).get();
    sp_RoomId((&v974), o);
    o.push_str(" rtcs=");
    {
        let v975 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v976) in (&*v975).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v976), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v977 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v977).0 as i64));
    o.push_str(" save_trigger=");
    let v978 = (&v.base.save_trigger).get();
    sp_IdString((&v978), o);
    o.push_str(" script_time=");
    let v979 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v979).to_bits()));
    o.push_str(" solars=");
    {
        let v980 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v981) in (&*v980).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v981, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v982 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v983, v984)) in (&*v982).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v983));
            o.push_str(", ");
            o.push_str(&format!("{}", v984));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v985 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v985).0 as i64));
    o.push_str(" state_loaded=");
    let v986 = (&v.base.state_loaded).get();
    o.push_str(if *(&v986) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v987 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v988) in (&*v987).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v988), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v989 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v990) in (&*v989).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v990), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v991 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v992) in (&*v991).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v992));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v993) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v994 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v994).0 as i64));
    o.push_str(" timers=");
    {
        let v995 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v996) in (&*v995).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v996), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v997 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v998, v999)) in (&*v997).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v998));
            o.push_str(", ");
            s_MissionTrigger((&**v999), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v1000 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v1001) in (&*v1000).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1001));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v1002 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v1003) in (&*v1002).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v1003), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission11(v: &Mission11, o: &mut String) {
    o.push_str("Mission11{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v1004) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v1004.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v1004.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v1005 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v1006) in (&*v1005).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v1006), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v1007 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v1007) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v1008 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v1009) in (&*v1008).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1009));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v1010 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v1010) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v1011 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v1012) in (&*v1011).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v1012, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v1013 = (&v.base.base.ended).get();
    o.push_str(if *(&v1013) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v1014 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v1015) in (&*v1014).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1015), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v1016 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v1017) in (&*v1016).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1017));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v1018 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v1018).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v1019 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v1020) in (&*v1019).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v1020), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v1021 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v1021), o);
    o.push_str(" jump_in_timer=");
    let v1022 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v1022).to_bits()));
    o.push_str(" jump_system=");
    let v1023 = (&v.base.base.jump_system).get();
    sp_SystemId((&v1023), o);
    o.push_str(" jumpers=");
    {
        let v1024 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v1025) in (&*v1024).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v1025), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v1026 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v1026) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v1027 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v1028) in (&*v1027).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v1028, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v1029 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v1030) in (&*v1029).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1030));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v1031 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v1032, v1033)) in (&*v1031).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1032));
            o.push_str(", ");
            o.push('[');
            for (i, v1034) in v1033.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v1034, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v1035 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v1035).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v1036 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v1036).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v1037 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v1038, v1039)) in (&*v1037).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1038));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v1040 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v1041, v1042)) in (&*v1040).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v1041, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v1043 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v1044, v1045)) in (&*v1043).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1044));
            o.push_str(", ");
            s_SpaceNpc((&**v1045), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v1046 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v1047, v1048)) in (&*v1046).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1047));
            o.push_str(", ");
            s_DirectiveList((&**v1048), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v1049 = (&v.base.base.owner_client).get();
    sp_ClientId((&v1049), o);
    o.push_str(" owner_player=");
    {
        let v1050 = (&v.base.base.owner_player).borrow();
        match (&*v1050) {
            Some(v1051) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v1052 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v1053, v1054)) in (&*v1052).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1053));
            o.push_str(", ");
            o.push_str(&format!("{}", v1054));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v1055 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v1056) in (&*v1055).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v1056, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v1057 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v1058, v1059)) in (&*v1057).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v1058, o);
            o.push_str(", ");
            s_MissionPlayer((&**v1059), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v1060 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v1061) in (&*v1060).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v1061), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v1062 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v1062).to_bits()));
    o.push_str(" result_text=");
    let v1063 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v1063).0 as i64));
    o.push_str(" reward=");
    let v1064 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v1064)));
    o.push_str(" room_id=");
    let v1065 = (&v.base.room_id).get();
    sp_RoomId((&v1065), o);
    o.push_str(" rtcs=");
    {
        let v1066 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v1067) in (&*v1066).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v1067), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v1068 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v1068).0 as i64));
    o.push_str(" save_trigger=");
    let v1069 = (&v.base.save_trigger).get();
    sp_IdString((&v1069), o);
    o.push_str(" script_time=");
    let v1070 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v1070).to_bits()));
    o.push_str(" solars=");
    {
        let v1071 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v1072) in (&*v1071).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v1072, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v1073 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v1074, v1075)) in (&*v1073).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1074));
            o.push_str(", ");
            o.push_str(&format!("{}", v1075));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v1076 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v1076).0 as i64));
    o.push_str(" state_loaded=");
    let v1077 = (&v.base.state_loaded).get();
    o.push_str(if *(&v1077) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v1078 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v1079) in (&*v1078).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v1079), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v1080 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v1081) in (&*v1080).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1081), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v1082 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v1083) in (&*v1082).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1083));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v1084) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v1085 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v1085).0 as i64));
    o.push_str(" timers=");
    {
        let v1086 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v1087) in (&*v1086).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v1087), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v1088 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v1089, v1090)) in (&*v1088).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1089));
            o.push_str(", ");
            s_MissionTrigger((&**v1090), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v1091 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v1092) in (&*v1091).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1092));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v1093 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v1094) in (&*v1093).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v1094), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission12(v: &Mission12, o: &mut String) {
    o.push_str("Mission12{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v1095) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v1095.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v1095.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v1096 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v1097) in (&*v1096).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v1097), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v1098 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v1098) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v1099 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v1100) in (&*v1099).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1100));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v1101 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v1101) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v1102 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v1103) in (&*v1102).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v1103, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v1104 = (&v.base.base.ended).get();
    o.push_str(if *(&v1104) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v1105 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v1106) in (&*v1105).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1106), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v1107 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v1108) in (&*v1107).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1108));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v1109 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v1109).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v1110 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v1111) in (&*v1110).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v1111), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v1112 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v1112), o);
    o.push_str(" jump_in_timer=");
    let v1113 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v1113).to_bits()));
    o.push_str(" jump_system=");
    let v1114 = (&v.base.base.jump_system).get();
    sp_SystemId((&v1114), o);
    o.push_str(" jumpers=");
    {
        let v1115 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v1116) in (&*v1115).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v1116), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v1117 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v1117) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v1118 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v1119) in (&*v1118).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v1119, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v1120 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v1121) in (&*v1120).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1121));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v1122 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v1123, v1124)) in (&*v1122).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1123));
            o.push_str(", ");
            o.push('[');
            for (i, v1125) in v1124.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v1125, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v1126 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v1126).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v1127 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v1127).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v1128 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v1129, v1130)) in (&*v1128).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1129));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v1131 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v1132, v1133)) in (&*v1131).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v1132, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v1134 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v1135, v1136)) in (&*v1134).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1135));
            o.push_str(", ");
            s_SpaceNpc((&**v1136), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v1137 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v1138, v1139)) in (&*v1137).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1138));
            o.push_str(", ");
            s_DirectiveList((&**v1139), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v1140 = (&v.base.base.owner_client).get();
    sp_ClientId((&v1140), o);
    o.push_str(" owner_player=");
    {
        let v1141 = (&v.base.base.owner_player).borrow();
        match (&*v1141) {
            Some(v1142) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v1143 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v1144, v1145)) in (&*v1143).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1144));
            o.push_str(", ");
            o.push_str(&format!("{}", v1145));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v1146 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v1147) in (&*v1146).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v1147, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v1148 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v1149, v1150)) in (&*v1148).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v1149, o);
            o.push_str(", ");
            s_MissionPlayer((&**v1150), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v1151 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v1152) in (&*v1151).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v1152), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v1153 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v1153).to_bits()));
    o.push_str(" result_text=");
    let v1154 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v1154).0 as i64));
    o.push_str(" reward=");
    let v1155 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v1155)));
    o.push_str(" room_id=");
    let v1156 = (&v.base.room_id).get();
    sp_RoomId((&v1156), o);
    o.push_str(" rtcs=");
    {
        let v1157 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v1158) in (&*v1157).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v1158), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v1159 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v1159).0 as i64));
    o.push_str(" save_trigger=");
    let v1160 = (&v.base.save_trigger).get();
    sp_IdString((&v1160), o);
    o.push_str(" script_time=");
    let v1161 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v1161).to_bits()));
    o.push_str(" solars=");
    {
        let v1162 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v1163) in (&*v1162).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v1163, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v1164 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v1165, v1166)) in (&*v1164).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1165));
            o.push_str(", ");
            o.push_str(&format!("{}", v1166));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v1167 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v1167).0 as i64));
    o.push_str(" state_loaded=");
    let v1168 = (&v.base.state_loaded).get();
    o.push_str(if *(&v1168) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v1169 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v1170) in (&*v1169).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v1170), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v1171 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v1172) in (&*v1171).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1172), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v1173 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v1174) in (&*v1173).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1174));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v1175) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v1176 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v1176).0 as i64));
    o.push_str(" timers=");
    {
        let v1177 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v1178) in (&*v1177).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v1178), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v1179 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v1180, v1181)) in (&*v1179).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1180));
            o.push_str(", ");
            s_MissionTrigger((&**v1181), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v1182 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v1183) in (&*v1182).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1183));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v1184 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v1185) in (&*v1184).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v1185), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Mission13(v: &Mission13, o: &mut String) {
    o.push_str("Mission13{");
    o.push_str("active_triggers=");
    o.push('[');
    for (i, v1186) in (&v.base.active_triggers).values().iter().enumerate() {
        if i > 0 {
            o.push_str(", ");
        }
        o.push('(');
        o.push_str(&format!("{}", (&v1186.0)));
        o.push_str(", ");
        s_MissionTrigger((&**(&v1186.1)), o);
        o.push(')');
    }
    o.push(']');
    o.push_str(" ambient_scenes=");
    {
        let v1187 = (&v.base.ambient_scenes).borrow();
        o.push('[');
        for (i, v1188) in (&*v1187).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionAmbientScene((&**v1188), o);
        }
        o.push(']');
    }
    o.push_str(" at_save_point=");
    let v1189 = (&v.base.base.at_save_point).get();
    o.push_str(if *(&v1189) { "true" } else { "false" });
    o.push_str(" decloaked_objects=");
    {
        let v1190 = (&v.base.base.decloaked_objects).borrow();
        o.push('[');
        for (i, v1191) in (&*v1190).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1191));
        }
        o.push(']');
    }
    o.push_str(" destroyed=");
    let v1192 = (&v.base.base.destroyed).get();
    o.push_str(if *(&v1192) { "true" } else { "false" });
    o.push_str(" docked_clients=");
    {
        let v1193 = (&v.base.base.docked_clients).borrow();
        o.push('[');
        for (i, v1194) in (&*v1193).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ClientId(v1194, o);
        }
        o.push(']');
    }
    o.push_str(" ended=");
    let v1195 = (&v.base.base.ended).get();
    o.push_str(if *(&v1195) { "true" } else { "false" });
    o.push_str(" formations=");
    {
        let v1196 = (&v.base.base.formations).borrow();
        o.push('[');
        for (i, v1197) in (&*v1196).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1197), o);
        }
        o.push(']');
    }
    o.push_str(" friendly_fire_excused=");
    {
        let v1198 = (&v.base.friendly_fire_excused).borrow();
        o.push('[');
        for (i, v1199) in (&*v1198).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1199));
        }
        o.push(']');
    }
    o.push_str(" heartbeat_seconds=");
    let v1200 = (&v.base.base.heartbeat_seconds).get();
    o.push_str(&format!("f{:08x}", (&v1200).to_bits()));
    o.push_str(" id=");
    o.push_str(&format!("{}", (&v.base.base.id)));
    o.push_str(" invulnerables=");
    {
        let v1201 = (&v.base.base.invulnerables).borrow();
        o.push('[');
        for (i, v1202) in (&*v1201).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionInvulnerable((&**v1202), o);
        }
        o.push(']');
    }
    o.push_str(" jump_gate=");
    let v1203 = (&v.base.base.jump_gate).get();
    sp_ObjectId((&v1203), o);
    o.push_str(" jump_in_timer=");
    let v1204 = (&v.base.base.jump_in_timer).get();
    o.push_str(&format!("f{:08x}", (&v1204).to_bits()));
    o.push_str(" jump_system=");
    let v1205 = (&v.base.base.jump_system).get();
    sp_SystemId((&v1205), o);
    o.push_str(" jumpers=");
    {
        let v1206 = (&v.base.base.jumpers).borrow();
        o.push('[');
        for (i, v1207) in (&*v1206).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionOwnedObject((&**v1207), o);
        }
        o.push(']');
    }
    o.push_str(" jumpers_waiting=");
    let v1208 = (&v.base.base.jumpers_waiting).get();
    o.push_str(if *(&v1208) { "true" } else { "false" });
    o.push_str(" label_objects=");
    o.push_str("<>");
    o.push_str(" loots=");
    {
        let v1209 = (&v.base.base.loots).borrow();
        o.push('[');
        for (i, v1210) in (&*v1209).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionLoot(v1210, o);
        }
        o.push(']');
    }
    o.push_str(" marked_objects=");
    {
        let v1211 = (&v.base.base.marked_objects).borrow();
        o.push('[');
        for (i, v1212) in (&*v1211).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1212));
        }
        o.push(']');
    }
    o.push_str(" meta_behaviors=");
    {
        let v1213 = (&v.base.base.meta_behaviors).borrow();
        o.push('{');
        for (i, (v1214, v1215)) in (&*v1213).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1214));
            o.push_str(", ");
            o.push('[');
            for (i, v1216) in v1215.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                t_MetaBehaviorDefinition(v1216, o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_offer=");
    sp_FormattedText((&**(&v.base.base.mission_offer)), o);
    o.push_str(" mission_title=");
    sp_FormattedText((&**(&v.base.base.mission_title)), o);
    o.push_str(" mission_type=");
    let v1217 = (&v.base.base.mission_type).get();
    o.push_str(&format!("{}", (&v1217).0 as i64));
    o.push_str(" nags=");
    s_MissionNagList((&**(&v.base.nags)), o);
    o.push_str(" nav_path=");
    s_MissionNavPath((&**(&v.base.nav_path)), o);
    o.push_str(" new_state=");
    let v1218 = (&v.base.new_state).get();
    o.push_str(&format!("{}", (&v1218).0 as i64));
    o.push_str(" npc_ship_archetypes=");
    {
        let v1219 = (&v.base.base.npc_ship_archetypes).borrow();
        o.push('{');
        for (i, (v1220, v1221)) in (&*v1219).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1220));
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npc_ships=");
    {
        let v1222 = (&v.base.base.npc_ships).borrow();
        o.push('{');
        for (i, (v1223, v1224)) in (&*v1222).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ObjectId(v1223, o);
            o.push_str(", ");
            o.push_str("<>");
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" npcs=");
    {
        let v1225 = (&v.base.base.npcs).borrow();
        o.push('{');
        for (i, (v1226, v1227)) in (&*v1225).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1226));
            o.push_str(", ");
            s_SpaceNpc((&**v1227), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" object_lists=");
    {
        let v1228 = (&v.base.base.object_lists).borrow();
        o.push('{');
        for (i, (v1229, v1230)) in (&*v1228).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1229));
            o.push_str(", ");
            s_DirectiveList((&**v1230), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" owner_client=");
    let v1231 = (&v.base.base.owner_client).get();
    sp_ClientId((&v1231), o);
    o.push_str(" owner_player=");
    {
        let v1232 = (&v.base.base.owner_player).borrow();
        match (&*v1232) {
            Some(v1233) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" pending_triggers=");
    {
        let v1234 = (&v.base.pending_triggers).borrow();
        o.push('{');
        for (i, (v1235, v1236)) in (&*v1234).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1235));
            o.push_str(", ");
            o.push_str(&format!("{}", v1236));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" player_costumes=");
    {
        let v1237 = (&**(&v.base.player_costumes)).base.borrow();
        o.push('[');
        for (i, v1238) in (&*v1237).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Costume(v1238, o);
        }
        o.push(']');
    }
    o.push_str(" players=");
    {
        let v1239 = (&v.base.base.players).borrow();
        o.push('{');
        for (i, (v1240, v1241)) in (&*v1239).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_ClientId(v1240, o);
            o.push_str(", ");
            s_MissionPlayer((&**v1241), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" random_encounters=");
    {
        let v1242 = (&v.base.base.random_encounters).borrow();
        o.push('[');
        for (i, v1243) in (&*v1242).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRandomEncounter((&**v1243), o);
        }
        o.push(']');
    }
    o.push_str(" reputation_request=");
    s_MissionReputationChangeRequest((&**(&v.base.reputation_request)), o);
    o.push_str(" resend_timer=");
    let v1244 = (&v.base.base.resend_timer).get();
    o.push_str(&format!("f{:08x}", (&v1244).to_bits()));
    o.push_str(" result_text=");
    let v1245 = (&v.base.result_text).get();
    o.push_str(&format!("{}", (&v1245).0 as i64));
    o.push_str(" reward=");
    let v1246 = (&v.base.base.reward).get();
    o.push_str(&format!("{}", (&v1246)));
    o.push_str(" room_id=");
    let v1247 = (&v.base.room_id).get();
    sp_RoomId((&v1247), o);
    o.push_str(" rtcs=");
    {
        let v1248 = (&v.base.rtcs).borrow();
        o.push('[');
        for (i, v1249) in (&*v1248).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionRtc((&**v1249), o);
        }
        o.push(']');
    }
    o.push_str(" save_text_id=");
    let v1250 = (&v.base.save_text_id).get();
    o.push_str(&format!("{}", (&v1250).0 as i64));
    o.push_str(" save_trigger=");
    let v1251 = (&v.base.save_trigger).get();
    sp_IdString((&v1251), o);
    o.push_str(" script_time=");
    let v1252 = (&v.base.script_time).get();
    o.push_str(&format!("f{:08x}", (&v1252).to_bits()));
    o.push_str(" solars=");
    {
        let v1253 = (&v.base.base.solars).borrow();
        o.push('[');
        for (i, v1254) in (&*v1253).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionSolar(v1254, o);
        }
        o.push(']');
    }
    o.push_str(" start_triggers=");
    {
        let v1255 = (&v.base.start_triggers).borrow();
        o.push('{');
        for (i, (v1256, v1257)) in (&*v1255).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1256));
            o.push_str(", ");
            o.push_str(&format!("{}", v1257));
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" state=");
    let v1258 = (&v.base.state).get();
    o.push_str(&format!("{}", (&v1258).0 as i64));
    o.push_str(" state_loaded=");
    let v1259 = (&v.base.state_loaded).get();
    o.push_str(if *(&v1259) { "true" } else { "false" });
    o.push_str(" stored_encounters=");
    {
        let v1260 = (&v.base.base.stored_encounters).borrow();
        o.push('[');
        for (i, v1261) in (&*v1260).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionStoredEncounter((&**v1261), o);
        }
        o.push(']');
    }
    o.push_str(" stored_formations=");
    {
        let v1262 = (&v.base.base.stored_formations).borrow();
        o.push('[');
        for (i, v1263) in (&*v1262).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionFormation((&**v1263), o);
        }
        o.push(']');
    }
    o.push_str(" stored_solars=");
    {
        let v1264 = (&v.base.base.stored_solars).borrow();
        o.push('[');
        for (i, v1265) in (&*v1264).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1265));
        }
        o.push(']');
    }
    o.push_str(" story=");
    match (&v.base.story) {
        Some(v1266) => {
            o.push_str("<>");
        }
        None => o.push_str("null"),
    }
    o.push_str(" story_state=");
    let v1267 = (&v.base.story_state).get();
    o.push_str(&format!("{}", (&v1267).0 as i64));
    o.push_str(" timers=");
    {
        let v1268 = (&v.base.timers).borrow();
        o.push('[');
        for (i, v1269) in (&*v1268).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionTimer((&**v1269), o);
        }
        o.push(']');
    }
    o.push_str(" triggers=");
    {
        let v1270 = (&v.base.triggers).borrow();
        o.push('{');
        for (i, (v1271, v1272)) in (&*v1270).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1271));
            o.push_str(", ");
            s_MissionTrigger((&**v1272), o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" vibe_groups=");
    {
        let v1273 = (&**(&v.base.base.vibe_groups)).base.borrow();
        o.push('[');
        for (i, v1274) in (&*v1273).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1274));
        }
        o.push(']');
    }
    o.push_str(" vibes=");
    {
        let v1275 = (&v.base.base.vibes).borrow();
        o.push('[');
        for (i, v1276) in (&*v1275).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionVibe((&**v1276), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_Dialog(v: &Dialog, o: &mut String) {
    o.push_str("Dialog{");
    o.push_str("lines=");
    {
        let v1277 = (&v.lines).borrow();
        o.push('{');
        for (i, (v1278, v1279)) in (&*v1277).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("\"{}\"", v1278));
            o.push_str(", ");
            o.push('[');
            for (i, v1280) in v1279.iter().enumerate() {
                if i > 0 {
                    o.push_str(", ");
                }
                s_DialogLine((&**v1280), o);
            }
            o.push(']');
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" mission_id=");
    o.push_str(&format!("{}", (&v.mission_id)));
    o.push_str(" system=");
    {
        let v1281 = (&v.system).borrow();
        match (&*v1281) {
            Some(v1282) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push('}');
}

pub fn s_MissionTrigger(v: &MissionTrigger, o: &mut String) {
    o.push_str("MissionTrigger{");
    o.push_str("actions=");
    {
        let v1283 = (&v.actions).borrow();
        o.push('[');
        for (i, v1284) in (&*v1283).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_TriggerAction(v1284, o);
        }
        o.push(']');
    }
    o.push_str(" condition=");
    {
        let v1285 = (&v.condition).borrow();
        match (&*v1285) {
            Some(v1286) => {
                t_TriggerCondition(v1286, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" events=");
    {
        let v1287 = (&v.events).borrow();
        o.push('[');
        for (i, v1288) in (&*v1287).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_TypeId(v1288, o);
        }
        o.push(']');
    }
    o.push_str(" id=");
    sp_IdString((&v.id), o);
    o.push_str(" repeatable=");
    let v1289 = (&v.repeatable).get();
    o.push_str(if *(&v1289) { "true" } else { "false" });
    o.push_str(" state=");
    let v1290 = (&v.state).get();
    o.push_str(&format!("{}", *(&v1290) as i64));
    o.push('}');
}

pub fn s_MissionAmbientScene(v: &MissionAmbientScene, o: &mut String) {
    o.push_str("MissionAmbientScene{");
    o.push_str("ambient_script=");
    let v1291 = (&v.ambient_script).get();
    o.push_str(&format!("{}", (&v1291)));
    o.push_str(" base_2=");
    let v1292 = (&v.base_2).get();
    sp_BaseId((&v1292), o);
    o.push_str(" room=");
    let v1293 = (&v.room).get();
    sp_RoomId((&v1293), o);
    o.push_str(" script=");
    {
        let v1294 = (&v.script).borrow();
        o.push_str(&format!("\"{}\"", (&*v1294)));
    }
    o.push('}');
}

pub fn s_MissionFormation(v: &MissionFormation, o: &mut String) {
    o.push_str("MissionFormation{");
    o.push_str("arrival_index=");
    let v1295 = (&v.arrival_index).get();
    o.push_str(&format!("{}", (&v1295)));
    o.push_str(" arrival_object=");
    {
        let v1296 = (&v.arrival_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1296)));
    }
    o.push_str(" arrival_object_id=");
    let v1297 = (&v.arrival_object_id).get();
    sp_ObjectId((&v1297), o);
    o.push_str(" formation=");
    let v1298 = (&v.formation).get();
    sp_IdString((&v1298), o);
    o.push_str(" has_orientation=");
    let v1299 = (&v.has_orientation).get();
    o.push_str(if *(&v1299) { "true" } else { "false" });
    o.push_str(" nickname=");
    {
        let v1300 = (&v.nickname).borrow();
        o.push_str(&format!("\"{}\"", (&*v1300)));
    }
    o.push_str(" relative_angle=");
    let v1301 = (&v.relative_angle).get();
    o.push_str(&format!("f{:08x}", (&v1301).to_bits()));
    o.push_str(" relative_distance=");
    let v1302 = (&v.relative_distance).get();
    o.push_str(&format!("f{:08x}", (&v1302).to_bits()));
    o.push_str(" relative_object=");
    {
        let v1303 = (&v.relative_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1303)));
    }
    o.push_str(" relative_position=");
    let v1304 = (&v.relative_position).get();
    o.push_str(if *(&v1304) { "true" } else { "false" });
    o.push_str(" ships=");
    {
        let v1305 = (&v.ships).borrow();
        o.push('[');
        for (i, v1306) in (&*v1305).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionShip(v1306, o);
        }
        o.push(']');
    }
    o.push_str(" system=");
    {
        let v1307 = (&v.system).borrow();
        match (&*v1307) {
            Some(v1308) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" transform=");
    let v1309 = (&v.transform).get();
    sp_Transform((&v1309), o);
    o.push('}');
}

pub fn s_MissionInvulnerable(v: &MissionInvulnerable, o: &mut String) {
    o.push_str("MissionInvulnerable{");
    o.push_str("allow_player_damage=");
    o.push_str(if *(&v.allow_player_damage) {
        "true"
    } else {
        "false"
    });
    o.push_str(" max_hit_point_loss=");
    o.push_str(&format!("f{:08x}", (&v.max_hit_point_loss).to_bits()));
    o.push_str(" name=");
    {
        let v1310 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1310)));
    }
    o.push('}');
}

pub fn s_MissionOwnedObject(v: &MissionOwnedObject, o: &mut String) {
    o.push_str("MissionOwnedObject{");
    o.push_str("follow_stage=");
    let v1311 = (&v.follow_stage).get();
    o.push_str(&format!("{}", *(&v1311) as i64));
    o.push_str(" object=");
    {
        let v1312 = (&v.object).borrow();
        match (&*v1312) {
            Some(v1313) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push('}');
}

pub fn s_MissionNagList(v: &MissionNagList, o: &mut String) {
    o.push_str("MissionNagList{");
    o.push_str("objects=");
    {
        let v1314 = (&v.objects).borrow();
        o.push('{');
        for (i, (v1315, v1316)) in (&*v1314).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            o.push_str(&format!("{}", v1315));
            o.push_str(", ");
            t_MissionNag(v1316, o);
            o.push(')');
        }
        o.push('}');
    }
    o.push_str(" quiet=");
    let v1317 = (&v.quiet).get();
    o.push_str(if *(&v1317) { "true" } else { "false" });
    o.push('}');
}

pub fn s_MissionNavPath(v: &MissionNavPath, o: &mut String) {
    o.push_str("MissionNavPath{");
    o.push_str("active=");
    let v1318 = (&v.active).get();
    o.push_str(if *(&v1318) { "true" } else { "false" });
    o.push_str(" arrival_ids=");
    let v1319 = (&v.arrival_ids).get();
    o.push_str(&format!("{}", (&v1319).0 as i64));
    o.push_str(" has_arrived=");
    let v1320 = (&v.has_arrived).get();
    o.push_str(if *(&v1320) { "true" } else { "false" });
    o.push_str(" legs=");
    {
        let v1321 = (&v.legs).borrow();
        o.push('[');
        for (i, v1322) in (&*v1321).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str("<>");
        }
        o.push(']');
    }
    o.push_str(" objectives=");
    s_OwnedObjectiveList((&**(&v.objectives)), o);
    o.push_str(" path_ids=");
    let v1323 = (&v.path_ids).get();
    o.push_str(&format!("{}", (&v1323).0 as i64));
    o.push_str(" path_state=");
    let v1324 = (&v.path_state).get();
    o.push_str(&format!("{}", *(&v1324) as i64));
    o.push_str(" target_id=");
    let v1325 = (&v.target_id).get();
    sp_ObjectId((&v1325), o);
    o.push_str(" target_name=");
    {
        let v1326 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1326)));
    }
    o.push_str(" target_position=");
    let v1327 = (&v.target_position).get();
    sp_Vector((&v1327), o);
    o.push_str(" target_radius=");
    let v1328 = (&v.target_radius).get();
    o.push_str(&format!("f{:08x}", (&v1328).to_bits()));
    o.push_str(" target_system=");
    let v1329 = (&v.target_system).get();
    sp_SystemId((&v1329), o);
    o.push_str(" timer_id=");
    let v1330 = (&v.timer_id).get();
    o.push_str(&format!("{}", (&v1330)));
    o.push('}');
}

pub fn s_SpaceNpc(v: &SpaceNpc, o: &mut String) {
    o.push_str("SpaceNpc{");
    o.push_str("affiliation=");
    let v1331 = (&v.affiliation).get();
    sp_ReputationGroupId((&v1331), o);
    o.push_str(" costume=");
    {
        let v1332 = (&v.costume).borrow();
        sp_Costume((&*v1332), o);
    }
    o.push_str(" individual_name=");
    let v1333 = (&v.individual_name).get();
    o.push_str(&format!("{}", (&v1333).0 as i64));
    o.push_str(" npc_ship_archetype=");
    let v1334 = (&v.npc_ship_archetype).get();
    sp_IdString((&v1334), o);
    o.push_str(" voice=");
    let v1335 = (&v.voice).get();
    o.push_str(&format!("{}", (&v1335)));
    o.push('}');
}

pub fn s_DirectiveList(v: &DirectiveList, o: &mut String) {
    {
        let v1336 = (&v.base).borrow();
        o.push('[');
        for (i, v1337) in (&*v1336).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_NpcDirective(v1337, o);
        }
        o.push(']');
    }
}

pub fn s_MissionPlayer(v: &MissionPlayer, o: &mut String) {
    o.push_str("MissionPlayer{");
    o.push_str("id=");
    sp_ClientId((&v.id), o);
    o.push_str(" in_trade_lane=");
    let v1338 = (&v.in_trade_lane).get();
    o.push_str(if *(&v1338) { "true" } else { "false" });
    o.push_str(" objectives=");
    s_OwnedObjectiveList((&**(&v.objectives)), o);
    o.push_str(" record=");
    {
        let v1339 = (&v.record).borrow();
        match (&*v1339) {
            Some(v1340) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" resending=");
    let v1341 = (&v.resending).get();
    o.push_str(if *(&v1341) { "true" } else { "false" });
    o.push_str(" sent_objectives=");
    s_OwnedObjectiveList((&**(&v.sent_objectives)), o);
    o.push('}');
}

pub fn s_MissionRandomEncounter(v: &MissionRandomEncounter, o: &mut String) {
    o.push_str("MissionRandomEncounter{");
    o.push_str("enabled=");
    let v1342 = (&v.enabled).get();
    o.push_str(if *(&v1342) { "true" } else { "false" });
    o.push_str(" groups=");
    {
        let v1343 = (&v.groups).borrow();
        o.push('[');
        for (i, v1344) in (&*v1343).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_MissionWingGroup((&**v1344), o);
        }
        o.push(']');
    }
    o.push_str(" id=");
    let v1345 = (&v.id).get();
    sp_IdString((&v1345), o);
    o.push_str(" name=");
    {
        let v1346 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1346)));
    }
    o.push_str(" next_group=");
    let v1347 = (&v.next_group).get();
    o.push_str(&format!("{}", (&v1347)));
    o.push_str(" parameterizer=");
    {
        let v1348 = (&v.parameterizer).borrow();
        match (&*v1348) {
            Some(v1349) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" parameters=");
    {
        let v1350 = (&v.parameters).borrow();
        match (&*v1350) {
            Some(v1351) => {
                t_RandomEncounterParameters(v1351, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" ships_joined=");
    let v1352 = (&v.ships_joined).get();
    o.push_str(&format!("{}", (&v1352)));
    o.push('}');
}

pub fn s_MissionReputationChangeRequest(v: &MissionReputationChangeRequest, o: &mut String) {
    o.push_str("MissionReputationChangeRequest{");
    o.push_str("groups=");
    {
        let v1353 = (&**(&v.groups)).base.borrow();
        o.push('[');
        for (i, v1354) in (&*v1353).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ReputationGroupId(v1354, o);
        }
        o.push(']');
    }
    o.push_str(" offered=");
    let v1355 = (&v.offered).get();
    o.push_str(if *(&v1355) { "true" } else { "false" });
    o.push_str(" pending=");
    let v1356 = (&v.pending).get();
    o.push_str(if *(&v1356) { "true" } else { "false" });
    o.push_str(" system=");
    let v1357 = (&v.system).get();
    sp_SystemId((&v1357), o);
    o.push('}');
}

pub fn s_MissionRtc(v: &MissionRtc, o: &mut String) {
    o.push_str("MissionRtc{");
    o.push_str("file=");
    {
        let v1358 = (&v.file).borrow();
        o.push_str(&format!("\"{}\"", (&*v1358)));
    }
    o.push_str(" info=");
    {
        let v1359 = (&v.info).borrow();
        match (&*v1359) {
            Some(v1360) => {
                s_SceneInfo((&**v1360), o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" played=");
    let v1361 = (&v.played).get();
    o.push_str(if *(&v1361) { "true" } else { "false" });
    o.push_str(" repeatable=");
    let v1362 = (&v.repeatable).get();
    o.push_str(if *(&v1362) { "true" } else { "false" });
    o.push_str(" scene=");
    let v1363 = (&v.scene).get();
    o.push_str(&format!("{}", (&v1363)));
    o.push('}');
}

pub fn s_MissionStoredEncounter(v: &MissionStoredEncounter, o: &mut String) {
    o.push_str("MissionStoredEncounter{");
    o.push_str("behavior=");
    {
        let v1364 = (&v.behavior).borrow();
        match (&*v1364) {
            Some(v1365) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" leader=");
    let v1366 = (&v.leader).get();
    o.push_str(&format!("{}", (&v1366)));
    o.push_str(" names=");
    {
        let v1367 = (&v.names).borrow();
        o.push('[');
        for (i, v1368) in (&*v1367).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1368));
        }
        o.push(']');
    }
    o.push_str(" object_list_priority=");
    let v1369 = (&v.object_list_priority).get();
    o.push_str(&format!("{}", (&v1369).0 as i64));
    o.push_str(" objectives=");
    s_DirectiveList((&**(&v.objectives)), o);
    o.push_str(" owner=");
    let v1370 = (&v.owner).get();
    sp_IdString((&v1370), o);
    o.push_str(" ship_count=");
    let v1371 = (&v.ship_count).get();
    o.push_str(&format!("{}", (&v1371)));
    o.push_str(" ship_types=");
    {
        let v1372 = (&v.ship_types).borrow();
        o.push('[');
        for (i, v1373) in (&*v1372).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            {
                let v1374 = (&**(&v1373.0)).base.borrow();
                o.push('[');
                for (i, v1375) in (&*v1374).iter().enumerate() {
                    if i > 0 {
                        o.push_str(", ");
                    }
                    o.push_str(&format!("{}", v1375));
                }
                o.push(']');
            }
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v1373.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" transform=");
    let v1376 = (&v.transform).get();
    sp_Transform((&v1376), o);
    o.push('}');
}

pub fn s_MissionTimer(v: &MissionTimer, o: &mut String) {
    o.push_str("MissionTimer{");
    o.push_str("action=");
    {
        let v1377 = (&v.action).borrow();
        match (&*v1377) {
            Some(v1378) => {
                t_TriggerAction(v1378, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" time_left=");
    let v1379 = (&v.time_left).get();
    o.push_str(&format!("f{:08x}", (&v1379).to_bits()));
    o.push('}');
}

pub fn s_MissionVibe(v: &MissionVibe, o: &mut String) {
    o.push_str("MissionVibe{");
    o.push_str("attitude=");
    let v1380 = (&v.attitude).get();
    o.push_str(&format!("f{:08x}", (&v1380).to_bits()));
    o.push_str(" from_nickname=");
    {
        let v1381 = (&v.from_nickname).borrow();
        o.push_str(&format!("\"{}\"", (&*v1381)));
    }
    o.push_str(" from_reputation=");
    let v1382 = (&v.from_reputation).get();
    o.push_str(&format!("{}", (&v1382)));
    o.push_str(" to_nickname=");
    {
        let v1383 = (&v.to_nickname).borrow();
        o.push_str(&format!("\"{}\"", (&*v1383)));
    }
    o.push_str(" to_reputation=");
    let v1384 = (&v.to_reputation).get();
    o.push_str(&format!("{}", (&v1384)));
    o.push('}');
}

pub fn s_DialogLine(v: &DialogLine, o: &mut String) {
    o.push_str("DialogLine{");
    o.push_str("comm=");
    s_ControlledObjectComm((&**(&v.comm)), o);
    o.push_str(" first=");
    let v1385 = (&v.first).get();
    o.push_str(if *(&v1385) { "true" } else { "false" });
    o.push_str(" listener=");
    {
        let v1386 = (&v.listener).borrow();
        o.push_str(&format!("\"{}\"", (&*v1386)));
    }
    o.push_str(" speaker=");
    {
        let v1387 = (&v.speaker).borrow();
        o.push_str(&format!("\"{}\"", (&*v1387)));
    }
    o.push('}');
}

pub fn t_MissionLoot(v: &Rc<dyn MissionLoot>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<MissionLootBase>() {
        s_MissionLootBase(x, o);
        return;
    }
    o.push_str("?MissionLoot");
}

pub fn t_MetaBehaviorDefinition(v: &Rc<dyn MetaBehaviorDefinition>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<DockGuideDefinition>() {
        s_DockGuideDefinition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<GotoGuideDefinitionBase>() {
        s_GotoGuideDefinitionBase(x, o);
        return;
    }
    o.push_str("?MetaBehaviorDefinition");
}

pub fn t_MissionSolar(v: &Rc<dyn MissionSolar>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<MissionSolarBase>() {
        s_MissionSolarBase(x, o);
        return;
    }
    o.push_str("?MissionSolar");
}

pub fn t_TriggerAction(v: &Rc<dyn TriggerAction>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<ActivateTriggerAction>() {
        s_ActivateTriggerAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<AddAmbientAction>() {
        s_AddAmbientAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<AddCutsceneAction>() {
        s_AddCutsceneAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<AdjustAccountAction>() {
        s_AdjustAccountAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<AdjustHealthAction>() {
        s_AdjustHealthAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CallThornAction>() {
        s_CallThornAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ChangeStateAction>() {
        s_ChangeStateAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CloakAction>() {
        s_CloakAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DeactivateTriggerAction>() {
        s_DeactivateTriggerAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DebugMessageAction>() {
        s_DebugMessageAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DestroyAction>() {
        s_DestroyAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DisableEncounterAction>() {
        s_DisableEncounterAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DisableFriendlyFireAction>() {
        s_DisableFriendlyFireAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DisableTradelaneAction>() {
        s_DisableTradelaneAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DockRequestAction>() {
        s_DockRequestAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<EnableEncounterAction>() {
        s_EnableEncounterAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<EnableManeuverAction>() {
        s_EnableManeuverAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<EtherCommAction>() {
        s_EtherCommAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ForceLandAction>() {
        s_ForceLandAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<GcsClampAction>() {
        s_GcsClampAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<GiveMetaBehaviorAction>() {
        s_GiveMetaBehaviorAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<GiveNeuroNetObjectivesAction>() {
        s_GiveNeuroNetObjectivesAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<GiveObjectiveListAction>() {
        s_GiveObjectiveListAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<HostileClampAction>() {
        s_HostileClampAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<InvulnerableAction>() {
        s_InvulnerableAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<JumperAction>() {
        s_JumperAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LightFuseAction>() {
        s_LightFuseAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LockDockAction>() {
        s_LockDockAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LockManeuversAction>() {
        s_LockManeuversAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<MarkObjectAction>() {
        s_MarkObjectAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<MovePlayerAction>() {
        s_MovePlayerAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NagClampAction>() {
        s_NagClampAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NagDistanceLeavingAction>() {
        s_NagDistanceLeavingAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NagDistanceTowardsAction>() {
        s_NagDistanceTowardsAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NagGreetAction>() {
        s_NagGreetAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NagOffAction>() {
        s_NagOffAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NeuroNetIdsAction>() {
        s_NeuroNetIdsAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NeuroNetPathAction>() {
        s_NeuroNetPathAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PilotParametersAction>() {
        s_PilotParametersAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayMusicAction>() {
        s_PlayMusicAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayNeuroNetAction>() {
        s_PlayNeuroNetAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlaySoundEffectAction>() {
        s_PlaySoundEffectAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerCanDockAction>() {
        s_PlayerCanDockAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerCanTradelaneAction>() {
        s_PlayerCanTradelaneAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerEnemyClampAction>() {
        s_PlayerEnemyClampAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerFormationAction>() {
        s_PlayerFormationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerObjectIdleAction>() {
        s_PlayerObjectIdleAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PopUpDialogAction>() {
        s_PopUpDialogAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RandomPopulationAction>() {
        s_RandomPopulationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RandomPopulationAttackClampAction>() {
        s_RandomPopulationAttackClampAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RandomPopulationSphereAction>() {
        s_RandomPopulationSphereAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RandomPopulationTradelaneAttacksAction>() {
        s_RandomPopulationTradelaneAttacksAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RelocateFormationAction>() {
        s_RelocateFormationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RelocateShipAction>() {
        s_RelocateShipAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RemoveAmbientAction>() {
        s_RemoveAmbientAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RemoveCargoAction>() {
        s_RemoveCargoAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RemoveCutsceneAction>() {
        s_RemoveCutsceneAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ReputationChangeRequestAction>() {
        s_ReputationChangeRequestAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RevertCameraAction>() {
        s_RevertCameraAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SaveAction>() {
        s_SaveAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SendCommAction>() {
        s_SendCommAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetFleeAction>() {
        s_SetFleeAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetInitialPlayerPositionAction>() {
        s_SetInitialPlayerPositionAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetLifetimeAction>() {
        s_SetLifetimeAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetNeuroNetHiddenAction>() {
        s_SetNeuroNetHiddenAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetNeuroNetObjectiveAction>() {
        s_SetNeuroNetObjectiveAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetNeuroNetStateAction>() {
        s_SetNeuroNetStateAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetOfferAction>() {
        s_SetOfferAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetOrientationAction>() {
        s_SetOrientationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetPriorityAction>() {
        s_SetPriorityAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetReputationAction>() {
        s_SetReputationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetShipAndLoadoutAction>() {
        s_SetShipAndLoadoutAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetTitleAction>() {
        s_SetTitleAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetVibeAction>() {
        s_SetVibeAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetVibeLabelAction>() {
        s_SetVibeLabelAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetVibeLabelToShipAction>() {
        s_SetVibeLabelToShipAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetVibeOfferBaseHackAction>() {
        s_SetVibeOfferBaseHackAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SetVibeShipToLabelAction>() {
        s_SetVibeShipToLabelAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpawnFormationAction>() {
        s_SpawnFormationAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpawnLootAction>() {
        s_SpawnLootAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpawnShipAction>() {
        s_SpawnShipAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpawnShipRelativeAction>() {
        s_SpawnShipRelativeAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpawnSolarAction>() {
        s_SpawnSolarAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<StartDialogAction>() {
        s_StartDialogAction(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<StaticCameraAction>() {
        s_StaticCameraAction(x, o);
        return;
    }
    o.push_str("?TriggerAction");
}

pub fn t_TriggerCondition(v: &Rc<dyn TriggerCondition>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<BaseEnterCondition>() {
        s_BaseEnterCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<BaseExitCondition>() {
        s_BaseExitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CargoScannedCondition>() {
        s_CargoScannedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CharacterSelectCondition>() {
        s_CharacterSelectCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CommCompleteCondition>() {
        s_CommCompleteCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CompareToPlaneCondition>() {
        s_CompareToPlaneCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<CutsceneDoneCondition>() {
        s_CutsceneDoneCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DestroyedCondition>() {
        s_DestroyedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DistanceCircleCondition>() {
        s_DistanceCircleCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DistanceToPositionCondition>() {
        s_DistanceToPositionCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DistanceToPositionLabelCondition>() {
        s_DistanceToPositionLabelCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<DistanceToShipCondition>() {
        s_DistanceToShipCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<EncounterLaunchedCondition>() {
        s_EncounterLaunchedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<HasMissionCondition>() {
        s_HasMissionCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<HealthDecreasedCondition>() {
        s_HealthDecreasedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<InSpaceCondition>() {
        s_InSpaceCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<InTradelaneCondition>() {
        s_InTradelaneCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<InZoneCondition>() {
        s_InZoneCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<JumpInCompleteCondition>() {
        s_JumpInCompleteCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<JumpgateActivatedCondition>() {
        s_JumpgateActivatedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LaunchCompleteCondition>() {
        s_LaunchCompleteCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LocationEnterCondition>() {
        s_LocationEnterCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LocationExitCondition>() {
        s_LocationExitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<LootAcquiredCondition>() {
        s_LootAcquiredCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<MissionResponseCondition>() {
        s_MissionResponseCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcSystemEnterCondition>() {
        s_NpcSystemEnterCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcSystemExitCondition>() {
        s_NpcSystemExitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerLaunchCondition>() {
        s_PlayerLaunchCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PlayerManeuverCondition>() {
        s_PlayerManeuverCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<PopUpDialogCondition>() {
        s_PopUpDialogCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ProjectileHitCondition>() {
        s_ProjectileHitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ProjectileHitShipToLabelCondition>() {
        s_ProjectileHitShipToLabelCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<RumorHeardCondition>() {
        s_RumorHeardCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpaceEnterCondition>() {
        s_SpaceEnterCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SpaceExitCondition>() {
        s_SpaceExitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SystemEnterCondition>() {
        s_SystemEnterCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<SystemExitCondition>() {
        s_SystemExitCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TetherBrokeCondition>() {
        s_TetherBrokeCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TimerCondition>() {
        s_TimerCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TradelaneEnteredCondition>() {
        s_TradelaneEnteredCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TradelaneExitedCondition>() {
        s_TradelaneExitedCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TrueCondition>() {
        s_TrueCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<WatchTriggerCondition>() {
        s_WatchTriggerCondition(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<WatchVibeCondition>() {
        s_WatchVibeCondition(x, o);
        return;
    }
    o.push_str("?TriggerCondition");
}

pub fn s_OwnedObjectiveList(v: &OwnedObjectiveList, o: &mut String) {
    {
        let v1388 = (&v.base.base).borrow();
        o.push('[');
        for (i, v1389) in (&*v1388).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            t_MissionObjective(v1389, o);
        }
        o.push(']');
    }
}

pub fn s_MissionWingGroup(v: &MissionWingGroup, o: &mut String) {
    o.push_str("MissionWingGroup{");
    o.push_str("label=");
    let v1390 = (&v.label).get();
    sp_IdString((&v1390), o);
    o.push_str(" leader=");
    let v1391 = (&v.leader).get();
    o.push_str(&format!("{}", (&v1391)));
    o.push_str(" member_label=");
    let v1392 = (&v.member_label).get();
    sp_IdString((&v1392), o);
    o.push_str(" ships=");
    {
        let v1393 = (&v.ships).borrow();
        o.push('[');
        for (i, v1394) in (&*v1393).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ObjectId(v1394, o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_SceneInfo(v: &SceneInfo, o: &mut String) {
    o.push_str("SceneInfo{");
    o.push_str("actors=");
    {
        let v1395 = (&v.actors).borrow();
        o.push('[');
        for (i, v1396) in (&*v1395).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_SceneActor((&**v1396), o);
        }
        o.push(']');
    }
    o.push_str(" autoplay=");
    let v1397 = (&v.autoplay).get();
    o.push_str(if *(&v1397) { "true" } else { "false" });
    o.push_str(" base_2=");
    let v1398 = (&v.base_2).get();
    sp_BaseId((&v1398), o);
    o.push_str(" location=");
    let v1399 = (&v.location).get();
    sp_RoomId((&v1399), o);
    o.push_str(" mission_text=");
    let v1400 = (&v.mission_text).get();
    o.push_str(&format!("{}", (&v1400).0 as i64));
    o.push_str(" relocate_location=");
    let v1401 = (&v.relocate_location).get();
    sp_RoomId((&v1401), o);
    o.push_str(" reserved_placements=");
    {
        let v1402 = (&v.reserved_placements).borrow();
        o.push('[');
        for (i, v1403) in (&*v1402).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1403));
        }
        o.push(']');
    }
    o.push_str(" rtc=");
    let v1404 = (&v.rtc).get();
    o.push_str(&format!("{}", (&v1404)));
    o.push_str(" start_room=");
    let v1405 = (&v.start_room).get();
    sp_RoomId((&v1405), o);
    o.push_str(" strings=");
    {
        let v1406 = (&v.strings).borrow();
        o.push('[');
        for (i, v1407) in (&*v1406).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_SceneString((&**v1407), o);
        }
        o.push(']');
    }
    o.push_str(" text=");
    let v1408 = (&v.text).get();
    o.push_str(&format!("{}", (&v1408).0 as i64));
    o.push('}');
}

pub fn s_ControlledObjectComm(v: &ControlledObjectComm, o: &mut String) {
    o.push_str("ControlledObjectComm{");
    o.push_str("id=");
    let v1409 = (&v.id).get();
    o.push_str(&format!("{}", (&v1409)));
    o.push_str(" receiver=");
    let v1410 = (&v.receiver).get();
    sp_ObjectId((&v1410), o);
    o.push_str(" voice=");
    let v1411 = (&v.voice).get();
    o.push_str(&format!("{}", (&v1411)));
    o.push('}');
}

pub fn s_MissionLootBase(v: &MissionLootBase, o: &mut String) {
    o.push_str("MissionLoot{");
    o.push_str("id=");
    let v1412 = (&v.id).get();
    sp_ObjectId((&v1412), o);
    o.push_str(" is_mission_loot=");
    let v1413 = (&v.is_mission_loot).get();
    o.push_str(if *(&v1413) { "true" } else { "false" });
    o.push_str(" labels=");
    {
        let v1414 = (&v.labels).borrow();
        o.push('[');
        for (i, v1415) in (&*v1414).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1415));
        }
        o.push(']');
    }
    o.push_str(" loot=");
    s_SpaceObjectsLootInfo((&**(&v.loot)), o);
    o.push_str(" name=");
    {
        let v1416 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1416)));
    }
    o.push_str(" relative_object=");
    {
        let v1417 = (&v.relative_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1417)));
    }
    o.push_str(" relative_offset=");
    let v1418 = (&v.relative_offset).get();
    sp_Vector((&v1418), o);
    o.push_str(" relative_position=");
    let v1419 = (&v.relative_position).get();
    o.push_str(if *(&v1419) { "true" } else { "false" });
    o.push('}');
}

pub fn s_DockGuideDefinition(v: &DockGuideDefinition, o: &mut String) {
    o.push_str("DockGuideDefinition{");
    o.push_str("destination=");
    let v1420 = (&v.base.destination).get();
    sp_Vector((&v1420), o);
    o.push_str(" dock_target=");
    let v1421 = (&v.dock_target).get();
    sp_ObjectId((&v1421), o);
    o.push_str(" lead=");
    let v1422 = (&v.base.lead).get();
    o.push_str(if *(&v1422) { "true" } else { "false" });
    o.push_str(" line=");
    {
        let v1423 = (&v.base.base.line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1423)));
    }
    o.push_str(" offset=");
    let v1424 = (&v.base.offset).get();
    sp_Vector((&v1424), o);
    o.push_str(" owner=");
    {
        let v1425 = (&v.base.base.base.owner).borrow();
        match (&*v1425) {
            Some(v1426) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" priority=");
    let v1427 = (&v.base.priority).get();
    o.push_str(&format!("{}", (&v1427).0 as i64));
    o.push_str(" radius=");
    let v1428 = (&v.base.radius).get();
    o.push_str(&format!("f{:08x}", (&v1428).to_bits()));
    o.push_str(" target=");
    {
        let v1429 = (&v.base.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1429)));
    }
    o.push_str(" type=");
    let v1430 = (&v.base.base.base.r#type).get();
    o.push_str(&format!("{}", *(&v1430) as i64));
    o.push_str(" waypoints=");
    {
        let v1431 = (&v.base.waypoints).borrow();
        o.push('[');
        for (i, v1432) in (&*v1431).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str("<>");
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_GotoGuideDefinitionBase(v: &GotoGuideDefinitionBase, o: &mut String) {
    o.push_str("GotoGuideDefinition{");
    o.push_str("destination=");
    let v1433 = (&v.destination).get();
    sp_Vector((&v1433), o);
    o.push_str(" lead=");
    let v1434 = (&v.lead).get();
    o.push_str(if *(&v1434) { "true" } else { "false" });
    o.push_str(" line=");
    {
        let v1435 = (&v.base.line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1435)));
    }
    o.push_str(" offset=");
    let v1436 = (&v.offset).get();
    sp_Vector((&v1436), o);
    o.push_str(" owner=");
    {
        let v1437 = (&v.base.base.owner).borrow();
        match (&*v1437) {
            Some(v1438) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" priority=");
    let v1439 = (&v.priority).get();
    o.push_str(&format!("{}", (&v1439).0 as i64));
    o.push_str(" radius=");
    let v1440 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v1440).to_bits()));
    o.push_str(" target=");
    {
        let v1441 = (&v.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1441)));
    }
    o.push_str(" type=");
    let v1442 = (&v.base.base.r#type).get();
    o.push_str(&format!("{}", *(&v1442) as i64));
    o.push_str(" waypoints=");
    {
        let v1443 = (&v.waypoints).borrow();
        o.push('[');
        for (i, v1444) in (&*v1443).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str("<>");
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_MissionSolarBase(v: &MissionSolarBase, o: &mut String) {
    o.push_str("MissionSolar{");
    o.push_str("archetype=");
    let v1445 = (&v.archetype).get();
    sp_ArchetypeId((&v1445), o);
    o.push_str(" base_2=");
    let v1446 = (&v.base_2).get();
    sp_BaseId((&v1446), o);
    o.push_str(" costume=");
    {
        let v1447 = (&v.costume).borrow();
        sp_Costume((&*v1447), o);
    }
    o.push_str(" faction=");
    let v1448 = (&v.faction).get();
    sp_ReputationGroupId((&v1448), o);
    o.push_str(" has_pilot=");
    let v1449 = (&v.has_pilot).get();
    o.push_str(if *(&v1449) { "true" } else { "false" });
    o.push_str(" id=");
    let v1450 = (&v.id).get();
    sp_ObjectId((&v1450), o);
    o.push_str(" labels=");
    {
        let v1451 = (&v.labels).borrow();
        o.push('[');
        for (i, v1452) in (&*v1451).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1452));
        }
        o.push(']');
    }
    o.push_str(" loadout=");
    let v1453 = (&v.loadout).get();
    o.push_str(&format!("{}", (&v1453)));
    o.push_str(" name=");
    {
        let v1454 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1454)));
    }
    o.push_str(" personality=");
    s_ShipAiPersonality((&**(&v.personality)), o);
    o.push_str(" radius=");
    let v1455 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v1455).to_bits()));
    o.push_str(" state=");
    let v1456 = (&v.state).get();
    o.push_str(&format!("{}", *(&v1456) as i64));
    o.push_str(" system=");
    let v1457 = (&v.system).get();
    sp_SystemId((&v1457), o);
    o.push_str(" text=");
    sp_FormattedText((&**(&v.text)), o);
    o.push_str(" transform=");
    let v1458 = (&v.transform).get();
    sp_Transform((&v1458), o);
    o.push_str(" visit=");
    let v1459 = (&v.visit).get();
    o.push_str(&format!("{}", (&v1459).0 as i64));
    o.push_str(" voice=");
    let v1460 = (&v.voice).get();
    o.push_str(&format!("{}", (&v1460)));
    o.push('}');
}

pub fn s_ActivateTriggerAction(v: &ActivateTriggerAction, o: &mut String) {
    o.push_str("ActivateTriggerAction{");
    o.push_str("target=");
    let v1461 = (&v.target).get();
    sp_IdString((&v1461), o);
    o.push_str(" trigger=");
    let v1462 = (&v.base.trigger).get();
    sp_IdString((&v1462), o);
    o.push('}');
}

pub fn s_AddAmbientAction(v: &AddAmbientAction, o: &mut String) {
    o.push_str("AddAmbientAction{");
    o.push_str("scene=");
    s_MissionAmbientScene((&**(&v.scene)), o);
    o.push_str(" trigger=");
    let v1463 = (&v.base.trigger).get();
    sp_IdString((&v1463), o);
    o.push('}');
}

pub fn s_AddCutsceneAction(v: &AddCutsceneAction, o: &mut String) {
    o.push_str("AddCutsceneAction{");
    o.push_str("file=");
    {
        let v1464 = (&v.file).borrow();
        o.push_str(&format!("\"{}\"", (&*v1464)));
    }
    o.push_str(" repeatable=");
    let v1465 = (&v.repeatable).get();
    o.push_str(if *(&v1465) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1466 = (&v.base.trigger).get();
    sp_IdString((&v1466), o);
    o.push('}');
}

pub fn s_AdjustAccountAction(v: &AdjustAccountAction, o: &mut String) {
    o.push_str("AdjustAccountAction{");
    o.push_str("amount=");
    let v1467 = (&v.amount).get();
    o.push_str(&format!("{}", (&v1467)));
    o.push_str(" trigger=");
    let v1468 = (&v.base.trigger).get();
    sp_IdString((&v1468), o);
    o.push('}');
}

pub fn s_AdjustHealthAction(v: &AdjustHealthAction, o: &mut String) {
    o.push_str("AdjustHealthAction{");
    o.push_str("amount=");
    let v1469 = (&v.amount).get();
    o.push_str(&format!("f{:08x}", (&v1469).to_bits()));
    o.push_str(" label=");
    let v1470 = (&v.label).get();
    sp_IdString((&v1470), o);
    o.push_str(" trigger=");
    let v1471 = (&v.base.trigger).get();
    sp_IdString((&v1471), o);
    o.push('}');
}

pub fn s_CallThornAction(v: &CallThornAction, o: &mut String) {
    o.push_str("CallThornAction{");
    o.push_str("mode=");
    let v1472 = (&v.mode).get();
    o.push_str(&format!("{}", *(&v1472) as i64));
    o.push_str(" object=");
    {
        let v1473 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1473)));
    }
    o.push_str(" position=");
    let v1474 = (&v.position).get();
    sp_Vector((&v1474), o);
    o.push_str(" script=");
    {
        let v1475 = (&v.script).borrow();
        o.push_str(&format!("\"{}\"", (&*v1475)));
    }
    o.push_str(" trigger=");
    let v1476 = (&v.base.trigger).get();
    sp_IdString((&v1476), o);
    o.push('}');
}

pub fn s_ChangeStateAction(v: &ChangeStateAction, o: &mut String) {
    o.push_str("ChangeStateAction{");
    o.push_str("state=");
    let v1477 = (&v.state).get();
    o.push_str(&format!("{}", (&v1477).0 as i64));
    o.push_str(" text=");
    let v1478 = (&v.text).get();
    o.push_str(&format!("{}", (&v1478).0 as i64));
    o.push_str(" trigger=");
    let v1479 = (&v.base.trigger).get();
    sp_IdString((&v1479), o);
    o.push('}');
}

pub fn s_CloakAction(v: &CloakAction, o: &mut String) {
    o.push_str("CloakAction{");
    o.push_str("cloak=");
    let v1480 = (&v.cloak).get();
    o.push_str(if *(&v1480) { "true" } else { "false" });
    o.push_str(" label=");
    {
        let v1481 = (&v.label).borrow();
        o.push_str(&format!("\"{}\"", (&*v1481)));
    }
    o.push_str(" trigger=");
    let v1482 = (&v.base.trigger).get();
    sp_IdString((&v1482), o);
    o.push('}');
}

pub fn s_DeactivateTriggerAction(v: &DeactivateTriggerAction, o: &mut String) {
    o.push_str("DeactivateTriggerAction{");
    o.push_str("target=");
    let v1483 = (&v.target).get();
    sp_IdString((&v1483), o);
    o.push_str(" trigger=");
    let v1484 = (&v.base.trigger).get();
    sp_IdString((&v1484), o);
    o.push('}');
}

pub fn s_DebugMessageAction(v: &DebugMessageAction, o: &mut String) {
    o.push_str("DebugMessageAction{");
    o.push_str("trigger=");
    let v1485 = (&v.base.trigger).get();
    sp_IdString((&v1485), o);
    o.push('}');
}

pub fn s_DestroyAction(v: &DestroyAction, o: &mut String) {
    o.push_str("DestroyAction{");
    o.push_str("object=");
    {
        let v1486 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1486)));
    }
    o.push_str(" trigger=");
    let v1487 = (&v.base.trigger).get();
    sp_IdString((&v1487), o);
    o.push_str(" type=");
    let v1488 = (&v.r#type).get();
    o.push_str(&format!("{}", *(&v1488) as i64));
    o.push('}');
}

pub fn s_DisableEncounterAction(v: &DisableEncounterAction, o: &mut String) {
    o.push_str("DisableEncounterAction{");
    o.push_str("encounter=");
    {
        let v1489 = (&v.encounter).borrow();
        o.push_str(&format!("\"{}\"", (&*v1489)));
    }
    o.push_str(" trigger=");
    let v1490 = (&v.base.trigger).get();
    sp_IdString((&v1490), o);
    o.push('}');
}

pub fn s_DisableFriendlyFireAction(v: &DisableFriendlyFireAction, o: &mut String) {
    o.push_str("DisableFriendlyFireAction{");
    o.push_str("names=");
    {
        let v1491 = (&v.names).borrow();
        o.push('[');
        for (i, v1492) in (&*v1491).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v1492));
        }
        o.push(']');
    }
    o.push_str(" trigger=");
    let v1493 = (&v.base.trigger).get();
    sp_IdString((&v1493), o);
    o.push('}');
}

pub fn s_DisableTradelaneAction(v: &DisableTradelaneAction, o: &mut String) {
    o.push_str("DisableTradelaneAction{");
    o.push_str("ring=");
    let v1494 = (&v.ring).get();
    sp_ObjectId((&v1494), o);
    o.push_str(" trigger=");
    let v1495 = (&v.base.trigger).get();
    sp_IdString((&v1495), o);
    o.push('}');
}

pub fn s_DockRequestAction(v: &DockRequestAction, o: &mut String) {
    o.push_str("DockRequestAction{");
    o.push_str("target=");
    let v1496 = (&v.target).get();
    sp_ObjectId((&v1496), o);
    o.push_str(" trigger=");
    let v1497 = (&v.base.trigger).get();
    sp_IdString((&v1497), o);
    o.push('}');
}

pub fn s_EnableEncounterAction(v: &EnableEncounterAction, o: &mut String) {
    o.push_str("EnableEncounterAction{");
    o.push_str("encounter=");
    {
        let v1498 = (&v.encounter).borrow();
        o.push_str(&format!("\"{}\"", (&*v1498)));
    }
    o.push_str(" trigger=");
    let v1499 = (&v.base.trigger).get();
    sp_IdString((&v1499), o);
    o.push('}');
}

pub fn s_EnableManeuverAction(v: &EnableManeuverAction, o: &mut String) {
    o.push_str("EnableManeuverAction{");
    o.push_str("enable=");
    let v1500 = (&v.enable).get();
    o.push_str(if *(&v1500) { "true" } else { "false" });
    o.push_str(" maneuver=");
    let v1501 = (&v.maneuver).get();
    o.push_str(&format!("{}", (&v1501).0 as i64));
    o.push_str(" trigger=");
    let v1502 = (&v.base.trigger).get();
    sp_IdString((&v1502), o);
    o.push('}');
}

pub fn s_EtherCommAction(v: &EtherCommAction, o: &mut String) {
    o.push_str("EtherCommAction{");
    o.push_str("costume=");
    {
        let v1503 = (&v.costume).borrow();
        sp_Costume((&*v1503), o);
    }
    o.push_str(" line=");
    let v1504 = (&v.line).get();
    o.push_str(&format!("{}", (&v1504)));
    o.push_str(" priority=");
    let v1505 = (&v.priority).get();
    o.push_str(&format!("{}", (&v1505)));
    o.push_str(" sender=");
    {
        let v1506 = (&v.sender).borrow();
        o.push_str(&format!("\"{}\"", (&*v1506)));
    }
    o.push_str(" sender_name_ids=");
    let v1507 = (&v.sender_name_ids).get();
    o.push_str(&format!("{}", (&v1507).0 as i64));
    o.push_str(" trigger=");
    let v1508 = (&v.base.trigger).get();
    sp_IdString((&v1508), o);
    o.push_str(" voice=");
    let v1509 = (&v.voice).get();
    o.push_str(&format!("{}", (&v1509)));
    o.push('}');
}

pub fn s_ForceLandAction(v: &ForceLandAction, o: &mut String) {
    o.push_str("ForceLandAction{");
    o.push_str("base_2=");
    let v1510 = (&v.base_2).get();
    sp_BaseId((&v1510), o);
    o.push_str(" trigger=");
    let v1511 = (&v.base.trigger).get();
    sp_IdString((&v1511), o);
    o.push('}');
}

pub fn s_GcsClampAction(v: &GcsClampAction, o: &mut String) {
    o.push_str("GcsClampAction{");
    o.push_str("clamp=");
    let v1512 = (&v.clamp).get();
    o.push_str(if *(&v1512) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1513 = (&v.base.trigger).get();
    sp_IdString((&v1513), o);
    o.push('}');
}

pub fn s_GiveMetaBehaviorAction(v: &GiveMetaBehaviorAction, o: &mut String) {
    o.push_str("GiveMetaBehaviorAction{");
    o.push_str("behavior=");
    let v1514 = (&v.behavior).get();
    sp_IdString((&v1514), o);
    o.push_str(" ship=");
    {
        let v1515 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1515)));
    }
    o.push_str(" trigger=");
    let v1516 = (&v.base.trigger).get();
    sp_IdString((&v1516), o);
    o.push('}');
}

pub fn s_GiveNeuroNetObjectivesAction(v: &GiveNeuroNetObjectivesAction, o: &mut String) {
    o.push_str("GiveNeuroNetObjectivesAction{");
    o.push_str("trigger=");
    let v1517 = (&v.base.trigger).get();
    sp_IdString((&v1517), o);
    o.push('}');
}

pub fn s_GiveObjectiveListAction(v: &GiveObjectiveListAction, o: &mut String) {
    o.push_str("GiveObjectiveListAction{");
    o.push_str("list=");
    let v1518 = (&v.list).get();
    sp_IdString((&v1518), o);
    o.push_str(" ship=");
    {
        let v1519 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1519)));
    }
    o.push_str(" trigger=");
    let v1520 = (&v.base.trigger).get();
    sp_IdString((&v1520), o);
    o.push('}');
}

pub fn s_HostileClampAction(v: &HostileClampAction, o: &mut String) {
    o.push_str("HostileClampAction{");
    o.push_str("clamp=");
    let v1521 = (&v.clamp).get();
    o.push_str(if *(&v1521) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1522 = (&v.base.trigger).get();
    sp_IdString((&v1522), o);
    o.push('}');
}

pub fn s_InvulnerableAction(v: &InvulnerableAction, o: &mut String) {
    o.push_str("InvulnerableAction{");
    o.push_str("allow_player_damage=");
    let v1523 = (&v.allow_player_damage).get();
    o.push_str(if *(&v1523) { "true" } else { "false" });
    o.push_str(" invulnerable=");
    let v1524 = (&v.invulnerable).get();
    o.push_str(if *(&v1524) { "true" } else { "false" });
    o.push_str(" max_hit_point_loss=");
    let v1525 = (&v.max_hit_point_loss).get();
    o.push_str(&format!("f{:08x}", (&v1525).to_bits()));
    o.push_str(" object=");
    {
        let v1526 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1526)));
    }
    o.push_str(" trigger=");
    let v1527 = (&v.base.trigger).get();
    sp_IdString((&v1527), o);
    o.push('}');
}

pub fn s_JumperAction(v: &JumperAction, o: &mut String) {
    o.push_str("JumperAction{");
    o.push_str("jumper=");
    let v1528 = (&v.jumper).get();
    o.push_str(if *(&v1528) { "true" } else { "false" });
    o.push_str(" label=");
    let v1529 = (&v.label).get();
    sp_IdString((&v1529), o);
    o.push_str(" trigger=");
    let v1530 = (&v.base.trigger).get();
    sp_IdString((&v1530), o);
    o.push('}');
}

pub fn s_LightFuseAction(v: &LightFuseAction, o: &mut String) {
    o.push_str("LightFuseAction{");
    o.push_str("delay=");
    let v1531 = (&v.delay).get();
    o.push_str(&format!("f{:08x}", (&v1531).to_bits()));
    o.push_str(" fuse=");
    {
        let v1532 = (&v.fuse).borrow();
        o.push_str(&format!("\"{}\"", (&*v1532)));
    }
    o.push_str(" object=");
    {
        let v1533 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1533)));
    }
    o.push_str(" trigger=");
    let v1534 = (&v.base.trigger).get();
    sp_IdString((&v1534), o);
    o.push('}');
}

pub fn s_LockDockAction(v: &LockDockAction, o: &mut String) {
    o.push_str("LockDockAction{");
    o.push_str("gate=");
    {
        let v1535 = (&v.gate).borrow();
        o.push_str(&format!("\"{}\"", (&*v1535)));
    }
    o.push_str(" lock=");
    let v1536 = (&v.lock).get();
    match (&v1536) {
        Some(v1537) => {
            o.push_str(if *v1537 { "true" } else { "false" });
        }
        None => o.push_str("null"),
    }
    o.push_str(" object=");
    {
        let v1538 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1538)));
    }
    o.push_str(" trigger=");
    let v1539 = (&v.base.trigger).get();
    sp_IdString((&v1539), o);
    o.push('}');
}

pub fn s_LockManeuversAction(v: &LockManeuversAction, o: &mut String) {
    o.push_str("LockManeuversAction{");
    o.push_str("lock=");
    let v1540 = (&v.lock).get();
    o.push_str(if *(&v1540) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1541 = (&v.base.trigger).get();
    sp_IdString((&v1541), o);
    o.push('}');
}

pub fn s_MarkObjectAction(v: &MarkObjectAction, o: &mut String) {
    o.push_str("MarkObjectAction{");
    o.push_str("marked=");
    let v1542 = (&v.marked).get();
    o.push_str(if *(&v1542) { "true" } else { "false" });
    o.push_str(" name=");
    {
        let v1543 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1543)));
    }
    o.push_str(" trigger=");
    let v1544 = (&v.base.trigger).get();
    sp_IdString((&v1544), o);
    o.push('}');
}

pub fn s_MovePlayerAction(v: &MovePlayerAction, o: &mut String) {
    o.push_str("MovePlayerAction{");
    o.push_str("position=");
    let v1545 = (&v.position).get();
    sp_Vector((&v1545), o);
    o.push_str(" range_squared=");
    let v1546 = (&v.range_squared).get();
    o.push_str(&format!("f{:08x}", (&v1546).to_bits()));
    o.push_str(" trigger=");
    let v1547 = (&v.base.trigger).get();
    sp_IdString((&v1547), o);
    o.push('}');
}

pub fn s_NagClampAction(v: &NagClampAction, o: &mut String) {
    o.push_str("NagClampAction{");
    o.push_str("clamp=");
    let v1548 = (&v.clamp).get();
    o.push_str(if *(&v1548) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1549 = (&v.base.trigger).get();
    sp_IdString((&v1549), o);
    o.push('}');
}

pub fn s_NagDistanceLeavingAction(v: &NagDistanceLeavingAction, o: &mut String) {
    o.push_str("NagDistanceLeavingAction{");
    o.push_str("distance=");
    let v1550 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v1550).to_bits()));
    o.push_str(" failure=");
    let v1551 = (&v.failure).get();
    o.push_str(&format!("{}", (&v1551).0 as i64));
    o.push_str(" has_position=");
    let v1552 = (&v.has_position).get();
    o.push_str(if *(&v1552) { "true" } else { "false" });
    o.push_str(" in_combat=");
    let v1553 = (&v.in_combat).get();
    o.push_str(if *(&v1553) { "true" } else { "false" });
    o.push_str(" nag=");
    let v1554 = (&v.nag).get();
    sp_IdString((&v1554), o);
    o.push_str(" out_of_combat=");
    let v1555 = (&v.out_of_combat).get();
    o.push_str(if *(&v1555) { "true" } else { "false" });
    o.push_str(" position=");
    let v1556 = (&v.position).get();
    sp_Vector((&v1556), o);
    o.push_str(" speaker=");
    {
        let v1557 = (&v.speaker).borrow();
        o.push_str(&format!("\"{}\"", (&*v1557)));
    }
    o.push_str(" target=");
    {
        let v1558 = (&v.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1558)));
    }
    o.push_str(" trigger=");
    let v1559 = (&v.base.trigger).get();
    sp_IdString((&v1559), o);
    o.push('}');
}

pub fn s_NagDistanceTowardsAction(v: &NagDistanceTowardsAction, o: &mut String) {
    o.push_str("NagDistanceTowardsAction{");
    o.push_str("distance=");
    let v1560 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v1560).to_bits()));
    o.push_str(" failure=");
    let v1561 = (&v.failure).get();
    o.push_str(&format!("{}", (&v1561).0 as i64));
    o.push_str(" in_combat=");
    let v1562 = (&v.in_combat).get();
    o.push_str(if *(&v1562) { "true" } else { "false" });
    o.push_str(" nag=");
    let v1563 = (&v.nag).get();
    sp_IdString((&v1563), o);
    o.push_str(" out_of_combat=");
    let v1564 = (&v.out_of_combat).get();
    o.push_str(if *(&v1564) { "true" } else { "false" });
    o.push_str(" position=");
    let v1565 = (&v.position).get();
    sp_Vector((&v1565), o);
    o.push_str(" speaker=");
    {
        let v1566 = (&v.speaker).borrow();
        o.push_str(&format!("\"{}\"", (&*v1566)));
    }
    o.push_str(" target=");
    {
        let v1567 = (&v.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1567)));
    }
    o.push_str(" trigger=");
    let v1568 = (&v.base.trigger).get();
    sp_IdString((&v1568), o);
    o.push('}');
}

pub fn s_NagGreetAction(v: &NagGreetAction, o: &mut String) {
    o.push_str("NagGreetAction{");
    o.push_str("nag=");
    let v1569 = (&v.nag).get();
    sp_IdString((&v1569), o);
    o.push_str(" speaker=");
    {
        let v1570 = (&v.speaker).borrow();
        o.push_str(&format!("\"{}\"", (&*v1570)));
    }
    o.push_str(" trigger=");
    let v1571 = (&v.base.trigger).get();
    sp_IdString((&v1571), o);
    o.push('}');
}

pub fn s_NagOffAction(v: &NagOffAction, o: &mut String) {
    o.push_str("NagOffAction{");
    o.push_str("nag=");
    let v1572 = (&v.nag).get();
    sp_IdString((&v1572), o);
    o.push_str(" trigger=");
    let v1573 = (&v.base.trigger).get();
    sp_IdString((&v1573), o);
    o.push('}');
}

pub fn s_NeuroNetIdsAction(v: &NeuroNetIdsAction, o: &mut String) {
    o.push_str("NeuroNetIdsAction{");
    o.push_str("text_ids=");
    let v1574 = (&v.text_ids).get();
    o.push_str(&format!("{}", (&v1574).0 as i64));
    o.push_str(" trigger=");
    let v1575 = (&v.base.trigger).get();
    sp_IdString((&v1575), o);
    o.push_str(" type=");
    let v1576 = (&v.r#type).get();
    o.push_str(&format!("{}", *(&v1576) as i64));
    o.push('}');
}

pub fn s_NeuroNetPathAction(v: &NeuroNetPathAction, o: &mut String) {
    o.push_str("NeuroNetPathAction{");
    o.push_str("arrival_ids=");
    let v1577 = (&v.arrival_ids).get();
    o.push_str(&format!("{}", (&v1577).0 as i64));
    o.push_str(" object=");
    {
        let v1578 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1578)));
    }
    o.push_str(" path_ids=");
    let v1579 = (&v.path_ids).get();
    o.push_str(&format!("{}", (&v1579).0 as i64));
    o.push_str(" position=");
    let v1580 = (&v.position).get();
    sp_Vector((&v1580), o);
    o.push_str(" system=");
    let v1581 = (&v.system).get();
    sp_SystemId((&v1581), o);
    o.push_str(" trigger=");
    let v1582 = (&v.base.trigger).get();
    sp_IdString((&v1582), o);
    o.push('}');
}

pub fn s_PilotParametersAction(v: &PilotParametersAction, o: &mut String) {
    o.push_str("PilotParametersAction{");
    o.push_str("flees=");
    let v1583 = (&v.flees).get();
    o.push_str(if *(&v1583) { "true" } else { "false" });
    o.push_str(" ship=");
    {
        let v1584 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1584)));
    }
    o.push_str(" trigger=");
    let v1585 = (&v.base.trigger).get();
    sp_IdString((&v1585), o);
    o.push('}');
}

pub fn s_PlayMusicAction(v: &PlayMusicAction, o: &mut String) {
    o.push_str("PlayMusicAction{");
    o.push_str("cancel=");
    let v1586 = (&v.cancel).get();
    o.push_str(if *(&v1586) { "true" } else { "false" });
    o.push_str(" music=");
    let v1587 = (&v.music).get();
    s_ClientAudioMusicSet((&v1587), o);
    o.push_str(" trigger=");
    let v1588 = (&v.base.trigger).get();
    sp_IdString((&v1588), o);
    o.push('}');
}

pub fn s_PlayNeuroNetAction(v: &PlayNeuroNetAction, o: &mut String) {
    o.push_str("PlayNeuroNetAction{");
    o.push_str("message=");
    let v1589 = (&v.message).get();
    o.push_str(&format!("{}", (&v1589)));
    o.push_str(" trigger=");
    let v1590 = (&v.base.trigger).get();
    sp_IdString((&v1590), o);
    o.push('}');
}

pub fn s_PlaySoundEffectAction(v: &PlaySoundEffectAction, o: &mut String) {
    o.push_str("PlaySoundEffectAction{");
    o.push_str("sound=");
    let v1591 = (&v.sound).get();
    o.push_str(&format!("{}", (&v1591)));
    o.push_str(" trigger=");
    let v1592 = (&v.base.trigger).get();
    sp_IdString((&v1592), o);
    o.push('}');
}

pub fn s_PlayerCanDockAction(v: &PlayerCanDockAction, o: &mut String) {
    o.push_str("PlayerCanDockAction{");
    o.push_str("can_dock=");
    let v1593 = (&v.can_dock).get();
    o.push_str(if *(&v1593) { "true" } else { "false" });
    o.push_str(" exceptions=");
    {
        let v1594 = (&v.exceptions).borrow();
        o.push('[');
        for (i, v1595) in (&*v1594).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ObjectId(v1595, o);
        }
        o.push(']');
    }
    o.push_str(" trigger=");
    let v1596 = (&v.base.trigger).get();
    sp_IdString((&v1596), o);
    o.push('}');
}

pub fn s_PlayerCanTradelaneAction(v: &PlayerCanTradelaneAction, o: &mut String) {
    o.push_str("PlayerCanTradelaneAction{");
    o.push_str("can_use_trade_lanes=");
    let v1597 = (&v.can_use_trade_lanes).get();
    o.push_str(if *(&v1597) { "true" } else { "false" });
    o.push_str(" exceptions=");
    {
        let v1598 = (&v.exceptions).borrow();
        o.push('[');
        for (i, v1599) in (&*v1598).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_TradeLaneException(v1599, o);
        }
        o.push(']');
    }
    o.push_str(" trigger=");
    let v1600 = (&v.base.trigger).get();
    sp_IdString((&v1600), o);
    o.push('}');
}

pub fn s_PlayerEnemyClampAction(v: &PlayerEnemyClampAction, o: &mut String) {
    o.push_str("PlayerEnemyClampAction{");
    o.push_str("max_enemies=");
    let v1601 = (&v.max_enemies).get();
    o.push_str(&format!("{}", (&v1601)));
    o.push_str(" min_enemies=");
    let v1602 = (&v.min_enemies).get();
    o.push_str(&format!("{}", (&v1602)));
    o.push_str(" trigger=");
    let v1603 = (&v.base.trigger).get();
    sp_IdString((&v1603), o);
    o.push('}');
}

pub fn s_PlayerFormationAction(v: &PlayerFormationAction, o: &mut String) {
    o.push_str("PlayerFormationAction{");
    o.push_str("formation=");
    {
        let v1604 = (&v.formation).borrow();
        match (&*v1604) {
            Some(v1605) => {
                s_Formation((&**v1605), o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" ship=");
    {
        let v1606 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1606)));
    }
    o.push_str(" trigger=");
    let v1607 = (&v.base.trigger).get();
    sp_IdString((&v1607), o);
    o.push('}');
}

pub fn s_PlayerObjectIdleAction(v: &PlayerObjectIdleAction, o: &mut String) {
    o.push_str("PlayerObjectIdleAction{");
    o.push_str("trigger=");
    let v1608 = (&v.base.trigger).get();
    sp_IdString((&v1608), o);
    o.push('}');
}

pub fn s_PopUpDialogAction(v: &PopUpDialogAction, o: &mut String) {
    o.push_str("PopUpDialogAction{");
    o.push_str("buttons=");
    let v1609 = (&v.buttons).get();
    s_DialogButtons((&v1609), o);
    o.push_str(" message=");
    let v1610 = (&v.message).get();
    o.push_str(&format!("{}", (&v1610).0 as i64));
    o.push_str(" title=");
    let v1611 = (&v.title).get();
    o.push_str(&format!("{}", (&v1611).0 as i64));
    o.push_str(" trigger=");
    let v1612 = (&v.base.trigger).get();
    sp_IdString((&v1612), o);
    o.push('}');
}

pub fn s_RandomPopulationAction(v: &RandomPopulationAction, o: &mut String) {
    o.push_str("RandomPopulationAction{");
    o.push_str("enabled=");
    let v1613 = (&v.enabled).get();
    o.push_str(if *(&v1613) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1614 = (&v.base.trigger).get();
    sp_IdString((&v1614), o);
    o.push('}');
}

pub fn s_RandomPopulationAttackClampAction(v: &RandomPopulationAttackClampAction, o: &mut String) {
    o.push_str("RandomPopulationAttackClampAction{");
    o.push_str("enabled=");
    let v1615 = (&v.enabled).get();
    o.push_str(if *(&v1615) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1616 = (&v.base.trigger).get();
    sp_IdString((&v1616), o);
    o.push('}');
}

pub fn s_RandomPopulationSphereAction(v: &RandomPopulationSphereAction, o: &mut String) {
    o.push_str("RandomPopulationSphereAction{");
    o.push_str("center=");
    let v1617 = (&v.center).get();
    sp_Vector((&v1617), o);
    o.push_str(" enabled=");
    let v1618 = (&v.enabled).get();
    o.push_str(if *(&v1618) { "true" } else { "false" });
    o.push_str(" radius=");
    let v1619 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v1619).to_bits()));
    o.push_str(" trigger=");
    let v1620 = (&v.base.trigger).get();
    sp_IdString((&v1620), o);
    o.push('}');
}

pub fn s_RandomPopulationTradelaneAttacksAction(
    v: &RandomPopulationTradelaneAttacksAction,
    o: &mut String,
) {
    o.push_str("RandomPopulationTradelaneAttacksAction{");
    o.push_str("enabled=");
    let v1621 = (&v.enabled).get();
    o.push_str(if *(&v1621) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1622 = (&v.base.trigger).get();
    sp_IdString((&v1622), o);
    o.push('}');
}

pub fn s_RelocateFormationAction(v: &RelocateFormationAction, o: &mut String) {
    o.push_str("RelocateFormationAction{");
    o.push_str("ship=");
    {
        let v1623 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1623)));
    }
    o.push_str(" transform=");
    let v1624 = (&v.transform).get();
    sp_Transform((&v1624), o);
    o.push_str(" trigger=");
    let v1625 = (&v.base.trigger).get();
    sp_IdString((&v1625), o);
    o.push('}');
}

pub fn s_RelocateShipAction(v: &RelocateShipAction, o: &mut String) {
    o.push_str("RelocateShipAction{");
    o.push_str("ship=");
    {
        let v1626 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1626)));
    }
    o.push_str(" transform=");
    let v1627 = (&v.transform).get();
    sp_Transform((&v1627), o);
    o.push_str(" trigger=");
    let v1628 = (&v.base.trigger).get();
    sp_IdString((&v1628), o);
    o.push('}');
}

pub fn s_RemoveAmbientAction(v: &RemoveAmbientAction, o: &mut String) {
    o.push_str("RemoveAmbientAction{");
    o.push_str("script=");
    {
        let v1629 = (&v.script).borrow();
        o.push_str(&format!("\"{}\"", (&*v1629)));
    }
    o.push_str(" trigger=");
    let v1630 = (&v.base.trigger).get();
    sp_IdString((&v1630), o);
    o.push('}');
}

pub fn s_RemoveCargoAction(v: &RemoveCargoAction, o: &mut String) {
    o.push_str("RemoveCargoAction{");
    o.push_str("cargo=");
    {
        let v1631 = (&v.cargo).borrow();
        o.push_str(&format!("\"{}\"", (&*v1631)));
    }
    o.push_str(" count=");
    let v1632 = (&v.count).get();
    o.push_str(&format!("{}", (&v1632)));
    o.push_str(" trigger=");
    let v1633 = (&v.base.trigger).get();
    sp_IdString((&v1633), o);
    o.push('}');
}

pub fn s_RemoveCutsceneAction(v: &RemoveCutsceneAction, o: &mut String) {
    o.push_str("RemoveCutsceneAction{");
    o.push_str("rtc=");
    {
        let v1634 = (&v.rtc).borrow();
        o.push_str(&format!("\"{}\"", (&*v1634)));
    }
    o.push_str(" trigger=");
    let v1635 = (&v.base.trigger).get();
    sp_IdString((&v1635), o);
    o.push('}');
}

pub fn s_ReputationChangeRequestAction(v: &ReputationChangeRequestAction, o: &mut String) {
    o.push_str("ReputationChangeRequestAction{");
    o.push_str("request=");
    s_MissionReputationChangeRequest((&**(&v.request)), o);
    o.push_str(" trigger=");
    let v1636 = (&v.base.trigger).get();
    sp_IdString((&v1636), o);
    o.push('}');
}

pub fn s_RevertCameraAction(v: &RevertCameraAction, o: &mut String) {
    o.push_str("RevertCameraAction{");
    o.push_str("trigger=");
    let v1637 = (&v.base.trigger).get();
    sp_IdString((&v1637), o);
    o.push('}');
}

pub fn s_SaveAction(v: &SaveAction, o: &mut String) {
    o.push_str("SaveAction{");
    o.push_str("save_point=");
    let v1638 = (&v.save_point).get();
    sp_IdString((&v1638), o);
    o.push_str(" text=");
    let v1639 = (&v.text).get();
    o.push_str(&format!("{}", (&v1639).0 as i64));
    o.push_str(" trigger=");
    let v1640 = (&v.base.trigger).get();
    sp_IdString((&v1640), o);
    o.push('}');
}

pub fn s_SendCommAction(v: &SendCommAction, o: &mut String) {
    o.push_str("SendCommAction{");
    o.push_str("costume=");
    {
        let v1641 = (&v.costume).borrow();
        sp_Costume((&*v1641), o);
    }
    o.push_str(" delay=");
    let v1642 = (&v.delay).get();
    o.push_str(&format!("{}", (&v1642)));
    o.push_str(" line=");
    let v1643 = (&v.line).get();
    o.push_str(&format!("{}", (&v1643)));
    o.push_str(" receiver=");
    {
        let v1644 = (&v.receiver).borrow();
        o.push_str(&format!("\"{}\"", (&*v1644)));
    }
    o.push_str(" sender=");
    {
        let v1645 = (&v.sender).borrow();
        o.push_str(&format!("\"{}\"", (&*v1645)));
    }
    o.push_str(" sender_name_ids=");
    let v1646 = (&v.sender_name_ids).get();
    o.push_str(&format!("{}", (&v1646).0 as i64));
    o.push_str(" trigger=");
    let v1647 = (&v.base.trigger).get();
    sp_IdString((&v1647), o);
    o.push_str(" voice=");
    let v1648 = (&v.voice).get();
    o.push_str(&format!("{}", (&v1648)));
    o.push('}');
}

pub fn s_SetFleeAction(v: &SetFleeAction, o: &mut String) {
    o.push_str("SetFleeAction{");
    o.push_str("distance=");
    let v1649 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v1649).to_bits()));
    o.push_str(" dock=");
    let v1650 = (&v.dock).get();
    o.push_str(if *(&v1650) { "true" } else { "false" });
    o.push_str(" mode=");
    let v1651 = (&v.mode).get();
    o.push_str(&format!("{}", *(&v1651) as i64));
    o.push_str(" object=");
    {
        let v1652 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1652)));
    }
    o.push_str(" position=");
    let v1653 = (&v.position).get();
    sp_Vector((&v1653), o);
    o.push_str(" ship=");
    {
        let v1654 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1654)));
    }
    o.push_str(" trigger=");
    let v1655 = (&v.base.trigger).get();
    sp_IdString((&v1655), o);
    o.push('}');
}

pub fn s_SetInitialPlayerPositionAction(v: &SetInitialPlayerPositionAction, o: &mut String) {
    o.push_str("SetInitialPlayerPositionAction{");
    o.push_str("transform=");
    let v1656 = (&v.transform).get();
    sp_Transform((&v1656), o);
    o.push_str(" trigger=");
    let v1657 = (&v.base.trigger).get();
    sp_IdString((&v1657), o);
    o.push('}');
}

pub fn s_SetLifetimeAction(v: &SetLifetimeAction, o: &mut String) {
    o.push_str("SetLifetimeAction{");
    o.push_str("lifetime=");
    let v1658 = (&v.lifetime).get();
    o.push_str(&format!("f{:08x}", (&v1658).to_bits()));
    o.push_str(" ship=");
    {
        let v1659 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1659)));
    }
    o.push_str(" trigger=");
    let v1660 = (&v.base.trigger).get();
    sp_IdString((&v1660), o);
    o.push('}');
}

pub fn s_SetNeuroNetHiddenAction(v: &SetNeuroNetHiddenAction, o: &mut String) {
    o.push_str("SetNeuroNetHiddenAction{");
    o.push_str("objective=");
    let v1661 = (&v.objective).get();
    sp_IdString((&v1661), o);
    o.push_str(" show=");
    let v1662 = (&v.show).get();
    o.push_str(if *(&v1662) { "true" } else { "false" });
    o.push_str(" trigger=");
    let v1663 = (&v.base.trigger).get();
    sp_IdString((&v1663), o);
    o.push('}');
}

pub fn s_SetNeuroNetObjectiveAction(v: &SetNeuroNetObjectiveAction, o: &mut String) {
    o.push_str("SetNeuroNetObjectiveAction{");
    o.push_str("objective=");
    let v1664 = (&v.objective).get();
    sp_IdString((&v1664), o);
    o.push_str(" state=");
    let v1665 = (&v.state).get();
    s_ObjectiveState((&v1665), o);
    o.push_str(" trigger=");
    let v1666 = (&v.base.trigger).get();
    sp_IdString((&v1666), o);
    o.push('}');
}

pub fn s_SetNeuroNetStateAction(v: &SetNeuroNetStateAction, o: &mut String) {
    o.push_str("SetNeuroNetStateAction{");
    o.push_str("objective=");
    let v1667 = (&v.objective).get();
    sp_IdString((&v1667), o);
    o.push_str(" state=");
    let v1668 = (&v.state).get();
    s_ObjectiveState((&v1668), o);
    o.push_str(" trigger=");
    let v1669 = (&v.base.trigger).get();
    sp_IdString((&v1669), o);
    o.push('}');
}

pub fn s_SetOfferAction(v: &SetOfferAction, o: &mut String) {
    o.push_str("SetOfferAction{");
    o.push_str("text=");
    let v1670 = (&v.text).get();
    o.push_str(&format!("{}", (&v1670).0 as i64));
    o.push_str(" trigger=");
    let v1671 = (&v.base.trigger).get();
    sp_IdString((&v1671), o);
    o.push('}');
}

pub fn s_SetOrientationAction(v: &SetOrientationAction, o: &mut String) {
    o.push_str("SetOrientationAction{");
    o.push_str("object=");
    {
        let v1672 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1672)));
    }
    o.push_str(" orientation=");
    let v1673 = (&v.orientation).get();
    sp_Quaternion((&v1673), o);
    o.push_str(" trigger=");
    let v1674 = (&v.base.trigger).get();
    sp_IdString((&v1674), o);
    o.push('}');
}

pub fn s_SetPriorityAction(v: &SetPriorityAction, o: &mut String) {
    o.push_str("SetPriorityAction{");
    o.push_str("label=");
    let v1675 = (&v.label).get();
    sp_IdString((&v1675), o);
    o.push_str(" priority=");
    let v1676 = (&v.priority).get();
    o.push_str(&format!("{}", (&v1676).0 as i64));
    o.push_str(" trigger=");
    let v1677 = (&v.base.trigger).get();
    sp_IdString((&v1677), o);
    o.push('}');
}

pub fn s_SetReputationAction(v: &SetReputationAction, o: &mut String) {
    o.push_str("SetReputationAction{");
    o.push_str("faction=");
    let v1678 = (&v.faction).get();
    sp_ReputationGroupId((&v1678), o);
    o.push_str(" object=");
    {
        let v1679 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1679)));
    }
    o.push_str(" trigger=");
    let v1680 = (&v.base.trigger).get();
    sp_IdString((&v1680), o);
    o.push_str(" value=");
    let v1681 = (&v.value).get();
    o.push_str(&format!("f{:08x}", (&v1681).to_bits()));
    o.push('}');
}

pub fn s_SetShipAndLoadoutAction(v: &SetShipAndLoadoutAction, o: &mut String) {
    o.push_str("SetShipAndLoadoutAction{");
    o.push_str("loadout=");
    s_EquipmentItemVector((&**(&v.loadout)), o);
    o.push_str(" ship=");
    let v1682 = (&v.ship).get();
    sp_ArchetypeId((&v1682), o);
    o.push_str(" trigger=");
    let v1683 = (&v.base.trigger).get();
    sp_IdString((&v1683), o);
    o.push('}');
}

pub fn s_SetTitleAction(v: &SetTitleAction, o: &mut String) {
    o.push_str("SetTitleAction{");
    o.push_str("text=");
    let v1684 = (&v.text).get();
    o.push_str(&format!("{}", (&v1684).0 as i64));
    o.push_str(" trigger=");
    let v1685 = (&v.base.trigger).get();
    sp_IdString((&v1685), o);
    o.push('}');
}

pub fn s_SetVibeAction(v: &SetVibeAction, o: &mut String) {
    o.push_str("SetVibeAction{");
    o.push_str("first_object=");
    {
        let v1686 = (&v.first_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1686)));
    }
    o.push_str(" max=");
    let v1687 = (&v.max).get();
    o.push_str(&format!("f{:08x}", (&v1687).to_bits()));
    o.push_str(" min=");
    let v1688 = (&v.min).get();
    o.push_str(&format!("f{:08x}", (&v1688).to_bits()));
    o.push_str(" second_object=");
    {
        let v1689 = (&v.second_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1689)));
    }
    o.push_str(" trigger=");
    let v1690 = (&v.base.trigger).get();
    sp_IdString((&v1690), o);
    o.push('}');
}

pub fn s_SetVibeLabelAction(v: &SetVibeLabelAction, o: &mut String) {
    o.push_str("SetVibeLabelAction{");
    o.push_str("first_label=");
    let v1691 = (&v.first_label).get();
    sp_IdString((&v1691), o);
    o.push_str(" max=");
    let v1692 = (&v.max).get();
    o.push_str(&format!("f{:08x}", (&v1692).to_bits()));
    o.push_str(" min=");
    let v1693 = (&v.min).get();
    o.push_str(&format!("f{:08x}", (&v1693).to_bits()));
    o.push_str(" second_label=");
    let v1694 = (&v.second_label).get();
    sp_IdString((&v1694), o);
    o.push_str(" trigger=");
    let v1695 = (&v.base.trigger).get();
    sp_IdString((&v1695), o);
    o.push('}');
}

pub fn s_SetVibeLabelToShipAction(v: &SetVibeLabelToShipAction, o: &mut String) {
    o.push_str("SetVibeLabelToShipAction{");
    o.push_str("label=");
    let v1696 = (&v.label).get();
    sp_IdString((&v1696), o);
    o.push_str(" max=");
    let v1697 = (&v.max).get();
    o.push_str(&format!("f{:08x}", (&v1697).to_bits()));
    o.push_str(" min=");
    let v1698 = (&v.min).get();
    o.push_str(&format!("f{:08x}", (&v1698).to_bits()));
    o.push_str(" object=");
    {
        let v1699 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1699)));
    }
    o.push_str(" trigger=");
    let v1700 = (&v.base.trigger).get();
    sp_IdString((&v1700), o);
    o.push('}');
}

pub fn s_SetVibeOfferBaseHackAction(v: &SetVibeOfferBaseHackAction, o: &mut String) {
    o.push_str("SetVibeOfferBaseHackAction{");
    o.push_str("base_2=");
    let v1701 = (&v.base_2).get();
    sp_ObjectId((&v1701), o);
    o.push_str(" trigger=");
    let v1702 = (&v.base.trigger).get();
    sp_IdString((&v1702), o);
    o.push('}');
}

pub fn s_SetVibeShipToLabelAction(v: &SetVibeShipToLabelAction, o: &mut String) {
    o.push_str("SetVibeShipToLabelAction{");
    o.push_str("label=");
    let v1703 = (&v.label).get();
    sp_IdString((&v1703), o);
    o.push_str(" max=");
    let v1704 = (&v.max).get();
    o.push_str(&format!("f{:08x}", (&v1704).to_bits()));
    o.push_str(" min=");
    let v1705 = (&v.min).get();
    o.push_str(&format!("f{:08x}", (&v1705).to_bits()));
    o.push_str(" object=");
    {
        let v1706 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1706)));
    }
    o.push_str(" trigger=");
    let v1707 = (&v.base.trigger).get();
    sp_IdString((&v1707), o);
    o.push('}');
}

pub fn s_SpawnFormationAction(v: &SpawnFormationAction, o: &mut String) {
    o.push_str("SpawnFormationAction{");
    o.push_str("has_orientation=");
    let v1708 = (&v.has_orientation).get();
    o.push_str(if *(&v1708) { "true" } else { "false" });
    o.push_str(" has_position=");
    let v1709 = (&v.has_position).get();
    o.push_str(if *(&v1709) { "true" } else { "false" });
    o.push_str(" name=");
    {
        let v1710 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1710)));
    }
    o.push_str(" transform=");
    let v1711 = (&v.transform).get();
    sp_Transform((&v1711), o);
    o.push_str(" trigger=");
    let v1712 = (&v.base.trigger).get();
    sp_IdString((&v1712), o);
    o.push('}');
}

pub fn s_SpawnLootAction(v: &SpawnLootAction, o: &mut String) {
    o.push_str("SpawnLootAction{");
    o.push_str("has_orientation=");
    let v1713 = (&v.has_orientation).get();
    o.push_str(if *(&v1713) { "true" } else { "false" });
    o.push_str(" has_position=");
    let v1714 = (&v.has_position).get();
    o.push_str(if *(&v1714) { "true" } else { "false" });
    o.push_str(" name=");
    {
        let v1715 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1715)));
    }
    o.push_str(" transform=");
    let v1716 = (&v.transform).get();
    sp_Transform((&v1716), o);
    o.push_str(" trigger=");
    let v1717 = (&v.base.trigger).get();
    sp_IdString((&v1717), o);
    o.push('}');
}

pub fn s_SpawnShipAction(v: &SpawnShipAction, o: &mut String) {
    o.push_str("SpawnShipAction{");
    o.push_str("has_orientation=");
    let v1718 = (&v.has_orientation).get();
    o.push_str(if *(&v1718) { "true" } else { "false" });
    o.push_str(" has_position=");
    let v1719 = (&v.has_position).get();
    o.push_str(if *(&v1719) { "true" } else { "false" });
    o.push_str(" name=");
    {
        let v1720 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1720)));
    }
    o.push_str(" objectives=");
    let v1721 = (&v.objectives).get();
    sp_IdString((&v1721), o);
    o.push_str(" transform=");
    let v1722 = (&v.transform).get();
    sp_Transform((&v1722), o);
    o.push_str(" trigger=");
    let v1723 = (&v.base.trigger).get();
    sp_IdString((&v1723), o);
    o.push('}');
}

pub fn s_SpawnShipRelativeAction(v: &SpawnShipRelativeAction, o: &mut String) {
    o.push_str("SpawnShipRelativeAction{");
    o.push_str("angle=");
    let v1724 = (&v.angle).get();
    o.push_str(&format!("f{:08x}", (&v1724).to_bits()));
    o.push_str(" has_name=");
    let v1725 = (&v.has_name).get();
    o.push_str(if *(&v1725) { "true" } else { "false" });
    o.push_str(" mode=");
    let v1726 = (&v.mode).get();
    o.push_str(&format!("{}", *(&v1726) as i64));
    o.push_str(" name=");
    {
        let v1727 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1727)));
    }
    o.push_str(" objectives=");
    let v1728 = (&v.objectives).get();
    sp_IdString((&v1728), o);
    o.push_str(" offset=");
    let v1729 = (&v.offset).get();
    sp_Transform((&v1729), o);
    o.push_str(" relative_object=");
    {
        let v1730 = (&v.relative_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1730)));
    }
    o.push_str(" ship_name=");
    {
        let v1731 = (&v.ship_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1731)));
    }
    o.push_str(" trigger=");
    let v1732 = (&v.base.trigger).get();
    sp_IdString((&v1732), o);
    o.push('}');
}

pub fn s_SpawnSolarAction(v: &SpawnSolarAction, o: &mut String) {
    o.push_str("SpawnSolarAction{");
    o.push_str("has_orientation=");
    let v1733 = (&v.has_orientation).get();
    o.push_str(if *(&v1733) { "true" } else { "false" });
    o.push_str(" has_position=");
    let v1734 = (&v.has_position).get();
    o.push_str(if *(&v1734) { "true" } else { "false" });
    o.push_str(" name=");
    {
        let v1735 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1735)));
    }
    o.push_str(" transform=");
    let v1736 = (&v.transform).get();
    sp_Transform((&v1736), o);
    o.push_str(" trigger=");
    let v1737 = (&v.base.trigger).get();
    sp_IdString((&v1737), o);
    o.push('}');
}

pub fn s_StartDialogAction(v: &StartDialogAction, o: &mut String) {
    o.push_str("StartDialogAction{");
    o.push_str("dialog=");
    let v1738 = (&v.dialog).get();
    sp_IdString((&v1738), o);
    o.push_str(" repeat_delay=");
    let v1739 = (&v.repeat_delay).get();
    o.push_str(&format!("{}", (&v1739)));
    o.push_str(" trigger=");
    let v1740 = (&v.base.trigger).get();
    sp_IdString((&v1740), o);
    o.push_str(" waiting=");
    let v1741 = (&v.waiting).get();
    o.push_str(if *(&v1741) { "true" } else { "false" });
    o.push('}');
}

pub fn s_StaticCameraAction(v: &StaticCameraAction, o: &mut String) {
    o.push_str("StaticCameraAction{");
    o.push_str("transform=");
    let v1742 = (&v.transform).get();
    sp_Transform((&v1742), o);
    o.push_str(" trigger=");
    let v1743 = (&v.base.trigger).get();
    sp_IdString((&v1743), o);
    o.push('}');
}

pub fn s_BaseEnterCondition(v: &BaseEnterCondition, o: &mut String) {
    o.push_str("BaseEnterCondition{");
    o.push_str("base_2=");
    let v1744 = (&v.base_2).get();
    sp_BaseId((&v1744), o);
    o.push('}');
}

pub fn s_BaseExitCondition(v: &BaseExitCondition, o: &mut String) {
    o.push_str("BaseExitCondition{");
    o.push_str("base_2=");
    let v1745 = (&v.base_2).get();
    sp_BaseId((&v1745), o);
    o.push('}');
}

pub fn s_CargoScannedCondition(v: &CargoScannedCondition, o: &mut String) {
    o.push_str("CargoScannedCondition{");
    o.push_str("scanned=");
    {
        let v1746 = (&v.scanned).borrow();
        o.push_str(&format!("\"{}\"", (&*v1746)));
    }
    o.push_str(" scanned_id=");
    let v1747 = (&v.scanned_id).get();
    sp_ObjectId((&v1747), o);
    o.push_str(" scanner=");
    {
        let v1748 = (&v.scanner).borrow();
        o.push_str(&format!("\"{}\"", (&*v1748)));
    }
    o.push_str(" scanner_id=");
    let v1749 = (&v.scanner_id).get();
    sp_ObjectId((&v1749), o);
    o.push('}');
}

pub fn s_CharacterSelectCondition(v: &CharacterSelectCondition, o: &mut String) {
    o.push_str("CharacterSelectCondition{");
    o.push_str("base_2=");
    let v1750 = (&v.base_2).get();
    sp_BaseId((&v1750), o);
    o.push_str(" fixture=");
    {
        let v1751 = (&v.fixture).borrow();
        o.push_str(&format!("\"{}\"", (&*v1751)));
    }
    o.push_str(" location=");
    let v1752 = (&v.location).get();
    sp_RoomId((&v1752), o);
    o.push('}');
}

pub fn s_CommCompleteCondition(v: &CommCompleteCondition, o: &mut String) {
    o.push_str("CommCompleteCondition{");
    o.push_str("comm_line_id=");
    let v1753 = (&v.comm_line_id).get();
    o.push_str(&format!("{}", (&v1753)));
    o.push_str(" sender=");
    {
        let v1754 = (&v.sender).borrow();
        o.push_str(&format!("\"{}\"", (&*v1754)));
    }
    o.push_str(" sender_id=");
    let v1755 = (&v.sender_id).get();
    sp_ObjectId((&v1755), o);
    o.push('}');
}

pub fn s_CompareToPlaneCondition(v: &CompareToPlaneCondition, o: &mut String) {
    o.push_str("CompareToPlaneCondition{");
    o.push_str("object=");
    {
        let v1756 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1756)));
    }
    o.push_str(" object_id=");
    let v1757 = (&v.object_id).get();
    sp_ObjectId((&v1757), o);
    o.push_str(" outside=");
    let v1758 = (&v.outside).get();
    o.push_str(if *(&v1758) { "true" } else { "false" });
    o.push_str(" plane_normal=");
    let v1759 = (&v.plane_normal).get();
    sp_Vector((&v1759), o);
    o.push_str(" plane_offset=");
    let v1760 = (&v.plane_offset).get();
    o.push_str(&format!("f{:08x}", (&v1760).to_bits()));
    o.push('}');
}

pub fn s_CutsceneDoneCondition(v: &CutsceneDoneCondition, o: &mut String) {
    o.push_str("CutsceneDoneCondition{");
    o.push_str("rtc=");
    {
        let v1761 = (&v.rtc).borrow();
        o.push_str(&format!("\"{}\"", (&*v1761)));
    }
    o.push('}');
}

pub fn s_DestroyedCondition(v: &DestroyedCondition, o: &mut String) {
    o.push_str("DestroyedCondition{");
    o.push_str("destroyed_count=");
    let v1762 = (&v.destroyed_count).get();
    o.push_str(&format!("{}", (&v1762)));
    o.push_str(" destruction=");
    let v1763 = (&v.destruction).get();
    match (&v1763) {
        Some(v1764) => {
            o.push_str(&format!("{}", *v1764 as i64));
        }
        None => o.push_str("null"),
    }
    o.push_str(" ignores_landing=");
    let v1765 = (&v.ignores_landing).get();
    o.push_str(if *(&v1765) { "true" } else { "false" });
    o.push_str(" killer=");
    {
        let v1766 = (&v.killer).borrow();
        o.push_str(&format!("\"{}\"", (&*v1766)));
    }
    o.push_str(" killer_id=");
    let v1767 = (&v.killer_id).get();
    sp_ObjectId((&v1767), o);
    o.push_str(" label=");
    let v1768 = (&v.label).get();
    sp_IdString((&v1768), o);
    o.push_str(" required_count=");
    let v1769 = (&v.required_count).get();
    o.push_str(&format!("{}", (&v1769)));
    o.push('}');
}

pub fn s_DistanceCircleCondition(v: &DistanceCircleCondition, o: &mut String) {
    o.push_str("DistanceCircleCondition{");
    o.push_str("center=");
    let v1770 = (&v.center).get();
    sp_Vector((&v1770), o);
    o.push_str(" circle=");
    {
        let v1771 = (&v.circle).borrow();
        o.push_str(&format!("\"{}\"", (&*v1771)));
    }
    o.push_str(" circle_id=");
    let v1772 = (&v.circle_id).get();
    sp_ObjectId((&v1772), o);
    o.push_str(" last_position=");
    let v1773 = (&v.last_position).get();
    sp_Vector((&v1773), o);
    o.push_str(" normal=");
    let v1774 = (&v.normal).get();
    sp_Vector((&v1774), o);
    o.push_str(" object=");
    {
        let v1775 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1775)));
    }
    o.push_str(" plane_offset=");
    let v1776 = (&v.plane_offset).get();
    o.push_str(&format!("f{:08x}", (&v1776).to_bits()));
    o.push_str(" radius=");
    let v1777 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v1777).to_bits()));
    o.push('}');
}

pub fn s_DistanceToPositionCondition(v: &DistanceToPositionCondition, o: &mut String) {
    o.push_str("DistanceToPositionCondition{");
    o.push_str("distance_squared=");
    let v1778 = (&v.distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1778).to_bits()));
    o.push_str(" duration=");
    let v1779 = (&v.duration).get();
    o.push_str(&format!("f{:08x}", (&v1779).to_bits()));
    o.push_str(" inside=");
    let v1780 = (&v.inside).get();
    o.push_str(if *(&v1780) { "true" } else { "false" });
    o.push_str(" last_distance_squared=");
    let v1781 = (&v.last_distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1781).to_bits()));
    o.push_str(" object=");
    {
        let v1782 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1782)));
    }
    o.push_str(" object_id=");
    let v1783 = (&v.object_id).get();
    sp_ObjectId((&v1783), o);
    o.push_str(" position=");
    let v1784 = (&v.position).get();
    sp_Vector((&v1784), o);
    o.push_str(" tick=");
    let v1785 = (&v.tick).get();
    o.push_str(&format!("{}", *(&v1785) as i64));
    o.push_str(" time_left=");
    let v1786 = (&v.time_left).get();
    o.push_str(&format!("f{:08x}", (&v1786).to_bits()));
    o.push('}');
}

pub fn s_DistanceToPositionLabelCondition(v: &DistanceToPositionLabelCondition, o: &mut String) {
    o.push_str("DistanceToPositionLabelCondition{");
    o.push_str("any_ship=");
    let v1787 = (&v.any_ship).get();
    o.push_str(if *(&v1787) { "true" } else { "false" });
    o.push_str(" distance_squared=");
    let v1788 = (&v.distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1788).to_bits()));
    o.push_str(" duration=");
    let v1789 = (&v.duration).get();
    o.push_str(&format!("f{:08x}", (&v1789).to_bits()));
    o.push_str(" inside=");
    let v1790 = (&v.inside).get();
    o.push_str(if *(&v1790) { "true" } else { "false" });
    o.push_str(" label=");
    let v1791 = (&v.label).get();
    sp_IdString((&v1791), o);
    o.push_str(" position=");
    let v1792 = (&v.position).get();
    sp_Vector((&v1792), o);
    o.push_str(" time_left=");
    let v1793 = (&v.time_left).get();
    o.push_str(&format!("f{:08x}", (&v1793).to_bits()));
    o.push('}');
}

pub fn s_DistanceToShipCondition(v: &DistanceToShipCondition, o: &mut String) {
    o.push_str("DistanceToShipCondition{");
    o.push_str("distance_squared=");
    let v1794 = (&v.distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1794).to_bits()));
    o.push_str(" duration=");
    let v1795 = (&v.duration).get();
    o.push_str(&format!("f{:08x}", (&v1795).to_bits()));
    o.push_str(" inside=");
    let v1796 = (&v.inside).get();
    o.push_str(if *(&v1796) { "true" } else { "false" });
    o.push_str(" last_distance_squared=");
    let v1797 = (&v.last_distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1797).to_bits()));
    o.push_str(" object=");
    {
        let v1798 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1798)));
    }
    o.push_str(" object_id=");
    let v1799 = (&v.object_id).get();
    sp_ObjectId((&v1799), o);
    o.push_str(" other_object=");
    {
        let v1800 = (&v.other_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1800)));
    }
    o.push_str(" other_object_id=");
    let v1801 = (&v.other_object_id).get();
    sp_ObjectId((&v1801), o);
    o.push_str(" tick=");
    let v1802 = (&v.tick).get();
    o.push_str(&format!("{}", *(&v1802) as i64));
    o.push_str(" time_left=");
    let v1803 = (&v.time_left).get();
    o.push_str(&format!("f{:08x}", (&v1803).to_bits()));
    o.push('}');
}

pub fn s_EncounterLaunchedCondition(v: &EncounterLaunchedCondition, o: &mut String) {
    o.push_str("EncounterLaunchedCondition{");
    o.push_str("encounter=");
    let v1804 = (&v.encounter).get();
    sp_IdString((&v1804), o);
    o.push('}');
}

pub fn s_HasMissionCondition(v: &HasMissionCondition, o: &mut String) {
    o.push_str("HasMissionCondition{");
    o.push_str("expects_mission=");
    let v1805 = (&v.expects_mission).get();
    o.push_str(if *(&v1805) { "true" } else { "false" });
    o.push('}');
}

pub fn s_HealthDecreasedCondition(v: &HealthDecreasedCondition, o: &mut String) {
    o.push_str("HealthDecreasedCondition{");
    o.push_str("attacker=");
    {
        let v1806 = (&v.attacker).borrow();
        o.push_str(&format!("\"{}\"", (&*v1806)));
    }
    o.push_str(" attacker_id=");
    let v1807 = (&v.attacker_id).get();
    sp_ObjectId((&v1807), o);
    o.push_str(" object=");
    {
        let v1808 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1808)));
    }
    o.push_str(" object_id=");
    let v1809 = (&v.object_id).get();
    sp_ObjectId((&v1809), o);
    o.push_str(" relative_health=");
    let v1810 = (&v.relative_health).get();
    o.push_str(&format!("f{:08x}", (&v1810).to_bits()));
    o.push('}');
}

pub fn s_InSpaceCondition(v: &InSpaceCondition, o: &mut String) {
    o.push_str("InSpaceCondition{");
    o.push_str("in_space=");
    let v1811 = (&v.in_space).get();
    o.push_str(if *(&v1811) { "true" } else { "false" });
    o.push('}');
}

pub fn s_InTradelaneCondition(v: &InTradelaneCondition, o: &mut String) {
    o.push_str("InTradelaneCondition{");
    o.push_str("in_lane=");
    let v1812 = (&v.in_lane).get();
    o.push_str(if *(&v1812) { "true" } else { "false" });
    o.push_str(" object=");
    {
        let v1813 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1813)));
    }
    o.push('}');
}

pub fn s_InZoneCondition(v: &InZoneCondition, o: &mut String) {
    o.push_str("InZoneCondition{");
    o.push_str("inside=");
    let v1814 = (&v.inside).get();
    o.push_str(if *(&v1814) { "true" } else { "false" });
    o.push_str(" object=");
    {
        let v1815 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1815)));
    }
    o.push_str(" object_id=");
    let v1816 = (&v.object_id).get();
    sp_ObjectId((&v1816), o);
    o.push_str(" zone_type=");
    let v1817 = (&v.zone_type).get();
    o.push_str(&format!("{}", (&v1817).0 as i64));
    o.push('}');
}

pub fn s_JumpInCompleteCondition(v: &JumpInCompleteCondition, o: &mut String) {
    o.push_str("JumpInCompleteCondition{");
    o.push_str("system=");
    let v1818 = (&v.system).get();
    sp_SystemId((&v1818), o);
    o.push('}');
}

pub fn s_JumpgateActivatedCondition(v: &JumpgateActivatedCondition, o: &mut String) {
    o.push_str("JumpgateActivatedCondition{");
    o.push_str("gate=");
    {
        let v1819 = (&v.gate).borrow();
        o.push_str(&format!("\"{}\"", (&*v1819)));
    }
    o.push_str(" gate_id=");
    let v1820 = (&v.gate_id).get();
    sp_ObjectId((&v1820), o);
    o.push('}');
}

pub fn s_LaunchCompleteCondition(v: &LaunchCompleteCondition, o: &mut String) {
    o.push_str("LaunchCompleteCondition{");
    o.push_str("from=");
    {
        let v1821 = (&v.from).borrow();
        o.push_str(&format!("\"{}\"", (&*v1821)));
    }
    o.push_str(" from_id=");
    let v1822 = (&v.from_id).get();
    sp_ObjectId((&v1822), o);
    o.push_str(" ship=");
    {
        let v1823 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1823)));
    }
    o.push_str(" ship_id=");
    let v1824 = (&v.ship_id).get();
    sp_ObjectId((&v1824), o);
    o.push('}');
}

pub fn s_LocationEnterCondition(v: &LocationEnterCondition, o: &mut String) {
    o.push_str("LocationEnterCondition{");
    o.push_str("base_2=");
    let v1825 = (&v.base_2).get();
    sp_BaseId((&v1825), o);
    o.push_str(" location=");
    let v1826 = (&v.location).get();
    sp_RoomId((&v1826), o);
    o.push('}');
}

pub fn s_LocationExitCondition(v: &LocationExitCondition, o: &mut String) {
    o.push_str("LocationExitCondition{");
    o.push_str("base_2=");
    let v1827 = (&v.base_2).get();
    sp_BaseId((&v1827), o);
    o.push_str(" location=");
    let v1828 = (&v.location).get();
    sp_RoomId((&v1828), o);
    o.push('}');
}

pub fn s_LootAcquiredCondition(v: &LootAcquiredCondition, o: &mut String) {
    o.push_str("LootAcquiredCondition{");
    o.push_str("acquired_count=");
    let v1829 = (&v.acquired_count).get();
    o.push_str(&format!("{}", (&v1829)));
    o.push_str(" loot_label=");
    let v1830 = (&v.loot_label).get();
    sp_IdString((&v1830), o);
    o.push_str(" required_count=");
    let v1831 = (&v.required_count).get();
    o.push_str(&format!("{}", (&v1831)));
    o.push_str(" ship=");
    {
        let v1832 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1832)));
    }
    o.push('}');
}

pub fn s_MissionResponseCondition(v: &MissionResponseCondition, o: &mut String) {
    o.push_str("MissionResponseCondition{");
    o.push_str("expects_accept=");
    let v1833 = (&v.expects_accept).get();
    o.push_str(if *(&v1833) { "true" } else { "false" });
    o.push('}');
}

pub fn s_NpcSystemEnterCondition(v: &NpcSystemEnterCondition, o: &mut String) {
    o.push_str("NpcSystemEnterCondition{");
    o.push_str("any_system=");
    let v1834 = (&v.any_system).get();
    o.push_str(if *(&v1834) { "true" } else { "false" });
    o.push_str(" delay=");
    let v1835 = (&v.delay).get();
    o.push_str(&format!("f{:08x}", (&v1835).to_bits()));
    o.push_str(" delay_running=");
    let v1836 = (&v.delay_running).get();
    o.push_str(if *(&v1836) { "true" } else { "false" });
    o.push_str(" delay_start=");
    let v1837 = (&v.delay_start).get();
    o.push_str(&format!("f{:08x}", (&v1837).to_bits()));
    o.push_str(" elapsed=");
    let v1838 = (&v.elapsed).get();
    o.push_str(&format!("f{:08x}", (&v1838).to_bits()));
    o.push_str(" expected=");
    {
        let v1839 = (&v.expected).borrow();
        o.push('[');
        for (i, v1840) in (&*v1839).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1840), o);
        }
        o.push(']');
    }
    o.push_str(" npcs=");
    {
        let v1841 = (&v.npcs).borrow();
        o.push('[');
        for (i, v1842) in (&*v1841).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1842), o);
        }
        o.push(']');
    }
    o.push_str(" system=");
    let v1843 = (&v.system).get();
    sp_SystemId((&v1843), o);
    o.push_str(" tracked=");
    {
        let v1844 = (&v.tracked).borrow();
        o.push('[');
        for (i, v1845) in (&*v1844).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1845), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_NpcSystemExitCondition(v: &NpcSystemExitCondition, o: &mut String) {
    o.push_str("NpcSystemExitCondition{");
    o.push_str("any_system=");
    let v1846 = (&v.any_system).get();
    o.push_str(if *(&v1846) { "true" } else { "false" });
    o.push_str(" expected=");
    {
        let v1847 = (&v.expected).borrow();
        o.push('[');
        for (i, v1848) in (&*v1847).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1848), o);
        }
        o.push(']');
    }
    o.push_str(" npcs=");
    {
        let v1849 = (&v.npcs).borrow();
        o.push('[');
        for (i, v1850) in (&*v1849).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1850), o);
        }
        o.push(']');
    }
    o.push_str(" system=");
    let v1851 = (&v.system).get();
    sp_SystemId((&v1851), o);
    o.push_str(" tracked=");
    {
        let v1852 = (&v.tracked).borrow();
        o.push('[');
        for (i, v1853) in (&*v1852).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcSystemEntry((&**v1853), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_PlayerLaunchCondition(v: &PlayerLaunchCondition, o: &mut String) {
    o.push_str("PlayerLaunchCondition{");
    o.push('}');
}

pub fn s_PlayerManeuverCondition(v: &PlayerManeuverCondition, o: &mut String) {
    o.push_str("PlayerManeuverCondition{");
    o.push_str("inverse=");
    let v1854 = (&v.inverse).get();
    o.push_str(if *(&v1854) { "true" } else { "false" });
    o.push_str(" maneuver=");
    let v1855 = (&v.maneuver).get();
    o.push_str(&format!("{}", (&v1855).0 as i64));
    o.push_str(" target=");
    {
        let v1856 = (&v.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1856)));
    }
    o.push_str(" target_id=");
    let v1857 = (&v.target_id).get();
    sp_ObjectId((&v1857), o);
    o.push('}');
}

pub fn s_PopUpDialogCondition(v: &PopUpDialogCondition, o: &mut String) {
    o.push_str("PopUpDialogCondition{");
    o.push_str("button=");
    let v1858 = (&v.button).get();
    o.push_str(&format!("{}", (&v1858).0 as i64));
    o.push('}');
}

pub fn s_ProjectileHitCondition(v: &ProjectileHitCondition, o: &mut String) {
    o.push_str("ProjectileHitCondition{");
    o.push_str("hit_count=");
    let v1859 = (&v.hit_count).get();
    o.push_str(&format!("{}", (&v1859)));
    o.push_str(" required_hits=");
    let v1860 = (&v.required_hits).get();
    o.push_str(&format!("{}", (&v1860)));
    o.push_str(" source=");
    {
        let v1861 = (&v.source).borrow();
        o.push_str(&format!("\"{}\"", (&*v1861)));
    }
    o.push_str(" source_id=");
    let v1862 = (&v.source_id).get();
    sp_ObjectId((&v1862), o);
    o.push_str(" target=");
    {
        let v1863 = (&v.target).borrow();
        o.push_str(&format!("\"{}\"", (&*v1863)));
    }
    o.push_str(" target_id=");
    let v1864 = (&v.target_id).get();
    sp_ObjectId((&v1864), o);
    o.push('}');
}

pub fn s_ProjectileHitShipToLabelCondition(v: &ProjectileHitShipToLabelCondition, o: &mut String) {
    o.push_str("ProjectileHitShipToLabelCondition{");
    o.push_str("hit_count=");
    let v1865 = (&v.hit_count).get();
    o.push_str(&format!("{}", (&v1865)));
    o.push_str(" label=");
    let v1866 = (&v.label).get();
    sp_IdString((&v1866), o);
    o.push_str(" required_hits=");
    let v1867 = (&v.required_hits).get();
    o.push_str(&format!("{}", (&v1867)));
    o.push_str(" source=");
    {
        let v1868 = (&v.source).borrow();
        o.push_str(&format!("\"{}\"", (&*v1868)));
    }
    o.push_str(" source_id=");
    let v1869 = (&v.source_id).get();
    sp_ObjectId((&v1869), o);
    o.push('}');
}

pub fn s_RumorHeardCondition(v: &RumorHeardCondition, o: &mut String) {
    o.push_str("RumorHeardCondition{");
    o.push_str("fixture=");
    {
        let v1870 = (&v.fixture).borrow();
        o.push_str(&format!("\"{}\"", (&*v1870)));
    }
    o.push_str(" location=");
    let v1871 = (&v.location).get();
    sp_RoomId((&v1871), o);
    o.push('}');
}

pub fn s_SpaceEnterCondition(v: &SpaceEnterCondition, o: &mut String) {
    o.push_str("SpaceEnterCondition{");
    o.push_str("system=");
    let v1872 = (&v.system).get();
    sp_SystemId((&v1872), o);
    o.push('}');
}

pub fn s_SpaceExitCondition(v: &SpaceExitCondition, o: &mut String) {
    o.push_str("SpaceExitCondition{");
    o.push_str("system=");
    let v1873 = (&v.system).get();
    sp_SystemId((&v1873), o);
    o.push('}');
}

pub fn s_SystemEnterCondition(v: &SystemEnterCondition, o: &mut String) {
    o.push_str("SystemEnterCondition{");
    o.push_str("from_system=");
    let v1874 = (&v.from_system).get();
    sp_SystemId((&v1874), o);
    o.push_str(" system=");
    let v1875 = (&v.system).get();
    sp_SystemId((&v1875), o);
    o.push('}');
}

pub fn s_SystemExitCondition(v: &SystemExitCondition, o: &mut String) {
    o.push_str("SystemExitCondition{");
    o.push_str("system=");
    let v1876 = (&v.system).get();
    sp_SystemId((&v1876), o);
    o.push_str(" to_system=");
    let v1877 = (&v.to_system).get();
    sp_SystemId((&v1877), o);
    o.push('}');
}

pub fn s_TetherBrokeCondition(v: &TetherBrokeCondition, o: &mut String) {
    o.push_str("TetherBrokeCondition{");
    o.push_str("distance_squared=");
    let v1878 = (&v.distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1878).to_bits()));
    o.push_str(" duration=");
    let v1879 = (&v.duration).get();
    o.push_str(&format!("f{:08x}", (&v1879).to_bits()));
    o.push_str(" inner_distance_squared=");
    let v1880 = (&v.inner_distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1880).to_bits()));
    o.push_str(" last_distance_squared=");
    let v1881 = (&v.last_distance_squared).get();
    o.push_str(&format!("f{:08x}", (&v1881).to_bits()));
    o.push_str(" last_test_time=");
    let v1882 = (&v.last_test_time).get();
    o.push_str(&format!("f{:08x}", (&v1882).to_bits()));
    o.push_str(" other_ship=");
    {
        let v1883 = (&v.other_ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1883)));
    }
    o.push_str(" other_ship_id=");
    let v1884 = (&v.other_ship_id).get();
    sp_ObjectId((&v1884), o);
    o.push_str(" ship=");
    {
        let v1885 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1885)));
    }
    o.push_str(" ship_id=");
    let v1886 = (&v.ship_id).get();
    sp_ObjectId((&v1886), o);
    o.push_str(" tethered=");
    let v1887 = (&v.tethered).get();
    o.push_str(if *(&v1887) { "true" } else { "false" });
    o.push_str(" time_apart=");
    let v1888 = (&v.time_apart).get();
    o.push_str(&format!("f{:08x}", (&v1888).to_bits()));
    o.push('}');
}

pub fn s_TimerCondition(v: &TimerCondition, o: &mut String) {
    o.push_str("TimerCondition{");
    o.push_str("duration=");
    let v1889 = (&v.duration).get();
    o.push_str(&format!("f{:08x}", (&v1889).to_bits()));
    o.push_str(" elapsed=");
    let v1890 = (&v.elapsed).get();
    o.push_str(&format!("f{:08x}", (&v1890).to_bits()));
    o.push_str(" run_on_base=");
    let v1891 = (&v.run_on_base).get();
    o.push_str(if *(&v1891) { "true" } else { "false" });
    o.push('}');
}

pub fn s_TradelaneEnteredCondition(v: &TradelaneEnteredCondition, o: &mut String) {
    o.push_str("TradelaneEnteredCondition{");
    o.push_str("other_ring=");
    {
        let v1892 = (&v.other_ring).borrow();
        o.push_str(&format!("\"{}\"", (&*v1892)));
    }
    o.push_str(" other_ring_id=");
    let v1893 = (&v.other_ring_id).get();
    sp_ObjectId((&v1893), o);
    o.push_str(" ring=");
    {
        let v1894 = (&v.ring).borrow();
        o.push_str(&format!("\"{}\"", (&*v1894)));
    }
    o.push_str(" ring_id=");
    let v1895 = (&v.ring_id).get();
    sp_ObjectId((&v1895), o);
    o.push_str(" ship=");
    {
        let v1896 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1896)));
    }
    o.push_str(" ship_id=");
    let v1897 = (&v.ship_id).get();
    sp_ObjectId((&v1897), o);
    o.push('}');
}

pub fn s_TradelaneExitedCondition(v: &TradelaneExitedCondition, o: &mut String) {
    o.push_str("TradelaneExitedCondition{");
    o.push_str("other_ring=");
    {
        let v1898 = (&v.other_ring).borrow();
        o.push_str(&format!("\"{}\"", (&*v1898)));
    }
    o.push_str(" other_ring_id=");
    let v1899 = (&v.other_ring_id).get();
    sp_ObjectId((&v1899), o);
    o.push_str(" ring=");
    {
        let v1900 = (&v.ring).borrow();
        o.push_str(&format!("\"{}\"", (&*v1900)));
    }
    o.push_str(" ring_id=");
    let v1901 = (&v.ring_id).get();
    sp_ObjectId((&v1901), o);
    o.push_str(" ship=");
    {
        let v1902 = (&v.ship).borrow();
        o.push_str(&format!("\"{}\"", (&*v1902)));
    }
    o.push_str(" ship_id=");
    let v1903 = (&v.ship_id).get();
    sp_ObjectId((&v1903), o);
    o.push('}');
}

pub fn s_TrueCondition(v: &TrueCondition, o: &mut String) {
    o.push_str("TrueCondition{");
    o.push('}');
}

pub fn s_WatchTriggerCondition(v: &WatchTriggerCondition, o: &mut String) {
    o.push_str("WatchTriggerCondition{");
    o.push_str("watched_state=");
    let v1904 = (&v.watched_state).get();
    sp_IdString((&v1904), o);
    o.push_str(" watched_trigger=");
    let v1905 = (&v.watched_trigger).get();
    sp_IdString((&v1905), o);
    o.push('}');
}

pub fn s_WatchVibeCondition(v: &WatchVibeCondition, o: &mut String) {
    o.push_str("WatchVibeCondition{");
    o.push_str("comparison=");
    let v1906 = (&v.comparison).get();
    o.push_str(&format!("{}", *(&v1906) as i64));
    o.push_str(" object=");
    {
        let v1907 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1907)));
    }
    o.push_str(" object_id=");
    let v1908 = (&v.object_id).get();
    sp_ObjectId((&v1908), o);
    o.push_str(" other_object=");
    {
        let v1909 = (&v.other_object).borrow();
        o.push_str(&format!("\"{}\"", (&*v1909)));
    }
    o.push_str(" other_object_id=");
    let v1910 = (&v.other_object_id).get();
    sp_ObjectId((&v1910), o);
    o.push_str(" value=");
    let v1911 = (&v.value).get();
    o.push_str(&format!("f{:08x}", (&v1911).to_bits()));
    o.push('}');
}

pub fn t_MissionShip(v: &Rc<dyn MissionShip>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<MissionShipBase>() {
        s_MissionShipBase(x, o);
        return;
    }
    o.push_str("?MissionShip");
}

pub fn t_MissionNag(v: &Rc<dyn MissionNag>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<MissionDistanceNag>() {
        s_MissionDistanceNag(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<MissionGreetNag>() {
        s_MissionGreetNag(x, o);
        return;
    }
    o.push_str("?MissionNag");
}

pub fn t_NpcDirective(v: &Rc<dyn NpcDirective>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<NpcAvoidanceDirective>() {
        s_NpcAvoidanceDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcBreakFormationDirective>() {
        s_NpcBreakFormationDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcCancelObjectiveDirective>() {
        s_NpcCancelObjectiveDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcDelayDirective>() {
        s_NpcDelayDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcDockDirective>() {
        s_NpcDockDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcFaceDirective>() {
        s_NpcFaceDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcFollowObjectDirective>() {
        s_NpcFollowObjectDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcFollowPlayerDirective>() {
        s_NpcFollowPlayerDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcGotoPositionDirective>() {
        s_NpcGotoPositionDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcGotoShipDirective>() {
        s_NpcGotoShipDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcGotoSplineDirective>() {
        s_NpcGotoSplineDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcGuideDirective>() {
        s_NpcGuideDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcGuideShipDirective>() {
        s_NpcGuideShipDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcIdleDirective>() {
        s_NpcIdleDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcInstantTradelaneDirective>() {
        s_NpcInstantTradelaneDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcLaunchDirective>() {
        s_NpcLaunchDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcMakeNewFormationDirective>() {
        s_NpcMakeNewFormationDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcSetLifeTimeDirective>() {
        s_NpcSetLifeTimeDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcSetPriorityDirective>() {
        s_NpcSetPriorityDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcStayInRangeDirective>() {
        s_NpcStayInRangeDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcStayOutOfRangeDirective>() {
        s_NpcStayOutOfRangeDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcTractorBeamDirective>() {
        s_NpcTractorBeamDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcTrailDirective>() {
        s_NpcTrailDirective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcWaitForPlayerManeuverDirective>() {
        s_NpcWaitForPlayerManeuverDirective(x, o);
        return;
    }
    o.push_str("?NpcDirective");
}

pub fn t_RandomEncounterParameters(v: &Rc<dyn RandomEncounterParameters>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<SpaceAttackParameters>() {
        s_SpaceAttackParameters(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TradeLaneAttackParameters>() {
        s_TradeLaneAttackParameters(x, o);
        return;
    }
    o.push_str("?RandomEncounterParameters");
}

pub fn s_SceneActor(v: &SceneActor, o: &mut String) {
    o.push_str("SceneActor{");
    o.push_str("fixture=");
    {
        let v1912 = (&v.fixture).borrow();
        o.push_str(&format!("\"{}\"", (&*v1912)));
    }
    o.push_str(" npc=");
    {
        let v1913 = (&v.npc).borrow();
        match (&*v1913) {
            Some(v1914) => {
                t_NpcCharacter(v1914, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" placement=");
    let v1915 = (&v.placement).get();
    o.push_str(&format!("{}", (&v1915)));
    o.push_str(" posture=");
    {
        let v1916 = (&v.posture).borrow();
        o.push_str(&format!("\"{}\"", (&*v1916)));
    }
    o.push('}');
}

pub fn s_SceneString(v: &SceneString, o: &mut String) {
    o.push_str("SceneString{");
    o.push_str("id=");
    let v1917 = (&v.id).get();
    o.push_str(&format!("{}", *(&v1917) as i64));
    o.push_str(" text=");
    {
        let v1918 = (&v.text).borrow();
        o.push_str(&format!("\"{}\"", (&*v1918)));
    }
    o.push('}');
}

pub fn s_SpaceObjectsLootInfo(v: &SpaceObjectsLootInfo, o: &mut String) {
    o.push_str("SpaceObjectsLootInfo{");
    o.push_str("angular_velocity=");
    let v1919 = (&v.angular_velocity).get();
    sp_Vector((&v1919), o);
    o.push_str(" archetype_id=");
    let v1920 = (&v.archetype_id).get();
    sp_ArchetypeId((&v1920), o);
    o.push_str(" can_ai_tractor=");
    let v1921 = (&v.can_ai_tractor).get();
    o.push_str(if *(&v1921) { "true" } else { "false" });
    o.push_str(" count=");
    let v1922 = (&v.count).get();
    o.push_str(&format!("{}", (&v1922)));
    o.push_str(" flagged_client=");
    let v1923 = (&v.flagged_client).get();
    sp_ClientId((&v1923), o);
    o.push_str(" hit_points_fraction=");
    let v1924 = (&v.hit_points_fraction).get();
    o.push_str(&format!("f{:08x}", (&v1924).to_bits()));
    o.push_str(" infocard=");
    let v1925 = (&v.infocard).get();
    o.push_str(&format!("{}", (&v1925).0 as i64));
    o.push_str(" is_mission_loot=");
    let v1926 = (&v.is_mission_loot).get();
    o.push_str(if *(&v1926) { "true" } else { "false" });
    o.push_str(" orientation=");
    let v1927 = (&v.orientation).get();
    sp_Matrix3((&v1927), o);
    o.push_str(" owner=");
    let v1928 = (&v.owner).get();
    sp_ObjectId((&v1928), o);
    o.push_str(" position=");
    let v1929 = (&v.position).get();
    sp_Vector((&v1929), o);
    o.push_str(" system=");
    let v1930 = (&v.system).get();
    sp_SystemId((&v1930), o);
    o.push_str(" velocity=");
    let v1931 = (&v.velocity).get();
    sp_Vector((&v1931), o);
    o.push('}');
}

pub fn s_ShipAiPersonality(v: &ShipAiPersonality, o: &mut String) {
    o.push_str("ShipAiPersonality{");
    o.push_str("buzz_head_toward=");
    s_ShipAiPersonalityBuzzHeadTowardUse((&**(&v.buzz_head_toward)), o);
    o.push_str(" buzz_pass_by=");
    s_ShipAiPersonalityBuzzPassByUse((&**(&v.buzz_pass_by)), o);
    o.push_str(" countermeasure=");
    s_ShipAiPersonalityCountermeasureUse((&**(&v.countermeasure)), o);
    o.push_str(" damage_reaction=");
    s_ShipAiPersonalityDamageReactionSettings((&**(&v.damage_reaction)), o);
    o.push_str(" engine_kill=");
    s_ShipAiPersonalityEngineKillUse((&**(&v.engine_kill)), o);
    o.push_str(" evade_break=");
    s_ShipAiPersonalityEvadeBreakUse((&**(&v.evade_break)), o);
    o.push_str(" evade_dodge=");
    s_ShipAiPersonalityEvadeDodgeUse((&**(&v.evade_dodge)), o);
    o.push_str(" formation=");
    s_ShipAiPersonalityFormationUse((&**(&v.formation)), o);
    o.push_str(" gun=");
    s_ShipAiPersonalityGunUse((&**(&v.gun)), o);
    o.push_str(" job=");
    s_ShipAiPersonalityJobSettings((&**(&v.job)), o);
    o.push_str(" mine=");
    s_ShipAiPersonalityMineUse((&**(&v.mine)), o);
    o.push_str(" missile=");
    s_ShipAiPersonalityMissileUse((&**(&v.missile)), o);
    o.push_str(" missile_reaction=");
    s_ShipAiPersonalityMissileReactionSettings((&**(&v.missile_reaction)), o);
    o.push_str(" repair=");
    s_ShipAiPersonalityRepairUse((&**(&v.repair)), o);
    o.push_str(" strafe=");
    s_ShipAiPersonalityStrafeUse((&**(&v.strafe)), o);
    o.push_str(" trail=");
    s_ShipAiPersonalityTrailUse((&**(&v.trail)), o);
    o.push('}');
}

pub fn s_ClientAudioMusicSet(v: &ClientAudioMusicSet, o: &mut String) {
    o.push_str("ClientAudioMusicSet{");
    o.push_str("battle_music=");
    o.push_str(&format!("{}", (&v.battle_music)));
    o.push_str(" cross_fade_duration=");
    o.push_str(&format!("f{:08x}", (&v.cross_fade_duration).to_bits()));
    o.push_str(" danger_music=");
    o.push_str(&format!("{}", (&v.danger_music)));
    o.push_str(" override_music=");
    o.push_str(&format!("{}", (&v.override_music)));
    o.push_str(" play_once=");
    o.push_str(if *(&v.play_once) { "true" } else { "false" });
    o.push_str(" space_music=");
    o.push_str(&format!("{}", (&v.space_music)));
    o.push('}');
}

pub fn s_TradeLaneException(v: &TradeLaneException, o: &mut String) {
    o.push_str("TradeLaneException{");
    o.push_str("first_ring=");
    sp_ObjectId((&v.first_ring), o);
    o.push_str(" last_ring=");
    sp_ObjectId((&v.last_ring), o);
    o.push('}');
}

pub fn s_Formation(v: &Formation, o: &mut String) {
    o.push_str("Formation{");
    o.push_str("id=");
    let v1932 = (&v.id).get();
    sp_IdString((&v1932), o);
    o.push_str(" orientation=");
    sp_Matrix3((&v.orientation), o);
    o.push_str(" position=");
    sp_Vector((&v.position), o);
    o.push_str(" positions=");
    {
        let v1933 = (&v.positions).borrow();
        o.push('[');
        for (i, v1934) in (&*v1933).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_FormationPosition((&**v1934), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_DialogButtons(v: &DialogButtons, o: &mut String) {
    o.push_str("DialogButtons{");
    o.push_str("close=");
    o.push_str(if *(&v.close) { "true" } else { "false" });
    o.push_str(" later=");
    o.push_str(if *(&v.later) { "true" } else { "false" });
    o.push_str(" no=");
    o.push_str(if *(&v.no) { "true" } else { "false" });
    o.push_str(" yes=");
    o.push_str(if *(&v.yes) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ObjectiveState(v: &ObjectiveState, o: &mut String) {
    o.push_str("ObjectiveState{");
    o.push_str("kind=");
    o.push_str(&format!("{}", (&v.kind).0 as i64));
    o.push_str(" logged=");
    o.push_str(if *(&v.logged) { "true" } else { "false" });
    o.push_str(" queue_again=");
    o.push_str(if *(&v.queue_again) { "true" } else { "false" });
    o.push_str(" queue_reset=");
    o.push_str(if *(&v.queue_reset) { "true" } else { "false" });
    o.push_str(" queued=");
    o.push_str(if *(&v.queued) { "true" } else { "false" });
    o.push_str(" repeat_changes=");
    o.push_str(if *(&v.repeat_changes) {
        "true"
    } else {
        "false"
    });
    o.push('}');
}

pub fn s_EquipmentItemVector(v: &EquipmentItemVector, o: &mut String) {
    o.push_str("EquipmentItemVector{");
    o.push_str("equip=");
    {
        let v1935 = (&v.equip).borrow();
        o.push('[');
        for (i, v1936) in (&*v1935).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_EquipmentItem((&**v1936), o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_NpcSystemEntry(v: &NpcSystemEntry, o: &mut String) {
    o.push_str("NpcSystemEntry{");
    o.push_str("name=");
    {
        let v1937 = (&v.name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1937)));
    }
    o.push_str(" system=");
    let v1938 = (&v.system).get();
    sp_SystemId((&v1938), o);
    o.push('}');
}

pub fn s_MissionShipBase(v: &MissionShipBase, o: &mut String) {
    o.push_str("MissionShip{");
    o.push_str("behavior=");
    o.push_str("CountedReference{object=");
    {
        let v1939 = (&(&**(&v.behavior)).object).borrow();
        match (&*v1939) {
            Some(v1940) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push('}');
    o.push_str(" cargo=");
    {
        let v1941 = (&v.cargo).borrow();
        o.push('[');
        for (i, v1942) in (&*v1941).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_GoodCount(v1942, o);
        }
        o.push(']');
    }
    o.push_str(" hit_points=");
    let v1943 = (&v.hit_points).get();
    o.push_str(&format!("{}", (&v1943)));
    o.push_str(" initial_hit_points=");
    let v1944 = (&v.initial_hit_points).get();
    o.push_str(&format!("{}", (&v1944)));
    o.push_str(" initial_meta_behavior=");
    let v1945 = (&v.initial_meta_behavior).get();
    sp_IdString((&v1945), o);
    o.push_str(" initial_objectives=");
    let v1946 = (&v.initial_objectives).get();
    sp_IdString((&v1946), o);
    o.push_str(" jumper=");
    let v1947 = (&v.jumper).get();
    o.push_str(if *(&v1947) { "true" } else { "false" });
    o.push_str(" labels=");
    {
        let v1948 = (&v.labels).borrow();
        o.push('[');
        for (i, v1949) in (&*v1948).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v1949));
        }
        o.push(']');
    }
    o.push_str(" nickname=");
    {
        let v1950 = (&v.nickname).borrow();
        o.push_str(&format!("\"{}\"", (&*v1950)));
    }
    o.push_str(" npc_nickname=");
    let v1951 = (&v.npc_nickname).get();
    sp_IdString((&v1951), o);
    o.push_str(" object_list_priority=");
    let v1952 = (&v.object_list_priority).get();
    o.push_str(&format!("{}", (&v1952).0 as i64));
    o.push_str(" objectives=");
    s_DirectiveList((&**(&v.objectives)), o);
    o.push_str(" original_jump_flag=");
    let v1953 = (&v.original_jump_flag).get();
    o.push_str(if *(&v1953) { "true" } else { "false" });
    o.push_str(" radius=");
    let v1954 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v1954).to_bits()));
    o.push_str(" random_name=");
    let v1955 = (&v.random_name).get();
    o.push_str(if *(&v1955) { "true" } else { "false" });
    o.push('}');
}

pub fn s_MissionDistanceNag(v: &MissionDistanceNag, o: &mut String) {
    o.push_str("MissionDistanceNag{");
    o.push_str("approach=");
    let v1956 = (&v.approach).get();
    o.push_str(&format!("f{:08x}", (&v1956).to_bits()));
    o.push_str(" client=");
    let v1957 = (&v.base.client).get();
    sp_ClientId((&v1957), o);
    o.push_str(" costume=");
    {
        let v1958 = (&v.base.costume).borrow();
        match (&*v1958) {
            Some(v1959) => {
                sp_Costume(v1959, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" distance=");
    let v1960 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v1960).to_bits()));
    o.push_str(" done=");
    let v1961 = (&v.base.done).get();
    o.push_str(if *(&v1961) { "true" } else { "false" });
    o.push_str(" events=");
    {
        let v1962 = (&v.base.events).borrow();
        o.push('[');
        for (i, v1963) in (&*v1962).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_TypeId(v1963, o);
        }
        o.push(']');
    }
    o.push_str(" failure_text=");
    let v1964 = (&v.failure_text).get();
    o.push_str(&format!("{}", (&v1964).0 as i64));
    o.push_str(" has_position=");
    let v1965 = (&v.has_position).get();
    o.push_str(if *(&v1965) { "true" } else { "false" });
    o.push_str(" in_combat=");
    let v1966 = (&v.in_combat).get();
    o.push_str(if *(&v1966) { "true" } else { "false" });
    o.push_str(" individual_name=");
    let v1967 = (&v.base.individual_name).get();
    o.push_str(&format!("{}", (&v1967).0 as i64));
    o.push_str(" is_mission_area_nag=");
    let v1968 = (&v.is_mission_area_nag).get();
    o.push_str(if *(&v1968) { "true" } else { "false" });
    o.push_str(" is_timer_running=");
    let v1969 = (&v.is_timer_running).get();
    o.push_str(if *(&v1969) { "true" } else { "false" });
    o.push_str(" last_line=");
    let v1970 = (&v.base.last_line).get();
    o.push_str(&format!("{}", (&v1970)));
    o.push_str(" last_player_position=");
    let v1971 = (&v.last_player_position).get();
    sp_Vector((&v1971), o);
    o.push_str(" nags_left=");
    let v1972 = (&v.nags_left).get();
    o.push_str(&format!("{}", (&v1972)));
    o.push_str(" out_of_combat=");
    let v1973 = (&v.out_of_combat).get();
    o.push_str(if *(&v1973) { "true" } else { "false" });
    o.push_str(" speaker=");
    let v1974 = (&v.base.speaker).get();
    sp_ObjectId((&v1974), o);
    o.push_str(" system=");
    let v1975 = (&v.base.system).get();
    sp_SystemId((&v1975), o);
    o.push_str(" target=");
    let v1976 = (&v.target).get();
    sp_ObjectId((&v1976), o);
    o.push_str(" target_position=");
    let v1977 = (&v.target_position).get();
    sp_Vector((&v1977), o);
    o.push_str(" timer_id=");
    let v1978 = (&v.timer_id).get();
    o.push_str(&format!("{}", (&v1978)));
    o.push_str(" voice=");
    let v1979 = (&v.base.voice).get();
    o.push_str(&format!("{}", (&v1979)));
    o.push('}');
}

pub fn s_MissionGreetNag(v: &MissionGreetNag, o: &mut String) {
    o.push_str("MissionGreetNag{");
    o.push_str("client=");
    let v1980 = (&v.base.client).get();
    sp_ClientId((&v1980), o);
    o.push_str(" costume=");
    {
        let v1981 = (&v.base.costume).borrow();
        match (&*v1981) {
            Some(v1982) => {
                sp_Costume(v1982, o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" done=");
    let v1983 = (&v.base.done).get();
    o.push_str(if *(&v1983) { "true" } else { "false" });
    o.push_str(" events=");
    {
        let v1984 = (&v.base.events).borrow();
        o.push('[');
        for (i, v1985) in (&*v1984).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_TypeId(v1985, o);
        }
        o.push(']');
    }
    o.push_str(" individual_name=");
    let v1986 = (&v.base.individual_name).get();
    o.push_str(&format!("{}", (&v1986).0 as i64));
    o.push_str(" last_line=");
    let v1987 = (&v.base.last_line).get();
    o.push_str(&format!("{}", (&v1987)));
    o.push_str(" speaker=");
    let v1988 = (&v.base.speaker).get();
    sp_ObjectId((&v1988), o);
    o.push_str(" system=");
    let v1989 = (&v.base.system).get();
    sp_SystemId((&v1989), o);
    o.push_str(" voice=");
    let v1990 = (&v.base.voice).get();
    o.push_str(&format!("{}", (&v1990)));
    o.push('}');
}

pub fn s_NpcAvoidanceDirective(v: &NpcAvoidanceDirective, o: &mut String) {
    o.push_str("NpcAvoidanceDirective{");
    o.push_str("parameters=");
    s_ShipAiSetFlagParameters((&**(&v.parameters)), o);
    o.push_str(" source_line=");
    {
        let v1991 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1991)));
    }
    o.push('}');
}

pub fn s_NpcBreakFormationDirective(v: &NpcBreakFormationDirective, o: &mut String) {
    o.push_str("NpcBreakFormationDirective{");
    o.push_str("source_line=");
    {
        let v1992 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1992)));
    }
    o.push('}');
}

pub fn s_NpcCancelObjectiveDirective(v: &NpcCancelObjectiveDirective, o: &mut String) {
    o.push_str("NpcCancelObjectiveDirective{");
    o.push_str("source_line=");
    {
        let v1993 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1993)));
    }
    o.push('}');
}

pub fn s_NpcDelayDirective(v: &NpcDelayDirective, o: &mut String) {
    o.push_str("NpcDelayDirective{");
    o.push_str("operation=");
    s_ShipAiDelayDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v1994 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1994)));
    }
    o.push('}');
}

pub fn s_NpcDockDirective(v: &NpcDockDirective, o: &mut String) {
    o.push_str("NpcDockDirective{");
    o.push_str("operation=");
    s_ShipAiDockDirective((&**(&v.operation)), o);
    o.push_str(" pace_name=");
    {
        let v1995 = (&v.pace_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1995)));
    }
    o.push_str(" source_line=");
    {
        let v1996 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1996)));
    }
    o.push('}');
}

pub fn s_NpcFaceDirective(v: &NpcFaceDirective, o: &mut String) {
    o.push_str("NpcFaceDirective{");
    o.push_str("operation=");
    s_ShipAiFaceDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v1997 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v1997)));
    }
    o.push_str(" target_name=");
    {
        let v1998 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v1998)));
    }
    o.push('}');
}

pub fn s_NpcFollowObjectDirective(v: &NpcFollowObjectDirective, o: &mut String) {
    o.push_str("NpcFollowObjectDirective{");
    o.push_str("operation=");
    s_ShipAiFollowDirective((&**(&v.operation)), o);
    o.push_str(" report=");
    let v1999 = (&v.report).get();
    o.push_str(&format!("{}", (&v1999).0 as i64));
    o.push_str(" source_line=");
    {
        let v2000 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2000)));
    }
    o.push_str(" target_name=");
    {
        let v2001 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2001)));
    }
    o.push('}');
}

pub fn s_NpcFollowPlayerDirective(v: &NpcFollowPlayerDirective, o: &mut String) {
    o.push_str("NpcFollowPlayerDirective{");
    o.push_str("formation=");
    {
        let v2002 = (&v.formation).borrow();
        match (&*v2002) {
            Some(v2003) => {
                s_Formation((&**v2003), o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" members=");
    {
        let v2004 = (&v.members).borrow();
        o.push('[');
        for (i, v2005) in (&*v2004).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v2005));
        }
        o.push(']');
    }
    o.push_str(" source_line=");
    {
        let v2006 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2006)));
    }
    o.push('}');
}

pub fn s_NpcGotoPositionDirective(v: &NpcGotoPositionDirective, o: &mut String) {
    o.push_str("NpcGotoPositionDirective{");
    o.push_str("operation=");
    s_ShipAiGotoDirective((&**(&v.base.operation)), o);
    o.push_str(" pace_name=");
    {
        let v2007 = (&v.pace_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2007)));
    }
    o.push_str(" report=");
    let v2008 = (&v.base.report).get();
    o.push_str(&format!("{}", (&v2008).0 as i64));
    o.push_str(" source_line=");
    {
        let v2009 = (&v.base.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2009)));
    }
    o.push('}');
}

pub fn s_NpcGotoShipDirective(v: &NpcGotoShipDirective, o: &mut String) {
    o.push_str("NpcGotoShipDirective{");
    o.push_str("operation=");
    s_ShipAiGotoDirective((&**(&v.base.operation)), o);
    o.push_str(" pace_name=");
    {
        let v2010 = (&v.pace_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2010)));
    }
    o.push_str(" report=");
    let v2011 = (&v.base.report).get();
    o.push_str(&format!("{}", (&v2011).0 as i64));
    o.push_str(" source_line=");
    {
        let v2012 = (&v.base.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2012)));
    }
    o.push_str(" target_name=");
    {
        let v2013 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2013)));
    }
    o.push('}');
}

pub fn s_NpcGotoSplineDirective(v: &NpcGotoSplineDirective, o: &mut String) {
    o.push_str("NpcGotoSplineDirective{");
    o.push_str("operation=");
    s_ShipAiGotoDirective((&**(&v.base.operation)), o);
    o.push_str(" pace_name=");
    {
        let v2014 = (&v.pace_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2014)));
    }
    o.push_str(" report=");
    let v2015 = (&v.base.report).get();
    o.push_str(&format!("{}", (&v2015).0 as i64));
    o.push_str(" source_line=");
    {
        let v2016 = (&v.base.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2016)));
    }
    o.push('}');
}

pub fn s_NpcGuideDirective(v: &NpcGuideDirective, o: &mut String) {
    o.push_str("NpcGuideDirective{");
    o.push_str("object_name=");
    {
        let v2017 = (&v.object_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2017)));
    }
    o.push_str(" operation=");
    s_ShipAiGuideDirective((&**(&v.operation)), o);
    o.push_str(" report=");
    let v2018 = (&v.report).get();
    o.push_str(&format!("{}", (&v2018).0 as i64));
    o.push_str(" source_line=");
    {
        let v2019 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2019)));
    }
    o.push('}');
}

pub fn s_NpcGuideShipDirective(v: &NpcGuideShipDirective, o: &mut String) {
    o.push_str("NpcGuideShipDirective{");
    o.push_str("guided_name=");
    {
        let v2020 = (&v.guided_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2020)));
    }
    o.push_str(" object_name=");
    {
        let v2021 = (&v.object_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2021)));
    }
    o.push_str(" operation=");
    s_ShipAiGuideDirective((&**(&v.operation)), o);
    o.push_str(" report=");
    let v2022 = (&v.report).get();
    o.push_str(&format!("{}", (&v2022).0 as i64));
    o.push_str(" source_line=");
    {
        let v2023 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2023)));
    }
    o.push('}');
}

pub fn s_NpcIdleDirective(v: &NpcIdleDirective, o: &mut String) {
    o.push_str("NpcIdleDirective{");
    o.push_str("operation=");
    s_ShipAiIdleDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2024 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2024)));
    }
    o.push('}');
}

pub fn s_NpcInstantTradelaneDirective(v: &NpcInstantTradelaneDirective, o: &mut String) {
    o.push_str("NpcInstantTradelaneDirective{");
    o.push_str("operation=");
    s_ShipAiInstantTradelaneDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2025 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2025)));
    }
    o.push('}');
}

pub fn s_NpcLaunchDirective(v: &NpcLaunchDirective, o: &mut String) {
    o.push_str("NpcLaunchDirective{");
    o.push_str("operation=");
    s_ShipAiLaunchDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2026 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2026)));
    }
    o.push('}');
}

pub fn s_NpcMakeNewFormationDirective(v: &NpcMakeNewFormationDirective, o: &mut String) {
    o.push_str("NpcMakeNewFormationDirective{");
    o.push_str("add_followers=");
    let v2027 = (&v.add_followers).get();
    o.push_str(if *(&v2027) { "true" } else { "false" });
    o.push_str(" formation=");
    {
        let v2028 = (&v.formation).borrow();
        match (&*v2028) {
            Some(v2029) => {
                s_Formation((&**v2029), o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" members=");
    {
        let v2030 = (&v.members).borrow();
        o.push('[');
        for (i, v2031) in (&*v2030).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("\"{}\"", v2031));
        }
        o.push(']');
    }
    o.push_str(" source_line=");
    {
        let v2032 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2032)));
    }
    o.push('}');
}

pub fn s_NpcSetLifeTimeDirective(v: &NpcSetLifeTimeDirective, o: &mut String) {
    o.push_str("NpcSetLifeTimeDirective{");
    o.push_str("life_time=");
    let v2033 = (&v.life_time).get();
    o.push_str(&format!("{}", (&v2033)));
    o.push_str(" source_line=");
    {
        let v2034 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2034)));
    }
    o.push('}');
}

pub fn s_NpcSetPriorityDirective(v: &NpcSetPriorityDirective, o: &mut String) {
    o.push_str("NpcSetPriorityDirective{");
    o.push_str("priority=");
    let v2035 = (&v.priority).get();
    o.push_str(&format!("{}", (&v2035).0 as i64));
    o.push_str(" source_line=");
    {
        let v2036 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2036)));
    }
    o.push('}');
}

pub fn s_NpcStayInRangeDirective(v: &NpcStayInRangeDirective, o: &mut String) {
    o.push_str("NpcStayInRangeDirective{");
    o.push_str("parameters=");
    s_ShipAiSetZoneBehaviorParameters((&**(&v.parameters)), o);
    o.push_str(" source_line=");
    {
        let v2037 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2037)));
    }
    o.push_str(" target_name=");
    {
        let v2038 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2038)));
    }
    o.push('}');
}

pub fn s_NpcStayOutOfRangeDirective(v: &NpcStayOutOfRangeDirective, o: &mut String) {
    o.push_str("NpcStayOutOfRangeDirective{");
    o.push_str("parameters=");
    s_ShipAiSetZoneBehaviorParameters((&**(&v.parameters)), o);
    o.push_str(" source_line=");
    {
        let v2039 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2039)));
    }
    o.push_str(" target_name=");
    {
        let v2040 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2040)));
    }
    o.push('}');
}

pub fn s_NpcTractorBeamDirective(v: &NpcTractorBeamDirective, o: &mut String) {
    o.push_str("NpcTractorBeamDirective{");
    o.push_str("operation=");
    s_ShipAiTractorBeamDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2041 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2041)));
    }
    o.push('}');
}

pub fn s_NpcTrailDirective(v: &NpcTrailDirective, o: &mut String) {
    o.push_str("NpcTrailDirective{");
    o.push_str("operation=");
    s_ShipAiTrailDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2042 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2042)));
    }
    o.push_str(" target_name=");
    {
        let v2043 = (&v.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2043)));
    }
    o.push('}');
}

pub fn s_NpcWaitForPlayerManeuverDirective(v: &NpcWaitForPlayerManeuverDirective, o: &mut String) {
    o.push_str("NpcWaitForPlayerManeuverDirective{");
    o.push_str("maneuver=");
    {
        let v2044 = (&v.maneuver).borrow();
        o.push_str(&format!("\"{}\"", (&*v2044)));
    }
    o.push_str(" operation=");
    s_ShipAiWaitForPlayerManeuverDirective((&**(&v.operation)), o);
    o.push_str(" source_line=");
    {
        let v2045 = (&v.base.source_line).borrow();
        o.push_str(&format!("\"{}\"", (&*v2045)));
    }
    o.push('}');
}

pub fn s_SpaceAttackParameters(v: &SpaceAttackParameters, o: &mut String) {
    o.push_str("SpaceAttackParameters{");
    o.push_str("activation=");
    let v2046 = (&v.activation).get();
    o.push_str(&format!("{}", *(&v2046) as i64));
    o.push_str(" controller=");
    let v2047 = (&v.base.controller).get();
    o.push_str(&format!("{}", (&v2047)));
    o.push_str(" empty_radius=");
    let v2048 = (&v.base.empty_radius).get();
    o.push_str(&format!("{}", (&v2048)));
    o.push_str(" encounters=");
    let v2049 = (&v.base.encounters).get();
    o.push_str(&format!("{}", (&v2049)));
    o.push_str(" faction=");
    let v2050 = (&v.base.faction).get();
    sp_ReputationGroupId((&v2050), o);
    o.push_str(" groups=");
    {
        let v2051 = (&**(&v.base.groups)).base.borrow();
        o.push('[');
        for (i, v2052) in (&*v2051).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            s_RandomEncounterParametersShipGroup((&**(&v2052.0)), o);
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v2052.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" labels=");
    {
        let v2053 = (&v.base.labels).borrow();
        o.push('[');
        for (i, v2054) in (&*v2053).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v2054));
        }
        o.push(']');
    }
    o.push_str(" launch_object=");
    let v2055 = (&v.base.launch_object).get();
    sp_ObjectId((&v2055), o);
    o.push_str(" location=");
    let v2056 = (&v.location).get();
    sp_Vector((&v2056), o);
    o.push_str(" location_radius_squared=");
    let v2057 = (&v.location_radius_squared).get();
    o.push_str(&format!("{}", (&v2057)));
    o.push_str(" max_encounters=");
    let v2058 = (&v.base.max_encounters).get();
    o.push_str(&format!("{}", (&v2058)));
    o.push_str(" min_encounters=");
    let v2059 = (&v.base.min_encounters).get();
    o.push_str(&format!("{}", (&v2059)));
    o.push_str(" pilot=");
    let v2060 = (&v.base.pilot).get();
    sp_IdString((&v2060), o);
    o.push_str(" player=");
    {
        let v2061 = (&v.base.player).borrow();
        match (&*v2061) {
            Some(v2062) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" ship_counter=");
    let v2063 = (&v.base.ship_counter).get();
    o.push_str(&format!("{}", (&v2063)));
    o.push_str(" ships_created=");
    let v2064 = (&v.base.ships_created).get();
    o.push_str(&format!("{}", (&v2064)));
    o.push_str(" spawn_angle=");
    let v2065 = (&v.base.spawn_angle).get();
    o.push_str(&format!("f{:08x}", (&v2065).to_bits()));
    o.push_str(" spawn_distance=");
    let v2066 = (&v.base.spawn_distance).get();
    o.push_str(&format!("f{:08x}", (&v2066).to_bits()));
    o.push_str(" spawns=");
    {
        let v2067 = (&**(&v.base.spawns)).base.borrow();
        o.push('[');
        for (i, v2068) in (&*v2067).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_Vector((&v2068.0), o);
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v2068.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" system=");
    {
        let v2069 = (&v.base.system).borrow();
        match (&*v2069) {
            Some(v2070) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" target=");
    let v2071 = (&v.base.target).get();
    sp_ObjectId((&v2071), o);
    o.push_str(" target_name=");
    {
        let v2072 = (&v.base.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2072)));
    }
    o.push_str(" target_ship=");
    let v2073 = (&v.base.target_ship).get();
    sp_ObjectId((&v2073), o);
    o.push_str(" time=");
    let v2074 = (&v.time).get();
    o.push_str(&format!("f{:08x}", (&v2074).to_bits()));
    o.push_str(" time_max=");
    let v2075 = (&v.time_max).get();
    o.push_str(&format!("f{:08x}", (&v2075).to_bits()));
    o.push_str(" time_min=");
    let v2076 = (&v.time_min).get();
    o.push_str(&format!("f{:08x}", (&v2076).to_bits()));
    o.push_str(" zone=");
    {
        let v2077 = (&v.zone).borrow();
        match (&*v2077) {
            Some(v2078) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push('}');
}

pub fn s_TradeLaneAttackParameters(v: &TradeLaneAttackParameters, o: &mut String) {
    o.push_str("TradeLaneAttackParameters{");
    o.push_str("attack_chance=");
    let v2079 = (&v.attack_chance).get();
    o.push_str(&format!("{}", (&v2079)));
    o.push_str(" attack_chance_read_in=");
    let v2080 = (&v.attack_chance_read_in).get();
    o.push_str(&format!("{}", (&v2080)));
    o.push_str(" controller=");
    let v2081 = (&v.base.controller).get();
    o.push_str(&format!("{}", (&v2081)));
    o.push_str(" direction=");
    let v2082 = (&v.direction).get();
    o.push_str(&format!("{}", (&v2082).0 as i64));
    o.push_str(" empty_radius=");
    let v2083 = (&v.base.empty_radius).get();
    o.push_str(&format!("{}", (&v2083)));
    o.push_str(" encounters=");
    let v2084 = (&v.base.encounters).get();
    o.push_str(&format!("{}", (&v2084)));
    o.push_str(" entry_ring=");
    let v2085 = (&v.entry_ring).get();
    sp_ObjectId((&v2085), o);
    o.push_str(" faction=");
    let v2086 = (&v.base.faction).get();
    sp_ReputationGroupId((&v2086), o);
    o.push_str(" groups=");
    {
        let v2087 = (&**(&v.base.groups)).base.borrow();
        o.push('[');
        for (i, v2088) in (&*v2087).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            s_RandomEncounterParametersShipGroup((&**(&v2088.0)), o);
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v2088.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" labels=");
    {
        let v2089 = (&v.base.labels).borrow();
        o.push('[');
        for (i, v2090) in (&*v2089).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v2090));
        }
        o.push(']');
    }
    o.push_str(" launch_object=");
    let v2091 = (&v.base.launch_object).get();
    sp_ObjectId((&v2091), o);
    o.push_str(" max_encounters=");
    let v2092 = (&v.base.max_encounters).get();
    o.push_str(&format!("{}", (&v2092)));
    o.push_str(" min_encounters=");
    let v2093 = (&v.base.min_encounters).get();
    o.push_str(&format!("{}", (&v2093)));
    o.push_str(" next_ring=");
    let v2094 = (&v.next_ring).get();
    sp_ObjectId((&v2094), o);
    o.push_str(" pilot=");
    let v2095 = (&v.base.pilot).get();
    sp_IdString((&v2095), o);
    o.push_str(" player=");
    {
        let v2096 = (&v.base.player).borrow();
        match (&*v2096) {
            Some(v2097) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" ship_counter=");
    let v2098 = (&v.base.ship_counter).get();
    o.push_str(&format!("{}", (&v2098)));
    o.push_str(" ships_created=");
    let v2099 = (&v.base.ships_created).get();
    o.push_str(&format!("{}", (&v2099)));
    o.push_str(" spawn_angle=");
    let v2100 = (&v.base.spawn_angle).get();
    o.push_str(&format!("f{:08x}", (&v2100).to_bits()));
    o.push_str(" spawn_distance=");
    let v2101 = (&v.base.spawn_distance).get();
    o.push_str(&format!("f{:08x}", (&v2101).to_bits()));
    o.push_str(" spawns=");
    {
        let v2102 = (&**(&v.base.spawns)).base.borrow();
        o.push('[');
        for (i, v2103) in (&*v2102).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            sp_Vector((&v2103.0), o);
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v2103.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" system=");
    {
        let v2104 = (&v.base.system).borrow();
        match (&*v2104) {
            Some(v2105) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" target=");
    let v2106 = (&v.base.target).get();
    sp_ObjectId((&v2106), o);
    o.push_str(" target_name=");
    {
        let v2107 = (&v.base.target_name).borrow();
        o.push_str(&format!("\"{}\"", (&*v2107)));
    }
    o.push_str(" target_ring=");
    let v2108 = (&v.target_ring).get();
    sp_ObjectId((&v2108), o);
    o.push_str(" target_ship=");
    let v2109 = (&v.base.target_ship).get();
    sp_ObjectId((&v2109), o);
    o.push_str(" zone=");
    {
        let v2110 = (&v.zone).borrow();
        match (&*v2110) {
            Some(v2111) => {
                o.push_str("<>");
            }
            None => o.push_str("null"),
        }
    }
    o.push('}');
}

pub fn t_MissionObjective(v: &Rc<dyn MissionObjective>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<BaseObjective>() {
        s_BaseObjective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<IdsObjective>() {
        s_IdsObjective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NavMarkerObjective>() {
        s_NavMarkerObjective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NumberObjective>() {
        s_NumberObjective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ObjectObjective6>() {
        s_ObjectObjective6(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ObjectObjectiveBase>() {
        s_ObjectObjectiveBase(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<ReputationInstanceObjective>() {
        s_ReputationInstanceObjective(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<TextObjective>() {
        s_TextObjective(x, o);
        return;
    }
    o.push_str("?MissionObjective");
}

pub fn s_ShipAiPersonalityBuzzHeadTowardUse(
    v: &ShipAiPersonalityBuzzHeadTowardUse,
    o: &mut String,
) {
    o.push_str("ShipAiPersonalityBuzzHeadTowardUse{");
    o.push_str("buzz_dodge_cone_angle=");
    let v2112 = (&v.buzz_dodge_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2112).to_bits()));
    o.push_str(" buzz_dodge_cone_angle_variance_percent=");
    let v2113 = (&v.buzz_dodge_cone_angle_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2113).to_bits()));
    o.push_str(" buzz_dodge_direction_weight=");
    let v2114 = (&v.buzz_dodge_direction_weight).get();
    s_DirectionWeights((&v2114), o);
    o.push_str(" buzz_dodge_interval_time=");
    let v2115 = (&v.buzz_dodge_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2115).to_bits()));
    o.push_str(" buzz_dodge_interval_time_variance_percent=");
    let v2116 = (&v.buzz_dodge_interval_time_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2116).to_bits()));
    o.push_str(" buzz_dodge_roll_angle=");
    let v2117 = (&v.buzz_dodge_roll_angle).get();
    o.push_str(&format!("f{:08x}", (&v2117).to_bits()));
    o.push_str(" buzz_dodge_turn_throttle=");
    let v2118 = (&v.buzz_dodge_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2118).to_bits()));
    o.push_str(" buzz_dodge_waggle_axis_cone_angle=");
    let v2119 = (&v.buzz_dodge_waggle_axis_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2119).to_bits()));
    o.push_str(" buzz_head_toward_engine_throttle=");
    let v2120 = (&v.buzz_head_toward_engine_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2120).to_bits()));
    o.push_str(" buzz_head_toward_roll_flip_direction=");
    let v2121 = (&v.buzz_head_toward_roll_flip_direction).get();
    o.push_str(if *(&v2121) { "true" } else { "false" });
    o.push_str(" buzz_head_toward_roll_throttle=");
    let v2122 = (&v.buzz_head_toward_roll_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2122).to_bits()));
    o.push_str(" buzz_head_toward_style_weight=");
    {
        let v2123 = (&v.buzz_head_toward_style_weight).borrow();
        o.push('[');
        for (i, v2124) in (&*v2123).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("f{:08x}", v2124.to_bits()));
        }
        o.push(']');
    }
    o.push_str(" buzz_head_toward_turn_throttle=");
    let v2125 = (&v.buzz_head_toward_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2125).to_bits()));
    o.push_str(" buzz_max_time_to_head_away=");
    let v2126 = (&v.buzz_max_time_to_head_away).get();
    o.push_str(&format!("f{:08x}", (&v2126).to_bits()));
    o.push_str(" buzz_min_distance_to_head_toward=");
    let v2127 = (&v.buzz_min_distance_to_head_toward).get();
    o.push_str(&format!("f{:08x}", (&v2127).to_bits()));
    o.push_str(" buzz_min_distance_to_head_toward_variance_percent=");
    let v2128 = (&v.buzz_min_distance_to_head_toward_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2128).to_bits()));
    o.push_str(" buzz_slide_interval_time=");
    let v2129 = (&v.buzz_slide_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2129).to_bits()));
    o.push_str(" buzz_slide_interval_time_variance_percent=");
    let v2130 = (&v.buzz_slide_interval_time_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2130).to_bits()));
    o.push_str(" buzz_slide_throttle=");
    let v2131 = (&v.buzz_slide_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2131).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityBuzzPassByUse(v: &ShipAiPersonalityBuzzPassByUse, o: &mut String) {
    o.push_str("ShipAiPersonalityBuzzPassByUse{");
    o.push_str("buzz_break_direction_weight=");
    let v2132 = (&v.buzz_break_direction_weight).get();
    s_DirectionWeights((&v2132), o);
    o.push_str(" buzz_break_turn_throttle=");
    let v2133 = (&v.buzz_break_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2133).to_bits()));
    o.push_str(" buzz_distance_to_pass_by=");
    let v2134 = (&v.buzz_distance_to_pass_by).get();
    o.push_str(&format!("f{:08x}", (&v2134).to_bits()));
    o.push_str(" buzz_drop_bomb_on_pass_by=");
    let v2135 = (&v.buzz_drop_bomb_on_pass_by).get();
    o.push_str(if *(&v2135) { "true" } else { "false" });
    o.push_str(" buzz_pass_by_roll_throttle=");
    let v2136 = (&v.buzz_pass_by_roll_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2136).to_bits()));
    o.push_str(" buzz_pass_by_style_weight=");
    {
        let v2137 = (&v.buzz_pass_by_style_weight).borrow();
        o.push('[');
        for (i, v2138) in (&*v2137).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("f{:08x}", v2138.to_bits()));
        }
        o.push(']');
    }
    o.push_str(" buzz_pass_by_time=");
    let v2139 = (&v.buzz_pass_by_time).get();
    o.push_str(&format!("f{:08x}", (&v2139).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityCountermeasureUse(
    v: &ShipAiPersonalityCountermeasureUse,
    o: &mut String,
) {
    o.push_str("ShipAiPersonalityCountermeasureUse{");
    o.push_str("countermeasure_active_time=");
    let v2140 = (&v.countermeasure_active_time).get();
    o.push_str(&format!("f{:08x}", (&v2140).to_bits()));
    o.push_str(" countermeasure_unactive_time=");
    let v2141 = (&v.countermeasure_unactive_time).get();
    o.push_str(&format!("f{:08x}", (&v2141).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityDamageReactionSettings(
    v: &ShipAiPersonalityDamageReactionSettings,
    o: &mut String,
) {
    o.push_str("ShipAiPersonalityDamageReactionSettings{");
    o.push_str("afterburner_damage_trigger_percent=");
    let v2142 = (&v.afterburner_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2142).to_bits()));
    o.push_str(" afterburner_damage_trigger_time=");
    let v2143 = (&v.afterburner_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2143).to_bits()));
    o.push_str(" brake_reverse_damage_trigger_percent=");
    let v2144 = (&v.brake_reverse_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2144).to_bits()));
    o.push_str(" drop_mines_damage_trigger_percent=");
    let v2145 = (&v.drop_mines_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2145).to_bits()));
    o.push_str(" drop_mines_damage_trigger_time=");
    let v2146 = (&v.drop_mines_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2146).to_bits()));
    o.push_str(" engine_kill_face_damage_trigger_percent=");
    let v2147 = (&v.engine_kill_face_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2147).to_bits()));
    o.push_str(" engine_kill_face_damage_trigger_time=");
    let v2148 = (&v.engine_kill_face_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2148).to_bits()));
    o.push_str(" evade_break_damage_trigger_percent=");
    let v2149 = (&v.evade_break_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2149).to_bits()));
    o.push_str(" evade_dodge_more_damage_trigger_percent=");
    let v2150 = (&v.evade_dodge_more_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2150).to_bits()));
    o.push_str(" fire_guns_damage_trigger_percent=");
    let v2151 = (&v.fire_guns_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2151).to_bits()));
    o.push_str(" fire_guns_damage_trigger_time=");
    let v2152 = (&v.fire_guns_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2152).to_bits()));
    o.push_str(" fire_missiles_damage_trigger_percent=");
    let v2153 = (&v.fire_missiles_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2153).to_bits()));
    o.push_str(" fire_missiles_damage_trigger_time=");
    let v2154 = (&v.fire_missiles_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2154).to_bits()));
    o.push_str(" roll_damage_trigger_percent=");
    let v2155 = (&v.roll_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2155).to_bits()));
    o.push_str(" roll_damage_trigger_time=");
    let v2156 = (&v.roll_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2156).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityEngineKillUse(v: &ShipAiPersonalityEngineKillUse, o: &mut String) {
    o.push_str("ShipAiPersonalityEngineKillUse{");
    o.push_str("engine_kill_afterburner_time=");
    let v2157 = (&v.engine_kill_afterburner_time).get();
    o.push_str(&format!("f{:08x}", (&v2157).to_bits()));
    o.push_str(" engine_kill_face_time=");
    let v2158 = (&v.engine_kill_face_time).get();
    o.push_str(&format!("f{:08x}", (&v2158).to_bits()));
    o.push_str(" engine_kill_max_target_distance=");
    let v2159 = (&v.engine_kill_max_target_distance).get();
    o.push_str(&format!("f{:08x}", (&v2159).to_bits()));
    o.push_str(" engine_kill_search_time=");
    let v2160 = (&v.engine_kill_search_time).get();
    o.push_str(&format!("f{:08x}", (&v2160).to_bits()));
    o.push_str(" engine_kill_use_afterburner=");
    let v2161 = (&v.engine_kill_use_afterburner).get();
    o.push_str(if *(&v2161) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ShipAiPersonalityEvadeBreakUse(v: &ShipAiPersonalityEvadeBreakUse, o: &mut String) {
    o.push_str("ShipAiPersonalityEvadeBreakUse{");
    o.push_str("evade_break_afterburner_delay=");
    let v2162 = (&v.evade_break_afterburner_delay).get();
    o.push_str(&format!("f{:08x}", (&v2162).to_bits()));
    o.push_str(" evade_break_afterburner_delay_variance_percent=");
    let v2163 = (&v.evade_break_afterburner_delay_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2163).to_bits()));
    o.push_str(" evade_break_attempt_reverse_time=");
    let v2164 = (&v.evade_break_attempt_reverse_time).get();
    o.push_str(&format!("f{:08x}", (&v2164).to_bits()));
    o.push_str(" evade_break_direction_weight=");
    let v2165 = (&v.evade_break_direction_weight).get();
    s_DirectionWeights((&v2165), o);
    o.push_str(" evade_break_interval_time=");
    let v2166 = (&v.evade_break_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2166).to_bits()));
    o.push_str(" evade_break_reverse_distance=");
    let v2167 = (&v.evade_break_reverse_distance).get();
    o.push_str(&format!("f{:08x}", (&v2167).to_bits()));
    o.push_str(" evade_break_roll_throttle=");
    let v2168 = (&v.evade_break_roll_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2168).to_bits()));
    o.push_str(" evade_break_style_weight=");
    {
        let v2169 = (&v.evade_break_style_weight).borrow();
        o.push('[');
        for (i, v2170) in (&*v2169).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("f{:08x}", v2170.to_bits()));
        }
        o.push(']');
    }
    o.push_str(" evade_break_time=");
    let v2171 = (&v.evade_break_time).get();
    o.push_str(&format!("f{:08x}", (&v2171).to_bits()));
    o.push_str(" evade_break_turn_throttle=");
    let v2172 = (&v.evade_break_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2172).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityEvadeDodgeUse(v: &ShipAiPersonalityEvadeDodgeUse, o: &mut String) {
    o.push_str("ShipAiPersonalityEvadeDodgeUse{");
    o.push_str("evade_activate_range=");
    let v2173 = (&v.evade_activate_range).get();
    o.push_str(&format!("f{:08x}", (&v2173).to_bits()));
    o.push_str(" evade_dodge_cone_angle=");
    let v2174 = (&v.evade_dodge_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2174).to_bits()));
    o.push_str(" evade_dodge_cone_angle_variance_percent=");
    let v2175 = (&v.evade_dodge_cone_angle_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2175).to_bits()));
    o.push_str(" evade_dodge_corkscrew_roll_flip_direction=");
    let v2176 = (&v.evade_dodge_corkscrew_roll_flip_direction).get();
    o.push_str(if *(&v2176) { "true" } else { "false" });
    o.push_str(" evade_dodge_corkscrew_roll_throttle=");
    let v2177 = (&v.evade_dodge_corkscrew_roll_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2177).to_bits()));
    o.push_str(" evade_dodge_corkscrew_turn_throttle=");
    let v2178 = (&v.evade_dodge_corkscrew_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2178).to_bits()));
    o.push_str(" evade_dodge_direction_weight=");
    let v2179 = (&v.evade_dodge_direction_weight).get();
    s_DirectionWeights((&v2179), o);
    o.push_str(" evade_dodge_distance=");
    let v2180 = (&v.evade_dodge_distance).get();
    o.push_str(&format!("f{:08x}", (&v2180).to_bits()));
    o.push_str(" evade_dodge_interval_time=");
    let v2181 = (&v.evade_dodge_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2181).to_bits()));
    o.push_str(" evade_dodge_interval_time_variance_percent=");
    let v2182 = (&v.evade_dodge_interval_time_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2182).to_bits()));
    o.push_str(" evade_dodge_roll_angle=");
    let v2183 = (&v.evade_dodge_roll_angle).get();
    o.push_str(&format!("f{:08x}", (&v2183).to_bits()));
    o.push_str(" evade_dodge_slide_throttle=");
    let v2184 = (&v.evade_dodge_slide_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2184).to_bits()));
    o.push_str(" evade_dodge_style_weight=");
    {
        let v2185 = (&v.evade_dodge_style_weight).borrow();
        o.push('[');
        for (i, v2186) in (&*v2185).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("f{:08x}", v2186.to_bits()));
        }
        o.push(']');
    }
    o.push_str(" evade_dodge_time=");
    let v2187 = (&v.evade_dodge_time).get();
    o.push_str(&format!("f{:08x}", (&v2187).to_bits()));
    o.push_str(" evade_dodge_turn_throttle=");
    let v2188 = (&v.evade_dodge_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2188).to_bits()));
    o.push_str(" evade_dodge_waggle_axis_cone_angle=");
    let v2189 = (&v.evade_dodge_waggle_axis_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2189).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityFormationUse(v: &ShipAiPersonalityFormationUse, o: &mut String) {
    o.push_str("ShipAiPersonalityFormationUse{");
    o.push_str("break_apart_formation_damage_trigger_percent=");
    let v2190 = (&v.break_apart_formation_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2190).to_bits()));
    o.push_str(" break_apart_formation_damage_trigger_time=");
    let v2191 = (&v.break_apart_formation_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2191).to_bits()));
    o.push_str(" break_apart_formation_missile_reaction_time=");
    let v2192 = (&v.break_apart_formation_missile_reaction_time).get();
    o.push_str(&format!("f{:08x}", (&v2192).to_bits()));
    o.push_str(" break_apart_formation_on_buzz_head_toward=");
    let v2193 = (&v.break_apart_formation_on_buzz_head_toward).get();
    o.push_str(if *(&v2193) { "true" } else { "false" });
    o.push_str(" break_apart_formation_on_buzz_pass_by=");
    let v2194 = (&v.break_apart_formation_on_buzz_pass_by).get();
    o.push_str(if *(&v2194) { "true" } else { "false" });
    o.push_str(" break_apart_formation_on_evade_break=");
    let v2195 = (&v.break_apart_formation_on_evade_break).get();
    o.push_str(if *(&v2195) { "true" } else { "false" });
    o.push_str(" break_apart_formation_on_evade_dodge=");
    let v2196 = (&v.break_apart_formation_on_evade_dodge).get();
    o.push_str(if *(&v2196) { "true" } else { "false" });
    o.push_str(" break_formation_damage_trigger_percent=");
    let v2197 = (&v.break_formation_damage_trigger_percent).get();
    o.push_str(&format!("f{:08x}", (&v2197).to_bits()));
    o.push_str(" break_formation_damage_trigger_time=");
    let v2198 = (&v.break_formation_damage_trigger_time).get();
    o.push_str(&format!("f{:08x}", (&v2198).to_bits()));
    o.push_str(" break_formation_missile_reaction_time=");
    let v2199 = (&v.break_formation_missile_reaction_time).get();
    o.push_str(&format!("f{:08x}", (&v2199).to_bits()));
    o.push_str(" break_formation_on_buzz_head_toward_time=");
    let v2200 = (&v.break_formation_on_buzz_head_toward_time).get();
    o.push_str(&format!("f{:08x}", (&v2200).to_bits()));
    o.push_str(" break_formation_on_buzz_pass_by_time=");
    let v2201 = (&v.break_formation_on_buzz_pass_by_time).get();
    o.push_str(&format!("f{:08x}", (&v2201).to_bits()));
    o.push_str(" break_formation_on_evade_break_time=");
    let v2202 = (&v.break_formation_on_evade_break_time).get();
    o.push_str(&format!("f{:08x}", (&v2202).to_bits()));
    o.push_str(" break_formation_on_evade_dodge_time=");
    let v2203 = (&v.break_formation_on_evade_dodge_time).get();
    o.push_str(&format!("f{:08x}", (&v2203).to_bits()));
    o.push_str(" force_attack_formation_active_time=");
    let v2204 = (&v.force_attack_formation_active_time).get();
    o.push_str(&format!("f{:08x}", (&v2204).to_bits()));
    o.push_str(" force_attack_formation_unactive_time=");
    let v2205 = (&v.force_attack_formation_unactive_time).get();
    o.push_str(&format!("f{:08x}", (&v2205).to_bits()));
    o.push_str(" formation_exit_max_time=");
    let v2206 = (&v.formation_exit_max_time).get();
    o.push_str(&format!("f{:08x}", (&v2206).to_bits()));
    o.push_str(" formation_exit_mode=");
    let v2207 = (&v.formation_exit_mode).get();
    o.push_str(&format!("{}", *(&v2207) as i64));
    o.push_str(" formation_exit_roll_outrun_throttle=");
    let v2208 = (&v.formation_exit_roll_outrun_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2208).to_bits()));
    o.push_str(" formation_exit_top_turn_break_away_throttle=");
    let v2209 = (&v.formation_exit_top_turn_break_away_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2209).to_bits()));
    o.push_str(" leader_makes_me_tougher=");
    let v2210 = (&v.leader_makes_me_tougher).get();
    o.push_str(if *(&v2210) { "true" } else { "false" });
    o.push_str(" regroup_formation_on_buzz_head_toward=");
    let v2211 = (&v.regroup_formation_on_buzz_head_toward).get();
    o.push_str(if *(&v2211) { "true" } else { "false" });
    o.push_str(" regroup_formation_on_buzz_pass_by=");
    let v2212 = (&v.regroup_formation_on_buzz_pass_by).get();
    o.push_str(if *(&v2212) { "true" } else { "false" });
    o.push_str(" regroup_formation_on_evade_break=");
    let v2213 = (&v.regroup_formation_on_evade_break).get();
    o.push_str(if *(&v2213) { "true" } else { "false" });
    o.push_str(" regroup_formation_on_evade_dodge=");
    let v2214 = (&v.regroup_formation_on_evade_dodge).get();
    o.push_str(if *(&v2214) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ShipAiPersonalityGunUse(v: &ShipAiPersonalityGunUse, o: &mut String) {
    o.push_str("ShipAiPersonalityGunUse{");
    o.push_str("auto_turret_burst_interval_time=");
    let v2215 = (&v.auto_turret_burst_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2215).to_bits()));
    o.push_str(" auto_turret_burst_interval_variance_percent=");
    let v2216 = (&v.auto_turret_burst_interval_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2216).to_bits()));
    o.push_str(" auto_turret_interval_time=");
    let v2217 = (&v.auto_turret_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2217).to_bits()));
    o.push_str(" auto_turret_no_burst_interval_time=");
    let v2218 = (&v.auto_turret_no_burst_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2218).to_bits()));
    o.push_str(" fire_style=");
    let v2219 = (&v.fire_style).get();
    o.push_str(&format!("{}", *(&v2219) as i64));
    o.push_str(" gun_fire_accuracy_cone_angle=");
    let v2220 = (&v.gun_fire_accuracy_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2220).to_bits()));
    o.push_str(" gun_fire_accuracy_power=");
    let v2221 = (&v.gun_fire_accuracy_power).get();
    o.push_str(&format!("f{:08x}", (&v2221).to_bits()));
    o.push_str(" gun_fire_accuracy_power_npc=");
    let v2222 = (&v.gun_fire_accuracy_power_npc).get();
    o.push_str(&format!("f{:08x}", (&v2222).to_bits()));
    o.push_str(" gun_fire_burst_interval_time=");
    let v2223 = (&v.gun_fire_burst_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2223).to_bits()));
    o.push_str(" gun_fire_burst_interval_variance_percent=");
    let v2224 = (&v.gun_fire_burst_interval_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2224).to_bits()));
    o.push_str(" gun_fire_interval_time=");
    let v2225 = (&v.gun_fire_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2225).to_bits()));
    o.push_str(" gun_fire_interval_variance_percent=");
    let v2226 = (&v.gun_fire_interval_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2226).to_bits()));
    o.push_str(" gun_fire_no_burst_interval_time=");
    let v2227 = (&v.gun_fire_no_burst_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2227).to_bits()));
    o.push_str(" gun_range_threshold=");
    let v2228 = (&v.gun_range_threshold).get();
    o.push_str(&format!("f{:08x}", (&v2228).to_bits()));
    o.push_str(" gun_range_threshold_variance_percent=");
    let v2229 = (&v.gun_range_threshold_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2229).to_bits()));
    o.push_str(" gun_target_point_switch_time=");
    let v2230 = (&v.gun_target_point_switch_time).get();
    o.push_str(&format!("f{:08x}", (&v2230).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityJobSettings(v: &ShipAiPersonalityJobSettings, o: &mut String) {
    o.push_str("ShipAiPersonalityJobSettings{");
    o.push_str("allow_player_targeting=");
    let v2231 = (&v.allow_player_targeting).get();
    o.push_str(if *(&v2231) { "true" } else { "false" });
    o.push_str(" attack_orders=");
    {
        let v2232 = (&v.attack_orders).borrow();
        o.push('[');
        for (i, v2233) in (&*v2232).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_ShipAiPersonalityJobSettingsAttackOrder(v2233, o);
        }
        o.push(']');
    }
    o.push_str(" attack_subtarget_order=");
    {
        let v2234 = (&v.attack_subtarget_order).borrow();
        o.push('[');
        for (i, v2235) in (&*v2234).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", *v2235 as i64));
        }
        o.push(']');
    }
    o.push_str(" combat_drift_distance=");
    let v2236 = (&v.combat_drift_distance).get();
    o.push_str(&format!("f{:08x}", (&v2236).to_bits()));
    o.push_str(" field_targeting=");
    let v2237 = (&v.field_targeting).get();
    o.push_str(&format!("{}", *(&v2237) as i64));
    o.push_str(" flee_no_weapons_style=");
    let v2238 = (&v.flee_no_weapons_style).get();
    o.push_str(if *(&v2238) { "true" } else { "false" });
    o.push_str(" flee_scene_threat_style=");
    let v2239 = (&v.flee_scene_threat_style).get();
    o.push_str(&format!("{}", *(&v2239) as i64));
    o.push_str(" flee_when_hull_damaged_percent=");
    let v2240 = (&v.flee_when_hull_damaged_percent).get();
    o.push_str(&format!("f{:08x}", (&v2240).to_bits()));
    o.push_str(" flee_when_leader_flees_style=");
    let v2241 = (&v.flee_when_leader_flees_style).get();
    o.push_str(if *(&v2241) { "true" } else { "false" });
    o.push_str(" force_attack_formation=");
    let v2242 = (&v.force_attack_formation).get();
    o.push_str(if *(&v2242) { "true" } else { "false" });
    o.push_str(" force_attack_formation_used=");
    let v2243 = (&v.force_attack_formation_used).get();
    o.push_str(if *(&v2243) { "true" } else { "false" });
    o.push_str(" loot_flee_threshold=");
    let v2244 = (&v.loot_flee_threshold).get();
    o.push_str(&format!("{}", *(&v2244) as i64));
    o.push_str(" loot_preference=");
    let v2245 = (&v.loot_preference).get();
    s_LootPreference((&v2245), o);
    o.push_str(" maximum_leader_target_distance=");
    let v2246 = (&v.maximum_leader_target_distance).get();
    o.push_str(&format!("f{:08x}", (&v2246).to_bits()));
    o.push_str(" range_threshold=");
    let v2247 = (&v.range_threshold).get();
    o.push_str(&format!("{}", (&v2247)));
    o.push_str(" scan_chance=");
    let v2248 = (&v.scan_chance).get();
    o.push_str(&format!("f{:08x}", (&v2248).to_bits()));
    o.push_str(" scene_toughness_threshold=");
    let v2249 = (&v.scene_toughness_threshold).get();
    o.push_str(&format!("{}", *(&v2249) as i64));
    o.push_str(" wait_for_leader_target=");
    let v2250 = (&v.wait_for_leader_target).get();
    o.push_str(if *(&v2250) { "true" } else { "false" });
    o.push_str(" wanted_cargo=");
    {
        let v2251 = (&v.wanted_cargo).borrow();
        o.push('[');
        for (i, v2252) in (&*v2251).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_ArchetypeId(v2252, o);
        }
        o.push(']');
    }
    o.push_str(" wanted_cargo_count=");
    let v2253 = (&v.wanted_cargo_count).get();
    o.push_str(&format!("{}", (&v2253)));
    o.push('}');
}

pub fn s_ShipAiPersonalityMineUse(v: &ShipAiPersonalityMineUse, o: &mut String) {
    o.push_str("ShipAiPersonalityMineUse{");
    o.push_str("mine_launch_cone_angle=");
    let v2254 = (&v.mine_launch_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2254).to_bits()));
    o.push_str(" mine_launch_range=");
    let v2255 = (&v.mine_launch_range).get();
    o.push_str(&format!("f{:08x}", (&v2255).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityMissileUse(v: &ShipAiPersonalityMissileUse, o: &mut String) {
    o.push_str("ShipAiPersonalityMissileUse{");
    o.push_str("anti_cruise_missile_interval_time=");
    let v2256 = (&v.anti_cruise_missile_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2256).to_bits()));
    o.push_str(" anti_cruise_missile_max_distance=");
    let v2257 = (&v.anti_cruise_missile_max_distance).get();
    o.push_str(&format!("f{:08x}", (&v2257).to_bits()));
    o.push_str(" anti_cruise_missile_min_distance=");
    let v2258 = (&v.anti_cruise_missile_min_distance).get();
    o.push_str(&format!("f{:08x}", (&v2258).to_bits()));
    o.push_str(" anti_cruise_missile_pre_fire_delay=");
    let v2259 = (&v.anti_cruise_missile_pre_fire_delay).get();
    o.push_str(&format!("f{:08x}", (&v2259).to_bits()));
    o.push_str(" missile_launch_cone_angle=");
    let v2260 = (&v.missile_launch_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2260).to_bits()));
    o.push_str(" missile_launch_interval_time=");
    let v2261 = (&v.missile_launch_interval_time).get();
    o.push_str(&format!("f{:08x}", (&v2261).to_bits()));
    o.push_str(" missile_launch_interval_variance_percent=");
    let v2262 = (&v.missile_launch_interval_variance_percent).get();
    o.push_str(&format!("f{:08x}", (&v2262).to_bits()));
    o.push_str(" missile_launch_range=");
    let v2263 = (&v.missile_launch_range).get();
    o.push_str(&format!("f{:08x}", (&v2263).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityMissileReactionSettings(
    v: &ShipAiPersonalityMissileReactionSettings,
    o: &mut String,
) {
    o.push_str("ShipAiPersonalityMissileReactionSettings{");
    o.push_str("evade_afterburn_missile_reaction_time=");
    let v2264 = (&v.evade_afterburn_missile_reaction_time).get();
    o.push_str(&format!("f{:08x}", (&v2264).to_bits()));
    o.push_str(" evade_break_missile_reaction_time=");
    let v2265 = (&v.evade_break_missile_reaction_time).get();
    o.push_str(&format!("f{:08x}", (&v2265).to_bits()));
    o.push_str(" evade_missile_distance=");
    let v2266 = (&v.evade_missile_distance).get();
    o.push_str(&format!("f{:08x}", (&v2266).to_bits()));
    o.push_str(" evade_slide_missile_reaction_time=");
    let v2267 = (&v.evade_slide_missile_reaction_time).get();
    o.push_str(&format!("f{:08x}", (&v2267).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityRepairUse(v: &ShipAiPersonalityRepairUse, o: &mut String) {
    o.push_str("ShipAiPersonalityRepairUse{");
    o.push_str("use_hull_repair_at_damage_percent=");
    let v2268 = (&v.use_hull_repair_at_damage_percent).get();
    o.push_str(&format!("f{:08x}", (&v2268).to_bits()));
    o.push_str(" use_hull_repair_post_delay=");
    let v2269 = (&v.use_hull_repair_post_delay).get();
    o.push_str(&format!("f{:08x}", (&v2269).to_bits()));
    o.push_str(" use_hull_repair_pre_delay=");
    let v2270 = (&v.use_hull_repair_pre_delay).get();
    o.push_str(&format!("f{:08x}", (&v2270).to_bits()));
    o.push_str(" use_shield_repair_at_damage_percent=");
    let v2271 = (&v.use_shield_repair_at_damage_percent).get();
    o.push_str(&format!("f{:08x}", (&v2271).to_bits()));
    o.push_str(" use_shield_repair_post_delay=");
    let v2272 = (&v.use_shield_repair_post_delay).get();
    o.push_str(&format!("f{:08x}", (&v2272).to_bits()));
    o.push_str(" use_shield_repair_pre_delay=");
    let v2273 = (&v.use_shield_repair_pre_delay).get();
    o.push_str(&format!("f{:08x}", (&v2273).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityStrafeUse(v: &ShipAiPersonalityStrafeUse, o: &mut String) {
    o.push_str("ShipAiPersonalityStrafeUse{");
    o.push_str("strafe_attack_throttle=");
    let v2274 = (&v.strafe_attack_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2274).to_bits()));
    o.push_str(" strafe_run_away_distance=");
    let v2275 = (&v.strafe_run_away_distance).get();
    o.push_str(&format!("f{:08x}", (&v2275).to_bits()));
    o.push_str(" strafe_turn_throttle=");
    let v2276 = (&v.strafe_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2276).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityTrailUse(v: &ShipAiPersonalityTrailUse, o: &mut String) {
    o.push_str("ShipAiPersonalityTrailUse{");
    o.push_str("trail_break_afterburner=");
    let v2277 = (&v.trail_break_afterburner).get();
    o.push_str(if *(&v2277) { "true" } else { "false" });
    o.push_str(" trail_break_roll_throttle=");
    let v2278 = (&v.trail_break_roll_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2278).to_bits()));
    o.push_str(" trail_break_time=");
    let v2279 = (&v.trail_break_time).get();
    o.push_str(&format!("f{:08x}", (&v2279).to_bits()));
    o.push_str(" trail_distance=");
    let v2280 = (&v.trail_distance).get();
    o.push_str(&format!("f{:08x}", (&v2280).to_bits()));
    o.push_str(" trail_lock_cone_angle=");
    let v2281 = (&v.trail_lock_cone_angle).get();
    o.push_str(&format!("f{:08x}", (&v2281).to_bits()));
    o.push_str(" trail_max_turn_throttle=");
    let v2282 = (&v.trail_max_turn_throttle).get();
    o.push_str(&format!("f{:08x}", (&v2282).to_bits()));
    o.push_str(" trail_min_no_lock_time=");
    let v2283 = (&v.trail_min_no_lock_time).get();
    o.push_str(&format!("f{:08x}", (&v2283).to_bits()));
    o.push('}');
}

pub fn s_FormationPosition(v: &FormationPosition, o: &mut String) {
    o.push_str("FormationPosition{");
    o.push_str("orientation=");
    sp_Matrix3((&v.orientation), o);
    o.push_str(" player=");
    o.push_str(if *(&v.player) { "true" } else { "false" });
    o.push_str(" position=");
    sp_Vector((&v.position), o);
    o.push('}');
}

pub fn s_EquipmentItem(v: &EquipmentItem, o: &mut String) {
    o.push_str("EquipmentItem{");
    o.push_str("archetype_id=");
    let v2284 = (&v.archetype_id).get();
    sp_ArchetypeId((&v2284), o);
    o.push_str(" count=");
    let v2285 = (&v.count).get();
    o.push_str(&format!("{}", (&v2285)));
    o.push_str(" equipped=");
    let v2286 = (&v.equipped).get();
    o.push_str(if *(&v2286) { "true" } else { "false" });
    o.push_str(" hardpoint=");
    {
        let v2287 = (&v.hardpoint).borrow();
        sp_CacheString((&*v2287), o);
    }
    o.push_str(" id=");
    let v2288 = (&v.id).get();
    o.push_str(&format!("{}", (&v2288)));
    o.push_str(" owner=");
    let v2289 = (&v.owner).get();
    o.push_str(&format!("{}", (&v2289)));
    o.push_str(" selected=");
    let v2290 = (&v.selected).get();
    o.push_str(if *(&v2290) { "true" } else { "false" });
    o.push_str(" status=");
    let v2291 = (&v.status).get();
    o.push_str(&format!("f{:08x}", (&v2291).to_bits()));
    o.push_str(" temporary=");
    let v2292 = (&v.temporary).get();
    o.push_str(if *(&v2292) { "true" } else { "false" });
    o.push('}');
}

pub fn s_GoodCount(v: &GoodCount, o: &mut String) {
    o.push_str("GoodCount{");
    o.push_str("count=");
    o.push_str(&format!("{}", (&v.count)));
    o.push_str(" id=");
    sp_GoodId((&v.id), o);
    o.push('}');
}

pub fn s_ShipAiSetFlagParameters(v: &ShipAiSetFlagParameters, o: &mut String) {
    o.push_str("ShipAiSetFlagParameters{");
    o.push_str("fire_weapons=");
    let v2293 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2293).0 as i64));
    o.push_str(" flag=");
    let v2294 = (&v.flag).get();
    o.push_str(&format!("{}", *(&v2294) as i64));
    o.push_str(" type=");
    let v2295 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2295) as i64));
    o.push_str(" value=");
    let v2296 = (&v.value).get();
    o.push_str(if *(&v2296) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ShipAiDelayDirective(v: &ShipAiDelayDirective, o: &mut String) {
    o.push_str("ShipAiDelayDirective{");
    o.push_str("fire_weapons=");
    let v2297 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2297).0 as i64));
    o.push_str(" time=");
    let v2298 = (&v.time).get();
    o.push_str(&format!("f{:08x}", (&v2298).to_bits()));
    o.push_str(" type=");
    let v2299 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2299) as i64));
    o.push('}');
}

pub fn s_ShipAiDockDirective(v: &ShipAiDockDirective, o: &mut String) {
    o.push_str("ShipAiDockDirective{");
    o.push_str("direction_ring=");
    let v2300 = (&v.direction_ring).get();
    sp_ObjectId((&v2300), o);
    o.push_str(" fire_weapons=");
    let v2301 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2301).0 as i64));
    o.push_str(" index=");
    let v2302 = (&v.index).get();
    o.push_str(&format!("{}", (&v2302)));
    o.push_str(" pace_far_distance=");
    let v2303 = (&v.pace_far_distance).get();
    o.push_str(&format!("f{:08x}", (&v2303).to_bits()));
    o.push_str(" pace_near_distance=");
    let v2304 = (&v.pace_near_distance).get();
    o.push_str(&format!("f{:08x}", (&v2304).to_bits()));
    o.push_str(" pace_object=");
    let v2305 = (&v.pace_object).get();
    sp_ObjectId((&v2305), o);
    o.push_str(" pace_speed_ratio=");
    let v2306 = (&v.pace_speed_ratio).get();
    o.push_str(&format!("f{:08x}", (&v2306).to_bits()));
    o.push_str(" target=");
    let v2307 = (&v.target).get();
    sp_ObjectId((&v2307), o);
    o.push_str(" type=");
    let v2308 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2308) as i64));
    o.push_str(" use_index=");
    let v2309 = (&v.use_index).get();
    o.push_str(if *(&v2309) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ShipAiFaceDirective(v: &ShipAiFaceDirective, o: &mut String) {
    o.push_str("ShipAiFaceDirective{");
    o.push_str("engine_kill=");
    let v2310 = (&v.engine_kill).get();
    o.push_str(if *(&v2310) { "true" } else { "false" });
    o.push_str(" face_type=");
    let v2311 = (&v.face_type).get();
    o.push_str(&format!("{}", *(&v2311) as i64));
    o.push_str(" fire_weapons=");
    let v2312 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2312).0 as i64));
    o.push_str(" orientation=");
    sp_Matrix3((&v.orientation), o);
    o.push_str(" position=");
    let v2313 = (&v.position).get();
    sp_Vector((&v2313), o);
    o.push_str(" target=");
    let v2314 = (&v.target).get();
    sp_ObjectId((&v2314), o);
    o.push_str(" type=");
    let v2315 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2315) as i64));
    o.push('}');
}

pub fn s_ShipAiFollowDirective(v: &ShipAiFollowDirective, o: &mut String) {
    o.push_str("ShipAiFollowDirective{");
    o.push_str("distance=");
    let v2316 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v2316).to_bits()));
    o.push_str(" fire_weapons=");
    let v2317 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2317).0 as i64));
    o.push_str(" max_range=");
    let v2318 = (&v.max_range).get();
    o.push_str(&format!("f{:08x}", (&v2318).to_bits()));
    o.push_str(" offset=");
    let v2319 = (&v.offset).get();
    sp_Vector((&v2319), o);
    o.push_str(" target=");
    let v2320 = (&v.target).get();
    sp_ObjectId((&v2320), o);
    o.push_str(" type=");
    let v2321 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2321) as i64));
    o.push('}');
}

pub fn s_ShipAiGotoDirective(v: &ShipAiGotoDirective, o: &mut String) {
    o.push_str("ShipAiGotoDirective{");
    o.push_str("fire_weapons=");
    let v2322 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2322).0 as i64));
    o.push_str(" force_cruise=");
    let v2323 = (&v.force_cruise).get();
    o.push_str(if *(&v2323) { "true" } else { "false" });
    o.push_str(" goto_type=");
    let v2324 = (&v.goto_type).get();
    o.push_str(&format!("{}", *(&v2324) as i64));
    o.push_str(" keep_moving=");
    let v2325 = (&v.keep_moving).get();
    o.push_str(if *(&v2325) { "true" } else { "false" });
    o.push_str(" no_avoidance=");
    let v2326 = (&v.no_avoidance).get();
    o.push_str(if *(&v2326) { "true" } else { "false" });
    o.push_str(" no_cruise=");
    let v2327 = (&v.no_cruise).get();
    o.push_str(if *(&v2327) { "true" } else { "false" });
    o.push_str(" pace_far_distance=");
    let v2328 = (&v.pace_far_distance).get();
    o.push_str(&format!("f{:08x}", (&v2328).to_bits()));
    o.push_str(" pace_near_distance=");
    let v2329 = (&v.pace_near_distance).get();
    o.push_str(&format!("f{:08x}", (&v2329).to_bits()));
    o.push_str(" pace_object=");
    let v2330 = (&v.pace_object).get();
    sp_ObjectId((&v2330), o);
    o.push_str(" pace_speed_ratio=");
    let v2331 = (&v.pace_speed_ratio).get();
    o.push_str(&format!("f{:08x}", (&v2331).to_bits()));
    o.push_str(" position=");
    let v2332 = (&v.position).get();
    sp_Vector((&v2332), o);
    o.push_str(" range=");
    let v2333 = (&v.range).get();
    o.push_str(&format!("f{:08x}", (&v2333).to_bits()));
    o.push_str(" spline=");
    s_ShipAiPathSpline((&**(&v.spline)), o);
    o.push_str(" target=");
    let v2334 = (&v.target).get();
    sp_ObjectId((&v2334), o);
    o.push_str(" thrust=");
    let v2335 = (&v.thrust).get();
    o.push_str(&format!("f{:08x}", (&v2335).to_bits()));
    o.push_str(" type=");
    let v2336 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2336) as i64));
    o.push('}');
}

pub fn s_ShipAiGuideDirective(v: &ShipAiGuideDirective, o: &mut String) {
    o.push_str("ShipAiGuideDirective{");
    o.push_str("fire_weapons=");
    let v2337 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2337).0 as i64));
    o.push_str(" follow=");
    s_ShipAiFollowDirective((&**(&v.follow)), o);
    o.push_str(" goto=");
    s_ShipAiGotoDirective((&**(&v.goto)), o);
    o.push_str(" lead=");
    let v2338 = (&v.lead).get();
    o.push_str(if *(&v2338) { "true" } else { "false" });
    o.push_str(" max_angle=");
    let v2339 = (&v.max_angle).get();
    o.push_str(&format!("f{:08x}", (&v2339).to_bits()));
    o.push_str(" max_closing=");
    let v2340 = (&v.max_closing).get();
    o.push_str(&format!("f{:08x}", (&v2340).to_bits()));
    o.push_str(" min_closing=");
    let v2341 = (&v.min_closing).get();
    o.push_str(&format!("f{:08x}", (&v2341).to_bits()));
    o.push_str(" period=");
    let v2342 = (&v.period).get();
    o.push_str(&format!("f{:08x}", (&v2342).to_bits()));
    o.push_str(" range=");
    o.push_str(&format!("f{:08x}", (&v.range).to_bits()));
    o.push_str(" type=");
    let v2343 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2343) as i64));
    o.push('}');
}

pub fn s_ShipAiIdleDirective(v: &ShipAiIdleDirective, o: &mut String) {
    o.push_str("ShipAiIdleDirective{");
    o.push_str("fire_weapons=");
    let v2344 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2344).0 as i64));
    o.push_str(" type=");
    let v2345 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2345) as i64));
    o.push('}');
}

pub fn s_ShipAiInstantTradelaneDirective(v: &ShipAiInstantTradelaneDirective, o: &mut String) {
    o.push_str("ShipAiInstantTradelaneDirective{");
    o.push_str("fire_weapons=");
    let v2346 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2346).0 as i64));
    o.push_str(" next_ring=");
    let v2347 = (&v.next_ring).get();
    sp_ObjectId((&v2347), o);
    o.push_str(" target=");
    let v2348 = (&v.target).get();
    sp_ObjectId((&v2348), o);
    o.push_str(" type=");
    let v2349 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2349) as i64));
    o.push('}');
}

pub fn s_ShipAiLaunchDirective(v: &ShipAiLaunchDirective, o: &mut String) {
    o.push_str("ShipAiLaunchDirective{");
    o.push_str("fire_weapons=");
    let v2350 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2350).0 as i64));
    o.push_str(" index=");
    let v2351 = (&v.index).get();
    o.push_str(&format!("{}", (&v2351)));
    o.push_str(" target=");
    let v2352 = (&v.target).get();
    sp_ObjectId((&v2352), o);
    o.push_str(" terminal=");
    let v2353 = (&v.terminal).get();
    o.push_str(&format!("{}", *(&v2353) as i64));
    o.push_str(" type=");
    let v2354 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2354) as i64));
    o.push('}');
}

pub fn s_ShipAiSetZoneBehaviorParameters(v: &ShipAiSetZoneBehaviorParameters, o: &mut String) {
    o.push_str("ShipAiSetZoneBehaviorParameters{");
    o.push_str("corner=");
    let v2355 = (&v.corner).get();
    sp_Vector((&v2355), o);
    o.push_str(" fire_weapons=");
    let v2356 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2356).0 as i64));
    o.push_str(" mode=");
    let v2357 = (&v.mode).get();
    o.push_str(&format!("{}", *(&v2357) as i64));
    o.push_str(" object=");
    let v2358 = (&v.object).get();
    sp_ObjectId((&v2358), o);
    o.push_str(" opposite_corner=");
    let v2359 = (&v.opposite_corner).get();
    sp_Vector((&v2359), o);
    o.push_str(" position=");
    let v2360 = (&v.position).get();
    sp_Vector((&v2360), o);
    o.push_str(" radius=");
    let v2361 = (&v.radius).get();
    o.push_str(&format!("f{:08x}", (&v2361).to_bits()));
    o.push_str(" type=");
    let v2362 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2362) as i64));
    o.push_str(" zone_type=");
    let v2363 = (&v.zone_type).get();
    o.push_str(&format!("{}", *(&v2363) as i64));
    o.push('}');
}

pub fn s_ShipAiTractorBeamDirective(v: &ShipAiTractorBeamDirective, o: &mut String) {
    o.push_str("ShipAiTractorBeamDirective{");
    o.push_str("fire_weapons=");
    let v2364 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2364).0 as i64));
    o.push_str(" target=");
    let v2365 = (&v.target).get();
    sp_ObjectId((&v2365), o);
    o.push_str(" type=");
    let v2366 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2366) as i64));
    o.push('}');
}

pub fn s_ShipAiTrailDirective(v: &ShipAiTrailDirective, o: &mut String) {
    o.push_str("ShipAiTrailDirective{");
    o.push_str("distance=");
    let v2367 = (&v.distance).get();
    o.push_str(&format!("f{:08x}", (&v2367).to_bits()));
    o.push_str(" fire_weapons=");
    let v2368 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2368).0 as i64));
    o.push_str(" target=");
    let v2369 = (&v.target).get();
    sp_ObjectId((&v2369), o);
    o.push_str(" type=");
    let v2370 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2370) as i64));
    o.push('}');
}

pub fn s_ShipAiWaitForPlayerManeuverDirective(
    v: &ShipAiWaitForPlayerManeuverDirective,
    o: &mut String,
) {
    o.push_str("ShipAiWaitForPlayerManeuverDirective{");
    o.push_str("fire_weapons=");
    let v2371 = (&v.base.fire_weapons).get();
    o.push_str(&format!("{}", (&v2371).0 as i64));
    o.push_str(" maneuver=");
    {
        let v2372 = (&v.maneuver).borrow();
        match (&*v2372) {
            Some(v2373) => {
                o.push_str(&format!("\"{}\"", v2373));
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" type=");
    let v2374 = (&v.base.r#type).get();
    o.push_str(&format!("{}", *(&v2374) as i64));
    o.push('}');
}

pub fn s_RandomEncounterParametersShipGroup(
    v: &RandomEncounterParametersShipGroup,
    o: &mut String,
) {
    o.push_str("RandomEncounterParametersShipGroup{");
    o.push_str("choices=");
    {
        let v2375 = (&**(&v.choices)).base.borrow();
        o.push('[');
        for (i, v2376) in (&*v2375).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push('(');
            {
                let v2377 = (&**(&v2376.0)).base.borrow();
                o.push('[');
                for (i, v2378) in (&*v2377).iter().enumerate() {
                    if i > 0 {
                        o.push_str(", ");
                    }
                    o.push_str(&format!("{}", v2378));
                }
                o.push(']');
            }
            o.push_str(", ");
            o.push_str(&format!("f{:08x}", (&v2376.1).to_bits()));
            o.push(')');
        }
        o.push(']');
    }
    o.push_str(" formation=");
    {
        let v2379 = (&v.formation).borrow();
        match (&*v2379) {
            Some(v2380) => {
                s_Formation((&**v2380), o);
            }
            None => o.push_str("null"),
        }
    }
    o.push_str(" max_ships=");
    let v2381 = (&v.max_ships).get();
    o.push_str(&format!("{}", (&v2381)));
    o.push_str(" min_ships=");
    let v2382 = (&v.min_ships).get();
    o.push_str(&format!("{}", (&v2382)));
    o.push_str(" name=");
    let v2383 = (&v.name).get();
    sp_IdString((&v2383), o);
    o.push_str(" ship_count=");
    let v2384 = (&v.ship_count).get();
    o.push_str(&format!("{}", (&v2384)));
    o.push_str(" weight=");
    let v2385 = (&v.weight).get();
    o.push_str(&format!("f{:08x}", (&v2385).to_bits()));
    o.push('}');
}

pub fn s_BaseObjective(v: &BaseObjective, o: &mut String) {
    o.push_str("BaseObjective{");
    o.push_str("base_2=");
    let v2386 = (&v.base_2).get();
    sp_BaseId((&v2386), o);
    o.push_str(" hidden=");
    let v2387 = (&v.base.hidden).get();
    o.push_str(if *(&v2387) { "true" } else { "false" });
    o.push_str(" id=");
    let v2388 = (&v.base.id).get();
    sp_IdString((&v2388), o);
    o.push_str(" index=");
    let v2389 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2389)));
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text_id=");
    let v2390 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2390).0 as i64));
    o.push('}');
}

pub fn s_IdsObjective(v: &IdsObjective, o: &mut String) {
    o.push_str("IdsObjective{");
    o.push_str("hidden=");
    let v2391 = (&v.base.hidden).get();
    o.push_str(if *(&v2391) { "true" } else { "false" });
    o.push_str(" id=");
    let v2392 = (&v.base.id).get();
    sp_IdString((&v2392), o);
    o.push_str(" index=");
    let v2393 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2393)));
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text_id=");
    let v2394 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2394).0 as i64));
    o.push('}');
}

pub fn s_NavMarkerObjective(v: &NavMarkerObjective, o: &mut String) {
    o.push_str("NavMarkerObjective{");
    o.push_str("hidden=");
    let v2395 = (&v.base.hidden).get();
    o.push_str(if *(&v2395) { "true" } else { "false" });
    o.push_str(" id=");
    let v2396 = (&v.base.id).get();
    sp_IdString((&v2396), o);
    o.push_str(" index=");
    let v2397 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2397)));
    o.push_str(" marker=");
    s_FormattedTextNavigationMarker((&**(&v.marker)), o);
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text_id=");
    let v2398 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2398).0 as i64));
    o.push('}');
}

pub fn s_NumberObjective(v: &NumberObjective, o: &mut String) {
    o.push_str("NumberObjective{");
    o.push_str("hidden=");
    let v2399 = (&v.base.hidden).get();
    o.push_str(if *(&v2399) { "true" } else { "false" });
    o.push_str(" id=");
    let v2400 = (&v.base.id).get();
    sp_IdString((&v2400), o);
    o.push_str(" index=");
    let v2401 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2401)));
    o.push_str(" number=");
    let v2402 = (&v.number).get();
    o.push_str(&format!("{}", (&v2402)));
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text_id=");
    let v2403 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2403).0 as i64));
    o.push('}');
}

pub fn s_ObjectObjective6(v: &ObjectObjective6, o: &mut String) {
    o.push_str("ObjectObjective6{");
    o.push_str("hidden=");
    let v2404 = (&v.base.base.hidden).get();
    o.push_str(if *(&v2404) { "true" } else { "false" });
    o.push_str(" id=");
    let v2405 = (&v.base.base.id).get();
    sp_IdString((&v2405), o);
    o.push_str(" index=");
    let v2406 = (&v.base.base.index).get();
    o.push_str(&format!("{}", (&v2406)));
    o.push_str(" marker=");
    s_FormattedTextNavigationMarker((&**(&v.base.marker)), o);
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.base.objective)), o);
    o.push_str(" reputation=");
    let v2407 = (&v.base.reputation).get();
    o.push_str(&format!("{}", (&v2407)));
    o.push_str(" system=");
    let v2408 = (&v.base.system).get();
    sp_SystemId((&v2408), o);
    o.push_str(" text_id=");
    let v2409 = (&v.base.base.text_id).get();
    o.push_str(&format!("{}", (&v2409).0 as i64));
    o.push('}');
}

pub fn s_ObjectObjectiveBase(v: &ObjectObjectiveBase, o: &mut String) {
    o.push_str("ObjectObjective{");
    o.push_str("hidden=");
    let v2410 = (&v.base.hidden).get();
    o.push_str(if *(&v2410) { "true" } else { "false" });
    o.push_str(" id=");
    let v2411 = (&v.base.id).get();
    sp_IdString((&v2411), o);
    o.push_str(" index=");
    let v2412 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2412)));
    o.push_str(" marker=");
    s_FormattedTextNavigationMarker((&**(&v.marker)), o);
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" reputation=");
    let v2413 = (&v.reputation).get();
    o.push_str(&format!("{}", (&v2413)));
    o.push_str(" system=");
    let v2414 = (&v.system).get();
    sp_SystemId((&v2414), o);
    o.push_str(" text_id=");
    let v2415 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2415).0 as i64));
    o.push('}');
}

pub fn s_ReputationInstanceObjective(v: &ReputationInstanceObjective, o: &mut String) {
    o.push_str("ReputationInstanceObjective{");
    o.push_str("hidden=");
    let v2416 = (&v.base.hidden).get();
    o.push_str(if *(&v2416) { "true" } else { "false" });
    o.push_str(" id=");
    let v2417 = (&v.base.id).get();
    sp_IdString((&v2417), o);
    o.push_str(" index=");
    let v2418 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2418)));
    o.push_str(" marker=");
    s_FormattedTextNavigationMarker((&**(&v.marker)), o);
    o.push_str(" object=");
    {
        let v2419 = (&v.object).borrow();
        o.push_str(&format!("\"{}\"", (&*v2419)));
    }
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text_id=");
    let v2420 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2420).0 as i64));
    o.push('}');
}

pub fn s_TextObjective(v: &TextObjective, o: &mut String) {
    o.push_str("TextObjective{");
    o.push_str("hidden=");
    let v2421 = (&v.base.hidden).get();
    o.push_str(if *(&v2421) { "true" } else { "false" });
    o.push_str(" id=");
    let v2422 = (&v.base.id).get();
    sp_IdString((&v2422), o);
    o.push_str(" index=");
    let v2423 = (&v.base.index).get();
    o.push_str(&format!("{}", (&v2423)));
    o.push_str(" objective=");
    s_PlayerMissionObjective((&**(&v.base.objective)), o);
    o.push_str(" text=");
    sp_FormattedText((&**(&v.text)), o);
    o.push_str(" text_id=");
    let v2424 = (&v.base.text_id).get();
    o.push_str(&format!("{}", (&v2424).0 as i64));
    o.push('}');
}

pub fn t_NpcCharacter(v: &Rc<dyn NpcCharacter>, o: &mut String) {
    let any = v.clone() as Rc<dyn Any>;
    if let Some(x) = any.downcast_ref::<NpcCharacterBase>() {
        s_NpcCharacterBase(x, o);
        return;
    }
    if let Some(x) = any.downcast_ref::<NpcRecord>() {
        s_NpcRecord(x, o);
        return;
    }
    o.push_str("?NpcCharacter");
}

pub fn s_DirectionWeights(v: &DirectionWeights, o: &mut String) {
    o.push_str("DirectionWeights{");
    o.push_str("down=");
    o.push_str(&format!("f{:08x}", (&v.down).to_bits()));
    o.push_str(" left=");
    o.push_str(&format!("f{:08x}", (&v.left).to_bits()));
    o.push_str(" right=");
    o.push_str(&format!("f{:08x}", (&v.right).to_bits()));
    o.push_str(" up=");
    o.push_str(&format!("f{:08x}", (&v.up).to_bits()));
    o.push('}');
}

pub fn s_ShipAiPersonalityJobSettingsAttackOrder(
    v: &ShipAiPersonalityJobSettingsAttackOrder,
    o: &mut String,
) {
    o.push_str("ShipAiPersonalityJobSettingsAttackOrder{");
    o.push_str("distance=");
    o.push_str(&format!("f{:08x}", (&v.distance).to_bits()));
    o.push_str(" type=");
    o.push_str(&format!("{}", *(&v.r#type) as i64));
    o.push_str(" weapons=");
    s_AttackWeapons((&v.weapons), o);
    o.push('}');
}

pub fn s_LootPreference(v: &LootPreference, o: &mut String) {
    o.push_str("LootPreference{");
    o.push_str("commodities=");
    o.push_str(if *(&v.commodities) { "true" } else { "false" });
    o.push_str(" equipment=");
    o.push_str(if *(&v.equipment) { "true" } else { "false" });
    o.push_str(" potions=");
    o.push_str(if *(&v.potions) { "true" } else { "false" });
    o.push('}');
}

pub fn s_ShipAiPathSpline(v: &ShipAiPathSpline, o: &mut String) {
    o.push_str("ShipAiPathSpline{");
    o.push_str("points=");
    {
        let v2425 = (&v.points).borrow();
        o.push('[');
        for (i, v2426) in (&*v2425).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_Vector(v2426, o);
        }
        o.push(']');
    }
    o.push('}');
}

pub fn s_PlayerMissionObjective(v: &PlayerMissionObjective, o: &mut String) {
    o.push_str("PlayerMissionObjective{");
    o.push_str("state=");
    let v2427 = (&v.state).get();
    s_ObjectiveState((&v2427), o);
    o.push_str(" text=");
    sp_FormattedText((&**(&v.text)), o);
    o.push('}');
}

pub fn s_FormattedTextNavigationMarker(v: &FormattedTextNavigationMarker, o: &mut String) {
    o.push_str("FormattedTextNavigationMarker{");
    o.push_str("ids_name=");
    let v2428 = (&v.ids_name).get();
    o.push_str(&format!("{}", (&v2428).0 as i64));
    o.push_str(" position=");
    let v2429 = (&v.position).get();
    sp_Vector((&v2429), o);
    o.push_str(" system=");
    let v2430 = (&v.system).get();
    sp_SystemId((&v2430), o);
    o.push('}');
}

pub fn s_NpcCharacterBase(v: &NpcCharacterBase, o: &mut String) {
    o.push_str("NpcCharacter{");
    o.push_str("affiliation=");
    let v2431 = (&v.affiliation).get();
    sp_ReputationGroupId((&v2431), o);
    o.push_str(" costume=");
    {
        let v2432 = (&v.costume).borrow();
        sp_Costume((&*v2432), o);
    }
    o.push_str(" individual_name=");
    let v2433 = (&v.individual_name).get();
    o.push_str(&format!("{}", (&v2433).0 as i64));
    o.push_str(" nickname=");
    let v2434 = (&v.nickname).get();
    sp_IdString((&v2434), o);
    o.push_str(" voice=");
    let v2435 = (&v.voice).get();
    o.push_str(&format!("{}", (&v2435)));
    o.push('}');
}

pub fn s_NpcRecord(v: &NpcRecord, o: &mut String) {
    o.push_str("NpcRecord{");
    o.push_str("affiliation=");
    let v2436 = (&v.base.affiliation).get();
    sp_ReputationGroupId((&v2436), o);
    o.push_str(" bribes=");
    {
        let v2437 = (&v.bribes).borrow();
        o.push('[');
        for (i, v2438) in (&*v2437).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_BribeRecord((&**v2438), o);
        }
        o.push(']');
    }
    o.push_str(" costume=");
    {
        let v2439 = (&v.base.costume).borrow();
        sp_Costume((&*v2439), o);
    }
    o.push_str(" individual_name=");
    let v2440 = (&v.base.individual_name).get();
    o.push_str(&format!("{}", (&v2440).0 as i64));
    o.push_str(" knows=");
    {
        let v2441 = (&v.knows).borrow();
        o.push('[');
        for (i, v2442) in (&*v2441).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_KnowRecord((&**v2442), o);
        }
        o.push(']');
    }
    o.push_str(" missions=");
    {
        let v2443 = (&v.missions).borrow();
        o.push('[');
        for (i, v2444) in (&*v2443).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_NpcMission((&**v2444), o);
        }
        o.push(']');
    }
    o.push_str(" nickname=");
    let v2445 = (&v.base.nickname).get();
    sp_IdString((&v2445), o);
    o.push_str(" rooms=");
    {
        let v2446 = (&v.rooms).borrow();
        o.push('[');
        for (i, v2447) in (&*v2446).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            sp_RoomId(v2447, o);
        }
        o.push(']');
    }
    o.push_str(" rumors=");
    {
        let v2448 = (&v.rumors).borrow();
        o.push('[');
        for (i, v2449) in (&*v2448).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            s_RumorRecord((&**v2449), o);
        }
        o.push(']');
    }
    o.push_str(" voice=");
    let v2450 = (&v.base.voice).get();
    o.push_str(&format!("{}", (&v2450)));
    o.push('}');
}

pub fn s_AttackWeapons(v: &AttackWeapons, o: &mut String) {
    o.push_str("AttackWeapons{");
    o.push_str("guided=");
    o.push_str(if *(&v.guided) { "true" } else { "false" });
    o.push_str(" guns=");
    o.push_str(if *(&v.guns) { "true" } else { "false" });
    o.push_str(" torpedo=");
    o.push_str(if *(&v.torpedo) { "true" } else { "false" });
    o.push_str(" unguided=");
    o.push_str(if *(&v.unguided) { "true" } else { "false" });
    o.push('}');
}

pub fn s_BribeRecord(v: &BribeRecord, o: &mut String) {
    o.push_str("BribeRecord{");
    o.push_str("cost=");
    let v2451 = (&v.cost).get();
    o.push_str(&format!("{}", (&v2451)));
    o.push_str(" faction=");
    let v2452 = (&v.faction).get();
    sp_ReputationGroupId((&v2452), o);
    o.push_str(" text_id=");
    let v2453 = (&v.text_id).get();
    o.push_str(&format!("{}", (&v2453).0 as i64));
    o.push('}');
}

pub fn s_KnowRecord(v: &KnowRecord, o: &mut String) {
    o.push_str("KnowRecord{");
    o.push_str("cost=");
    let v2454 = (&v.cost).get();
    o.push_str(&format!("{}", (&v2454)));
    o.push_str(" knowledge=");
    let v2455 = (&v.knowledge).get();
    o.push_str(&format!("{}", (&v2455).0 as i64));
    o.push_str(" reputation_level=");
    let v2456 = (&v.reputation_level).get();
    o.push_str(&format!("{}", (&v2456).0 as i64));
    o.push_str(" text=");
    let v2457 = (&v.text).get();
    o.push_str(&format!("{}", (&v2457).0 as i64));
    o.push('}');
}

pub fn s_NpcMission(v: &NpcMission, o: &mut String) {
    o.push_str("NpcMission{");
    o.push_str("max_difficulty=");
    let v2458 = (&v.max_difficulty).get();
    o.push_str(&format!("f{:08x}", (&v2458).to_bits()));
    o.push_str(" min_difficulty=");
    let v2459 = (&v.min_difficulty).get();
    o.push_str(&format!("f{:08x}", (&v2459).to_bits()));
    o.push_str(" type=");
    {
        let v2460 = (&v.r#type).borrow();
        o.push_str(&format!("\"{}\"", (&*v2460)));
    }
    o.push('}');
}

pub fn s_RumorRecord(v: &RumorRecord, o: &mut String) {
    o.push_str("RumorRecord{");
    o.push_str("first_story_state=");
    let v2461 = (&v.first_story_state).get();
    o.push_str(&format!("{}", (&v2461).0 as i64));
    o.push_str(" last_story_state=");
    let v2462 = (&v.last_story_state).get();
    o.push_str(&format!("{}", (&v2462).0 as i64));
    o.push_str(" reputation_level=");
    let v2463 = (&v.reputation_level).get();
    o.push_str(&format!("{}", (&v2463).0 as i64));
    o.push_str(" texts=");
    {
        let v2464 = (&v.texts).borrow();
        o.push('[');
        for (i, v2465) in (&*v2464).iter().enumerate() {
            if i > 0 {
                o.push_str(", ");
            }
            o.push_str(&format!("{}", v2465.0 as i64));
        }
        o.push(']');
    }
    o.push('}');
}
