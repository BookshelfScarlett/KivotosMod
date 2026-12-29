sampler Source : register(s0);
texture Plate1, Plate2, Plate3;
sampler One : register(s1) = sampler_state { Texture=<Plate1>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Clamp; AddressV=Clamp; };
sampler Two : register(s2) = sampler_state { Texture=<Plate2>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Clamp; AddressV=Clamp; };
sampler Three : register(s3) = sampler_state { Texture=<Plate3>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Clamp; AddressV=Clamp; };
float4 Strength;
float3 Wash;
struct Sprite { float4 Position : SV_POSITION; float4 Color : COLOR0; float2 UV : TEXCOORD0; };
// The ring alone occludes the UI. The other light and both washes add RGB only.
float4 GatherForegroundPS(Sprite p):COLOR0
{
    float4 foreground = tex2D(Source, p.UV);
    return float4(foreground.rgb + Wash, foreground.a);
}
float4 FlashPS(Sprite p):COLOR0
{
    return float4(tex2D(One,p.UV).rgb * Strength.x + tex2D(Two,p.UV).rgb * Strength.y
                + tex2D(Three,p.UV).rgb * Strength.z, 0);
}
// Packed NV12 from the original 1120x736 limited-range BT.709 MP4, luma followed by interleaved UV.
float4 MoviePS(Sprite p):COLOR0
{
    float2 pos = clamp(p.UV * float2(1120,736),.5,float2(1119.5,735.5));
    float y = (tex2D(Source, pos/float2(1120,1104)).a - 16.0/255.0) * (255.0/219.0);
    float2 pair = (floor(pos*.5) * float2(2,1) + float2(.5,736.5)) / float2(1120,1104);
    float u = tex2D(Source,pair).a - 128.0/255.0;
    float v = tex2D(Source,pair+float2(1.0/1120,0)).a - 128.0/255.0;
    float3 rgb = y + float3(1.792741*v,-.213249*u-.532909*v,2.112402*u);
    return float4(saturate(rgb),1) * p.Color.a;
}
technique GatherForeground { pass Draw { PixelShader = compile ps_3_0 GatherForegroundPS(); } }
technique Flash { pass Draw { PixelShader = compile ps_3_0 FlashPS(); } }
technique Movie { pass Draw { PixelShader = compile ps_3_0 MoviePS(); } }
