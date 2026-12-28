using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.GameContent.UI.BigProgressBar;
using Terraria.ID;

namespace KivotosMod.Content.Skills.BlackHole;

internal readonly record struct MikaChargeRules(int Limit, int Low, int High, int Normal)
{
    internal static readonly MikaChargeRules Default = new(MikaExState.MaxCharge, 2, 3, 1);
    internal static MikaChargeRules Create(int limit, int low, int high, int normal)
    {
        low = Math.Clamp(low, 0, 99999);
        return new(Math.Clamp(limit, 1, 99999), low, Math.Clamp(high, low, 99999), Math.Clamp(normal, 0, 99999));
    }
    internal void Write(BinaryWriter writer)
    {
        writer.Write(Limit); writer.Write(Low); writer.Write(High); writer.Write(Normal);
    }
    internal static MikaChargeRules Read(BinaryReader r) => Create(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
    internal static bool Event => Main.invasionType > 0 && Main.invasionSize > 0 || Main.pumpkinMoon ||
        Main.snowMoon || Main.bloodMoon || Main.eclipse || Main.slimeRain || DD2Event.Ongoing;

    // The native bar chooses the encounter for this viewer, including modded bars.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_currentBar")]
    private static extern ref IBigProgressBar Current(BigProgressBarSystem system);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_info")]
    private static extern ref BigProgressBarInfo Info(BigProgressBarSystem system);
    internal static int VisibleBoss()
    {
        if (Main.dedServ || Main.HealthBarDrawSettings == 0 || Main.BigBossProgressBar == null ||
            Current(Main.BigBossProgressBar) == null) return -1;
        int index = Info(Main.BigBossProgressBar).npcIndexToAimAt;
        return ValidBarTarget(index) ? index : -1;
    }
    internal static bool ValidBarTarget(int index) => (uint)index < Main.maxNPCs &&
        Main.npc[index] is { active: true, life: > 0, friendly: false, type: not NPCID.TargetDummy };

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_bossBarsByNpcNetId")]
    private static extern ref Dictionary<int, IBigProgressBar> Bars(BigProgressBarSystem system);

    // Match the game's sources for custom, multi-part and common boss bars.
    // Check again each tick in case a regular enemy reuses a reported slot.
    internal static bool ServerBarTarget(int index)
    {
        if (!ValidBarTarget(index)) return false;
        NPC npc = Main.npc[index];
        if (npc.BossBar is { } custom) return custom is not NeverValidProgressBar;
        if (Main.BigBossProgressBar is { } system && Bars(system).TryGetValue(npc.netID, out var special))
            return special is not NeverValidProgressBar;
        return Boss(npc) || npc.GetBossHeadTextureIndex() >= 0;
    }
    internal static bool Boss(NPC n) => n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] ||
        (uint)n.realLife < Main.maxNPCs && Main.npc[n.realLife] is { active: true, boss: true };
}
