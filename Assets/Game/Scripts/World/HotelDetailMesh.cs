using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Low-poly trim for the lobby and uniforms. The existing hotel shader projects its
/// textures in world space, so each rigid assembly needs only positions and normals.
/// Batches by surface without instantiating primitive GameObjects or colliders.
/// </summary>
internal sealed class HotelDetailMesh
{
    internal enum Finish
    {
        Walnut, Oak, Brass, Paper, Ink, Green, Red, Claret, GoldThread, Ivory, Blue, Plum, Opal, Stone,
        Limestone, Travertine, Malachite, Sky, Water, Laurel, Fern, Lime, Clay
    }
    private static Material Surface(Finish finish)
    {
        // Reuse the packaged finishes through the same cache as the room models.
        (string part, string tint) = finish switch
        {
            Finish.Walnut => ("Wood", "#331C12"),
            Finish.Oak => ("Wood", "#754D31"),
            Finish.Brass => ("Brass", "#D8B56D"),
            Finish.Paper => ("Paper", "#F3E9CF"),
            Finish.Ink => ("Ink", "#212629"),
            Finish.Green => ("Fabric", "#28655B"),
            Finish.Red => ("Fabric", "#964E43"),
            Finish.Claret => ("Fabric", "#611919"),
            Finish.GoldThread => ("Fabric", "#D1AF6B"),
            Finish.Ivory => ("Fabric", "#FFF0D4"),
            Finish.Blue => ("Fabric", "#548C97"),
            Finish.Plum => ("Fabric", "#665B83"),
            Finish.Opal => ("Shade", "#FFE0A1"),
            Finish.Limestone => ("Tile", "#ECDBC0"),
            Finish.Travertine => ("Tile", "#DCC49D"),
            Finish.Malachite => ("Tile", "#265951"),
            Finish.Sky => ("Tile", "#B8DAD7"),
            Finish.Water => ("Tile", "#59AAA7"),
            Finish.Laurel => ("Leaf", "#2A533B"),
            Finish.Fern => ("Leaf", "#59854B"),
            Finish.Lime => ("Leaf", "#A5AD50"),
            Finish.Clay => ("Tile", "#C36F4B"),
            _ => ("Tile", "#7A7061")
        };
        return HotelSurfaceLibrary.For(part, HotelVisualStyle.C(tint));
    }

    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<Vector3> _normals = new List<Vector3>();
    private readonly List<Finish> _finishes = new List<Finish>();
    private readonly List<List<int>> _submeshes = new List<List<int>>();
    private Vector3 _origin;
    private Quaternion _rotation = Quaternion.identity;

    internal void At(float x, float y, float z, float yaw = 0, float roll = 0)
    {
        _origin = new Vector3(x, y, z);
        _rotation = Quaternion.Euler(0, yaw, roll);
    }

    private List<int> Indices(Finish finish)
    {
        int index = _finishes.IndexOf(finish);
        if (index >= 0) return _submeshes[index];
        _finishes.Add(finish);
        var indices = new List<int>();
        _submeshes.Add(indices);
        return indices;
    }

    private void Vertex(Vector3 p, Vector3 normal)
    {
        _points.Add(_origin + _rotation * p);
        _normals.Add(_rotation * normal);
    }

    private static void Quad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(c); triangles.Add(d); triangles.Add(a);
    }

    private void Side(List<int> indices, Vector3 centre, Vector3 offset, Vector3 across, Vector3 up)
    {
        int start = _points.Count;
        Vector3 n = offset.normalized, p = centre + offset;
        Vertex(p - across - up, n); Vertex(p + across - up, n);
        Vertex(p + across + up, n); Vertex(p - across + up, n);
        Quad(indices, start, start + 1, start + 2, start + 3);
    }

    internal void Box(Finish finish, float x, float y, float z, float w, float h, float d,
        float yaw = 0, float roll = 0, bool bevel = false)
    {
        var indices = Indices(finish);
        var p = new Vector3(x, y, z);
        var angle = Quaternion.Euler(0, yaw, roll);
        if (bevel)
        {
            var template = HotelCraftMesh.For("Wood", new Vector3(w, h, d), PrimitiveType.Cube);
            if (template != null)
            {
                int start = _points.Count;
                var positions = template.vertices;
                var normals = template.normals;
                for (int i = 0; i < positions.Length; i++)
                    Vertex(p + angle * positions[i], angle * normals[i]);
                foreach (int i in template.triangles) indices.Add(start + i);
                return;
            }
        }
        Vector3 a = angle * new Vector3(w * .5f, 0, 0);
        Vector3 b = angle * new Vector3(0, h * .5f, 0);
        Vector3 c = angle * new Vector3(0, 0, d * .5f);
        Side(indices, p, a, b, c); Side(indices, p, -a, c, b);
        Side(indices, p, b, c, a); Side(indices, p, -b, a, c);
        Side(indices, p, c, a, b); Side(indices, p, -c, b, a);
    }

    // A flush inlay has a single visible face. Avoid six-sided boxes for tiled floors.
    internal void Inlay(Finish finish, float x, float y, float z, float w, float d, float yaw = 0)
    {
        var orientation = Quaternion.Euler(0, yaw, 0);
        int start = _points.Count;
        Vector3 p = new Vector3(x, y, z), a = orientation * Vector3.right * (w * .5f),
            b = orientation * Vector3.forward * (d * .5f);
        Vertex(p - a - b, Vector3.up); Vertex(p - a + b, Vector3.up);
        Vertex(p + a + b, Vector3.up); Vertex(p + a - b, Vector3.up);
        Quad(Indices(finish), start, start + 1, start + 2, start + 3);
    }

    internal void Face(Finish finish, Vector3 a, Vector3 b, Vector3 c)
    {
        var indices = Indices(finish);
        int i = _points.Count;
        var normal = Vector3.Cross(b - a, c - a).normalized;
        Vertex(a, normal); Vertex(b, normal); Vertex(c, normal);
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
    }

    private static float Shape(float n, float exponent) =>
        exponent == 1 ? n : Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), exponent);

    // Soft upholstery uses a superellipsoid. An exponent of one produces a regular oval.
    internal void Oval(Finish finish, float x, float y, float z, float w, float h, float d,
        float roll = 0, float pitch = 0, float exponent = 1, int sides = 10)
    {
        var indices = Indices(finish);
        var p = new Vector3(x, y, z);
        var angle = Quaternion.Euler(pitch, 0, roll);
        int bands = sides / 2;
        for (int j = 0; j <= bands; j++)
        {
            float latitude = (j / (float)bands - .5f) * Mathf.PI;
            float a = j == 0 || j == bands ? 0 : Mathf.Cos(latitude);
            float b = Mathf.Sin(latitude);
            int start = _points.Count;
            for (int i = 0; i < sides; i++)
            {
                float theta = i * (2 * Mathf.PI / sides);
                float u = Mathf.Cos(theta) * a, v = Mathf.Sin(theta) * a;
                var r = new Vector3(w * Shape(u, exponent), h * Shape(b, exponent), d * Shape(v, exponent));
                var n = new Vector3(Shape(u, 2 - exponent) / w, Shape(b, 2 - exponent) / h,
                    Shape(v, 2 - exponent) / d);
                Vertex(p + angle * (r * .5f), angle * n.normalized);
                if (j == 0) continue;
                int m = start + i, k = start + (i + 1) % sides;
                if (j != bands) { indices.Add(m - sides); indices.Add(m); indices.Add(k); }
                if (j != 1) { indices.Add(k); indices.Add(k - sides); indices.Add(m - sides); }
            }
        }
    }

    // Revolve a bottom-to-top profile of (radius, height) pairs around a local axis.
    // Split rings at the joins to keep the rolled brass lips and plinths crisp.
    internal void Turn(Finish finish, Vector3 centre, Vector3 axis, int sides, params float[] profile)
    {
        var indices = Indices(finish);
        var orientation = Quaternion.FromToRotation(Vector3.up, axis);
        for (int j = 0; j + 3 < profile.Length; j += 2)
        {
            float r0 = profile[j], y0 = profile[j + 1], r1 = profile[j + 2], y1 = profile[j + 3];
            int start = _points.Count;
            for (int s = 0; s < sides; s++)
            {
                float angle = s * Mathf.PI * 2 / sides;
                var radial = orientation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var n = (radial * (y1 - y0) + axis * (r0 - r1)).normalized;
                Vertex(centre + axis * y0 + radial * r0, n);
                Vertex(centre + axis * y1 + radial * r1, n);
            }
            for (int s = 0; s < sides; s++)
            {
                int a = start + s * 2, b = start + ((s + 1) % sides) * 2;
                if (r1 > 0) { indices.Add(a); indices.Add(a + 1); indices.Add(b + 1); }
                if (r0 > 0) { indices.Add(b + 1); indices.Add(b); indices.Add(a); }
            }
        }
    }

    // Closed loops for key heads or an open half-ellipse for a luggage cart arch.
    internal void Loop(Finish finish, Vector3 centre, float rx, float ry, float tube,
        bool arch = false, bool flat = false, int steps = 16)
    {
        var indices = Indices(finish);
        int start = _points.Count;
        const int facets = 6;
        var rotation = flat ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
        for (int i = 0; i <= steps; i++)
        {
            float t = i * Mathf.PI * (arch ? 1 : 2) / steps;
            float x = Mathf.Cos(t), y = Mathf.Sin(t);
            var rim = rotation * new Vector3(rx * x, ry * y, 0);
            var normal = new Vector3(x / rx, y / ry, 0).normalized;
            for (int j = 0; j < facets; j++)
            {
                float a = j * Mathf.PI * 2 / facets;
                var n = rotation * (normal * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a));
                Vertex(centre + rim + tube * n, n);
                if (i == 0) continue;
                int p = start + i * facets + j, q = start + i * facets + (j + 1) % facets;
                Quad(indices, p - facets, p, q, q - facets);
            }
        }
    }

    internal Mesh Build(GameObject target, bool shadows = false)
    {
        var mesh = new Mesh { name = target.name, subMeshCount = _submeshes.Count };
        mesh.SetVertices(_points);
        mesh.SetNormals(_normals);
        var materials = new Material[_submeshes.Count];
        for (int i = 0; i < materials.Length; i++)
        {
            mesh.SetTriangles(_submeshes[i], i, false);
            materials[i] = Surface(_finishes[i]);
        }
        mesh.RecalculateBounds();
        target.layer = 2; // Ignore Raycast
        target.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = target.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return mesh;
    }
}
