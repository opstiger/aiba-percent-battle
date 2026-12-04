using System;

namespace AiBA.Gameplay
{
    public enum CourtWeatherKind
    {
        None = 0,
        Sunny = 1,
        Rain = 2,
        Snow = 3,
        LunarVacuum = 4
    }

    /// <summary>
    /// Exact code-level 1:1 port of frozen web v2.49.16 src/config.js WEATHER_SHOT_MODIFIERS
    /// + outdoor hard-rim / chain-net & Lunar 1/6G low-gravity flight modifiers (SYS-11).
    /// </summary>
    public readonly struct VenuePhysicsProfile
    {
        public readonly string VenueId;
        public readonly CourtWeatherKind Weather;
        public readonly bool IsOutdoorHardRim;
        public readonly double IdealPowerBias;
        public readonly double NoiseMin;
        public readonly double NoiseMax;
        public readonly double GravityScale;
        public readonly double FlightTimeMultiplier;
        public readonly double RimRestitutionScale;

        public VenuePhysicsProfile(
            string venueId,
            CourtWeatherKind weather,
            bool isOutdoorHardRim,
            double idealPowerBias,
            double noiseMin,
            double noiseMax,
            double gravityScale,
            double flightTimeMultiplier,
            double rimRestitutionScale)
        {
            VenueId = venueId;
            Weather = weather;
            IsOutdoorHardRim = isOutdoorHardRim;
            IdealPowerBias = idealPowerBias;
            NoiseMin = noiseMin;
            NoiseMax = noiseMax;
            GravityScale = gravityScale;
            FlightTimeMultiplier = flightTimeMultiplier;
            RimRestitutionScale = rimRestitutionScale;
        }

        public double EffectiveIdealPower(double baseIdealPower, double unitRandom01, bool withNoise)
        {
            double noise = (withNoise && NoiseMax > NoiseMin)
                ? NoiseMin + (NoiseMax - NoiseMin) * Math.Max(0.0, Math.Min(1.0, unitRandom01))
                : 0.0;
            double v = baseIdealPower + IdealPowerBias + noise;
            return v < 0.0 ? 0.0 : (v > 99.0 ? 99.0 : v);
        }
    }

    public static class CourtPhysicsModifiers
    {
        public static readonly VenuePhysicsProfile IndoorStandard = new VenuePhysicsProfile(
            "indoor", CourtWeatherKind.None, false, 0.0, 0.0, 0.0, 1.0, 1.0, 1.0);

        public static readonly VenuePhysicsProfile OutdoorSunnyHardRim = new VenuePhysicsProfile(
            "outdoorSunny", CourtWeatherKind.Sunny, true, 0.0, 0.0, 0.0, 1.0, 1.0, 1.18);

        public static readonly VenuePhysicsProfile KyotoRain = new VenuePhysicsProfile(
            "rainyCourt", CourtWeatherKind.Rain, true, 3.5, -1.0, 1.5, 1.0, 1.03, 1.14);

        public static readonly VenuePhysicsProfile WinterSnow = new VenuePhysicsProfile(
            "christmasEve", CourtWeatherKind.Snow, true, 0.0, 0.0, 0.0, 1.0, 1.02, 1.15);

        public static readonly VenuePhysicsProfile LunarLowGravity = new VenuePhysicsProfile(
            "lunarCrater", CourtWeatherKind.LunarVacuum, true, -6.0, 0.0, 0.0, 0.165, 1.55, 1.12);

        public static VenuePhysicsProfile ForVenueId(string venueId)
        {
            return venueId switch
            {
                "indoor" or "theater90s" => IndoorStandard,
                "rainyCourt" => KyotoRain,
                "christmasEve" or "arcticSnow" => WinterSnow,
                "lunarCrater" => LunarLowGravity,
                _ => OutdoorSunnyHardRim
            };
        }
    }
}
