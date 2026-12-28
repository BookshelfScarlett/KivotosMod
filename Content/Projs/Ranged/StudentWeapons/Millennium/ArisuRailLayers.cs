using System;
using System.Collections.Generic;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace KivotosMod.Content.Projs.Ranged.StudentWeapons.Millennium;

public sealed class ArisuRailFlash : ModProjectile
{
    private bool Ex => Projectile.ai[0] > 0;
    private bool Front => Projectile.ai[1] > 0;
    public override string Texture => ArisuRailVisuals.Art + "FlashNormal";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 64;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.light = .8f;
        Projectile.timeLeft = 30;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
        => (Front ? overPlayers : behindNPCs).Add(index);

    public override void AI()
    {
        if (Projectile.frameCounter++ == 0)
        {
            if (Ex) Projectile.timeLeft = 27;
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.Zero) * .5f;
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .2f, .6f, 1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int frames = Ex ? 9 : 15;
        int frame = Projectile.frameCounter / (Ex ? 3 : 2) % frames;
        float angle = Projectile.velocity.ToRotation();
        var flip = ArisuRailVisuals.Facing(Projectile.velocity);
        using var layers = new ArisuRailVisuals.EffectLayers(Front ? BlendState.Additive : BlendState.NonPremultiplied);
        if (Front)
        {
            ArisuRailVisuals.Draw(Ex ? "FlashExGlow" : "FlashNormalGlow", Projectile.Center, angle, frames, frame,
                Color.White, 1, flip);
            if (Ex)
            {
                layers.Use(BlendState.AlphaBlend);
                ArisuRailVisuals.Draw("FlashExCore", Projectile.Center, angle, frames, frame, lightColor, 1, flip);
            }
        }
        else ArisuRailVisuals.Draw(Ex ? "FlashEx" : "FlashNormal", Projectile.Center, angle, frames, frame,
            Ex ? Color.White : lightColor, 1, flip);
        return false;
    }
}

public sealed class ArisuRailStorage : ModProjectile
{
    private enum Layer { Rise, Mark, Finish, Orbs }
    private Layer Part => (Layer)(int)Projectile.ai[1];
    private int Mark => (int)Projectile.ai[0] + 2;
    public override string Texture => ArisuRailVisuals.Art + "Storage0";
    public override bool ShouldUpdatePosition() => false;

    internal static void Spawn(IEntitySource source, Player player, Vector2 aim, int energy)
    {
        if (energy < 3)
            Projectile.NewProjectile(source, player.MountedCenter, aim, ProjectileType<ArisuRailStorage>(),
                0, 0, player.whoAmI, energy, (int)Layer.Rise);
        Projectile.NewProjectile(source, player.MountedCenter, aim, ProjectileType<ArisuRailStorage>(),
            0, 0, player.whoAmI, energy, (int)Layer.Mark);
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 110;
    }

    public override void OnSpawn(IEntitySource source) => ConfigureLayer();

    private void ConfigureLayer()
    {
        Projectile.hide = Part is Layer.Mark or Layer.Finish;
        Projectile.timeLeft = Part switch { Layer.Rise => 78, Layer.Mark => Mark == 5 ? 60 : 108,
            Layer.Finish => 40, _ => 110 };
        Projectile.light = Part switch { Layer.Mark => .6f, Layer.Orbs => 0, _ => .4f };
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        if (Part == Layer.Finish) overPlayers.Add(index);
        if (Part is Layer.Mark or Layer.Orbs) overWiresUI.Add(index);
    }

    public override void AI()
    {
        var player = Main.player[Projectile.owner];
        if (!player.active || player.dead) { Projectile.Kill(); return; }
        // Remote clients receive ai[] after SetDefaults, without an OnSpawn call.
        if (Projectile.frameCounter == 0 && Projectile.owner != Main.myPlayer) ConfigureLayer();
        Projectile.Center = player.RotatedRelativePoint(player.MountedCenter, true) +
            Projectile.velocity.SafeNormalize(Vector2.Zero) * .5f;
        Projectile.frameCounter++;
        if (Part == Layer.Orbs) return;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .2f, .6f, 1);
        if (Part != Layer.Rise) return;
        if (Projectile.frameCounter == 1 && !Main.dedServ && Main.rand.NextBool(5))
            ArisuRailVisuals.PlayVoice(player, false);
        if (Projectile.timeLeft == 76) ArisuRailVisuals.Play("StoreChime", Projectile.Center, .4f);
        if (Projectile.timeLeft == 28) ArisuRailVisuals.Play("Store", Projectile.Center, .6f);
        if (Projectile.owner == Main.myPlayer && Projectile.timeLeft is 76 or 18)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Projectile.velocity,
                Type, 0, 0, Projectile.owner, Projectile.ai[0], (int)(Projectile.timeLeft == 76 ? Layer.Orbs : Layer.Finish));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Part == Layer.Orbs) { DrawOrbs(); return false; }
        var effects = ArisuRailVisuals.Facing(Projectile.velocity);
        float rotation = Projectile.velocity.X < 0 ? Pi : 0;
        int frames = Part switch { Layer.Rise => 39, Layer.Finish => 20, _ => Mark == 5 ? 30 : 54 };
        int frame = Projectile.frameCounter / 2 % frames;
        var position = Projectile.Center - (Part switch
        {
            Layer.Rise => new Vector2(0, 198),
            Layer.Finish => new Vector2(0, 287),
            _ => new Vector2(Projectile.velocity.X < 0 ? -96 : 96, 96)
        });
        string texture = Part switch { Layer.Rise => "Storage", Layer.Finish => "StorageFinish",
            _ => Mark switch { 3 => "StorageMark3", 4 => "StorageMark4", _ => "StorageMark5" } };
        float alpha = Part switch { Layer.Rise => .5f, Layer.Finish => .9f, _ => 1f };
        float glow = Part switch { Layer.Rise => 1f, Layer.Finish => .5f, _ => .3f };
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.NonPremultiplied);
        ArisuRailVisuals.Draw(texture, position, rotation, frames, frame, Color.White * alpha, 1, effects);
        layers.Use(BlendState.Additive);
        ArisuRailVisuals.Draw(texture, position, rotation, frames, frame, Color.White * glow, 1, effects);
        return false;
    }

    private static float OrbOffset(int age)
    {
        float t = Math.Min(1f, age / 90f);
        return 80f * Lerp(1, 1.5f, Math.Min(1, t * 2)) * (float)Math.Cos(t * 4 * Pi);
    }

    private void DrawOrbs()
    {
        var player = Main.player[Projectile.owner];
        Vector2 feet = player.MountedCenter + new Vector2(0, 21 + player.gfxOffY);
        int age = Projectile.frameCounter;
        if (age == 0) return;
        float fade = Clamp((110 - age) / 20f, 0, 1);
        float opacity = 1 - (int)(255 * (1 - fade)) / 255f;
        float change = Math.Max(0, age / 110f * 2 - 1);
        Color end = new Color(82, 88, 255, 65);
        Color head = Color.Lerp(Color.White, end, change);
        Color tail = Color.Lerp(new Color(0, 50, 255), end, change);
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.Additive, Main.DefaultSamplerState);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 15 && i + 1 < age; i++)
            {
                float from = OrbOffset(age - i), to = OrbOffset(age - i - 1);
                for (int sub = i == 0 ? 1 : 0; sub < 3; sub++)
                {
                    float t = sub / 3f, progress = (i + t) / 16f;
                    Color tint = Color.Lerp(head, tail, progress) * .7f * opacity * (1 - progress);
                    ArisuRailVisuals.Draw("StorageOrb", feet + new Vector2(side * Lerp(from, to, t), 0),
                        0, 1, 0, tint, fade * (1 - progress));
                }
            }
            ArisuRailVisuals.Draw("StorageOrb", feet + new Vector2(side * OrbOffset(age), 0), 0, 1, 0, head * opacity, fade);
        }
    }
}


public sealed class ArisuRailShade : ModProjectile
{
    private int _parentIndex = -1;
    private int _elapsed;
    private int _fade = -1;
    private float _opacity;
    private SlotId _sound = SlotId.Invalid;
    public override string Texture => ArisuRailVisuals.Art + "Shade";
    public override bool ShouldUpdatePosition() => false;
    public override void SetStaticDefaults() => Terraria.ID.ProjectileID.Sets.DrawScreenCheckFluff[Type] = 9999;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.tileCollide = false;
        Projectile.hide = true;
        Projectile.timeLeft = 140;
    }

    private bool IsCharge(Projectile candidate)
        => candidate.active && candidate.owner == Projectile.owner && candidate.identity == (int)Projectile.ai[0]
            && candidate.type == ProjectileType<ArisuRailHeld>();

    public override void AI()
    {
        var player = Main.player[Projectile.owner];
        Projectile.Center = player.MountedCenter;
        if (Projectile.owner != Main.myPlayer) return;
        if (_elapsed++ == 0)
        {
            foreach (var projectile in Main.ActiveProjectiles)
                if (IsCharge(projectile)) { _parentIndex = projectile.whoAmI; break; }
            _sound = ArisuRailVisuals.Play("Charge", Projectile.Center, .8f);
        }
        if (_fade < 0 && (_elapsed is >= 120 and < 125 ||
            _elapsed < 120 && _parentIndex >= 0 && IsCharge(Main.projectile[_parentIndex])))
        {
            _opacity = Math.Min(1, _elapsed / 90f);
            return;
        }
        if (_fade < 0) { _fade = 0; _opacity = 1; return; }
        if (SoundEngine.TryGetActiveSound(_sound, out var sound))
            sound.Volume = Math.Max(0, sound.Volume - .05f);
        if (++_fade >= 15) Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && SoundEngine.TryGetActiveSound(_sound, out var sound)) sound.Stop();
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
        => behindNPCs.Add(index);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.owner == Main.myPlayer)
        {
            Texture2D shade = ArisuRailVisuals.Texture("Shade");
            int alpha = (int)(140 * _opacity * (1 - Math.Max(0, _fade) / 15f));
            Main.spriteBatch.Draw(shade, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
                new Color(0, 0, 0, alpha));
        }
        return false;
    }
}
