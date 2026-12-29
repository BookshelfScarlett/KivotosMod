using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace KivotosMod.Content.Items.Vanity.Hina;

[Autoload(Side = ModSide.Client)]
public sealed class HinaWingLayer : PlayerDrawLayer
{
    private static Asset<Texture2D> _wings, _flight;

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        => !drawInfo.drawPlayer.dead
           && !drawInfo.drawPlayer.ghost
           && HinaVanitySet.FullSetVisible(drawInfo.drawPlayer);

    public override Position GetDefaultPosition()
        => new Between(PlayerDrawLayers.Wings, PlayerDrawLayers.BackAcc);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        var state = player.GetModPlayer<HinaVanityPlayer>();
        bool flying = state.Flapping;
        var asset = flying
            ? (_flight ??= ModContent.Request<Texture2D>("KivotosMod/Content/Items/Vanity/Hina/HinaFlight", AssetRequestMode.ImmediateLoad))
            : (_wings ??= ModContent.Request<Texture2D>("KivotosMod/Content/Items/Vanity/Hina/HinaWings", AssetRequestMode.ImmediateLoad));
        Texture2D texture = asset.Value;
        int frameHeight = player.bodyFrame.Height;
        Rectangle source = new(0, flying ? state.FlightFrame * frameHeight : player.bodyFrame.Y, texture.Width, frameHeight);
        Vector2 position = new(
            (int)(drawInfo.Position.X - Main.screenPosition.X - player.bodyFrame.Width / 2f + player.width / 2f),
            (int)(drawInfo.Position.Y - Main.screenPosition.Y + player.height - player.bodyFrame.Height + 4f));
        position += player.bodyPosition + new Vector2(player.bodyFrame.Width / 2f, player.bodyFrame.Height / 2f);

        // Both pairs of wings are centered around column 29, despite different
        // amounts of empty space at the right of each sheet. Mirror the pivot once.
        const float backX = 29f;
        float originX = (drawInfo.playerEffect & SpriteEffects.FlipHorizontally) == 0 ? backX : texture.Width - backX;

        DrawData data = new(
            texture,
            position,
            source,
            drawInfo.colorArmorBody,
            player.bodyRotation,
            new Vector2(originX, frameHeight / 2f),
            1f,
            drawInfo.playerEffect,
            0f)
        {
            shader = drawInfo.cWings
        };

        drawInfo.DrawDataCache.Add(data);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class HinaDressHaloLayer : PlayerDrawLayer
{
    private static Asset<Texture2D> _halo, _glow;
    public override bool GetDefaultVisibility(PlayerDrawSet info)
        => !info.drawPlayer.dead && !info.drawPlayer.ghost && HinaVanitySet.HeadVisible(info.drawPlayer);
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);
    public override bool IsHeadLayer => true;

    protected override void Draw(ref PlayerDrawSet info)
    {
        Player player = info.drawPlayer;
        const string path = "KivotosMod/Content/Items/Vanity/Hina/HinaDressHalo";
        var texture = StudentSpriteDraw.LoadedTexture(ref _halo, path);
        var glow = StudentSpriteDraw.LoadedTexture(ref _glow, path + "Glow");
        // The 58x77 source canvas extends the native player frame 21 pixels upward.
        Vector2 origin = info.headVect + new Vector2(9, player.gravDir > 0 ? 21 : 0);
        Vector2 position = info.helmetOffset + new Vector2(
            (int)(info.Position.X - Main.screenPosition.X - player.bodyFrame.Width / 2f + player.width / 2f),
            (int)(info.Position.Y - Main.screenPosition.Y + player.height - player.bodyFrame.Height + 4f))
            + player.headPosition + info.headVect;
        info.DrawDataCache.Add(new DrawData(texture, position, null, info.colorArmorHead,
            player.headRotation, origin, 1f, info.playerEffect, 0f) { shader = info.cHead });
        // Only the supplied highlight pixels keep a brightness floor in darkness.
        Color lit = Color.Lerp(info.colorArmorHead, Color.White * (1f - info.shadow), .62f);
        info.DrawDataCache.Add(new DrawData(glow, position, null, lit,
            player.headRotation, origin, 1f, info.playerEffect, 0f) { shader = info.cHead });
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class HinaBodyBaseLayer : PlayerDrawLayer
{
    private static Asset<Texture2D> _torso;

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        => !drawInfo.drawPlayer.dead
           && !drawInfo.drawPlayer.ghost
           && HinaVanitySet.BodyVisible(drawInfo.drawPlayer);

    public override Position GetDefaultPosition()
        => new BeforeParent(PlayerDrawLayers.Torso);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;

        _torso ??= ModContent.Request<Texture2D>(
            "KivotosMod/Content/Items/Vanity/Hina/HinaTorso",
            AssetRequestMode.ImmediateLoad);

        Rectangle source = player.bodyFrame;
        Vector2 position = new(
            (int)(drawInfo.Position.X - Main.screenPosition.X - player.bodyFrame.Width / 2f + player.width / 2f),
            (int)(drawInfo.Position.Y - Main.screenPosition.Y + player.height - player.bodyFrame.Height + 4f));
        position += player.bodyPosition + new Vector2(player.bodyFrame.Width / 2f, player.bodyFrame.Height / 2f);

        DrawData data = new(
            _torso.Value,
            position,
            source,
            drawInfo.colorArmorBody,
            player.bodyRotation,
            drawInfo.bodyVect,
            1f,
            drawInfo.playerEffect,
            0f)
        {
            shader = drawInfo.cBody
        };

        drawInfo.DrawDataCache.Add(data);
    }
}
