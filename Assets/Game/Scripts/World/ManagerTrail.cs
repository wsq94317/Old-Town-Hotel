using UnityEngine;
using UnityEngine.UI;

/// <summary>Non-interactive screen-space dots on the manager's current navigation leg.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ManagerTrail : MaskableGraphic
{
    private readonly Vector3[] _points = new Vector3[64];
    private int _count;
    private Rect _clip;

    public void Track(ManagerController walker, Camera cam, Rect visible)
    {
        _count = walker.ReadWalkPath(_points);
        bool atDoor = walker.Stage == ManagerController.WalkStage.Arrived && walker.WalkRoom > 0
            && (walker.WalkPoint - walker.transform.position).sqrMagnitude < .64f;
        if (atDoor)
        {
            _points[0] = walker.transform.position;
            _count = 1;
        }
        bool show = _count > 1 || atDoor;
        if (gameObject.activeSelf != show) gameObject.SetActive(show);
        if (!show) return;
        for (int i=0; i<_count; i++)
        {
            Vector3 p = cam.WorldToScreenPoint(_points[i] + Vector3.up*.12f);
            _points[i] = rectTransform.InverseTransformPoint(new Vector3(p.x,p.y,0));
        }
        _clip = Rect.MinMaxRect(0,0,0,0);
        _clip.min = (Vector2)rectTransform.InverseTransformPoint(visible.min) + Vector2.one*6;
        _clip.max = (Vector2)rectTransform.InverseTransformPoint(visible.max) - Vector2.one*6;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var edge = new Color32(24,53,45,221);
        var gold = new Color32(255,213,116,255);
        float offset = 14;
        for (int i=1; i<_count; ++i)
        {
            Vector2 a = _points[i-1], b = _points[i];
            float line = (b-a).magnitude;
            while (offset < line && mesh.currentVertCount < 15000)
            {
                var c = Vector2.Lerp(a,b,offset/line);
                if (_clip.Contains(c))
                {
                    Disc(mesh,c,3.9f,edge);
                    Disc(mesh,c,2.75f,gold);
                }
                offset += 14;
            }
            offset -= line;
        }
        if (_count == 0) return;
        Vector2 dest = _points[_count-1];
        if (!_clip.Contains(dest)) return;
        if (_count == 1)
        {
            for (int i = 0; i < 16; ++i)
            {
                float angle = i * (Mathf.PI/8);
                Vector2 c = dest + new Vector2(21*Mathf.Cos(angle),10*Mathf.Sin(angle)-5);
                if (!_clip.Contains(c)) continue;
                Disc(mesh,c,2.8f,edge);
                Disc(mesh,c,1.9f,gold);
            }
            return;
        }
        Disc(mesh,dest,11,edge);
        Disc(mesh,dest,9,gold);
        Disc(mesh,dest,6,edge);
        Disc(mesh,dest,3,gold);
    }

    private static void Disc(VertexHelper mesh, Vector2 centre, float radius, Color32 tint)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(centre,tint,Vector2.zero);
        const int sides = 12;
        for (int i=0;i<sides;i++)
        {
            float angle = i * (Mathf.PI*2 / sides);
            mesh.AddVert(centre + radius*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),tint,Vector2.zero);
        }
        for (int i=0;i<sides;i++)
            mesh.AddTriangle(start,start+1+(i+1)%sides,start+1+i);
    }
}
