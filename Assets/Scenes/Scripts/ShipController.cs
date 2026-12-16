using UnityEngine;

// Движение WASD, корабль не выходит за экран.
public class ShipController : MonoBehaviour
{
    public float speed = 6f;
    public float padding = 0.75f;   // половина корабля: 48 px / PPU 32 / 2

    void Update()
    {
        var dir = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        transform.position += (Vector3)(dir * speed * Time.deltaTime);

        var cam = Camera.main;
        float hh = cam.orthographicSize - padding;
        float hw = cam.orthographicSize * cam.aspect - padding;
        var p = transform.position;
        p.x = Mathf.Clamp(p.x, -hw, hw);
        p.y = Mathf.Clamp(p.y, -hh, hh);
        transform.position = p;
    }
}
