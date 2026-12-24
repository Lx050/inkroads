using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    public sealed class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        private const int ShotCapacity = 8;
        private const float Master = 0.8f;
        private const float IdlePitch = 0.85f;
        private const float CruisePitch = 1.35f;

        private AudioSource _engine;
        private AudioSource _wind;
        private AudioSource[] _shots;
        private readonly Dictionary<string, AudioClip> _oneShots = new Dictionary<string, AudioClip>();
        private AudioClip _engineClip;
        private AudioClip _windClip;
        private int _nextShot;
        private bool _configured;
        private bool _paused;
        private bool _loopsReady;
        private float _speed;
        private float _engineVol;
        private float _windVol;
        private float _enginePitch;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Configure()
        {
            if (_configured)
            {
                return;
            }
            _configured = true;

            var engineHost = new GameObject("EngineLoop");
            engineHost.transform.SetParent(transform, false);
            _engine = engineHost.AddComponent<AudioSource>();
            _engine.playOnAwake = false;
            _engine.loop = true;
            _engine.spatialBlend = 0f;
            _engine.priority = 64;

            var windHost = new GameObject("WindLoop");
            windHost.transform.SetParent(transform, false);
            _wind = windHost.AddComponent<AudioSource>();
            _wind.playOnAwake = false;
            _wind.loop = true;
            _wind.spatialBlend = 0f;
            _wind.priority = 80;

            _shots = new AudioSource[ShotCapacity];
            for (int i = 0; i < ShotCapacity; i++)
            {
                var shotHost = new GameObject("Shot" + i);
                shotHost.transform.SetParent(transform, false);
                var shot = shotHost.AddComponent<AudioSource>();
                shot.playOnAwake = false;
                shot.loop = false;
                shot.spatialBlend = 0f;
                shot.priority = 128;
                _shots[i] = shot;
            }
        }

        public void Tick(float speed01, bool driving)
        {
            if (!_configured)
            {
                Configure();
            }
            EnsureLoops();
            if (_paused)
            {
                return;
            }

            speed01 = Mathf.Clamp01(speed01);
            float k = 1f - Mathf.Exp(-3.5f * Time.deltaTime);
            _speed = Mathf.Lerp(_speed, speed01, k);

            float engineTarget = driving ? Mathf.Lerp(0.16f, 0.34f, _speed) : 0.03f;
            float pitchTarget = driving ? Mathf.Lerp(IdlePitch, CruisePitch, _speed) : IdlePitch;
            float windTarget = driving ? Mathf.Lerp(0.06f, 0.22f, _speed) : 0.08f;

            _engineVol = Damp(_engineVol, engineTarget, 4f);
            _enginePitch = Damp(_enginePitch, pitchTarget, 3f);
            _windVol = Damp(_windVol, windTarget, 2.5f);

            _engine.volume = Master * _engineVol;
            _engine.pitch = _enginePitch;
            _wind.volume = Master * _windVol;
        }

        public void Play(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            if (!_configured)
            {
                Configure();
            }
            if (_paused)
            {
                return;
            }

            AudioClip clip = GetOneShot(id);
            if (clip == null)
            {
                return;
            }

            AudioSource src = Acquire();
            if (src == null)
            {
                return;
            }

            src.clip = clip;
            src.pitch = 1f;
            src.volume = Master * OneShotGain(id);
            src.Play();
        }

        public void SetPaused(bool value)
        {
            if (_paused == value)
            {
                return;
            }
            _paused = value;

            ApplyPause(_engine, value);
            ApplyPause(_wind, value);
            if (_shots != null)
            {
                for (int i = 0; i < _shots.Length; i++)
                {
                    ApplyPause(_shots[i], value);
                }
            }
            if (!value && _loopsReady)
            {
                if (_engine != null && _engine.clip != null && !_engine.isPlaying)
                {
                    _engine.Play();
                }
                if (_wind != null && _wind.clip != null && !_wind.isPlaying)
                {
                    _wind.Play();
                }
            }
        }

        private void EnsureLoops()
        {
            if (_loopsReady)
            {
                return;
            }
            _loopsReady = true;
            _engineClip = AudioClipFactory.CreateEngineLoop();
            _windClip = AudioClipFactory.CreateWindLoop();
            _engine.clip = _engineClip;
            _wind.clip = _windClip;
            _engineVol = 0f;
            _windVol = 0f;
            _enginePitch = IdlePitch;
            if (!_paused)
            {
                _engine.Play();
                _wind.Play();
            }
        }

        private AudioClip GetOneShot(string id)
        {
            AudioClip clip;
            if (_oneShots.TryGetValue(id, out clip))
            {
                return clip;
            }
            clip = AudioClipFactory.CreateOneShot(id);
            if (clip != null)
            {
                _oneShots.Add(id, clip);
            }
            return clip;
        }

        private AudioSource Acquire()
        {
            for (int i = 0; i < _shots.Length; i++)
            {
                if (!_shots[i].isPlaying)
                {
                    return _shots[i];
                }
            }
            AudioSource stolen = _shots[_nextShot];
            _nextShot = (_nextShot + 1) % _shots.Length;
            return stolen;
        }

        private static void ApplyPause(AudioSource src, bool paused)
        {
            if (src == null)
            {
                return;
            }
            if (paused)
            {
                src.Pause();
            }
            else
            {
                src.UnPause();
            }
        }

        private static float Damp(float cur, float target, float speed)
        {
            return Mathf.Lerp(cur, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }

        private static float OneShotGain(string id)
        {
            switch (id)
            {
                case "ui":
                    return 0.5f;
                case "enter":
                    return 0.45f;
                case "exit":
                    return 0.4f;
                case "complete":
                    return 0.5f;
                case "discover":
                    return 0.5f;
                case "impact":
                    return 0.6f;
                default:
                    return 0.45f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_engine != null)
            {
                _engine.Stop();
            }
            if (_wind != null)
            {
                _wind.Stop();
            }
            if (_shots != null)
            {
                for (int i = 0; i < _shots.Length; i++)
                {
                    if (_shots[i] != null)
                    {
                        _shots[i].Stop();
                    }
                }
            }

            if (_engineClip != null)
            {
                Destroy(_engineClip);
                _engineClip = null;
            }
            if (_windClip != null)
            {
                Destroy(_windClip);
                _windClip = null;
            }
            foreach (KeyValuePair<string, AudioClip> kv in _oneShots)
            {
                if (kv.Value != null)
                {
                    Destroy(kv.Value);
                }
            }
            _oneShots.Clear();
        }
    }
}
