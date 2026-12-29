using System.Collections.Generic;
using System.Text;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.ModLoader;

namespace KivotosMod;

// Only fill holes in the base font. A resource pack's own glyphs always take precedence.
internal static class Glyphs
{
    private static readonly Dictionary<DynamicSpriteFont, Texture2D> Added = new();
    private static string _characters;

    internal static void Supply(DynamicSpriteFont font, bool large)
    {
        if (font == null || Added.ContainsKey(font)) return;
        _characters ??= Encoding.UTF8.GetString(KivotosMod.Instance.GetFileBytes("Assets/Localization/Glyphs.txt")).TrimEnd();
        int cell = large ? 40 : 22;
        var texture = ModContent.Request<Texture2D>($"KivotosMod/Assets/Localization/Glyphs{cell}", AssetRequestMode.ImmediateLoad).Value;
        int columns = texture.Width / cell;
        var padding = new Rectangle(0, (font.LineSpacing - cell) / 2, cell, cell);
        for (int i = 0; i < _characters.Length; i++)
        {
            char ch = _characters[i];
            if (font.SpriteCharacters.ContainsKey(ch)) continue;
            var source = new Rectangle(i % columns * cell, i / columns * cell, cell, cell);
            font.SpriteCharacters.Add(ch, new DynamicSpriteFont.SpriteCharacterData(texture, source, padding, new Vector3(0, cell - 2, 0)));
        }
        Added.Add(font, texture);
    }

    internal static void Unload()
    {
        foreach (var (font, texture) in Added)
            foreach (char ch in _characters)
                if (font.SpriteCharacters.TryGetValue(ch, out var glyph) && glyph.Texture == texture)
                    font.SpriteCharacters.Remove(ch);
        Added.Clear();
        _characters = null;
    }
}
