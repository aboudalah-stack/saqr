using UnityEngine;
using UnityEngine.Rendering;

namespace PoolVip.Game
{
    /// <summary>Pool hall lighting: a warm three-lamp canopy over the table, dark lounge ambience and reflections.</summary>
    public static class EnvironmentBuilder
    {
        public static void Build(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.15f, 0.14f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.07f, 0.06f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.025f, 0.02f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.02f, 0.018f, 0.016f);
            RenderSettings.fogStartDistance = 4f;
            RenderSettings.fogEndDistance = 11f;

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 6f;
            QualitySettings.antiAliasing = 4;
            QualitySettings.pixelLightCount = 4;

            var root = new GameObject("Lighting").transform;
            root.SetParent(parent, false);

            // Three lamps along the table, like a real pool hall canopy.
            float[] xs = { -0.75f, 0f, 0.75f };
            for (int i = 0; i < xs.Length; i++)
            {
                var go = new GameObject("Lamp" + i);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(xs[i], 1.15f, 0f);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 95f;
                l.innerSpotAngle = 55f;
                l.range = 3.2f;
                l.intensity = i == 1 ? 3.0f : 2.4f;
                l.color = new Color(1f, 0.95f, 0.86f);
                l.shadows = i == 1 ? LightShadows.Soft : LightShadows.None;
                l.shadowStrength = 0.85f;
                l.shadowBias = 0.02f;
                l.shadowNormalBias = 0.2f;
                l.renderMode = LightRenderMode.ForcePixel;
            }

            // Faint key light so the whole table casts soft shadows consistently.
            var key = new GameObject("KeyLight");
            key.transform.SetParent(root, false);
            key.transform.rotation = Quaternion.Euler(70f, 25f, 0f);
            var kl = key.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.intensity = 0.35f;
            kl.color = new Color(1f, 0.93f, 0.82f);
            kl.shadows = LightShadows.Soft;
            kl.shadowStrength = 0.55f;

            // Reflection probe gives the balls and gold their glossy look.
            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.position = new Vector3(0f, 0.4f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(6f, 3f, 5f);
            probe.resolution = 128;
            probe.hdr = true;
            probe.intensity = 1f;
            probe.backgroundColor = new Color(0.02f, 0.02f, 0.02f);
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probeGo.AddComponent<ProbeRefresher>();
        }
    }

    /// <summary>Renders the reflection probe once after the scene is built.</summary>
    public sealed class ProbeRefresher : MonoBehaviour
    {
        private int _frames;

        private void Update()
        {
            _frames++;
            if (_frames == 3)
            {
                GetComponent<ReflectionProbe>().RenderProbe();
                enabled = false;
            }
        }
    }
}
