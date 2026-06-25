using UnityEngine;

public class TacticalRiskPoint : MonoBehaviour
{
    [Header("Configuración")]
    [Range(0f, 1f)]
    public float coverValue = 1f;

    public bool isCoverPoint = true;

    [Header("Debug")]
    public string pointLabel = "Tactical Point";

    private void OnDrawGizmos()
    {
        Gizmos.color = isCoverPoint ? Color.cyan : Color.gray;
        Gizmos.DrawWireSphere(transform.position, 0.35f);
    }
}