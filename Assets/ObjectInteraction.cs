using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ObjectInteraction : MonoBehaviour
{
    private bool isDragging = false;
    private bool isRotating = false;
    private Camera mainCamera;
    private Rigidbody rb;
    private float distanceToCamera;

    [Header("½»»¥ÉèÖÃ")]
    public float rotationSensitivity = 1f;
    public float dragSmoothness = 5f;

    void Start()
    {
        mainCamera = Camera.main;
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    void OnMouseDown()
    {
        // ×ó¼üÍÏ¶¯
        if (Input.GetMouseButtonDown(0))
        {
            isDragging = true;
            distanceToCamera = Vector3.Distance(transform.position, mainCamera.transform.position);
        }
        // ÓÒ¼üÐý×ª
        else if (Input.GetMouseButtonDown(1))
        {
            isRotating = true;
        }
    }

    void OnMouseUp()
    {
        isDragging = false;
        isRotating = false;
    }

    void OnMouseDrag()
    {
        if (isDragging)
        {
            DragObject();
        }
        else if (isRotating)
        {
            RotateObject();
        }
    }

    void DragObject()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        Vector3 rayPoint = ray.GetPoint(distanceToCamera);
        transform.position = Vector3.Lerp(transform.position, rayPoint, Time.deltaTime * dragSmoothness);
    }

    void RotateObject()
    {
        float xRotation = Input.GetAxis("Mouse X") * rotationSensitivity;
        float yRotation = Input.GetAxis("Mouse Y") * rotationSensitivity;

        transform.Rotate(Vector3.up, -xRotation, Space.World);
        transform.Rotate(Vector3.right, yRotation, Space.World);
    }
}
