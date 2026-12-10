using System;
using UnityEngine;

namespace Tiangong.InputSystemBridge
{
    /// <summary>
    /// Unified cross-platform input controller:
    /// - PC/Steam Deck: Mouse click + WASD/Arrows + hotkeys 1-6 + Gamepad stick/A/B/LB/RB
    /// - Mobile/HarmonyOS: Touch tap/drag + virtual build tile selector
    /// - Console-ready (Switch / Switch 2 / PS5 / Xbox): Full stick cursor + button confirm/cancel
    /// </summary>
    public sealed class TiangongUnifiedInputController : MonoBehaviour
    {
        public Vector2Int CursorTile { get; private set; } = new Vector2Int(16, 10);
        public int SelectedBuildSlot { get; private set; }
        public bool IsUsingGamepad { get; private set; }
        public bool ModalInputBlocked { get; set; }

        public event Action<Vector2Int, int> OnPlaceRequested;
        public event Action<Vector2Int> OnRemoveRequested;
        public event Action OnDeployBlueprintRequested;
        public event Action OnStartWaveRequested;
        public event Action<int> OnBuildSlotChanged;

        private float _moveCooldown;

        private void Update()
        {
            if (ModalInputBlocked) return;
            HandleKeyboardAndGamepad();
            HandlePointerOrTouch();
        }

        private void HandleKeyboardAndGamepad()
        {
            float h = UnityEngine.Input.GetAxisRaw("Horizontal");
            float v = UnityEngine.Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(h) > 0.35f || Mathf.Abs(v) > 0.35f)
            {
                _moveCooldown -= Time.unscaledDeltaTime;
                if (_moveCooldown <= 0f)
                {
                    _moveCooldown = 0.14f;
                    int dx = h > 0.35f ? 1 : (h < -0.35f ? -1 : 0);
                    int dy = v > 0.35f ? 1 : (v < -0.35f ? -1 : 0);
                    CursorTile = new Vector2Int(
                        Mathf.Clamp(CursorTile.x + dx, 0, 31),
                        Mathf.Clamp(CursorTile.y + dy, 0, 23));
                }
            }
            else
            {
                _moveCooldown = 0f;
            }

            for (int i = 0; i < 6; i++)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectBuildSlot(i);
                }
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton4))
            {
                IsUsingGamepad = true;
                SelectBuildSlot((SelectedBuildSlot + 5) % 6);
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton5))
            {
                IsUsingGamepad = true;
                SelectBuildSlot((SelectedBuildSlot + 1) % 6);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                OnPlaceRequested?.Invoke(CursorTile, SelectedBuildSlot);
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.X) || UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                OnRemoveRequested?.Invoke(CursorTile);
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.B) || UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton2))
            {
                OnDeployBlueprintRequested?.Invoke();
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.G) || UnityEngine.Input.GetKeyDown(KeyCode.JoystickButton3))
            {
                OnStartWaveRequested?.Invoke();
            }
        }

        private void HandlePointerOrTouch()
        {
            if (Camera.main == null) return;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (UnityEngine.Input.touchCount > 0)
            {
                Touch t = UnityEngine.Input.GetTouch(0);
                if (t.phase == TouchPhase.Ended && (es == null || !es.IsPointerOverGameObject(t.fingerId)))
                {
                    SelectTileFromScreen(t.position, place: true);
                }
                return;
            }
            if (UnityEngine.Input.GetMouseButtonDown(0) && (es == null || !es.IsPointerOverGameObject()))
            {
                IsUsingGamepad = false;
                SelectTileFromScreen(UnityEngine.Input.mousePosition, place: true);
            }
            else if (UnityEngine.Input.GetMouseButtonDown(1) && (es == null || !es.IsPointerOverGameObject()))
            {
                SelectTileFromScreen(UnityEngine.Input.mousePosition, place: false);
                OnRemoveRequested?.Invoke(CursorTile);
            }
        }

        private void SelectTileFromScreen(Vector3 screenPos, bool place)
        {
            screenPos.z = -Camera.main.transform.position.z;
            Vector3 world = Camera.main.ScreenToWorldPoint(screenPos);
            int tx = Mathf.Clamp(Mathf.RoundToInt(world.x + 16f), 0, 31);
            int ty = Mathf.Clamp(Mathf.RoundToInt(world.y + 12f), 0, 23);
            CursorTile = new Vector2Int(tx, ty);
            if (place)
            {
                OnPlaceRequested?.Invoke(CursorTile, SelectedBuildSlot);
            }
        }

        public void SelectBuildSlot(int slot)
        {
            int next = Mathf.Clamp(slot, 0, 5);
            if (next != SelectedBuildSlot)
            {
                SelectedBuildSlot = next;
                OnBuildSlotChanged?.Invoke(SelectedBuildSlot);
            }
            else
            {
                SelectedBuildSlot = next;
            }
        }
    }
}
