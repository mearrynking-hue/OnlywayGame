using System;
using UnityEngine;
using LevelGen;


public class LevelBuilder : MonoBehaviour
{
    public LevelSettings settings = new LevelSettings
    {
        Length = 200f,
        MinPassage = 1.5f,
        StartSafeZone = 8f,
        EndSafeZone = 6f,
        TargetCount = 500,
        MinRadius = 0.5f,
        MaxRadius = 3f,
        GapStart = 3f,
        GapEnd = 1.8f
        
    };

    public bool useFixedSeed;
    public int fixedSeed = 12345;
    public GameObject debrisPrefab;
    public Transform field;
    public Transform ship;
    public float scrollSpeed = 4f;
    public float destructibleMaxRadius = 1.5f;

    public float Progress { get; private set; }
    bool running;

    void Start()
    {
        int seed = useFixedSeed ? fixedSeed : (GameManager.RetrySeed ?? Environment.TickCount);
        GameManager.CurrentSeed = seed;

        var cam = Camera.main;
        settings.Width = cam.orthographicSize * cam.aspect * 2f;

        field.position = new Vector3(0f, ship.position.y, 0f);

        settings.DestructibleMaxRadius = destructibleMaxRadius;

        foreach (var o in ObstacleFieldGenerator.Generate(settings, seed))
        {
            var go = Instantiate(debrisPrefab, field);
            go.transform.localPosition = new Vector3(o.Position.X - settings.Width * 0.5f, o.Position.Y, 0f);
            go.GetComponent<Debris>().Setup(o.Radius, destructibleMaxRadius);
        }
        running = true;
    }

    void Update()
    {
        if (!running) return;
        field.position += Vector3.down * scrollSpeed * Time.deltaTime;

        float travelled = ship.position.y - field.position.y;
        float finish = settings.Length - settings.EndSafeZone;
        Progress = Mathf.Clamp01(travelled / finish);

        if (travelled >= finish)
        {
            running = false;
            GameManager.Instance.Win();
        }
    }
}
