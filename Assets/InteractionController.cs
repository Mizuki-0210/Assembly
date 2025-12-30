//using System;
//using System.Collections.Generic;
//using UnityEngine;

//// 确保类是独立的，不继承自任何Unity原生类（如MonoBehaviour）
//// 仅添加[Serializable]属性用于JSON序列化
//[Serializable]
//public class RecordData
//{
//    public string recordName;
//    public string recordTime;
//    public float frameInterval;
//    public List<string> objectNames;
//    public bool hasLeftHand;
//    public bool hasRightHand;
//    public List<RecordFrame> frames = new List<RecordFrame>();
//}

//[Serializable]
//public class RecordFrame
//{
//    public float timestamp;
//    public List<SerializableTransform> objectPoses = new List<SerializableTransform>();
//    public List<SerializablePose> leftHandJoints = new List<SerializablePose>();
//    public bool leftHandValid;
//    public List<SerializablePose> rightHandJoints = new List<SerializablePose>();
//    public bool rightHandValid;
//}

//[Serializable]
//public class SerializableTransform
//{
//    public float posX, posY, posZ;
//    public float rotX, rotY, rotZ, rotW;
//    public float scaleX = 1, scaleY = 1, scaleZ = 1;

//    public SerializableTransform(Transform transform)
//    {
//        posX = transform.position.x;
//        posY = transform.position.y;
//        posZ = transform.position.z;

//        rotX = transform.rotation.x;
//        rotY = transform.rotation.y;
//        rotZ = transform.rotation.z;
//        rotW = transform.rotation.w;

//        scaleX = transform.localScale.x;
//        scaleY = transform.localScale.y;
//        scaleZ = transform.localScale.z;
//    }

//    public Pose ToPose()
//    {
//        return new Pose(
//            new Vector3(posX, posY, posZ),
//            new Quaternion(rotX, rotY, rotZ, rotW)
//        );
//    }

//    public void ApplyToTransform(Transform transform)
//    {
//        transform.position = new Vector3(posX, posY, posZ);
//        transform.rotation = new Quaternion(rotX, rotY, rotZ, rotW);
//        transform.localScale = new Vector3(scaleX, scaleY, scaleZ);
//    }
//}

//[Serializable]
//public class SerializablePose
//{
//    public float posX, posY, posZ;
//    public float rotX, rotY, rotZ, rotW;

//    public SerializablePose(Pose pose)
//    {
//        posX = pose.position.x;
//        posY = pose.position.y;
//        posZ = pose.position.z;

//        rotX = pose.rotation.x;
//        rotY = pose.rotation.y;
//        rotZ = pose.rotation.z;
//        rotW = pose.rotation.w;
//    }

//    public Pose ToPose()
//    {
//        return new Pose(
//            new Vector3(posX, posY, posZ),
//            new Quaternion(rotX, rotY, rotZ, rotW)
//        );
//    }
//}
