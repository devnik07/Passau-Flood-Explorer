using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

[RequireComponent(typeof(Camera))]
public class MapNavigation : MonoBehaviour
{
    [Header("Zoom Settings")]
    public float minZoom = 50f;
    public float maxZoom = 3000f;
    public float zoomSpeed = 0.15f;

    [Header("Pan Settings")]
    public float panSpeed = 1f;

    private Camera mapCamera;
    private Vector2 lastMousePosition;
    private bool isDragging;
    private int previousTouchCount;

    void Awake()
    {
        mapCamera = GetComponent<Camera>();
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    void Update()
    {
        if (Touch.activeTouches.Count > 0)
        {
            HandleTouch();
            isDragging = false;
        }
        else
        {
            previousTouchCount = 0;
            HandleMouse();
        }
    }

    void HandleMouse()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null)
            return;

        Vector2 position = mouse.position.ReadValue();

        // Start dragging
        if (mouse.leftButton.wasPressedThisFrame)
        {
            isDragging = true;
            lastMousePosition = position;
        }

        // Move the map
        if (isDragging && mouse.leftButton.isPressed)
        {
            Pan(lastMousePosition, position);
            lastMousePosition = position;
        }

        if (!mouse.leftButton.isPressed)
        {
            isDragging = false;
        }

        // Mouse wheel zoom
        float scroll = mouse.scroll.ReadValue().y;

        if (scroll != 0)
        {
            float factor = Mathf.Exp(
                -Mathf.Sign(scroll) * zoomSpeed);

            ZoomAt(position, factor);
        }
    }

    void HandleTouch()
    {
        var touches = Touch.activeTouches;
        int touchCount = touches.Count;

        if (touchCount != previousTouchCount)
        {
            previousTouchCount = touchCount;
            return;
        }

        // One-finger panning
        if (touchCount == 1)
        {
            Touch finger = touches[0];

            Vector2 current = finger.screenPosition;
            Vector2 previous = current - finger.delta;

            Pan(previous, current);
        }

        // Two-finger pinch-to-zoom
        else if (touchCount == 2)
        {
            Touch first = touches[0];
            Touch second = touches[1];

            Vector2 currentFirst = first.screenPosition;
            Vector2 currentSecond = second.screenPosition;

            Vector2 previousFirst =
                currentFirst - first.delta;

            Vector2 previousSecond =
                currentSecond - second.delta;

            float previousDistance = Vector2.Distance(
                previousFirst, previousSecond);

            float currentDistance = Vector2.Distance(
                currentFirst, currentSecond);

            Vector2 previousCenter =
                (previousFirst + previousSecond) / 2f;

            Vector2 currentCenter =
                (currentFirst + currentSecond) / 2f;

            Pan(previousCenter, currentCenter);

            if (previousDistance > 1f &&
                currentDistance > 1f)
            {
                float factor =
                    previousDistance / currentDistance;

                ZoomAt(currentCenter, factor);
            }
        }
    }

    void Pan(Vector2 previous, Vector2 current)
    {
        Vector3 previousWorld = ScreenToWorld(previous);
        Vector3 currentWorld = ScreenToWorld(current);

        Vector3 movement = previousWorld - currentWorld;
        movement.z = 0;

        transform.position += movement * panSpeed;
    }

    void ZoomAt(Vector2 screenPosition, float factor)
    {
        Vector3 before = ScreenToWorld(screenPosition);

        mapCamera.orthographicSize = Mathf.Clamp(
            mapCamera.orthographicSize * factor,
            minZoom,
            maxZoom
        );

        Vector3 after = ScreenToWorld(screenPosition);

        Vector3 adjustment = before - after;
        adjustment.z = 0;

        transform.position += adjustment;
    }

    Vector3 ScreenToWorld(Vector2 position)
    {
        return mapCamera.ScreenToWorldPoint(
            new Vector3(
                position.x,
                position.y,
                -transform.position.z
            )
        );
    }
}