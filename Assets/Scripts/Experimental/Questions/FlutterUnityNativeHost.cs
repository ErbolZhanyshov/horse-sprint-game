using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 24 — Persistent Root Native Host GameObject ("FlutterUnityBridge") for real UaaL messaging.
///
/// Android native code invokes:
///   UnityPlayer.UnitySendMessage("FlutterUnityBridge", "OnFlutterMessage", json)
/// iOS native code invokes:
///   ufw.sendMessageToGOWithName("FlutterUnityBridge", functionName: "OnFlutterMessage", message: json)
///
/// Automatically binds NativeFlutterBridgeTransport onto the scene's Phase 23 FlutterUnityBridgeController
/// without overwriting an explicitly attached MockFlutterBridgeTransport during automated EditMode/PlayMode tests.
/// </summary>
[DisallowMultipleComponent]
public class FlutterUnityNativeHost : MonoBehaviour
{
    public const string GameObjectName = "FlutterUnityBridge";
    public const string IncomingMethodName = "OnFlutterMessage";

    private static FlutterUnityNativeHost _instance;
    public static FlutterUnityNativeHost Instance => _instance;

    private readonly Queue<string> _pendingMessages = new Queue<string>();
    private NativeFlutterBridgeTransport _nativeTransport;
    private DesktopIpcFlutterBridgeTransport _desktopTransport;
    private IFlutterBridgeTransport _activeHostTransport;
    private FlutterUnityBridgeController _boundController;
    private bool _announcedReadyForCurrentController;
    private bool _sceneStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureHostExistsOnLaunch()
    {
        if (_instance != null) return;

        var existing = FindAnyObjectByType<FlutterUnityNativeHost>();
        if (existing != null)
        {
            existing.gameObject.name = GameObjectName;
            return;
        }

        var go = new GameObject(GameObjectName);
        go.AddComponent<FlutterUnityNativeHost>();
    }

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        gameObject.name = GameObjectName;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        _nativeTransport = new NativeFlutterBridgeTransport();
#if UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_EDITOR
        _desktopTransport = DesktopIpcFlutterBridgeTransport.TryCreateFromCommandLineArgs();
        if (_desktopTransport != null)
        {
            _desktopTransport.Start();
            _activeHostTransport = _desktopTransport;
        }
        else
        {
            _activeHostTransport = _nativeTransport;
        }
#else
        _activeHostTransport = _nativeTransport;
#endif
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void Start()
    {
        // Defer bridge pumping until the first Update() frame so every scene MonoBehaviour's
        // Awake()/OnEnable()/Start() (including RaceFlowController & TenHorseRaceManager) completes first!
        _sceneStarted = false;
    }

    void Update()
    {
        if (!_sceneStarted)
        {
            _sceneStarted = true;
            TryBindControllerAndFlush();
            return;
        }

        if (_boundController == null)
        {
            TryBindControllerAndFlush();
            return;
        }

        _desktopTransport?.PumpIncomingOnMainThread();
        FlushPendingMessages();
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindController();
    }

    void OnDestroy()
    {
        _desktopTransport?.Dispose();
        _desktopTransport = null;
        if (_instance == this)
            _instance = null;
    }

    void OnApplicationQuit()
    {
        _desktopTransport?.Dispose();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _announcedReadyForCurrentController = false;
        _sceneStarted = false;
    }

    /// <summary>
    /// Universal UnitySendMessage target called by Android & iOS native bridges.
    /// Safe to call even if FlutterUnityBridgeController hasn't finished initializing yet.
    /// </summary>
    public void OnFlutterMessage(string envelopeJson)
    {
        if (string.IsNullOrWhiteSpace(envelopeJson))
            return;

        if (!_sceneStarted)
        {
            _pendingMessages.Enqueue(envelopeJson);
            return;
        }

        if (_boundController == null)
            TryBindControllerAndFlush();

        if (_boundController == null)
        {
            _pendingMessages.Enqueue(envelopeJson);
            return;
        }

        if (_boundController.ActiveTransport == _nativeTransport && _nativeTransport != null)
            _nativeTransport.DispatchIncomingFromNative(envelopeJson);
        else
            _boundController.ReceiveMessageFromFlutter(envelopeJson);
    }

    /// <summary>
    /// Can be called from in-game UI buttons to exit cleanly back to Flutter.
    /// </summary>
    public void ExitToFlutter(string reason = "teacher_exit")
    {
        if (_boundController != null)
            _boundController.RequestReturnToFlutter(reason);
        else if (_desktopTransport != null)
            _desktopTransport.NotifyNativeHostClose(reason);
        else
            _nativeTransport?.NotifyNativeHostClose(reason);
    }

    public bool TryBindControllerAndFlush()
    {
        var controller = FindAnyObjectByType<FlutterUnityBridgeController>();
        if (controller == null)
            return false;

        if (_boundController != controller)
        {
            UnbindController();
            _boundController = controller;
            _announcedReadyForCurrentController = false;

            // Only attach host transport if no custom/test transport is already attached
            if (_boundController.ActiveTransport == null)
            {
                if (_activeHostTransport == null)
                {
                    if (_nativeTransport == null)
                        _nativeTransport = new NativeFlutterBridgeTransport();
                    _activeHostTransport = _nativeTransport;
                }
                _boundController.AttachTransport(_activeHostTransport);
            }

            _boundController.OnCloseUnityRequested += HandleCloseUnityRequested;
        }

        if (!_announcedReadyForCurrentController)
        {
            _announcedReadyForCurrentController = true;
            _boundController.NotifyUnityReady();
        }

        _desktopTransport?.PumpIncomingOnMainThread();
        FlushPendingMessages();
        return true;
    }

    private void FlushPendingMessages()
    {
        if (_boundController == null) return;
        while (_pendingMessages.Count > 0)
        {
            string json = _pendingMessages.Dequeue();
            if (_boundController.ActiveTransport == _nativeTransport && _nativeTransport != null)
                _nativeTransport.DispatchIncomingFromNative(json);
            else
                _boundController.ReceiveMessageFromFlutter(json);
        }
    }

    private void UnbindController()
    {
        if (_boundController != null)
        {
            _boundController.OnCloseUnityRequested -= HandleCloseUnityRequested;
            if (_boundController.ActiveTransport == _activeHostTransport)
                _boundController.DetachTransport();
            _boundController = null;
        }
    }

    private void HandleCloseUnityRequested(string reason)
    {
        if (_desktopTransport != null)
            _desktopTransport.NotifyNativeHostClose(reason);
        else
            _nativeTransport?.NotifyNativeHostClose(reason);
    }
}
