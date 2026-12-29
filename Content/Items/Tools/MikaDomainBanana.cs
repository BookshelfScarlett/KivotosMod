using KivotosMod.Content.Skills.BlackHole;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Items.Tools;

public sealed class MikaDomainBanana : ModItem
{
    public override string LocalizationCategory => "Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 20;
        Item.rare = ItemRarityID.Purple;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player) => MikaExDomain.CanUseBanana(player);

    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && player.whoAmI == Main.myPlayer)
            player.GetModPlayer<MikaExPlayer>().UseBanana();
        return true;
    }
}
