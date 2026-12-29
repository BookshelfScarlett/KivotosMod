using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using KivotosMod.Content.Items.Placeable;

namespace KivotosMod.Content.Tablet.Mail;

public sealed record MailDefinition(int Id, string Portrait, int Time, bool Windy = false)
{
    public string Sender => KText.Get($"Mail.{Id}.Sender");
    public string Title => KText.Get($"Mail.{Id}.Title");
    public string Body => KText.Get($"Mail.{Id}.Body");
}
public readonly record struct MailGift(int Type, int Stack = 1);

public static class TabletMailCatalog
{
    public static readonly MailDefinition[] Stories = {
        new(0, "Hoshino", 0, false),
        new(1, "Yuuka", 27000, false),
        new(2, "Iroha", 37800, false),
        new(3, "Hoshino", 27000, false),
        new(4, "Yuuka", 48600, false),
        new(5, "Hikari", 59400, false),
        new(6, "Hoshino", 70200, false),
        new(7, "Shiroko", 30600, false),
        new(8, "Haruka", 34200, false),
        new(9, "Ibuki", 27000, true),
        new(10, "Hikari", 19800, false)
    };
    public static readonly MailDefinition[] Daily = {
        new(100, "Hoshino",0),
        new(101, "Hina_dress",0),
        new(102, "Hoshino",0)
    };
    public static MailDefinition Definition(int template) => template >= 100 ? Daily[Math.Clamp(template-100,0,2)] : Stories[Math.Clamp(template,0,Stories.Length-1)];
    public static List<MailGift> StoryGifts(int id) => id switch {
        0 => new() { new(ItemID.HerbBag), new(ItemID.Apple),new(ModContent.ItemType<MailOrange>()),new(ItemID.Banana),new(ItemID.CloudinaBottle),new(ItemID.Wood,300),new(ItemID.StoneBlock,50),new(ItemID.IronBar,10),new(ModContent.ItemType<StepByStepMusicBox>()) },
        1 => new() { new(ModContent.ItemType<YuukaApplePie>()) },
        2 => new() { new(ItemID.Teacup),new(ItemID.NaturesGift) },
        3 => new() {new(ItemID.Daybloom),new(ItemID.Moonglow),new(ItemID.Blinkroot),new(ItemID.Waterleaf),new(ItemID.Deathweed),new(ItemID.Shiverthorn),new(ItemID.Fireblossom)},
        4 => new() {new(ItemID.ChickenNugget,3),new(ItemID.Burger,2),new(ItemID.Fries,2)},
        5 => new() {new(ItemID.EnchantedSword)},
        6 => new() {new(ItemID.StarinaBottle)},
        7 => new() {new(ItemID.GoldenCarp)},
        8 => new() {new(ItemID.SeaweedPlanter)},
        9 => new() {new(ItemID.PinWheel),new(ItemID.KiteGoldfish)},
        10 => new() {new(ItemID.ShroomMinecart)},
        _ => new()
    };
    private static readonly int[] Foods = {
        ItemID.Bacon,ItemID.BBQRibs,ItemID.Milkshake,ItemID.Steak,ItemID.ApplePie,ItemID.Apple,ItemID.Cherry,ItemID.Mango,ItemID.Banana,ItemID.Peach,ItemID.Burger,ItemID.Sashimi,ItemID.GrapeJuice,ItemID.Hotdog,ItemID.Pizza,ItemID.ChocolateChipCookie,ItemID.ShrimpPoBoy,ItemID.Grapes,ItemID.Nachos,ItemID.IceCream,ItemID.ChickenNugget,ItemID.FriedEgg,ItemID.CoffeeCup,ItemID.BananaSplit,ItemID.RoastedDuck,ItemID.LobsterTail,ItemID.CookedShrimp,ItemID.Fries,ItemID.PumpkinPie,ItemID.BowlofSoup,ItemID.Dragonfruit,ItemID.Starfruit,ItemID.PotatoChips,ItemID.FruitSalad,ItemID.MilkCarton,ItemID.TropicalSmoothie,ItemID.FruitJuice,ItemID.Lemonade,ItemID.AppleJuice
    };
    private static readonly int[] Special = { ItemID.MagicConch,ItemID.RodofDiscord,ItemID.FairyBell,ItemID.ResplendentDessert,ItemID.PDA,ItemID.VoidVault,ItemID.BottomlessBucket };
    public static readonly int[][] Accessories = {
        new int[] {ItemID.LuckyHorseshoe,ItemID.BandofRegeneration,ItemID.CreativeWings,ItemID.SandstorminaBottle,ItemID.TsunamiInABottle,ItemID.ShinyRedBalloon,ItemID.HermesBoots,ItemID.ClimbingClaws,ItemID.IceSkates,ItemID.ShoeSpikes,ItemID.LavaCharm,ItemID.FeralClaws},
        new int[] {ItemID.PhilosophersStone,ItemID.CrossNecklace,ItemID.StarCloak,ItemID.ReconScope,ItemID.RangerEmblem,ItemID.LavaWaders,ItemID.BundleofBalloons},
        new int[] {ItemID.MoonStone,ItemID.SunStone,ItemID.PaladinsShield,ItemID.ReflectiveShades,ItemID.CountercurseMantra,ItemID.ThePlan,ItemID.MedicatedBandage,ItemID.ArmorBracing}
    };
    public static int Stage => NPC.downedMoonlord ? 3 : NPC.downedPlantBoss ? 2 : Main.hardMode ? 1 : 0;
    public static List<MailGift> DailyGifts(int stage)
    {
        MailGift Pick(MailGift[] pool) => pool[Main.rand.Next(pool.Length)];
        var primary = stage switch {
            0 => new[] {new MailGift(ItemID.IronBar,40),new(ItemID.GoldBar,30),new(ItemID.PlatinumBar,25),new(WorldGen.crimson?ItemID.CrimtaneBar:ItemID.DemoniteBar,20)},
            1 => new[] {new MailGift(ItemID.CobaltBar,35),new(ItemID.PalladiumBar,35),new(ItemID.MythrilBar,25),new(ItemID.OrichalcumBar,25),new(ItemID.TitaniumBar,20),new(ItemID.AdamantiteBar,20),new(ItemID.HallowedBar,15),new(ItemID.ChlorophyteBar,10)},
            2 => new[] {new MailGift(ItemID.HallowedBar,40),new(ItemID.ChlorophyteBar,30),new(ItemID.SpectreBar,25),new(ItemID.ShroomiteBar,25)},
            _ => new[] {new MailGift(ItemID.ChlorophyteBar,40),new(ItemID.LunarBar,30)}
        };
        var secondary = stage switch {
            0 => new[] {new MailGift(ItemID.Wood,200),new(ItemID.Silk,20),new(ItemID.StoneBlock,200)},
            1 => new[] {new MailGift(ItemID.SoulofLight,30),new(ItemID.SoulofNight,30),new(ItemID.SoulofFlight,15),new(ItemID.SoulofSight,10),new(ItemID.SoulofMight,10),new(ItemID.SoulofFright,10)},
            2 => new[] {new MailGift(ItemID.SoulofLight,50),new(ItemID.SoulofNight,50),new(ItemID.SoulofFlight,40),new(ItemID.SoulofSight,30),new(ItemID.SoulofMight,30),new(ItemID.SoulofFright,30),new(ItemID.BrokenHeroSword)},
            _ => new[] {new MailGift(ItemID.FragmentSolar,30),new(ItemID.FragmentStardust,30),new(ItemID.FragmentVortex,30),new(ItemID.FragmentNebula,30)}
        };
        int box = stage == 0 ? ModContent.ItemType<PreHardmodeMailBox>() : stage == 1 ? ModContent.ItemType<HardmodeMailBox>() : ModContent.ItemType<PlanteraMailBox>();
        var gifts = new List<MailGift> {new(Foods[Main.rand.Next(Foods.Length)],Main.rand.Next(3,8)),Pick(primary),Pick(secondary),new(box),new(ItemID.HerbBag)};
        if (stage == 3 || Main.rand.Next(10) == 0) gifts.Add(new(Special[Main.rand.Next(Special.Length)]));
        return gifts;
    }
}
