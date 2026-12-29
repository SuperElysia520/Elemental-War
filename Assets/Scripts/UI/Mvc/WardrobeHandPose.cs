using System.Collections.Generic;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>衣橱角色预览手部与上身姿态驱动器：全身模式还原对称自然垂臂与松弛手指，第一人称同步护木握持与胸椎俯仰。</summary>
    public sealed class WardrobeHandPose : MonoBehaviour
    {
        private const string HAND_SOCKET_NAME = "Hand_R_Socket";
        private const int BASE_ANIMATOR_LAYER = 0;
        private const int INITIAL_BONE_CACHE_CAPACITY = 48;
        private const float UPPER_ARM_ADDUCTION_DEGREES = 28f;
        private const float ELBOW_FORWARD_BEND_DEGREES = 10f;
        private const float ELBOW_INWARD_BEND_DEGREES = 3f;
        private const float DEFAULT_CHEST_HEIGHT_METERS = 1.24f;
        private const float MIN_PITCH_EPSILON = 0.001f;

        private struct ArmBoneBindEntry
        {
            public Transform Bone;
            public Quaternion RelaxedLocalRotation;
        }

        private Animator _animator;
        private Transform _leftHandle;
        private Transform _chestBone;
        private Transform _leftUpperArm;
        private Transform _rightUpperArm;
        private Transform _leftLowerArm;
        private Transform _rightLowerArm;
        private Quaternion _leftUpperArmBindInRoot;
        private Quaternion _rightUpperArmBindInRoot;
        private Quaternion _animatedChestLocalRotation;
        private ArmBoneBindEntry[] _armBindEntries;
        private bool _isFirstPerson;
        private bool _hasPitchAppliedSinceIk;

        /// <summary>在骨架初始绑定态采样双臂与十指基准局部旋转并绑定护木握点，由衣橱预览创建舞台时调用。</summary>
        public void Bind(Animator owner, Transform supportHandle)
        {
            _animator = owner;
            _leftHandle = supportHandle;
            if (_animator == null) return;

            _chestBone = _animator.GetBoneTransform(HumanBodyBones.Chest);
            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftLowerArm = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);

            Quaternion inverseRoot = Quaternion.Inverse(transform.rotation);
            if (_leftUpperArm != null) _leftUpperArmBindInRoot = inverseRoot * _leftUpperArm.rotation;
            if (_rightUpperArm != null) _rightUpperArmBindInRoot = inverseRoot * _rightUpperArm.rotation;
            CacheArmBindPoses(_animator);
        }

        /// <summary>切换第一人称持枪或全身自然站立姿态模式并重置帧内俯仰标记，由衣橱预览切换视角时调用。</summary>
        public void SetFirstPersonMode(bool isFirstPerson)
        {
            _isFirstPerson = isFirstPerson;
            _hasPitchAppliedSinceIk = false;
        }

        /// <summary>在动画评估后应用全身松弛垂臂手型或第一人称胸椎瞄准俯仰，由衣橱预览在帧末或交互后同步调用。</summary>
        public void ApplyLatePose(float pitchDegrees)
        {
            if (_animator == null) return;
            if (_isFirstPerson)
            {
                ApplyUpperBodyPitch(pitchDegrees);
                return;
            }
            ApplyRelaxedStandingArms();
        }

        /// <summary>获取胸椎节点在角色根节点局部坐标系中的当前枢轴位置，供第一人称相机同心旋转取样调用（无副作用）。</summary>
        public Vector3 GetChestPositionInAvatar()
        {
            if (_chestBone == null) return Vector3.up * DEFAULT_CHEST_HEIGHT_METERS;
            return transform.InverseTransformPoint(_chestBone.position);
        }

        private void OnDisable()
        {
            _animator = null;
            _leftHandle = null;
            _chestBone = null;
            _leftUpperArm = _rightUpperArm = _leftLowerArm = _rightLowerArm = null;
            _armBindEntries = null;
            _hasPitchAppliedSinceIk = false;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != BASE_ANIMATOR_LAYER || _animator == null) return;
            _hasPitchAppliedSinceIk = false;
            bool shouldGripRifle = _isFirstPerson && _leftHandle != null && _leftHandle.gameObject.activeInHierarchy;
            if (!shouldGripRifle)
            {
                ClearHandIkWeights();
                return;
            }
            ApplyFirstPersonGripIk();
        }

        private void ApplyFirstPersonGripIk()
        {
            _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
            _animator.SetIKPosition(AvatarIKGoal.LeftHand, _leftHandle.position);
            _animator.SetIKRotation(AvatarIKGoal.LeftHand, _leftHandle.rotation);
        }

        private void ClearHandIkWeights()
        {
            _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        }

        private void ApplyRelaxedStandingArms()
        {
            if (_armBindEntries == null) return;
            // 待机片段源自双手持枪姿态，包含护木托举翻腕、前臂扭转骨与扣扳机手指曲线，先回退至绑定基准再自然下垂。
            for (int i = 0; i < _armBindEntries.Length; i++)
            {
                Transform bone = _armBindEntries[i].Bone;
                if (bone != null) bone.localRotation = _armBindEntries[i].RelaxedLocalRotation;
            }

            Quaternion rootRotation = transform.rotation;
            Vector3 forwardAxis = transform.forward;
            Vector3 rightAxis = transform.right;
            if (_leftUpperArm != null)
                _leftUpperArm.rotation = Quaternion.AngleAxis(UPPER_ARM_ADDUCTION_DEGREES, forwardAxis) * (rootRotation * _leftUpperArmBindInRoot);
            if (_rightUpperArm != null)
                _rightUpperArm.rotation = Quaternion.AngleAxis(-UPPER_ARM_ADDUCTION_DEGREES, forwardAxis) * (rootRotation * _rightUpperArmBindInRoot);

            Quaternion elbowPitch = Quaternion.AngleAxis(-ELBOW_FORWARD_BEND_DEGREES, rightAxis);
            if (_leftLowerArm != null)
                _leftLowerArm.rotation = (elbowPitch * Quaternion.AngleAxis(ELBOW_INWARD_BEND_DEGREES, forwardAxis)) * _leftLowerArm.rotation;
            if (_rightLowerArm != null)
                _rightLowerArm.rotation = (elbowPitch * Quaternion.AngleAxis(-ELBOW_INWARD_BEND_DEGREES, forwardAxis)) * _rightLowerArm.rotation;
        }

        private void ApplyUpperBodyPitch(float pitchDegrees)
        {
            if (_chestBone == null) return;
            if (!_hasPitchAppliedSinceIk)
            {
                _animatedChestLocalRotation = _chestBone.localRotation;
                _hasPitchAppliedSinceIk = true;
            }
            else
            {
                _chestBone.localRotation = _animatedChestLocalRotation;
            }

            if (Mathf.Abs(pitchDegrees) <= MIN_PITCH_EPSILON) return;
            _chestBone.rotation = Quaternion.AngleAxis(pitchDegrees, transform.right) * _chestBone.rotation;
        }

        private void CacheArmBindPoses(Animator owner)
        {
            List<ArmBoneBindEntry> entries = new List<ArmBoneBindEntry>(INITIAL_BONE_CACHE_CAPACITY);
            Transform leftShoulder = owner.GetBoneTransform(HumanBodyBones.LeftShoulder) ?? _leftUpperArm;
            Transform rightShoulder = owner.GetBoneTransform(HumanBodyBones.RightShoulder) ?? _rightUpperArm;
            if (leftShoulder != null) CollectArmSubtree(leftShoulder, entries);
            if (rightShoulder != null) CollectArmSubtree(rightShoulder, entries);
            _armBindEntries = entries.ToArray();
        }

        private static void CollectArmSubtree(Transform current, List<ArmBoneBindEntry> buffer)
        {
            if (current == null || current.name == HAND_SOCKET_NAME) return;
            float fingerCurl = WardrobeCameraFramingMath.ResolveFingerCurlDegrees(current.name);
            Quaternion relaxedRotation = fingerCurl > 0f
                ? current.localRotation * Quaternion.Euler(0f, 0f, -fingerCurl)
                : current.localRotation;
            buffer.Add(new ArmBoneBindEntry { Bone = current, RelaxedLocalRotation = relaxedRotation });
            for (int i = 0; i < current.childCount; i++)
                CollectArmSubtree(current.GetChild(i), buffer);
        }
    }
}
