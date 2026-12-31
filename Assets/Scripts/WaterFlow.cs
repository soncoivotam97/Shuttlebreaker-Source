using UnityEngine;

// Mặt nước chảy: 1 lớp màu + 2 lớp gợn sóng trôi (cuộn UV, không cần shader riêng).
public class WaterFlow : MonoBehaviour
{
    Mesh mesh; Vector2[] baseUv, uv; Vector2 speed;

    public static void Add(Transform parent, Color color, Vector2 flow)
    {
        const float width = 40f, depth = 7.8f, z = -12.1f; // z từ -8.2 đến -16
        Layer(parent, Texture2D.whiteTexture, color, new Vector3(0, .03f, z), width, depth, Vector2.one, Vector2.zero);
        var tex = RippleTex();
        Layer(parent, tex, new Color(1, 1, 1, .55f), new Vector3(0, .045f, z), width, depth, new Vector2(8, 3), flow);
        Layer(parent, tex, new Color(1, 1, 1, .3f), new Vector3(0, .06f, z), width, depth, new Vector2(5, 2), flow * -.4f + flow * .9f);
    }

    static void Layer(Transform parent, Texture2D tex, Color color, Vector3 pos,
        float w, float d, Vector2 tiles, Vector2 flow)
    {
        var go = new GameObject("waterflow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var m = new Mesh();
        m.vertices = new[] { new Vector3(-w / 2, 0, -d / 2), new Vector3(-w / 2, 0, d / 2),
                             new Vector3(w / 2, 0, d / 2), new Vector3(w / 2, 0, -d / 2) };
        var u = new[] { Vector2.zero, new Vector2(0, tiles.y), tiles, new Vector2(tiles.x, 0) };
        m.uv = u;
        m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        go.AddComponent<MeshFilter>().mesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, color = color };
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.sortingOrder = Mathf.RoundToInt(pos.y * 100);
        var f = go.AddComponent<WaterFlow>();
        f.mesh = m; f.baseUv = u; f.uv = (Vector2[])u.Clone(); f.speed = flow;
    }

    static Texture2D RippleTex()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float a = 2 * Mathf.PI * x / S, b = 2 * Mathf.PI * y / S;
                float n = Mathf.Sin(b * 6 + Mathf.Sin(a * 2) * 1.8f) * Mathf.Sin(a * 3 + Mathf.Sin(b * 2));
                px[y * S + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(n), 4));
            }
        t.SetPixels(px); t.Apply();
        return t;
    }

    void Update()
    {
        if (speed == Vector2.zero) return;
        var o = speed * Time.time;
        o.x = Mathf.Repeat(o.x, 1); o.y = Mathf.Repeat(o.y, 1);
        for (int i = 0; i < uv.Length; i++) uv[i] = baseUv[i] + o;
        mesh.uv = uv;
    }
}
