using TMPro;
using UnityEngine;
using static HotelDetailMesh.Finish;

/// <summary>Small enamel signs. Face the whole sign toward the lens, even in plan view.
/// The overview has its own labels. No overlay canvas, pointer surface or real light.</summary>
[DefaultExecutionOrder(130), DisallowMultipleComponent]
public sealed class HotelLobbyPlaque : MonoBehaviour
{
    private Camera _camera;
    private Transform _panel;
    private TextMeshPro _caption;
    private Mesh _frame;
    private bool _desk;
    internal static readonly Vector3 ReceptionPosition = new Vector3(-.55f,1.985f,3.17f);

    internal static HotelLobbyPlaque Create(Transform parent, string name, Vector3 position,
        string caption, float width = 2.68f, bool desk = false)
    {
        var sign = HotelCharacterArt.Joint(parent, name, position).gameObject.AddComponent<HotelLobbyPlaque>();
        sign._desk = desk;
        sign.Build(caption, width);
        return sign;
    }

    internal static void Create(Transform parent, string name, Vector3 position,
        string chinese, string english, float width = 2.68f, bool desk = false)
    {
        var plaque = Create(parent, name, position, GameText.UseChinese ? chinese : english, width, desk);
        HotelSignText.Bind(plaque, chinese, english);
    }

    private void Build(string caption, float width)
    {
        _panel = HotelCharacterArt.Joint(transform, "Enamel", Vector3.zero);
        var b = new HotelDetailMesh();
        float h = _desk ? .86f : .68f;
        // A thin return on the back catches light when the camera orbits the room.
        b.Box(Brass, 0, 0, .057f, width, h, .074f, bevel: true);
        b.Box(_desk ? Green : Malachite, 0, 0, .018f, width - .079f, h - .079f, .027f);
        float offset = 0;
        if (_desk)
        {
            // Gilded service bell, repeated on the carpet from the street door.
            offset = .33f;
            b.At(-width / 2 + .48f, -.014f, -.018f);
            b.Oval(GoldThread, 0, -.012f, 0, .53f, .447f, .04f, sides: 18);
            b.Box(Green, 0, -.191f, -.024f, .56f, .143f, .02f);
            b.Box(GoldThread, 0, -.19f, -.054f, .63f, .07f, .022f);
            b.Box(GoldThread, 0, .228f, 0, .153f, .065f, .039f);
        }
        _frame = b.Build(_panel.gameObject);
        var label = new GameObject("Lettering", typeof(RectTransform)) { layer = 2 };
        label.transform.SetParent(_panel, false);
        label.transform.localPosition = new Vector3(offset, .014f, -.029f);
        _caption = label.AddComponent<TextMeshPro>();
        _caption.font = WorldManagementHud.PresentationFont;
        _caption.rectTransform.sizeDelta = new Vector2(width - offset * 2 - .23f, h - .085f);
        _caption.textWrappingMode = TextWrappingModes.NoWrap;
        _caption.alignment = TextAlignmentOptions.Midline;
        _caption.enableAutoSizing = true;
        _caption.fontSizeMin = 2.2f;
        _caption.fontSizeMax = _desk ? 5.6f : 4.4f;
        _caption.color = new Color32(255, 244, 204, 255);
        SetText(caption);
    }

    internal void SetText(string value) => _caption.text = value;

    // One enamel key above the desk per claimed chapter. Reuse one mesh for all
    // four. A title-screen reload can change the chapter without recreating Floor1.
    private Mesh _medallion;
    private Transform[] _awards;
    private int _shown = -1;

    private void UpdateHonours()
    {
        var sim = HotelSimSceneBridge.Instance?.Sim;
        int total = sim == null ? 0 : Mathf.Clamp(sim.Safebox.Level - 1, 0, HotelSim.ChapterCount);
        if (total == _shown) return;
        _shown = total;
        if (_awards == null)
        {
            if (total == 0) return;
            _awards = new Transform[HotelSim.ChapterCount];
            var b = new HotelDetailMesh();
            b.Box(Brass, 0, 0, .035f, .802f, .56f, .093f, bevel:true);
            b.Box(Claret, 0, 0, -.019f, .733f, .48f, .025f, bevel:true);
            b.At(.005f, -.01f, -.054f, roll: 16);
            b.Oval(GoldThread, -.158f, 0, 0, .29f, .29f, .045f, sides:14);
            b.Oval(Claret, -.158f, 0, -.026f, .143f, .143f, .028f, sides:12);
            b.Box(GoldThread, .128f, 0, -.005f, .371f, .071f, .041f);
            b.Box(GoldThread, .236f, -.067f, -.005f, .083f, .125f, .041f);
            b.Box(GoldThread, .124f, -.06f, -.005f, .052f, .08f, .041f);
            var first = _awards[0] = HotelCharacterArt.Joint(_panel,"TownKey1",Vector3.zero);
            _medallion = b.Build(first.gameObject);
            for (int i = 1; i < _awards.Length; i++)
            {
                _awards[i] = Instantiate(first, _panel);
                _awards[i].name = "TownKey" + (i + 1);
            }
        }
        for (int i = 0; i < _awards.Length; i++)
        {
            _awards[i].gameObject.SetActive(i < total);
            _awards[i].localPosition = new Vector3((i - (total-1)*.5f)*.846f,.707f,0);
        }
    }

    private void LateUpdate()
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null || _panel == null) return;
        float size = _camera.orthographicSize;
        float pixels = _camera.pixelHeight / (2 * Mathf.Max(.1f, size));
        bool show = !_camera.orthographic || (size < 19 && pixels > (_desk ? 13 : 17));
        if (_panel.gameObject.activeSelf != show) _panel.gameObject.SetActive(show);
        if (!show) return;
        if (_desk) UpdateHonours();
        transform.rotation = _camera.transform.rotation;
        _panel.localScale = Vector3.one * Mathf.Clamp(55f / pixels, .63f, 1.42f);
    }

    private void OnDestroy()
    {
        if (_frame != null) Destroy(_frame);
        if (_medallion != null) Destroy(_medallion);
    }
}
