use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::{Rc, Weak};

use liberty_engine::cameras::IFxCamera;
use liberty_engine::mathematics::Transform;
use liberty_platform::Log;

use super::{
    AlchemyRenderer, FxEffectArchetype, FxMath, FxNode, FxNodeRef, FxSphere, FxTransformSelector,
};

pub type FxEffectRef = Rc<FxEffect>;

const ATTACHMENT_NODE_HASH: u32 = 0xEE223B51;

#[derive(Clone)]
struct Entry {
    node: FxNodeRef,
    plain_node: u32,
    parent_id: u32,
}

pub struct FxEffect {
    renderer: Weak<AlchemyRenderer>,
    nodes: RefCell<Vec<Entry>>,
    root_count: Cell<i32>,
    attachment: Cell<i32>,
    archetype: Rc<FxEffectArchetype>,
}

impl FxEffect {
    pub const ATTACHMENT_PARENT: u32 = 0x8000;

    pub(crate) fn new(
        renderer: Weak<AlchemyRenderer>,
        archetype: Rc<FxEffectArchetype>,
    ) -> FxEffect {
        FxEffect {
            renderer,
            nodes: RefCell::new(Vec::new()),
            root_count: Cell::new(0),
            attachment: Cell::new(-1),
            archetype,
        }
    }

    pub fn archetype(&self) -> &Rc<FxEffectArchetype> {
        &self.archetype
    }

    fn renderer(&self) -> Rc<AlchemyRenderer> {
        self.renderer
            .upgrade()
            .unwrap_or_else(|| panic!("The renderer of the effect is gone."))
    }

    fn entries(&self) -> Vec<Entry> {
        self.nodes.borrow().clone()
    }

    fn node_at(&self, index: i32) -> FxNodeRef {
        self.nodes.borrow()[index as usize].node.clone()
    }

    pub(crate) fn initialize(&self, attachment_node: Option<&FxNodeRef>) -> bool {
        let renderer = self.renderer();
        let archetype = self.archetype.clone();
        let mut attachment: Option<FxNodeRef> = None;
        self.nodes.borrow_mut().clear();
        let references = archetype.nodes();
        let mut created: Vec<Option<FxNodeRef>> = vec![None; references.len()];
        let find = |created: &Vec<Option<FxNodeRef>>, id: u32| {
            let index = archetype.index_of(id);
            if index >= 0 {
                created[index as usize].clone()
            } else {
                None
            }
        };
        let mut roots = 0usize;
        for (reference_index, reference) in references.iter().enumerate() {
            let node;
            if reference.plain_node == 0 {
                match renderer.nodes().create_node(reference.name_hash) {
                    None => {
                        Log::error("couldn't create instace of node\n");
                        return false;
                    }
                    Some(clone) => node = clone,
                }
            } else {
                node = renderer.create_node();
                if reference.name_hash == ATTACHMENT_NODE_HASH {
                    attachment = Some(node.clone());
                }
            }
            created[reference_index] = Some(node.clone());

            if reference.parent_id == Self::ATTACHMENT_PARENT {
                let mut position = 0;
                if roots != 0 {
                    let class_id = node.class_id();
                    let nodes = self.nodes.borrow();
                    while position < roots && nodes[position].node.class_id() <= class_id {
                        position += 1;
                    }
                }
                self.nodes.borrow_mut().insert(
                    position,
                    Entry {
                        node,
                        plain_node: reference.plain_node,
                        parent_id: Self::ATTACHMENT_PARENT,
                    },
                );
                roots += 1;
            } else {
                self.nodes.borrow_mut().push(Entry {
                    node,
                    plain_node: reference.plain_node,
                    parent_id: reference.parent_id,
                });
            }
        }

        let attachment_index = match &attachment {
            Some(attachment) => self
                .nodes
                .borrow()
                .iter()
                .position(|entry| Rc::ptr_eq(&entry.node, attachment))
                .map_or(-1, |index| index as i32),
            None => -1,
        };
        self.attachment.set(attachment_index);

        self.root_count.set(0);
        for entry in self.entries() {
            let mut parent = attachment_node.cloned();
            if entry.parent_id != Self::ATTACHMENT_PARENT {
                parent = find(&created, entry.parent_id);
                if parent.is_none() {
                    Log::warning(&format!(
                        "Effect {}: a node names an unknown parent {}\n",
                        archetype.name(),
                        entry.parent_id
                    ));
                    continue;
                }
            } else {
                self.root_count.set(self.root_count.get() + 1);
            }
            renderer.add_node(parent.as_ref(), &entry.node);
        }

        for association in archetype.associations() {
            let node = find(&created, association.source_id);
            let target = find(&created, association.target_id);
            match target {
                None => Log::warning(&format!(
                    "Effect {}: an association names an unknown node {}\n",
                    archetype.name(),
                    association.target_id
                )),
                Some(target) => match &node {
                    Some(node) if node.as_emitter().is_some() => {
                        let appearance = if target.as_appearance().is_some() {
                            Some(target.clone())
                        } else {
                            None
                        };
                        node.as_emitter().unwrap().set_appearance(appearance);
                    }
                    Some(node) if node.as_appearance().is_some() => {
                        if target.as_field().is_none() {
                            panic!(
                                "Unable to cast object of type '{}' to type 'Liberty.Rendering.Alchemy.FxField'.",
                                target.type_name()
                            );
                        }
                        node.appearance().attach_field(&target);
                    }
                    _ => Log::error("Unknown associate combination\n"),
                },
            }
        }

        for entry in self.entries() {
            if entry.plain_node == 1 {
                let first_child = entry.node.first_child.borrow().clone();
                entry
                    .node
                    .life_span
                    .set(Self::branch_life_span(first_child));
            }
        }
        true
    }

    fn branch_life_span(node: Option<FxNodeRef>) -> f32 {
        let mut life_span = 0.0;
        let mut node = node;
        while let Some(current) = node {
            if current.life_span.get() > life_span {
                life_span = current.life_span.get();
            }
            let child = current.first_child.borrow().clone();
            if child.is_some() {
                let child_span = Self::branch_life_span(child);
                if child_span.partial_cmp(&life_span) != Some(Ordering::Less) {
                    life_span = child_span;
                }
            }
            node = current.next_sibling.borrow().clone();
        }
        life_span
    }

    pub fn set_transform(&self, selector: FxTransformSelector, transform: &Transform) {
        let attachment = self.attachment.get();
        if attachment >= 0 {
            self.node_at(attachment).set_transform(selector, transform);
            return;
        }
        let mut index = 0;
        while index < self.root_count.get() {
            let node = self.node_at(index);
            if !node.is_detached() {
                node.set_transform(selector, transform);
            }
            index += 1;
        }
    }

    pub fn update_transforms(&self) {
        let renderer = self.renderer();
        let mut index = 0;
        while index < self.root_count.get() {
            let node = self.node_at(index);
            if !node.is_detached() {
                renderer.update_transforms(Some(&node));
            }
            index += 1;
        }
    }

    pub fn update(&self, seconds: f32) {
        let renderer = self.renderer();
        let mut index = 0;
        while index < self.root_count.get() {
            let node = self.node_at(index);
            if !node.is_detached() {
                renderer.update(seconds, Some(&node));
            }
            index += 1;
        }
    }

    pub fn draw(&self, camera: &Rc<dyn IFxCamera>) {
        let renderer = self.renderer();
        let mut index = 0;
        while index < self.root_count.get() {
            let node = self.node_at(index);
            if !node.is_detached() {
                renderer.draw(camera, Some(&node));
            }
            index += 1;
        }
    }

    pub fn set_parameter(&self, parameter: f32) {
        for entry in self.entries() {
            entry.node.set_parameter(parameter);
        }
    }

    pub fn set_lod(&self, lod: f32) {
        for entry in self.entries() {
            entry.node.set_intensity(lod);
        }
    }

    pub fn get_bounds(&self) -> Option<FxSphere> {
        let mut bounds = FxSphere::default();
        let mut found = false;
        for entry in self.entries() {
            if !found {
                match entry.node.get_bounding_sphere() {
                    Some(sphere) => {
                        bounds = sphere;
                        found = true;
                    }
                    None => bounds = FxSphere::default(),
                }
            } else if let Some(node_bounds) = entry.node.get_bounding_sphere() {
                FxMath::grow_sphere(&mut bounds, &node_bounds);
            }
        }
        if found { Some(bounds) } else { None }
    }

    pub fn has_nodes(&self) -> bool {
        self.has_live(|_| true)
    }

    pub fn has_appearances(&self) -> bool {
        self.has_live(|node| node.as_appearance().is_some())
    }

    fn has_live(&self, is_kind: impl Fn(&FxNode) -> bool) -> bool {
        let nodes = self.nodes.borrow();
        let attachment = self.attachment.get();
        for entry in nodes.iter() {
            let node = &entry.node;
            if (attachment >= 0 && Rc::ptr_eq(node, &nodes[attachment as usize].node))
                || node.is_detached()
            {
                continue;
            }
            if is_kind(node) {
                return true;
            }
        }
        false
    }

    pub fn remove_nodes(&self) {
        let renderer = self.renderer();
        let mut index = 0;
        while index < self.root_count.get() && (index as usize) < self.nodes.borrow().len() {
            let node = self.node_at(index);
            if !node.is_detached() {
                renderer.retire(&node);
            }
            index += 1;
        }
        self.release_nodes();
        self.root_count.set(0);
        self.attachment.set(-1);
    }

    pub fn remove_emitters(&self) {
        let renderer = self.renderer();
        for entry in self.entries() {
            if !entry.node.is_detached() && entry.node.as_emitter().is_some() {
                renderer.retire(&entry.node);
            }
        }
    }

    pub fn dispose(&self) {
        self.release_nodes();
    }

    fn release_nodes(&self) {
        let released = std::mem::take(&mut *self.nodes.borrow_mut());
        for entry in released {
            entry.node.release();
        }
    }
}
