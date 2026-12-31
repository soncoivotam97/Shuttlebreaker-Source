using UnityEngine;

// Đồ nổi trên mặt nước: nhấp nhô, nghiêng nhẹ, trôi ngang rồi vòng lại.
public class Floating : MonoBehaviour
{
    float drift, phase, baseY;
    const float Edge = 14f;

    public static void AddRiver(Transform parent)
    {
        var wood = World.Mat(new Color(.55f, .32f, .16f), .25f);
        var straw = World.Mat(new Color(.86f, .70f, .36f), .1f);
        var pad = World.Mat(new Color(.20f, .55f, .24f), .3f);
        var pink = World.Mat(new Color(1f, .55f, .70f), .3f);

        var boat = Make(parent, new Vector3(-3.5f, .12f, -11f), .18f);
        World.Box(boat, Vector3.zero, new Vector3(2f, .24f, .66f), wood);
        World.Box(boat, new Vector3(1.15f, .08f, 0), new Vector3(.5f, .16f, .4f), wood, 0);
        World.Box(boat, new Vector3(-.1f, .62f, 0), new Vector3(.9f, .08f, .72f), straw);
        World.Box(boat, new Vector3(-.5f, .36f, 0), new Vector3(.06f, .5f, .06f), wood);
        World.Box(boat, new Vector3(.3f, .36f, 0), new Vector3(.06f, .5f, .06f), wood);

        for (int i = 0; i < 9; i++)
        {
            var leaf = Make(parent, new Vector3(-9f + i * 2.2f, .08f, -9.6f - (i % 3) * .7f), .1f);
            World.Sphere(leaf, Vector3.zero, new Vector3(.5f, .03f, .5f), pad);
            if (i % 3 == 0) World.Sphere(leaf, new Vector3(0, .08f, 0), Vector3.one * .16f, pink);
        }
    }

    public static void AddSea(Transform parent)
    {
        var red = World.Mat(new Color(.92f, .28f, .22f), .3f);
        var white = World.Mat(Color.white, .3f);
        for (int i = 0; i < 3; i++)
        {
            var buoy = Make(parent, new Vector3(-5f + i * 5f, .14f, -10.5f - (i % 2)), 0f);
            World.Sphere(buoy, Vector3.zero, Vector3.one * .34f, red);
            World.Sphere(buoy, new Vector3(0, .2f, 0), Vector3.one * .16f, white);
        }
    }

    static Transform Make(Transform parent, Vector3 pos, float drift)
    {
        var go = new GameObject("floating");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var f = go.AddComponent<Floating>();
        f.drift = drift; f.baseY = pos.y; f.phase = pos.x * 1.7f;
        return go.transform;
    }

    void Update()
    {
        var p = transform.localPosition;
        p.x += drift * Time.deltaTime;
        if (p.x > Edge) p.x = -Edge;
        p.y = baseY + Mathf.Sin(Time.time * 1.6f + phase) * .05f;
        transform.localPosition = p;
        transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.3f + phase) * 3f);
    }
}
