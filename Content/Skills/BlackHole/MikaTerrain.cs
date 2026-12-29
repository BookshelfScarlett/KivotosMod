using System;
using System.Reflection;
using KivotosMod.Content.MeteorRain;
using KivotosMod.Globals.Configs;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed partial class MikaExDomain
{
    internal static bool Phased => Active && Terrain != MikaTerrainMode.KeepAll && (!State.Final || State.Protected);
    internal static Vector2 FieldCenter => State.Final ? FinalCenter : Main.player[Owner].Center;
    internal static bool Swallowed(int x, int y) => Phased && Within(FieldCenter, new Vector2(x * 16 + 8, y * 16 + 8), Radius);
    internal static bool HideTile(int x, int y) => Swallowed(x, y) && (Terrain != MikaTerrainMode.KeepPlatforms ||
        !WorldGen.InWorld(x,y) || !Main.tile[x,y].HasTile || !TileID.Sets.Platforms[Main.tile[x,y].TileType]);

    // Only the collision queries made on behalf of a phased actor get a different
    // view. Tile refs, liquid bytes, Main.tileSolid and NPC physics stay untouched.
    [ThreadStatic] private static bool _actor;
    private delegate bool ActiveRead(ref Tile tile);
    private delegate byte LiquidRead(ref Tile tile);
    private static bool Filtered(Tile tile, bool liquid = false)
    {
        if (!_actor) return false;
        if (!liquid && Terrain == MikaTerrainMode.KeepPlatforms && TileID.Sets.Platforms[tile.TileType]) return false;
        // Tile.GetHashCode returns the Tilemap's column-major TileId in tML 1.4.4.
        int index = tile.GetHashCode(), height = Main.tile.Height;
        return Swallowed(index / height, index % height);
    }
    private static bool ActiveTile(ref Tile tile) => tile.HasTile && !Filtered(tile);
    private static bool SolidTile(ref Tile tile) => tile.HasUnactuatedTile && !Filtered(tile);
    private static byte Liquid(ref Tile tile) => tile.LiquidAmount > 0 && Filtered(tile, true) ? (byte)0 : tile.LiquidAmount;
    private static void FilterCollision(ILContext il)
    {
        var c = new ILCursor(il);
        while (c.TryGotoNext(i => i.Operand is MethodReference m && m.DeclaringType.FullName == "Terraria.Tile" &&
            !m.HasParameters && m.Name is "active" or "nactive" or "get_HasTile" or "get_HasUnactuatedTile" or "get_liquid" or "get_LiquidAmount"))
        {
            string name = ((MethodReference)c.Next.Operand).Name;
            if (name is "get_liquid" or "get_LiquidAmount")
            {
                if (c.Next.Next.OpCode != OpCodes.Ldind_U1) { c.Index++; continue; }
                c.RemoveRange(2);
                c.EmitDelegate<LiquidRead>(Liquid);
            }
            else
            {
                c.Remove();
                c.EmitDelegate<ActiveRead>(name is "active" or "get_HasTile" ? ActiveTile : SolidTile);
            }
        }
    }
    private static void LoadTerrain()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        foreach (var method in typeof(Collision).GetMethods(flags))
            if (method.Name is "TileCollision" or "noSlopeCollision" or "AdvancedTileCollision" or "SlopeCollision" or
                "StepUp" or "StepDown" or "WalkDownSlope" or "SolidCollision" or "FindCollisionTile" or "HurtTiles" or
                "LavaCollision" or "DrownCollision" or "WaterCollision" or "WetCollision" or "StepConveyorBelt" or
                "StickyTiles" or "SwitchTiles" or "AnyCollision" or "CanHit" or "CanHitLine" or "SolidTiles")
                MonoModHooks.Modify(method, FilterCollision);
        IL_Player.GetHurtTile += FilterCollision;
        IL_Player.FindPulley += FilterCollision;
        IL_Player.CheckCrackedBrickBreak += FilterCollision;
        IL_Projectile.AI_007_GrapplingHooks += FilterCollision;
        IL_Projectile.AI_007_GrapplingHooks_CanTileBeLatchedOnTo += FilterCollision;
        On_WorldGen.IsRope += (orig,x,y) => (!_actor || !HideTile(x,y)) && orig(x,y);
        // DoorOpeningHelper's second parameter is a private struct. Read only
        // the public tile coordinates, keeping the original signature intact.
        IL_DoorOpeningHelper.TryAutoOpeningDoor += il =>
        {
            var c = new ILCursor(il);
            var start = c.Next;
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<Point, bool>>(tile => HideTile(tile.X,tile.Y));
            c.Emit(OpCodes.Brfalse, start);
            c.Emit(OpCodes.Ret);
        };
        // CanUseItem runs at the start of a swing. Check the actual target too
        // if the cursor crosses the rim or the field opens during that swing.
        On_Player.ItemCheck_UseMiningTools += (orig,p,item) => { if (!HiddenTarget()) orig(p,item); };
        On_Player.ItemCheck_UseBuckets += (orig,p,item) => { if (!HiddenTarget()) orig(p,item); };
        On_Player.ItemCheck_UseWiringTools += (orig,p,item) => { if (!HiddenTarget()) orig(p,item); };
        On_Player.PickTile += (orig,p,x,y,power) => { if (!HideTile(x,y)) orig(p,x,y,power); };
        IL_Player.PlaceThing += il =>
        {
            var c = new ILCursor(il);
            var resume = c.DefineLabel();
            c.EmitDelegate<Func<bool>>(HiddenTarget);
            c.Emit(OpCodes.Brfalse, resume);
            c.Emit(OpCodes.Ret);
            c.MarkLabel(resume);
        };
        On_Player.ApplyTouchDamage += (orig, p, type, x, y) => { if (!Swallowed(x, y)) orig(p, type, x, y); };
        On_Player.TileInteractionsCheck += (orig, p, x, y) => { if (!HideTile(x,y)) orig(p,x,y); };
        On_Player.TileInteractionsCheckLongDistance += (orig, p, x, y) => { if (!HideTile(x,y)) orig(p,x,y); };
        On_Player.TileInteractionsUse += (orig, p, x, y) => { if (!HideTile(x,y)) orig(p,x,y); };
        On_Player.TryInteractingWithMinecartTrackInNearbyArea += (orig,p,x,y) => { if (!Swallowed(x,y)) orig(p,x,y); };
    }

    private static bool HiddenTarget() => HideTile(Player.tileTargetX, Player.tileTargetY);

    private static void RunPlayer(On_Player.orig_Update orig, Player p, int index)
    {
        bool previous = _actor;
        _actor = Phased && p.active && !p.dead && !p.ghost;
        try
        {
            if (_actor && Within(FieldCenter, p.Center, Radius))
            {
                if (p.chest >= 0 && Swallowed(p.chestX,p.chestY)) p.chest = -1;
                if (p.sign >= 0 && p.sign < Main.sign.Length && Main.sign[p.sign] is { } sign && Swallowed(sign.x,sign.y))
                {
                    p.sign = -1;
                    if (p.whoAmI == Main.myPlayer) Main.editSign = false;
                }
            }
            orig(p,index);
        }
        finally { _actor = previous; }
    }
    private static void RunProjectile(On_Projectile.orig_Update orig, Projectile p, int index)
    {
        bool previous = _actor;
        // EX meteors deliberately have their own, stricter, solid-tile rules.
        _actor = Phased && p.active && p.ModProjectile is not MikaFallingStar &&
            !(p.ModProjectile is RainStar rain && rain.IsFinale);
        try { orig(p,index); }
        finally { _actor = previous; }
    }
}

public sealed class MikaTerrainTools : GlobalItem
{
    public override bool CanUseItem(Item item, Player player)
    {
        if (player.whoAmI != Main.myPlayer || !MikaExDomain.HideTile(Player.tileTargetX, Player.tileTargetY)) return true;
        return item.pick == 0 && item.axe == 0 && item.hammer == 0 && item.createTile == -1 && item.createWall == -1 &&
            item.type is not (ItemID.EmptyBucket or ItemID.WaterBucket or ItemID.LavaBucket or ItemID.HoneyBucket or
                ItemID.BottomlessBucket or ItemID.BottomlessLavaBucket or ItemID.BottomlessHoneyBucket or ItemID.BottomlessShimmerBucket or
                ItemID.SuperAbsorbantSponge or ItemID.LavaAbsorbantSponge or ItemID.HoneyAbsorbantSponge or ItemID.UltraAbsorbantSponge);
    }
}
