namespace AiBA.Gameplay
{
    public enum HotHandTier
    {
        None = 0,
        HeatingUp = 1,   // 3+ makes in a row
        OnFire = 2,      // 5+ makes in a row (flaming ball aura + crowd roar)
        Unstoppable = 3  // 8+ makes in a row
    }

    public enum HeroMomentKind
    {
        None = 0,
        HeatingUp = 1,
        OnFire = 2,
        Unstoppable = 3,
        MoneyBallSwish = 4,
        HalfcourtSuper10 = 5,
        BuzzerBeater = 6,
        PerfectRack = 7
    }

    /// <summary>
    /// Tracks Hot Hand streak tiers and classifies Hero Moments for HUD banners,
    /// crowd cheer wave triggers & iOS haptic celebration bursts (SYS-10).
    /// </summary>
    public sealed class HotHandAndHeroMoments
    {
        public int CurrentStreak { get; private set; }
        public int BestStreak { get; private set; }
        public HotHandTier ActiveTier { get; private set; }
        public HeroMomentKind LastHeroMoment { get; private set; }
        public string LastLocalizationKey { get; private set; } = string.Empty;

        public void Reset()
        {
            CurrentStreak = 0;
            BestStreak = 0;
            ActiveTier = HotHandTier.None;
            LastHeroMoment = HeroMomentKind.None;
            LastLocalizationKey = string.Empty;
        }

        public HeroMomentKind RecordShot(bool made, bool isMoneyBall = false, bool isSuper10 = false, bool isBuzzerBeater = false, bool isPerfectRack = false)
        {
            if (!made)
            {
                CurrentStreak = 0;
                ActiveTier = HotHandTier.None;
                LastHeroMoment = HeroMomentKind.None;
                LastLocalizationKey = string.Empty;
                return HeroMomentKind.None;
            }

            CurrentStreak++;
            if (CurrentStreak > BestStreak) BestStreak = CurrentStreak;

            HotHandTier prevTier = ActiveTier;
            ActiveTier = CurrentStreak >= 8 ? HotHandTier.Unstoppable
                : (CurrentStreak >= 5 ? HotHandTier.OnFire
                : (CurrentStreak >= 3 ? HotHandTier.HeatingUp : HotHandTier.None));

            if (isBuzzerBeater) return Emit(HeroMomentKind.BuzzerBeater, "hero.buzzer_beater");
            if (isSuper10) return Emit(HeroMomentKind.HalfcourtSuper10, "hero.super_10");
            if (isPerfectRack) return Emit(HeroMomentKind.PerfectRack, "hero.perfect_rack");
            if (ActiveTier != prevTier)
            {
                if (ActiveTier == HotHandTier.Unstoppable) return Emit(HeroMomentKind.Unstoppable, "hero.unstoppable");
                if (ActiveTier == HotHandTier.OnFire) return Emit(HeroMomentKind.OnFire, "hero.on_fire");
                if (ActiveTier == HotHandTier.HeatingUp) return Emit(HeroMomentKind.HeatingUp, "hero.heating_up");
            }
            if (isMoneyBall) return Emit(HeroMomentKind.MoneyBallSwish, "hero.money_ball");

            LastHeroMoment = HeroMomentKind.None;
            LastLocalizationKey = string.Empty;
            return HeroMomentKind.None;
        }

        private HeroMomentKind Emit(HeroMomentKind kind, string locKey)
        {
            LastHeroMoment = kind;
            LastLocalizationKey = locKey;
            return kind;
        }
    }
}
