using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class WorldManagementHud
{
    // At most six portraits per role. On a roster refresh reuse the photo,
    // never photograph the moving actor or change their layer or animation.
    private readonly Dictionary<(StaffRole, HotelCastModel.Look),Texture2D> _badges = new();

    private Texture2D EmployeePhoto(StaffMember member)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
        var key = (member.Role,HotelCastModel.EmployeeFace(member));
        if (_badges.TryGetValue(key, out var face) && face != null) return face;
        var stage = new GameObject("EmployeePhoto");
        stage.hideFlags = HideFlags.HideAndDontSave;
        stage.transform.position = new Vector3(0,-700,0);
        int layer = RoomStudioPreview.PreviewLayer;
        var old = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(196,216,24,RenderTextureFormat.ARGB32);
        Camera lens = null;
        try
        {
            var actor = HotelCharacterArt.Employee(stage.transform,member);
            actor.enabled = false;
            var body = actor.transform.Find("Body");
            body.SetLocalPositionAndRotation(Vector3.up*.64f,Quaternion.Euler(0,-12,0));
            var head = body.Find("Head");
            head.localRotation = Quaternion.Euler(-7,8,-3);
            head.Find("Eyes").localScale = Vector3.one;
            foreach (var part in stage.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;

            lens = HotelCharacterArt.Joint(stage.transform,"Lens",Vector3.zero).gameObject.AddComponent<Camera>();
            lens.enabled = false;
            lens.cullingMask = 1 << layer;
            lens.nearClipPlane = .1f;
            lens.farClipPlane = 6;
            lens.orthographic = true;
            lens.orthographicSize = .626f;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Hex("#E9D6AD");
            lens.allowHDR = false;
            lens.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            lens.transform.localRotation = Quaternion.Euler(9,192,0);
            lens.transform.localPosition = Vector3.up*1.502f-lens.transform.forward*3;
            var lamp = HotelCharacterArt.Joint(stage.transform,"Key",new Vector3(.68f,2.32f,1.5f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.cullingMask = 1 << layer;
            lamp.range = 4;
            lamp.intensity = 4.5f;
            lamp.color = new Color(1,.89f,.75f);
            lens.targetTexture = rt;
            lens.aspect = (float)rt.width/rt.height;
            lens.Render();
            RenderTexture.active = rt;
            face = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,true) {
                name = "Staff_" + key.Item1 + "_" + key.Item2, hideFlags = HideFlags.DontSave
            };
            face.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            face.Apply(true,true);
            _badges[key] = face;
            return face;
        }
        finally
        {
            if (lens != null) lens.targetTexture = null;
            stage.SetActive(false);
            Destroy(stage);
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
