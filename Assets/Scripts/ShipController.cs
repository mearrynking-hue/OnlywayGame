using UnityEngine;

// Движение WASD, корабль не выходит за экран.
public class ShipController : MonoBehaviour
{
    public float speed = 6f;
    public float padding = 0.75f; // половина корабля

    public float radius = 0.5f; // радиус корабля для столкновений

    ShipHealth health;

    void Awake() { health = GetComponent<ShipHealth>(); }

    void Update()
    {
        var dir = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        transform.position += (Vector3)(dir * speed * Time.deltaTime);
        bool touched = PushOutOfDebris();

        var cam = Camera.main;
        float hh = cam.orthographicSize - padding;
        float hw = cam.orthographicSize * cam.aspect - padding;
        var p = transform.position;
        p.x = Mathf.Clamp(p.x, -hw, hw);
        p.y = Mathf.Clamp(p.y, -hh, hh);
        transform.position = p;
        if (touched || IsInsideDebris()) { if (health) health.TakeDamage(); }
    }

    // Выталкивает корабль из обломков
    bool PushOutOfDebris()
    {
        bool touched = false;
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            foreach (var d in Debris.All)
            {
                if (d.Radius <= 0f) continue;
                Vector2 delta = transform.position - d.transform.position;
                float min = radius + d.Radius;
                if (Mathf.Abs(delta.y) > min || Mathf.Abs(delta.x) > min) continue;
                float distSq = delta.sqrMagnitude;
                if (distSq >= min * min) continue;

                float dist = Mathf.Sqrt(distSq);
                Vector2 normal = dist > 0.0001f ? delta / dist : Vector2.down;
                transform.position += (Vector3)(normal * (min - dist));
                moved = touched = true;
            }
            if (!moved) break;
        }
        return touched;
    }

    bool IsInsideDebris()
    {
        foreach (var d in Debris.All)
        {
            if (d.Radius <= 0f) continue;
            Vector2 delta = transform.position - d.transform.position;
            float min = radius + d.Radius - 0.01f;
            if (delta.sqrMagnitude < min * min) return true;
        }
        return false;
    }
}
