using UnityEngine;

// Здоровье корабля
public class ShipHealth : MonoBehaviour
{
    public int maxHealth = 5;
    public float invulnerableTime = 1f;
    public SpriteRenderer sprite;

    public int Current { get; private set; }
    public float Normalized => (float)Current / maxHealth;
    float invulUntil;

    void Awake() { Current = maxHealth; }

    public void TakeDamage()
    {
        if (Current <= 0 || Time.time < invulUntil) return;

        Current--;
        invulUntil = Time.time + invulnerableTime;
        if (Current <= 0) GameManager.Instance.Lose();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<Debris>(out _)) TakeDamage();
    }

    void Update()
    {
        if (sprite) sprite.enabled = Time.time >= invulUntil || ((int)(Time.time * 15f) % 2 == 0);// мигание
    }
}
