using System;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Projs.Ranged.StudentWeapons.Millennium;

public sealed class ArisuRailShot : ModProjectile
{
    private bool Powered => Projectile.ai[0] > 0;
    public override string Texture => ArisuRailVisuals.Art + "Shot";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.TrailCacheLength[Type] = 15;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 64;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 200;
        Projectile.scale = .5f;
        Projectile.light = 1f;
    }

    public override void OnSpawn(IEntitySource source)
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.light = Powered ? 1.5f : 1f;
        ArisuRailVisuals.Play("NormalShot", Projectile.Center, .5f, .1f);
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.light = Powered ? 1.5f : 1f;
        Projectile.velocity = (Projectile.velocity.Length() + .9f) * Projectile.velocity.SafeNormalize(Vector2.Zero);
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .2f, .6f, 1);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        => ArisuRailVisuals.SweptHit(Projectile, projHitbox, targetHitbox);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => Burst();
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => Burst();

    private void Burst()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
            Projectile.velocity.SafeNormalize(Vector2.Zero) * .5f, ProjectileType<ArisuRailNormalBlast>(),
            Projectile.damage / 2, 0, Projectile.owner, Main.rand.NextFloat(TwoPi), Main.rand.NextFloat(.6f, 1));
    }

    public override void OnKill(int timeLeft)
    {
        Burst();
        if (Main.dedServ) return;
        foreach (var old in Projectile.oldPos)
        {
            if (old == Vector2.Zero) break;
            var velocity = Projectile.velocity * .3f;
            var dust = Dust.NewDustDirect(old + Projectile.Size * .5f, 4, 4,
                Powered ? DustID.CorruptSpray : DustID.PurificationPowder, velocity.X, velocity.Y, 0, Color.White, 1.2f);
            dust.noGravity = true;
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Item10, Projectile.position);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        ArisuRailVisuals.DrawShot(Projectile, Powered, lightColor);
        return false;
    }
}

public sealed class ArisuRailNormalBlast : ModProjectile
{
    private const int Life = 24;
    public override string Texture => ArisuRailVisuals.Art + "NormalBlast";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = Life;
        Projectile.light = 1;
    }

    public override void AI()
    {
        if (Main.dedServ) return;
        Lighting.AddLight(Projectile.Center, .9f, .5f, 1);
        Projectile.light *= .9f;
        if (Projectile.localAI[0]++ == 0)
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = .8f, Pitch = .2f }, Projectile.Center);
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI) => overPlayers.Add(index);

    public override bool PreDraw(ref Color lightColor)
    {
        int age = Life - Projectile.timeLeft;
        float angle = age >= 5 ? Projectile.ai[0] : 0;
        float scale = age >= 5 ? Projectile.ai[1] : 1;
        var flip = ArisuRailVisuals.Facing(Projectile.velocity);
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.NonPremultiplied);
        ArisuRailVisuals.Draw("NormalBlast", Projectile.Center, angle, 12, age / 2, Color.White, scale, flip);
        layers.Use(BlendState.Additive);
        ArisuRailVisuals.Draw("NormalBlast", Projectile.Center, angle, 12, age / 2, Color.White * .6f, scale, flip);
        return false;
    }
}

// ReSoLSProj2: this is a moving, wall-piercing projectile, with a swept hitbox and smoke.
public sealed class ArisuRailBeam : ModProjectile
{
    private const int Life = 2100;
    private float _smokeScale = 1;
    internal readonly Smoke[] Puffs = new Smoke[7]; // Five trail puffs and two muzzle clouds can overlap.
    internal struct Smoke
    {
        public Vector2 Center;
        public float Scale, Rotation;
        public int Age;
        public bool Attached;
    }
    public override string Texture => ArisuRailVisuals.Art + "ChargedShot";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 15;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 450;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 128;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Life;
        Projectile.scale = .7f;
        Projectile.light = 10;
        Projectile.ArmorPenetration = 99999;
        Projectile.hide = true;
    }

    public override void OnSpawn(IEntitySource source) => Projectile.rotation = Projectile.velocity.ToRotation();

    public override void AI()
    {
        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.Zero);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity = (Projectile.velocity.Length() + .04f) * aim;
        Projectile.scale = Lerp(.2f, 1f, Math.Min(1f, Projectile.frameCounter / 15f));
        int tick = ++Projectile.frameCounter;
        if (Main.dedServ) return;
        Lighting.AddLight(Projectile.Center, 1, .35f, .8f);
        float distance = Projectile.Distance(Main.LocalPlayer.Center);
        if (distance < 3840) ArisuRailShake.Raise(16 * (1 - distance / 3840));
        for (int i = 0; i < Puffs.Length; i++)
        {
            ref var puff = ref Puffs[i];
            if (puff.Age == 0) continue;
            if (++puff.Age >= (puff.Attached ? 28 : 30)) { puff.Age = 0; continue; }
            if (puff.Attached) puff.Center = Projectile.Center;
            else puff.Center += aim * .5f;
        }
        if (tick % 18 == 8) Emit(true, Projectile.velocity, 1);
        if (tick % 6 == 0)
        {
            Emit(false, aim * .5f, _smokeScale);
            _smokeScale = Math.Min(1.5f, _smokeScale + .07f);
        }
    }

    private void Emit(bool attached, Vector2 offset, float scale)
    {
        for (int i = 0; i < Puffs.Length; i++)
        {
            if (Puffs[i].Age != 0) continue;
            Puffs[i] = new Smoke { Center = Projectile.Center + offset, Rotation = Projectile.rotation,
                Scale = scale, Age = 1, Attached = attached };
            return;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        => ArisuRailVisuals.SweptHit(Projectile, projHitbox, targetHitbox);

    internal static int DamageAfterHit(int damage, int floor) => Math.Max(damage / 2, floor);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.damage = DamageAfterHit(Projectile.damage, (int)Projectile.ai[0]);
        Projectile.netUpdate = true;
        ArisuRailBurst.Spawn(Projectile);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) => ArisuRailBurst.Spawn(Projectile);
    public override void OnKill(int timeLeft) => ArisuRailBurst.Spawn(Projectile);

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI) => behindProjectiles.Add(index);

    public override bool PreDraw(ref Color lightColor)
    {
        int frame = Projectile.frameCounter / 2 % 7;
        var flip = ArisuRailVisuals.Facing(Projectile.velocity);
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.NonPremultiplied);
        ArisuRailVisuals.Draw("ChargedShot", Projectile.Center, Projectile.rotation, 7, frame,
            Color.White, Projectile.scale, flip);
        layers.Use(BlendState.Additive);
        ArisuRailVisuals.Draw("ChargedShot", Projectile.Center, Projectile.rotation, 7, frame,
            Color.White * .6f, Projectile.scale, flip);
        return false;
    }
}

// Two non-damaging draw proxies keep all smoke in its original world layers. The
// beam tracks positions locally so a long shot doesn't create hundreds of network packets.
public sealed class ArisuRailSmoke : ModProjectile
{
    private ArisuRailBeam _beam;
    private bool Front => Projectile.ai[1] != 0;
    public override string Texture => ArisuRailVisuals.Art + "TrailSmoke";
    public override bool ShouldUpdatePosition() => false;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3900;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 128;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.timeLeft = 2101;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
        => (Front ? overPlayers : behindNPCs).Add(index);

    public override void AI()
    {
        if (_beam == null)
        {
            foreach (var p in Main.ActiveProjectiles)
                if (p.owner == Projectile.owner && p.identity == (int)Projectile.ai[0] && p.ModProjectile is ArisuRailBeam beam)
                { _beam = beam; break; }
            if (_beam == null && ++Projectile.localAI[0] < 30) return;
        }
        if (_beam == null || !_beam.Projectile.active || _beam.Projectile.ModProjectile != _beam)
        { Projectile.Kill(); return; }
        Projectile.Center = _beam.Projectile.Center;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (_beam == null) return false;
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.AlphaBlend);
        foreach (ref readonly var puff in _beam.Puffs.AsSpan())
        {
            if (puff.Age == 0) continue;
            var color = Front ? Lighting.GetColor(puff.Center.ToTileCoordinates()) : Color.White;
            string art = puff.Attached ? (Front ? "BeamSmokeGlow" : "BeamSmoke") : (Front ? "TrailSmokeGlow" : "TrailSmoke");
            ArisuRailVisuals.Draw(art, puff.Center, puff.Rotation, puff.Attached ? 14 : 15,
                puff.Age / 2, color, puff.Scale);
        }
        return false;
    }
}

public sealed class ArisuRailBurst : ModProjectile
{
    private const int Life = 28;
    private int Layer => (int)Projectile.ai[2];
    public override string Texture => ArisuRailVisuals.Art + "Blast";

    internal static void Spawn(Projectile source)
    {
        if (source.owner != Main.myPlayer || source.damage <= 0) return;
        Projectile.NewProjectile(source.GetSource_FromThis(), source.Center, source.velocity.SafeNormalize(Vector2.Zero) * .5f,
            ProjectileType<ArisuRailBurst>(), source.damage, 0, source.owner, Main.rand.NextFloat(TwoPi),
            Main.rand.NextFloat(.8f, 1.1f));
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 128;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = Life;
        Projectile.ArmorPenetration = 99999;
        Projectile.hide = true;
        Projectile.light = 1;
    }

    public override void OnSpawn(IEntitySource source) => ConfigureLayer();

    private void ConfigureLayer()
    {
        if (Layer == 0) return;
        Projectile.friendly = false;
        if (Layer == 2) { Projectile.hide = false; Projectile.timeLeft = 6; Projectile.light = 0; }
    }

    public override bool? CanDamage() => Layer == 0 ? null : false;

    public override void AI()
    {
        if (Projectile.frameCounter++ == 0 && Projectile.owner != Main.myPlayer) ConfigureLayer();
        if (Layer == 2) return;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, Layer == 1 ? new Vector3(.6f, .95f, 1) : new Vector3(.9f, .5f, 1));
        Projectile.light *= .9f;
        if (Layer != 0) return;
        if (Projectile.timeLeft == Life && Projectile.owner == Main.myPlayer)
        {
            var source = Projectile.GetSource_FromThis();
            Projectile.NewProjectile(source, Projectile.Center, Projectile.velocity, Type, 0, 0, Projectile.owner,
                Main.rand.NextFloat(TwoPi), Main.rand.NextFloat(.8f, 1.1f), 1);
            Projectile.NewProjectile(source, Projectile.Center, Projectile.velocity, Type, 0, 0, Projectile.owner, 0, 0, 2);
        }
        if (Main.dedServ) return;
        if (Projectile.localAI[0]++ == 0)
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 2.2f, Pitch = -.1f }, Projectile.Center);
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        if (Layer == 0) behindNPCs.Add(index);
        if (Layer == 1) behindProjectiles.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int frame = (Life - Projectile.timeLeft) / 2;
        var center = Projectile.Center;
        float angle = Projectile.ai[0], scale = Projectile.ai[1];
        var flip = ArisuRailVisuals.Facing(Projectile.velocity);
        if (Layer == 2)
        {
            int age = 6 - Projectile.timeLeft;
            using var ring = new ArisuRailVisuals.EffectLayers(BlendState.Additive);
            ArisuRailVisuals.Draw("Shockwave", center, age * .02f, 1, 0, Color.White, .02f + .15f * age, flip);
            return false;
        }
        var name = Layer == 1 ? "BlastFlash" : "Blast";
        using var layers = new ArisuRailVisuals.EffectLayers(BlendState.AlphaBlend);
        ArisuRailVisuals.Draw(name, center, angle, 14, frame, Color.White, scale, flip);
        layers.Use(BlendState.Additive);
        ArisuRailVisuals.Draw(name, center, angle, 14, frame, Color.White * .6f, scale, flip);
        if (Layer == 1) return false;
        layers.Use(BlendState.NonPremultiplied);
        ArisuRailVisuals.Draw("BlastSmoke", center, angle, 14, frame, Color.White, scale, flip);
        layers.Use(BlendState.Additive);
        ArisuRailVisuals.Draw("BlastSmoke", center, angle, 14, frame, Color.White * .5f, scale, flip);
        ArisuRailVisuals.Draw("BlastColor", center, angle, 14, frame, Color.White, scale, flip);
        return false;
    }
}
