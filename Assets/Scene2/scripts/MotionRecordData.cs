using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StepCollection
{
    public string collectionName;
    public string createTime;
    public float totalDuration;
    public int totalSteps;
    public List<StepData> steps = new List<StepData>();
}

[Serializable]
public class StepData
{
    public int stepIndex;
    public string stepName;
    public int objIndex;
    public float recordDuration;
    public List<RecordFrame> frames = new List<RecordFrame>();
    public List<string> objectNames = new List<string>();
    public bool hasLeftHand;
    public bool hasRightHand;
    public string mainObjectName;
    public float frameInterval;
    // 新增：存储步骤结束时的箭头数据
    public List<string> arrowNames = new List<string>(); // 箭头名称列表（用于验证匹配）
    public List<SerializableTransform> finalArrowPoses = new List<SerializableTransform>(); // 结束时的箭头位姿
    public List<int> arrowIndices = new List<int>(); // 箭头在objectNames中的索引集合
}

[Serializable]
public class RecordFrame
{
    public float timestamp;
    public SerializableTransform mainObjectPose;
    public List<SerializableTransform> relativeObjectPoses = new List<SerializableTransform>();
    public List<SerializablePose> leftHandRelativeJoints = new List<SerializablePose>();
    public bool leftHandValid;
    public List<SerializablePose> rightHandRelativeJoints = new List<SerializablePose>();
    public bool rightHandValid;
}

[Serializable]
public class SerializableTransform
{
    public float posX, posY, posZ;
    public float rotX, rotY, rotZ, rotW;
    public float scaleX = 1, scaleY = 1, scaleZ = 1;

    public SerializableTransform() { }

    public SerializableTransform(Transform transform)
    {
        posX = transform.position.x;
        posY = transform.position.y;
        posZ = transform.position.z;

        rotX = transform.rotation.x;
        rotY = transform.rotation.y;
        rotZ = transform.rotation.z;
        rotW = transform.rotation.w;

        scaleX = transform.localScale.x;
        scaleY = transform.localScale.y;
        scaleZ = transform.localScale.z;
    }

    public static SerializableTransform CalculateRelative(Pose mainObjectPose, Transform target)
    {
        Pose targetPose = new Pose(target.position, target.rotation);

        Vector3 relativePosition = Quaternion.Inverse(mainObjectPose.rotation) *
                                  (targetPose.position - mainObjectPose.position);
        Quaternion relativeRotation = Quaternion.Inverse(mainObjectPose.rotation) * targetPose.rotation;
        relativeRotation.Normalize();

        return new SerializableTransform
        {
            posX = relativePosition.x,
            posY = relativePosition.y,
            posZ = relativePosition.z,
            rotX = relativeRotation.x,
            rotY = relativeRotation.y,
            rotZ = relativeRotation.z,
            rotW = relativeRotation.w,
            scaleX = target.localScale.x,
            scaleY = target.localScale.y,
            scaleZ = target.localScale.z
        };
    }

    public Vector3 ApplyRelativeToTransform(Transform target, Pose mainObjectPose)
    {
        Vector3 worldPosition = mainObjectPose.position +
                               mainObjectPose.rotation * new Vector3(posX, posY, posZ);
        Quaternion worldRotation = mainObjectPose.rotation * new Quaternion(rotX, rotY, rotZ, rotW);
        worldRotation.Normalize();

        target.position = worldPosition;
        target.rotation = worldRotation;
        target.localScale = new Vector3(scaleX, scaleY, scaleZ);

        return worldPosition;
    }

    public void ApplyToTransform(Transform transform)
    {
        transform.position = new Vector3(posX, posY, posZ);
        transform.rotation = new Quaternion(rotX, rotY, rotZ, rotW);
        transform.localScale = new Vector3(scaleX, scaleY, scaleZ);
    }
}

[Serializable]
public class SerializablePose
{
    public float posX, posY, posZ;
    public float rotX, rotY, rotZ, rotW;

    public SerializablePose() { }

    public SerializablePose(Pose pose)
    {
        posX = pose.position.x;
        posY = pose.position.y;
        posZ = pose.position.z;

        rotX = pose.rotation.x;
        rotY = pose.rotation.y;
        rotZ = pose.rotation.z;
        rotW = pose.rotation.w;
    }

    public static SerializablePose CalculateRelative(Pose mainObjectPose, Pose targetPose)
    {
        Vector3 relativePosition = Quaternion.Inverse(mainObjectPose.rotation) *
                                  (targetPose.position - mainObjectPose.position);
        Quaternion relativeRotation = Quaternion.Inverse(mainObjectPose.rotation) * targetPose.rotation;
        relativeRotation.Normalize();

        return new SerializablePose
        {
            posX = relativePosition.x,
            posY = relativePosition.y,
            posZ = relativePosition.z,
            rotX = relativeRotation.x,
            rotY = relativeRotation.y,
            rotZ = relativeRotation.z,
            rotW = relativeRotation.w
        };
    }

    public Pose ToWorldPose(Pose mainObjectPose)
    {
        Vector3 worldPosition = mainObjectPose.position +
                               mainObjectPose.rotation * new Vector3(posX, posY, posZ);
        Quaternion worldRotation = mainObjectPose.rotation * new Quaternion(rotX, rotY, rotZ, rotW);
        worldRotation.Normalize();

        return new Pose(worldPosition, worldRotation);
    }

    public Pose ToPose()
    {
        return new Pose(
            new Vector3(posX, posY, posZ),
            new Quaternion(rotX, rotY, rotZ, rotW)
        );
    }
}
