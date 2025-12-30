//using System.Collections.Generic;
//using System.Diagnostics;
//using UnityEngine;
//using Debug = UnityEngine.Debug;
//using Text = UnityEngine.UI.Text;

//public class ObjectManipulatorManager : MonoBehaviour
//{
//    [Header("全局设置")]
//    public KeyCode rotateModifierKey = KeyCode.LeftAlt;
//    public float globalMoveSpeed = 0.1f;
//    public float globalRotateSpeed = 1.0f;

//    private List<ObjectManipulator> manipulableObjects = new List<ObjectManipulator>();

//    void Start()
//    {
//        // 查找场景中所有可操控的物体
//        FindManipulableObjects();

//        // 应用全局速度设置
//        ApplyGlobalSettings();
//    }

//    // 查找场景中所有带有ObjectManipulator组件的物体
//    private void FindManipulableObjects()
//    {
//        manipulableObjects.Clear();
//        ObjectManipulator[] objects = FindObjectsOfType<ObjectManipulator>();

//        foreach (var obj in objects)
//        {
//            manipulableObjects.Add(obj);
//        }

//        Debug.Log($"找到 {manipulableObjects.Count} 个可操控物体");
//    }

//    // 应用全局设置到所有可操控物体
//    private void ApplyGlobalSettings()
//    {
//        foreach (var obj in manipulableObjects)
//        {
//            obj.moveSpeed = globalMoveSpeed;
//            obj.rotateSpeed = globalRotateSpeed;
//        }
//    }

//    void OnGUI()
//    {
//        // 显示操作提示
//        GUILayout.BeginArea(new Rect(10, 10, 300, 200));
//        GUILayout.Label("操作提示:");
//        GUILayout.Label("- 点击物体进行选择");
//        GUILayout.Label("- 拖动选中的物体移动位置");
//        GUILayout.Label($"- 按住 {rotateModifierKey} 键并拖动旋转物体");
//        GUILayout.Label("- 按ESC取消选择");
//        GUILayout.EndArea();
//    }
//}
