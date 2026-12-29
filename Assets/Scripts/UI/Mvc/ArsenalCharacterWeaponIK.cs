using UnityEngine;

namespace FPS.UI
{
    /// <summary>军械库角色持枪、第一人称检视与开镜瞄准的 IK 求解输入上下文。</summary>
    internal readonly struct ArsenalWeaponIkContext
    {
        public readonly PvpWeaponModel Weapon;
        public readonly Vector3 CameraEye;
        public readonly Quaternion CameraRotation;
        public readonly byte WeaponId;
        public readonly byte SightId;
        public readonly bool IsFirstPerson;
        public readonly bool IsFirstPersonAds;

        public ArsenalWeaponIkContext(
            PvpWeaponModel weapon, in ArsenalEvaluatedPose pose, byte weaponId, byte sightId)
        {
            Weapon = weapon;
            CameraEye = pose.CameraLocalPosition;
            CameraRotation = pose.CameraLocalRotation;
            WeaponId = weaponId;
            SightId = sightId;
            IsFirstPerson = pose.IsFirstPerson;
            IsFirstPersonAds = pose.IsFirstPersonAds;
        }
    }

    /// <summary>军械库三维试衣角色实例、外观去重同步与持枪 IK 驱动托管器。</summary>
    internal sealed class ArsenalAvatarStageHost
    {
        private const string STAGE_OBJECT_NAME = "Weapon arsenal stage";

        private GameObject _stage;
        private RifleGirlAppearance _avatar;
        private ArsenalCharacterWeaponIK _ikDriver;
        private CharacterAppearanceData _appliedAppearance;
        private bool _hasAppearance;

        public GameObject Stage => _stage;
        public RifleGirlAppearance Avatar => _avatar;
        public ArsenalCharacterWeaponIK IkDriver => _ikDriver;

        /// <summary>在指定大厅站台节点下一次性创建军械库舞台与试衣角色实例，由预览绑定调用。</summary>
        public bool TryCreateStage(Transform stationTransform, GameObject bodyPrefab, RuntimeAnimatorController idleController)
        {
            if (_stage != null || stationTransform == null || bodyPrefab == null) return false;
            _stage = new GameObject(STAGE_OBJECT_NAME);
            _stage.transform.SetParent(stationTransform, false);

            GameObject rigInstance = Object.Instantiate(bodyPrefab, _stage.transform, false);
            rigInstance.TryGetComponent(out _avatar);
            Animator characterAnimator = _avatar.CharacterAnimator;
            characterAnimator.applyRootMotion = false;
            characterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            characterAnimator.runtimeAnimatorController = idleController;
            _ikDriver = rigInstance.AddComponent<ArsenalCharacterWeaponIK>();
            _ikDriver.Bind(characterAnimator);
            return true;
        }

        /// <summary>当角色穿搭变化时统一交由 RifleGirlAppearance 刷新全身或第一人称衣袖网格。</summary>
        public void ApplyAppearanceIfChanged(CharacterAppearanceData appearance)
        {
            if (_avatar == null) return;
            if (_hasAppearance && appearance.Equals(_appliedAppearance)) return;

            // RifleGirlAppearance 内部已完整接管第一人称衣袖与手臂裁剪网格互换，避免二次替换导致长短袖被隐藏。
            _avatar.Apply(appearance);
            _appliedAppearance = appearance;
            _hasAppearance = true;
        }

        /// <summary>切换角色显隐与本地第一人称手臂模式并立即评估一帧动画，由模式切换调用。</summary>
        public void SetPresentation(bool shouldShowAvatar, bool isFirstPerson)
        {
            if (_avatar == null) return;
            _avatar.gameObject.SetActive(shouldShowAvatar);
            if (!shouldShowAvatar) return;
            _avatar.SetLocalFirstPerson(isFirstPerson);
            _avatar.CharacterAnimator.Update(0f);
        }

        /// <summary>销毁舞台对象并清空角色与外观缓存，由预览禁用时调用。</summary>
        public void Dispose()
        {
            if (_stage != null) { _stage.SetActive(false); Object.Destroy(_stage); }
            _stage = null;
            _avatar = null;
            _ikDriver = null;
            _hasAppearance = false;
        }
    }

    /// <summary>军械库三维预览角色双手持枪与第一人称检视/开镜 IK 驱动组件（View 层）。</summary>
    public sealed class ArsenalCharacterWeaponIK : MonoBehaviour
    {
        private const int BASE_ANIMATOR_LAYER = 0;
        private const byte PISTOL_WEAPON_ID = 1;
        private const byte SNIPER_WEAPON_ID = 2;
        private const float ELBOW_HINT_WEIGHT = 0.85f;
        private const float DEFAULT_ADS_EYE_RELIEF = 0.21f;
        private const float MIN_ADS_EYE_RELIEF = 0.20f;
        private const float ADS_RELIEF_PADDING = 0.055f;

        private static readonly Vector3 StandingRightGripEuler = new Vector3(275.18954f, 253.31927f, 175.65051f);
        private static readonly Vector3 StandingLeftGripEuler = new Vector3(274.75546f, 3.406072f, 284.76218f);
        private static readonly Vector3 PistolHoldAnchor = new Vector3(0.18f, 1.12f, 0.22f);
        private static readonly Vector3 LongGunHoldAnchor = new Vector3(0.20f, 1.15f, 0.20f);
        private static readonly Vector3 PistolHoldEuler = new Vector3(14f, -48f, 0f);
        private static readonly Vector3 LongGunHoldEuler = new Vector3(25f, -65f, 0f);
        private static readonly Vector3 PistolInspectOffset = new Vector3(0.07f, -0.16f, 0.30f);
        private static readonly Vector3 SniperInspectOffset = new Vector3(0.11f, -0.19f, 0.33f);
        private static readonly Vector3 RifleInspectOffset = new Vector3(0.11f, -0.19f, 0.36f);
        private static readonly Vector3 InspectWeaponEuler = new Vector3(8f, -28f, 16f);
        private static readonly Vector3 RightElbowHintLocal = new Vector3(0.36f, 1.0f, -0.05f);
        private static readonly Vector3 LeftElbowHintLocal = new Vector3(-0.24f, 0.92f, 0.06f);

        private Animator _animator;
        private ArsenalWeaponIkContext _context;

        /// <summary>绑定角色人形 Animator 引用，由军械库预览初始化舞台时调用。</summary>
        public void Bind(Animator characterAnimator) => _animator = characterAnimator;

        internal void Configure(in ArsenalWeaponIkContext context) => _context = context;

        private void OnDisable()
        {
            _animator = null;
            _context = default;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            bool canSolve = layerIndex == BASE_ANIMATOR_LAYER && _animator != null && _animator.isHuman &&
                            _context.Weapon != null && _context.Weapon.rightGrip != null;
            if (!canSolve) return;

            if (_context.IsFirstPerson) PositionFirstPersonWeapon(_context.Weapon);
            else PositionCharacterHoldWeapon(_context.Weapon);
            ApplyHandAndElbowGoals(_context.Weapon);
        }

        private void PositionCharacterHoldWeapon(PvpWeaponModel weaponModel)
        {
            bool isPistol = _context.WeaponId == PISTOL_WEAPON_ID;
            Vector3 holdAnchor = isPistol ? PistolHoldAnchor : LongGunHoldAnchor;
            Quaternion holdRotation = Quaternion.Euler(isPistol ? PistolHoldEuler : LongGunHoldEuler);
            weaponModel.transform.rotation = transform.rotation * holdRotation;
            weaponModel.transform.position += transform.TransformPoint(holdAnchor) - weaponModel.rightGrip.position;
        }

        private void PositionFirstPersonWeapon(PvpWeaponModel weaponModel)
        {
            Transform stageParent = transform.parent;
            Vector3 worldEye = stageParent != null ? stageParent.TransformPoint(_context.CameraEye) : _context.CameraEye;
            Quaternion worldRotation = stageParent != null ? stageParent.rotation * _context.CameraRotation : _context.CameraRotation;
            if (_context.IsFirstPersonAds)
            {
                PositionFirstPersonAdsWeapon(weaponModel, worldEye, worldRotation);
                return;
            }

            Vector3 inspectOffset = _context.WeaponId == PISTOL_WEAPON_ID ? PistolInspectOffset
                : _context.WeaponId == SNIPER_WEAPON_ID ? SniperInspectOffset
                : RifleInspectOffset;
            weaponModel.transform.rotation = worldRotation * Quaternion.Euler(InspectWeaponEuler) * Quaternion.Euler(weaponModel.neutralEuler);
            weaponModel.transform.position = worldEye + worldRotation * inspectOffset;
        }

        private void PositionFirstPersonAdsWeapon(PvpWeaponModel weaponModel, Vector3 worldEye, Quaternion worldRotation)
        {
            Transform sightPoint = weaponModel.SelectSight(_context.SightId);
            float eyeRelief = ResolveAdsEyeRelief(weaponModel, _context.SightId);
            weaponModel.transform.rotation = worldRotation * Quaternion.Euler(weaponModel.neutralEuler + weaponModel.aimEuler);
            Vector3 currentSightPosition = sightPoint != null ? sightPoint.position : weaponModel.transform.position;
            weaponModel.transform.position += (worldEye + worldRotation * new Vector3(0f, 0f, eyeRelief)) - currentSightPosition;
        }

        private static float ResolveAdsEyeRelief(PvpWeaponModel weaponModel, byte sightId)
        {
            float relief = DEFAULT_ADS_EYE_RELIEF;
            if (weaponModel.sights == null) return relief;
            for (int i = 0; i < weaponModel.sights.Length; i++)
            {
                PvpSightModel sight = weaponModel.sights[i];
                if (sight != null && sight.sightId == sightId)
                    relief = Mathf.Max(MIN_ADS_EYE_RELIEF, sight.eyeRelief + ADS_RELIEF_PADDING);
            }
            return relief;
        }

        private void ApplyHandAndElbowGoals(PvpWeaponModel weaponModel)
        {
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, ELBOW_HINT_WEIGHT);
            _animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(RightElbowHintLocal));
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            _animator.SetIKPosition(AvatarIKGoal.RightHand, weaponModel.rightGrip.position);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, weaponModel.rightGrip.rotation * Quaternion.Euler(StandingRightGripEuler));

            if (weaponModel.leftGrip == null)
            {
                _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }

            _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, ELBOW_HINT_WEIGHT);
            _animator.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(LeftElbowHintLocal));
            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
            _animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
            _animator.SetIKPosition(AvatarIKGoal.LeftHand, weaponModel.leftGrip.position);
            _animator.SetIKRotation(AvatarIKGoal.LeftHand, weaponModel.leftGrip.rotation * Quaternion.Euler(StandingLeftGripEuler));
        }
    }
}
