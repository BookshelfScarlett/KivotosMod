using KivotosMod.Cores.PixelatedRender;
using KivotosMod.Content.MeteorRain;
using KivotosMod.Globals.Database.Enums;
using KivotosMod.Globals.Methods;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using System.IO;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed class MikaFallingStar : ModProjectile, IPixelatedRenderer
{
    public KivotosDrawLayer LayerToRenderTo => KivotosDrawLayer.BeforeDusts;
    public override string Texture => "KivotosMod/Assets/Skills/MikaDomain/T40";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 13;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 22;
        Projectile.timeLeft = 270;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }

    private MikaStarFlight _flight;
    internal void MoveHorizon(float dy) => _flight.MoveHorizon(dy);
    private float Size => MathHelper.Clamp(Projectile.ai[2], 1, 2.5f);
    public override void OnSpawn(IEntitySource source)
    {
        int side = (int)System.MathF.Round(22 * Size);
        Projectile.Resize(side, side);
        if (Main.netMode != NetmodeID.MultiplayerClient && (uint)Projectile.ai[0] < Main.maxPlayers)
        {
            var owner = Main.player[(int)Projectile.ai[0]];
            _flight = new(owner.Center, owner.height, Main.rand.Next(19));
        }
    }
    public override void SendExtraAI(BinaryWriter writer) => _flight.Write(writer);
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _flight.Read(reader);
        int side = (int)System.MathF.Round(22 * Size);
        if (Projectile.width != side) Projectile.Resize(side, side);
    }
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.rotation += .17f;
        if (!Main.dedServ) PixelatedRenderManager.BeginDrawProj = true;
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.CountsAsACritter || !MikaExDomain.CanStrike(npc) || !Projectile.Hitbox.Intersects(npc.Hitbox))
                continue;
            Projectile.Kill();
            return;
        }
        if (_flight.Impact(Projectile.Center, Projectile.velocity, Projectile.width, 1)) Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (timeLeft <= 0) return;
        int owner = (int)Projectile.ai[0];
        if (Main.netMode != NetmodeID.MultiplayerClient && owner >= 0 && owner < Main.maxPlayers && Main.player[owner].active)
            MikaExDomain.StrikeArea(Main.player[owner], Projectile.Center, 5 * 16f * Size, (int)Projectile.ai[1]);
        if (Main.dedServ) return;
        SoundEngine.PlaySound(SoundID.Item10, Projectile.Center);
        for (int i = 0; i < 24; i++)
            MeteorRainAssets.EmitGlint(Projectile.Center, Main.rand.NextVector2CircularEdge(7, 7) * Size, 1.4f * Size);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        PixelatedRenderManager.BeginDrawProj = true;
        return false;
    }

    public void RenderPixelated(SpriteBatch batch)
    {
        var texture = ModContent.Request<Texture2D>(Texture).Value;
        Vector2 origin = texture.Size() * .5f;
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            float strength = 1 - (i + 1f) / (Projectile.oldPos.Length + 1);
            Vector2 pos = Projectile.oldPos[i] + Projectile.Size / 2 - Main.screenPosition;
            batch.FastDraw(texture, pos, new Color(190, 75, 220, 0) * strength,
                Projectile.rotation - .17f * i, origin, .18f * strength * Size, SpriteEffects.None);
        }
        batch.FastDraw(texture, Projectile.Center - Main.screenPosition,
            Color.White, Projectile.rotation, origin, .19f * Size, SpriteEffects.None);
    }
}
