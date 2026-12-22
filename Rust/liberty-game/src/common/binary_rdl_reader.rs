use crate::common::BinaryRdlFormat;
use crate::common::BinaryRdlFormatChunk;
use crate::common::BinaryRdlFormatChunkType;
use crate::common::ParagraphNode;
use crate::common::PositionNode;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RdlReader;
use crate::common::RdlReaderBase;
use crate::common::RenderDisplayList;
use crate::common::StyleNode;
use crate::common::TextAttributesNode;
use crate::common::TextNode;
use crate::common::TextRenderAttributes;
use crate::common::TextStyle;
use crate::common::rdl_node::utf16_length;
use crate::common::rdl_node::utf16_units;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BinaryRdlReader {
    pub this: Weak<Self>,
    pub base: RdlReaderBase,
}

impl BinaryRdlReader {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RdlReaderBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RdlReader for BinaryRdlReader {
    fn rdl_reader_base(&self) -> &RdlReaderBase {
        &self.base
    }
    fn rdl_reader_rc(&self) -> Rc<dyn RdlReader> {
        self.rc()
    }
    fn read_buffer(&self, list: &Rc<dyn RenderDisplayList>, buffer: &[u8], size: u32) -> bool {
        const CHUNK_SIZE: u32 = BinaryRdlFormatChunk::CHUNK_SIZE as u32;
        let mut size = size;
        let mut result = true;
        let mut chunk: i32 = 0;
        let add = |node: Rc<dyn RdlNode>| {
            list.render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&node))
        };
        while size >= CHUNK_SIZE {
            let header = BinaryRdlFormatChunk::read(buffer, chunk);
            let data = chunk + CHUNK_SIZE as i32;
            if header.length > size - CHUNK_SIZE {
                result = false;
                break;
            }
            if header.length != 0 {
                match header.r#type {
                    BinaryRdlFormatChunkType::Attributes => {
                        if header.length < 8 {
                            result = false;
                        } else {
                            let attributes = TextRenderAttributes::new();
                            attributes
                                .value
                                .set(BinaryRdlFormat::read_uint(buffer, data));
                            let node =
                                TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                                    &attributes,
                                    BinaryRdlFormat::read_uint(buffer, data + 4),
                                    0,
                                );
                            add(node);
                        }
                    }
                    BinaryRdlFormatChunkType::Text => {
                        let source =
                            BinaryRdlFormat::read_text(buffer, data, (header.length / 2) as i32);
                        let node = TextNode::new_new_text_length(&source, utf16_length(&source));
                        add(node);
                    }
                    BinaryRdlFormatChunkType::Position => {
                        if header.length < 9 {
                            result = false;
                        } else {
                            let flags = buffer[data as usize];
                            let node = PositionNode::new();
                            node.set_position(
                                BinaryRdlFormat::read_float(buffer, data + 5),
                                BinaryRdlFormat::read_float(buffer, data + 1),
                            );
                            node.set_relative_x((flags & 1) != 0);
                            node.set_relative_y((flags & 2) != 0);
                            add(node);
                        }
                    }
                    BinaryRdlFormatChunkType::Paragraph => {
                        add(ParagraphNode::new());
                    }
                    BinaryRdlFormatChunkType::Style => {
                        if header.length < 2 {
                            result = false;
                        } else {
                            add(StyleNode::new_new_style_id(TextStyle(
                                BinaryRdlFormat::read_ushort(buffer, data),
                            )));
                        }
                    }
                    _ => {
                        result = false;
                    }
                }
            }

            let skip = header.length.wrapping_add(CHUNK_SIZE);
            chunk = chunk.wrapping_add(skip as i32);
            size = size.wrapping_sub(skip);
        }
        result
    }
    fn extract_text_from_buffer(
        &self,
        text: &mut String,
        max_length: u32,
        buffer: &[u8],
        size: u32,
    ) {
        const CHUNK_SIZE: u32 = BinaryRdlFormatChunk::CHUNK_SIZE as u32;
        let mut size = size;
        let mut count: u32 = 0;
        let mut output: Vec<u16> = vec![0; max_length as usize];
        let mut chunk: i32 = 0;
        while size >= CHUNK_SIZE && count < max_length {
            let header = BinaryRdlFormatChunk::read(buffer, chunk);
            if header.length > size - CHUNK_SIZE {
                break;
            }
            if header.length != 0 && header.r#type == BinaryRdlFormatChunkType::Text {
                let source = utf16_units(&BinaryRdlFormat::read_text(
                    buffer,
                    chunk + CHUNK_SIZE as i32,
                    (header.length / 2) as i32,
                ));
                let mut length = source.len() as u32;
                if length > max_length.wrapping_sub(count).wrapping_sub(1) {
                    length = max_length.wrapping_sub(count).wrapping_sub(1);
                }
                output[count as usize..(count + length) as usize]
                    .copy_from_slice(&source[..length as usize]);
                count += length;
            }
            let skip = header.length.wrapping_add(CHUNK_SIZE);
            chunk = chunk.wrapping_add(skip as i32);
            size = size.wrapping_sub(skip);
        }
        *text = String::from_utf16_lossy(&output[..count as usize]);
    }
}
