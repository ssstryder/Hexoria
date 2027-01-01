using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Settings;
using UnityEngine;

namespace Hexoria.Presentation.Audio
{
    /// <summary>The sea and the birds. Close to the land the birds come forward, near the coast the waves do.</summary>
    public sealed class Ambience : MonoBehaviour
    {
        [SerializeField] private SoundBank bank;
        [SerializeField] private SettingsKeeper settings;
        [SerializeField] private BoardView view;
        [SerializeField] private BoardCamera rig;
        [Tooltip("The waves are at their quietest this far inland, in metres.")]
        [SerializeField, Min(0.1f)] private float inland = 1.6f;
        [SerializeField, Min(0.1f)] private float easing = 2.5f;

        private AudioSource _sea, _land;
        private float _seaLevel, _landLevel;
        private bool _focused = true;
        private bool _silent;

        private void Awake()
        {
            _sea = Loop(bank.Sea);
            _land = Loop(bank.Land);
        }

        private AudioSource Loop(AudioClip clip)
        {
            AudioSource source = SoundPlayer.NewSource(gameObject);
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            return source;
        }

        private void OnEnable()
        {
            // Tests and development tools run beside somebody's work, so nobody should hear them.
            _silent = Application.isBatchMode
                      || System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-hexoria") && a != "-hexoriaProfile");
#if HEXORIA_PROBE
            _silent = true; // the build for browser tests, where no argument can say so
#endif
            ShowFocus();
            settings.Changed += ShowFocus;
            _sea.Play();
            _land.Play();
        }

        private void OnDisable()
        {
            settings.Changed -= ShowFocus;
            AudioListener.volume = _silent ? 0f : 1f;
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            ShowFocus();
        }

        private void ShowFocus() => AudioListener.volume = !_silent && (_focused || !settings.Values.SilentInBackground) ? 1f : 0f;

        private void Update()
        {
            float near = rig.Zoom01, ashore = 0f;
            if (view.Sea != null)
            {
                Vector3 pivot = view.transform.InverseTransformPoint(rig.Pivot);
                ashore = Mathf.Clamp01(-view.Sea.DistanceToCoast(new Vector2(pivot.x, pivot.z)) / inland);
            }
            float k = 1f - Mathf.Exp(-easing * Time.unscaledDeltaTime);
            _seaLevel = Mathf.Lerp(_seaLevel, Mathf.Lerp(0.8f, Mathf.Lerp(1f, 0.25f, ashore), near), k);
            _landLevel = Mathf.Lerp(_landLevel, Mathf.Lerp(0.3f, Mathf.Lerp(0.45f, 1f, ashore), near), k);
            float volume = settings.Values.Master * settings.Values.Ambience;
            _sea.volume = volume * _seaLevel;
            _land.volume = volume * _landLevel;
        }
    }
}
