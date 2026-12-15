using TMPro;
using UnityEngine;

// Fixed wayfinding on the building needs to change along with the menu, even
// on storeys that are currently invisible. Dynamic room labels update separately.
[DisallowMultipleComponent]
public sealed class HotelSignText : MonoBehaviour
{
    private Component _target;
    private string _chinese, _english;

    public static void Bind(Component target, string chinese, string english)
    {
        if (target == null) return;
        if (!target.TryGetComponent<HotelSignText>(out var binding))
            binding = target.gameObject.AddComponent<HotelSignText>();
        binding._target = target;
        binding._chinese = chinese;
        binding._english = english;
        binding.Refresh();
    }

    private void Refresh()
    {
        if (_target == null) return;
        string caption = GameText.UseChinese ? _chinese : _english;
        if (_target is HotelLobbyPlaque plaque) plaque.SetText(caption);
        else if (_target is TextMesh mesh)
        {
            mesh.text = caption;
            if (mesh.TryGetComponent<HotelWayfindingVisibility>(out var wayfinding))
                wayfinding.ResizeBand(mesh);
        }
        else if (_target is TMP_Text text) text.text = caption;
    }

    public static void RefreshAll()
    {
        foreach (var binding in FindObjectsByType<HotelSignText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            binding.Refresh();
    }
}
