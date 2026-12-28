using KivotosMod.Content.Items.Tools;
using KivotosMod.Globals.Classes;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Tablet;

public static class TabletWeaponBoost
{
    public static bool TryBoost(Player player, int slot, int expectedType, int expectedLevel, out string message)
    {
        message = "Weapon.BoostFail";
        if (Main.netMode == NetmodeID.MultiplayerClient || player == null || !player.active || player.dead
            || slot < 0 || slot >= 10 || !player.HasItem(ModContent.ItemType<WeaponLevelBooster>())) return false;
        Item item = player.inventory[slot];
        if (item.type != expectedType || item.ModItem is not StudentWeaponClass) return false;
        var data = item.GetGlobalItem<TabletWeaponLevel>();
        if (data.Level != expectedLevel) return false;
        if (data.Level >= 10)
        {
            message = "Weapon.MaxFail";
            return false;
        }
        // This explicit developer tool bypasses the normal boss/material/currency rules.
        data.Level++;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, slot);
        message = "Weapon.Upgraded";
        return true;
    }

    public static void Request(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return;
        int slot = player.selectedItem;
        if (slot < 0 || slot >= 10 || player.inventory[slot].ModItem is not StudentWeaponClass)
        {
            Main.NewText(KText.Get("Weapon.BoostHint"));
            return;
        }
        Item item = player.inventory[slot];
        int level = item.GetGlobalItem<TabletWeaponLevel>().Level;
        if (Main.netMode == NetmodeID.MultiplayerClient) TabletNet.SendBoostRequest(slot, item.type, level);
        else
        {
            TryBoost(player, slot, item.type, level, out string message);
            Main.NewText(KText.WeaponResult(message, item.type, item.GetGlobalItem<TabletWeaponLevel>().Level));
        }
    }
}
