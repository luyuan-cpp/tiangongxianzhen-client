using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Tiangong.Art
{
    [Serializable]
    public class CdnBundleEntry
    {
        public string bundle_id;
        public string tier;
        public int file_count;
        public long raw_bytes;
        public long compressed_bytes;
        public float compressed_mib;
        public string sha256;
        public string relative_url;
    }

    [Serializable]
    public class CdnManifestDto
    {
        public string schema;
        public long max_boot_bytes;
        public long boot_bundle_bytes;
        public float boot_bundle_mib;
        public bool minigame_boot_cap_passed;
        public CdnBundleEntry[] bundles;
    }

    /// <summary>
    /// Loads StreamingAssets/cdn_manifest.json and manages on-demand remote CDN bundles
    /// so WebGL & Minigame initial packages stay strictly below 4 MiB.
    /// </summary>
    public sealed class TiangongRemoteAssetLoader : MonoBehaviour
    {
        public string cdnBaseUrl = "";
        public CdnManifestDto LoadedManifest { get; private set; }
        public bool IsReady { get; private set; }

        public event Action<CdnManifestDto> OnManifestLoaded;

        private void Start()
        {
            StartCoroutine(LoadManifestRoutine());
        }

        private IEnumerator LoadManifestRoutine()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "cdn_manifest.json");
            string json = null;

#if UNITY_WEBGL && !UNITY_EDITOR
            using var req = UnityWebRequest.Get(path);
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                json = req.downloadHandler.text;
#else
            if (File.Exists(path))
            {
                json = File.ReadAllText(path);
            }
            yield return null;
#endif
            if (!string.IsNullOrEmpty(json))
            {
                LoadedManifest = JsonUtility.FromJson<CdnManifestDto>(json);
                IsReady = LoadedManifest != null && LoadedManifest.minigame_boot_cap_passed;
                OnManifestLoaded?.Invoke(LoadedManifest);
            }
        }
    }
}
