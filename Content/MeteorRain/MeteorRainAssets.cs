using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using KivotosMod.Content.Skills.BlackHole;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using KivotosMod.Cores;
using KivotosMod.Cores.ParticlesECS;
using KivotosMod.Globals.Configs;
using KivotosMod.Globals.Methods;
using KivotosMod.Assets.Register;
using Terraria.ModLoader;

namespace KivotosMod.Content.MeteorRain;

[Autoload(Side = ModSide.Client)]
public sealed class MeteorRainAssets : ModSystem
{
    internal static Atlas Trail, Star, Glow, Mask;
    private static Effect maskEffect, waveEffect;
    private static Texture2D white, flare;
    private static RenderTarget2D bloomSource;
    private static MikaStarBloom bloom;
    private static readonly Color Emission = new(255, 255, 255, 0);
    private static readonly List<MeteorImpact.Wave> Waves = new(20);
    private static bool needsBloom, captureRequested;
    private static float coverage;
    internal static float Brightness { get; private set; } = 1f;
    internal static bool Ready => Trail != null && Star != null && maskEffect != null;

    public override void PostSetupContent()
    {
        KivotosDrawLayersManager.PrepareFrame += PrepareFrame;
        Main.QueueMainThreadAction(() =>
        {
            using JsonDocument data = JsonDocument.Parse(Encoding.UTF8.GetString(Mod.GetFileBytes("Assets/MeteorRain/AE/frames.json")));
            Trail = new Atlas("trail", data.RootElement.GetProperty("trail"));
            Star = new Atlas("star", data.RootElement.GetProperty("star"));
            Glow = new Atlas("glow", data.RootElement.GetProperty("glow"));
            Mask = new Atlas("mask", data.RootElement.GetProperty("mask"));
            white = KivotosTextureAssets.Particle_HRStarWhite.Value;
            flare = KivotosTextureAssets.Particle_KiraStarGlow.Value;
            waveEffect = new Effect(Main.graphics.GraphicsDevice, Mod.GetFileBytes("Assets/MeteorRain/MeteorShockwave.fxc"));
            maskEffect = new Effect(Main.graphics.GraphicsDevice, Mod.GetFileBytes("Assets/MeteorRain/TrailMask.fxc"));
        });
    }

    public override void Unload()
    {
        KivotosDrawLayersManager.PrepareFrame -= PrepareFrame;
        OnWorldUnload();
        Trail = Star = Glow = Mask = null;
        white = flare = null;
        var mask = maskEffect; var wave = waveEffect; var glow = bloom; var source = bloomSource;
        maskEffect = waveEffect = null;
        bloom = null; bloomSource = null;
        Main.QueueMainThreadAction(() => { mask?.Dispose(); wave?.Dispose(); glow?.Dispose(); source?.Dispose(); });
    }

    public override void PreUpdateProjectiles()
    {
        Waves.Clear();
        needsBloom = false;
        coverage = 0;
    }

    internal static void EmitGlint(Vector2 position, Vector2 velocity, float scale)
    {
        if (Main.dedServ || KivotosMethods.OutOffScreen(position, .5f) ||
            ECSParticleDataManager.activePoint_add >= (KivotosClientConfig.Instance?.MaxParticleCounts ?? 10000)) return;
        Color tint = Color.Lerp(new Color(255, 101, 193), new Color(211, 150, 255), Main.rand.NextFloat());
        // Ten updates of the orb's .92 drag cover 6.50 initial speeds. KiraStar uses .96 drag.
        if (Main.rand.NextBool(4))
            ECSParticle.KiraStar(position, velocity * .81f, tint, Main.rand.Next(17, 28), .89f,
                Main.rand.NextFloat(MathHelper.TwoPi), .107f * scale, fadinTime: 0);
        else
            ECSParticle.HRShinyOrb(position, velocity, tint, Main.rand.Next(19, 33), .88f, .075f * scale, .41f);
    }
    public override void OnWorldUnload()
    {
        PreUpdateProjectiles();
        RequestCapture(false);
    }

    internal static void TrackImpact(Vector2 center, float age, float scale, float drawScale)
    {
        if (age < MeteorImpact.SparkTicks) needsBloom = true;
        // Estimate the number of overlapping halos in view. A single impact always gets full exposure.
        float diameter = drawScale * 132f;
        Vector2 half = Main.ScreenSize.ToVector2() * .5f;
        Vector2 offset = center - Main.screenPosition - half;
        Vector2 outside = new Vector2(MathF.Abs(offset.X), MathF.Abs(offset.Y)) - half / Main.GameViewMatrix.Zoom;
        if (outside.X < diameter && outside.Y < diameter)
            coverage += Math.Min(1f, diameter * Main.GameViewMatrix.Zoom.X / Main.screenWidth)
                * MeteorImpact.Smooth((age + MeteorImpact.ExposureTicks) / 6f) * (1f - MeteorImpact.Smooth((age - 8f) / 20f));
        if (age > 0 && age < MeteorImpact.WaveTicks && scale > 0)
            Waves.Add(MeteorImpact.SampleWave(center, scale, age));
    }

    private static void RequestCapture(bool needed)
    {
        if (needed == captureRequested) return;
        if (needed) KivotosDrawLayersManager.TerrainEffects += DrawWaves;
        else KivotosDrawLayersManager.TerrainEffects -= DrawWaves;
        captureRequested = needed;
    }

    private static void PrepareFrame()
    {
        bool inWorld = Ready && !Main.gameMenu && !Main.mapFullscreen;
        Brightness = 1f / MathF.Sqrt(Math.Max(1f, coverage));
        RequestCapture(inWorld && Waves.Count > 0);
        if (!inWorld || !needsBloom) return;

        // Do all render-target changes before the pixelated batch. The 180 AE frames turn by 2° each.
        // Cache one rotating bloom pair and the two spark pairs, shared by every meteor on screen.
        var device = Main.graphics.GraphicsDevice;
        bloom ??= new MikaStarBloom(device);
        var previous = device.GetRenderTargets();
        try
        {
            if (bloomSource == null || bloomSource.IsContentLost)
            {
                var (page, area) = Star.Frame(0);
                bloomSource?.Dispose();
                bloomSource = new RenderTarget2D(device, area.Width, area.Height, false, SurfaceFormat.Color,
                    DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                device.SetRenderTarget(bloomSource);
                var batch = KivotosDrawLayersManager.Screen.Batch;
                batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp,
                    DepthStencilState.None, RasterizerState.CullNone);
                batch.Draw(page, Vector2.Zero, area, Color.White);
                batch.End();
            }
            bloom.Prepare("body", false, bloomSource);
            bloom.Prepare("white", false, white);
            bloom.Prepare("flare", false, flare);
        }
        finally { device.SetRenderTargets(previous); }
    }

    private static void DrawWaves(SpriteBatch batch, Texture2D terrain)
    {
        if (!Ready || Waves.Count == 0 || Main.mapFullscreen || Main.gameMenu) return;
        MeteorWaveRenderer.Draw(batch, waveEffect, Waves, Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix, terrain, KivotosDrawLayersManager.Screen.White);
    }

    internal static void DrawMaskedTrail(SpriteBatch batch, Vector2 position, float rotation, float scale, int frame, float age)
    {
        (Texture2D texture, Rectangle rect) = Trail.Frame(frame);
        (Texture2D mask, Rectangle maskRect) = Mask.Frame((int)(age * .5f));
        var p = maskEffect.Parameters;
        p["uSourceRect"].SetValue(new Vector4(rect.X / (float)texture.Width, rect.Y / (float)texture.Height,
            rect.Width / (float)texture.Width, rect.Height / (float)texture.Height));
        p["uMaskRect"].SetValue(new Vector4(maskRect.X / (float)mask.Width, maskRect.Y / (float)mask.Height,
            maskRect.Width / (float)mask.Width, maskRect.Height / (float)mask.Height));
        p["uMask"].SetValue(mask);
        maskEffect.CurrentTechnique = maskEffect.Techniques["MeteorTrail"];
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, maskEffect);
        Color fade = Color.White * (Brightness * (1f - .52f * MeteorImpact.Smooth(age / 13f)));
        batch.Draw(texture, position, rect, fade, rotation, Trail.Pivot, scale, SpriteEffects.None, 0f);
        batch.End();
    }

    internal static void BeginLight(SpriteBatch batch)
    {
        maskEffect.CurrentTechnique = maskEffect.Techniques["MeteorLight"];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, maskEffect);
    }

    private static void Stamp(SpriteBatch batch, Texture2D texture, Vector2 center, float width, float angle,
        Color tint, float intensity)
    {
        for (; intensity > 0; intensity -= 1f)
            batch.Draw(texture, center, null, tint * Math.Min(1f, intensity), angle, texture.Size() * .5f,
                width / texture.Width, SpriteEffects.None, 0f);
    }

    internal static void DrawStar(SpriteBatch batch, Vector2 position, float angle, float scale, int phase, float blink, float age)
    {
        float visibility = Brightness * (1f - MeteorImpact.Smooth(age / 6.5f));
        Star.Draw(batch, phase, position, Emission * visibility, angle, scale);
        Glow.Draw(batch, 0, position, Emission * (blink * visibility), angle, scale);
        if (age <= -MeteorImpact.ExposureTicks || bloom == null) return;
        float power = MeteorImpact.Exposure(age);
        float fade = Brightness * (1f - MeteorImpact.Smooth(age / 10.5f));
        float width = (bloomSource.Width + 2 * MikaStarBloom.Padding) * scale;
        float rotation = angle + MathHelper.ToRadians(phase * 2f);
        var hot = bloom.Texture("body", false, true);
        Stamp(batch, bloom.Texture("body", false, false), position, width, rotation, Emission, .70f * power * (1f - power) * fade);
        Stamp(batch, hot, position, width, rotation, Emission, 1.14f * power * fade);
        Stamp(batch, hot, position, width * 1.58f, rotation, new Color(255, 136, 244, 0), .89f * power * power * fade);
    }

    internal static void DrawSparks(SpriteBatch batch, Vector2 center, float heading, float scale, float age)
    {
        if (bloom == null || age >= MeteorImpact.SparkTicks) return;
        var halo = bloom.Texture("white", false, true);
        var glint = bloom.Texture("flare", false, true);
        for (int i = 0; i < MeteorImpact.SparkCount; i++)
        {
            var spark = MeteorImpact.SampleSpark(i, age, heading);
            float flash = spark.Brightness * Brightness;
            if (flash <= 0f) continue;
            Vector2 p = center + spark.Offset * scale;
            float size = spark.Width * scale, angle = spark.Rotation;
            float core = size * 1.52f;
            float width = core * (white.Width + 2 * MikaStarBloom.Padding) / white.Width;
            Stamp(batch, halo, p, width * 1.62f, angle, new Color(196, 206, 255, 0), .73f * flash);
            Stamp(batch, halo, p, width, angle, Emission, 1.08f * flash);
            Stamp(batch, white, p, core, angle, Emission, .95f * flash);
            Stamp(batch, glint, p, size * 1.18f * (flare.Width + 2 * MikaStarBloom.Padding) / flare.Width, angle, Emission, .94f * flash);
            Stamp(batch, flare, p, size * 1.18f, angle, Emission, 1.4f * flash);
        }
    }

    internal sealed class Atlas
    {
        private readonly Texture2D[] pages;
        private readonly int width, height, columns, rows, count;
        internal readonly Vector2 Pivot;
        internal Atlas(string name, JsonElement info)
        {
            width = info.GetProperty("width").GetInt32(); height = info.GetProperty("height").GetInt32();
            columns = info.GetProperty("columns").GetInt32(); rows = info.GetProperty("rows").GetInt32();
            count = info.GetProperty("frames").GetInt32();
            var pivot = info.GetProperty("pivot"); Pivot = new Vector2(pivot[0].GetSingle(), pivot[1].GetSingle());
            pages = new Texture2D[info.GetProperty("pages").GetInt32()];
            for (int i = 0; i < pages.Length; i++)
                pages[i] = ModContent.Request<Texture2D>($"KivotosMod/Assets/MeteorRain/AE/{name}{i}", AssetRequestMode.ImmediateLoad).Value;
        }
        internal (Texture2D, Rectangle) Frame(int index)
        {
            index = Math.Clamp(index, 0, count - 1);
            int local = index % (columns * rows);
            return (pages[index / (columns * rows)], new Rectangle((local % columns) * (width + 4) + 2,
                (local / columns) * (height + 4) + 2, width, height));
        }
        internal void Draw(SpriteBatch batch, int frame, Vector2 position, Color color, float rotation, float scale)
        {
            (Texture2D texture, Rectangle rect) = Frame(frame);
            batch.Draw(texture, position, rect, color, rotation, Pivot, scale, SpriteEffects.None, 0f);
        }
    }
}
