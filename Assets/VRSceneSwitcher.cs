using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using static System.Net.Mime.MediaTypeNames;
using TMPro;

public class VRSceneSwitcher : MonoBehaviour
{

    [Header("UI设置")]
    [SerializeField] private TextMeshProUGUI statusText;

    // 切换场景
    public void SwitchScene(string targetScene)
    {
        //if (index < 0 || index >= sceneNames.Count) return;

        Debug.Log($"正在切换到场景: {targetScene} ...");


        //statusText.text = $"正在切换到场景: {targetScene} ...";

        //string targetScene = sceneNames[index];
        if (SceneManager.GetSceneByName(targetScene) == null)
        {
            Debug.LogError($"场景 {targetScene} 未添加到Build Settings！");
            statusText.text = $"场景 {targetScene} 未添加到Build Settings！";
            return;
        }

        // 异步加载场景
        SceneManager.LoadSceneAsync(targetScene);
    }

}