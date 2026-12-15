using UnityEngine;
using UnityEngine.UI;

/// <summary>North-up plan. The pale box is the playable area projected onto this
/// floor, the arrow points along the camera, and the red counter marks reception.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HotelLocator : MaskableGraphic
{
    private Vector2 _centre, _right, _up;
    private bool _lobby;
    private static float Width => HotelFloorPlan.Width;
    private static float Depth => HotelFloorPlan.Depth;
    private static readonly Color32 Ink = new(19, 54, 45, 255), Room = new(206, 183, 135, 255),
        Lawn = new(81, 135, 100, 255), Runner = new(159, 68, 46, 255), Paper = new(255, 243, 204, 255),
        Focus = new(255, 199, 77, 255);

    public void Track(ManagerCameraRig cameraRig, Rect visible)
    {
        var cam = cameraRig.GetComponent<Camera>();
        if (cam == null || visible.width <= 0 || visible.height <= 0) return;
        Vector3 p = cameraRig.FocusPoint;
        Vector2 centre = new Vector2(p.x, p.z);
        float unit = cam.orthographicSize / Mathf.Max(1, cam.pixelHeight);
        var h = cameraRig.transform.right;
        Vector2 right = new Vector2(h.x,h.z).normalized;
        Vector2 up = Vector2.Perpendicular(right) * (unit * visible.height / Mathf.Max(.25f, -cameraRig.transform.forward.y));
        right *= unit * visible.width;
        bool lobby = cameraRig.ViewedFloor == 0;
        if (_lobby == lobby && (_centre-centre).sqrMagnitude < .001f &&
            (_right-right).sqrMagnitude < .001f && (_up-up).sqrMagnitude < .001f) return;
        _lobby = lobby;
        _centre = centre;
        _right = right;
        _up = up;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float scale = Mathf.Min((r.width - 7) / Width, (r.height - 7) / Depth);
        if (scale <= 0) return;
        Vector2 origin = r.center;
        void Box(float x, float y, float w, float d, Color32 fill)
        {
            var c = origin + new Vector2(x,y)*scale;
            var a = new Vector2(w,d)*(.5f * scale);
            Quad(mesh, new Vector2(c.x-a.x,c.y-a.y),new Vector2(c.x-a.x,c.y+a.y),
                new Vector2(c.x+a.x,c.y+a.y),new Vector2(c.x+a.x,c.y-a.y), fill);
        }
        Box(0, 0, Width, Depth, Room);
        if (HotelFloorPlan.Compact)
        {
            if (_lobby)
            {
                Box(0, 0, 18, 13, Paper);
                Box(0, -2, 3, 11, Runner);
                Box(0, 3, 8, 3, Runner);
                Box(-Width * .5f + 2.5f, 0, 4, 13, Lawn);
            }
            else
            {
                Box(0, 0, Width, 3, Paper);
                for (int i = 0; i < HotelFloorPlan.KeysPerFloor / 2; i++)
                    Box(Width * .5f - 5 - i * 5, 0, .38f, 13, Paper);
            }
            Box(HotelFloorPlan.LiftX, 0, 2.5f, 3.5f, Ink);
        }
        else
        {
            Box(0,0,17,40,Paper);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s*24,0,29,12,Lawn);
                Box(s*24,-12,30,2.2f,Paper);
                Box(s*24,12,30,2.2f,Paper);
                Box(s*39,0,2,26,Paper);
            }
            if (_lobby)
            {
                Box(0,-9,4,22,Runner);
                Box(0,3,10,4,Runner);
            }
        }
        var a = Clip(_centre - _right - _up);
        var b = Clip(_centre - _right + _up);
        var c = Clip(_centre + _right + _up);
        var d = Clip(_centre + _right - _up);
        Vector2 Clip(Vector2 p) => origin + new Vector2(Mathf.Clamp(p.x,-43,43),Mathf.Clamp(p.y,-20,20))*scale;
        Quad(mesh,a,b,c,d,new Color32(16,70,57,122));
        Edge(mesh,a,b); Edge(mesh,b,c); Edge(mesh,c,d); Edge(mesh,d,a);

        Vector2 mid = Clip(_centre), v = _up.normalized, xAxis = Vector2.Perpendicular(v);
        void Arrow(float size, Color32 paint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(mid + v*size,paint,Vector2.zero);
            mesh.AddVert(mid - v*(size*.66f) - xAxis*(size*.74f),paint,Vector2.zero);
            mesh.AddVert(mid - v*(size*.29f),paint,Vector2.zero);
            mesh.AddVert(mid - v*(size*.66f) + xAxis*(size*.74f),paint,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }
        Arrow(7.7f, Ink);
        Arrow(5.4f, Focus);
    }

    private static void Edge(VertexHelper m, Vector2 from, Vector2 to)
    {
        Vector2 a = Vector2.Perpendicular(to-from).normalized * .72f;
        Quad(m,from-a,from+a,to+a,to-a,Paper);
    }

    private static void Quad(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 paint)
    {
        int i = m.currentVertCount;
        m.AddVert(a,paint,Vector2.zero);m.AddVert(b,paint,Vector2.zero);
        m.AddVert(c,paint,Vector2.zero);m.AddVert(d,paint,Vector2.zero);
        m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
    }
}
