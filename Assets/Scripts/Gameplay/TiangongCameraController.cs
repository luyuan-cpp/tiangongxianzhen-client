using UnityEngine;

namespace Tiangong.Gameplay
{
    /// <summary>
    /// Frame-rate-independent orthographic board camera:
    /// - Aspect-aware framing for the 32x24 array grid across desktop, Steam Deck (16:10), mobile, and TV.
    /// - Exponential smooth pan & scroll-wheel zoom clamped within board bounds.
    /// - Unscaled trauma^2 screen shake respecting accessibility ShakeStrength [0..1].
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TiangongCameraController : MonoBehaviour
    {
        private const float BoardWidth = 34f;
        private const float BoardHeight = 26f;
        private const string PrefShakeStrength = "tg_shake_strength";

        [Range(0f, 1f)]
        public float shakeStrength = 1f;
        public float followRate = 10f;
        public float zoomRate = 12f;
        public float traumaDecay = 2.4f;
        public float maxShakeOffset = 0.28f;
        public float maxShakeRollDeg = 1.4f;

        private Camera _cam;
        private Vector3 _targetCenter = Vector3.zero;
        private Vector3 _smoothedCenter = Vector3.zero;
        private float _targetZoom = 1f;
        private float _currentZoom = 1f;
        private float _trauma;

        public float CurrentZoom => _currentZoom;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            shakeStrength = PlayerPrefs.GetFloat(PrefShakeStrength, 1f);
            if (_cam != null)
            {
                _cam.orthographic = true;
            }
            ApplyFraming(1f);
        }

        public void SetTarget(Vector2 worldPos)
        {
            _targetCenter.x = Mathf.Clamp(worldPos.x, -10f, 10f);
            _targetCenter.y = Mathf.Clamp(worldPos.y, -6f, 6f);
        }

        public void ResetToBoardCenter()
        {
            _targetCenter = Vector3.zero;
            _targetZoom = 1f;
        }

        public void SetShakeStrength(float strength)
        {
            shakeStrength = Mathf.Clamp01(strength);
            PlayerPrefs.SetFloat(PrefShakeStrength, shakeStrength);
            PlayerPrefs.Save();
        }

        public void AddTrauma(float amount)
        {
            if (amount <= 0f || shakeStrength <= 0.001f) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            float dt = Time.unscaledDeltaTime;

            float scroll = UnityEngine.Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _targetZoom = Mathf.Clamp(_targetZoom * (1f + scroll * 0.1f), 0.78f, 1.85f);
                if (_targetZoom <= 1.02f) _targetCenter = Vector3.Lerp(_targetCenter, Vector3.zero, 0.25f);
            }

            float posAlpha = 1f - Mathf.Exp(-followRate * dt);
            float zoomAlpha = 1f - Mathf.Exp(-zoomRate * dt);
            _smoothedCenter = Vector3.Lerp(_smoothedCenter, _targetCenter, posAlpha);
            _currentZoom = Mathf.Lerp(_currentZoom, _targetZoom, zoomAlpha);

            Vector3 shakeOffset = Vector3.zero;
            float shakeRoll = 0f;
            if (_trauma > 0.0001f)
            {
                float sq = _trauma * _trauma * shakeStrength;
                float t = Time.unscaledTime * 27f;
                shakeOffset.x = (Mathf.PerlinNoise(t, 1.3f) * 2f - 1f) * maxShakeOffset * sq;
                shakeOffset.y = (Mathf.PerlinNoise(2.9f, t) * 2f - 1f) * maxShakeOffset * sq;
                shakeRoll = (Mathf.PerlinNoise(t, t * 0.5f) * 2f - 1f) * maxShakeRollDeg * sq;
                _trauma = Mathf.Max(0f, _trauma - traumaDecay * dt);
            }

            transform.position = new Vector3(_smoothedCenter.x + shakeOffset.x, _smoothedCenter.y + shakeOffset.y, -10f);
            transform.rotation = Quaternion.Euler(0f, 0f, shakeRoll);
            ApplyFraming(0f);
        }

        private void ApplyFraming(float snap)
        {
            if (_cam == null) return;
            float aspect = _cam.aspect > 0.2f ? _cam.aspect : 16f / 9f;
            float halfHeight = BoardHeight * 0.5f;
            float halfWidthNeedHeight = (BoardWidth * 0.5f) / aspect;
            float baseOrtho = Mathf.Max(halfHeight, halfWidthNeedHeight);
            float zoom = Mathf.Max(0.75f, _currentZoom);
            _cam.orthographicSize = baseOrtho / zoom;
            if (snap > 0f)
            {
                transform.position = new Vector3(_smoothedCenter.x, _smoothedCenter.y, -10f);
            }
        }
    }
}
