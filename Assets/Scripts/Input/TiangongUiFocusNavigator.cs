using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Tiangong.InputSystemBridge
{
    /// <summary>
    /// Guarantees UGUI EventSystem + StandaloneInputModule is always active and maintains
    /// automatic focus recovery for Steam Deck / Switch / Switch 2 / PS5 / Xbox gamepads.
    /// </summary>
    public sealed class TiangongUiFocusNavigator : MonoBehaviour
    {
        public Selectable defaultFocusTarget;
        private Selectable _modalFocusTarget;
        private Selectable _preModalFocusTarget;
        private GameObject[] _backgroundInteractiveRoots;

        private void Awake()
        {
            EnsureEventSystem();
        }

        private void Start()
        {
            FocusDefault();
        }

        private void Update()
        {
            var es = EventSystem.current;
            if (es == null) return;
            var fallback = _modalFocusTarget != null && _modalFocusTarget.gameObject.activeInHierarchy
                ? _modalFocusTarget
                : defaultFocusTarget;
            if (es.currentSelectedGameObject == null && fallback != null && fallback.gameObject.activeInHierarchy)
            {
                if (Mathf.Abs(UnityEngine.Input.GetAxisRaw("Horizontal")) > 0.3f ||
                    Mathf.Abs(UnityEngine.Input.GetAxisRaw("Vertical")) > 0.3f ||
                    UnityEngine.Input.GetKeyDown(KeyCode.Tab))
                {
                    es.SetSelectedGameObject(fallback.gameObject);
                }
            }
        }

        public void PushModalFocus(Selectable modalFirst, params GameObject[] backgroundRoots)
        {
            var es = EventSystem.current;
            _preModalFocusTarget = es != null && es.currentSelectedGameObject != null
                ? es.currentSelectedGameObject.GetComponent<Selectable>()
                : defaultFocusTarget;
            _modalFocusTarget = modalFirst;
            _backgroundInteractiveRoots = backgroundRoots;
            SetBackgroundInteractable(false);
            if (es != null && modalFirst != null && modalFirst.gameObject.activeInHierarchy)
            {
                es.SetSelectedGameObject(modalFirst.gameObject);
            }
        }

        public void PopModalFocus()
        {
            _modalFocusTarget = null;
            SetBackgroundInteractable(true);
            _backgroundInteractiveRoots = null;
            var es = EventSystem.current;
            var restore = _preModalFocusTarget != null && _preModalFocusTarget.gameObject.activeInHierarchy
                ? _preModalFocusTarget
                : defaultFocusTarget;
            _preModalFocusTarget = null;
            if (es != null && restore != null && restore.gameObject.activeInHierarchy)
            {
                es.SetSelectedGameObject(restore.gameObject);
            }
        }

        private void SetBackgroundInteractable(bool interactable)
        {
            if (_backgroundInteractiveRoots == null) return;
            for (int i = 0; i < _backgroundInteractiveRoots.Length; i++)
            {
                var root = _backgroundInteractiveRoots[i];
                if (root == null) continue;
                var cg = root.GetComponent<CanvasGroup>();
                if (cg == null) cg = root.AddComponent<CanvasGroup>();
                cg.interactable = interactable;
            }
        }

        public void FocusDefault()
        {
            var es = EventSystem.current;
            if (es != null && defaultFocusTarget != null && defaultFocusTarget.gameObject.activeInHierarchy)
            {
                es.SetSelectedGameObject(defaultFocusTarget.gameObject);
            }
        }

        public static EventSystem EnsureEventSystem()
        {
            var existing = FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<BaseInputModule>() == null)
                {
                    existing.gameObject.AddComponent<StandaloneInputModule>();
                }
                return existing;
            }
            var go = new GameObject("EventSystem");
            var es = go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            return es;
        }
    }
}
