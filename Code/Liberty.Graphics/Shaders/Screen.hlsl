struct ScreenVertex
{
	float4 position : SV_Position;
	float2 coordinates : TEXCOORD0;
};

ScreenVertex ScreenVertexMain(uint vertex : SV_VertexID)
{
	ScreenVertex output;
	output.coordinates = float2((vertex << 1) & 2, vertex & 2);
	output.position = float4(output.coordinates * float2(2, -2) + float2(-1, 1), 0, 1);
	return output;
}

Texture2D<float4> frame : register(t0);
Texture2D<float4> gammaRamp : register(t1);
SamplerState frameSampler : register(s0);

float4 PresentPixelMain(ScreenVertex input) : SV_Target
{
	float3 colour = frame.Sample(frameSampler, input.coordinates).rgb;
	int3 entry = (int3)round(saturate(colour) * 255);
	return float4(
		gammaRamp.Load(int3(entry.r, 0, 0)).r,
		gammaRamp.Load(int3(entry.g, 0, 0)).g,
		gammaRamp.Load(int3(entry.b, 0, 0)).b,
		1);
}

cbuffer ClearValues : register(b0)
{
	float4 clearColour;
	float clearDepth;
};

struct ClearOutput
{
	float4 colour : SV_Target;
	float depth : SV_Depth;
};

ClearOutput ClearPixelMain(ScreenVertex input)
{
	ClearOutput output;
	output.colour = clearColour;
	output.depth = clearDepth;
	return output;
}
