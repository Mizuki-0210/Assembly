using System;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;
using Text = UnityEngine.UI.Text;
using TMPro;

public class TimerController : MonoBehaviour
{
    [Header("UI元素")]
    public Button startButton;
    public Button endButton;
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI resultText;

    private bool isTiming = false;
    private float startTime;
    private float elapsedTime;

    void Start()
    {
        // 初始化按钮事件
        startButton.onClick.AddListener(StartTimer);
        endButton.onClick.AddListener(EndTimer);

        // 初始状态设置
        endButton.interactable = false;
        timerText.text = "00:00.00";
        resultText.text = "";
    }

    void Update()
    {
        if (isTiming)
        {
            elapsedTime = Time.time - startTime;
            UpdateTimerDisplay();
        }
    }

    void StartTimer()
    {
        isTiming = true;
        startTime = Time.time;
        startButton.interactable = false;
        endButton.interactable = true;
        resultText.text = "";
    }

    void EndTimer()
    {
        isTiming = false;
        startButton.interactable = true;
        endButton.interactable = false;
        resultText.text = $"操作完成！耗时: {FormatTime(elapsedTime)}";
    }

    void UpdateTimerDisplay()
    {
        timerText.text = FormatTime(elapsedTime);
    }

    string FormatTime(float time)
    {
        TimeSpan timeSpan = TimeSpan.FromSeconds(time);
        return string.Format("{0:00}:{1:00}.{2:00}",
            timeSpan.Minutes,
            timeSpan.Seconds,
            (int)(timeSpan.Milliseconds / 10));
    }
}
