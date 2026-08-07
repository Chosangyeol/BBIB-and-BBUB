using UnityEngine;

/// <summary>
/// Builds the playable level at runtime so Play Mode works without manual scene setup.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindAnyObjectByType<GameBootstrap>() != null)
            return;

        var go = new GameObject("GameBootstrap");
        go.AddComponent<GameBootstrap>();
    }

    void Awake()
    {
        SetupCamera();
        BuildLevel();
    }

    void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        cam.orthographic = true;
        cam.orthographicSize = 8f;
        cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.transform.position = new Vector3(0f, 0f, -10f);
    }

    void BuildLevel()
    {
        // Peg (circle obstacle)
        float pegRadius = 1.25f;
        GameObject peg = CreateCircle("Peg", Vector2.zero, pegRadius * 2f, new Color(0.75f, 0.55f, 0.25f), 10);
        var pegBody = peg.AddComponent<Rigidbody2D>();
        pegBody.bodyType = RigidbodyType2D.Static;
        var pegCol = peg.AddComponent<CircleCollider2D>();
        pegCol.radius = 0.5f; // sprite unit circle scaled by transform

        // Players
        GameObject p1 = CreateCircle("Player1", new Vector2(-4.2f, 0.2f), 0.55f, new Color(0.35f, 0.7f, 1f), 20);
        GameObject p2 = CreateCircle("Player2", new Vector2(4.2f, -0.2f), 0.55f, new Color(1f, 0.45f, 0.4f), 20);

        SetupPlayerPhysics(p1);
        SetupPlayerPhysics(p2);

        var ropeGo = new GameObject("Rope");
        var line = ropeGo.AddComponent<LineRenderer>();
        ConfigureLine(line);
        var rope = ropeGo.AddComponent<RopeSystem>();
        rope.Configure(p1.transform, p2.transform, peg.transform, pegRadius, extraTurns: 1f);

        var c1 = p1.AddComponent<PlayerController>();
        c1.Configure(PlayerId.Player1, 5f, rope);
        var c2 = p2.AddComponent<PlayerController>();
        c2.Configure(PlayerId.Player2, 5f, rope);

        var managerGo = new GameObject("GameManager");
        var manager = managerGo.AddComponent<GameManager>();
        manager.Bind(rope);

        // Soft floor bounds (invisible walls)
        CreateBounds(10f, 7f);
    }

    static void SetupPlayerPhysics(GameObject go)
    {
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.linearDamping = 8f;

        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.5f;
    }

    static void ConfigureLine(LineRenderer line)
    {
        line.startWidth = 0.07f;
        line.endWidth = 0.07f;
        line.startColor = new Color(0.95f, 0.9f, 0.7f);
        line.endColor = new Color(0.95f, 0.9f, 0.7f);
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.sortingOrder = 5;
    }

    static GameObject CreateCircle(string name, Vector2 position, float diameter, Color color, int sortingOrder)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * diameter;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = CreateCircleSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        return go;
    }

    static Sprite CreateCircleSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float r = size * 0.5f - 1f;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float a = Mathf.Clamp01(r - d + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    static void CreateBounds(float halfW, float halfH)
    {
        CreateEdge("WallLeft", new Vector2(-halfW, 0f), new Vector2(0.4f, halfH * 2f));
        CreateEdge("WallRight", new Vector2(halfW, 0f), new Vector2(0.4f, halfH * 2f));
        CreateEdge("WallTop", new Vector2(0f, halfH), new Vector2(halfW * 2f, 0.4f));
        CreateEdge("WallBottom", new Vector2(0f, -halfH), new Vector2(halfW * 2f, 0.4f));
    }

    static void CreateEdge(string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = size;
    }
}
