using System;
using System.Collections.Generic;
using KivotosMod.Content.Items.Weapons.Ranged.StudentWeapons.Millennium;
using KivotosMod.Globals.Configs;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Projs.Ranged.StudentWeapons.Millennium;

public sealed class ArisuRailHeld : ModProjectile
{
    internal const int ChargeTicks = 120;
    private const int ManaInterval = 10;
    private const int ManaStep = 10;
    internal const int ExMultiplier = 13;
    private ArisuWeapon _weapon;
    private bool _fired;
    private SlotId _voice = SlotId.Invalid;
    public override string Texture => ArisuRailVisuals.Art + "HeldCharge";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.timeLeft = ChargeTicks;
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        bool local = Projectile.owner == Main.myPlayer;
        if (!player.active || player.dead || player.ghost || player.HeldItem.ModItem is not ArisuWeapon weapon)
        {
            Projectile.Kill();
            return;
        }

        _weapon ??= weapon;
        if (local && (!ReferenceEquals(_weapon, weapon) || !Main.mouseRight || player.CCed ||
            player.noItems || player.mouseInterface || Main.blockInput || Main.drawingPlayerChat))
        {
            Projectile.Kill();
            if (ReferenceEquals(_weapon, weapon)) player.itemTime = player.itemAnimation = 0;
            return;
        }

        int tick = ++Projectile.frameCounter;
        // The engine advances the charge sprite one pixel along the aim after AI.
        // The muzzle and particles use the original hand position before that step.
        Projectile.Center = player.RotatedRelativePoint(player.MountedCenter, true);
        if (local)
        {
            float angle = (Main.MouseWorld - player.Center).ToRotation();
            Vector2 aim = (tick == 1 ? angle : Utils.AngleLerp(Projectile.velocity.ToRotation(), angle, .12f))
                .ToRotationVector2();
            if (Vector2.DistanceSquared(aim, Projectile.velocity) > .0001f) Projectile.netUpdate = true;
            Projectile.velocity = aim;
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        player.ChangeDir(Projectile.velocity.X < 0 ? -1 : 1);
        player.itemRotation = (Projectile.velocity * player.direction).ToRotation();

        player.itemAnimation = Math.Max(2, player.itemAnimation);
        player.itemTime = Math.Max(2, player.itemTime);

        if (!Main.dedServ)
        {
            if (tick == 1) _voice = ArisuRailVisuals.PlayVoice(player, true);
            ChargeParticles(player, tick);
        }
        if (!local) return;
        if (tick == 31) ArisuRailVisuals.Punch(Projectile, Vector2.UnitY, 2, 1, 20);
        if (tick == 55) ArisuRailVisuals.Punch(Projectile, new Vector2(player.direction, 0), 3, 1, 10);
        if (tick >= 60) ArisuRailVisuals.Punch(Projectile, Main.rand.NextVector2Unit(), 2, .2f, 2);

        if (tick % ManaInterval == 0 && player.CheckMana(player.HeldItem, ManaStep, pay: true))
        {
            // ReSoLS pays 10 through CheckMana and then applies another 10.
            player.statMana = Math.Max(0, player.statMana - ManaStep);
            player.manaRegenDelay = (int)player.maxRegenDelay;
        }

        if (tick >= ChargeTicks && weapon.SpendEnergy()) Fire(player);
    }

    private sealed class Gather(Dust dust, float radius, float angle)
    {
        internal readonly Dust Dust = dust;
        internal readonly float Initial = radius, Angle = angle;
        internal float Distance = radius, Speed = 1.5f;
        internal int Linger;
    }
    private readonly List<Gather> _particles = new();

    private void ChargeParticles(Player player, int tick)
    {
        var muzzle = Projectile.Center + Projectile.velocity * 64;
        if (tick is >= 21 and <= 85 && Main.rand.NextBool(4))
        {
            float angle = Main.rand.NextFloat(TwoPi), radius = 112 + Main.rand.NextFloat(-12, 12);
            int index = Dust.NewDust(muzzle, 0, 0, DustID.FireworksRGB);
            if (index < Main.maxDust)
            {
                Dust dust = Main.dust[index];
                dust.noGravity = true;
                dust.velocity = Vector2.Zero;
                var particle = new Gather(dust, radius, angle);
                dust.customData = particle;
                _particles.Add(particle);
            }
        }
        // Follow the rotating muzzle without scanning unrelated dust or touching recycled slots.
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var state = _particles[i];
            var dust = state.Dust;
            if (!dust.active || !ReferenceEquals(dust.customData, state)) { _particles.RemoveAt(i); continue; }
            if (tick >= 106) { dust.active = false; _particles.RemoveAt(i); continue; }
            state.Speed += .08f + .14f;
            if (state.Distance > 0)
            {
                state.Distance -= state.Speed;
                if (state.Distance <= 0) { state.Distance = Main.rand.NextFloat(0, 5); state.Speed = 0; }
            }
            else
            {
                dust.scale *= .95f;
                if (++state.Linger >= 10) { dust.active = false; _particles.RemoveAt(i); continue; }
            }
            dust.alpha = 0;
            dust.color = Color.Lerp(new Color(87, 225, 255), new Color(220, 180, 255),
                Clamp((state.Initial - state.Distance) / 20f, 0, 1));
            Lighting.AddLight(dust.position, .8f, .6f, 1f);
            var axis = (state.Angle + Projectile.rotation).ToRotationVector2();
            dust.position = muzzle + axis * state.Distance;
            dust.velocity = -axis * state.Speed;
        }
        if (tick is >= 16 and <= 91)
        {
            var pos = player.Center - new Vector2(4) - (Projectile.rotation - .3f * player.direction).ToRotationVector2() * 28;
            var vel = (Projectile.rotation - PiOver2).ToRotationVector2() * -20;
            Dust flame = Dust.NewDustDirect(pos, 1, 1, DustID.Torch, vel.X, vel.Y, 255, Color.White, .8f);
            if (flame.alpha > 0) flame.alpha -= 5;
            flame.scale *= .8f;
        }
    }

    private void Fire(Player player)
    {
        _fired = true;
        var item = player.HeldItem;
        int damage = player.GetWeaponDamage(item) * ExMultiplier;
        int floor = (int)player.GetTotalDamage(item.DamageType).ApplyTo(item.damage) * 2;
        Vector2 aim = Projectile.velocity;
        Vector2 offsetAim = aim.RotatedBy(-.05 * Math.Sign(aim.X)).SafeNormalize(Vector2.Zero);
        var source = player.GetSource_ItemUse(item);
        var muzzle = Projectile.Center + offsetAim * 112;
        // The charge lock above holds the timers at two. Start recoil at its neutral frame.
        player.itemTime = player.itemAnimation = 60;
        int Spawn(Vector2 center, Vector2 velocity, int type, int amount, float knockback, float ai0 = 0, float ai1 = 0)
        {
            int id = Projectile.NewProjectile(source, center, velocity, type, amount, knockback, player.whoAmI, ai0, ai1);
            // A freed lower slot has already been updated this tick. Start all EX layers together.
            if (id < Projectile.whoAmI)
            {
                Main.projectile[id].AI();
                Main.projectile[id].timeLeft--;
            }
            return id;
        }
        Spawn(Projectile.Center, aim, ProjectileType<ArisuRailRecoil>(), 0, 0, 60, 1);
        Spawn(muzzle, aim, ProjectileType<ArisuRailFlash>(), 0, 0, 1);
        int beam = Spawn(Projectile.Center - offsetAim * 12, aim * 30,
            ProjectileType<ArisuRailBeam>(), damage, item.knockBack, floor);
        Spawn(muzzle, aim, ProjectileType<ArisuRailFlash>(), 0, 0, 1, 1);
        if (beam < Main.maxProjectiles)
            for (int front = 0; front < 2; front++)
                Spawn(Projectile.Center, Vector2.Zero, ProjectileType<ArisuRailSmoke>(), 0, 0,
                    Main.projectile[beam].identity, front);
        Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && !_fired && Projectile.frameCounter < ChargeTicks &&
            SoundEngine.TryGetActiveSound(_voice, out var voice))
            voice.Stop();
    }

    public override void Unload() => ArisuRailVisuals.Unload();

    public override bool PreDraw(ref Color lightColor)
    {
        int frame = Math.Min(59, Projectile.frameCounter / 2);
        ArisuRailVisuals.DrawGun(Projectile, "HeldCharge", "GlowCharge", 60, frame, lightColor);
        return false;
    }
}

public sealed class ArisuRailRecoil : ModProjectile
{
    private bool Ex => Projectile.ai[1] > 0;
    public override string Texture => ArisuRailVisuals.Art + "HeldNormal";
    public override bool ShouldUpdatePosition() => false;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 60;
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || player.HeldItem.ModItem is not ArisuWeapon)
        {
            Projectile.Kill();
            return;
        }
        if (Projectile.frameCounter == 0)
        {
            Projectile.timeLeft = Math.Max(1, (int)Projectile.ai[0]);
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.Zero) * .5f;
        }
        Projectile.frameCounter++;
        Projectile.Center = player.RotatedRelativePoint(player.MountedCenter, true);

        float progress = Ex ? (player.itemAnimationMax > 0 ? 1 - player.itemAnimation / (float)player.itemAnimationMax : 0)
            : 1 - Projectile.timeLeft / Math.Max(1f, Projectile.ai[0]);
        float time = Ex ? progress : Clamp(progress / .65f, 0, 1);
        float kick = Ex ? .05f : .03f;
        float strength = time < kick ? time / kick : MathF.Pow(1 - (time - kick) / (1 - kick), Ex ? 4 : 2);
        Projectile.rotation = Projectile.velocity.ToRotation() - strength * (Ex ? .1f : .28f) * player.direction;
        Projectile.frame = Ex ? Projectile.frameCounter / 2 % 30 : Math.Clamp((int)(progress * 30), 0, 29);

        if (Ex && Projectile.timeLeft == 59 && Projectile.owner == Main.myPlayer)
            ArisuRailStorage.Spawn(Projectile.GetSource_FromThis(), player, Projectile.velocity, 3);
        if (Ex && Projectile.timeLeft == 51) ArisuRailVisuals.Play("ExShot", Projectile.Center, 1.3f, .1f);
        if ((Ex ? Projectile.timeLeft == 46 : progress >= 16f / 60) && Projectile.localAI[0] == 0)
        {
            Projectile.localAI[0] = 1;
            ArisuRailVisuals.Play("Recoil", Projectile.Center, Ex ? .2f : .5f);
        }
        if ((Ex || progress >= 2f / 60) && Projectile.localAI[1] == 0)
        {
            Projectile.localAI[1] = 1;
            ArisuRailVisuals.Punch(Projectile, new Vector2(player.direction, 0), Ex ? 36 : 3, Ex ? .4f : 1, Ex ? 50 : 35);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.frameCounter == 0) Projectile.rotation = Projectile.velocity.ToRotation();
        ArisuRailVisuals.DrawGun(Projectile, Ex ? "HeldEx" : "HeldNormal",
            Ex ? "GlowEx" : Projectile.ai[2] > 0 ? "GlowNormalPowered" : "GlowNormal", 30, Projectile.frame, lightColor);
        return false;
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class ArisuRailShake : ModSystem
{
    private static float _strength;
    private Vector2 _current, _target;
    private int _remaining;
    internal static void Raise(float strength) => _strength = Math.Max(_strength, strength);
    public override void OnWorldUnload()
    {
        _current = _target = Vector2.Zero;
        _strength = _remaining = 0;
    }
    public override void ModifyScreenPosition()
    {
        if (_strength <= 0) { _current = _target = Vector2.Zero; _remaining = 0; return; }
        if (_remaining == 0) { _target = Main.rand.NextVector2Circular(_strength, _strength); _remaining = 3; }
        _remaining--;
        _current = Vector2.Lerp(_current, _target, .6f);
        Main.screenPosition += _current * (KivotosClientConfig.Instance?.ScreenShakeStrength ?? 1);
        _strength = Math.Max(0, _strength - .5f);
    }
}
