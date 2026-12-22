use crate::common::BinaryRdlFormat;
use crate::common::BinaryRdlFormatChunk;
use crate::common::BinaryRdlFormatChunkType;
use crate::common::RdlWriter;
use crate::common::RdlWriterBase;
use crate::common::RenderDisplayList;
use crate::common::rdl_node::utf16_length;
use crate::common::rdl_node::utf16_units;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BinaryRdlWriter {
    pub this: Weak<Self>,
    pub base: RdlWriterBase,
}

impl BinaryRdlWriter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlWriterBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RdlWriter for BinaryRdlWriter {
    fn rdl_writer_base(&self) -> &RdlWriterBase {
        &self.base
    }
    fn rdl_writer_rc(&self) -> Rc<dyn RdlWriter> {
        self.rc()
    }
    fn write_buffer(
        &self,
        list: &Rc<dyn RenderDisplayList>,
        buffer: &mut [u8],
        size: u32,
        written: &mut u32,
    ) -> bool {
        const CHUNK_SIZE: u32 = BinaryRdlFormatChunk::CHUNK_SIZE as u32;
        let mut offset: u32 = 0;
        let nodes = list.render_display_list_base().nodes.borrow().clone();
        for entry in nodes {
            let chunk = offset as usize;
            let data = chunk + CHUNK_SIZE as usize;
            let node = entry.required_node();
            let attributes_node = node.to_text_attributes_node();
            let position = node.to_position_node();
            let text = node.to_text_node();
            let reference = node.to_rdl_reference_node();
            let paragraph = node.to_paragraph_node();
            let style = node.to_style_node();
            let text_span = node.to_text_span_node();

            let header = if attributes_node.is_some() {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Attributes,
                    length: 8,
                }
            } else if position.is_some() {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Position,
                    length: 9,
                }
            } else if let Some(text_span) = &text_span {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Text,
                    length: (text_span.get_text_length() as u32)
                        .wrapping_add(1)
                        .wrapping_mul(2),
                }
            } else if let Some(text) = &text {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Text,
                    length: ((utf16_length(&text.text.borrow()) + 1) as u32).wrapping_mul(2),
                }
            } else if paragraph.is_some() {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Paragraph,
                    length: 0,
                }
            } else if style.is_some() {
                BinaryRdlFormatChunk {
                    r#type: BinaryRdlFormatChunkType::Style,
                    length: 2,
                }
            } else if let Some(reference) = &reference {
                let mut reference_written = 0;
                if !self.write_buffer(
                    &reference.get_list(),
                    &mut buffer[chunk..],
                    size.wrapping_sub(offset),
                    &mut reference_written,
                ) {
                    *written = offset.wrapping_add(reference_written);
                    return false;
                }
                offset = offset.wrapping_add(reference_written);
                continue;
            } else {
                continue;
            };

            if offset as u64 + CHUNK_SIZE as u64 + header.length as u64 > size as u64 {
                *written = offset;
                return false;
            }
            header.write(&mut buffer[chunk..]);
            match header.r#type {
                BinaryRdlFormatChunkType::Attributes => {
                    let attributes =
                        attributes_node.expect("The node is not a TextAttributesNode.");
                    buffer[data..data + 4]
                        .copy_from_slice(&attributes.attributes.value.get().to_le_bytes());
                    buffer[data + 4..data + 8]
                        .copy_from_slice(&attributes.mask.get().to_le_bytes());
                }
                BinaryRdlFormatChunkType::Position => {
                    let placed = position.expect("The node is not a PositionNode.");
                    buffer[data] = (if placed.is_relative_y() { 2 } else { 0 })
                        | (if placed.is_relative_x() { 1 } else { 0 });
                    buffer[data + 1..data + 5]
                        .copy_from_slice(&placed.get_position_y().to_le_bytes());
                    buffer[data + 5..data + 9]
                        .copy_from_slice(&placed.get_position_x().to_le_bytes());
                }
                BinaryRdlFormatChunkType::Text => {
                    let end = data + header.length as usize - 2;
                    if let Some(text_span) = &text_span {
                        let units = utf16_units(
                            &text_span
                                .get_text()
                                .unwrap_or_else(|| panic!("Value cannot be null.")),
                        );
                        let count = (header.length as i32 - 2) / 2;
                        if count < 0 || count as usize > units.len() {
                            panic!("Specified argument was out of the range of valid values.");
                        }
                        BinaryRdlFormat::write_text(&mut buffer[data..], &units[..count as usize]);
                        buffer[end..end + 2].copy_from_slice(&0u16.to_le_bytes());
                    } else {
                        let text = text.expect("The node is not a TextNode.");
                        let units = utf16_units(&text.text.borrow());
                        BinaryRdlFormat::write_text(&mut buffer[data..], &units);
                        buffer[end..end + 2].copy_from_slice(&0u16.to_le_bytes());
                    }
                }
                BinaryRdlFormatChunkType::Style => {
                    let style = style.expect("The node is not a StyleNode.");
                    buffer[data..data + 2].copy_from_slice(&style.get_style_id().0.to_le_bytes());
                }
                _ => {}
            }
            offset = offset.wrapping_add(CHUNK_SIZE.wrapping_add(header.length));
        }
        *written = offset;
        true
    }
}
