using System;
using System.IO;
using KivotosMod.Cores.PixelatedRender;
using KivotosMod.Content.Skills.BlackHole;
using KivotosMod.Globals.Database.Enums;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace KivotosMod.Content.MeteorRain;

public sealed class MeteorRainStaff : ModItem
{
    private float spawnCredit = 1f;
    private float lane;
    internal static int PreviewTicks;
    public override string Texture => "Terraria/Images/Item_" + ItemID.AmethystStaff;
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults()
    {
        Item.width = Item.height = 40;
        Item.damage = 1000;
        Item.crit = 0; // The player's standard 4% already supplies the requested base crit chance.
        Item.mana = 0;
        Item.DamageType = DamageClass.Magic;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useTime = Item.useAnimation = 12;
        Item.channel = true;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Pink;
        Item.shoot = ModContent.ProjectileType<RainStar>();
        Item.shootSpeed = 1f;
    }
    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player) => player.altFunctionUse != 2 && !MeteorPanel.BlocksMouse;
    public override bool Shoot(Player player, Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,
        Vector2 position, Vector2 velocity, int type, int damage, float knockback) => false;

    public override void HoldItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return;
        bool preview = PreviewTicks > 0;
        if (preview) PreviewTicks--;
        if ((!preview && (!player.channel || player.altFunctionUse == 2 || MeteorPanel.BlocksMouse))
            || player.noItems || player.CCed || player.dead || Main.gameMenu)
        {
            spawnCredit = 1f;
            return;
        }
        if (!preview) player.itemTime = player.itemAnimation = 2;
        spawnCredit += MeteorPanel.Values[1] / 60f;
        while (spawnCredit >= 1f) { spawnCredit--; SpawnMeteor(player); }
    }

    private void SpawnMeteor(Player player)
    {
        var v = MeteorPanel.Values;
        SpawnRain(player.GetSource_ItemUse(Item), player.whoAmI, Main.screenPosition + Main.ScreenSize.ToVector2() * .5f,
            Main.ScreenSize.ToVector2() * .5f, Main.GameViewMatrix.Zoom, ref lane, player.GetWeaponDamage(Item),
            player.GetWeaponCrit(Item), v[0], v[2], v[3], v[4], v[5]);
    }

    // The server and spectators roll the same launches. Only the server or
    // single player turns EX launches into damaging projectiles.
    internal readonly record struct Launch(Vector2 Start, Vector2 Velocity, float Scale, float Phase, float Trail, float Radius);
    internal static Launch Roll(UnifiedRandom random, Vector2 center, Vector2 halfScreen, Vector2 zoom,
        ref float lane, int angle = MeteorPanel.Angle, int speed = MeteorPanel.Speed,
        int radius = MeteorPanel.Radius, int size = MeteorPanel.Size)
    {
        lane = (lane + .61803398875f) % 1f;
        Vector2 direction = Vector2.UnitY.RotatedBy(MathHelper.ToRadians(angle));
        float position = Math.Clamp(lane + random.NextFloat(-.025f, .025f), .001f, .999f);
        Vector2 entry = MeteorRainMath.EntryOffset(direction, halfScreen / zoom, position);
        float randomScale = random.NextFloat(.6f, 1.4f);
        float visualScale = randomScale * size * .01f;
        Vector2 start = center + entry - direction * (165f * visualScale);
        Vector2 velocity = MeteorRainMath.Velocity(direction, zoom, speed, RainStar.Steps);
        return new(start, velocity, visualScale, random.NextFloat(180f), random.NextFloat(180f), radius * 16f * randomScale);
    }

    internal static void SpawnRain(Terraria.DataStructures.IEntitySource source, int owner, Vector2 center,
        Vector2 halfScreen, Vector2 zoom, ref float lane, int damage, int crit, int angle = MeteorPanel.Angle,
        int speed = MeteorPanel.Speed, int radius = MeteorPanel.Radius, int size = MeteorPanel.Size, int burst = MeteorPanel.Burst,
        UnifiedRandom finale = null, int height = 42)
    {
        var shot = Roll(finale ?? Main.rand, center, halfScreen, zoom, ref lane, angle, speed, radius, size);
        Projectile meteor = Projectile.NewProjectileDirect(source, shot.Start, shot.Velocity,
            ModContent.ProjectileType<RainStar>(), damage, 0f, owner, shot.Scale, shot.Phase, shot.Radius);
        if (meteor?.ModProjectile is RainStar star)
        {
            if (finale != null) star.SetFinaleOrigin(center, height);
            meteor.CritChance = crit;
            star.TrailStartTicks = shot.Trail;
            star.ExplosionVisualScale = burst * .01f;
            meteor.netUpdate = true;
        }
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.FallenStar, 5).Register();
}

public sealed class RainStar : ModProjectile, IPixelatedRenderer
{
    public KivotosDrawLayer LayerToRenderTo => KivotosDrawLayer.BeforeDusts;
    public const int Steps = 5;
    internal const float FlightTicks = 420f;
    internal const int FadeTicks = 60;
    private const int EndStep = FadeTicks * Steps;
    private float age;
    // Count substeps exactly. Both a tile hit and the seven-second timeout enter this state once.
    private int impactStep = -1;
    private float heading;
    private float trailDustCredit;
    private bool emittedBurst;
    internal float TrailStartTicks;
    internal float ExplosionVisualScale = 1f;
    private Vector2? _finaleOrigin;
    internal bool IsFinale => _finaleOrigin.HasValue;
    private MikaStarFlight _flight;
    internal void MoveHorizon(float dy) => _flight.MoveHorizon(dy);
    internal void SetFinaleOrigin(Vector2 center, int height)
    {
        _finaleOrigin = center;
        _flight = new(center, height, Main.rand.Next(19));
        Projectile.tileCollide = false;
    }
    // Other viewers render a local shower from the shared movie clock.
    private bool Visible => !_finaleOrigin.HasValue || (MikaExDomain.State.Final &&
        Main.myPlayer == MikaExDomain.Owner && MikaExDomain.State.MovieTick < MikaExDomain.State.Movie.RainEnd);
    private float TrailAge => age + TrailStartTicks;
    private float Size => Math.Max(.05f, Projectile.ai[0]);
    private float DrawScale => MeteorRainMath.AtlasScale * Size;
    internal float BurstAge => impactStep < 0 ? -MeteorImpact.ExposureTicks : impactStep / (float)Steps;
    public override string Texture => "KivotosMod/Assets/MeteorRain/Star";
    public override string LocalizationCategory => "Projs";
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.extraUpdates = Steps - 1;
        Projectile.timeLeft = (int)FlightTicks * Steps + EndStep + Steps;
        Projectile.penetrate = -1;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
    }
    // The separate, radius-sized blast supplies broad-phase and circular damage.
    public override bool? CanDamage() => false;
    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        width = height = Math.Clamp((int)(48f * Size), 12, 160);
        fallThrough = false;
        return true;
    }
    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Impact(oldVelocity);
        return false;
    }
    private void Impact(Vector2 incoming)
    {
        if (impactStep >= 0) return;
        heading = incoming.ToRotation() - MathHelper.PiOver2;
        impactStep = 0;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = EndStep + 1;
        SpawnBlast();
        Projectile.netUpdate = true;
    }
    private bool TouchesEnemy()
    {
        // Substeps are at most a fraction of a star wide at the normal in-game zoom.
        float radius = Math.Clamp(24f * Size, 6f, 80f);
        foreach (NPC npc in Main.ActiveNPCs)
            if (!npc.friendly && !npc.townNPC && npc.life > 0 && !npc.dontTakeDamage &&
                !npc.immortal && MeteorRainMath.CircleIntersects(Projectile.Center, radius, npc.Hitbox))
                return true;
        return false;
    }
    private void SpawnBlast()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile blast = Projectile.NewProjectileDirect(Projectile.GetSource_FromAI(), Projectile.Center,
            Vector2.Zero, ModContent.ProjectileType<RainStarBlast>(), Projectile.damage, Projectile.knockBack,
            Projectile.owner, Projectile.ai[2]);
        blast.CritChance = Projectile.CritChance;
        Projectile.netUpdate = true;
    }
    public override void AI()
    {
        age += 1f / Steps;
        if (impactStep < 0)
        {
            heading = Projectile.velocity.ToRotation() - MathHelper.PiOver2;
            if (TrailAge >= FlightTicks || (Projectile.owner == Main.myPlayer && (TouchesEnemy() ||
                _finaleOrigin.HasValue && _flight.Impact(Projectile.Center, Projectile.velocity, Math.Clamp((int)(48f * Size), 12, 160), Steps))))
                Impact(Projectile.velocity);
        }
        else
        {
            impactStep++;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            if (impactStep >= EndStep) { Projectile.Kill(); return; }
        }
        // Terraria decrements numUpdates before each AI call, so -1 is the last substep.
        if (Main.dedServ || Projectile.numUpdates != -1 || !Visible) return;
        Emit(Projectile.Center, Projectile.velocity, age, BurstAge, DrawScale, ExplosionVisualScale, ref trailDustCredit, ref emittedBurst);
    }

    internal static void Emit(Vector2 center, Vector2 velocity, float age, float t, float scale, float burst,
        ref float dustCredit, ref bool emitted)
    {
        PixelatedRenderManager.BeginDrawProj = true;
        if (t < 0)
        {
            MeteorParticleEmitter.Trail(center, velocity * Steps, age, scale, ref dustCredit, MeteorRainAssets.EmitGlint);
            return;
        }
        MeteorRainAssets.TrackImpact(center, t, scale * burst / MeteorImpact.ReferenceScale, scale);
        if (emitted) return;
        emitted = true;
        if (t >= 2f) return; // Joining a world should not replay an old burst.
        SoundEngine.PlaySound(SoundID.Item10 with { Volume = .55f, Pitch = .12f, MaxInstances = 5 }, center);
        MeteorParticleEmitter.Burst(center, scale * burst, MeteorRainAssets.EmitGlint);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(age); writer.Write(impactStep); writer.Write(heading); writer.Write(ExplosionVisualScale);
        writer.Write(TrailStartTicks);
        writer.Write(_finaleOrigin.HasValue);
        if (_finaleOrigin is Vector2 center) { writer.Write(center.X); writer.Write(center.Y); _flight.Write(writer); }
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        float nextAge = reader.ReadSingle();
        int nextStep = Math.Clamp(reader.ReadInt32(), -1, EndStep);
        float nextHeading = reader.ReadSingle();
        ExplosionVisualScale = reader.ReadSingle();
        TrailStartTicks = reader.ReadSingle();
        _finaleOrigin = reader.ReadBoolean() ? new Vector2(reader.ReadSingle(), reader.ReadSingle()) : null;
        if (_finaleOrigin.HasValue) { _flight.Read(reader); Projectile.tileCollide = false; }
        if (nextStep >= impactStep)
        {
            age = nextAge;
            impactStep = nextStep;
            heading = nextHeading;
        }
        if (impactStep >= 0)
        {
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.timeLeft = EndStep - impactStep + 1;
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        PixelatedRenderManager.BeginDrawProj = true;
        return false;
    }
    public void RenderPixelated(SpriteBatch batch)
    {
        if (Visible) DrawEffect(batch, Projectile.Center, DrawScale, heading, age, TrailStartTicks,
            Projectile.ai[1], BurstAge, ExplosionVisualScale);
    }

    internal static void DrawEffect(SpriteBatch batch, Vector2 center, float scale, float heading, float age,
        float trail, float phaseOffset, float t, float burst)
    {
        if (!MeteorRainAssets.Ready || t >= MeteorImpact.SparkTicks) return;
        Vector2 position = center - Main.screenPosition;
        bool exploding = t >= 0;
        int trailFrame = (int)((age + trail) * .5f);
        int phase = (int)((phaseOffset + age * .5f) % 180f);
        float blink = .5f + .5f * MathF.Cos(age * MathHelper.TwoPi / 60f);
        float starHeading = heading + MathHelper.ToRadians(48.5515f);
        // Interpolate the quarter-resolution glow before the mod's final pixelation pass.
        batch.End();
        try
        {
            if (exploding && t < 30f) MeteorRainAssets.DrawMaskedTrail(batch, position, heading, scale, trailFrame, t);
            MeteorRainAssets.BeginLight(batch);
            try
            {
                if (!exploding) MeteorRainAssets.Trail.Draw(batch, trailFrame, position, Color.White * MeteorRainAssets.Brightness, heading, scale);
                if (t < 10.5f) MeteorRainAssets.DrawStar(batch, position, starHeading, scale, phase, blink, t);
                if (exploding) MeteorRainAssets.DrawSparks(batch, position, heading, scale * burst / MeteorImpact.ReferenceScale, t);
            }
            finally { batch.End(); }
        }
        finally
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer);
        }
    }
}

public sealed class RainStarBlast : ModProjectile
{
    public override string Texture => "KivotosMod/Assets/MeteorRain/Star";
    public override string LocalizationCategory => "Projs";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.timeLeft = 3;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override void AI()
    {
        int diameter = Math.Max(2, (int)MathF.Ceiling(Projectile.ai[0] * 2f));
        if (Projectile.width != diameter) Projectile.Resize(diameter, diameter);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        MeteorRainMath.CircleIntersects(Projectile.Center, Projectile.ai[0], targetHitbox);
    public override bool PreDraw(ref Color lightColor) => false;
}
