using UnityEngine;

/// <summary>
/// Lightweight, mobile-friendly 3D procedural Kyrgyz leather reins.
/// Generates a single low-poly tubular 3D mesh (1 draw call, ~280 triangles, zero GC allocations)
/// connecting Left Mouth -> Left Hand, Right Mouth -> Right Hand, plus a natural connecting
/// slack loop between the rider's hands.
///
/// Runs after ExperimentalHorseAnimator so reins follow horse head motion and rider hands
/// with zero frame lag, natural catenary droop, tautening on neck extension, and neck clearance.
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ExperimentalHorseReins : MonoBehaviour
{
    [Header("Anchor Transforms")]
    public Transform mouthLeftAnchor;
    public Transform mouthRightAnchor;
    public Transform handLeftAnchor;
    public Transform handRightAnchor;
    public Transform horseRoot;

    [Header("Rein Appearance")]
    [Tooltip("Tube radius in meters (0.0075 = ~1.5 cm leather rein)")]
    public float reinRadius = 0.0075f;
    [Tooltip("Extra leather slack beyond bind-pose distance (meters)")]
    public float slackAllowance = 0.045f;
    [Tooltip("Minimum sag even when pulled taut during Gallop")]
    public float minSag = 0.025f;
    [Tooltip("Maximum gravity sag when head is relaxed in Idle")]
    public float maxSag = 0.125f;
    [Tooltip("Subtle outward bow away from horse neck/mane so reins never clip")]
    public float neckClearanceOut = 0.045f;
    [Tooltip("Downward droop of the connecting rein loop held between the rider's hands")]
    public float handLoopSag = 0.055f;

    // Geometry resolution (mobile-friendly: 6 sides, 10 segments per side rein, 6 for hand loop)
    private const int SIDES = 6;
    private const int SIDE_SEGS = 10;
    private const int LOOP_SEGS = 6;

    private Mesh _mesh;
    private Vector3[] _verts;
    private Vector3[] _normals;
    private Vector2[] _uvs;
    private int[] _tris;

    // Pre-allocated curve point buffers (zero GC per frame)
    private readonly Vector3[] _ptsLeft  = new Vector3[SIDE_SEGS + 1];
    private readonly Vector3[] _ptsRight = new Vector3[SIDE_SEGS + 1];
    private readonly Vector3[] _ptsLoop  = new Vector3[LOOP_SEGS + 1];

    private float _restDistLeft = -1f;
    private float _restDistRight = -1f;
    private bool _meshReady;

    void Awake()
    {
        EnsureMesh();
        CaptureRestLengthsIfNeeded();
    }

    void Start()
    {
        UpdateReinsNow();
    }

    void LateUpdate()
    {
        UpdateReinsNow();
    }

    public void CaptureRestLengthsIfNeeded()
    {
        if (_restDistLeft > 0f && _restDistRight > 0f) return;
        if (mouthLeftAnchor != null && handLeftAnchor != null)
            _restDistLeft = Vector3.Distance(mouthLeftAnchor.position, handLeftAnchor.position) + slackAllowance;
        if (mouthRightAnchor != null && handRightAnchor != null)
            _restDistRight = Vector3.Distance(mouthRightAnchor.position, handRightAnchor.position) + slackAllowance;
    }

    public void UpdateReinsNow()
    {
        if (mouthLeftAnchor == null || mouthRightAnchor == null ||
            handLeftAnchor == null  || handRightAnchor == null)
            return;

        EnsureMesh();
        CaptureRestLengthsIfNeeded();

        Vector3 rightAxis = horseRoot != null ? horseRoot.right : transform.right;
        Vector3 upAxis    = horseRoot != null ? horseRoot.up    : Vector3.up;

        // Strict left (-X) and right (+X) outward bow directions relative to horse root
        // (Do NOT infer sign from mouthAnchor.x because the horse's head naturally turns left/right!)
        Vector3 leftOut  = -rightAxis;
        Vector3 rightOut =  rightAxis;

        // 1. Sample Left Rein curve (Mouth Left -> Hand Left)
        BuildCatenaryPoints(
            mouthLeftAnchor.position, handLeftAnchor.position,
            _restDistLeft, leftOut, upAxis, neckClearanceOut, _ptsLeft);

        // 2. Sample Right Rein curve (Mouth Right -> Hand Right) — slightly extra clearance for natural left head tilt
        BuildCatenaryPoints(
            mouthRightAnchor.position, handRightAnchor.position,
            _restDistRight, rightOut, upAxis, neckClearanceOut + 0.055f, _ptsRight);

        // 3. Sample short connecting rein bight between rider's hands
        BuildHandLoopPoints(handLeftAnchor.position, handRightAnchor.position, upAxis, _ptsLoop);

        // 4. Write tubular 3D geometry in local space of this GameObject
        int vCursor = 0;
        WriteTubeVertices(_ptsLeft,  reinRadius, ref vCursor);
        WriteTubeVertices(_ptsRight, reinRadius, ref vCursor);
        WriteTubeVertices(_ptsLoop,  reinRadius * 0.92f, ref vCursor);

        _mesh.vertices = _verts;
        _mesh.normals  = _normals;
        _mesh.RecalculateBounds();
    }

    private void BuildCatenaryPoints(
        Vector3 startWorld, Vector3 endWorld, float restLen,
        Vector3 outwardAxis, Vector3 upAxis, float lateralBow, Vector3[] outPts)
    {
        float dist = Vector3.Distance(startWorld, endWorld);
        float slack = Mathf.Max(0f, restLen - dist);
        // Natural leather droop: curves deeper when relaxed, tightens smoothly when horse stretches neck
        float sag = Mathf.Clamp(minSag + Mathf.Sqrt(slack * 0.16f), minSag, maxSag);

        int count = outPts.Length;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            Vector3 p = Vector3.Lerp(startWorld, endWorld, t);

            // Catenary-like vertical gravity sag (slightly heavier toward the bit/lower end)
            float droop = 4f * t * (1f - t) * (1.08f - 0.16f * t);
            p -= upAxis * (sag * droop);

            // Gentle outward bow around the horse's neck/mane so reins stay cleanly outside
            float bow = Mathf.Sin(t * Mathf.PI);
            p += outwardAxis * (lateralBow * bow);

            outPts[i] = transform.InverseTransformPoint(p);
        }
    }

    private void BuildHandLoopPoints(Vector3 leftHandWorld, Vector3 rightHandWorld, Vector3 upAxis, Vector3[] outPts)
    {
        int count = outPts.Length;
        Vector3 fwd = horseRoot != null ? horseRoot.forward : transform.forward;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            Vector3 p = Vector3.Lerp(leftHandWorld, rightHandWorld, t);
            float arc = 4f * t * (1f - t);
            p -= upAxis * (handLoopSag * arc);
            p += fwd * (0.02f * arc); // drapes gently just in front of hands/pommel
            outPts[i] = transform.InverseTransformPoint(p);
        }
    }

    private void WriteTubeVertices(Vector3[] pts, float radius, ref int vCursor)
    {
        int count = pts.Length;
        Vector3 prevNormal = Vector3.up;

        for (int i = 0; i < count; i++)
        {
            Vector3 tangent;
            if (i == 0) tangent = (pts[1] - pts[0]).normalized;
            else if (i == count - 1) tangent = (pts[i] - pts[i - 1]).normalized;
            else tangent = (pts[i + 1] - pts[i - 1]).normalized;

            if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.forward;

            // Parallel-transport frame to guarantee zero tube twisting
            Vector3 normal = prevNormal - tangent * Vector3.Dot(prevNormal, tangent);
            if (normal.sqrMagnitude < 1e-5f)
                normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right);
            normal.Normalize();
            Vector3 binormal = Vector3.Cross(tangent, normal).normalized;
            prevNormal = normal;

            float vCoord = i / (float)(count - 1);
            for (int s = 0; s <= SIDES; s++)
            {
                float ang = (s / (float)SIDES) * Mathf.PI * 2f;
                Vector3 dir = Mathf.Cos(ang) * normal + Mathf.Sin(ang) * binormal;
                _verts[vCursor]   = pts[i] + dir * radius;
                _normals[vCursor] = dir;
                _uvs[vCursor]     = new Vector2(s / (float)SIDES, vCoord * 4f);
                vCursor++;
            }
        }
    }

    private void EnsureMesh()
    {
        if (_meshReady && _mesh != null) return;

        int ringVerts = SIDES + 1;
        int totalVerts = ((SIDE_SEGS + 1) * 2 + (LOOP_SEGS + 1)) * ringVerts;
        int totalTris  = (SIDE_SEGS * 2 + LOOP_SEGS) * SIDES * 6;

        _verts   = new Vector3[totalVerts];
        _normals = new Vector3[totalVerts];
        _uvs     = new Vector2[totalVerts];
        _tris    = new int[totalTris];

        int tCursor = 0;
        int baseVert = 0;
        BuildTubeTriangles(SIDE_SEGS, ringVerts, ref baseVert, ref tCursor);
        BuildTubeTriangles(SIDE_SEGS, ringVerts, ref baseVert, ref tCursor);
        BuildTubeTriangles(LOOP_SEGS, ringVerts, ref baseVert, ref tCursor);

        _mesh = new Mesh { name = "ExperimentalKyrgyzReins_Mesh" };
        _mesh.MarkDynamic();
        _mesh.vertices  = _verts;
        _mesh.normals   = _normals;
        _mesh.uv        = _uvs;
        _mesh.triangles = _tris;

        var mf = GetComponent<MeshFilter>();
        mf.sharedMesh = _mesh;
        _meshReady = true;
    }

    private void BuildTubeTriangles(int segs, int ringVerts, ref int baseVert, ref int tCursor)
    {
        for (int i = 0; i < segs; i++)
        {
            int r0 = baseVert + i * ringVerts;
            int r1 = baseVert + (i + 1) * ringVerts;
            for (int s = 0; s < SIDES; s++)
            {
                int a = r0 + s;
                int b = r0 + s + 1;
                int c = r1 + s;
                int d = r1 + s + 1;

                _tris[tCursor++] = a;
                _tris[tCursor++] = c;
                _tris[tCursor++] = b;

                _tris[tCursor++] = b;
                _tris[tCursor++] = c;
                _tris[tCursor++] = d;
            }
        }
        baseVert += (segs + 1) * ringVerts;
    }
}
