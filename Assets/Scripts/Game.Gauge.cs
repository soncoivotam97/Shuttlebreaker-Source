using UnityEngine;

// Vòng lực quanh chân + vòng canh nhịp.
// Lực: nền xanh đậm, đầy dần theo lực, đoạn cuối màu đỏ = lực tối đa.
// Canh nhịp: vòng khép dần khi cầu rơi tới, chuyển XANH LÁ là đá được.
public partial class Game
{
    LineRenderer gaugeTrack, gaugeMax, gaugeFill, gaugeTime;
    float gaugePower = -1f;
    const float GaugeR = .78f, ArcFrom = 40f, ArcTo = 320f; // 0° = phía gần camera

    LineRenderer GaugeLine(string name, float width, int order)
    {
        var go = new GameObject(name);
        var l = go.AddComponent<LineRenderer>();
        // Sprites/Default giữ màu từng đường; Unlit/Transparent bỏ qua màu nên cả vòng trắng xoá
        l.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        l.useWorldSpace = true; l.widthMultiplier = width; l.sortingOrder = order;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false; l.enabled = false;
        return l;
    }

    static void Arc(LineRenderer l, Vector3 c, float r, float from, float to, Color col)
    {
        const int n = 40;
        l.positionCount = n + 1;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
            l.SetPosition(i, c + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
        }
        l.startColor = l.endColor = col; l.enabled = true;
    }

    void UpdateGauge()
    {
        if (gaugeTrack == null)
        {
            gaugeTrack = GaugeLine("gaugeTrack", .13f, 1);
            gaugeMax = GaugeLine("gaugeMax", .13f, 2);
            gaugeFill = GaugeLine("gaugeFill", .09f, 3);
            gaugeTime = GaugeLine("gaugeTime", .06f, 4);
        }
        bool show = screen == Scr.Match && me != null && cutStage < 0 && !paused;
        gaugePower = !show ? -1f : aiming ? aimPower
            : chargeKind != "" ? Mathf.Clamp01(chargeT / .75f) : -1f;
        var c = show ? new Vector3(me.pos.x, .09f, me.pos.z) : Vector3.zero;

        if (gaugePower >= 0f)
        {
            float maxFrom = Mathf.Lerp(ArcFrom, ArcTo, OverPower); // vùng đỏ = đá ra ngoài
            Arc(gaugeTrack, c, GaugeR, ArcFrom, ArcTo, new Color(.08f, .22f, .42f, .85f));
            Arc(gaugeMax, c, GaugeR, maxFrom, ArcTo, new Color(.95f, .16f, .2f, .95f));
            Arc(gaugeFill, c, GaugeR, ArcFrom, Mathf.Lerp(ArcFrom, ArcTo, gaugePower),
                gaugePower > OverPower ? new Color(1f, .3f, .1f, 1f) : new Color(.18f, 1f, .9f, 1f));
            if (phase == "serve")   // vạch trắng: phải đầy qua đây mới qua lưới
            {
                float a = Mathf.Lerp(ArcFrom, ArcTo, ServeMinPower);
                Arc(gaugeTime, c, GaugeR, a - 4f, a + 4f, Color.white);
            }
        }
        else gaugeTrack.enabled = gaugeMax.enabled = gaugeFill.enabled = false;

        bool incoming = show && phase == "rally" && shuttleLive && shuttlePos.z > -.55f;
        if (incoming)
        {
            Vector3 land = PredictLanding();
            incoming = Vector2.Distance(new Vector2(land.x, land.z),
                                        new Vector2(me.pos.x, me.pos.z)) < 1.6f;
        }
        if (incoming)
        {
            bool ready = CanTouch("kick") || CanTouch("receive");
            float r = Mathf.Lerp(.5f, 1.7f, Mathf.Clamp01((shuttlePos.y - .8f) / 2f));
            Arc(gaugeTime, c, r, 0f, 360f,
                ready ? new Color(.3f, 1f, .3f, 1f) : new Color(1f, 1f, 1f, .75f));
        }
        else if (!(gaugePower >= 0f && phase == "serve")) gaugeTime.enabled = false;
    }

}
