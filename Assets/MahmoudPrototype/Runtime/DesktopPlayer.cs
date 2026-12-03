using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ButterflyEffect.Prototype
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class DesktopPlayer : MonoBehaviour
    {
        public Camera view;
        public LineRenderer throwGuide;
        public CigaretteItem startingCigarette;
        public Transform[] stationSpawns;
        public float moveSpeed = 3.3f;
        public float cigaretteMoveSpeed = 1.25f;
        public float lookSensitivity = 0.11f;
        public float reach = 3.5f;
        [HideInInspector] public bool inputEnabled = true;
        public PrototypeItem Held { get; private set; }
        public string TargetHint { get; private set; }
        private CharacterController motor;
        private float pitch;
        private float verticalSpeed;
        private bool aimingThrow;
        private bool isLooking;
        private float nextTargetScan;
        private float placementHintUntil;
        private PrototypeItem targetItem;
        private PrototypeButton targetButton;
        private bool heldGravity;
        private bool heldCollisions;
        private bool heldKinematic;
        private RigidbodyInterpolation heldInterpolation;

        private void Awake() { motor = GetComponent<CharacterController>(); }
        private void Start() { GrabStartingCigarette(); }
        private void LateUpdate() { RefreshHeldPose(); }

        private void Update()
        {
            if (!inputEnabled) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null || view == null) return;
            if (keys.escapeKey.wasPressedThisFrame) EndLook();
            if (mouse.rightButton.wasPressedThisFrame) { isLooking = true; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (mouse.rightButton.wasReleasedThisFrame) EndLook();
            if (isLooking)
            {
                Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
                transform.Rotate(0f, delta.x, 0f);
                pitch = Mathf.Clamp(pitch - delta.y, -78f, 78f);
                view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            Vector3 move = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0,
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            float speed = Held is CigaretteItem ? Mathf.Min(moveSpeed, cigaretteMoveSpeed) : moveSpeed;
            move = transform.TransformDirection(Vector3.ClampMagnitude(move, 1f)) * speed;
            if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            Vector3 translation = move * Time.deltaTime;
            if (!PrototypeInteractionPolicy.CanMove(transform.position, transform.position + translation))
                translation = Vector3.zero;
            motor.Move(translation + Vector3.up * (verticalSpeed * Time.deltaTime));
            if (transform.position.y < -8f) ResetToStation(0);

            ScanTarget();
            if (keys.eKey.wasPressedThisFrame) InteractWithItem();
            if (keys.fKey.wasPressedThisFrame) UseTarget();
            if (Held != null)
            {
                Held.DesktopTilt(keys.rKey.isPressed && PrototypeInteractionPolicy.CanUse(Held));
                if (keys.qKey.wasPressedThisFrame) aimingThrow = true;
                if (aimingThrow && keys.qKey.wasReleasedThisFrame) DropHeld(true);
            }
            else aimingThrow = false;
            DrawThrowGuide();
            if (keys.digit1Key.wasPressedThisFrame) GoToStation(0);
            if (keys.digit2Key.wasPressedThisFrame) GoToStation(1);
            if (keys.digit3Key.wasPressedThisFrame) GoToStation(2);
            if (keys.digit4Key.wasPressedThisFrame) GoToStation(3);
            if (keys.backspaceKey.wasPressedThisFrame && PrototypeSession.Instance != null) PrototypeSession.Instance.ResetRun();
            // No prototype debrief overlay in the final campsite.
        }

        public void UseTarget()
        {
            if (targetButton != null && PrototypeInteractionPolicy.CanPress(targetButton)) targetButton.Press();
            else if (Held != null && PrototypeInteractionPolicy.CanUse(Held)) Held.Use();
        }

        private void InteractWithItem()
        {
            if (Held is WaterBucketItem bucket)
            {
                if (bucket.TryGetPlacementPose(transform, out Pose pose))
                {
                    SetItemPose(bucket, pose);
                    ReleaseHeld(false);
                }
                else placementHintUntil = Time.time + 2f;
                return;
            }
            if (Held != null) DropHeld(false);
            else if (targetItem != null) Grab(targetItem);
        }

        private void ScanTarget()
        {
            if (Time.time < nextTargetScan) return;
            nextTargetScan = Time.time + 0.06f;
            targetItem = null; targetButton = null; TargetHint = "";
            RaycastHit[] hits = Physics.RaycastAll(view.transform.position, view.transform.forward, reach, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (Held != null && hit.transform.IsChildOf(Held.transform)) continue;
                targetItem = hit.collider.GetComponentInParent<PrototypeItem>();
                targetButton = hit.collider.GetComponentInParent<PrototypeButton>();
                if (targetItem != null) TargetHint = targetItem.Hint;
                else if (targetButton != null) TargetHint = targetButton.prompt;
                break;
            }
            // Small cigarette and lighter shapes remain easy to target without selecting through walls.
            if (targetItem == null && targetButton == null && Held == null)
            {
                RaycastHit[] assisted = Physics.SphereCastAll(view.transform.position, 0.085f, view.transform.forward,
                    reach, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(assisted, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit candidate in assisted)
                {
                    PrototypeItem item = candidate.collider.GetComponentInParent<PrototypeItem>();
                    if (item == null || item.IsHeld) continue;
                    Vector3 direction = candidate.collider.bounds.center - view.transform.position;
                    if (Physics.Raycast(view.transform.position, direction.normalized, out RaycastHit sight,
                        direction.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore)
                        && sight.collider.GetComponentInParent<PrototypeItem>() == item)
                    { targetItem = item; TargetHint = item.Hint; break; }
                }
            }
        }

        public void GrabStartingCigarette()
        {
            if (startingCigarette == null || startingCigarette.IsDisposed || !startingCigarette.gameObject.activeInHierarchy) return;
            PrototypeSession session = PrototypeSession.Instance;
            int actions = session != null ? session.state.totalActions : 0;
            int pickups = session != null ? session.state.itemsPickedUp : 0;
            Grab(startingCigarette);
            if (session != null) { session.state.totalActions = actions; session.state.itemsPickedUp = pickups; }
        }

        public void Grab(PrototypeItem item)
        {
            if (Held != null || item == null || item.IsHeld || view == null || !item.gameObject.activeInHierarchy) return;
            if (!PrototypeInteractionPolicy.CanGrab(item)) return;
            XrItemBridge bridge = item.GetComponent<XrItemBridge>();
            if (bridge != null && !bridge.TryAcquireDesktopControl()) return;
            Held = item;
            heldGravity = item.Body.useGravity;
            heldCollisions = item.Body.detectCollisions;
            heldKinematic = item.Body.isKinematic;
            heldInterpolation = item.Body.interpolation;
            if (!item.Body.isKinematic)
            { item.Body.linearVelocity = Vector3.zero; item.Body.angularVelocity = Vector3.zero; }
            item.Body.interpolation = RigidbodyInterpolation.None;
            item.Body.isKinematic = true;
            item.Body.useGravity = false;
            item.Body.detectCollisions = false;
            item.Grabbed(false);
            RefreshHeldPose();
        }

        public void RefreshHeldPose()
        {
            if (Held == null || view == null) return;
            if (!Held.gameObject.activeInHierarchy) { DropHeld(false); return; }
            if (Held is WaterBucketItem bucket) bucket.DesktopView = view;
            SetItemPose(Held, GetCarryPose(Held));
        }

        private Pose GetCarryPose(PrototypeItem item)
        {
            Quaternion facing = item is WaterBucketItem ? transform.rotation : view.transform.rotation;
            return new Pose(view.transform.TransformPoint(item.holdOffset), facing * item.DesktopHoldRotation);
        }

        private static void SetItemPose(PrototypeItem item, Pose pose)
        {
            // No interpolated, parented Rigidbody: explicitly synchronize the physics and visible poses.
            item.Body.position = pose.position;
            item.Body.rotation = pose.rotation;
            item.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        public void DropHeld(bool throwing)
        {
            if (Held == null) return;
            if (view != null) SetItemPose(Held, GetCarryPose(Held));
            ReleaseHeld(throwing);
        }

        private void ReleaseHeld(bool throwing)
        {
            PrototypeItem item = Held;
            Held = null; aimingThrow = false;
            item.DesktopTilt(false);
            item.Body.isKinematic = heldKinematic;
            item.Body.useGravity = heldGravity;
            item.Body.detectCollisions = heldCollisions;
            item.Body.interpolation = heldInterpolation;
            if (!item.Body.isKinematic)
            {
                item.Body.linearVelocity = throwing && view != null ? ThrowVelocity() : Vector3.zero;
                item.Body.angularVelocity = throwing && view != null ? view.transform.right * 2.5f : Vector3.zero;
            }
            Physics.SyncTransforms();
            item.Released();
            XrItemBridge bridge = item.GetComponent<XrItemBridge>();
            if (bridge != null) bridge.ReleaseDesktopControl();
        }

        private Vector3 ThrowVelocity() => view.transform.forward * 6f + Vector3.up * 1.5f;
        private void DrawThrowGuide()
        {
            if (throwGuide == null) return;
            throwGuide.enabled = aimingThrow && Held != null;
            if (!throwGuide.enabled) return;
            Vector3 start = Held.transform.position;
            Vector3 velocity = ThrowVelocity();
            Vector3 last = start;
            int count = 0;
            throwGuide.positionCount = 36;
            for (int i = 0; i < 36; i++)
            {
                float t = i * 0.06f;
                Vector3 next = start + velocity * t + Physics.gravity * (0.5f * t * t);
                if (i > 0 && Physics.Raycast(last, (next - last).normalized, out RaycastHit hit, Vector3.Distance(last, next), ~0, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(Held.transform))
                { throwGuide.SetPosition(count++, hit.point); break; }
                throwGuide.SetPosition(count++, next); last = next;
            }
            throwGuide.positionCount = count;
        }

        public void GoToStation(int index)
        {
            MoveToStation(index, false);
        }

        public void ResetToStation(int index)
        {
            MoveToStation(index, true);
        }

        private void MoveToStation(int index, bool resetting)
        {
            if (stationSpawns == null || index < 0 || index >= stationSpawns.Length || stationSpawns[index] == null) return;
            Transform spawn = stationSpawns[index];
            if (!resetting && !PrototypeInteractionPolicy.CanMove(transform.position, spawn.position)) return;
            motor.enabled = false; transform.SetPositionAndRotation(spawn.position, spawn.rotation); motor.enabled = true;
            verticalSpeed = 0f; pitch = 8f; view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            RefreshHeldPose();
            if (throwGuide != null) throwGuide.enabled = false;
        }

private void OnGUI()
{
    if (!inputEnabled || view == null || !view.isActiveAndEnabled)
        return;

    float x = Screen.width * 0.5f;
    float y = Screen.height * 0.5f;

    Color previous = GUI.color;

    GUI.color = Color.black;
    GUI.DrawTexture(
        new Rect(x - 4f, y - 4f, 8f, 8f),
        Texture2D.whiteTexture
    );

    bool canInteract = targetButton != null && PrototypeInteractionPolicy.CanPress(targetButton)
        || Held == null && targetItem != null && !targetItem.IsHeld && PrototypeInteractionPolicy.CanGrab(targetItem);
    GUI.color = canInteract ? Color.green : Color.white;

    GUI.DrawTexture(
        new Rect(x - 2f, y - 2f, 4f, 4f),
        Texture2D.whiteTexture
    );

    GUI.color = previous;
    if (Held is WaterBucketItem && Time.time < placementHintUntil)
        GUI.Box(new Rect(x - 160f, y + 28f, 320f, 26f), "Move to a clear, level spot and press E.");
}

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) return;
            EndLook();
            if (Held != null) Held.DesktopTilt(false);
        }

        private void EndLook() { isLooking = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        private void OnDisable()
        {
            PrototypeSession session = PrototypeSession.Instance;
            int actions = session != null ? session.state.totalActions : 0;
            int releases = session != null ? session.state.itemsReleased : 0;
            DropHeld(false);
            // Automatic release during a scene change is not a player action.
            if (session != null) { session.state.totalActions = actions; session.state.itemsReleased = releases; }
            EndLook();
        }
    }
}
