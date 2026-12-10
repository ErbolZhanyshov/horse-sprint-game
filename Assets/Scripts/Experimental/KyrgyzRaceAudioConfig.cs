using UnityEngine;

/// <summary>
/// Phase 18 — Complete Mobile-Optimized Audio Asset & Mixing Configuration for Kyrgyz At Chabysh.
///
/// Reuses & extends the Final Polish KyrgyzRaceAudioConfig with:
///   - Main Kyrgyz Music (masBotoi.mp3) with state-aware smooth volume transitions
///   - Race Event Cues (Countdown, Start Horn, Transition, Finish Bell, Winner Fanfare, Launch Neigh)
///   - Environmental Ambience (Mountain Steppe Wind, Dynamic Festival Crowd + Bursts, 3D Kazan Fire)
///   - Sparing Wildlife Audio (Racing Taigan bark/pant, Flying Golden Eagle wing-flaps & rare cry)
/// </summary>
[CreateAssetMenu(fileName = "KyrgyzRaceAudioConfig", menuName = "KyrgyzHorseRacing/Race Audio Config")]
public class KyrgyzRaceAudioConfig : ScriptableObject
{
    [Header("1. Main Background Music (masBotoi.mp3)")]
    [Tooltip("Main Kyrgyz traditional background music (masBotoi.mp3 — looping with smooth state fades).")]
    public AudioClip mainMusicClip;
    [Range(0f, 1f)] public float musicReadyVolume = 0.24f;
    [Range(0f, 1f)] public float musicCountdownVolume = 0.14f;
    [Range(0f, 1f)] public float musicRacingVolume = 0.34f;
    [Range(0f, 1f)] public float musicCelebrationDuckVolume = 0.18f;
    [Range(0f, 1f)] public float musicFinalRankingsVolume = 0.30f;
    [Tooltip("Pause music cleanly when the game is Paused (if false, ducks quietly instead).")]
    public bool pauseMusicOnGamePause = true;
    [Tooltip("Smooth music volume fade speed (units per second).")]
    public float musicFadeSpeed = 0.85f;

    [Header("2. Race Event One-Shot Clips")]
    [Tooltip("Countdown tick cues (3, 2, 1).")]
    public AudioClip[] countdownTickClips;
    [Tooltip("Traditional race start signal (kerney horn) on GO!.")]
    public AudioClip raceStartSignalClip;
    [Tooltip("Subtle transition swoosh on race launch / cinematic transitions.")]
    public AudioClip raceTransitionClip;
    [Tooltip("Subtle stallion neigh accent on GO! launch.")]
    public AudioClip horseLaunchNeighClip;
    [Tooltip("Finish-line crossing bell/horn when the 1st-place horse crosses Мара.")]
    public AudioClip finishLineSignalClip;
    [Tooltip("Celebratory victory fanfare during Winner Celebration.")]
    public AudioClip winnerCelebrationFanfareClip;

    [Header("3. Ambient & Environmental Loops")]
    [Tooltip("Open Tien Shan mountain steppe wind loop.")]
    public AudioClip steppeWindLoopClip;
    [Tooltip("Festival crowd murmur/ambience bed (scales with RaceIntensity01 & crowd hub proximity).")]
    public AudioClip crowdAmbienceLoopClip;
    [Tooltip("Non-repeating crowd cheering & applause bursts.")]
    public AudioClip[] crowdCheerBurstClips;
    [Tooltip("Crackling Kazan campfire ambience (3D spatialized to nearest Start/Finish Kazan).")]
    public AudioClip kazanFireLoopClip;

    [Header("4. Wildlife Audio (Sparing & State-Synchronized — Zero Spam!)")]
    [Tooltip("Natural Taigan dog bark (played sparingly on Launch/Finish & rare race moments).")]
    public AudioClip taiganBarkClip;
    [Tooltip("Subtle Taigan running pant loop (heard softly only when camera is close during Racing).")]
    public AudioClip taiganRunningPantClip;
    [Tooltip("Natural eagle wing-flap whoosh (plays ONLY when an eagle is airborne & actively flapping nearby).")]
    public AudioClip eagleWingFlapClip;
    [Tooltip("Rare majestic Golden Eagle cry (played sparingly on Takeoff / FinishingPass).")]
    public AudioClip eagleCallClip;

    [Header("5. Balanced Master & Layer Volumes (Mobile Mix)")]
    [Range(0f, 1f)] public float masterVolume = 0.88f;
    [Range(0f, 1f)] public float sfxCueVolume = 0.78f;
    [Range(0f, 1f)] public float windBaseVolume = 0.14f;
    [Range(0f, 1f)] public float windGustBoost = 0.12f;
    [Range(0f, 1f)] public float crowdBaseVolume = 0.10f;
    [Range(0f, 1f)] public float crowdMaxIntensityVolume = 0.44f;
    [Range(0f, 1f)] public float crowdBurstVolume = 0.56f;
    [Range(0f, 1f)] public float kazanMaxVolume = 0.34f;
    [Range(0f, 1f)] public float taiganBarkVolume = 0.34f;
    [Range(0f, 1f)] public float taiganPantMaxVolume = 0.12f;
    [Range(0f, 1f)] public float eagleFlapMaxVolume = 0.24f;
    [Range(0f, 1f)] public float eagleCallVolume = 0.22f;

    [Header("6. Spatial Distance, Cooldowns & Mobile Pooling")]
    [Range(2, 8)] public int oneShotPoolSize = 5;
    public float kazanMinDistance = 3.5f;
    public float kazanMaxDistance = 38.0f;
    public float crowdHubFullRadius = 80.0f;
    public float crowdHubFadeRadius = 250.0f;
    public float eagleMaxAudibleDistance = 75.0f;
    public float taiganPantMaxDistance = 24.0f;
    public float minSecondsBetweenTaiganBarks = 34.0f;
    public float minSecondsBetweenEagleFlaps = 2.1f;
    public float minSecondsBetweenEagleCalls = 42.0f;
    [Range(0f, 0.12f)] public float oneShotPitchJitter = 0.04f;

    public int CountAssignedClips()
    {
        int c = 0;
        if (mainMusicClip != null) c++;
        if (HasAnyClip(countdownTickClips)) c++;
        if (raceStartSignalClip != null) c++;
        if (raceTransitionClip != null) c++;
        if (horseLaunchNeighClip != null) c++;
        if (finishLineSignalClip != null) c++;
        if (winnerCelebrationFanfareClip != null) c++;
        if (steppeWindLoopClip != null) c++;
        if (crowdAmbienceLoopClip != null) c++;
        if (HasAnyClip(crowdCheerBurstClips)) c++;
        if (kazanFireLoopClip != null) c++;
        if (taiganBarkClip != null) c++;
        if (taiganRunningPantClip != null) c++;
        if (eagleWingFlapClip != null) c++;
        if (eagleCallClip != null) c++;
        return c;
    }

    public int TotalAudioSlotCategories => 15;

    public static bool HasAnyClip(AudioClip[] arr)
    {
        if (arr == null) return false;
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != null) return true;
        return false;
    }
}
