//using System.Diagnostics;
//using UnityEngine;
//using UnityEngine.InputSystem;

//[RequireComponent(typeof(Collider))]
//public class ObjectManipulator : MonoBehaviour
//{
//    [Header("操控设置")]
//    public ManipulationType manipulationType = ManipulationType.TranslateAndRotate;
//    public float moveSpeed = 0.1f;
//    public float rotateSpeed = 1.0f;
//    public Color selectedColor = Color.yellow;
//    public bool requireClickToSelect = true;

//    [Header("引用")]
//    public Camera mainCamera;

//    private bool isSelected = false;
//    private bool isDragging = false;
//    private Vector3 offset;
//    private Color originalColor;
//    private Renderer objectRenderer;
//    private Vector2 previousMousePosition;

//    // 新Input System的回调
//    public void OnSelect(InputAction.CallbackContext context)
//    {
//        if (context.performed && !isSelected && requireClickToSelect)
//        {
//            Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
//            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.gameObject == gameObject)
//            {
//                SelectObject();
//            }
//            else if (isSelected)
//            {
//                DeselectObject();
//            }
//        }
//    }

//    public void OnCancel(InputAction.CallbackContext context)
//    {
//        if (context.performed && isSelected)
//        {
//            DeselectObject();
//        }
//    }

//    public void OnDrag(InputAction.CallbackContext context)
//    {
//        if (!isSelected) return;

//        if (context.performed)
//        {
//            isDragging = true;
//            previousMousePosition = Mouse.current.position.ReadValue();

//            // 计算点击点到物体中心的偏移
//            Ray ray = mainCamera.ScreenPointToRay(previousMousePosition);
//            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.gameObject == gameObject)
//            {
//                offset = transform.position - hit.point;
//            }
//        }
//        else if (context.canceled)
//        {
//            isDragging = false;
//        }
//    }

//    private void Awake()
//    {
//        // 获取渲染组件
//        objectRenderer = GetComponent<Renderer>();
//        if (objectRenderer != null)
//        {
//            originalColor = objectRenderer.material.color;
//        }

//        // 自动获取主相机
//        if (mainCamera == null)
//        {
//            mainCamera = Camera.main;
//        }
//    }

//    private void Update()
//    {
//        if (isSelected && isDragging)
//        {
//            Vector2 currentMousePosition = Mouse.current.position.ReadValue();
//            Vector2 mouseDelta = currentMousePosition - previousMousePosition;

//            // 平移操作
//            if (manipulationType == ManipulationType.TranslateAndRotate ||
//                manipulationType == ManipulationType.OnlyTranslate)
//            {
//                TranslateObject(currentMousePosition);
//            }

//            // 旋转操作 (按住LeftAlt)
//            if ((manipulationType == ManipulationType.TranslateAndRotate ||
//                manipulationType == ManipulationType.OnlyRotate) &&
//                Keyboard.current.leftAltKey.isPressed)
//            {
//                RotateObject(mouseDelta);
//            }

//            previousMousePosition = currentMousePosition;
//        }
//    }

//    private void TranslateObject(Vector2 mousePosition)
//    {
//        // 创建射线
//        Ray ray = mainCamera.ScreenPointToRay(mousePosition);

//        // 创建一个与物体Y轴对齐的平面
//        Plane plane = new Plane(Vector3.up, transform.position);

//        // 计算射线与平面的交点
//        if (plane.Raycast(ray, out float distance))
//        {
//            Vector3 newPosition = ray.GetPoint(distance) + offset;
//            transform.position = Vector3.Lerp(transform.position, newPosition, moveSpeed);
//        }
//    }

//    private void RotateObject(Vector2 mouseDelta)
//    {
//        // 基于鼠标移动旋转物体
//        transform.Rotate(Vector3.up, -mouseDelta.x * rotateSpeed, Space.World);
//        transform.Rotate(Vector3.right, mouseDelta.y * rotateSpeed, Space.Self);
//    }

//    public void SelectObject()
//    {
//        isSelected = true;
//        if (objectRenderer != null)
//        {
//            objectRenderer.material.color = selectedColor;
//        }
//        Debug.Log($"{gameObject.name} 已选中");
//    }

//    public void DeselectObject()
//    {
//        isSelected = false;
//        isDragging = false;
//        if (objectRenderer != null)
//        {
//            objectRenderer.material.color = originalColor;
//        }
//        Debug.Log($"{gameObject.name} 已取消选中");
//    }

//    // 操控类型枚举
//    public enum ManipulationType
//    {
//        TranslateAndRotate,
//        OnlyTranslate,
//        OnlyRotate
//    }
//}
