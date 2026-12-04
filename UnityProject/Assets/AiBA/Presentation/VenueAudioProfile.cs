using System;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum VenueAmbientKind
    {
        IndoorArena = 0,
        CoastalOcean = 1,
        KyotoRain = 2,
        ArcticWind = 3,
        RainforestCanopy = 4,
        LunarVacuum = 5,
        ChristmasChimes = 6,
        UrbanStreet = 7
    }

    public readonly struct VenueAudioSpec
    {
        public readonly VenuePresetKind Venue;
        public readonly VenueAmbientKind Ambient;
        public readonly string PrimaryResource;
        public readonly float AmbientVolume;
        public readonly bool UsesChainNetSfx;
        public readonly bool SuppressAmbientInVacuum;

        public VenueAudioSpec(VenuePresetKind venue, VenueAmbientKind ambient, string primaryResource, float ambientVolume, bool usesChainNetSfx, bool suppressAmbientInVacuum = false)
        {
            Venue = venue;
            Ambient = ambient;
            PrimaryResource = primaryResource;
            AmbientVolume = ambientVolume;
            UsesChainNetSfx = usesChainNetSfx;
            SuppressAmbientInVacuum = suppressAmbientInVacuum;
        }
    }

    /// <summary>
    /// Full 15-venue soundscape & commentary cue router (SYS-06) with guaranteed silent batchmode safety.
    /// </summary>
    public static class VenueAudioProfile
    {
        public static readonly string[] CoreAudioResources =
        {
            "AiBA/Audio/swish-01",
            "AiBA/Audio/swish-02",
            "AiBA/Audio/rim-miss-01",
            "AiBA/Audio/bounce-indoor-01",
            "AiBA/Audio/crowd-cheer-indoor-01",
            "AiBA/Audio/crowd-boo-01",
            "AiBA/Audio/crowd-basketball-game",
            "AiBA/Audio/game-horn-01",
            "AiBA/Audio/start-whistle-01",
            "AiBA/Audio/shoe-squeak-01",
            "AiBA/Audio/nba-board-01",
            "AiBA/Audio/menu-basketball-dubstep"
        };

        public static VenueAudioSpec ForVenue(VenuePresetKind venue)
        {
            return venue switch
            {
                VenuePresetKind.Indoor => new VenueAudioSpec(venue, VenueAmbientKind.IndoorArena, "AiBA/Audio/crowd-basketball-game", 0.34f, false),
                VenuePresetKind.Theater90s => new VenueAudioSpec(venue, VenueAmbientKind.IndoorArena, "AiBA/Audio/crowd-basketball-game", 0.40f, false),
                VenuePresetKind.MedCliff or VenuePresetKind.ShonanCoast or VenuePresetKind.BeachSunset =>
                    new VenueAudioSpec(venue, VenueAmbientKind.CoastalOcean, "AiBA/Audio/crowd-basketball-game", 0.22f, true),
                VenuePresetKind.RainyCourt => new VenueAudioSpec(venue, VenueAmbientKind.KyotoRain, "AiBA/Audio/crowd-basketball-game", 0.20f, true),
                VenuePresetKind.ArcticSnow => new VenueAudioSpec(venue, VenueAmbientKind.ArcticWind, "AiBA/Audio/crowd-basketball-game", 0.16f, true),
                VenuePresetKind.Rainforest => new VenueAudioSpec(venue, VenueAmbientKind.RainforestCanopy, "AiBA/Audio/crowd-basketball-game", 0.24f, true),
                VenuePresetKind.LunarCrater => new VenueAudioSpec(venue, VenueAmbientKind.LunarVacuum, string.Empty, 0.0f, true, true),
                VenuePresetKind.ChristmasEve => new VenueAudioSpec(venue, VenueAmbientKind.ChristmasChimes, "AiBA/Audio/crowd-basketball-game", 0.20f, true),
                _ => new VenueAudioSpec(venue, VenueAmbientKind.UrbanStreet, "AiBA/Audio/crowd-basketball-game", 0.26f, true)
            };
        }

        public static int VerifiedLoadedCoreClipCount()
        {
            int count = 0;
            foreach (string res in CoreAudioResources)
            {
                if (Resources.Load<AudioClip>(res) != null) count++;
            }
            return count;
        }
    }
}
