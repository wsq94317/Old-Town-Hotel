using UnityEngine;
using UnityEngine.Rendering.Universal;
using static HotelDetailMesh.Finish;

// One camera for the three finds. The same object meshes are later placed at
// the front desk. All temporary resources belong to the open page.
public sealed class HotelKeepsakeBench : MonoBehaviour
{
    private Transform _stage;
    private Camera _camera;
    private RenderTexture _picture;
    private Mesh _stand;
    private Transform[] _finds;
    private float _openedAt, _choiceAt;
    private int _chosen = -1;
    private bool _right;

    public RenderTexture Show(HotelKeepsake[] items, HotelSim collection = null)
    {
        int layer = RoomStudioPreview.PreviewLayer;
        _stage = new GameObject("KeepsakeWorkbench").transform;
        _stage.gameObject.hideFlags = HideFlags.DontSave;
        _stage.position = new Vector3(0, -1750, 0);
        _finds = new Transform[items.Length];
        _openedAt = Time.unscaledTime;
        var b = new HotelDetailMesh();
        for (int i = 0; i < items.Length; ++i)
        {
            float x = 1.2f * (i - (items.Length - 1f) * .5f);
            b.At(x,0,0);
            b.Turn(Walnut, Vector3.zero, Vector3.up, 36, .427f,-.10f,.45f,-.079f,.45f,-.018f,.408f,.003f);
            b.Turn(Brass, Vector3.zero, Vector3.up, 36, .452f,-.04f,.452f,-.021f);
            b.Turn(Green, Vector3.zero, Vector3.up, 36, .41f,0,.4f,.015f,0,.015f);
            b.Turn(Laurel, Vector3.zero, Vector3.up, 24, .248f,.016f,0,.016f);
            if (collection != null && !collection.HasKeepsake(items[i]))
            {
                b.Loop(GoldThread, new Vector3(0,.44f,0), .207f,.207f,.022f);
                b.Box(GoldThread,0,.44f,0,.121f,.121f,.038f,roll:45);
                continue;
            }
            var item = _finds[i] = HotelGalleryArt.CreateKeepsake(_stage, items[i]);
            if (item == null) continue;
            item.localPosition = new Vector3(x, .02f, 0);
            item.gameObject.layer = layer;
        }
        _stand = b.Build(_stage.gameObject);
        _stage.gameObject.layer = layer;
        _camera = new GameObject("WorkbenchView").AddComponent<Camera>();
        _camera.transform.SetParent(_stage, false);
        _camera.orthographic = true;
        _camera.orthographicSize = .68f;
        _camera.transform.localRotation = Quaternion.Euler(12,0,0);
        _camera.transform.localPosition = Vector3.up * .423f - _camera.transform.forward * 5;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = new Color(.108f,.243f,.223f);
        _camera.cullingMask = 1 << layer;
        _camera.allowHDR = false;
        _camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        _camera.depth = -51;
        _camera.nearClipPlane = .1f;
        _camera.farClipPlane = 8f;
        var light = new GameObject("DeskLamp").AddComponent<Light>();
        light.transform.SetParent(_stage, false);
        light.transform.localPosition = new Vector3(-.6f, 2f, -2.5f);
        light.cullingMask = 1 << layer;
        light.type = LightType.Point;
        light.range = 6;
        light.intensity = 5;
        light.color = new Color(1,.89f,.71f);
        _picture = new RenderTexture(items.Length * 300,340,24,RenderTextureFormat.ARGB32)
            { name = "HotelKeepsakes", antiAliasing = 2 };
        _picture.Create();
        _camera.targetTexture = _picture;
        _camera.aspect = (float)_picture.width / _picture.height;
        return _picture;
    }

    public void Pick(int index, bool right)
    {
        _choiceAt = Time.unscaledTime;
        _chosen = index;
        _right = right;
    }

    private void Update()
    {
        if (_finds == null) return;
        float time = Time.unscaledTime;
        float t = Mathf.Clamp01((time - _choiceAt) / .42f);
        for (int i = 0; i < _finds.Length; i++)
        {
            var item = _finds[i];
            if (item == null) continue;
            float angle = Mathf.Sin((time - _openedAt) * 1.4f + i) * 12;
            float scale = 1;
            if (i == _chosen)
            {
                angle += Mathf.Sin(t * Mathf.PI * 2) * (1 - t) * 30;
                if (_right) scale = 1 + .1f * Mathf.SmoothStep(0, 1, t);
            }
            else if (_right) scale = 1 - .22f * Mathf.SmoothStep(0, 1, t);
            item.localScale = Vector3.one * scale;
            item.localRotation = Quaternion.Euler(0, angle, 0);
        }
    }

    private void OnDisable()
    {
        if (_stage != null) _stage.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_camera != null) _camera.targetTexture = null;
        if (_picture != null)
        {
            _picture.Release();
            Destroy(_picture);
        }
        if (_stage != null) Destroy(_stage.gameObject);
        if (_stand != null) Destroy(_stand);
    }
}
