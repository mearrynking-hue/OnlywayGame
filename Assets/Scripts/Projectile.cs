using UnityEngine;

public class Projectile : MonoBehaviour
{
    public float speed = 20f;
    public float lifetime = 2f;

    void Start() { Destroy(gameObject, lifetime); }
    void Update() { transform.position += Vector3.up * speed * Time.deltaTime; }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.TryGetComponent<Debris>(out var d)) return;
        d.Hit();
        Destroy(gameObject);
    }
}
