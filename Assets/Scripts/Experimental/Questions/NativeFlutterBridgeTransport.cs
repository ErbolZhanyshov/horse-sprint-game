using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Phase 24 — Real Native Mobile Transport implementing Phase 23's IFlutterBridgeTransport.
///
/// Outbound Unity -> Flutter delivery:
///   - Android (Unity as a Library): AndroidJavaClass JNI call into
///       com.example.ai_education_platform.unity.UnityBridgeReceiver.onUnityMessage(String)
///   - iOS (UnityFramework.framework): Native Objective-C++ plugin (_AEPUnitySendMessageToFlutter)
///       posting NSNotification "AEPUnityMessageToFlutter" directly to Flutter's UnityBridgePlugin.swift
///   - Editor / Desktop: Diagnostic logging (no native exception)
///
/// Inbound Flutter -> Unity delivery:
///   - Dispatched via DispatchIncomingFromNative(json) from FlutterUnityNativeHost.OnFlutterMessage(string),
///     which is invoked by UnityPlayer.UnitySendMessage (Android) and UnityFramework.sendMessageToGOWithName (iOS).
/// </summary>
public sealed class NativeFlutterBridgeTransport : IFlutterBridgeTransport
{
    public const string AndroidBridgeReceiverClass =
        "com.example.ai_education_platform.unity.UnityBridgeReceiver";

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void _AEPUnitySendMessageToFlutter(string messageJson);

    [DllImport("__Internal")]
    private static extern void _AEPUnityRequestCloseToFlutter(string reason);
#endif

    public bool IsConnected { get; private set; } = true;
    public event Action<string> OnIncomingMessageJson;

    public void SetConnected(bool connected)
    {
        IsConnected = connected;
    }

    public void DispatchIncomingFromNative(string messageJson)
    {
        if (!IsConnected || string.IsNullOrWhiteSpace(messageJson))
            return;

        OnIncomingMessageJson?.Invoke(messageJson);
    }

    public void SendToFlutter(string messageJson)
    {
        if (!IsConnected || string.IsNullOrEmpty(messageJson))
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var bridgeClass = new AndroidJavaClass(AndroidBridgeReceiverClass))
            {
                bridgeClass.CallStatic("onUnityMessage", messageJson);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[NativeFlutterBridge] Android JNI SendToFlutter failed: {ex.Message}");
        }
#elif UNITY_IOS && !UNITY_EDITOR
        try
        {
            _AEPUnitySendMessageToFlutter(messageJson);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[NativeFlutterBridge] iOS SendToFlutter failed: {ex.Message}");
        }
#else
        Debug.Log($"[NativeFlutterBridge -> Flutter] {messageJson}");
#endif
    }

    public void NotifyNativeHostClose(string reason)
    {
        string safeReason = string.IsNullOrWhiteSpace(reason) ? "teacher_exit" : reason.Trim();

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var bridgeClass = new AndroidJavaClass(AndroidBridgeReceiverClass))
            {
                bridgeClass.CallStatic("requestCloseUnity", safeReason);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[NativeFlutterBridge] Android JNI requestCloseUnity failed: {ex.Message}");
        }
#elif UNITY_IOS && !UNITY_EDITOR
        try
        {
            _AEPUnityRequestCloseToFlutter(safeReason);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[NativeFlutterBridge] iOS requestCloseUnity failed: {ex.Message}");
        }
#else
        Debug.Log($"[NativeFlutterBridge -> NativeClose] reason={safeReason}");
#endif
    }
}
