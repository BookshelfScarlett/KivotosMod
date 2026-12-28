using System;
using System.Collections.Generic;
using Terraria;
using KivotosMod.Content.MeteorRain;
using Terraria.ID;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed partial class MikaExDomain
{
    private static Vector2 _entryCenter, _lastCenter;
    private static readonly Vector2?[] EntryPositions = new Vector2?[Main.maxPlayers];
    private static readonly bool[] WasInside = new bool[Main.maxPlayers];
    private static bool _returnPending;

    private static void ClearReturn()
    {
        _returnPending = false;
        Array.Clear(EntryPositions);
        Array.Clear(WasInside);
    }
    private static void CaptureEntry(Player caster)
    {
        ClearReturn();
        if (!Phased) return;
        _returnPending = true;
        _entryCenter = _lastCenter = caster.Center;
        foreach (Player p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && Within(_entryCenter, p.Center, Radius))
            {
                EntryPositions[p.whoAmI] = p.Center - _entryCenter;
                WasInside[p.whoAmI] = true;
            }
    }
    private static Vector2 Bound(Entity e, Vector2 center)
    {
        Vector2 edge = new Vector2(12 * 16) + e.Size / 2;
        return Vector2.Clamp(center, edge, new Vector2(Main.maxTilesX, Main.maxTilesY) * 16 - edge);
    }
    private static bool Safe(Player p, Vector2 center)
    {
        Vector2 topLeft = center - p.Size / 2;
        return !Collision.SolidCollision(topLeft, p.width, p.height) && !Collision.LavaCollision(topLeft,p.width,p.height) &&
            Collision.HurtTiles(topLeft,p.width,p.height,p).type < 0 &&
            (!Collision.WetCollision(topLeft,p.width,p.height) || !Collision.shimmer);
    }
    private static Vector2 SafeReturn(Player p, Vector2 destination)
    {
        destination = Bound(p, destination);
        if (Safe(p,destination)) return destination;
        // A late entrant's projected position can be in a solid wall. Prefer the
        // closest clear ring, checking above first, then the original safe anchor.
        for (int r = 1; r <= 48; r++)
            for (int k = -r; k <= r; k++)
                for (int side = 0; side < 4; side++)
                {
                    Vector2 offset = side switch { 0 => new(k,-r), 1 => new(k,r), 2 => new(-r,k), _ => new(r,k) };
                    Vector2 candidate = Bound(p, destination + offset * 16);
                    if (Safe(p,candidate)) return candidate;
                }
        if (Safe(p,_entryCenter)) return _entryCenter;
        return new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16 - p.height / 2);
    }
    private static void ReturnPlayer(Player p, Vector2 target)
    {
        Vector2 pos = SafeReturn(p, target) - p.Size * .5f;
        p.Teleport(pos, 1);
        p.velocity = Vector2.Zero;
        p.fallStart = p.fallStart2 = (int)(pos.Y / 16);
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, pos.X, pos.Y, 1);
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, p.whoAmI);
        }
    }
    private static void TrackBoundary(Player caster)
    {
        if (!_returnPending) return;
        if (caster.active && !caster.dead && !caster.ghost) _lastCenter = FieldCenter;
        foreach (var p in Main.ActivePlayers)
        {
            bool inside = !p.dead && !p.ghost && Within(_lastCenter,p.Center,Radius);
            if (!inside && WasInside[p.whoAmI] && !p.dead && !p.ghost && !Safe(p, p.Center))
                ReturnPlayer(p, p.Center);
            WasInside[p.whoAmI] = inside;
        }
    }
    private static void ReturnEntities()
    {
        if (!_returnPending) return;
        _returnPending = false;
        // Snapshot every offset before moving the caster or any other member.
        var captured = new List<(Entity Entity, Vector2 Offset)>();
        void Save(Entity e)
        {
            Vector2 delta = e.Center - _lastCenter;
            if (delta.LengthSquared() <= Radius * Radius) captured.Add((e,delta));
        }
        foreach (var p in Main.ActivePlayers) if (!p.dead && !p.ghost) Save(p);
        foreach (var n in Main.ActiveNPCs) Save(n);
        foreach (var shot in Main.ActiveProjectiles) Save(shot);
        foreach (var item in Main.ActiveItems) Save(item);
        foreach (var (entity,offset) in captured)
        {
            if (!entity.active) continue;
            if (entity is Player p)
            {
                ReturnPlayer(p, _entryCenter + (EntryPositions[p.whoAmI] ?? offset));
                continue;
            }
            Vector2 delta = Bound(entity, _entryCenter + offset) - entity.Center;
            if (delta == Vector2.Zero) continue;
            entity.position += delta;
            entity.oldPosition += delta;
            switch (entity)
            {
                case NPC n:
                    n.netOffset = Vector2.Zero;
                    for (int i = 0; i < n.oldPos.Length; i++) if (n.oldPos[i] != Vector2.Zero) n.oldPos[i] += delta;
                    if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, n.whoAmI);
                    break;
                case Projectile shot:
                    for (int i = 0; i < shot.oldPos.Length; i++) if (shot.oldPos[i] != Vector2.Zero) shot.oldPos[i] += delta;
                    if (shot.ModProjectile is MikaFallingStar star) star.MoveHorizon(delta.Y);
                    if (shot.ModProjectile is RainStar rain && rain.IsFinale) rain.MoveHorizon(delta.Y);
                    // These moves happen after the actor update. On its next
                    // update the game clears netUpdate, and only owners flush it.
                    if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, shot.whoAmI);
                    break;
                case Item item when Main.netMode == NetmodeID.Server:
                    NetMessage.SendData(MessageID.SyncItem, -1, -1, null, item.whoAmI);
                    break;
            }
        }
        // Final damage is evaluated two ticks after the return in the restored coordinates.
        if (State.Final) FinalCenter = _entryCenter;
        ClearReturn();
    }
}
