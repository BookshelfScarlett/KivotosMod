using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using KivotosMod.Globals.Configs;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace KivotosMod;

// tML has no stock Japanese or Korean GameCulture. Keep the language choice local to
// this mod, including cached item names and tooltips that Terraria reads via Lang.
public sealed class KText : ModSystem
{
    private static Dictionary<string, string[]> _strings;
    private static int _column = 1;
    internal static int CurrentColumn => _column;
    private static bool _ready;
    private static DynamicSpriteFont[] _tabletFonts;

    public override void Load()
    {
        _strings = JsonSerializer.Deserialize<Dictionary<string, string[]>>(Mod.GetFileBytes("Assets/Localization/Strings.json"));
        _column = Column(KivotosClientConfig.Instance?.ModLanguage ?? KivotosLanguage.Auto, Language.ActiveCulture.Name);
    }

    internal static int Column(KivotosLanguage language, string culture) => language switch
    {
        KivotosLanguage.Chinese => 0, KivotosLanguage.English => 1,
        KivotosLanguage.Japanese => 2, KivotosLanguage.Korean => 3,
        _ => culture?.Split('-')[0] switch { "zh" => 0, "ja" => 2, "ko" => 3, _ => 1 }
    };

    internal static string Get(string key) => _strings != null && _strings.TryGetValue(key, out var row)
        ? row[_column] ?? row[1] : key;
    internal static string ShopItemName(int type)
    {
        if (type > 0 && type < Terraria.ID.ItemID.Count && _strings != null &&
            _strings.TryGetValue("Ammo." + Terraria.ID.ItemID.Search.GetName(type), out var row))
            return row[_column] ?? row[1];
        return Lang.GetItemNameValue(type);
    }
    internal static string Format(string key, params object[] args) => string.Format(Get(key), args);

    internal static string WeaponResult(string key, int type, int level) =>
        (key is "Weapon.Upgraded" or "Weapon.Reset") && type > 0 && type < ItemLoader.ItemCount
            ? Format(key, Lang.GetItemNameValue(type), level) : Get(key);

    public override void OnLocalizationsLoaded()
    {
        _ready = true;
        Apply();
    }

    // Use tML's setter to reset its formatting state without changing the global culture.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetValue")]
    private static extern void SetValue(LocalizedText text, string value);

    internal static void Apply()
    {
        if (!_ready || _strings == null) return;
        _column = Column(KivotosClientConfig.Instance?.ModLanguage ?? KivotosLanguage.Auto, Language.ActiveCulture.Name);
        foreach (var (key, row) in _strings)
        {
            if (!key.StartsWith("Mods.KivotosMod.", StringComparison.Ordinal) || !Language.Exists(key)) continue;
            SetValue(Language.GetText(key), row[_column] ?? row[1]);
            // The old OutfitAtlas HJSON also registered copies under its file prefix.
            if (key.StartsWith("Mods.KivotosMod.Items.Outfit", StringComparison.Ordinal))
            {
                string legacy = "Mods.KivotosMod.OutfitAtlas." + key;
                if (Language.Exists(legacy)) SetValue(Language.GetText(legacy), row[_column] ?? row[1]);
            }
        }
        ItemTooltip.InvalidateTooltips();
        if (!Main.dedServ) Main.QueueMainThreadAction(RefreshFonts);
    }

    internal static void RegisterTabletFonts(params DynamicSpriteFont[] fonts) => _tabletFonts = fonts;
    private static void RefreshFonts()
    {
        if (!_ready || Main.dedServ) return;
        Glyphs.Supply(FontAssets.MouseText.Value, false);
        Glyphs.Supply(FontAssets.DeathText.Value, true);
        if (_tabletFonts != null)
            foreach (var font in _tabletFonts) Glyphs.Supply(font, true);
    }

    public override void Unload()
    {
        _ready = false;
        _strings = null;
        _tabletFonts = null;
        Glyphs.Unload();
    }
}
