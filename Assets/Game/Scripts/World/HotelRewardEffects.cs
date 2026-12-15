using UnityEngine;
using UnityEngine.UI;

/// <summary>One transient mesh per surface. The HUD owns the payout, label, and sound.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HotelRewardEffects : MaskableGraphic, ILayoutIgnorer
{
    private const int Segments = 24;
    private static readonly Vector2[] Circle = BuildCircle();
    private Vector2 _from, _to;
    private int _count;
    private bool _grand, _retired, _keys, _tip;
    private double _started;
    private float _progress;

    public bool ignoreLayout => true;
    public override bool Raycast(Vector2 screenPoint, Camera eventCamera) => false;

    /// <summary>Both coordinates are relative to the surface's bottom left, regardless of pivot.</summary>
    public static void Play(RectTransform surface, Vector2 from01, Vector2 to01, int count, bool grand)
        => Begin(surface, from01, to01, count, grand, false);

    // A small tray beside the receipt. All geometry stays inside its rect.
    public static void Tip(RectTransform surface, bool triple)
        => Begin(surface, new Vector2(.22f,.28f), new Vector2(.78f,.5f), triple ? 8 : 4, triple, false, true);

    public static void HandOverKeys(RectTransform surface, int count)
    {
        if (count > 0) Begin(surface, new Vector2(.5f,.36f), new Vector2(.78f,.51f), count, true, true);
    }

    private static bool EnabledOn(RectTransform surface) => surface != null && surface.gameObject.activeInHierarchy
        && !HotelPreferences.ReduceMotion && WorldManagementHud.AllowsReward(surface);

    private static void Begin(RectTransform surface, Vector2 from01, Vector2 to01, int count, bool grand, bool keys, bool tip = false)
    {
        if (!Application.isPlaying || !EnabledOn(surface)) return;
        HotelRewardEffects fx = null;
        for (int i = surface.childCount - 1; i >= 0; i--)
        {
            if (!surface.GetChild(i).TryGetComponent<HotelRewardEffects>(out var prior) || prior._retired) continue;
            fx = prior;
            break;
        }
        if (fx == null)
        {
            var node = new GameObject("Hotel reward", typeof(RectTransform), typeof(CanvasRenderer));
            node.layer = surface.gameObject.layer;
            var rect = (RectTransform)node.transform;
            rect.SetParent(surface, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            fx = node.AddComponent<HotelRewardEffects>();
            fx.raycastTarget = false;
        }
        fx.transform.SetAsLastSibling();
        fx._from = UnitPoint(from01);
        fx._to = UnitPoint(to01);
        fx._keys = keys;
        fx._tip = tip;
        fx._count = keys ? Mathf.Clamp(count, 1, 4) : Mathf.Clamp(count, 3, 16);
        fx._grand = grand;
        fx._started = Time.unscaledTimeAsDouble;
        fx._progress = 0;
        fx.SetVerticesDirty();
    }

    private static Vector2 UnitPoint(Vector2 p) => new Vector2(
        float.IsNaN(p.x) ? .5f : Mathf.Clamp01(p.x), float.IsNaN(p.y) ? .5f : Mathf.Clamp01(p.y));

    private void Update()
    {
        if (_retired) return;
        _progress = (float)(Time.unscaledTimeAsDouble - _started) / (_grand ? 1.20f : .97f);
        if (_progress >= 1 || !EnabledOn(transform.parent as RectTransform) || canvas == null || !canvas.isActiveAndEnabled || canvasRenderer.GetInheritedAlpha() <= 0)
            Retire();
        else SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (Application.isPlaying) Retire();
    }

    private void Retire()
    {
        if (_retired) return;
        _retired = true;
        canvasRenderer.Clear();
        Destroy(gameObject);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        if (_retired || _count == 0 || rect.width < 2 || rect.height < 2 || !EnabledOn(transform.parent as RectTransform)) return;
        var paint = new Painter(mesh, rect);
        float unit = _tip ? Mathf.Min(rect.width * .065f, rect.height * .16f)
            : Mathf.Min(rect.width, rect.height) * (_grand ? .027f : .024f);
        var source = paint.Inset(rect.min + Vector2.Scale(_from, rect.size), unit * 1.5f);
        var target = paint.Inset(rect.min + Vector2.Scale(_to, rect.size), unit * 1.5f);
        // Keep the room reward below the header and its handover message.
        if (_keys)
        {
            float ceiling = Mathf.Max(rect.center.y - rect.height * .11f, rect.yMax - 373f - unit * 3);
            target.y = Mathf.Min(target.y, ceiling);
            source.y = Mathf.Min(source.y, ceiling - 3 * unit);
        }
        float time = _progress;

        int ribbons = _keys ? 6 : _grand ? 12 : 5;
        for (int i = 0; i < ribbons; i++)
            paint.Ribbon(source, _tip ? .33f * unit : _keys ? .62f * unit : unit, i, time, _grand);

        for (int i = 0; i < _count; i++)
        {
            float t = (time - .22f * i / Mathf.Max(1, _count - 1)) / .65f;
            if (t <= 0 || t >= 1) continue;
            float lane = _keys ? (i - (_count - 1) * .5f) * .44f : Mathf.Repeat(i * .618034f + .5f, 1f) * 2 - 1;
            float variation = Mathf.Repeat(.28f + .391f * i, 1f);
            float rise = Mathf.Clamp01(t / .33f);
            rise = rise * (2 - rise);
            float collect = Mathf.SmoothStep(0, 1, (t - .19f) / .81f);
            var fan = new Vector2(lane * (_grand ? 10f : 8f), _keys ? 1.7f + 1.3f * variation : 4 + 5 * variation);
            if (_tip) fan = Vector2.Scale(fan, new Vector2(.42f, .29f));
            var centre = Vector2.Lerp(source + fan * (unit * rise), target, collect);
            centre = paint.Inset(centre, unit * 1.5f);
            float radius = unit * (.88f + variation * .18f) * Mathf.SmoothStep(0, 1, t / .13f)
                * (1 + .23f * Mathf.Sin(rise * Mathf.PI) - .49f * collect);
            float alpha = Mathf.Clamp01((1 - t) * 9);
            float angle = lane * .45f + .35f * Mathf.Sin(t * 6 + i);
            float roll = (t * (1.0f + .34f * variation) + .055f * i) * Mathf.PI;
            if (_keys) paint.Key(centre, radius * 1.32f, angle + .38f, alpha);
            else paint.Coin(centre, radius, angle, roll, alpha);
        }

        // A brief twinkle at the destination covers the last staggered arrivals.
        if (time > .60f)
        {
            int rays = _grand ? 8 : 4;
            for (int i = 0; i < rays; i++)
            {
                float t = (time - .60f - (i % 3) * .04f) / .32f;
                if (t <= 0 || t >= 1) continue;
                var centre = target + Circle[i * Segments / rays] * (unit * (1 + t * 2.4f));
                paint.Glint(centre, unit * .55f * Mathf.Sin(t * Mathf.PI), 1);
            }
        }
    }

    private static Vector2[] BuildCircle()
    {
        var points = new Vector2[Segments];
        for (int i = 0; i < Segments; i++)
        {
            float a = i * (2 * Mathf.PI / Segments);
            points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
        return points;
    }

    // No sprites, per-particle GameObjects or independent tween lifetimes.
    private readonly struct Painter
    {
        private readonly VertexHelper _mesh;
        private readonly Rect _rect;
        public Painter(VertexHelper mesh, Rect rect) { _mesh = mesh; _rect = rect; }

        public Vector2 Inset(Vector2 p, float margin) => new Vector2(
            Mathf.Clamp(p.x, _rect.xMin + margin, _rect.xMax - margin),
            Mathf.Clamp(p.y, _rect.yMin + margin, _rect.yMax - margin));

        private static Color32 Tint(int rgb, float alpha) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(255 * Mathf.Clamp01(alpha)));

        private void Vertex(Vector2 p, Color32 color) => _mesh.AddVert(Inset(p, 0), color, Vector2.zero);

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int first = _mesh.currentVertCount;
            Vertex(a, color); Vertex(b, color); Vertex(c, color); Vertex(d, color);
            _mesh.AddTriangle(first, first + 1, first + 2);
            _mesh.AddTriangle(first, first + 2, first + 3);
        }

        private void Oval(Vector2 centre, Vector2 u, Vector2 v, int light, int dark, float opacity)
        {
            int first = _mesh.currentVertCount;
            var hi = Tint(light, opacity);
            var lo = Tint(dark, opacity);
            Vertex(centre, Color32.Lerp(lo, hi, .54f));
            for (int i = 0; i < Segments; i++)
            {
                var p = Circle[i];
                Vertex(centre + u * p.x + v * p.y, Color32.Lerp(lo, hi, .5f + p.y * .42f - p.x * .28f));
                if (i > 0) _mesh.AddTriangle(first, first + i + 1, first + i);
            }
            _mesh.AddTriangle(first, first + 1, first + Segments);
        }

        // Brass shaft with a stepped bit and a teal enamel bow. All the
        // surfaces share one mesh and one opacity, including the glint.
        public void Key(Vector2 centre, float r, float angle, float alpha)
        {
            var u = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            var v = new Vector2(-u.y, u.x);
            var bow = centre + v * .88f;
            Bar(centre, u, v, .00f, -.64f, .22f, 1.21f, Tint(0x633316, alpha));
            Bar(centre, u, v, .30f, -1.44f, .44f, .37f, Tint(0x633316, alpha));
            Bar(centre, u, v, .28f, -.82f, .36f, .14f, Tint(0x633316, alpha));
            Bar(centre, u, v, .31f, -1.39f, .33f, .23f, Tint(0xEB9F37, alpha));
            Bar(centre, u, v, .28f, -.81f, .29f, .08f, Tint(0xFFD46B, alpha));
            Bar(centre, u, v, -.02f, -.62f, .13f, 1.13f, Tint(0xFFC04C, alpha));
            Bar(centre, u, v, -.07f, -.60f, .05f, 1.04f, Tint(0xFFEF9A, alpha));
            Oval(bow - v * .08f, u, v, 0xBA7226, 0x52240D, alpha);
            Oval(bow, u * .94f, v * .94f, 0xFFFFCE, 0xDB8220, alpha);
            Oval(bow, u * .73f, v * .73f, 0x52836D, 0x072D2A, alpha);
            Stamp(bow, u, v, Tint(0xFFD782, alpha));
            Glint(bow - u * .64f + v * .64f, .42f * r, alpha);
        }

        private void Bar(Vector2 centre, Vector2 u, Vector2 v, float x, float y, float w, float h, Color32 color)
        {
            var p = centre + u * x + v * y;
            Quad(p - u*w - v*h, p - u*w + v*h, p + u*w + v*h, p + u*w - v*h, color);
        }

        public void Coin(Vector2 centre, float r, float angle, float roll, float alpha)
        {
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float turn = Mathf.Abs(Mathf.Sin(roll));
            var u = axis * (r * (1 - .49f * turn * turn));
            var v = new Vector2(-axis.y, axis.x) * r;
            var depth = (axis * (.04f + turn * .17f) * r - v * .14f);
            Oval(centre + depth, u, v, 0xD58014, 0x723609, alpha);
            Oval(centre, u, v, 0xFFFAD0, 0xBD650A, alpha);
            Oval(centre, u * .86f, v * .86f, 0xA55108, 0xFFF09D, alpha);
            Oval(centre, u * .76f, v * .76f, 0xFFF196, 0xF79914, alpha);
            // Double-struck hotel monogram and a travelling highlight on the milled rim.
            Stamp(centre - v * .065f, u, v, Tint(0xFFF8AD, alpha));
            Stamp(centre, u, v, Tint(0x9B4D0A, alpha));
            Glint(centre - u * .64f + v * .66f, r * (.10f + .31f * (1 - turn)), alpha);
        }

        private void Stamp(Vector2 o, Vector2 u, Vector2 v, Color32 ink)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var p = o + u * (.26f * side);
                Quad(p - u * .09f - v * .43f, p - u * .09f + v * .43f,
                     p + u * .09f + v * .43f, p + u * .09f - v * .43f, ink);
            }
            Quad(o - u * .18f - v * .07f, o - u * .18f + v * .09f,
                 o + u * .18f + v * .09f, o + u * .18f - v * .07f, ink);
        }

        public void Glint(Vector2 o, float r, float opacity)
        {
            var ink = Tint(0xFFFBD8, opacity);
            Vector2 u = Vector2.right * r, v = Vector2.up * r;
            Quad(o - u * .18f, o + v, o + u * .18f, o - v, ink);
            Quad(o - u * .83f, o + v * .18f, o + u * .83f, o - v * .18f, ink);
        }

        public void Ribbon(Vector2 source, float unit, int i, float time, bool grand)
        {
            float t = (time - (i % 4) * .023f) * (grand ? 1.25f : 1.55f);
            if (t <= 0 || t >= 1) return;
            float phase = i * 2.4f, side = i % 2 == 0 ? -1 : 1;
            float fall = t * (32 + 9 * Mathf.Sin(phase) - t * 33);
            var centre = source + new Vector2(side * (7 + (i % 5) * 2) * t, fall) * unit;
            float a = phase + t * 10 * side;
            var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (unit * .51f);
            var v = new Vector2(-u.y, u.x) * .26f;
            float alpha = Mathf.Clamp01((1 - t) * 3);
            int color = i % 3 == 0 ? 0xEA7553 : i % 3 == 1 ? 0x43BBA7 : 0xFFCC53;
            Quad(centre - u - v, centre - u + v, centre + v * 2, centre, Tint(color, alpha));
            Quad(centre, centre + v * 2, centre + u - v, centre + u - v * 3, Tint(color, alpha * .74f));
        }
    }
}
