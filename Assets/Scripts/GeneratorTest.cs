using System.Collections.Generic;
using UnityEngine;
using LevelGen;

public class GeneratorTest : MonoBehaviour
{
    public LevelSettings settings = new LevelSettings
    {
        Width = 30f,
        Length = 200f,
        MinPassage = 1.5f,
        StartSafeZone = 18f,
        EndSafeZone = 6f,
        TargetCount = 500,
        MinRadius = 0.5f,
        MaxRadius = 3f,
        GapStart = 3f,
        GapEnd = 1.8f
    };
    public int seed = 1;
    List<Obstacle> obstacles;

    void OnValidate() { obstacles = ObstacleFieldGenerator.Generate(settings, seed); }

    void OnDrawGizmos()
    {
        if (obstacles == null) OnValidate();
        foreach (var o in obstacles)
            Gizmos.DrawWireSphere(new Vector3(o.Position.X - settings.Width * 0.5f, o.Position.Y, 0f), o.Radius);
    }
}