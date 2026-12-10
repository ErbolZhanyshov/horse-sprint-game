using UnityEngine;

/// <summary>
/// Phase 7 — Per-instance Horse Coat & Rider Outfit Color Identity Controller.
///
/// Associates strictly with the existing HorseLaneIdentity (laneIndex + 1 -> Horse 1..10)
/// and applies per-instance variant textures via MaterialPropertyBlock (_BaseMap / _MainTex / _Smoothness).
///
/// Safety guarantees:
///   - NEVER modifies shared Mat_NewHorse.mat or Mat_KyrgyzRider.mat
///   - NEVER modifies NewHorse_With_Rider.prefab or single-horse scenes
///   - NEVER touches KyrgyzReins_3D, BitRing, bones, meshes, or animations
///   - Zero duplicated material assets; mobile-friendly per-instance override
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class HorseColorAppearanceController : MonoBehaviour
{
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    [Header("Color Configuration")]
    public HorseColorIdentityConfig colorConfig;

    [Header("Auto-Resolved References")]
    public HorseLaneIdentity laneIdentity;
    public Renderer horseBodyRenderer;
    public Renderer riderBodyRenderer;

    [Header("Applied Identity (Read-Only)")]
    public int resolvedHorseNumber;
    public string appliedHorseCoat;
    public string appliedRiderOutfit;

    private MaterialPropertyBlock _horseMpb;
    private MaterialPropertyBlock _riderMpb;

    void OnEnable()
    {
        ApplyAppearance();
    }

    void Start()
    {
        ApplyAppearance();
    }

    void OnValidate()
    {
        ApplyAppearance();
    }

    public void ResolveRenderers()
    {
        if (laneIdentity == null)
            laneIdentity = GetComponent<HorseLaneIdentity>();

        if (horseBodyRenderer != null && riderBodyRenderer != null)
            return;

        var renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;

            // Explicitly ignore reins and bit rings so tack stays 100% untouched
            string goName = r.gameObject.name;
            if (goName.Contains("Rein") || goName.Contains("BitRing"))
                continue;

            var mat = r.sharedMaterial;
            string matName = mat != null ? mat.name : "";

            if (horseBodyRenderer == null && (matName.Contains("NewHorse") || IsChildOfNamed(r.transform, "NewHorse_Model")))
            {
                horseBodyRenderer = r;
            }
            else if (riderBodyRenderer == null && (matName.Contains("KyrgyzRider") || IsChildOfNamed(r.transform, "NewRider_Model")))
            {
                riderBodyRenderer = r;
            }
        }
    }

    private static bool IsChildOfNamed(Transform t, string ancestorName)
    {
        while (t != null)
        {
            if (t.name == ancestorName) return true;
            t = t.parent;
        }
        return false;
    }

    public bool ApplyAppearance()
    {
        ResolveRenderers();
        if (colorConfig == null || laneIdentity == null)
            return false;

        resolvedHorseNumber = laneIdentity.laneIndex + 1;
        var profile = colorConfig.GetProfileForHorse(resolvedHorseNumber);
        if (profile == null)
            return false;

        bool applied = false;

        if (horseBodyRenderer != null && profile.horseCoatTexture != null)
        {
            if (_horseMpb == null) _horseMpb = new MaterialPropertyBlock();
            horseBodyRenderer.GetPropertyBlock(_horseMpb);
            _horseMpb.SetTexture(BaseMapId, profile.horseCoatTexture);
            _horseMpb.SetTexture(MainTexId, profile.horseCoatTexture);
            _horseMpb.SetFloat(SmoothnessId, profile.horseCoatSmoothness);
            horseBodyRenderer.SetPropertyBlock(_horseMpb);
            appliedHorseCoat = profile.horseCoatName;
            applied = true;
        }

        if (riderBodyRenderer != null && profile.riderOutfitTexture != null)
        {
            if (_riderMpb == null) _riderMpb = new MaterialPropertyBlock();
            riderBodyRenderer.GetPropertyBlock(_riderMpb);
            _riderMpb.SetTexture(BaseMapId, profile.riderOutfitTexture);
            _riderMpb.SetTexture(MainTexId, profile.riderOutfitTexture);
            _riderMpb.SetFloat(SmoothnessId, profile.riderClothSmoothness);
            riderBodyRenderer.SetPropertyBlock(_riderMpb);
            appliedRiderOutfit = profile.riderOutfitName;
            applied = true;
        }

        return applied;
    }
}
