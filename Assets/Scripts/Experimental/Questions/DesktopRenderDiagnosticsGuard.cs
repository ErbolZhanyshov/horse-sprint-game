using System;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Concise runtime rendering diagnostics and failure-only visual fallback for desktop standalone builds.
///
/// - Logs startup scene, active camera, render pipeline, graphics API, and frame-render verification once.
/// - Never spams Player.log.
/// - Never alters or obscures normal 3D gameplay; only renders a diagnostic IMGUI panel if URP fails to
///   render frames or no active camera is present after startup.
/// </summary>
[DisallowMultipleComponent]
public sealed class DesktopRenderDiagnosticsGuard : MonoBehaviour
{
    private static DesktopRenderDiagnosticsGuard _instance;

    private int _renderedFrameCount;
    private float _startupTime;
    private bool _loggedInitialSummary;
    private bool _loggedHealthCheck;
    private bool _pipelineFatalErrorDetected;
    private string _firstFatalRenderError = string.Empty;
    private string _diagnosticSummary = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallGuard()
    {
        if (_instance != null) return;
        var go = new GameObject("_DesktopRenderDiagnosticsGuard");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<DesktopRenderDiagnosticsGuard>();
    }

    private void OnEnable()
    {
        _startupTime = Time.realtimeSinceStartup;
        RenderPipelineManager.endFrameRendering += OnEndFrameRendering;
        Application.logMessageReceived += OnLogMessageReceived;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        LogStartupDiagnostics("Start");
    }

    private void OnDisable()
    {
        RenderPipelineManager.endFrameRendering -= OnEndFrameRendering;
        Application.logMessageReceived -= OnLogMessageReceived;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _loggedInitialSummary = false;
        _loggedHealthCheck = false;
        _startupTime = Time.realtimeSinceStartup;
        LogStartupDiagnostics($"SceneLoaded:{scene.name}");
    }

    private void OnEndFrameRendering(ScriptableRenderContext context, Camera[] cameras)
    {
        if (cameras != null && cameras.Length > 0)
        {
            _renderedFrameCount++;
        }
    }

    private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error)
            return;

        if (string.IsNullOrEmpty(condition))
            return;

        if (!_pipelineFatalErrorDetected &&
            (condition.IndexOf("Blitter is already initialized", StringComparison.OrdinalIgnoreCase) >= 0 ||
             condition.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0 ||
             condition.IndexOf("UniversalRenderPipeline", StringComparison.OrdinalIgnoreCase) >= 0 ||
             condition.IndexOf("CreatePipeline", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            _pipelineFatalErrorDetected = true;
            _firstFatalRenderError = condition;
        }
    }

    private void Update()
    {
        if (!_loggedInitialSummary)
        {
            LogStartupDiagnostics("FirstUpdate");
        }

        float elapsed = Time.realtimeSinceStartup - _startupTime;
        if (!_loggedHealthCheck && elapsed >= 1.5f)
        {
            _loggedHealthCheck = true;
            string report = BuildDiagnosticSnapshot("HealthCheck@1.5s");
            _diagnosticSummary = report;

            if (_renderedFrameCount > 0 && !_pipelineFatalErrorDetected && HasActiveEnabledCamera())
            {
                Debug.Log($"[RenderDiagnostics OK] {report}");
            }
            else
            {
                Debug.LogError($"[RenderDiagnostics FAILURE] {report}");
            }
        }
    }

    private void LogStartupDiagnostics(string phase)
    {
        _loggedInitialSummary = true;
        _diagnosticSummary = BuildDiagnosticSnapshot(phase);
        Debug.Log($"[RenderDiagnostics] {_diagnosticSummary}");
    }

    private bool HasActiveEnabledCamera()
    {
        if (Camera.main != null && Camera.main.isActiveAndEnabled)
            return true;

        var cams = Camera.allCameras;
        for (int i = 0; i < cams.Length; i++)
        {
            if (cams[i] != null && cams[i].isActiveAndEnabled)
                return true;
        }
        return false;
    }

    private string BuildDiagnosticSnapshot(string phase)
    {
        var scene = SceneManager.GetActiveScene();
        int qualityIdx = QualitySettings.GetQualityLevel();
        string qualityName = (qualityIdx >= 0 && qualityIdx < QualitySettings.names.Length)
            ? QualitySettings.names[qualityIdx]
            : qualityIdx.ToString();

        var rpAsset = GraphicsSettings.currentRenderPipeline;
        var rpInstance = RenderPipelineManager.currentPipeline;
        Camera mainCam = Camera.main;
        if (mainCam == null && Camera.allCamerasCount > 0)
            mainCam = Camera.allCameras[0];

        var sb = new StringBuilder(320);
        sb.Append($"phase={phase}");
        sb.Append($" | scene={scene.name} ({scene.path})");
        sb.Append($" | gfx={SystemInfo.graphicsDeviceType}/{SystemInfo.graphicsDeviceName}");
        sb.Append($" | res={Screen.width}x{Screen.height}");
        sb.Append($" | quality={qualityIdx}:{qualityName}");
        sb.Append($" | rpAsset={(rpAsset != null ? rpAsset.name : "NULL")}");
        sb.Append($" | rpInstance={(rpInstance != null ? rpInstance.GetType().Name : "NULL")}");
        sb.Append($" | renderedFrames={_renderedFrameCount}");
        sb.Append($" | allCameras={Camera.allCamerasCount}");

        if (mainCam != null)
        {
            var t = mainCam.transform;
            sb.Append($" | cam={mainCam.name}(enabled={mainCam.isActiveAndEnabled}, pos={t.position.x:F1},{t.position.y:F1},{t.position.z:F1}, rot={t.eulerAngles.x:F1},{t.eulerAngles.y:F1},{t.eulerAngles.z:F1}, clip={mainCam.nearClipPlane:F2}..{mainCam.farClipPlane:F0}, mask=0x{mainCam.cullingMask:X})");
        }
        else
        {
            sb.Append(" | cam=NONE");
        }

        if (_pipelineFatalErrorDetected)
        {
            sb.Append($" | fatalRenderError={_firstFatalRenderError}");
        }

        return sb.ToString();
    }

    private void OnGUI()
    {
        // Only display fallback diagnostics if rendering genuinely failed after startup grace window.
        float elapsed = Time.realtimeSinceStartup - _startupTime;
        bool renderFailed = _pipelineFatalErrorDetected ||
                            (elapsed >= 2.5f && (_renderedFrameCount == 0 || !HasActiveEnabledCamera()));
        if (!renderFailed) return;

        GUI.color = Color.white;
        var boxRect = new Rect(32, 32, Mathf.Min(Screen.width - 64, 780), 220);
        GUI.Box(boxRect, "At Chabysh — Rendering Diagnostic Fallback");

        var textStyle = new GUIStyle(GUI.skin.label)
        {
            wordWrap = true,
            fontSize = 14
        };
        textStyle.normal.textColor = Color.yellow;

        string message =
            "3D rendering could not initialize cleanly on this build.\n\n" +
            (_pipelineFatalErrorDetected ? $"Error: {_firstFatalRenderError}\n\n" : string.Empty) +
            $"Diagnostics: {_diagnosticSummary}";

        GUI.Label(new Rect(boxRect.x + 16, boxRect.y + 34, boxRect.width - 32, boxRect.height - 48), message, textStyle);
    }
}
