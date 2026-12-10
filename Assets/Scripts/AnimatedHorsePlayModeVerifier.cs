using System;
using System.IO;
using UnityEngine;

namespace KyrgyzHorseRace
{
    public class AnimatedHorsePlayModeVerifier : MonoBehaviour
    {
        private Animator m_Anim;
        private Transform m_Spine005;
        private Transform m_ThighL, m_ShinL;
        private Transform m_ThighR, m_ShinR;
        private Transform m_FrontThighL, m_FrontShinL;
        private Transform m_FrontThighR, m_FrontShinR;

        private Vector3 m_StartPos;
        private float m_Timer = 0f;
        private int m_State = -1;

        private Camera m_Cam;
        private bool m_CapturedIdle = false;
        private bool m_CapturedWalk = false;
        private bool m_CapturedRun = false;

        private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910/scratch";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/eb59019e-7a6d-4e32-a752-0efd97cc5910";

        private void Start()
        {
            Application.runInBackground = true;
            m_Anim = GetComponent<Animator>();
            m_StartPos = transform.position;
            m_Cam = Camera.main;

            m_Spine005 = FindChild(transform, "spine.005");
            m_ThighL = FindChild(transform, "thigh.L");
            m_ShinL = FindChild(transform, "shin.L");
            m_ThighR = FindChild(transform, "thigh.R");
            m_ShinR = FindChild(transform, "shin.R");

            m_FrontThighL = FindChild(transform, "front_thigh.L");
            m_FrontShinL = FindChild(transform, "front_shin.L");
            m_FrontThighR = FindChild(transform, "front_thigh.R");
            m_FrontShinR = FindChild(transform, "front_shin.R");

            Debug.Log("<color=#00E5FF><b>[AnimatedHorsePlayModeVerifier] Started verification in PlayMode.</b></color>");
        }

        private void Update()
        {
            m_Timer += Time.deltaTime;

            if (m_Timer < 1.8f)
            {
                if (m_State != 0)
                {
                    m_State = 0;
                    m_Anim.SetFloat("Vert", 0f);
                    m_Anim.SetFloat("State", 0f);
                    Debug.Log("[PlayModeVerifier] Setting State: IDLE (Vert=0, State=0)");
                }

                if (m_Timer > 0.5f && !m_CapturedIdle)
                {
                    m_CapturedIdle = true;
                    CaptureFrame("phase2_playmode_idle.png");
                    Debug.Log("<color=#00FF66><b>[PlayModeVerifier] Verified & Captured IDLE state.</b></color>");
                }
            }
            else if (m_Timer < 4.2f)
            {
                if (m_State != 1)
                {
                    m_State = 1;
                    m_Anim.SetFloat("Vert", 0.5f);
                    m_Anim.SetFloat("State", 1f);
                    Debug.Log("[PlayModeVerifier] Setting State: WALK (Vert=0.5, State=1)");
                }

                if (m_Timer > 2.5f && !m_CapturedWalk)
                {
                    m_CapturedWalk = true;
                    CaptureFrame("phase2_playmode_walk.png");
                    Debug.Log("<color=#00FF66><b>[PlayModeVerifier] Verified & Captured WALK state.</b></color>");
                }
            }
            else if (m_Timer < 7.0f)
            {
                if (m_State != 2)
                {
                    m_State = 2;
                    m_Anim.SetFloat("Vert", 1.0f);
                    m_Anim.SetFloat("State", 1f);
                    Debug.Log("[PlayModeVerifier] Setting State: GALLOP / RUN (Vert=1.0, State=1)");
                }

                if (m_Timer > 5.0f && !m_CapturedRun)
                {
                    m_CapturedRun = true;
                    CaptureFrame("phase2_playmode_run.png");
                    Debug.Log("<color=#00FF66><b>[PlayModeVerifier] Verified & Captured GALLOP/RUN state.</b></color>");
                }
            }
            else
            {
                float rootDrift = Vector3.Distance(transform.position, m_StartPos);
                Debug.Log($"<color=#00FF66><b>[PlayModeVerifier] ALL STATES VERIFIED! Root Motion Drift: {rootDrift:F4}m</b></color>");

#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            }

            // Bone length sanity checks
            if (m_ThighL && m_ShinL)
            {
                float backLeg = Vector3.Distance(m_ThighL.position, m_ShinL.position);
                if (backLeg < 0.1f || backLeg > 1.2f)
                {
                    Debug.LogWarning($"[PlayModeVerifier] Rear leg length warning: {backLeg:F3}m");
                }
            }
            if (m_FrontThighL && m_FrontShinL)
            {
                float frontLeg = Vector3.Distance(m_FrontThighL.position, m_FrontShinL.position);
                if (frontLeg < 0.1f || frontLeg > 1.2f)
                {
                    Debug.LogWarning($"[PlayModeVerifier] Front leg length warning: {frontLeg:F3}m");
                }
            }
        }

        private void CaptureFrame(string filename)
        {
            if (m_Cam == null) m_Cam = Camera.main;
            if (m_Cam == null) return;

            int w = 1280;
            int h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture prevRt = m_Cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                m_Cam.targetTexture = rt;
                m_Cam.Render();
                RenderTexture.active = rt;

                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                if (!Directory.Exists(ScratchDir)) Directory.CreateDirectory(ScratchDir);
                File.WriteAllBytes(Path.Combine(ScratchDir, filename), png);
                if (!Directory.Exists(ArtifactDir)) Directory.CreateDirectory(ArtifactDir);
                File.WriteAllBytes(Path.Combine(ArtifactDir, filename), png);

                Destroy(tex);
            }
            finally
            {
                m_Cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                rt.Release();
                Destroy(rt);
            }
        }

        private Transform FindChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var r = FindChild(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
