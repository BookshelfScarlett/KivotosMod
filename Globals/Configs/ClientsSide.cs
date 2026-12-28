using System.ComponentModel;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace KivotosMod.Globals.Configs
{
    public enum KivotosLanguage { Auto, Chinese, English, Japanese, Korean }
    public enum MikaTerrainMode { SwallowAll, KeepPlatforms, KeepAll }
    public enum MikaExVersion { Original, Short, Daily }
    public enum SupernovaVoiceLanguage { None, Japanese, Chinese, Korean }

    public class KivotosClientConfig : ModConfig
    {
        public static KivotosClientConfig Instance;
        public override void OnLoaded()
        {
            Instance = this;
        }

        [DefaultValue(KivotosLanguage.Auto)]
        public KivotosLanguage ModLanguage { get; set; } = KivotosLanguage.Auto;

        public override void OnChanged() => KText.Apply();

        [Range(.3f, 20f)]
        [Increment(.01f)]
        [DefaultValue(1f)]
        public float StudentWeaponDamageMultiplier { get; set; } = 1f;

        [DefaultValue(SupernovaVoiceLanguage.Japanese)]
        public SupernovaVoiceLanguage SupernovaVoice { get; set; } = SupernovaVoiceLanguage.Japanese;

        [DefaultValue(MikaExVersion.Original)]
        public MikaExVersion MikaExAnimation { get; set; } = MikaExVersion.Original;

        [DefaultValue(MikaTerrainMode.SwallowAll)]
        public MikaTerrainMode MikaDomainTerrain { get; set; } = MikaTerrainMode.SwallowAll;

        public override ConfigScope Mode => ConfigScope.ClientSide;
        public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message) => false;

        [BackgroundColor(211, 211, 211, 192)]
        [DefaultValue(true)]
        public bool SpecialRarity { get; set; }

        [BackgroundColor(211, 211, 211, 192)]
        [Range(50, 30000)]
        [Increment(1)]
        [DefaultValue(10000)]
        public int MaxParticleCounts { get; set; }
        [BackgroundColor(211, 211, 211, 192)]
        [Range(0, 10f)]
        [DefaultValue(1f)]
        public float ScreenShakeStrength { get; set; }

        [BackgroundColor(211, 211, 211, 192)]
        [Range(0f, 1f)]
        [DefaultValue(1f)]
        public float ScreenDarkStrength { get; set; }
        [BackgroundColor(211, 211, 211, 192)]
        [Range(0f, 1f)]
        [DefaultValue(1f)]
        public float TextboxSize { get; set; }


    }
}
