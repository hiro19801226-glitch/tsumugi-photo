// つむぎ撮影: 撮影用カメラが描く間だけ、光を撮影用に替える。描き終わったら、すぐ元に戻す。
// Gameビューの表示も PNG の書き出しもここを通るので、Gameビューで見たとおりに撮れる。
// シーンのライトや環境光の設定は変えないので、Sceneビューやほかのカメラの見え方はそのまま。
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TsumugiPhoto
{
    [InitializeOnLoad]
    internal static class TsumugiPhotoShotScope
    {
        static bool s_active;
        static Camera s_camera;
        static readonly List<Light> s_turnedOff = new List<Light>();
        static Light s_turnedOn;
        static AmbientMode s_ambientMode;
        static Color s_ambientLight, s_ambientSky, s_ambientEquator, s_ambientGround;
        static float s_ambientIntensity;
        static SphericalHarmonicsL2 s_ambientProbe;
        static bool s_fog;
        static LightProbes s_lightProbes;

        static TsumugiPhotoShotScope()
        {
            Camera.onPreCull += Begin;
            Camera.onPostRender += End;
            // 描画が途中で止まって End が呼ばれなかったときの備え
            EditorApplication.update += Restore;
            EditorSceneManager.sceneSaving += (scene, path) => Restore();
            EditorApplication.playModeStateChanged += _ => Restore();
            AssemblyReloadEvents.beforeAssemblyReload += Restore;
        }

        static void Begin(Camera camera)
        {
            if (camera == null || camera.name != TsumugiPhotoStudio.CameraName) return;
            Restore();
            var studio = TsumugiPhotoStudio.FromRoot(camera.transform.parent);
            if (studio == null || studio.Camera != camera) return;

            s_active = true;
            s_camera = camera;
            foreach (var light in Object.FindObjectsOfType<Light>())
            {
                if (!light.enabled || light == studio.Light) continue;
                light.enabled = false;
                s_turnedOff.Add(light);
            }
            if (!studio.Light.enabled)
            {
                studio.Light.enabled = true;
                s_turnedOn = studio.Light;
            }

            s_ambientMode = RenderSettings.ambientMode;
            s_ambientLight = RenderSettings.ambientLight;
            s_ambientSky = RenderSettings.ambientSkyColor;
            s_ambientEquator = RenderSettings.ambientEquatorColor;
            s_ambientGround = RenderSettings.ambientGroundColor;
            s_ambientIntensity = RenderSettings.ambientIntensity;
            s_ambientProbe = RenderSettings.ambientProbe;
            s_fog = RenderSettings.fog;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = studio.Ambient.color * studio.Ambient.intensity;
            RenderSettings.fog = false;

            // 光をベイクしたシーンでは、ライトプローブが環境光より優先される。シーンの光の色がアバターに残らないように外す
            s_lightProbes = LightmapSettings.lightProbes;
            if (s_lightProbes != null) LightmapSettings.lightProbes = null;
        }

        static void End(Camera camera)
        {
            if (s_active && camera == s_camera) Restore();
        }

        static void Restore()
        {
            if (!s_active) return;
            s_active = false;
            s_camera = null;
            foreach (var light in s_turnedOff) if (light != null) light.enabled = true;
            s_turnedOff.Clear();
            if (s_turnedOn != null) s_turnedOn.enabled = false;
            s_turnedOn = null;

            RenderSettings.ambientMode = s_ambientMode;
            RenderSettings.ambientLight = s_ambientLight;
            RenderSettings.ambientSkyColor = s_ambientSky;
            RenderSettings.ambientEquatorColor = s_ambientEquator;
            RenderSettings.ambientGroundColor = s_ambientGround;
            RenderSettings.ambientIntensity = s_ambientIntensity;
            RenderSettings.ambientProbe = s_ambientProbe;
            RenderSettings.fog = s_fog;
            if (s_lightProbes != null) LightmapSettings.lightProbes = s_lightProbes;
            s_lightProbes = null;
        }
    }
}
