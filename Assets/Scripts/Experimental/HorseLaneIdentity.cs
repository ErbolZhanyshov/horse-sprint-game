using UnityEngine;

/// <summary>
/// Stores each horse's lane identity within the starting lineup prototype.
/// Lightweight data component ready for future race/student binding without adding race logic yet.
/// </summary>
public class HorseLaneIdentity : MonoBehaviour
{
    [Header("Lane Identity")]
    public int laneNumber = 1;       // 1-based (1..10)
    public int laneIndex = 0;        // 0-based (0..9)
    public string laneLabel = "Lane 01";
    public float laneCenterX = 0f;
    public Vector3 startLinePosition = Vector3.zero;
}
