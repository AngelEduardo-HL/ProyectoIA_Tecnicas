using UnityEngine;

public class TopDownCameraFollow : MonoBehaviour
{
    public Transform target;

    [Header("Configuración")]
    public Vector3 offset = new Vector3(0f, 12f, -8f);
    public float followSpeed = 8f;
    public float cameraAngle = 55f;

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 desiredPosition = target.position + offset;

        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            followSpeed * Time.deltaTime
        );

        transform.rotation = Quaternion.Euler(cameraAngle, 0f, 0f);
    }
}