using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>Switches between walking and flying.</summary>
public class FlyMode : MonoBehaviour
{
    [SerializeField] private ContinuousMoveProvider moveProvider;
    [SerializeField] private TeleportationProvider teleportationProvider;
    [SerializeField] private CharacterController body;
    [SerializeField] private InputAction toggleAction = new InputAction(type: InputActionType.Button);
    [SerializeField] private float flySpeed = 30f;

    private float walkSpeed;

    private void Awake()
    {
        // The walking speed is set on the move provider, so it is only defined once.
        walkSpeed = moveProvider.moveSpeed;
    }

    private void OnEnable()
    {
        toggleAction.performed += OnToggle;
        toggleAction.Enable();
    }

    private void OnDisable()
    {
        toggleAction.performed -= OnToggle;
        toggleAction.Disable();
    }

    private void OnToggle(InputAction.CallbackContext context)
    {
        bool fly = !moveProvider.enableFly;

        // Without ground below (outside the city model) the user keeps flying.
        if (!fly && !TryLand())
        {
            return;
        }

        moveProvider.enableFly = fly;
        moveProvider.moveSpeed = fly ? flySpeed : walkSpeed;

        // Walking locks gravity on until the stick is released. Without this call,
        // the user would sink after switching to flying while moving.
        moveProvider.RemoveGravityLock();
    }

    /// <summary>Teleports the user straight down to the ground or roof, so that they don't fall.</summary>
    private bool TryLand()
    {
        // The ray starts inside the body's collider, so it can't hit the user.
        if (!Physics.Raycast(body.bounds.center, Vector3.down, out RaycastHit hit, 1000f))
        {
            return false;
        }

        return teleportationProvider.QueueTeleportRequest(new TeleportRequest
        {
            destinationPosition = hit.point,
            matchOrientation = MatchOrientation.None
        });
    }
}
