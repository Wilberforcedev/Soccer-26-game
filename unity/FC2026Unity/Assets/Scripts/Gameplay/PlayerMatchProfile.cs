using System;

namespace FC2026.Gameplay
{
    [Flags]
    public enum PlayerPlayStyle
    {
        None = 0,
        Rapid = 1 << 0,
        Technical = 1 << 1,
        FinesseShot = 1 << 2,
        Intercept = 1 << 3,
        Aerial = 1 << 4,
        PingedPass = 1 << 5
    }

    /// <summary>Assigns lightweight specialties when a player's core ratings support them.</summary>
    public static class PlayerPlayStyles
    {
        public static PlayerPlayStyle FromRatings(
            float heightScale, float shooting, float passing, float defending,
            float physical, float agility, float dribbling, float pace)
        {
            // A player can earn several styles. Each threshold adds a flag without replacing earlier ones.
            var styles = PlayerPlayStyle.None;
            if (pace >= 0.82f)
                styles |= PlayerPlayStyle.Rapid;
            if (agility >= 0.78f && dribbling >= 0.78f)
                styles |= PlayerPlayStyle.Technical;
            if (shooting >= 0.81f)
                styles |= PlayerPlayStyle.FinesseShot;
            if (defending >= 0.82f)
                styles |= PlayerPlayStyle.Intercept;
            if (physical >= 0.82f && heightScale >= 0.98f)
                styles |= PlayerPlayStyle.Aerial;
            if (passing >= 0.82f)
                styles |= PlayerPlayStyle.PingedPass;
            return styles;
        }

        public static bool Has(this PlayerPlayStyle styles, PlayerPlayStyle style) =>
            (styles & style) != 0;

        public static string ToDisplayNames(this PlayerPlayStyle styles)
        {
            var names = new System.Collections.Generic.List<string>();
            if (styles.Has(PlayerPlayStyle.Rapid))
                names.Add("Rapid");
            if (styles.Has(PlayerPlayStyle.Technical))
                names.Add("Technical");
            if (styles.Has(PlayerPlayStyle.FinesseShot))
                names.Add("Finesse Shot");
            if (styles.Has(PlayerPlayStyle.Intercept))
                names.Add("Intercept");
            if (styles.Has(PlayerPlayStyle.Aerial))
                names.Add("Aerial");
            if (styles.Has(PlayerPlayStyle.PingedPass))
                names.Add("Pinged Pass");
            return string.Join(" · ", names);
        }
    }

    /// <summary>
    /// Carries a generated player's match attributes and appearance as one profile.
    /// </summary>
    public readonly struct PlayerMatchProfile
    {
        public float HeightScale { get; }
        public float WidthScale { get; }
        public float Shooting { get; }
        public float Passing { get; }
        public float Defending { get; }
        public float Pace { get; }
        public float Physical { get; }
        public float Balance { get; }
        public float Agility { get; }
        public float Dribbling { get; }
        public int SkinTone { get; }
        public int HairColor { get; }
        public int HairStyle { get; }
        public int FaceVariant { get; }
        public int ShirtNumber { get; }
        public bool LeftFooted { get; }

        public PlayerMatchProfile(
            float heightScale,
            float widthScale,
            float shooting,
            float passing,
            float defending,
            float pace,
            float physical,
            float balance,
            float agility,
            float dribbling,
            int skinTone,
            int hairColor,
            int faceVariant,
            bool leftFooted,
            int shirtNumber = 0,
            int hairStyle = -1)
        {
            HeightScale = heightScale;
            WidthScale = widthScale;
            Shooting = shooting;
            Passing = passing;
            Defending = defending;
            Pace = pace;
            Physical = physical;
            Balance = balance;
            Agility = agility;
            Dribbling = dribbling;
            SkinTone = skinTone;
            HairColor = hairColor;
            HairStyle = hairStyle;
            FaceVariant = faceVariant;
            LeftFooted = leftFooted;
            ShirtNumber = shirtNumber;
        }
    }
}
