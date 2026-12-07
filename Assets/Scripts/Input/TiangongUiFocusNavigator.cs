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
            if (es.currentSelectedGameObject == null && defaultFocusTarget != null && defaultFocusTarget.gameObject.activeInHierarchy)
            {
                if (Mathf.Abs(UnityEngine.Input.GetAxisRaw("Horizontal")) > 0.3f ||
                    Mathf.Abs(UnityEngine.Input.GetAxisRaw("Vertical")) > 0.3f ||
                    UnityEngine.Input.GetKeyDown(KeyCode.Tab))
                {
                    es.SetSelectedGameObject(defaultFocusTarget.gameObject);
                }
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
