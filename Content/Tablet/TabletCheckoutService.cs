using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using KivotosMod.Content.Tablet.Delivery;

namespace KivotosMod.Content.Tablet;

public static class TabletCheckoutService
{
    public const int MaxLines = 32;
    public const int MaxQuantityPerLine = 9999;
    // Leave room for the enclosing item sync packet and its other fields.
    private const int MaxPackageBytes = 32768;
    private const int MaxPackageStacks = 128;

    public static void RequestCheckout(IReadOnlyList<TabletCartLine> lines)
    {
        if (lines == null || lines.Count == 0)
        {
            TabletUiSystem.HandleCheckoutResult(false, "Shop.CartEmpty");
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            TabletNet.SendCheckoutRequest(lines);
            return;
        }

        bool success = TryCheckoutAndQueue(Main.LocalPlayer, lines, out string message);
        TabletUiSystem.HandleCheckoutResult(success, message);
    }

    public static bool TryCheckoutAndQueue(Player player, IReadOnlyList<TabletCartLine> lines, out string message)
    {
        message = "Shop.Failed";
        if (player == null || !player.active || player.dead)
        {
            message = "Shop.Unavailable";
            return false;
        }

        if (lines == null || lines.Count == 0 || lines.Count > MaxLines)
        {
            message = "Shop.Invalid";
            return false;
        }

        long totalCredits = 0;
        List<Item> contents = new();
        HashSet<int> seen = new();

        foreach (TabletCartLine line in lines)
        {
            if (!seen.Add(line.ItemType))
            {
                message = "Shop.Duplicate";
                return false;
            }

            if (line.Quantity < 1 || line.Quantity > MaxQuantityPerLine)
            {
                message = "Shop.Count";
                return false;
            }

            if (!TabletShopCatalog.TryGetByItemType(line.ItemType, out TabletShopProduct product))
            {
                message = "Shop.Removed";
                return false;
            }
            if (!product.Available)
            {
                message = "Shop.Locked";
                return false;
            }

            try
            {
                totalCredits = checked(totalCredits + (long)product.PriceCredits * line.Quantity);
            }
            catch (OverflowException)
            {
                message = "Shop.Limit";
                return false;
            }

            int totalStack;
            try
            {
                totalStack = checked(product.Stack * line.Quantity);
            }
            catch (OverflowException)
            {
                message = "Shop.TooMany";
                return false;
            }

            Item template = new();
            template.SetDefaults(product.ItemType);
            int maxStack = Math.Max(1, template.maxStack);
            if (totalStack <= 0 || (long)contents.Count + ((long)totalStack + maxStack - 1) / maxStack > MaxPackageStacks)
            {
                message = "Shop.Split";
                return false;
            }
            int remaining = totalStack;
            while (remaining > 0)
            {
                Item packed = template.Clone();
                packed.stack = Math.Min(maxStack, remaining);
                contents.Add(packed);
                remaining -= packed.stack;
            }
        }

        if (contents.Count == 0)
        {
            message = "Shop.NoDelivery";
            return false;
        }

        using (MemoryStream payload = new())
        using (BinaryWriter writer = new(payload))
        {
            writer.Write(contents.Count);
            foreach (Item item in contents)
            {
                ItemIO.Send(item, writer, true);
                if (payload.Length > MaxPackageBytes)
                {
                    message = "Shop.Split";
                    return false;
                }
            }
        }

        if (!TabletWallet.TrySpend(player, totalCredits))
        {
            message = "Shop.Poor";
            return false;
        }

        TabletDeliveryOrderSystem.Enqueue(player, contents);
        message = "Shop.Accepted";
        return true;
    }
}
