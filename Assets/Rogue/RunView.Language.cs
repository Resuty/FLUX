using UnityEngine;
using static FluxSwarm.FluxText;

namespace FluxSwarm
{
    public sealed partial class RunView
    {
        const string LanguageKey = "FLUX.ui.language";
        const string VolumeKey = "FLUX.sfx.volume";
        static readonly string[] LanguageNames = { "简体中文", "日本語", "English" };
        static readonly string[] FontZH = { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Meiryo", "Yu Gothic UI", "Arial" };
        static readonly string[] FontJA = { "Yu Gothic UI", "Meiryo", "Yu Gothic", "MS Gothic", "Noto Sans JP", "Microsoft YaHei UI", "Microsoft YaHei", "Arial" };
        static readonly string[] FontEN = { "Segoe UI", "Arial", "Meiryo", "Microsoft YaHei UI", "Microsoft YaHei" };
        static Rect LangButton(int i) => new Rect(383 + 175 * i, 204, 164, 48);
        readonly Font[] langFonts = new Font[3];

        Font FontFor(FluxLanguage lang)
        {
            int idx = (int)lang;
            if (!langFonts[idx])
                langFonts[idx] = Font.CreateDynamicFontFromOSFont(
                    lang == FluxLanguage.Japanese ? FontJA : lang == FluxLanguage.Chinese ? FontZH : FontEN, 22);
            return langFonts[idx];
        }
        void LoadLanguage()
        {
            int saved = PlayerPrefs.GetInt(LanguageKey, (int)FluxLanguage.Japanese);
            Current = saved < 0 || saved >= LanguageNames.Length ? FluxLanguage.Japanese : (FluxLanguage)saved;
            font = FontFor(Current);
            volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, volume), 0, 100);
        }
    }
}
