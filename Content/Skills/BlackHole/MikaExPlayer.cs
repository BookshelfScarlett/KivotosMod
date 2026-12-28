using System.IO;
using KivotosMod.Globals.Configs;
using KivotosMod.Content.Items.Tools;
using KivotosMod.Content.Items.Weapons.Ranged.StudentWeapons.Trinity;
using KivotosMod.Content.Projs.Ranged.StudentWeapons.Trinity;
using KivotosMod.Content.Tablet;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed class MikaExPlayer : ModPlayer
{
    internal const byte ActionMessage = 15;
    internal const byte StateMessage = 16;
    private const byte Activate = 0, Hit = 1, Crystal = 2, VisualSettings = 3, Scatter = 4, Grenade = 5, DamageSetting = 6,
        ContinueMovie = 7, Viewport = 8, Banana = 9, Playback = 10, GaugeSettings = 11, BossBar = 12;
    private bool _sentShort;
    private static ModKeybind _key;
    private float _sentDamageScale;
    internal int Charge;
    internal MikaChargeRules Rules = MikaChargeRules.Default;
    private int _tracked = -1;
    internal bool Charging => MikaChargeRules.Event || (Main.dedServ
        ? MikaChargeRules.ServerBarTarget(_tracked) : MikaChargeRules.VisibleBoss() >= 0);
    internal int Gain(NPC target) => MikaChargeRules.Boss(target) || target.whoAmI == (Main.dedServ ? _tracked : MikaChargeRules.VisibleBoss())
        ? Main.rand.Next(Rules.Low, Rules.High + 1) : Rules.Normal;

    internal void SetRules(MikaChargeRules rules)
    {
        Rules = rules;
        Charge = System.Math.Min(Charge, Rules.Limit);
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, Player.whoAmI);
            var packet = NewAction(GaugeSettings);
            rules.Write(packet);
            packet.Send();
        }
        else MikaExDomain.SyncCharge(this);
    }

    private void UpdateCharge()
    {
        if (MikaExDomain.Active || MikaExDomain.Occupied && MikaExDomain.Owner == Player.whoAmI) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Player.whoAmI != Main.myPlayer) return;
            int boss = MikaChargeRules.VisibleBoss();
            if (boss != _tracked)
            {
                _tracked = boss;
                var packet = NewAction(BossBar);
                packet.Write((short)boss);
                packet.Send();
            }
        }
        if (Charge == 0 || Charging) return;
        Charge = 0;
        MikaExDomain.SyncCharge(this);
    }
    internal bool Equipped => Player.HeldItem.ModItem is MikaWeapon &&
        Player.HeldItem.GetGlobalItem<TabletWeaponLevel>().Level == 10;

    public override void Load()
    {
        if (!Main.dedServ)
        {
            _key = KeybindLoader.RegisterKeybind(Mod, "MikaEX", "X");
            MikaPlayback.Load(Mod);
        }
    }
    public override void Unload() => _key = null;
    public override void OnEnterWorld()
    {
        Charge = 0;
        _tracked = -1;
        Rules = MikaChargeRules.Default;
    }
    public override void PlayerDisconnect()
    {
        Charge = 0;
        _tracked = -1;
        Rules = MikaChargeRules.Default;
        MikaExDomain.ForgetPlayer(Player.whoAmI);
    }
    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (newPlayer && Player.whoAmI == toWho) MikaExDomain.Sync(toWho);
    }
    public override void UpdateDead() => Charge = 0;

    internal static void Cleanse(Player player)
    {
        for (int i = player.buffType.Length - 1; i >= 0; i--)
            if (player.buffType[i] > 0 && Main.debuff[player.buffType[i]]) player.DelBuff(i);
    }

    public override void PreUpdateBuffs()
    {
        if (MikaExDomain.Protected(Player)) Cleanse(Player);
    }

    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        MikaExDomain.Protected(Player);

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore,
        ref PlayerDeathReason damageSource)
    {
        if (!MikaExDomain.Protected(Player)) return true;
        Player.statLife = System.Math.Max(1, Player.statLife);
        return false;
    }

    internal void SubmitView()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != MikaExDomain.Owner) return;
        Vector2 half = Main.ScreenSize.ToVector2() * .5f;
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        var packet = NewAction(Viewport);
        packet.Write(MikaExDomain.Serial);
        packet.Write(half.X); packet.Write(half.Y);
        packet.Write(zoom.X); packet.Write(zoom.Y);
        packet.Send();
    }

    internal void ClickStar()
    {
        if (Player.whoAmI != MikaExDomain.Owner || !MikaExDomain.State.Waiting) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // Predict the local transition for immediate feedback. The next server snapshot
            // sets the shared movie clock, and only the server releases the freeze or hits NPCs.
            if (MikaExDomain.State.Short) MikaExDomain.State.Continue();
            var packet = NewAction(ContinueMovie);
            packet.Write(MikaExDomain.Serial);
            packet.Send();
        }
        else MikaExDomain.ContinueFinale(Player.whoAmI, MikaExDomain.Serial);
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.dead || Player.ghost || Player.mouseInterface || MikaExDomain.State.Final ||
            Main.blockInput || Main.drawingPlayerChat || Main.editSign || Main.editChest || _key?.JustPressed != true)
            return;
        if (!(MikaExDomain.Active ? MikaExDomain.Owner == Player.whoAmI && MikaExDomain.State.CanCastManually &&
            MikaExDomain.State.Reserve > 0 : !MikaExDomain.Occupied && Equipped && Charging && Charge == Rules.Limit))
            return;
        SendOpeningAction(Activate);
    }

    internal void UseOpeningGrenade()=>SendOpeningAction(Grenade);

    private void SendOpeningAction(byte action)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // A hotbar change and a cast can share a tick. Send the selected
            // slot before the server checks the held item for this action.
            NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, Player.whoAmI);
            var packet = NewAction(action);
            MikaDomainTuning.Committed.Write(packet);
            _sentDamageScale=MikaExDomain.DamageScale;
            packet.Write(_sentDamageScale);
            _sentShort = MikaPlayback.Short;
            packet.Write(_sentShort);
            packet.Write((byte)(KivotosClientConfig.Instance?.MikaDomainTerrain ?? MikaTerrainMode.SwallowAll));
            packet.Send();
        }
        else MikaExDomain.Press(Player,MikaDomainTuning.Committed,MikaExDomain.DamageScale,action==Grenade);
    }

    public override void PostUpdate()
    {
        UpdateCharge();
        if(Main.netMode!=NetmodeID.MultiplayerClient || !MikaExDomain.Occupied ||
            MikaExDomain.Owner!=Player.whoAmI || Player.whoAmI!=Main.myPlayer)return;
        if (!MikaExDomain.State.Final && _sentShort != MikaPlayback.Short)
        {
            _sentShort = MikaPlayback.Short;
            var version = NewAction(Playback);
            version.Write(MikaExDomain.Serial);
            version.Write(_sentShort);
            version.Send();
        }
        float value=MikaExDomain.DamageScale;
        if(value.Equals(_sentDamageScale))return;
        _sentDamageScale=value;
        var packet=NewAction(DamageSetting);
        packet.Write(value);
        packet.Send();
    }

    internal void SendVisualSettings()
    {
        if (!MikaExDomain.Active || MikaExDomain.Owner != Player.whoAmI) return;
        if (Main.netMode == NetmodeID.SinglePlayer) return;
        var packet = NewAction(VisualSettings);
        MikaDomainTuning.Committed.Write(packet);
        packet.Send();
    }

    internal void UseCrystal()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) NewAction(Crystal).Send();
        else if (Main.netMode == NetmodeID.SinglePlayer) MikaExDomain.UseCrystal(Player);
    }

    internal void UseBanana()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            var packet = NewAction(Banana);
            packet.Write(MikaExDomain.Serial);
            packet.Send();
        }
        else if (Main.netMode == NetmodeID.SinglePlayer) MikaExDomain.UseBanana(Player, MikaExDomain.Serial);
    }

    internal void UseScatterSword()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) NewAction(Scatter).Send();
        else if (Main.netMode == NetmodeID.SinglePlayer) MikaExDomain.UseScatterSword(Player);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (damageDone > 0) ReportHit(target, null);
    }

    public override void OnHitNPCWithProj(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (damageDone > 0 && projectile.ModProjectile is not MikaFallingStar) ReportHit(target, projectile);
    }

    private void ReportHit(NPC target, Projectile projectile)
    {
        if (MikaExDomain.State.Final || Player.whoAmI != Main.myPlayer || target.friendly || target.townNPC)
            return;
        bool mika = projectile?.ModProjectile is MikaWeaponBullet && projectile.ai[2] >= 10;
        if (MikaExDomain.Active)
        {
            if (!MikaExDomain.InRange(Player)) return;
        }
        else
        {
            if (mika) MikaDomainStars.Hit(projectile.Center);
            if (!mika || Charge >= Rules.Limit || !Charging || target.type == NPCID.TargetDummy) return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            MikaExDomain.RecordHit(Player, target, mika);
            return;
        }

        var packet = NewAction(Hit);
        packet.Write((short)target.whoAmI);
        packet.Write(mika ? projectile.identity : -1);
        packet.Send();
    }

    internal static void ReceiveAction(BinaryReader reader, int sender)
    {
        if (Main.netMode != NetmodeID.Server || sender < 0 || sender >= Main.maxPlayers)
            return;
        var player = Main.player[sender];
        // A change of weapon or a death in transit invalidates the action, not
        // its payload. Always consume all fields before applying these checks.
        bool live = player.active && !player.dead && !player.ghost;
        byte action = reader.ReadByte();
        switch (action)
        {
            case GaugeSettings:
                var rules = MikaChargeRules.Read(reader);
                if (live && player.HeldItem.ModItem is MikaChargeMelon) player.GetModPlayer<MikaExPlayer>().SetRules(rules);
                break;
            case BossBar:
                int slot = reader.ReadInt16();
                player.GetModPlayer<MikaExPlayer>()._tracked = live && MikaChargeRules.ServerBarTarget(slot) ? slot : -1;
                break;
            case ContinueMovie:
                int continueId = reader.ReadInt32();
                if (live) MikaExDomain.ContinueFinale(sender, continueId);
                break;
            case Viewport:
                int viewId = reader.ReadInt32();
                Vector2 half = new(reader.ReadSingle(), reader.ReadSingle());
                Vector2 zoom = new(reader.ReadSingle(), reader.ReadSingle());
                if (live) MikaExDomain.SetViewport(sender, viewId, half, zoom);
                break;
            case Playback:
                int playbackId = reader.ReadInt32();
                bool brief = reader.ReadBoolean();
                if (live && sender == MikaExDomain.Owner && playbackId == MikaExDomain.Serial && !MikaExDomain.State.Final)
                    MikaExDomain.State.Short = brief;
                break;
            case Activate:
            case Grenade:
                var visual = MikaVisualSettings.Read(reader);
                float scale = reader.ReadSingle();
                bool shortMovie = reader.ReadBoolean();
                var mode = (MikaTerrainMode)reader.ReadByte();
                bool debug = action == Grenade;
                if (live && (!debug || player.HeldItem.ModItem is MikaOpeningGrenade))
                    MikaExDomain.Press(player, visual, scale, debug, shortMovie, mode);
                break;
            case DamageSetting:
                float damageScale = reader.ReadSingle();
                if (live && MikaExDomain.Owner == sender) MikaExDomain.SetDamageScale(damageScale);
                break;
            case VisualSettings:
                var settings = MikaVisualSettings.Read(reader);
                if (live && MikaExDomain.Active && MikaExDomain.Owner == sender)
                    MikaExDomain.UpdateVisualSettings(settings);
                break;
            case Crystal:
                if (live && player.HeldItem.ModItem is MikaDomainCrystal) MikaExDomain.UseCrystal(player);
                break;
            case Banana:
                int bananaId = reader.ReadInt32();
                if (live) MikaExDomain.UseBanana(player, bananaId);
                break;
            case Scatter:
                if (live) MikaExDomain.UseScatterSword(player);
                break;
            case Hit:
                int targetId = reader.ReadInt16(), identity = reader.ReadInt32();
                if (!live || targetId < 0 || targetId >= Main.maxNPCs) return;
                NPC target = Main.npc[targetId];
                if (target.friendly || target.townNPC) return;
                bool mika = identity >= 0 && MikaExDomain.ValidateMikaHit(player, target, identity);
                if (identity >= 0 && !mika) return;
                MikaExDomain.RecordHit(player, target, mika);
                break;
        }
    }

    private ModPacket NewAction(byte action)
    {
        var packet = Mod.GetPacket();
        packet.Write(ActionMessage);
        packet.Write(action);
        return packet;
    }

    public override void PostUpdateEquips()
    {
        if (!MikaExDomain.InRange(Player)) return;
        if (Player.wingsLogic == 0)
            Player.wingsLogic = ContentSamples.ItemsByType[ItemID.AngelWings].wingSlot;
        Player.wingTimeMax = System.Math.Max(Player.wingTimeMax, 100);
        Player.wingTime = Player.wingTimeMax;
        bool host = MikaExDomain.Owner == Player.whoAmI;
        Player.endurance += Main.masterMode ? (host ? .50f : .25f) : (host ? .30f : .15f);
    }
}
