using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Rigid toy parts share one mesh per design and joint. No primitive colliders or per-actor materials.</summary>
internal sealed class HotelCastMesh
{
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector3> _normals = new List<Vector3>();
    private readonly List<Material> _surfaces = new List<Material>();
    private readonly List<List<int>> _indices = new List<List<int>>();

    private sealed class Part
    {
        public Mesh mesh;
        public Material[] materials;
    }

    // Keys are bounded by the available costumes and joints, never by actor IDs.
    private static readonly Dictionary<string, Part> Library = new Dictionary<string, Part>();

    internal static void Attach(Transform target, string key, Action<HotelCastMesh> design, bool shadows = true)
    {
        if (!Library.TryGetValue(key, out var part) || part.mesh == null)
        {
            var writer = new HotelCastMesh();
            design(writer);
            var mesh = new Mesh { name = "Cast_" + key, subMeshCount = writer._indices.Count };
            mesh.SetVertices(writer._vertices);
            mesh.SetNormals(writer._normals);
            for (int i = 0; i < writer._indices.Count; i++) mesh.SetTriangles(writer._indices[i], i, false);
            mesh.RecalculateBounds();
            Library[key] = part = new Part { mesh = mesh, materials = writer._surfaces.ToArray() };
        }

        Mount(target, part, shadows);
    }

    internal static void Detail(Transform target, string key, Func<HotelDetailMesh> design, bool shadows = false)
    {
        if (!Library.TryGetValue(key, out var part) || part.mesh == null)
        {
            var mesh = design().Build(target.gameObject, shadows);
            mesh.name = "Cast_" + key;
            Library[key] = new Part { mesh = mesh, materials = target.GetComponent<MeshRenderer>().sharedMaterials };
        }
        else Mount(target, part, shadows);
    }

    private static void Mount(Transform target, Part part, bool shadows)
    {
        if (!target.TryGetComponent<MeshFilter>(out var filter)) filter = target.gameObject.AddComponent<MeshFilter>();
        if (!target.TryGetComponent<MeshRenderer>(out var renderer)) renderer = target.gameObject.AddComponent<MeshRenderer>();
        filter.sharedMesh = part.mesh;
        renderer.sharedMaterials = part.materials;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private List<int> Surface(Material material)
    {
        int index = _surfaces.IndexOf(material);
        if (index >= 0) return _indices[index];
        _surfaces.Add(material);
        var list = new List<int>();
        _indices.Add(list);
        return list;
    }

    private void Vertex(Vector3 point, Vector3 normal)
    {
        _vertices.Add(point);
        _normals.Add(normal);
    }

    private static void Quad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(a); triangles.Add(c); triangles.Add(d);
    }

    private void Join(List<int> triangles, int start, int sides, bool bottom = true, bool top = true)
    {
        for (int i = 0; i < sides; i++)
        {
            int a = start + i, b = start + (i + 1) % sides;
            if (top) { triangles.Add(a); triangles.Add(a + sides); triangles.Add(b + sides); }
            if (bottom) { triangles.Add(a); triangles.Add(b + sides); triangles.Add(b); }
        }
    }

    internal void Oval(Material material, Vector3 centre, Vector3 size, Vector3 angle = default, int sides = 10, float jaw = 0)
    {
        var triangles = Surface(material);
        var rotation = Quaternion.Euler(angle);
        Vector3 r = size * .5f;
        int rows = sides / 2 + 1;
        for (int i = 0; i <= rows; i++)
        {
            float lat = Mathf.PI * (i / (float)rows - .5f);
            float y = Mathf.Sin(lat), spread = Mathf.Max(0, Mathf.Cos(lat));
            for (int j = 0; j < sides; j++)
            {
                float a = Mathf.PI * 2 * j / sides;
                var u = new Vector3(spread * Mathf.Cos(a), y, spread * Mathf.Sin(a));
                var n = new Vector3(u.x / r.x, u.y / r.y, u.z / r.z);
                if (y < 0 && jaw != 0)
                {
                    float width = 1 + jaw * y * y;
                    n.x /= width;
                    n.y -= n.x * r.x * u.x * 2 * jaw * y / r.y;
                    u.x *= width;
                }
                Vertex(centre + rotation * Vector3.Scale(r, u), rotation * n.normalized);
            }
            if (i > 0) Join(triangles, _vertices.Count - sides * 2, sides, i > 1, i < rows);
        }
    }

    // A shallow painted oval, with the same surface normals as the underlying cheek.
    // An independent ellipsoid becomes a pointed wedge when seen in profile.
    internal void Paint(Material material, Vector3 radii, float jaw, float x, float y, float rx, float ry)
    {
        const int segments = 16;
        var triangles = Surface(material);
        int centre = _vertices.Count;
        for (int i = -1; i < segments; i++)
        {
            float t = i * 2 * Mathf.PI / segments;
            float px = i < 0 ? x : x + rx * Mathf.Cos(t);
            float py = i < 0 ? y : y + ry * Mathf.Sin(t);
            float v = py / radii.y;
            float width = v < 0 ? 1 + jaw * v * v : 1;
            float u = px / (radii.x * width);
            float w = Mathf.Sqrt(Mathf.Max(0, 1 - u * u - v * v));
            var n = new Vector3(u / (radii.x * width), v / radii.y, w / radii.z);
            if (v < 0) n.y -= n.x * radii.x * u * 2 * jaw * v / radii.y;
            Vertex(new Vector3(px, py, radii.z * w + .0034f), n.normalized);
            if (i < 0) continue;
            triangles.Add(centre);
            triangles.Add(centre + 1 + i);
            triangles.Add(centre + 1 + (i + 1) % segments);
        }
    }

    // A sewn outline described from bottom to top. Radius in x, height in y, depth in z.
    internal void Profile(Material surface, params Vector3[] outline)
    {
        var triangles = Surface(surface);
        const int sides = 18;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector3 p = outline[i];
            Vector3 v = outline[Math.Min(i + 1, outline.Length - 1)] - outline[Math.Max(i - 1, 0)];
            for (int j = 0; j < sides; j++)
            {
                float angle = Mathf.PI * 2 * j / sides;
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                var normal = new Vector3(x * v.y, -(x * x * v.x + z * z * v.z), z * v.y).normalized;
                Vertex(new Vector3(p.x * x, p.y, p.z * z), normal);
            }
            if (i > 0) Join(triangles, _vertices.Count - sides * 2, sides, outline[i - 1].x > 0, p.x > 0);
        }
    }

    internal void Bar(Material material, Vector3 start, Vector3 end, float radius, int sides = 7)
    {
        var triangles = Surface(material);
        var rotation = Quaternion.FromToRotation(Vector3.up, end - start);
        int first = _vertices.Count;
        for (int row = 0; row < 2; row++)
            for (int j = 0; j < sides; j++)
            {
                float angle = Mathf.PI * 2 * j / sides;
                var n = rotation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vertex((row == 0 ? start : end) + radius * n, n);
            }
        Join(triangles, first, sides);
        for (int i = 1; i < sides - 1; i++)
        {
            triangles.Add(first); triangles.Add(first + i); triangles.Add(first + i + 1);
            triangles.Add(first + sides); triangles.Add(first + sides + i + 1); triangles.Add(first + sides + i);
        }
    }

    internal void Loop(Material material, Vector3 centre, float rx, float ry, float thickness, float yaw = 0)
    {
        var rotation = Quaternion.Euler(0, yaw, 0);
        const int steps = 20;
        var triangles = Surface(material);
        for (int i = 0; i <= steps; i++)
        {
            float a = i * Mathf.PI * 2 / steps;
            float x = Mathf.Cos(a), y = Mathf.Sin(a);
            Vector3 p = centre + rotation * new Vector3(x * rx, y * ry, 0);
            for (int j = 0; j < 6; j++)
            {
                float t = j * Mathf.PI / 3;
                Vector3 n = rotation * new Vector3(Mathf.Cos(t) * x, Mathf.Cos(t) * y, Mathf.Sin(t));
                Vertex(p + n * thickness, n);
            }
            if (i > 0) Join(triangles, _vertices.Count - 12, 6);
        }
    }

    internal void RoundedCase(Material material, Vector3 centre, Vector3 size)
    {
        var suitcase = HotelCraftMesh.For("Suitcase", size, PrimitiveType.Cube);
        if (suitcase == null) { Box(material, centre, size); return; }
        int offset = _vertices.Count;
        var triangles = Surface(material);
        var v = suitcase.vertices;
        var n = suitcase.normals;
        for (int i = 0; i < v.Length; i++) Vertex(centre + v[i], n[i]);
        foreach (int index in suitcase.triangles) triangles.Add(offset + index);
    }

    internal void Box(Material material, Vector3 centre, Vector3 size, Vector3 angle = default)
    {
        var triangles = Surface(material);
        var rotation = Quaternion.Euler(angle);
        var half = size * .5f;
        for (int i = 0; i < 6; i++)
        {
            int axis = i % 3;
            var n = Vector3.zero; n[axis] = i < 3 ? 1 : -1;
            var a = Vector3.zero; a[(axis + 1) % 3] = 1;
            var b = Vector3.Cross(n, a);
            int start = _vertices.Count;
            for (int j = 0; j < 4; j++)
            {
                var corner = n + (j == 1 || j == 2 ? a : -a) + (j < 2 ? -b : b);
                Vertex(centre + rotation * Vector3.Scale(half, corner), rotation * n);
            }
            Quad(triangles, start, start + 1, start + 2, start + 3);
        }
    }

    // A tapered fabric panel follows the coat, including across its curved sides.
    internal void Panel(Material material, Vector3[] outline, float bottom, float left, float right,
        float top, float topLeft, float topRight, float offset = .004f)
    {
        const int cols = 10;
        var triangles = Surface(material);
        int row = 0;
        // Insert every change in slope, including the shoulder and lower hem.
        for (int knot = 0; knot <= outline.Length + 1; knot++)
        {
            float y = knot == 0 ? bottom : knot > outline.Length ? top : outline[knot - 1].y;
            if (knot > 0 && knot <= outline.Length && (y <= bottom || y >= top)) continue;
            float t = Mathf.InverseLerp(bottom, top, y);
            int i = 1;
            while (i + 1 < outline.Length && outline[i].y < y) i++;
            var a = outline[i - 1];
            var b = outline[i];
            var r = Vector3.Lerp(a, b, Mathf.InverseLerp(a.y, b.y, y));
            for (int j = 0; j <= cols; j++)
            {
                float x = Mathf.Lerp(Mathf.Lerp(left, topLeft, t), Mathf.Lerp(right, topRight, t), j / (float)cols);
                float u = Mathf.Clamp(x / Mathf.Max(.001f, r.x), -.99f, .99f);
                float z = Mathf.Sqrt(1f - u * u);
                Vertex(new Vector3(x, y, r.z * z + offset), new Vector3(u * r.z, 0, z * r.x).normalized);
                if (row == 0 || j == 0) continue;
                int p = _vertices.Count - 1;
                Quad(triangles, p - cols - 2, p - cols - 1, p, p - 1);
            }
            row++;
        }
    }
}
