using Terraria;
using Terraria.ModLoader;

namespace KivotosMod.Content.Items.Weapons.Ranged.StudentWeapons.Millennium;

// Tile use precedes ItemCheck. NPC chat and portable containers also read their own
// right-click edges later in the frame. Consume only the press reserved by this gun.
public sealed class ArisuRailInput : ModPlayer
{
    private ArisuWeapon _pressed;
    private bool _pending;

    public override void SetControls()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        var weapon = Player.HeldItem.ModItem as ArisuWeapon;
        if (!Main.mouseRight || weapon == null || Player.dead || Player.ghost || Main.gameMenu)
        {
            _pressed = null;
            _pending = false;
            return;
        }
        if (!ReferenceEquals(_pressed, weapon))
        {
            _pressed = null;
            _pending = false;
            if (weapon.Energy != ArisuWeapon.FullEnergy || !Player.controlUseTile || !Main.mouseRightRelease ||
                Player.mouseInterface || Main.blockInput || Main.drawingPlayerChat || Main.mapFullscreen ||
                Main.gamePaused || Player.selectedItem == 58 || Player.noItems || Player.CCed) return;
            _pressed = weapon;
            _pending = true;
        }

        // Keep the same physical press consumed until release, even after the shot spends both charges.
        Player.controlUseTile = false;
        Main.npcChatRelease = false;
        Main.mouseRightRelease = false;
    }

    public override bool PreItemCheck()
    {
        if (!_pending || Player.whoAmI != Main.myPlayer || !Main.mouseRight ||
            !ReferenceEquals(_pressed, Player.HeldItem.ModItem)) return true;
        if (Player.mouseInterface || Main.blockInput || Main.drawingPlayerChat || Main.mapFullscreen ||
            Player.noItems || Player.CCed || _pressed.Energy != ArisuWeapon.FullEnergy)
        {
            _pending = false;
            return true;
        }
        if (Player.itemAnimation == 0 && Player.itemTime == 0 && Player.reuseDelay == 0)
        {
            _pending = false;
            Player.altFunctionUse = 1;
            Player.controlUseItem = Player.releaseUseItem = true;
        }
        return true;
    }
}
