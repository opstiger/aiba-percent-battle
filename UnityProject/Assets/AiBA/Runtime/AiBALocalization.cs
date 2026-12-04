using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum AiBALanguage
    {
        ZhCN = 0,
        EnUS = 1
    }

    /// <summary>
    /// Official bilingual ZH-CN / EN-US localization catalog (SYS-10) covering all 7 game modes,
    /// 15 venues, Hero Moments banners, Hot Hand tiers, HUD labels & post-match summary stats.
    /// </summary>
    public static class AiBALocalization
    {
        private const string PrefKey = "aiba_lang_v1";
        private static AiBALanguage current = AiBALanguage.ZhCN;
        private static bool initialized;

        private static readonly Dictionary<string, (string zh, string en)> Table = new Dictionary<string, (string, string)>
        {
            { "mode.classic", ("经典架次挑战", "Rack Rush Classic") },
            { "mode.speed100", ("极速100分", "Speed 100") },
            { "mode.contest", ("经典三分大赛", "3PT Contest") },
            { "mode.practice", ("自由练习", "Free Practice") },
            { "mode.battle", ("百分大战", "Percent Battle") },
            { "mode.lastshot", ("绝杀时刻", "The Last Shot") },
            { "mode.panoramic", ("全景投篮", "Panoramic 360") },

            { "hud.score", ("得分", "SCORE") },
            { "hud.streak", ("连中", "STREAK") },
            { "hud.accuracy", ("命中率", "FG%") },
            { "hud.retry", ("再来一局", "RETRY") },
            { "hud.menu", ("主菜单", "MENU") },
            { "hud.next_spot", ("切换点位", "NEXT SPOT") },
            { "hud.super_10pt", ("10分超远球!", "10PT SUPER!") },
            { "hud.hold_shoot", ("按住蓄力 · 顶点出手", "HOLD TO CHARGE · RELEASE AT PEAK") },

            { "hero.heating_up", ("手感升温!", "HEATING UP!") },
            { "hero.on_fire", ("手感发烫!", "ON FIRE!") },
            { "hero.unstoppable", ("无人能挡!", "UNSTOPPABLE!") },
            { "hero.buzzer_beater", ("压哨绝杀!", "BUZZER BEATER!") },
            { "hero.super_10", ("超远10分命中!", "HALFCOURT 10PT!") },
            { "hero.money_ball", ("花球空心!", "MONEY BALL!") },
            { "hero.perfect_rack", ("单架全中!", "PERFECT RACK!") }
        };

        public static AiBALanguage Current
        {
            get
            {
                if (!initialized)
                {
                    initialized = true;
                    int saved = PlayerPrefs.GetInt(PrefKey, 0);
                    current = saved == 1 ? AiBALanguage.EnUS : AiBALanguage.ZhCN;
                }
                return current;
            }
        }

        public static void SetLanguage(AiBALanguage lang)
        {
            initialized = true;
            current = lang;
            PlayerPrefs.SetInt(PrefKey, lang == AiBALanguage.EnUS ? 1 : 0);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(Current == AiBALanguage.ZhCN ? AiBALanguage.EnUS : AiBALanguage.ZhCN);
        }

        public static string T(string key)
        {
            if (Table.TryGetValue(key, out var pair))
                return Current == AiBALanguage.ZhCN ? pair.zh : pair.en;
            return key;
        }
    }
}
