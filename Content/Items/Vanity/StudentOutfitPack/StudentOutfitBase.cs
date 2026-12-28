using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.Items.Vanity.StudentOutfitPack;

public abstract class StudentOutfitItem : ModItem
{
    public override string Texture => "KivotosMod/Content/Items/Vanity/StudentOutfitPack/" + Name;

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 28;
        Item.vanity = true;
        Item.rare = ItemRarityID.LightRed;
    }
}

public abstract class StudentOutfitHead : StudentOutfitItem
{
    public virtual string BackHairTexture => null;
    public virtual string HaloTexture => null;
    public virtual int HeadTop => 0;
    public virtual int? HaloBottom => null;

    internal static StudentOutfitHead VisibleHead(Player player)
        => EquipLoader.GetEquipTexture(EquipType.Head, player.head)?.Item as StudentOutfitHead;

    public override void SetStaticDefaults()
    {
        ArmorIDs.Head.Sets.DrawHead[Item.headSlot] = false;
        ArmorIDs.Head.Sets.DrawFullHair[Item.headSlot] = false;
        ArmorIDs.Head.Sets.DrawHatHair[Item.headSlot] = false;
        ArmorIDs.Head.Sets.PreventBeardDraw[Item.headSlot] = true;
    }
}

public abstract class StudentOutfitBody : StudentOutfitItem
{
    public override void SetStaticDefaults()
    {
        ArmorIDs.Body.Sets.HidesTopSkin[Item.bodySlot] = true;
        ArmorIDs.Body.Sets.HidesArms[Item.bodySlot] = true;
        ArmorIDs.Body.Sets.HidesHands[Item.bodySlot] = true;
    }
}

public abstract class StudentOutfitBoots : StudentOutfitItem
{
    public override void SetStaticDefaults()
        => ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
}
