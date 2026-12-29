using System;
using System.Collections.Generic;
using KivotosMod.Globals.Configs;
using ReLogic.Content;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;

namespace KivotosMod.Content.Projs.Ranged.StudentWeapons.Millennium;

internal static class ArisuRailVisuals
{
    internal const string Art = "KivotosMod/Assets/Texture/Projs/Arisu/";
    private const string Audio = "KivotosMod/Assets/Sounds/Students/Arisu/";
    private static readonly Dictionary<string, Asset<Texture2D>> Textures = new();
    private static Asset<Effect> _normalTrail, _poweredTrail;
    private static readonly TrailVertex[] Strip = new TrailVertex[30];
    private static readonly string[] StoreSheets = { "Storage0", "Storage1", "Storage2", "Storage3" };
    internal static Texture2D Texture(string name)
    {
        if (!Textures.TryGetValue(name, out var asset))
            Textures[name] = asset = ModContent.Request<Texture2D>(Art + name, AssetRequestMode.ImmediateLoad);
        return asset.Value;
    }

    internal static void Unload()
    {
        Textures.Clear();
        _normalTrail = _poweredTrail = null;
    }

    // Keep the original sheet dimensions so fractional texture coordinates and filtering
    // match the reference. The rise is the only animation supplied across four sheets.
    internal static void Draw(string name, Vector2 position, float rotation, int frames, int frame, Color color,
        float scale = 1, SpriteEffects effects = SpriteEffects.None)
    {
        if (name == "Storage")
        {
            name = StoreSheets[frame / 10];
            frames = frame < 30 ? 10 : 9;
            frame %= 10;
        }
        var texture = Texture(name);
        int height = texture.Height / frames;
        Rectangle source = new(0, frame * height, texture.Width, height);
        Main.spriteBatch.Draw(texture, position - Main.screenPosition, source, color, rotation,
            new Vector2(texture.Width / 2, height / 2), scale, effects, 0);
    }

    internal static SpriteEffects Facing(Vector2 aim) => aim.X < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

    // Isolate the weapon passes from Terraria's premultiplied projectile batch.
    internal readonly struct EffectLayers : IDisposable
    {
        internal EffectLayers(BlendState blend, SamplerState sampler = null) => Use(blend, sampler);
        internal void Use(BlendState blend, SamplerState sampler = null)
        {
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(sampler == null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
                blend, sampler ?? SamplerState.AnisotropicClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        }
        public void Dispose()
        {
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        }
    }

    internal static void DrawGun(Projectile p, string body, string glow, int frames, int frame, Color light)
    {
        var effects = Facing(p.velocity);
        using var layers = new EffectLayers(BlendState.NonPremultiplied);
        Draw(body, p.Center, p.rotation, frames, frame, light, 1, effects);
        layers.Use(BlendState.Additive);
        Draw(glow, p.Center, p.rotation, frames, frame, Color.White, 1, effects);
    }

    internal static bool SweptHit(Projectile projectile, Rectangle hitbox, Rectangle target)
    {
        if (hitbox.Intersects(target)) return true;
        // ReSoLS tests the two top-left positions in addition to the current hitbox.
        float contact = 0;
        return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), projectile.oldPosition,
            projectile.position, projectile.width, ref contact);
    }

    private readonly struct TrailVertex(Vector2 position, Color color, Vector3 uv) : IVertexType
    {
        private static readonly VertexDeclaration Layout = new(
            new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
            new VertexElement(8, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0));
        public readonly Vector2 Position = position;
        public readonly Color Color = color;
        public readonly Vector3 UV = uv;
        public VertexDeclaration VertexDeclaration => Layout;
    }

    internal static void DrawShot(Projectile p, bool powered, Color light)
    {
        int count = 0;
        while (count < p.oldPos.Length && count < Strip.Length / 2 && p.oldPos[count] != Vector2.Zero) count++;
        using var layers = new EffectLayers(BlendState.Additive);
        if (count >= 2)
        {
            float width = 40f * (count / (float)p.oldPos.Length);
            for (int i = 0; i < count; i++)
            {
                var center = p.oldPos[i] + p.Size * .5f - Main.screenPosition;
                var offset = new Vector2(0, width).RotatedBy(p.oldRot[i]);
                float u = i / (float)(count - 1);
                Strip[2 * i] = new(center - offset, light, new Vector3(u, 1, 1));
                Strip[2 * i + 1] = new(center + offset, light, new Vector3(u, 0, 1));
            }
            var effect = powered
                ? (_poweredTrail ??= ModContent.Request<Effect>("KivotosMod/Assets/Effects/SupernovaPoweredTrail", AssetRequestMode.ImmediateLoad))
                : (_normalTrail ??= ModContent.Request<Effect>("KivotosMod/Assets/Effects/SupernovaTrail", AssetRequestMode.ImmediateLoad));
            var gd = Main.graphics.GraphicsDevice;
            effect.Value.CurrentTechnique.Passes[0].Apply();
            gd.Textures[0] = Texture("Beam");
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, Strip, 0, count * 2 - 2);
        }
        layers.Use(BlendState.NonPremultiplied);
        Draw("Shot", p.Center, p.rotation, 1, 0, Color.White, p.scale, Facing(p.velocity));
    }

    internal static void Punch(Projectile p, Vector2 direction, float strength, float frequency, int duration)
    {
        if (Main.dedServ || p.owner != Main.myPlayer) return;
        float factor = KivotosClientConfig.Instance?.ScreenShakeStrength ?? 1;
        if (factor > 0)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(p.Center, direction, strength * factor,
                frequency, duration, -1, "KivotosMod.Supernova"));
    }


    internal static SlotId Play(string name, Vector2 position, float volume = 1, float pitch = 0)
        => Main.dedServ ? SlotId.Invalid
            : SoundEngine.PlaySound(new SoundStyle(Audio + name) { Volume = volume, Pitch = pitch }, position);

    internal static SlotId PlayVoice(Player player, bool charge)
    {
        if (Main.dedServ) return SlotId.Invalid;
        var language = KivotosClientConfig.Instance?.SupernovaVoice ?? SupernovaVoiceLanguage.Japanese;
        string folder = language switch
        {
            SupernovaVoiceLanguage.Japanese => "JP",
            SupernovaVoiceLanguage.Chinese => "CN",
            SupernovaVoiceLanguage.Korean when charge => "KR",
            _ => null
        };
        if (folder == null) return SlotId.Invalid;
        string clip = charge ? $"ExSkill_Level_{Main.rand.Next(1,4)}" : "CommonSkill";
        var style = new SoundStyle(Audio + folder + "/" + clip)
            { MaxInstances = 1, SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest };
        return SoundEngine.PlaySound(style, player.Center, sound =>
        {
            if (!player.active || player.dead) return false;
            sound.Position = player.Center;
            return true;
        });
    }
}
