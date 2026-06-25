using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class HunterController : MonoBehaviour
{
    [Header("Movimiento")]
    public float walkSpeed = 4f;
    public float sprintSpeed = 7f;
    public float rotationSpeed = 12f;
    public float gravity = -20f;

    [Header("Cámara")]
    public Camera mainCamera;

    [Header("Captura")]
    public float captureRadius = 2f;
    public LayerMask enemyLayer;

    private CharacterController characterController;
    private float verticalVelocity;

    private readonly Collider[] captureResults = new Collider[16];

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();

        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void Update()
    {
        if (GameManagerHiddenMambo.Instance != null && GameManagerHiddenMambo.Instance.GameFinished)
            return;

        MovePlayer();
        CheckCaptureInput();
    }

    private void MovePlayer()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 moveDirection = new Vector3(horizontal, 0f, vertical).normalized;

        if (mainCamera != null)
        {
            Vector3 cameraForward = mainCamera.transform.forward;
            Vector3 cameraRight = mainCamera.transform.right;

            cameraForward.y = 0f;
            cameraRight.y = 0f;

            cameraForward.Normalize();
            cameraRight.Normalize();

            moveDirection = cameraForward * vertical + cameraRight * horizontal;

            if (moveDirection.sqrMagnitude > 1f)
                moveDirection.Normalize();
        }

        float currentSpeed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;

        if (characterController.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -1f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalMovement = moveDirection * currentSpeed;
        finalMovement.y = verticalVelocity;

        characterController.Move(finalMovement * Time.deltaTime);

        if (moveDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Lerp(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }
    }

    private void CheckCaptureInput()
    {
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
        {
            TryCaptureNearestEnemy();
        }
    }

    private void TryCaptureNearestEnemy()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            transform.position,
            captureRadius,
            captureResults,
            enemyLayer
        );

        CapturableEnemy nearestEnemy = null;
        float nearestDistance = Mathf.Infinity;

        for (int i = 0; i < hitCount; i++)
        {
            CapturableEnemy enemy = captureResults[i].GetComponentInParent<CapturableEnemy>();

            if (enemy == null || enemy.IsCaptured)
                continue;

            float distance = Vector3.Distance(transform.position, enemy.transform.position);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy != null)
        {
            nearestEnemy.Capture();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, captureRadius);
    }
}