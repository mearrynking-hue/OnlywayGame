using UnityEngine;
using UnityEngine.UI;

public class HeartsUI : MonoBehaviour
{
    public ShipHealth health;
    public Image heartTemplate;

    Image[] hearts;

    void Start()
    {
        hearts = new Image[health.maxHealth];
        for (int i = 0; i < hearts.Length; i++)
        {
            hearts[i] = Instantiate(heartTemplate, transform);
            hearts[i].gameObject.SetActive(true);
        }
        heartTemplate.gameObject.SetActive(false);
    }

    void Update()
    {
        for (int i = 0; i < hearts.Length; i++)
            hearts[i].enabled = i < health.Current;
    }
}
