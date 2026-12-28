using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace KivotosMod.Content.Items.Vanity.StudentOutfitPack;

// Match the existing student outfits: native equipment draws the body, head and legs;
// only separately supplied hair and halos need an extra layer.
public sealed class StudentOutfitPlayer : ModPlayer
{
    internal static bool FullSetVisible(Player player)
        => StudentOutfitHead.VisibleHead(player) != null
        && EquipLoader.GetEquipTexture(EquipType.Body, player.body)?.Item is StudentOutfitBody
        && EquipLoader.GetEquipTexture(EquipType.Legs, player.legs)?.Item is StudentOutfitBoots;

    public override void HideDrawLayers(PlayerDrawSet info)
    {
        if (!FullSetVisible(info.drawPlayer))
            return;

        PlayerDrawLayers.HairBack.Hide();
        PlayerDrawLayers.BackAcc.Hide();
        PlayerDrawLayers.Backpacks.Hide();
        PlayerDrawLayers.BalloonAcc.Hide();
        PlayerDrawLayers.FaceAcc.Hide();
        PlayerDrawLayers.FrontAccBack.Hide();
        PlayerDrawLayers.FrontAccFront.Hide();
        PlayerDrawLayers.HandOnAcc.Hide();
        PlayerDrawLayers.NeckAcc.Hide();
        PlayerDrawLayers.OffhandAcc.Hide();
        PlayerDrawLayers.Shield.Hide();
        PlayerDrawLayers.SolarShield.Hide();
        PlayerDrawLayers.Tails.Hide();
        PlayerDrawLayers.WaistAcc.Hide();
        PlayerDrawLayers.JimsCloak.Hide();
        PlayerDrawLayers.LeinforsHairShampoo.Hide();
        PlayerDrawLayers.Magiluminescence.Hide();
        PlayerDrawLayers.SkinLongCoat.Hide();
        PlayerDrawLayers.ArmorLongCoat.Hide();
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class StudentOutfitBackHairLayer : PlayerDrawLayer
{
    private static readonly Dictionary<string, Asset<Texture2D>> Textures = new();

    public override bool IsHeadLayer => true;
    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Wings, PlayerDrawLayers.BackAcc);
    public override void Unload() => Textures.Clear();

    public override bool GetDefaultVisibility(PlayerDrawSet info)
        => !info.drawPlayer.dead && !info.drawPlayer.ghost && !info.drawPlayer.invis
        && StudentOutfitHead.VisibleHead(info.drawPlayer)?.BackHairTexture != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        string path = StudentOutfitHead.VisibleHead(info.drawPlayer)?.BackHairTexture;
        if (path == null)
            return;
        Textures.TryGetValue(path, out Asset<Texture2D> texture);
        StudentSpriteDraw.Strip(ref info, ref texture, path, head: true);
        Textures[path] = texture;
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class StudentOutfitHaloLayer : PlayerDrawLayer
{
    private static readonly Dictionary<string, Asset<Texture2D>> Textures = new();

    public override bool IsHeadLayer => true;
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);
    public override void Unload() => Textures.Clear();

    public override bool GetDefaultVisibility(PlayerDrawSet info)
        => !info.drawPlayer.dead && !info.drawPlayer.ghost && !info.drawPlayer.invis
        && StudentOutfitHead.VisibleHead(info.drawPlayer)?.HaloTexture != null;

    protected override void Draw(ref PlayerDrawSet info)
    {
        StudentOutfitHead head = StudentOutfitHead.VisibleHead(info.drawPlayer);
        if (head?.HaloTexture == null)
            return;
        Textures.TryGetValue(head.HaloTexture, out Asset<Texture2D> texture);
        StudentSpriteDraw.Halo(ref info, ref texture, head.HaloTexture, head.HeadTop, head.HaloBottom);
        Textures[head.HaloTexture] = texture;
    }
}
