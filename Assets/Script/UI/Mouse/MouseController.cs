using System;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Base
{
    [RequireComponent(typeof(RectTransform))]
    public class MouseController : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;

        private InputAction _positionAction;
        private IDisposable _positionSubscription;

        private static bool _systemCursorVisibleOverride;
        private static event Action SystemCursorVisibilityChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCursorState()
        {
            _systemCursorVisibleOverride = false;
            SystemCursorVisibilityChanged = null;
        }

        private void Reset() => _rect = GetComponent<RectTransform>();

        private void Awake() => _rect = GetComponent<RectTransform>();

        private void OnEnable()
        {
            _positionAction ??= CreatePositionAction();

            _positionSubscription = Observable.FromEvent<InputAction.CallbackContext>(
                    handler => _positionAction.performed += handler,
                    handler => _positionAction.performed -= handler)
                .Select(ReadScreenPosition)
                .DistinctUntilChanged()
                .Subscribe(MoveToScreenPosition);

            _positionAction.Enable();
            SystemCursorVisibilityChanged += RefreshSystemCursorVisibility;
            RefreshSystemCursorVisibility();
        }

        private void OnDisable()
        {
            _positionSubscription?.Dispose();
            _positionSubscription = null;
            _positionAction?.Disable();
            SystemCursorVisibilityChanged -= RefreshSystemCursorVisibility;
            SetSystemCursorVisibility(false);
        }

        private void OnDestroy() => _positionAction?.Dispose();

        private void OnApplicationFocus(bool hasFocus)
        {
            SetSystemCursorVisibility(hasFocus && isActiveAndEnabled);
        }

        /// <summary>デバッグUIなどの表示中は、通常の非表示制御よりカーソル表示を優先します。</summary>
        public static void SetSystemCursorVisibilityOverride(bool visible)
        {
            _systemCursorVisibleOverride = visible;
            SystemCursorVisibilityChanged?.Invoke();
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR
            // MouseControllerが無効な場合も、デバッグUIはOSカーソルで操作可能にします。
            if (visible)
                Cursor.visible = true;
#endif
        }

        private void RefreshSystemCursorVisibility()
        {
            SetSystemCursorVisibility(Application.isFocused && isActiveAndEnabled);
        }

        private static void SetSystemCursorVisibility(bool hasFocus)
        {
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR
            Cursor.visible = _systemCursorVisibleOverride || !hasFocus;
#endif
        }

        // 他の入力方式では、この関数でバインドを差し替えます。
        protected virtual InputAction CreatePositionAction()
        {
            return new InputAction(
                name: "CursorPosition",
                type: InputActionType.PassThrough,
                binding: "<Mouse>/position",
                expectedControlType: "Vector2");
        }

        // 入力をスクリーン座標（ピクセル単位）に変換します。
        protected virtual Vector2 ReadScreenPosition(InputAction.CallbackContext context)
        {
            return context.ReadValue<Vector2>();
        }

        // 他のプラットフォームの入力処理からも直接呼び出せます。
        public void MoveToScreenPosition(Vector2 screenPosition)
        {
            if (_rect == null)
                _rect = GetComponent<RectTransform>();

            if (!(_rect.parent is RectTransform parentRect))
                return;

            var canvas = _rect.GetComponentInParent<Canvas>();
            var rootCanvas = canvas != null ? canvas.rootCanvas : null;
            Camera eventCamera = null;
            if (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                eventCamera = rootCanvas.worldCamera;
                if (eventCamera == null && rootCanvas.renderMode == RenderMode.WorldSpace)
                    eventCamera = Camera.main;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parentRect, screenPosition, eventCamera, out var localPosition))
            {
                _rect.localPosition = new Vector3(localPosition.x, localPosition.y, _rect.localPosition.z);
            }
        }
    }
}
