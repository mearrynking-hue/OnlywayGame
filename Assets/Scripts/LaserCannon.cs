using UnityEngine;

public class LaserCannon : MonoBehaviour
{
    public GameObject projectilePrefab;
    public Transform muzzle;
    public float cooldown = 1.5f;

    float readyAt;
    public float CooldownNormalized => Mathf.Clamp01(1f - (readyAt - Time.time) / cooldown);

    void Update()
    {
        if (Time.timeScale == 0f) return;

        if (Input.GetKeyDown(KeyCode.Space) && Time.time >= readyAt)
        {
            Instantiate(projectilePrefab, muzzle.position, Quaternion.identity);
            readyAt = Time.time + cooldown;
        }
    }
}
