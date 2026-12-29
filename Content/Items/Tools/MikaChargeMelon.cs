using System;
using System.Collections.Generic;
using KivotosMod.Content.Skills.BlackHole;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace KivotosMod.Content.Items.Tools;

public sealed class MikaChargeMelon : ModItem
{
    public override string LocalizationCategory => "Items";
    public override void SetDefaults()
    {
        Item.width = Item.height = 38;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 16;
        Item.rare = ItemRarityID.Purple;
        Item.noMelee = true;
    }
    public override bool CanUseItem(Player player) => !MikaChargePanel.Open;
    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && player.whoAmI == Main.myPlayer && !MikaChargePanel.Open)
            MikaChargePanel.Show(player.GetModPlayer<MikaExPlayer>().Rules);
        return true;
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class MikaChargePanel : ModSystem
{
    internal static bool Open { get; private set; }
    private static readonly int[] Values = new int[4];
    private static readonly string[] Labels = ["Max", "Low", "High", "Normal"];
    private static int _field;
    private static bool _held, _selected;
    private static string _text;
    private static KeyboardState _last;
    private static void Set(MikaChargeRules rules)
    {
        (Values[0], Values[1], Values[2], Values[3]) = (rules.Limit, rules.Low, rules.High, rules.Normal);
    }
    internal static void Show(MikaChargeRules rules)
    {
        Set(rules);
        _field = -1;
        _last = Keyboard.GetState();
        Open = _held = true;
    }
    private static void Close()
    {
        if (Open && _field >= 0) Main.blockInput = false;
        Open = false;
        _field = -1;
    }
    public override void OnWorldUnload() => Close();
    public override void Unload() => Close();
    private static void CommitField()
    {
        if (_field < 0) return;
        if (int.TryParse(_text, out int value)) Values[_field] = value;
        Set(MikaChargeRules.Create(Values[0], Values[1], Values[2], Values[3]));
        _field = -1;
        Main.blockInput = false;
    }
    private static void Apply()
    {
        CommitField();
        Main.LocalPlayer.GetModPlayer<MikaExPlayer>().SetRules(MikaChargeRules.Create(Values[0], Values[1], Values[2], Values[3]));
        Close();
    }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Open) return;
        int at = layers.FindIndex(x => x.Name == "Vanilla: Mouse Text");
        layers.Insert(at < 0 ? layers.Count : at, new LegacyGameInterfaceLayer("Kivotos: Charge", Draw, InterfaceScaleType.UI));
    }
    public override void UpdateUI(GameTime gameTime)
    {
        if (!Open) return;
        var player = Main.LocalPlayer;
        if (Main.gameMenu || player.dead || player.HeldItem.ModItem is not MikaChargeMelon || Main.drawingPlayerChat || Main.mapFullscreen)
        { Close(); return; }
        player.mouseInterface = true;
        PlayerInput.LockVanillaMouseScroll("KivotosMod:Charge");
        var keys = Keyboard.GetState();
        bool Press(Keys key) => keys.IsKeyDown(key) && !_last.IsKeyDown(key);
        if (Press(Keys.Escape)) { Close(); return; }
        if (Press(Keys.Enter)) { Apply(); return; }
        if (_field >= 0)
        {
            Main.blockInput = true;
            var next = MikaNumericInput.Read(_selected ? "" : _text, keys, _last, false, 5);
            if (!_selected || next.Length > 0 || Press(Keys.Back) || Press(Keys.Delete))
            { _selected = false; _text = next; }
        }
        _last = keys;
    }
    private static bool Draw()
    {
        if (!Open) return true;
        int x = (Main.screenWidth - 410) / 2, y = (Main.screenHeight - 320) / 2;
        var batch = Main.spriteBatch;
        bool click = Main.mouseLeft && !_held;
        _held = Main.mouseLeft;
        void Box(Rectangle r, Color color) => batch.Draw(TextureAssets.MagicPixel.Value, r, color);
        void Label(string label, float px, int py, float scale, bool center = false) =>
            Utils.DrawBorderString(batch, label, new Vector2(px, py), Color.White, scale, center ? .5f : 0f, .5f);
        bool Button(Rectangle r, string label, bool active = false)
        {
            bool hover = r.Contains(Main.MouseScreen.ToPoint());
            Box(r, active ? new Color(99, 64, 149) : hover ? new Color(62, 124, 162) : new Color(42, 71, 105));
            Label(label, r.Center.X, r.Center.Y, .8f, true);
            return hover && click;
        }
        Box(new(x-2,y-2,414,324),new Color(154, 213, 255));
        Box(new(x,y,410,320),new Color(17, 32, 57, 248));
        Label(KText.Get("Melon.Title"),x+20,y+26,.95f);
        if (Button(new(x+361,y+12,32,30),"X")) { Close(); return true; }
        for (int i = 0; i < 4; i++)
        {
            int row = y + 57 + i * 43;
            Label(KText.Get("Melon."+Labels[i]),x+20,row+16,.8f);
            int delta = Button(new(x+207,row,33,32),"-") ? -1 : Button(new(x+360,row,33,32),"+") ? 1 : 0;
            if (delta != 0)
            {
                CommitField();
                Values[i] += delta * (Main.keyState.IsKeyDown(Keys.LeftShift) ? 10 : 1);
                Set(MikaChargeRules.Create(Values[0],Values[1],Values[2],Values[3]));
            }
            if (Button(new(x+246,row,108,32),i == _field ? _text + "_" : Values[i].ToString(), i == _field))
            {
                CommitField();
                _field = i; _selected = true; _text = Values[i].ToString();
                Main.blockInput = true;
            }
        }
        Label(KText.Get("Melon.Hint"),x+205,y+243,.62f,true);
        if (Button(new(x+20,y+268,174,35),KText.Get("Melon.Default"))) { CommitField(); Set(MikaChargeRules.Default); }
        if (Button(new(x+215,y+268,177,35),KText.Get("Melon.Apply"),true)) Apply();
        return true;
    }
}
