sampler uSource : register(s0);
texture uMask;
sampler MaskSampler : register(s1) = sampler_state
{
    Texture = <uMask>; MinFilter = Linear; MagFilter = Linear; MipFilter = None;
    AddressU = Clamp; AddressV = Clamp;
};
float4 uSourceRect;
float4 uMaskRect;
struct Varyings
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};
// The AE atlas uses opaque black padding. Derive coverage from the emitted light so
// overlapping meteors retain their pink edges over bright skies without black quads.
float4 Emission(float3 rgb)
{
    return float4(rgb, .92 * max(rgb.r, max(rgb.g, rgb.b)));
}
float4 LitSprite(Varyings input) : COLOR0
{
    return Emission(tex2D(uSource,input.UV).rgb * input.Color.rgb);
}
float4 MaskedTrail(Varyings input) : COLOR0
{
    float2 local = (input.UV - uSourceRect.xy) / uSourceRect.zw;
    float mask = tex2D(MaskSampler, uMaskRect.xy + local * uMaskRect.zw).r;
    return Emission(tex2D(uSource,input.UV).rgb * input.Color.rgb * mask);
}
technique MeteorTrail
{
    pass Mask { PixelShader = compile ps_3_0 MaskedTrail(); }
}
technique MeteorLight
{
    pass Emit { PixelShader = compile ps_3_0 LitSprite(); }
}
