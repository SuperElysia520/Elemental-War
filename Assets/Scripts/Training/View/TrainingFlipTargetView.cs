using FPS.Settings;
using UnityEngine;

namespace FPS.Training
{
    /// <summary>训练靶场机械翻转靶视图（View 层，实现 IBallisticTarget）：权威弹道命中即倒下播音效，延时自动回弹且零协程 GC。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingFlipTargetView : MonoBehaviour, IBallisticTarget
    {
        private const string ANIM_DOWN_CLIP = "target_down";
        private const string ANIM_UP_CLIP = "target_up";
        private const float FALLBACK_DOWN_ANGLE = 86f;
        private const float HINGE_LERP_SPEED = 18f;

        [SerializeField] private Transform _hingePivot;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _downSound;
        [SerializeField] private AudioClip _upSound;
        [SerializeField, Min(0.3f)] private float _popUpDelaySeconds = TrainingRangeConfig.FLIP_TARGET_POPUP_SECONDS;

        private Animation _legacyAnimation;
        private Quaternion _uprightLocalRotation;
        private Quaternion _fallenLocalRotation;
        private float _popUpTimer;
        private bool _isKnockedDown;
        private bool _hasLegacyClips;

        private void Awake()
        {
            AdoptAndDisableLegacyTargetScript();
            _legacyAnimation = GetComponentInChildren<Animation>(true);
            if (_hingePivot == null)
                _hingePivot = _legacyAnimation != null ? _legacyAnimation.transform : transform;
            if (_audioSource == null)
                _audioSource = GetComponentInChildren<AudioSource>(true);

            _hasLegacyClips = _legacyAnimation != null &&
                              _legacyAnimation.GetClip(ANIM_DOWN_CLIP) != null &&
                              _legacyAnimation.GetClip(ANIM_UP_CLIP) != null;
            _uprightLocalRotation = _hingePivot.localRotation;
            _fallenLocalRotation = _uprightLocalRotation * Quaternion.Euler(FALLBACK_DOWN_ANGLE, 0f, 0f);
        }

        /// <summary>响应权威弹道命中：若当前靶板处于立起状态则翻倒、播放金属击倒声并计为有效靶标命中。</summary>
        public bool OnBallisticHit(in BallisticSurfaceHit hit)
        {
            if (_isKnockedDown) return false;
            _isKnockedDown = true;
            _popUpTimer = _popUpDelaySeconds;
            if (_hasLegacyClips) _legacyAnimation.Play(ANIM_DOWN_CLIP);
            PlayCue(_downSound);
            return true;
        }

        /// <summary>立即将机械翻转靶恢复至直立待命状态，由靶场一键重置操作调用。</summary>
        public void ResetTargetImmediate()
        {
            if (!_isKnockedDown) return;
            _isKnockedDown = false;
            _popUpTimer = 0f;
            if (_hasLegacyClips) _legacyAnimation.Play(ANIM_UP_CLIP);
            else _hingePivot.localRotation = _uprightLocalRotation;
        }

        private void Update()
        {
            if (!_hasLegacyClips)
            {
                Quaternion targetRot = _isKnockedDown ? _fallenLocalRotation : _uprightLocalRotation;
                _hingePivot.localRotation = Quaternion.Slerp(_hingePivot.localRotation, targetRot, Time.deltaTime * HINGE_LERP_SPEED);
            }

            if (!_isKnockedDown) return;
            _popUpTimer -= Time.deltaTime;
            if (_popUpTimer > 0f) return;

            _isKnockedDown = false;
            if (_hasLegacyClips) _legacyAnimation.Play(ANIM_UP_CLIP);
            PlayCue(_upSound);
        }

        private void AdoptAndDisableLegacyTargetScript()
        {
            TargetScript legacy = GetComponentInChildren<TargetScript>(true);
            if (legacy == null) return;
            if (_downSound == null) _downSound = legacy.downSound;
            if (_upSound == null) _upSound = legacy.upSound;
            if (_audioSource == null) _audioSource = legacy.audioSource;
            legacy.enabled = false;
        }

        private void PlayCue(AudioClip clip)
        {
            if (clip == null || _audioSource == null) return;
            _audioSource.PlayOneShot(clip, GameSettingsService.CombatSfxScale);
        }
    }
}
