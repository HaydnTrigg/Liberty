struct ScreenVertex {
    @builtin(position) position: vec4<f32>,
    @location(0) coordinates: vec2<f32>,
};

@vertex
fn screen_vertex_main(@builtin(vertex_index) vertex: u32) -> ScreenVertex {
    var output: ScreenVertex;
    output.coordinates = vec2<f32>(f32((vertex << 1u) & 2u), f32(vertex & 2u));
    output.position = vec4<f32>(output.coordinates * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0), 0.0, 1.0);
    return output;
}

@group(0) @binding(0) var frame: texture_2d<f32>;
@group(0) @binding(1) var gamma_ramp: texture_2d<f32>;
@group(0) @binding(2) var frame_sampler: sampler;

@fragment
fn present_pixel_main(input: ScreenVertex) -> @location(0) vec4<f32> {
    let colour = textureSample(frame, frame_sampler, input.coordinates).rgb;
    let entry = vec3<i32>(round(saturate(colour) * 255.0));
    return vec4<f32>(
        textureLoad(gamma_ramp, vec2<i32>(entry.r, 0), 0).r,
        textureLoad(gamma_ramp, vec2<i32>(entry.g, 0), 0).g,
        textureLoad(gamma_ramp, vec2<i32>(entry.b, 0), 0).b,
        1.0);
}

override scale: u32 = 1u;

@fragment
fn downsample_pixel_main(input: ScreenVertex) -> @location(0) vec4<f32> {
    let origin = vec2<u32>(input.position.xy) * scale;
    var sum = vec4<f32>(0.0);
    for (var y = 0u; y < scale; y++) {
        for (var x = 0u; x < scale; x++) {
            sum += textureLoad(frame, origin + vec2<u32>(x, y), 0);
        }
    }
    return sum / f32(scale * scale);
}

struct ClearValues {
    clear_colour: vec4<f32>,
    clear_depth: f32,
};

@group(0) @binding(3) var<uniform> clear_values: ClearValues;

struct ClearOutput {
    @location(0) colour: vec4<f32>,
    @builtin(frag_depth) depth: f32,
};

@fragment
fn clear_pixel_main(input: ScreenVertex) -> ClearOutput {
    var output: ClearOutput;
    output.colour = clear_values.clear_colour;
    output.depth = clear_values.clear_depth;
    return output;
}
