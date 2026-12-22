use indexmap::IndexMap;

use super::{FxAssociation, FxNodeReference};

#[derive(Clone, Debug, Default)]
pub struct FxEffectArchetype {
    nodes: Vec<FxNodeReference>,
    associations: Vec<FxAssociation>,
    indices: IndexMap<u32, i32>,
    highest_id: i32,
    name: String,
}

impl FxEffectArchetype {
    pub fn new() -> FxEffectArchetype {
        FxEffectArchetype::default()
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn set_name(&mut self, value: &str) {
        self.name = value.to_string();
    }

    pub fn nodes(&self) -> &[FxNodeReference] {
        &self.nodes
    }

    pub fn associations(&self) -> &[FxAssociation] {
        &self.associations
    }

    pub fn add_node(&mut self, node: FxNodeReference, id: u32) {
        let mut node = node;
        let mut id = id;
        if id != 0 {
            for entry in &self.nodes {
                if node.id == entry.id
                    && node.name_hash == entry.name_hash
                    && node.parent_id == entry.parent_id
                    && node.plain_node == entry.plain_node
                {
                    return;
                }
            }
        }
        if id == 0 {
            self.highest_id = self.highest_id.wrapping_add(1);
            id = self.highest_id as u32;
        }
        node.id = id;
        let count = self.nodes.len() as i32;
        self.indices.entry(id).or_insert(count);
        self.nodes.push(node);
        if id as i32 > self.highest_id {
            self.highest_id = id as i32;
        }
    }

    pub(crate) fn index_of(&self, id: u32) -> i32 {
        self.indices.get(&id).copied().unwrap_or(-1)
    }

    pub fn add_association(&mut self, association: FxAssociation) {
        for entry in &self.associations {
            if entry.source_id == association.source_id && entry.target_id == association.target_id
            {
                return;
            }
        }
        self.associations.push(association);
    }
}
