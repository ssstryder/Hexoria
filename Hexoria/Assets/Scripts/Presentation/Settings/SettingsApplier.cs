using System;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Life;
using Hexoria.Presentation.Match;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hexoria.Presentation.Settings
{
    /// <summary>
    /// Passes picture and comfort settings on to the parts they belong to. Sound reads its own. It works on copies of shared
    /// assets and puts everything back when it stops, because the Editor would otherwise keep the changes.
    /// </summary>
    public sealed class SettingsApplier : MonoBehaviour
    {
        [Serializable]
        private struct QualityLevel
        {
            [Range(0.5f, 1f)] public float RenderScale;
            [Tooltip("Samples for smooth edges: 1, 2, 4 or 8.")] public int EdgeSamples;
            public int ShadowResolution;
            [Range(2, 4)] public int ShadowCascades;
        }

        [Serializable]
        private struct Lighting
        {
            public Color Sun, Sky, Equator, Ground;
            public float Intensity;
            public Vector2 Angles;
        }

        [SerializeField] private SettingsKeeper settings;
        [SerializeField] private BoardCamera rig;
        [SerializeField] private BoardAssembly assembly;
        [SerializeField] private BoardLife life;
        [SerializeField] private BoardEffects effects;
        [SerializeField] private PanelSettings panel;
        [SerializeField] private Light sun;

        [Header("Quality. High is the pipeline asset as it is")]
        [SerializeField] private QualityLevel low = new QualityLevel { RenderScale = 0.75f, EdgeSamples = 1, ShadowResolution = 1024, ShadowCascades = 2 };
        [SerializeField] private QualityLevel medium = new QualityLevel { RenderScale = 1f, EdgeSamples = 2, ShadowResolution = 2048, ShadowCascades = 3 };

        [Header("Interface size")]
        [SerializeField, Range(0.5f, 1f)] private float smallInterface = 0.85f;
        [SerializeField, Range(1f, 1.5f)] private float largeInterface = 1.15f;
        [Tooltip("Browser windows are often small. There the interface does not shrink with the window below this size…")]
        [SerializeField, Range(0.5f, 1f)] private float webSmallest = 0.85f;
        [Tooltip("…but never grows more than this, so that everything still fits.")]
        [SerializeField, Range(1f, 1.5f)] private float webMostGrowth = 1.2f;

        [Header("Evening. Day is the light of the scene")]
        [SerializeField] private Lighting evening = new Lighting
        {
            Sun = new Color(1f, 0.66f, 0.40f), Intensity = 2.0f, Angles = new Vector2(24f, -58f),
            Sky = new Color(0.44f, 0.43f, 0.62f), Equator = new Color(0.46f, 0.36f, 0.40f), Ground = new Color(0.22f, 0.16f, 0.17f)
        };

        private Lighting _day;
        private float _panelScale;
        private Vector2Int _window;
        private RenderPipelineAsset _pipeline;
        private UniversalRenderPipelineAsset _copy;
        private PictureQuality _shown = PictureQuality.High;
        private int _frameLimit = -1; // none applied yet
        private int _vSync, _targetFrameRate;

        private void OnEnable()
        {
            _day = new Lighting
            {
                Sun = sun.color, Intensity = sun.intensity, Angles = sun.transform.eulerAngles,
                Sky = RenderSettings.ambientSkyColor, Equator = RenderSettings.ambientEquatorColor, Ground = RenderSettings.ambientGroundColor
            };
            _panelScale = panel.scale;
            _pipeline = QualitySettings.renderPipeline;
            _vSync = QualitySettings.vSyncCount;
            _targetFrameRate = Application.targetFrameRate;
            settings.Changed += Apply;
            Apply();
        }

        private void Update()
        {
            if (_window.x != Screen.width || _window.y != Screen.height) ShowInterfaceSize();
        }

        private void OnDisable()
        {
            settings.Changed -= Apply;
            panel.scale = _panelScale;
            ShowQuality(PictureQuality.High);
            QualitySettings.vSyncCount = _vSync;
            Application.targetFrameRate = _targetFrameRate;
            _frameLimit = -1;
        }

        private void Apply()
        {
            GameSettings s = settings.Values;
            rig.SpeedFactor = s.CameraSpeed;
            rig.Calm = life.Calm = assembly.Calm = effects.Calm = s.ReduceMotion;
            ShowInterfaceSize();
            ShowQuality(s.Quality);
            ShowLight(s.Light == LightMood.Evening ? evening : _day);
            if (s.FrameLimit == _frameLimit) return; // tools and tests set their own rate afterwards
            _frameLimit = s.FrameLimit;
            QualitySettings.vSyncCount = _frameLimit == 0 ? 1 : 0;
            Application.targetFrameRate = _frameLimit == 0 ? -1 : _frameLimit;
        }

        private void ShowInterfaceSize()
        {
            _window = new Vector2Int(Screen.width, Screen.height);
            InterfaceSize size = settings.Values.Interface;
            float scale = _panelScale * (size == InterfaceSize.Small ? smallInterface : size == InterfaceSize.Large ? largeInterface : 1f);
            if (Application.platform == RuntimePlatform.WebGLPlayer) scale *= WebGrowth();
            if (!Mathf.Approximately(panel.scale, scale)) panel.scale = scale;
        }

        /// <summary>The panel shrinks with the window, as it should on a screen of any sharpness. This is how much of that is too much.</summary>
        private float WebGrowth()
        {
            const float cssDpi = 96f; // one unit of a web page, whatever the screen
            float sharpness = Screen.dpi > 1f ? Screen.dpi / cssDpi : 1f;
            Vector2Int design = panel.referenceResolution;
            float shrunk = Mathf.Sqrt(_window.x / sharpness / design.x * (_window.y / sharpness / design.y)); // as the panel does, half width and half height
            return Mathf.Clamp(webSmallest / Mathf.Max(shrunk, 0.01f), 1f, webMostGrowth);
        }

        private void ShowQuality(PictureQuality quality)
        {
            if (quality == _shown) return;
            _shown = quality;
            if (quality == PictureQuality.High) QualitySettings.renderPipeline = _pipeline;
            else
            {
                var source = (UniversalRenderPipelineAsset)(_pipeline ? _pipeline : GraphicsSettings.defaultRenderPipeline);
                UniversalRenderPipelineAsset copy = Instantiate(source);
                QualityLevel level = quality == PictureQuality.Low ? low : medium;
                copy.renderScale = level.RenderScale;
                copy.msaaSampleCount = level.EdgeSamples;
                copy.mainLightShadowmapResolution = level.ShadowResolution;
                copy.shadowCascadeCount = level.ShadowCascades;
                QualitySettings.renderPipeline = copy;
                Discard();
                _copy = copy;
                return;
            }
            Discard();
        }

        private void Discard()
        {
            if (_copy) Destroy(_copy);
            _copy = null;
        }

        private void ShowLight(in Lighting light)
        {
            if (!sun) return; // the scene is closing
            sun.color = light.Sun;
            sun.intensity = light.Intensity;
            sun.transform.rotation = Quaternion.Euler(light.Angles.x, light.Angles.y, 0f);
            RenderSettings.ambientSkyColor = light.Sky;
            RenderSettings.ambientEquatorColor = light.Equator;
            RenderSettings.ambientGroundColor = light.Ground;
        }
    }
}
