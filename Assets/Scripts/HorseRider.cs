using UnityEngine;

namespace KyrgyzHorseRace
{
    /// <summary>
    /// Controls the horse rider's seating posture, procedural galloping bob,
    /// racing lean, and dual-strap leather reins connecting rider palms to horse bit.
    /// Runs in both Edit mode and Play mode.
    /// </summary>
    [ExecuteAlways]
    [SelectionBase]
    public class HorseRider : MonoBehaviour
    {
        [Header("Horse Connection")]
        public HorseController horseController;
        public Transform horseHeadBone;

        [Header("Racing Posture Settings")]
        [Tooltip("Forward lean added to rider torso at full gallop")]
        public float maxGallopLeanAngle = 14f;

        [Tooltip("Banking lean into turns")]
        public float bankLeanMultiplier = 1.2f;

        [Tooltip("Vertical bobbing amplitude in meters during gallop")]
        public float gallopVerticalBob = 0.035f;

        [Tooltip("Galloping pitch bobbing amplitude in degrees")]
        public float gallopPitchBob = 4.5f;

        [Header("Reins")]
        public bool showReins = true;
        public Material reinsMaterial;

        // Bone references
        public Transform hips;
        public Transform abdomen;
        public Transform torso;
        public Transform neck;
        public Transform head;

        public Transform upperLegL;
        public Transform lowerLegL;
        public Transform footL;

        public Transform upperLegR;
        public Transform lowerLegR;
        public Transform footR;

        public Transform shoulderL;
        public Transform upperArmL;
        public Transform lowerArmL;
        public Transform palmL;

        public Transform shoulderR;
        public Transform upperArmR;
        public Transform lowerArmR;
        public Transform palmR;

        // Base transform
        private Vector3 baseLocalPosition;
        private Quaternion baseAbdomenRot;
        private Quaternion baseTorsoRot;
        private Quaternion baseNeckRot;
        private Quaternion baseHeadRot;

        // Reins line renderers
        private LineRenderer leftRein;
        private LineRenderer rightRein;

        private float gallopCycle = 0f;

        private void Awake()
        {
            var anim = GetComponent<Animator>();
            if (anim != null)
            {
                anim.enabled = false;
            }

            FindBones();
            CacheBasePoses();
            SetupReins();
        }

        private void OnEnable()
        {
            FindBones();
            CacheBasePoses();
            SetupReins();
        }

        private void Start()
        {
            if (horseController == null)
            {
                horseController = GetComponentInParent<HorseController>();
            }

            if (horseHeadBone == null && horseController != null)
            {
                horseHeadBone = FindChildRecursive(horseController.transform, "Head");
            }
        }

        private void FindBones()
        {
            if (hips == null) hips = FindChildRecursive(transform, "Hips");
            if (abdomen == null) abdomen = FindChildRecursive(transform, "Abdomen");
            if (torso == null) torso = FindChildRecursive(transform, "Torso");
            if (neck == null) neck = FindChildRecursive(transform, "Neck");
            if (head == null) head = FindChildRecursive(transform, "Head");

            if (upperLegL == null) upperLegL = FindChildRecursive(transform, "UpperLeg.L");
            if (lowerLegL == null) lowerLegL = FindChildRecursive(transform, "LowerLeg.L");
            if (footL == null) footL = FindChildRecursive(transform, "Foot.L");

            if (upperLegR == null) upperLegR = FindChildRecursive(transform, "UpperLeg.R");
            if (lowerLegR == null) lowerLegR = FindChildRecursive(transform, "LowerLeg.R");
            if (footR == null) footR = FindChildRecursive(transform, "Foot.R");

            if (shoulderL == null) shoulderL = FindChildRecursive(transform, "Shoulder.L");
            if (upperArmL == null) upperArmL = FindChildRecursive(transform, "UpperArm.L");
            if (lowerArmL == null) lowerArmL = FindChildRecursive(transform, "LowerArm.L");
            if (palmL == null) palmL = FindChildRecursive(transform, "Palm.L");

            if (shoulderR == null) shoulderR = FindChildRecursive(transform, "Shoulder.R");
            if (upperArmR == null) upperArmR = FindChildRecursive(transform, "UpperArm.R");
            if (lowerArmR == null) lowerArmR = FindChildRecursive(transform, "LowerArm.R");
            if (palmR == null) palmR = FindChildRecursive(transform, "Palm.R");
        }

        private void CacheBasePoses()
        {
            baseLocalPosition = transform.localPosition;

            if (abdomen != null) baseAbdomenRot = abdomen.localRotation;
            if (torso != null) baseTorsoRot = torso.localRotation;
            if (neck != null) baseNeckRot = neck.localRotation;
            if (head != null) baseHeadRot = head.localRotation;
        }

        private void SetupReins()
        {
            if (!showReins) return;

            // Reins material using URP Unlit so LineRenderer displays cleanly
            if (reinsMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                reinsMaterial = new Material(shader);
                Color darkLeather = new Color(0.18f, 0.11f, 0.07f);
                if (reinsMaterial.HasProperty("_BaseColor")) reinsMaterial.SetColor("_BaseColor", darkLeather);
                if (reinsMaterial.HasProperty("_Color")) reinsMaterial.SetColor("_Color", darkLeather);
            }

            // Left Rein
            var lChild = transform.Find("LeftRein");
            if (lChild == null)
            {
                GameObject lObj = new GameObject("LeftRein");
                lObj.transform.SetParent(transform, false);
                leftRein = lObj.AddComponent<LineRenderer>();
            }
            else
            {
                leftRein = lChild.GetComponent<LineRenderer>() ?? lChild.gameObject.AddComponent<LineRenderer>();
            }
            ConfigureReinLine(leftRein);

            // Right Rein
            var rChild = transform.Find("RightRein");
            if (rChild == null)
            {
                GameObject rObj = new GameObject("RightRein");
                rObj.transform.SetParent(transform, false);
                rightRein = rObj.AddComponent<LineRenderer>();
            }
            else
            {
                rightRein = rChild.GetComponent<LineRenderer>() ?? rChild.gameObject.AddComponent<LineRenderer>();
            }
            ConfigureReinLine(rightRein);
        }

        private void ConfigureReinLine(LineRenderer line)
        {
            line.useWorldSpace = true;
            line.positionCount = 3;
            line.startWidth = 0.022f;
            line.endWidth = 0.022f;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.sharedMaterial = reinsMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (horseController == null)
            {
                horseController = GetComponentInParent<HorseController>();
            }

            if (horseHeadBone == null && horseController != null)
            {
                horseHeadBone = FindChildRecursive(horseController.transform, "Head");
            }

            float speed = 0f;
            float maxSpeed = 18.5f;
            float steer = 0f;

            if (horseController != null)
            {
                speed = horseController.CurrentSpeed;
                maxSpeed = horseController.maxGallopSpeed;
                steer = horseController.SteerInput;
            }

            float speedRatio = Mathf.Clamp01(speed / Mathf.Max(maxSpeed, 0.1f));

            if (Application.isPlaying)
            {
                // Gallop cycle rhythm proportional to speed
                if (speed > 0.5f)
                {
                    float freq = Mathf.Lerp(1.8f, 3.2f, speedRatio);
                    gallopCycle += Time.deltaTime * freq * Mathf.PI * 2f;
                    if (gallopCycle > Mathf.PI * 2f) gallopCycle -= Mathf.PI * 2f;
                }
                else
                {
                    gallopCycle = Mathf.MoveTowards(gallopCycle, 0f, Time.deltaTime * 3f);
                }

                // Procedural bobbing
                float verticalBob = Mathf.Sin(gallopCycle) * gallopVerticalBob * speedRatio;
                float pitchBob = Mathf.Cos(gallopCycle) * gallopPitchBob * speedRatio;
                float gallopLean = speedRatio * maxGallopLeanAngle;
                float rollBank = -steer * 4.0f * bankLeanMultiplier * speedRatio;

                // Apply saddle position bob
                transform.localPosition = baseLocalPosition + new Vector3(0f, verticalBob, 0f);

                // Modulate torso lean & pitch
                if (abdomen != null)
                {
                    abdomen.localRotation = baseAbdomenRot * Quaternion.Euler(pitchBob * 0.5f + gallopLean * 0.4f, 0f, rollBank * 0.5f);
                }

                if (torso != null)
                {
                    torso.localRotation = baseTorsoRot * Quaternion.Euler(pitchBob * 0.5f + gallopLean * 0.6f, 0f, rollBank * 0.5f);
                }

                if (head != null)
                {
                    head.localRotation = baseHeadRot * Quaternion.Euler(-pitchBob * 0.6f - gallopLean * 0.5f, 0f, 0f);
                }
            }

            // Update reins line renderers
            UpdateReins(speedRatio);
        }

        private void UpdateReins(float speedRatio)
        {
            if (!showReins || leftRein == null || rightRein == null || horseHeadBone == null) return;

            // Horse bit mouth location
            Vector3 horseMouthCenter = horseHeadBone.position + horseHeadBone.forward * 0.28f + horseHeadBone.up * -0.05f;
            Vector3 horseRight = horseHeadBone.right * 0.08f;

            Vector3 leftBit = horseMouthCenter - horseRight;
            Vector3 rightBit = horseMouthCenter + horseRight;

            Vector3 leftHandPos = palmL != null ? palmL.position : (transform.position + transform.forward * 0.35f + transform.right * -0.12f + transform.up * 0.45f);
            Vector3 rightHandPos = palmR != null ? palmR.position : (transform.position + transform.forward * 0.35f + transform.right * 0.12f + transform.up * 0.45f);

            // Natural rein catenary sag
            float sag = Mathf.Lerp(0.04f, 0.01f, speedRatio);

            Vector3 midLeft = Vector3.Lerp(leftHandPos, leftBit, 0.5f) + Vector3.down * sag;
            Vector3 midRight = Vector3.Lerp(rightHandPos, rightBit, 0.5f) + Vector3.down * sag;

            leftRein.SetPosition(0, leftHandPos);
            leftRein.SetPosition(1, midLeft);
            leftRein.SetPosition(2, leftBit);

            rightRein.SetPosition(0, rightHandPos);
            rightRein.SetPosition(1, midRight);
            rightRein.SetPosition(2, rightBit);
        }

        private Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var res = FindChildRecursive(parent.GetChild(i), name);
                if (res != null) return res;
            }
            return null;
        }
    }
}
