override tile: bool;

struct VertexInput {
    @location(0) position: vec2<f32>,
    @location(1) uv: vec2<f32>,
    @location(2) color: vec4<f32>,
}

struct PixelInput {
    @builtin(position) position: vec4<f32>,
    @location(0) uv: vec2<f32>,
    @location(1) color: vec4<f32>,
}

@group(0) @binding(0) var atlas: texture_2d<f32>;

@vertex
fn text_vertex_main(input: VertexInput) -> PixelInput {
    var output: PixelInput;
    output.position = vec4<f32>(input.position, 0.0, 1.0);
    output.uv = input.uv;
    output.color = input.color;
    return output;
}

fn tile_level(level: f32) -> f32 {
    let five = floor(level / 8.0) / 31.0;
    return round(bitcast<f32>(bitcast<u32>(five) & 0xFFFFE000u) * 255.0) / 255.0;
}

@fragment
fn text_pixel_main(input: PixelInput) -> @location(0) vec4<f32> {
    let level = round(textureLoad(atlas, vec2<i32>(floor(input.uv)), 0) * 255.0);
    var value: vec3<f32>;
    var opaque: bool;
    if (tile) {
        value = input.color.rgb * tile_level(level.r);
        opaque = level.r > 0.0;
    } else {
        let level8 = floor(round(input.color.rgb * 255.0) * level.rgb / 255.0);
        value = level8 / 255.0;
        opaque = any(level8 >= vec3<f32>(8.0));
    }
    return vec4<f32>(value, select(0.0, input.color.a, opaque));
}
