using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Raveldis.P1.Input
{
    /// <summary>
    /// Pembaca input sentuhan P1.1-007 dengan kepemilikan jari eksplisit (zero heap allocation setelah warm-up).
    /// Peran jari: Movement, CameraOrbit, Jump, CameraPinch, Unassigned.
    /// </summary>
    public sealed class TouchInputReader
    {
        private const int MaxTouchSlots = 16;

        private struct TouchSlot
        {
            public bool Active;
            public int TouchId;
            public TouchRole Role;
            public Vector2 Position;
            public Vector2 Delta;
        }

        private readonly TouchSlot[] slots = new TouchSlot[MaxTouchSlots];
        private MobileControlSettings settings = new MobileControlSettings();

        private Vector2 origin;
        private float lastPinchDistance = -1f;
        private bool suppressOrbitDeltaOnce;
        private bool pinchReleasedThisFrame;
        private bool jumpHeld;
        private bool interactHeld;
        private bool interactButtonVisible;

        // Cached layout metrics (diperbarui saat resolusi / safeArea berubah, tidak bergeser saat sentuhan aktif)
        private float cachedWidth = -1f;
        private float cachedHeight = -1f;
        private Rect cachedSafeArea;
        private float cachedScale = 1f;
        private Vector2 fixedJoystickCenterPx;
        private Vector2 jumpButtonCenterPx;
        private float jumpTouchRadiusPx;
        private Vector2 interactButtonCenterPx;
        private float interactTouchRadiusPx;
        private float joystickMaxDispPx;
        private float joystickSplitXPx;

        public int LeftTouchId { get; private set; } = -1;
        public int RightTouchId { get; private set; } = -1;
        public int PinchTouchId { get; private set; } = -1;
        public int JumpTouchId { get; private set; } = -1;
        public int InteractTouchId { get; private set; } = -1;
        public Vector2 Stick { get; private set; }
        public Vector2 JoystickOriginScreen => origin;
        public Vector2 JumpButtonCenterScreen => jumpButtonCenterPx;
        public Vector2 InteractButtonCenterScreen => interactButtonCenterPx;
        public float InteractTouchRadiusPx => interactTouchRadiusPx;
        public Vector2 FixedJoystickCenterScreen => fixedJoystickCenterPx;
        public float JoystickMaxDisplacementPx => joystickMaxDispPx;
        public bool IsJumpVisualPressed => jumpHeld;
        public bool IsInteractVisualPressed => interactHeld && interactButtonVisible;
        public bool IsInteractButtonVisible => interactButtonVisible;
        public MobileControlSettings Settings => settings;
        /// <summary>
        /// Optional read-only hit-test untuk panel UI kontekstual (mis. Pemilih Cap P2A.5).
        /// Jika mengembalikan true saat sentuhan Began, sentuhan dibiarkan untuk UI tanpa mencuri CameraOrbit/Movement;
        /// sentuhan di luar panel tetap mendukung multitouch Movement + CameraOrbit + Jump secara normal.
        /// </summary>
        public System.Func<Vector2, bool> ExternalUiHitTest { get; set; }

        public int ActiveOwnedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < MaxTouchSlots; i++)
                {
                    if (slots[i].Active && slots[i].Role != TouchRole.Unassigned)
                        count++;
                }
                return count;
            }
        }

        public TouchInputReader()
        {
            // Jangan panggil Screen.safeArea di konstruktor karena TouchInputReader diinisialisasi di field MonoBehaviour.
            // Layout akan disinkronkan di SetSettings() / Start() / Read().
        }

        public void SetSettings(MobileControlSettings mobileSettings)
        {
            settings = mobileSettings ?? new MobileControlSettings();
            UpdateLayoutIfNeeded(Screen.width, Screen.height, Screen.safeArea, force: true);
        }

        public void SetInteractButtonVisible(bool visible)
        {
            interactButtonVisible = visible;
            if (!visible)
            {
                // Jangan alihkan kepemilikan slot TouchRole.Interact ke CameraOrbit jika jari masih menempel.
                interactHeld = false;
            }
        }

        public void Enable() => EnhancedTouchSupport.Enable();
        public void Disable() => EnhancedTouchSupport.Disable();

        public void Reset()
        {
            for (int i = 0; i < MaxTouchSlots; i++)
            {
                slots[i].Active = false;
                slots[i].TouchId = -1;
                slots[i].Role = TouchRole.Unassigned;
                slots[i].Position = Vector2.zero;
                slots[i].Delta = Vector2.zero;
            }
            LeftTouchId = -1;
            RightTouchId = -1;
            PinchTouchId = -1;
            JumpTouchId = -1;
            InteractTouchId = -1;
            Stick = Vector2.zero;
            origin = fixedJoystickCenterPx;
            lastPinchDistance = -1f;
            suppressOrbitDeltaOnce = false;
            pinchReleasedThisFrame = false;
            jumpHeld = false;
            interactHeld = false;
        }

        public TouchRole GetRole(int touchId)
        {
            int idx = FindSlot(touchId);
            return idx >= 0 ? slots[idx].Role : TouchRole.Unassigned;
        }

        public void UpdateLayoutIfNeeded(float screenW, float screenH, Rect safeArea, bool force = false)
        {
            if (screenW <= 1f || screenH <= 1f) return;
            if (!force && AnyTouchActive()) return;
            if (!force &&
                Mathf.Approximately(cachedWidth, screenW) &&
                Mathf.Approximately(cachedHeight, screenH) &&
                cachedSafeArea == safeArea)
                return;

            cachedWidth = screenW;
            cachedHeight = screenH;
            cachedSafeArea = safeArea.width > 1f && safeArea.height > 1f
                ? safeArea
                : new Rect(0f, 0f, screenW, screenH);

            cachedScale = MobileControlSettings.ComputeCanvasScale(screenW, screenH, 0.5f);
            fixedJoystickCenterPx = new Vector2(
                cachedSafeArea.xMin + settings.FixedJoystickSafeOffset.x * cachedScale,
                cachedSafeArea.yMin + settings.FixedJoystickSafeOffset.y * cachedScale);
            jumpButtonCenterPx = new Vector2(
                cachedSafeArea.xMax - settings.JumpButtonSafeOffset.x * cachedScale,
                cachedSafeArea.yMin + settings.JumpButtonSafeOffset.y * cachedScale);

            jumpTouchRadiusPx = (settings.JumpTouchDiameter * 0.5f) * cachedScale;
            interactTouchRadiusPx = (settings.InteractTouchDiameter * 0.5f) * cachedScale;
            Vector2 interactRel = settings.GetEnforcedInteractOffsetFromJump();
            Vector2 rawInteractCenter = jumpButtonCenterPx + interactRel * cachedScale;
            float minX = cachedSafeArea.xMin + interactTouchRadiusPx;
            float maxX = cachedSafeArea.xMax - interactTouchRadiusPx;
            float minY = cachedSafeArea.yMin + interactTouchRadiusPx;
            float maxY = cachedSafeArea.yMax - interactTouchRadiusPx;
            interactButtonCenterPx = new Vector2(
                minX <= maxX ? Mathf.Clamp(rawInteractCenter.x, minX, maxX) : rawInteractCenter.x,
                minY <= maxY ? Mathf.Clamp(rawInteractCenter.y, minY, maxY) : rawInteractCenter.y);

            joystickMaxDispPx = Mathf.Max(12f, settings.JoystickMaxDisplacement * cachedScale);
            joystickSplitXPx = cachedSafeArea.xMin + cachedSafeArea.width * 0.5f;

            if (LeftTouchId < 0)
                origin = fixedJoystickCenterPx;
        }

        public void Read(
            ref Vector2 look,
            ref bool jumpPressed,
            ref float zoomDelta,
            float touchLookSensitivity = 110f,
            float touchPinchSensitivity = 0.012f)
        {
            bool unusedInteract = false;
            Read(ref look, ref jumpPressed, ref zoomDelta, ref unusedInteract, touchLookSensitivity, touchPinchSensitivity);
        }

        public void Read(
            ref Vector2 look,
            ref bool jumpPressed,
            ref float zoomDelta,
            ref bool interactPressed,
            float touchLookSensitivity = 110f,
            float touchPinchSensitivity = 0.012f)
        {
            UpdateLayoutIfNeeded(Screen.width, Screen.height, Screen.safeArea, force: false);

            if (!EnhancedTouchSupport.enabled)
                return;

            var activeTouches = FingerTouch.activeTouches;
            bool pinchMoved = false;
            bool orbitMoved = false;
            pinchReleasedThisFrame = false;
            Vector2 orbitDelta = Vector2.zero;
            int orbitSlot = -1;
            int pinchSlot = -1;

            for (int i = 0; i < activeTouches.Count; i++)
            {
                var t = activeTouches[i];
                int id = t.touchId;
                Vector2 pos = t.screenPosition;
                var phase = t.phase;

                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    int slotIdx = FindSlot(id);
                    if (slotIdx < 0) slotIdx = AllocateSlot();
                    if (slotIdx >= 0)
                    {
                        TouchRole assigned = AssignRoleForNewTouch(pos);
                        slots[slotIdx].Active = true;
                        slots[slotIdx].TouchId = id;
                        slots[slotIdx].Role = assigned;
                        slots[slotIdx].Position = pos;
                        slots[slotIdx].Delta = Vector2.zero;

                        if (assigned == TouchRole.Jump)
                        {
                            JumpTouchId = id;
                            jumpPressed = true;
                            jumpHeld = true;
                        }
                        else if (assigned == TouchRole.Interact)
                        {
                            InteractTouchId = id;
                            interactPressed = true;
                            interactHeld = true;
                        }
                        else if (assigned == TouchRole.Movement)
                        {
                            LeftTouchId = id;
                            origin = settings.JoystickMode == JoystickMode.Fixed ? fixedJoystickCenterPx : pos;
                            Stick = Vector2.ClampMagnitude((pos - origin) / joystickMaxDispPx, 1f);
                        }
                        else if (assigned == TouchRole.CameraOrbit)
                        {
                            RightTouchId = id;
                            lastPinchDistance = -1f;
                            suppressOrbitDeltaOnce = false;
                        }
                        else if (assigned == TouchRole.CameraPinch)
                        {
                            PinchTouchId = id;
                            int existingOrbit = FindSlotByRole(TouchRole.CameraOrbit);
                            lastPinchDistance = existingOrbit >= 0
                                ? Vector2.Distance(slots[existingOrbit].Position, pos)
                                : -1f;
                            suppressOrbitDeltaOnce = true;
                        }
                    }
                    continue;
                }

                int existingIdx = FindSlot(id);
                if (existingIdx < 0)
                    continue;

                if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    ReleaseSlot(existingIdx);
                    continue;
                }

                slots[existingIdx].Position = pos;
                slots[existingIdx].Delta = t.delta;
                TouchRole role = slots[existingIdx].Role;

                if (role == TouchRole.Movement)
                {
                    Stick = Vector2.ClampMagnitude((pos - origin) / joystickMaxDispPx, 1f);
                }
                else if (role == TouchRole.CameraOrbit)
                {
                    orbitSlot = existingIdx;
                    orbitDelta = t.delta;
                    orbitMoved = true;
                }
                else if (role == TouchRole.CameraPinch)
                {
                    pinchSlot = existingIdx;
                    pinchMoved = true;
                }
            }

            if (orbitSlot >= 0 && pinchSlot >= 0 && pinchMoved)
            {
                float dist = Vector2.Distance(slots[orbitSlot].Position, slots[pinchSlot].Position);
                if (lastPinchDistance > 0f)
                {
                    float sens = settings.PinchSensitivity > 0f ? settings.PinchSensitivity : touchPinchSensitivity;
                    zoomDelta += (dist - lastPinchDistance) * sens;
                }
                lastPinchDistance = dist;
                suppressOrbitDeltaOnce = true;
            }
            else if (orbitSlot >= 0 && orbitMoved)
            {
                if (pinchReleasedThisFrame)
                {
                    // Jangan konsumsi suppressOrbitDeltaOnce di frame yang sama saat jari pinch baru dilepas
                    suppressOrbitDeltaOnce = true;
                }
                else if (suppressOrbitDeltaOnce)
                {
                    suppressOrbitDeltaOnce = false;
                }
                else
                {
                    float baseDeg = settings.BaseTouchLookDegrees > 0f ? settings.BaseTouchLookDegrees : touchLookSensitivity;
                    float refDim = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
                    float scaleFactor = (baseDeg * settings.GetPresetMultiplier()) / refDim;
                    float dx = orbitDelta.x * scaleFactor * settings.HorizontalSensitivity;
                    float dy = orbitDelta.y * scaleFactor * settings.VerticalSensitivity;
                    if (settings.InvertY) dy = -dy;
                    look = new Vector2(dx, dy);
                }
            }
        }

        private TouchRole AssignRoleForNewTouch(Vector2 pos)
        {
            // 1. Cek tombol lompat lingkaran terlebih dahulu (prioritas tinggi, cegah rotasi kamera)
            if (IsInsideJumpButton(pos))
            {
                if (JumpTouchId < 0)
                    return TouchRole.Jump;
                return TouchRole.Unassigned;
            }

            // 1b. Cek tombol interaksi kontekstual HANYA ketika tombol sedang tampil
            if (interactButtonVisible && IsInsideInteractButton(pos))
            {
                if (InteractTouchId < 0)
                    return TouchRole.Interact;
                return TouchRole.Unassigned;
            }

            // 1c. Jangan curi sentuhan yang jatuh tepat di atas panel UI kontekstual aktif (mis. Pemilih Cap)
            if (ExternalUiHitTest != null && ExternalUiHitTest(pos))
            {
                return TouchRole.Unassigned;
            }

            // 2. Separuh kiri layar -> Movement (jika belum ada jari Movement)
            if (pos.x < joystickSplitXPx)
            {
                if (LeftTouchId < 0)
                    return TouchRole.Movement;
                return TouchRole.Unassigned;
            }

            // 3. Separuh kanan layar -> CameraOrbit, lalu CameraPinch untuk jari kedua
            if (RightTouchId < 0)
                return TouchRole.CameraOrbit;
            if (PinchTouchId < 0)
                return TouchRole.CameraPinch;

            return TouchRole.Unassigned;
        }

        private bool IsInsideJumpButton(Vector2 pos)
        {
            Vector2 delta = pos - jumpButtonCenterPx;
            return delta.sqrMagnitude <= jumpTouchRadiusPx * jumpTouchRadiusPx;
        }

        private bool IsInsideInteractButton(Vector2 pos)
        {
            Vector2 delta = pos - interactButtonCenterPx;
            return delta.sqrMagnitude <= interactTouchRadiusPx * interactTouchRadiusPx;
        }

        private void ReleaseSlot(int idx)
        {
            TouchRole role = slots[idx].Role;
            int id = slots[idx].TouchId;

            slots[idx].Active = false;
            slots[idx].TouchId = -1;
            slots[idx].Role = TouchRole.Unassigned;
            slots[idx].Position = Vector2.zero;
            slots[idx].Delta = Vector2.zero;

            if (role == TouchRole.Movement && LeftTouchId == id)
            {
                LeftTouchId = -1;
                Stick = Vector2.zero;
                origin = fixedJoystickCenterPx;
            }
            else if (role == TouchRole.Jump && JumpTouchId == id)
            {
                JumpTouchId = -1;
                jumpHeld = false;
            }
            else if (role == TouchRole.Interact && InteractTouchId == id)
            {
                InteractTouchId = -1;
                interactHeld = false;
            }
            else if (role == TouchRole.CameraPinch && PinchTouchId == id)
            {
                PinchTouchId = -1;
                lastPinchDistance = -1f;
                suppressOrbitDeltaOnce = true;
                pinchReleasedThisFrame = true;
            }
            else if (role == TouchRole.CameraOrbit && RightTouchId == id)
            {
                RightTouchId = -1;
                lastPinchDistance = -1f;
                if (PinchTouchId >= 0)
                {
                    int pIdx = FindSlot(PinchTouchId);
                    if (pIdx >= 0)
                    {
                        slots[pIdx].Role = TouchRole.CameraOrbit;
                        RightTouchId = slots[pIdx].TouchId;
                        PinchTouchId = -1;
                        suppressOrbitDeltaOnce = true;
                        pinchReleasedThisFrame = true;
                    }
                    else
                    {
                        PinchTouchId = -1;
                    }
                }
            }
        }

        private int FindSlot(int touchId)
        {
            for (int i = 0; i < MaxTouchSlots; i++)
            {
                if (slots[i].Active && slots[i].TouchId == touchId)
                    return i;
            }
            return -1;
        }

        private int FindSlotByRole(TouchRole role)
        {
            for (int i = 0; i < MaxTouchSlots; i++)
            {
                if (slots[i].Active && slots[i].Role == role)
                    return i;
            }
            return -1;
        }

        private int AllocateSlot()
        {
            for (int i = 0; i < MaxTouchSlots; i++)
            {
                if (!slots[i].Active)
                    return i;
            }
            return -1;
        }

        private bool AnyTouchActive()
        {
            for (int i = 0; i < MaxTouchSlots; i++)
            {
                if (slots[i].Active)
                    return true;
            }
            return false;
        }
    }
}
