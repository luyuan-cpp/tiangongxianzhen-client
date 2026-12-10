using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Tiangong.Gameplay
{
    /// <summary>
    /// Pooled combat & array VFX/juice director:
    /// - Power-node link beams (LineRenderer pool), force-projector shield rings, Wuxing synergy auras
    /// - Pooled impact/explosion burst particles & building placement overshoot pop tweens
    /// - Overlap-safe HitStop (unscaled time) & WCAG 2.3.1 <= 3 flashes/s photosensitive guard
    /// </summary>
    public sealed class TiangongVfxAndJuice : MonoBehaviour
    {
        private const string PrefReduceFlashing = "tg_reduce_flashing";

        public bool reduceFlashing;

        private struct PopTween
        {
            public Transform target;
            public float elapsed;
            public float duration;
            public Vector3 baseScale;
        }

        private struct BurstParticle
        {
            public GameObject go;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float elapsed;
            public float duration;
            public Color baseColor;
        }

        private readonly List<LineRenderer> _beamPool = new List<LineRenderer>(32);
        private int _beamActiveCount;
        private readonly List<PopTween> _activePops = new List<PopTween>(16);
        private readonly Stack<GameObject> _particleInactive = new Stack<GameObject>(48);
        private readonly List<BurstParticle> _particleActive = new List<BurstParticle>(48);

        private Material _lineMat;
        private Sprite _pixelSprite;
        private Sprite _ringSprite;
        private int _hitStopToken;
        private float _lastFlashTime = -10f;

        private void Awake()
        {
            reduceFlashing = PlayerPrefs.GetInt(PrefReduceFlashing, 0) == 1;
            Shader sprShader = Shader.Find("Sprites/Default");
            if (sprShader != null)
            {
                _lineMat = new Material(sprShader);
            }
            _pixelSprite = CreateSolidSprite();
            _ringSprite = CreateRingSprite(64);
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            _hitStopToken++;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (_lineMat != null) Destroy(_lineMat);
        }

        public Sprite GetRingSprite() => _ringSprite != null ? _ringSprite : _pixelSprite;
        public Sprite GetPixelSprite() => _pixelSprite;

        public bool CanTriggerFlash()
        {
            if (reduceFlashing) return false;
            float now = Time.unscaledTime;
            if (now - _lastFlashTime < 0.34f) return false; // WCAG 2.3.1 max 3 flashes/sec
            _lastFlashTime = now;
            return true;
        }

        public void SetReduceFlashing(bool enabled)
        {
            reduceFlashing = enabled;
            PlayerPrefs.SetInt(PrefReduceFlashing, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void HitStop(float duration, float slowScale = 0.08f)
        {
            if (reduceFlashing || !gameObject.activeInHierarchy) return;
            _hitStopToken++;
            StartCoroutine(HitStopRoutine(_hitStopToken, Mathf.Clamp(duration, 0.01f, 0.12f), Mathf.Clamp(slowScale, 0.02f, 0.5f)));
        }

        private IEnumerator HitStopRoutine(int token, float duration, float slowScale)
        {
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(duration);
            if (_hitStopToken == token)
            {
                Time.timeScale = 1f;
            }
        }

        public void PlayBuildPop(Transform target)
        {
            if (target == null) return;
            Vector3 finalScale = target.localScale;
            target.localScale = finalScale * 0.72f;
            _activePops.Add(new PopTween
            {
                target = target,
                elapsed = 0f,
                duration = 0.18f,
                baseScale = finalScale
            });
        }

        public void SpawnBurst(Vector3 worldPos, Color color, int count = 5, float speed = 2.6f)
        {
            for (int i = 0; i < count; i++)
            {
                if (_particleActive.Count >= 64) break;
                GameObject go = _particleInactive.Count > 0 ? _particleInactive.Pop() : CreateBurstObject();
                go.SetActive(true);
                go.transform.position = new Vector3(worldPos.x, worldPos.y, -0.35f);
                go.transform.localScale = Vector3.one * 0.18f;
                var sr = go.GetComponent<SpriteRenderer>();
                sr.color = color;
                float angle = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                float mag = speed * Random.Range(0.55f, 1.15f);
                _particleActive.Add(new BurstParticle
                {
                    go = go,
                    sr = sr,
                    vel = new Vector3(Mathf.Cos(angle) * mag, Mathf.Sin(angle) * mag, 0f),
                    elapsed = 0f,
                    duration = 0.24f,
                    baseColor = color
                });
            }
        }

        public void BeginFrameBeams() => _beamActiveCount = 0;

        public void DrawPowerBeam(Vector3 from, Vector3 to, Color startColor, Color endColor)
        {
            if (_beamActiveCount >= _beamPool.Count)
            {
                var go = new GameObject($"PowerBeam_{_beamPool.Count}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = 0.07f;
                lr.endWidth = 0.04f;
                lr.sortingOrder = 1;
                if (_lineMat != null) lr.sharedMaterial = _lineMat;
                _beamPool.Add(lr);
            }
            var activeLr = _beamPool[_beamActiveCount++];
            if (!activeLr.gameObject.activeSelf) activeLr.gameObject.SetActive(true);
            activeLr.startColor = startColor;
            activeLr.endColor = endColor;
            activeLr.SetPosition(0, new Vector3(from.x, from.y, -0.05f));
            activeLr.SetPosition(1, new Vector3(to.x, to.y, -0.05f));
        }

        public void EndFrameBeams()
        {
            for (int i = _beamActiveCount; i < _beamPool.Count; i++)
            {
                if (_beamPool[i].gameObject.activeSelf) _beamPool[i].gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _activePops.Count - 1; i >= 0; i--)
            {
                var p = _activePops[i];
                if (p.target == null)
                {
                    _activePops.RemoveAt(i);
                    continue;
                }
                p.elapsed += dt;
                float t = Mathf.Clamp01(p.elapsed / p.duration);
                float scaleFactor = t < 0.55f
                    ? Mathf.Lerp(0.72f, 1.16f, t / 0.55f)
                    : Mathf.Lerp(1.16f, 1f, (t - 0.55f) / 0.45f);
                p.target.localScale = p.baseScale * scaleFactor;
                if (t >= 1f)
                {
                    p.target.localScale = p.baseScale;
                    _activePops.RemoveAt(i);
                }
                else
                {
                    _activePops[i] = p;
                }
            }

            for (int i = _particleActive.Count - 1; i >= 0; i--)
            {
                var pt = _particleActive[i];
                pt.elapsed += dt;
                float t = Mathf.Clamp01(pt.elapsed / pt.duration);
                pt.go.transform.position += pt.vel * dt;
                pt.go.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.03f, t);
                Color c = pt.baseColor;
                c.a = Mathf.Lerp(0.95f, 0f, t);
                pt.sr.color = c;
                if (t >= 1f)
                {
                    pt.go.SetActive(false);
                    _particleInactive.Push(pt.go);
                    _particleActive.RemoveAt(i);
                }
                else
                {
                    _particleActive[i] = pt;
                }
            }
        }

        private GameObject CreateBurstObject()
        {
            var go = new GameObject("VfxBurst");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _pixelSprite;
            sr.sortingOrder = 5;
            return go;
        }

        private static Sprite CreateSolidSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var cols = new Color32[16];
            for (int i = 0; i < 16; i++) cols[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }

        private static Sprite CreateRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var cols = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float outer = half;
            float inner = half * 0.80f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    byte a = 0;
                    if (d <= outer && d >= inner)
                    {
                        float rim = 1f - Mathf.Abs((d - (outer + inner) * 0.5f) / ((outer - inner) * 0.5f));
                        a = (byte)Mathf.Clamp(Mathf.RoundToInt(rim * 220f), 0, 255);
                    }
                    else if (d < inner)
                    {
                        a = 28;
                    }
                    cols[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
