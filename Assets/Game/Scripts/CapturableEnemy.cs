using UnityEngine;
using UnityEngine.AI;

public class CapturableEnemy : MonoBehaviour
{
    [Header("Datos del enemigo")]
    public string enemyName = "Presa";

    [Header("Configuración de captura")]
    public bool disableObjectOnCapture = true;
    public GameObject visualRoot;

    [Header("Componentes a desactivar")]
    public Behaviour[] behavioursToDisable;
    public Collider[] collidersToDisable;

    private NavMeshAgent navMeshAgent;

    public bool IsCaptured { get; private set; }

    private void Awake()
    {
        navMeshAgent = GetComponent<NavMeshAgent>();
    }

    public void Capture()
    {
        if (IsCaptured)
            return;

        IsCaptured = true;

        if (navMeshAgent != null)
        {
            navMeshAgent.isStopped = true;
            navMeshAgent.enabled = false;
        }

        foreach (Behaviour behaviour in behavioursToDisable)
        {
            if (behaviour != null && behaviour != this)
            {
                behaviour.enabled = false;
            }
        }

        foreach (Collider enemyCollider in collidersToDisable)
        {
            if (enemyCollider != null)
            {
                enemyCollider.enabled = false;
            }
        }

        if (GameManagerHiddenMambo.Instance != null)
        {
            GameManagerHiddenMambo.Instance.RegisterCapture(this);
        }

        if (visualRoot != null)
        {
            visualRoot.SetActive(false);
        }

        if (disableObjectOnCapture)
        {
            gameObject.SetActive(false);
        }
    }
}