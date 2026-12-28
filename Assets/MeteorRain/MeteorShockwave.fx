// Render over the terrain before the projectile and dust layers.
sampler Scene : register(s0);
float4 uScreen;      // viewport width and height, wave center in screen pixels
float2 uScale;       // screen pixels per reference pixel
float4 uWave;        // radius, time fraction, distortion amount, light inset
float4 uLight;       // intensity, inward width, inward power, outer softness
float4 uBounds;      // clipped destination of the white-light pass

struct Varyings
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};
float Sq(float x) { return x * x; }
float Sigmoid(float x) { return rcp(1.0 + exp2(-1.442695 * clamp(x,-16,16))); }

float3 Refraction(float2 uv, float2 dir, float z, float amount)
{
    float lead = exp(-.68 * Sq(z - .27));
    float wake = exp(-.54 * Sq(z + 1.52));
    float shift = (-22 * lead + 12 * wake) * amount;
    float split = (2.50 * lead - 1.15 * wake) * amount;
    float2 offset = dir * uScale / uScreen.xy;
    float3 bent;
    bent.r = tex2Dlod(Scene,float4(uv + offset * (shift + split), 0, 0)).r;
    bent.g = tex2Dlod(Scene,float4(uv + offset * (shift + .05 * split), 0, 0)).g;
    bent.b = tex2Dlod(Scene,float4(uv + offset * (shift - split), 0, 0)).b;
    float contrast = .34 * exp(-2.1 * Sq(z - .46)) - .205 * exp(-1.3 * Sq(z + .54))
                   + .088 * exp(-.95 * Sq(z + 1.98));
    return bent * (1 + contrast * amount * float3(1.16,.81,1.11));
}

// Distinct inner and outer falloffs leave a thin, luminous moving crest.
float3 WaveLight(float depth, float a, float u)
{
    float swells = .31*cos(5*a + 1.6 - 2*u) + .28*sin(8*a + 2.2 + 2*u)
                 + .20*sin(15*a - .6 - 3*u) + .13*sin(28*a + 4*u);
    float eddies = .43*sin(12*a + 4*u) + .33*sin(21*a + 1.3 - 3.1*u)
                 + .18*sin(39*a + 3.8*u);
    depth -= .68*swells + .58*eddies;
    float x = clamp(depth / uLight.w, -4, 4);
    float exterior = Sigmoid(1.59577*x * (1 + .044715*Sq(x)));
    float spread = uLight.y * (1 + .072*eddies + .065*swells);
    float inner = exp(-pow(abs(max(0,depth) / spread), uLight.z));
    float glint = 2 * Sigmoid(5.4*swells + 1.68*eddies) - 1;
    float open = smoothstep(.15,.34,u);
    float lum = uLight.x * (1 + (.108 + .095 * open) * glint);
    // A slightly cooler, brighter upper arc. Keep the interior transparent as it opens.
    lum *= 1 - .156 * open * sin(a);
    float edge = exp(-Sq((depth - 3.2) / (3.4 + 1.8*u)));
    float bloom = exp(-Sq(depth / (11.5 + 6*u)));
    float body = exterior * inner;
    float flash = .86*body + exterior*(.115 + .033*glint)*edge;
    float scatter = .087*bloom + .077*body;
    return saturate(lum * (flash + scatter * float3(.97,.88,1.33)));
}

float4 Composite(Varyings v, bool refractScene)
{
    float2 pixel = refractScene ? v.UV * uScreen.xy : uBounds.xy + v.UV * uBounds.zw;
    float2 delta = (pixel - uScreen.zw) / uScale;
    float radius = length(delta);
    float u = uWave.y;
    float width = 17 + 15*u;
    float gap = uWave.x - radius;
    if (refractScene) clip(min(gap + 4*width + 8, 5*width + 8 - gap));
    else clip(min(gap + 60, 5*uLight.y - gap));
    float2 dir = delta / max(radius, .001);
    float a = atan2(dir.y, dir.x + step(radius,.001));
    float fold = (1.3*sin(7*a + .6) + .68*sin(16*a + 1.2) + .38*cos(23*a)) * (.5 + 1.9*u);
    if (!refractScene)
    {
        float3 light = WaveLight(gap - uWave.w - .95*fold,a,u);
        return float4(light, max(light.g, max(light.r,light.b)));
    }

    // All waves read one immutable scene copy. Transparent interiors preserve older impacts.
    float z = (fold-gap) / width;
    float amount = (.88 + .10*sin(5*a - 2.2) + .08*cos(9*a + .75)) * uWave.z;
    float3 bent = Refraction(v.UV,dir,z,amount);
    float coverage = saturate(2*uWave.z) * (1 - smoothstep(1.3, 3.65, abs(z+.35)));
    return float4(bent * coverage, coverage);
}
float4 Impact(Varyings v) : COLOR0 { return Composite(v, true); }
float4 LightOnly(Varyings v) : COLOR0 { return Composite(v, false); }
technique MeteorImpact
{
    pass Distort { PixelShader = compile ps_3_0 Impact(); }
}
technique DirectLight
{
    pass Glow { PixelShader = compile ps_3_0 LightOnly(); }
}
