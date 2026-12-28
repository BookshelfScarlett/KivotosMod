using KivotosMod.Content.Items.Tools;
using KivotosMod.Globals.Classes;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Tablet;

public static class TabletWeaponReset
{
    public static bool TryReset(Player player, int slot, int expectedType, int expectedLevel, out string message)
    {
        message = "Weapon.ResetFail";
        if (Main.netMode == NetmodeID.MultiplayerClient || player == null || !player.active || player.dead
            || slot < 0 || slot >= 10 || !player.HasItem(ModContent.ItemType<WeaponLevelResetter>())) return false;
        Item item = player.inventory[slot];
        if (item.type != expectedType || item.ModItem is not StudentWeaponClass) return false;
        var data = item.GetGlobalItem<TabletWeaponLevel>();
        if (data.Level != expectedLevel) return false;
        if (data.Level == 1)
        {
            message = "Weapon.MinFail";
            return false;
        }
        data.Level = 1;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, slot);
        message = "Weapon.Reset";
        return true;
    }

    public static void Request(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return;
        int slot = player.selectedItem;
        if (slot < 0 || slot >= 10 || player.inventory[slot].ModItem is not StudentWeaponClass)
        {
            Main.NewText(KText.Get("Weapon.ResetHint"));
            return;
        }
        Item item = player.inventory[slot];
        int level = item.GetGlobalItem<TabletWeaponLevel>().Level;
        if (Main.netMode == NetmodeID.MultiplayerClient) TabletNet.SendResetRequest(slot, item.type, level);
        else
        {
            TryReset(player, slot, item.type, level, out string message);
            Main.NewText(KText.WeaponResult(message, item.type, item.GetGlobalItem<TabletWeaponLevel>().Level));
        }
    }
}
