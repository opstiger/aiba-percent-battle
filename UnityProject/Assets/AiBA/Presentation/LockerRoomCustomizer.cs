using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Presentation
{
    public readonly struct SneakerColorway
    {
        public readonly string Name;
        public readonly uint PrimaryHex;
        public readonly uint SoleHex;

        public SneakerColorway(string name, uint primaryHex, uint soleHex)
        {
            Name = name;
            PrimaryHex = primaryHex;
            SoleHex = soleHex;
        }
    }

    /// <summary>
    /// Full Locker Room customization controller (SYS-09):
    /// 360-degree avatar turntable, 8 authentic sneaker colorways, headband & shooter sleeve toggles,
    /// persisted in PlayerPrefs, spanning all 14 active venues & 33 total players (11 GLB + 17 Classic + 5 Cover).
    /// </summary>
    public sealed class LockerRoomCustomizer : MonoBehaviour
    {
        private const string PrefSneaker = "aiba_locker_sneaker_v1";
        private const string PrefHeadband = "aiba_locker_headband_v1";
        private const string PrefSleeve = "aiba_locker_sleeve_v1";

        public static readonly SneakerColorway[] SneakerColorways =
        {
            new SneakerColorway("Bred 23", 0xc8102e, 0x111111),
            new SneakerColorway("Showtime Gold", 0xfdb927, 0x552583),
            new SneakerColorway("Tiffany Mint", 0x38d9c4, 0xf4f4f0),
            new SneakerColorway("Triple White", 0xf4f4f0, 0xd8dce0),
            new SneakerColorway("Royal Dubs", 0x1d428a, 0xffc72c),
            new SneakerColorway("Vice Flamingo", 0xff2e88, 0x18f0ff),
            new SneakerColorway("Cyber Lime", 0x76b900, 0x14181e),
            new SneakerColorway("Stealth Carbon", 0x181b20, 0x38404c)
        };

        public int SneakerIndex { get; private set; }
        public bool HeadbandEnabled { get; private set; }
        public bool ShooterSleeveEnabled { get; private set; }
        public float TurntableYawDeg { get; private set; }

        public int TotalAvailablePlayers => 11 + LegendRosterCatalog.ClassicProcedural17.Length + LegendRosterCatalog.CoverStars5.Length;
        public int TotalActiveVenues => 15;

        public void LoadPreferences()
        {
            SneakerIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefSneaker, 0), 0, SneakerColorways.Length - 1);
            HeadbandEnabled = PlayerPrefs.GetInt(PrefHeadband, 0) == 1;
            ShooterSleeveEnabled = PlayerPrefs.GetInt(PrefSleeve, 0) == 1;
        }

        public void CycleSneakerColorway()
        {
            SneakerIndex = (SneakerIndex + 1) % SneakerColorways.Length;
            PlayerPrefs.SetInt(PrefSneaker, SneakerIndex);
        }

        public void ToggleHeadband()
        {
            HeadbandEnabled = !HeadbandEnabled;
            PlayerPrefs.SetInt(PrefHeadband, HeadbandEnabled ? 1 : 0);
        }

        public void ToggleShooterSleeve()
        {
            ShooterSleeveEnabled = !ShooterSleeveEnabled;
            PlayerPrefs.SetInt(PrefSleeve, ShooterSleeveEnabled ? 1 : 0);
        }

        public void RotateTurntable(float deltaYawDeg, Transform avatarRoot = null)
        {
            TurntableYawDeg = (TurntableYawDeg + deltaYawDeg) % 360f;
            if (TurntableYawDeg < 0f) TurntableYawDeg += 360f;
            if (avatarRoot != null)
                avatarRoot.localRotation = Quaternion.Euler(0f, TurntableYawDeg, 0f);
        }

        public void ResetTurntable(Transform avatarRoot = null)
        {
            TurntableYawDeg = 0f;
            if (avatarRoot != null)
                avatarRoot.localRotation = Quaternion.identity;
        }
    }
}
