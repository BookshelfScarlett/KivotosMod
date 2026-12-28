using System;
using System.Collections.Generic;
using System.IO;
using KivotosMod.Cores.ParticlesECS;
using KivotosMod.Cores.ParticleSystem;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.GameContent.Drawing;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed partial class MikaExDomain
{
    // Player slots are authoritative on the server. Projectiles instead use an owner/identity
    // pair on the wire, since each peer can put them in a different local slot.
    private static readonly byte[] Members = new byte[(Main.maxPlayers + 7) / 8];
    private static readonly HashSet<NPC> Npcs = new();
    private static readonly HashSet<Projectile> Projectiles = new();
    private static readonly HashSet<Item> Drops = new();
    private static readonly HashSet<object> Animations = new(ReferenceEqualityComparer.Instance);
    private static int _captureId;
    private static Vector2 _gatherCenter;
    private static int[] _tileFrames;
    private static byte[] _wallFrames;
    internal static bool Participates(Player p) => State.Final && p.active && p.whoAmI >= 0 && p.whoAmI < Main.maxPlayers &&
        (Members[p.whoAmI >> 3] & (1 << (p.whoAmI & 7))) != 0;
    internal static bool Protected(Player p) => State.Protected && Participates(p);
    internal static bool AnimationStopped(object effect) => State.Frozen && Animations.Contains(effect);
    internal static bool ParticleStopped(int capture) => State.Frozen && capture == _captureId && capture != 0;

    internal static void ForgetPlayer(int index)
    {
        if (index < 0 || index >= Main.maxPlayers) return;
        Members[index >> 3] &= (byte)~(1 << (index & 7));
        EntryPositions[index] = null;
        WasInside[index] = false;
    }

    // SetDefaults also runs when the game recycles a still-referenced entity object.
    internal static void Forget(NPC n) { if (State.Protected) Npcs.Remove(n); }
    internal static void Forget(Projectile p) { if (State.Protected) Projectiles.Remove(p); }
    internal static void Forget(Item i) { if (State.Protected) Drops.Remove(i); }

    private static void ClearParticipants()
    {
        _tileFrames = null;
        _wallFrames = null;
        Array.Clear(Members);
        Npcs.Clear(); Projectiles.Clear(); Drops.Clear(); Animations.Clear();
    }
    private static bool Inside(Vector2 position) => Within(FinalCenter, position, Radius);
    private static void CaptureParticipants()
    {
        ClearParticipants();
        foreach (var p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost || !Inside(p.Center)) continue;
            Members[p.whoAmI >> 3] |= (byte)(1 << (p.whoAmI & 7));
            MikaExPlayer.Cleanse(p);
        }
        foreach (var n in Main.ActiveNPCs) if (Inside(n.Center)) Npcs.Add(n);
        foreach (var p in Main.ActiveProjectiles) if (Inside(p.Center)) Projectiles.Add(p);
        foreach (var i in Main.ActiveItems) if (Inside(i.Center)) Drops.Add(i);
        if (!Main.dedServ) CaptureAnimations();
    }

    private static void CaptureAnimations()
    {
        _gatherCenter = FinalCenter;
        _captureId++;
        foreach (var d in Main.dust) if (d is { active:true } && Inside(d.position)) Animations.Add(d);
        foreach (var g in Main.gore) if (g is { active:true } && Inside(g.position)) Animations.Add(g);
        foreach (var c in Main.combatText) if (c is { active:true } && Inside(c.position)) Animations.Add(c);
        foreach (var t in Main.popupText) if (t is { active:true } && Inside(t.position)) Animations.Add(t);
        void Mark(ECSParticleData[] data, int count)
        {
            for (int i = 0; i < count; ++i)
                if (data[i].Active && Inside(data[i].Position)) data[i].MikaCapture = _captureId;
        }
        Mark(ECSParticleDataManager.particleData_alpha, ECSParticleDataManager.activePoint_alpha);
        Mark(ECSParticleDataManager.particleData_add, ECSParticleDataManager.activePoint_add);
        Mark(ECSParticleDataManager.particleData_nopremult, ECSParticleDataManager.activePoint_Nonmult);
        foreach (var list in new[] { BaseParticleManager.ActiveParticlesAlpha, BaseParticleManager.ActiveParticlesAdditive,
            BaseParticleManager.ActiveParticlesNonPremultiplied, BaseParticleManager.PriorityActiveParticlesAlpha,
            BaseParticleManager.PriorityActiveParticlesAdditive, BaseParticleManager.PriorityActiveParticlesNonPremultiplied })
            foreach (var p in list) if (Inside(p.Position)) Animations.Add(p);
    }

    private static void WriteParticipants(BinaryWriter w, bool includeEntities)
    {
        w.Write(Members);
        w.Write(includeEntities);
        if (!includeEntities) return;
        w.Write((ushort)Npcs.Count);
        foreach (var n in Npcs) { w.Write((byte)n.whoAmI); w.Write(n.type); }
        w.Write((ushort)Drops.Count);
        foreach (var i in Drops) { w.Write((ushort)i.whoAmI); w.Write(i.type); }
        w.Write((ushort)Projectiles.Count);
        foreach (var p in Projectiles) { w.Write((byte)p.owner); w.Write(p.identity); w.Write(p.type); }
    }

    private static void ReadParticipants(BinaryReader r, bool sameFinal)
    {
        if (!sameFinal) { ClearParticipants(); _gatherCenter = FinalCenter; }
        r.BaseStream.ReadExactly(Members);
        if (!sameFinal)
        {
            if (Protected(Main.LocalPlayer)) MikaExPlayer.Cleanse(Main.LocalPlayer);
            if (State.Protected && State.StarTick < 0) CaptureAnimations();
        }
        if (!r.ReadBoolean()) return;
        Npcs.Clear(); Drops.Clear(); Projectiles.Clear();
        for (int k = r.ReadUInt16(); k > 0; k--)
        {
            int slot = r.ReadByte(), type = r.ReadInt32();
            if (slot < Main.maxNPCs && Main.npc[slot] is { active:true } n && n.type == type) Npcs.Add(n);
        }
        for (int k = r.ReadUInt16(); k > 0; k--)
        {
            int slot = r.ReadUInt16(), type = r.ReadInt32();
            if (slot < Main.maxItems && Main.item[slot] is { active:true } i && i.type == type) Drops.Add(i);
        }
        var keys = new HashSet<(int, int, int)>();
        for (int k = r.ReadUInt16(); k > 0; k--) keys.Add((r.ReadByte(), r.ReadInt32(), r.ReadInt32()));
        foreach (var p in Main.ActiveProjectiles)
            if (keys.Contains((p.owner, p.identity, p.type))) Projectiles.Add(p);
    }

    public override void Load()
    {
        LoadTerrain();
        On_Player.Update += UpdatePlayer;
        On_Player.AddBuff += AddBuff;
        On_NPC.UpdateNPC += UpdateNpc;
        On_Projectile.Update += UpdateProjectile;
        On_Item.UpdateItem += UpdateItem;
        if (Main.dedServ) return;
        On_Gore.Update += UpdateGore;
        On_CombatText.Update += UpdateText;
        On_PopupText.Update += UpdatePopup;
        On_Dust.NewDust += SpawnDust;
        IL_Dust.UpdateDust += FilterDust;
        IL_TileDrawing.GetTileDrawData += TileAnimation;
        IL_WallDrawing.DrawWalls += WallAnimation;
    }
    public override void Unload()
    {
        ClearParticipants();
        On_Player.Update -= UpdatePlayer;
        On_Player.AddBuff -= AddBuff;
        On_NPC.UpdateNPC -= UpdateNpc;
        On_Projectile.Update -= UpdateProjectile;
        On_Item.UpdateItem -= UpdateItem;
        if (Main.dedServ) return;
        On_Gore.Update -= UpdateGore;
        On_CombatText.Update -= UpdateText;
        On_PopupText.Update -= UpdatePopup;
        On_Dust.NewDust -= SpawnDust;
        IL_Dust.UpdateDust -= FilterDust;
        IL_TileDrawing.GetTileDrawData -= TileAnimation;
        IL_WallDrawing.DrawWalls -= WallAnimation;
    }
    private static void UpdatePlayer(On_Player.orig_Update orig, Player p, int index)
    {
        if (!State.Frozen || !Participates(p)) RunPlayer(orig, p, index);
    }
    private static void AddBuff(On_Player.orig_AddBuff orig, Player p, int type, int time, bool quiet, bool food)
    {
        if (Protected(p) && (uint)type < Main.debuff.Length && Main.debuff[type]) return;
        orig(p, type, time, quiet, food);
    }
    private static void UpdateNpc(On_NPC.orig_UpdateNPC orig, NPC n, int index)
    {
        if (State.Frozen && n.active && Npcs.Contains(n)) return;
        bool previous = _actor;
        _actor = false;
        try { orig(n, index); }
        finally { _actor = previous; }
    }
    private static void UpdateProjectile(On_Projectile.orig_Update orig, Projectile p, int index)
    {
        if (!State.Frozen || !p.active || !Projectiles.Contains(p)) RunProjectile(orig, p, index);
    }
    private static void UpdateItem(On_Item.orig_UpdateItem orig, Item i, int index)
    {
        if (!State.Frozen || !i.active || !Drops.Contains(i)) orig(i, index);
    }
    private static void UpdateGore(On_Gore.orig_Update orig, Gore g) { if (!AnimationStopped(g)) orig(g); }
    private static void UpdateText(On_CombatText.orig_Update orig, CombatText t) { if (!AnimationStopped(t)) orig(t); }
    private static void UpdatePopup(On_PopupText.orig_Update orig, PopupText t, int index) { if (!AnimationStopped(t)) orig(t,index); }
    private static int SpawnDust(On_Dust.orig_NewDust orig, Vector2 pos, int w, int h, int type, float vx, float vy, int alpha, Color color, float scale)
    {
        int i = orig(pos, w, h, type, vx, vy, alpha, color, scale);
        if (State.Protected && (uint)i < Main.maxDust) Animations.Remove(Main.dust[i]);
        return i;
    }
    // Do not stop the global tile clocks. A camera straddling the edge must still
    // show animated furniture and walls on the live side of the domain.
    private static void UpdateAnimationFrames()
    {
        if (!State.Frozen)
        {
            _tileFrames = null;
            _wallFrames = null;
            return;
        }
        _tileFrames ??= (int[])Main.tileFrame.Clone();
        _wallFrames ??= (byte[])Main.wallFrame.Clone();
    }
    private static bool HeldTile(int x, int y) => Within(_gatherCenter, new Vector2(x * 16 + 8, y * 16 + 8), Radius);

    private static void TileAnimation(ILContext il)
    {
        // All frame reads for one tile share a single range check.
        var frames = new VariableDefinition(il.Import(typeof(int[])));
        il.Body.Variables.Add(frames);
        foreach (var instruction in il.Instrs)
        {
            if (!instruction.MatchLdsfld<Main>(nameof(Main.tileFrame))) continue;
            instruction.OpCode = OpCodes.Ldloc;
            instruction.Operand = frames;
        }
        var c = new ILCursor(il);
        c.Emit(OpCodes.Ldarg_1);
        c.Emit(OpCodes.Ldarg_2);
        c.EmitDelegate<Func<int,int,int[]>>((x,y) => _tileFrames != null && HeldTile(x,y) ? _tileFrames : Main.tileFrame);
        c.Emit(OpCodes.Stloc, frames);
    }

    private static void WallAnimation(ILContext il)
    {
        var c = new ILCursor(il);
        int x = -1, y = -1;
        if (!c.TryGotoNext(MoveType.After, i => i.MatchLdloc(out x), i => i.MatchLdloc(out y),
                i => i.MatchCall<Tilemap>("get_Item")) ||
            !c.TryGotoNext(MoveType.After, i => i.MatchLdsfld<Main>(nameof(Main.wallFrame)))) return;
        c.Emit(OpCodes.Ldloc, x);
        c.Emit(OpCodes.Ldloc, y);
        c.EmitDelegate<Func<byte[],int,int,byte[]>>((current,a,b) =>
            _wallFrames != null && HeldTile(a,b) ? _wallFrames : current);
    }

    private void FilterDust(ILContext il)
    {
        // Reuse the inactive branch without changing active flags or freeing frozen dust slots.
        var c = new ILCursor(il);
        if (!c.TryGotoNext(MoveType.Before, i => i.MatchLdfld<Dust>(nameof(Dust.active)), i => i.MatchBrfalse(out _)))
        { Mod.Logger.Warn("Mika EX dust update hook unavailable"); return; }
        c.Remove();
        c.EmitDelegate<Func<Dust, bool>>(d => d.active && !AnimationStopped(d));
    }
}

public sealed class MikaNpcTracking : GlobalNPC
{
    public override void SetDefaults(NPC npc) => MikaExDomain.Forget(npc);
}
public sealed class MikaProjectileTracking : GlobalProjectile
{
    public override void SetDefaults(Projectile projectile) => MikaExDomain.Forget(projectile);
}
public sealed class MikaDropTracking : GlobalItem
{
    public override void SetDefaults(Item item) => MikaExDomain.Forget(item);
}
