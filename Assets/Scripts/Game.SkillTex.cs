using System.Collections.Generic;
using UnityEngine;

// Texture cho từng skill: nổ khi chân chạm cầu, vòng tung chiêu, vệt chân.
public partial class Game
{
    readonly Dictionary<string, Sprite> fxSprites = new Dictionary<string, Sprite>();
    readonly Dictionary<string, Material> footMats = new Dictionary<string, Material>();

    // flat = true: nằm trên sân; false: luôn quay về camera
    void SpawnFx(string name, Vector3 pos, float size, float life, bool flat)
    {
        var tex = MenuTex(name);
        if (tex == null) return;
        if (!fxSprites.TryGetValue(name, out var sp) || sp == null || sp.texture != tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            fxSprites[name] = sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * .5f, tex.width);
        }
        var go = new GameObject(name);
        go.transform.position = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sp; r.sortingOrder = 5;
        var pop = go.AddComponent<FxPop>();
        pop.cam = cam; pop.size = size; pop.life = life; pop.flat = flat;
    }

    // chiêu đang ra của từng người: đá nhảy, móc, đập đều dùng chung động tác "fire"
    readonly Dictionary<Player, string> footKind = new Dictionary<Player, string>();

    Material FootMat(Player p)
    {
        footKind.TryGetValue(p, out var kind);
        string n = p.clip == "spin" ? "fx_spin" : p.clip == "block" ? "fx_block" : p.clip == "rescue" ? "fx_rescue" :
            kind == "slam" ? "fx_slam" : kind == "jump" ? "fx_jump" : "fx_hook";
        if (footMats.TryGetValue(n, out var m) && m != null) return m;
        var tex = MenuTex(n);
        if (tex == null) return null;
        tex.wrapMode = TextureWrapMode.Clamp;
        return footMats[n] = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
    }
}

public class FxPop : MonoBehaviour
{
    public Camera cam;
    public float size, life;
    public bool flat;
    float t;

    void Start() => Step();
    void Update() { t += Time.deltaTime; Step(); }

    void Step()
    {
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        transform.localScale = Vector3.one * size * Mathf.Lerp(.4f, 1.15f, Mathf.Sqrt(k));
        if (flat) transform.rotation = Quaternion.Euler(90f, t * 90f, 0f);
        else if (cam != null) transform.rotation = cam.transform.rotation;
        GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, 1f - k * k);
    }
}
