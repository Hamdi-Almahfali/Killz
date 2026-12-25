using UnityEngine;

public class Crosshair : MonoBehaviour
{
    [SerializeField] private Weapon weapon;
    [SerializeField] private float hitMarkerTime = 0.18f;

    // --- Tunables ---
    [Header("Look")]
    [SerializeField] private Color crosshairColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color readyColor      = new Color(1f, 0.9f, 0.2f, 1f);
    [SerializeField] private Color hitMarkerColor  = new Color(1f, 0.25f, 0.25f, 1f);

    [Header("Sizes (in 1080p pixels)")]
    [SerializeField] private float dotRadius     = 2.5f;
    [SerializeField] private float ringRadius    = 14f;
    [SerializeField] private float ringThickness = 2f;
    [SerializeField] private float tickInner     = 9f;
    [SerializeField] private float tickLength    = 9f;
    [SerializeField] private float tickThickness = 2.5f;

    [Header("Animation")]
    [SerializeField] private float spreadRecovery = 6f;   // how fast spread relaxes
    [SerializeField] private float hitKick        = 6f;   // extra spread on hit
    [SerializeField] private float hitPopScale    = 1.6f; // scale pop on hit

    private float hitTimer;
    private float spread;
    private Texture2D circleTex;

    private void Awake()
    {
        circleTex = MakeCircleTexture(64);
    }

    private void OnEnable()  => weapon.Hit += ShowHit;
    private void OnDisable() => weapon.Hit -= ShowHit;

    private void ShowHit()
    {
        hitTimer = hitMarkerTime;
        spread  += hitKick;
    }

    private void Update()
    {
        hitTimer -= Time.deltaTime;
        spread = Mathf.Lerp(spread, 0f, 1f - Mathf.Exp(-spreadRecovery * Time.deltaTime));
    }

    private void OnGUI()
    {
        float s = Screen.height / 1080f;
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        Vector2 c = new Vector2(cx, cy);

        // --- Crosshair: four ticks around a soft dot + faint ring ---
        float r = (ringRadius + spread) * s;
        float inner = tickInner * s;
        float len   = tickLength * s;
        float th    = tickThickness * s;

        Color ch = crosshairColor;
        //DrawSoftCircle(c, dotRadius * s * 2f, ch);

        // Subtle ring
        DrawRing(c, r, ringThickness * s, new Color(ch.r, ch.g, ch.b, ch.a * 0.35f));

        // Four ticks (N, S, E, W)
        DrawTick(c + new Vector2(0, -r - len), len, th, ch, true);
        DrawTick(c + new Vector2(0,  r + len), len, th, ch, true);
        DrawTick(c + new Vector2(-r - len, 0), len, th, ch, false);
        DrawTick(c + new Vector2( r + len, 0), len, th, ch, false);

        // --- Charge bar (pill shaped, animated color) ---
        if (weapon.Charge > 0f)
        {
            float barW = 70f * s;
            float barH = 5f * s;
            Vector2 barPos = new Vector2(cx - barW * 0.5f, cy + 46f * s);

            // Background track
            DrawPill(barPos, barW, barH, new Color(1f, 1f, 1f, 0.15f));

            // Fill
            float fill = Mathf.Clamp01(weapon.Charge);
            Color fillColor = fill >= 1f
                ? readyColor
                : Color.Lerp(crosshairColor, readyColor, fill);
            DrawPill(barPos, barW * fill, barH, fillColor);

            // Pulse when ready
            if (fill >= 1f)
            {
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 8f);
                DrawPill(barPos, barW, barH, new Color(readyColor.r, readyColor.g, readyColor.b, pulse * 0.4f));
            }
        }

        // --- Hit marker: four diagonal ticks with pop + fade ---
        if (hitTimer > 0f)
        {
            float t = hitTimer / hitMarkerTime;      // 1 -> 0
            float alpha = Mathf.SmoothStep(0f, 1f, t);
            float pop = Mathf.Lerp(1f, hitPopScale, t * t);

            float hr = (ringRadius + spread + 4f) * s * pop;
            float hlen = 8f * s;
            float hth  = 3f * s;

            Color hc = new Color(hitMarkerColor.r, hitMarkerColor.g, hitMarkerColor.b, alpha);

            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            DrawTick(c + new Vector2(0, -hr - hlen), hlen, hth, hc, true);
            DrawTick(c + new Vector2(0,  hr + hlen), hlen, hth, hc, true);
            DrawTick(c + new Vector2(-hr - hlen, 0), hlen, hth, hc, false);
            DrawTick(c + new Vector2( hr + hlen, 0), hlen, hth, hc, false);
            GUI.matrix = old;
        }
    }

    // ---------- Drawing helpers ----------

    private static void DrawTick(Vector2 tip, float length, float thickness, Color color, bool vertical)
    {
        // tip is the outer end; draw inward toward center
        if (vertical)
        {
            float x = tip.x - thickness * 0.5f;
            float y = tip.y < Screen.height * 0.5f ? tip.y : tip.y - length;
            Box(x, y, thickness, length, color);
        }
        else
        {
            float y = tip.y - thickness * 0.5f;
            float x = tip.x < Screen.width * 0.5f ? tip.x : tip.x - length;
            Box(x, y, length, thickness, color);
        }
    }

    private static void DrawPill(Vector2 pos, float width, float height, Color color)
    {
        // Simple rounded pill using a circle cap + rect
        if (width <= 0f) return;
        float r = height * 0.5f;
        float w = Mathf.Max(width, height);
        Box(pos.x + r, pos.y, w - height, height, color);
        // caps drawn as circles would need a texture; use rects for simplicity
        // (kept as rect for perf — still looks clean at this size)
    }

    private void DrawSoftCircle(Vector2 center, float size, Color color)
    {
        if (circleTex == null) circleTex = MakeCircleTexture(64);
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size),
                        circleTex, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private void DrawRing(Vector2 center, float radius, float thickness, Color color)
    {
        if (circleTex == null) circleTex = MakeCircleTexture(64);
        // outer then punch inner — but OnGUI has no punch; so draw 4 arcs approximated
        // Simpler: draw outer circle, then inner circle in background is not possible
        // -> Use ring texture instead
        var ring = MakeRingTexture(128, thickness / Mathf.Max(radius, 0.001f));
        GUI.color = color;
        float d = radius * 2f;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, d, d),
                        ring, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private static void Box(float x, float y, float width, float height, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // ---------- Procedural textures ----------

    private static Texture2D MakeCircleTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float r = size * 0.5f;
        Vector2 c = new Vector2(r, r);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
            float a = Mathf.Clamp01(r - d);           // 1px soft edge
            a = Mathf.SmoothStep(0f, 1f, a);
            px[y * size + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeRingTexture(int size, float thicknessNorm)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float r = size * 0.5f;
        Vector2 c = new Vector2(r, r);
        float inner = r * (1f - thicknessNorm * 2f);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
            float outerA = Mathf.Clamp01(r - d);
            float innerA = Mathf.Clamp01(d - inner);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(outerA, innerA));
            px[y * size + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}