using System;
using UnityEngine;

/// <summary>
/// Serializable color identity profile for one horse-rider pair (1..10).
/// Keeps horse coat identity, rider outfit identity, and HUD swatch color synchronized
/// and ready for future Flutter/backend display without hardcoding scene object names.
/// </summary>
[Serializable]
public class HorseColorProfile
{
    [Range(1, 10)]
    public int horseNumber = 1;
    public string horseCoatName = "Black";
    public string riderOutfitName = "Crimson Red";

    [Header("HUD Synchronized Identity Colors")]
    public Color hudHorseSwatchColor = new Color(0.14f, 0.14f, 0.16f);
    public Color hudRiderColor = new Color(0.82f, 0.13f, 0.18f);

    [Header("Non-Destructive Variant Albedo Maps")]
    public Texture2D horseCoatTexture;
    public Texture2D riderOutfitTexture;

    [Header("Realistic PBR Surface Tuning (Matte/Natural Sheen)")]
    [Range(0.10f, 0.42f)]
    public float horseCoatSmoothness = 0.26f;
    [Range(0.10f, 0.30f)]
    public float riderClothSmoothness = 0.18f;

    public string RiderColorHex => "#" + ColorUtility.ToHtmlStringRGB(hudRiderColor);
    public string HorseColorHex => "#" + ColorUtility.ToHtmlStringRGB(hudHorseSwatchColor);
}

/// <summary>
/// Phase 7 — Centralized, adjustable ScriptableObject configuration for all 10 horses & riders.
/// Modifying colors here updates all 10 horses, riders, and HUD color swatches without rewriting race logic.
/// </summary>
[CreateAssetMenu(fileName = "HorseColorIdentityConfig", menuName = "KyrgyzHorseRacing/Horse Color Identity Config")]
public class HorseColorIdentityConfig : ScriptableObject
{
    public HorseColorProfile[] profiles = new HorseColorProfile[10];

    public HorseColorProfile GetProfileForHorse(int horseNumber)
    {
        if (profiles == null || profiles.Length == 0) return null;
        for (int i = 0; i < profiles.Length; i++)
        {
            if (profiles[i] != null && profiles[i].horseNumber == horseNumber)
                return profiles[i];
        }
        int idx = horseNumber - 1;
        return (idx >= 0 && idx < profiles.Length) ? profiles[idx] : null;
    }
}
