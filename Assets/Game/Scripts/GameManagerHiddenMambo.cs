using UnityEngine;
using TMPro;

public class GameManagerHiddenMambo : MonoBehaviour
{
    public static GameManagerHiddenMambo Instance { get; private set; }

    [Header("Configuración de partida")]
    public int totalEnemies = 3;
    public float matchDuration = 120f;

    [Header("UI")]
    public TMP_Text timerText;
    public TMP_Text capturedText;
    public TMP_Text stateText;

    private int capturedEnemies;
    private float timeRemaining;
    private bool gameFinished;

    public bool GameFinished => gameFinished;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        Time.timeScale = 1f;

        capturedEnemies = 0;
        timeRemaining = matchDuration;
        gameFinished = false;

        if (stateText != null)
            stateText.text = "";

        UpdateUI();
    }

    private void Update()
    {
        if (gameFinished)
            return;

        timeRemaining -= Time.deltaTime;

        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            LoseGame();
        }

        UpdateUI();
    }

    public void RegisterCapture(CapturableEnemy capturedEnemy)
    {
        if (gameFinished)
            return;

        capturedEnemies++;

        UpdateUI();

        if (capturedEnemies >= totalEnemies)
        {
            WinGame();
        }
    }

    private void WinGame()
    {
        gameFinished = true;

        if (stateText != null)
            stateText.text = "VICTORIA: atrapaste a todas las presas.";

        Time.timeScale = 0f;
    }

    private void LoseGame()
    {
        gameFinished = true;

        if (stateText != null)
            stateText.text = "DERROTA: se terminó el tiempo.";

        Time.timeScale = 0f;
    }

    private void UpdateUI()
    {
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(timeRemaining / 60f);
            int seconds = Mathf.FloorToInt(timeRemaining % 60f);
            timerText.text = $"Tiempo: {minutes:00}:{seconds:00}";
        }

        if (capturedText != null)
        {
            capturedText.text = $"NPCs atrapados: {capturedEnemies} / {totalEnemies}";
        }
    }
}