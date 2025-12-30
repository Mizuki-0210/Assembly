using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// FromOVRHandDataSource的派生类：暴露_handDataAsset的访问接口
/// </summary>
public class FromOVRHandDataSourceEx : FromOVRHandDataSource
{
    /// <summary>
    /// 公开方法：获取实时更新的HandDataAsset（即原类的_handDataAsset）
    /// </summary>
    /// <returns>实时的手部数据资产</returns>
    public HandDataAsset GetRealTimeHandData()
    {
        // DataAsset是基类（FromOVRHandDataSource）的protected属性，派生类可直接访问
        // 其返回值就是原类的private readonly _handDataAsset
        return this.DataAsset;
    }

    /// <summary>
    /// 公开方法：获取当前跟踪的手部类型
    /// </summary>
    public Handedness GetHandedness()
    {
        // 从DataAsset中获取手部类型（原类UpdateData()中已将Config赋值给DataAsset.Config）
        return this.DataAsset?.Config?.Handedness ?? Handedness.Right;
    }

    /// <summary>
    /// 公开方法：检查数据是否有效（简化外部判断）
    /// </summary>
    public bool IsDataValid()
    {
        HandDataAsset data = GetRealTimeHandData();
        return data != null && data.IsDataValid && data.IsConnected;
    }
}