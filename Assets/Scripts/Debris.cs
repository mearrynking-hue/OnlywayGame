using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(CircleCollider2D), typeof(SpriteRenderer))]
public class Debris : MonoBehaviour
{
    public static readonly List<Debris> All = new List<Debris>();

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public float Radius { get; private set; }
    public bool Destructible { get; private set; }

    public void Setup(float radius, float destructibleMaxRadius)
    {
        Radius = radius;
        Destructible = radius <= destructibleMaxRadius;   // мелкие/средние можно сбить, крупные нет

        float baseDiameter = GetComponent<SpriteRenderer>().sprite.bounds.size.x;
        transform.localScale = Vector3.one * (radius * 2f / baseDiameter);
    }

    public void Hit()
    {
        if (!Destructible) return;
        GameManager.Instance.DebrisDestroyed++;
        Destroy(gameObject);
    }
}
