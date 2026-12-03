using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ButterflyEffect.Prototype
{
    // Set up the box collider before XRI registers the launch button.
    [DefaultExecutionOrder(XRInteractionUpdateOrder.k_Interactables - 1)]
    [RequireComponent(typeof(XRSimpleInteractable), typeof(PrototypeButton))]
    public sealed class XrButtonBridge : MonoBehaviour, IXRSelectFilter
    {
        private XRSimpleInteractable interactable;
        private PrototypeButton button;
        private bool isFireworksLaunch;

        public bool canProcess => isActiveAndEnabled;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            button = GetComponent<PrototypeButton>();
            var station = GetComponentInParent<FireworkStation>();
            if (station == null) return;

            // A station can also have a Leave Unlit button. Only extend the launch control.
            for (int i = 0; i < button.onPressed.GetPersistentEventCount(); i++)
            {
                if (button.onPressed.GetPersistentTarget(i) != station ||
                    button.onPressed.GetPersistentMethodName(i) != nameof(FireworkStation.Launch))
                    continue;

                isFireworksLaunch = true;
                IncludeFireworksBox(station);
                break;
            }
        }

        private void IncludeFireworksBox(FireworkStation station)
        {
            var box = station.transform.Find("Fireworks Box");
            if (box == null || !box.TryGetComponent<BoxCollider>(out var boxCollider)) return;
            var owner = box.GetComponentInParent<XRBaseInteractable>();
            if (owner != null && owner != interactable) return;

            var colliders = interactable.colliders;
            if (colliders.Count == 0)
            {
                // Mirror XRI's automatic collider list before adding the sibling box.
                interactable.GetComponentsInChildren(colliders);
                colliders.RemoveAll(collider => collider.isTrigger);
            }
            if (!colliders.Contains(boxCollider)) colliders.Add(boxCollider);
        }

        private void OnEnable()
        {
            interactable.selectFilters.Add(this);
            interactable.selectEntered.AddListener(Pressed);
        }

        private void OnDisable()
        {
            interactable.selectFilters.Remove(this);
            interactable.selectEntered.RemoveListener(Pressed);
        }

        private void LateUpdate()
        {
            if (!isFireworksLaunch || !interactable.isActiveAndEnabled) return;

            // Use the same Activate action as the right controller. XRI normally
            // sends Activate only to a selected object in this scene.
            foreach (var hovering in interactable.interactorsHovering)
            {
                if (!(hovering is NearFarInteractor hand) || hand.handedness != InteractorHandedness.Right ||
                    !hand.allowActivate || hand.hasSelection || !hand.logicalActivateState.wasPerformedThisFrame)
                    continue;

                var targets = hand.interactablesHovered;
                if (targets.Count > 0 && ReferenceEquals(targets[0], interactable))
                {
                    button.Press();
                    return;
                }
            }
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable target)
            => PrototypeInteractionPolicy.CanPress(button);

        private void Pressed(SelectEnterEventArgs args) => button.Press();
    }
}
