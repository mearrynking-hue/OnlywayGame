using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public static int? RetrySeed;     // при рестарте уровень тот же самый
    public static int CurrentSeed;

    public GameObject winPanel, losePanel;
    public TMP_Text summaryText;
    public ShipHealth ship;
    public string mainMenuScene = "MainMenu";

    public int DebrisDestroyed;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        winPanel.SetActive(false);
        losePanel.SetActive(false);
    }

    public void Win()
    {
        RetrySeed = null;
        summaryText.text = $"Debris destroyed: {DebrisDestroyed}\nHealth left: {ship.Current}/{ship.maxHealth}";
        winPanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Lose()
    {
        losePanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Retry()  { RetrySeed = CurrentSeed; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
    public void ToMenu() { RetrySeed = null; SceneManager.LoadScene(mainMenuScene); }
}
