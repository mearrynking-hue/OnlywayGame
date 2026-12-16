using System;
using UnityEngine;
using LevelGen;   // ObstacleFieldGenerator.cs (путь ищет A*)

// Масштаб: PPU 32, экран 960x540 => 30 x 16.875 юнитов. Строит поле мусора из твоего генератора. Оси те же, что в прототипе:
// Y генератора = вдоль уровня (старт внизу -> финиш вверху), X = поперёк.
// Камера и корабль остаются на экране, а поле едет вниз с постоянной скоростью.
// Со стороны игрока это выглядит как полёт вверх.
public class LevelBuilder : MonoBehaviour
{
    public LevelSettings settings = new LevelSettings
    {
        Length = 200f,        // длина уровня в юнитах
        MinPassage = 1.5f,    // должно быть >= диаметра коллайдера корабля
        StartSafeZone = 8f,
        EndSafeZone = 6f,
        TargetCount = 500,
        MinRadius = 0.5f,
        MaxRadius = 3f,
        GapStart = 3f,
        GapEnd = 1.8f
        // Width выставляется автоматически по ширине экрана
    };

    public bool useFixedSeed;
    public int fixedSeed = 12345;
    public GameObject debrisPrefab;
    public Transform field;            // пустой объект-родитель, он и едет вниз
    public Transform ship;
    public float scrollSpeed = 4f;     // постоянная скорость (по GDD); уровень ~ Length / scrollSpeed секунд
    public float destructibleMaxRadius = 1.5f;

    public float Progress { get; private set; }   // 0..1, можно вывести в UI
    bool running;

    void Start()
    {
        int seed = useFixedSeed ? fixedSeed : (GameManager.RetrySeed ?? Environment.TickCount);
        GameManager.CurrentSeed = seed;

        var cam = Camera.main;
        settings.Width = cam.orthographicSize * cam.aspect * 2f;   // поле ровно по ширине экрана

        // начало уровня (Y = 0) находится на уровне корабля, мусор появляется сверху
        field.position = new Vector3(0f, ship.position.y, 0f);

        settings.DestructibleMaxRadius = destructibleMaxRadius;   // генератор должен знать, какие обломки разрушаемые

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

        float travelled = ship.position.y - field.position.y;           // сколько уровня уже пройдено
        float finish = settings.Length - settings.EndSafeZone;
        Progress = Mathf.Clamp01(travelled / finish);

        if (travelled >= finish)
        {
            running = false;
            GameManager.Instance.Win();
        }
    }
}
