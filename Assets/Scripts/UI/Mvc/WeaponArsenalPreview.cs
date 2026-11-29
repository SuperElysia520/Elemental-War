using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS.UI
{
    public enum ArsenalPreviewMode { CharacterHold, GunBench, FirstPerson }

    public sealed class WeaponArsenalPreview : MonoBehaviour, IDragHandler
    {
        public UnityEngine.UI.RawImage image;
        public RuntimeAnimatorController idle;
        public GameObject[] weaponPrefabs = new GameObject[3];
        public float eyeHeight = 1.455f;
        public float fieldOfView = 75f;

        private GameObject stage;
        private RifleGirlAppearance avatar;
        private ArsenalCharacterWeaponIK ikDriver;
        private GameObject pedestalRoot;
        private Transform benchPivot;
        private PvpWeaponModel characterWeapon;
        private PvpWeaponModel benchWeapon;
        private byte characterWeaponId = 255;
        private byte benchWeaponId = 255;
        private Camera lens;
        private RenderTexture target;
        private WardrobeGeometry geometry;
        private readonly Dictionary<SkinnedMeshRenderer, Mesh> fittedMeshes = new Dictionary<SkinnedMeshRenderer, Mesh>();
        private readonly List<SkinnedMeshRenderer> hidden = new List<SkinnedMeshRenderer>();

        private CharacterAppearanceData appliedAppearance;
        private bool hasAppearance;
        private float yaw, pitch;
        private byte displayedSlot;
        private PvpLoadoutData displayedLoadout;

        public ArsenalPreviewMode Mode { get; private set; } = ArsenalPreviewMode.CharacterHold;
        public bool FirstPersonAim { get; private set; }
        public RifleGirlAppearance Avatar => avatar;
        public PvpWeaponModel ActiveWeaponModel => Mode == ArsenalPreviewMode.GunBench ? benchWeapon : characterWeapon;
        public Camera PreviewCamera => lens;

        public void Bind(GameObject station)
        {
            if (stage != null || station == null) return;
            stage = new GameObject("Weapon arsenal stage");
            stage.transform.SetParent(station.transform, false);
            geometry = Resources.Load<WardrobeGeometry>("Customization/WardrobeGeometry");

            var rig = Instantiate(Resources.Load<GameObject>(RifleGirlAppearance.ResourcePath), stage.transform, false);
            avatar = rig.GetComponent<RifleGirlAppearance>();
            var anim = avatar.CharacterAnimator;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.runtimeAnimatorController = idle;
            ikDriver = rig.AddComponent<ArsenalCharacterWeaponIK>();
            ikDriver.animator = anim;

            BuildPedestal();

            lens = new GameObject("Arsenal camera", typeof(Camera)).GetComponent<Camera>();
            lens.transform.SetParent(stage.transform, false);
            lens.cullingMask = 1 << 30;
            lens.clearFlags = CameraClearFlags.Skybox;
            lens.farClipPlane = 120f;
            lens.nearClipPlane = 0.03f;

            SetLayerRecursive(stage.transform, 30);
            Resize();
            ApplyModePresentation();
        }

        private void BuildPedestal()
        {
            pedestalRoot = new GameObject("GunBenchPedestal");
            pedestalRoot.transform.SetParent(stage.transform, false);
            pedestalRoot.transform.localPosition = new Vector3(0f, 0.72f, 0f);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            var matNavy = new Material(lit) { color = new Color32(28, 92, 196, 255) };
            if (matNavy.HasProperty("_BaseColor")) matNavy.SetColor("_BaseColor", new Color32(28, 92, 196, 255));
            var matWhite = new Material(lit) { color = new Color32(242, 248, 255, 255) };
            if (matWhite.HasProperty("_BaseColor")) matWhite.SetColor("_BaseColor", new Color32(242, 248, 255, 255));
            var matGlow = new Material(unlit) { color = new Color32(126, 214, 255, 255) };
            if (matGlow.HasProperty("_BaseColor")) matGlow.SetColor("_BaseColor", new Color32(126, 214, 255, 255));

            CreatePlate(pedestalRoot.transform, "PedestalBase", new Vector3(0f, -0.06f, 0f), new Vector3(0.76f, 0.05f, 0.48f), matNavy);
            CreatePlate(pedestalRoot.transform, "PedestalDeck", new Vector3(0f, -0.02f, 0f), new Vector3(0.68f, 0.045f, 0.42f), matWhite);
            CreatePlate(pedestalRoot.transform, "PedestalPad", new Vector3(0f, 0.006f, 0f), new Vector3(0.54f, 0.008f, 0.30f), matGlow);

            var benchObj = new GameObject("BenchWeaponPivot");
            benchObj.transform.SetParent(stage.transform, false);
            benchObj.transform.localPosition = new Vector3(0f, 1.00f, 0f);
            benchPivot = benchObj.transform;
        }

        private static void CreatePlate(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            var col = cube.GetComponent<Collider>();
            if (col != null) Destroy(col);
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = pos;
            cube.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
            cube.transform.localScale = scale;
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public void ApplyState(CharacterAppearanceData appearance, PvpLoadoutData loadout, byte activeSlot)
        {
            if (stage == null) return;
            displayedLoadout = loadout.Sanitized();
            displayedSlot = activeSlot == 1 ? (byte)1 : (byte)0;

            if (avatar != null && (!hasAppearance || !appearance.Equals(appliedAppearance)))
            {
                ClearArmPreview();
                avatar.Apply(appearance);
                if (Mode == ArsenalPreviewMode.FirstPerson) FitArms();
                appliedAppearance = appearance;
                hasAppearance = true;
            }

            byte weaponId = WeaponLoadoutRules.WeaponIdForSlot(displayedLoadout, displayedSlot);
            byte sightId = WeaponLoadoutRules.SightForSlot(displayedLoadout, displayedSlot);
            byte muzzleId = WeaponLoadoutRules.MuzzleForSlot(displayedLoadout, displayedSlot);
            byte underId = WeaponLoadoutRules.UnderbarrelForSlot(displayedLoadout, displayedSlot);

            EnsureWeaponInstance(ref characterWeapon, ref characterWeaponId, weaponId, avatar.transform, "PreviewCharacterWeapon");
            EnsureWeaponInstance(ref benchWeapon, ref benchWeaponId, weaponId, benchPivot, "PreviewBenchWeapon");

            if (characterWeapon != null)
                characterWeapon.SelectAttachments(sightId, muzzleId, underId);
            if (benchWeapon != null)
            {
                if (benchWeapon.idleAnimation != null)
                    benchWeapon.idleAnimation.SampleAnimation(benchWeapon.gameObject, 0f);
                benchWeapon.SelectAttachments(sightId, muzzleId, underId);
                benchWeapon.transform.localPosition = Vector3.zero;
                benchWeapon.transform.localRotation = Quaternion.identity;
                Bounds localBounds = ComputeLocalWeaponBounds(benchWeapon);
                float maxSpan = Mathf.Max(0.22f, Mathf.Max(localBounds.size.z, localBounds.size.y * 1.6f));
                float fitScale = Mathf.Clamp(0.70f / maxSpan, 0.50f, 1.65f);
                if (benchPivot != null) benchPivot.localScale = Vector3.one * fitScale;
                benchWeapon.transform.localPosition = -localBounds.center;
            }

            UpdatePoseAndFraming();
        }

        public void SetMode(ArsenalPreviewMode nextMode, bool keepSubAim = false)
        {
            if (Mode != nextMode)
            {
                Mode = nextMode;
                yaw = pitch = 0f;
                if (!keepSubAim) FirstPersonAim = false;
            }
            ApplyModePresentation();
        }

        public void SetFirstPersonAim(bool aim)
        {
            FirstPersonAim = aim;
            yaw = pitch = 0f;
            if (Mode != ArsenalPreviewMode.FirstPerson)
                Mode = ArsenalPreviewMode.FirstPerson;
            ApplyModePresentation();
        }

        private void ApplyModePresentation()
        {
            if (stage == null || avatar == null) return;
            ClearArmPreview();
            bool showAvatar = Mode != ArsenalPreviewMode.GunBench;
            bool fp = Mode == ArsenalPreviewMode.FirstPerson;
            avatar.gameObject.SetActive(showAvatar);
            if (pedestalRoot != null) pedestalRoot.SetActive(Mode == ArsenalPreviewMode.GunBench);
            if (benchPivot != null) benchPivot.gameObject.SetActive(Mode == ArsenalPreviewMode.GunBench);

            if (showAvatar)
            {
                avatar.SetLocalFirstPerson(fp);
                if (fp) FitArms();
                avatar.CharacterAnimator.Update(0f);
            }
            UpdatePoseAndFraming();
        }

        private void Update()
        {
            if (stage == null) return;
            var activeModel = ActiveWeaponModel;
            if (activeModel != null)
            {
                bool showLaser = activeModel.ActiveUnderbarrelId == 1 && !(Mode == ArsenalPreviewMode.FirstPerson && FirstPersonAim);
                activeModel.UpdateLaserBeam(showLaser, 12f, avatar != null ? avatar.transform : null);
            }
        }

        private void UpdatePoseAndFraming()
        {
            if (lens == null) return;
            if (Mode == ArsenalPreviewMode.CharacterHold)
            {
                avatar.transform.localRotation = Quaternion.Euler(0f, 180f + yaw, 0f);
                float height = eyeHeight * 1.13f;
                float distance = height * 0.77f / Mathf.Tan(16f * Mathf.Deg2Rad);
                lens.fieldOfView = 32f;
                lens.transform.localPosition = new Vector3(0f, height * 0.54f, -distance);
                lens.transform.localRotation = Quaternion.identity;
                if (ikDriver != null)
                {
                    ikDriver.weapon = characterWeapon;
                    ikDriver.firstPersonMode = false;
                }
            }
            else if (Mode == ArsenalPreviewMode.GunBench)
            {
                if (benchPivot != null)
                {
                    benchPivot.localPosition = new Vector3(-0.07f, 1.03f, 0f);
                    benchPivot.localRotation = Quaternion.Euler(pitch * 0.6f, -92f + yaw, 3f);
                }
                lens.fieldOfView = 32f;
                lens.transform.localPosition = new Vector3(0f, 1.01f, -1.68f);
                lens.transform.localRotation = Quaternion.Euler(3.5f, 0f, 0f);
            }
            else
            {
                avatar.transform.localRotation = Quaternion.identity;
                Vector3 eyePos = Vector3.up * eyeHeight + new Vector3(0f, -0.04f, 0.02f);
                Quaternion camRot = Quaternion.Euler(FirstPersonAim ? pitch * 0.4f : 6f + pitch, yaw, 0f);
                lens.transform.localPosition = eyePos;
                lens.transform.localRotation = camRot;

                byte weaponId = WeaponLoadoutRules.WeaponIdForSlot(displayedLoadout, displayedSlot);
                byte sightId = WeaponLoadoutRules.SightForSlot(displayedLoadout, displayedSlot);
                var def = PvpWeaponCatalog.Get(weaponId);
                var sightDef = def != null ? def.GetSight(sightId) : null;
                lens.fieldOfView = FirstPersonAim ? (sightDef != null ? Mathf.Clamp(sightDef.fieldOfView, 22f, 58f) : 52f) : 62f;

                if (ikDriver != null)
                {
                    ikDriver.weapon = characterWeapon;
                    ikDriver.firstPersonMode = true;
                    ikDriver.firstPersonAds = FirstPersonAim;
                    ikDriver.cameraEye = eyePos;
                    ikDriver.cameraRotation = camRot;
                    ikDriver.weaponId = weaponId;
                    ikDriver.sightId = sightId;
                }
                if (avatar != null && avatar.CharacterAnimator != null)
                    avatar.CharacterAnimator.Update(0f);
            }
        }

        public bool TryProjectCallouts(out Vector2 opticUv, out Vector2 muzzleUv, out Vector2 underUv)
        {
            opticUv = new Vector2(0.54f, 0.62f);
            muzzleUv = new Vector2(0.22f, 0.50f);
            underUv = new Vector2(0.42f, 0.45f);
            if (lens == null || benchWeapon == null || Mode != ArsenalPreviewMode.GunBench) return false;

            byte sightId = WeaponLoadoutRules.SightForSlot(displayedLoadout, displayedSlot);
            Transform sightPt = benchWeapon.SelectSight(sightId);
            if (sightPt != null) opticUv = ClampUv(lens.WorldToViewportPoint(sightPt.position));
            Transform muzPt = benchWeapon.EffectiveMuzzle != null ? benchWeapon.EffectiveMuzzle : benchWeapon.muzzle;
            if (muzPt != null) muzzleUv = ClampUv(lens.WorldToViewportPoint(muzPt.position));
            if (benchWeapon.laserOrigin != null) underUv = ClampUv(lens.WorldToViewportPoint(benchWeapon.laserOrigin.position));
            return true;
        }

        private static Vector2 ClampUv(Vector3 vp) =>
            new Vector2(Mathf.Clamp(vp.x, 0.12f, 0.88f), Mathf.Clamp(vp.y, 0.18f, 0.84f));

        private void EnsureWeaponInstance(ref PvpWeaponModel slotModel, ref byte currentId, byte desiredId, Transform parent, string name)
        {
            if (slotModel != null && currentId == desiredId) return;
            if (slotModel != null) Destroy(slotModel.gameObject);
            slotModel = null;
            currentId = desiredId;
            GameObject prefab = desiredId < weaponPrefabs.Length ? weaponPrefabs[desiredId] : null;
            if (prefab == null)
            {
                var def = PvpWeaponCatalog.Get(desiredId);
                prefab = def != null ? def.modelPrefab : null;
            }
            if (prefab == null) return;
            var go = Instantiate(prefab, parent, false);
            go.name = name;
            SetLayerRecursive(go.transform, 30);
            slotModel = go.GetComponent<PvpWeaponModel>();
        }

        private static Bounds ComputeLocalWeaponBounds(PvpWeaponModel model)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>(false);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, new Vector3(0.1f, 0.2f, 0.6f));
            bool hasFirst = false;
            Bounds local = default;
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 min = mb.min, max = mb.max;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3((c & 1) == 0 ? min.x : max.x, (c & 2) == 0 ? min.y : max.y, (c & 4) == 0 ? min.z : max.z);
                    Vector3 pt = model.transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!hasFirst) { local = new Bounds(pt, Vector3.zero); hasFirst = true; }
                    else local.Encapsulate(pt);
                }
            }
            return hasFirst ? local : new Bounds(Vector3.zero, new Vector3(0.1f, 0.2f, 0.6f));
        }

        private void FitArms()
        {
            if (geometry == null || avatar == null) return;
            foreach (var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name == "WardrobeGloves") continue;
                Mesh mesh = skin.sharedMesh;
                int i = System.Array.FindIndex(geometry.armMeshes, m => m.source == mesh);
                if (i < 0 && skin.name.StartsWith("Body_"))
                    i = System.Array.FindIndex(geometry.armMeshes, m => m.renderer == skin.name);
                if (i >= 0) { fittedMeshes[skin] = mesh; skin.sharedMesh = geometry.armMeshes[i].arms; }
                else if (!skin.forceRenderingOff) { skin.forceRenderingOff = true; hidden.Add(skin); }
            }
        }

        private void ClearArmPreview()
        {
            foreach (var entry in fittedMeshes) if (entry.Key) entry.Key.sharedMesh = entry.Value;
            foreach (var skin in hidden) if (skin) skin.forceRenderingOff = false;
            fittedMeshes.Clear();
            hidden.Clear();
        }

        public void OnDrag(PointerEventData e)
        {
            if (lens == null || image == null || image.canvas == null) return;
            float unit = 180f / Mathf.Max(1f, image.rectTransform.rect.width * image.canvas.scaleFactor);
            if (Mode == ArsenalPreviewMode.CharacterHold)
            {
                yaw -= e.delta.x * unit;
            }
            else if (Mode == ArsenalPreviewMode.GunBench)
            {
                yaw -= e.delta.x * unit * 1.15f;
                pitch = Mathf.Clamp(pitch - e.delta.y * unit * 0.65f, -22f, 22f);
            }
            else
            {
                yaw = Mathf.Clamp(yaw + e.delta.x * unit * 0.6f, -20f, 20f);
                pitch = Mathf.Clamp(pitch - e.delta.y * unit * 0.6f, -14f, 14f);
            }
            UpdatePoseAndFraming();
        }

        private void Resize()
        {
            if (lens == null || image == null || image.canvas == null) return;
            Rect rect = image.rectTransform.rect;
            float aspect = rect.width / Mathf.Max(1f, rect.height);
            if (aspect < 0.1f) aspect = 0.9f;
            int h = Mathf.Clamp(Mathf.RoundToInt(rect.height * image.canvas.scaleFactor), 320, 1200);
            int w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 192, 2048);
            if (target != null && target.width == w && target.height == h) return;
            ReleaseTarget();
            target = new RenderTexture(w, h, 24) { antiAliasing = 2, name = "Weapon arsenal preview" };
            target.Create();
            lens.targetTexture = target;
            image.texture = target;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) Resize();
        }

        private void ReleaseTarget()
        {
            if (target == null) return;
            if (lens != null) lens.targetTexture = null;
            if (image != null) image.texture = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        private void OnDisable()
        {
            ClearArmPreview();
            if (stage != null) { stage.SetActive(false); Destroy(stage); }
            stage = null;
            avatar = null;
            ikDriver = null;
            pedestalRoot = null;
            benchPivot = null;
            characterWeapon = null;
            benchWeapon = null;
            characterWeaponId = benchWeaponId = 255;
            hasAppearance = false;
            ReleaseTarget();
            lens = null;
            Mode = ArsenalPreviewMode.CharacterHold;
            FirstPersonAim = false;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayerRecursive(child, layer);
        }
    }

    public sealed class ArsenalCharacterWeaponIK : MonoBehaviour
    {
        public Animator animator;
        public PvpWeaponModel weapon;
        public bool firstPersonMode;
        public bool firstPersonAds;
        public Vector3 cameraEye;
        public Quaternion cameraRotation = Quaternion.identity;
        public byte weaponId;
        public byte sightId;

        private static readonly Vector3 StandingRightRot = new Vector3(275.18954f, 253.31927f, 175.65051f);
        private static readonly Vector3 StandingLeftRot = new Vector3(274.75546f, 3.406072f, 284.76218f);

        private void OnAnimatorIK(int layer)
        {
            if (layer != 0 || animator == null || !animator.isHuman || weapon == null || weapon.rightGrip == null) return;

            if (!firstPersonMode)
            {
                Vector3 holdAnchor = weaponId == 1 ? new Vector3(0.18f, 1.12f, 0.22f) : new Vector3(0.20f, 1.15f, 0.20f);
                Quaternion holdRot = weaponId == 1 ? Quaternion.Euler(14f, -48f, 0f) : Quaternion.Euler(25f, -65f, 0f);
                weapon.transform.rotation = transform.rotation * holdRot;
                weapon.transform.position += transform.TransformPoint(holdAnchor) - weapon.rightGrip.position;
            }
            else
            {
                Vector3 worldEye = transform.parent != null ? transform.parent.TransformPoint(cameraEye) : cameraEye;
                Quaternion worldRot = transform.parent != null ? transform.parent.rotation * cameraRotation : cameraRotation;
                if (firstPersonAds)
                {
                    Transform sightPt = weapon.SelectSight(sightId);
                    float relief = 0.21f;
                    if (weapon.sights != null)
                        foreach (var s in weapon.sights)
                            if (s.sightId == sightId) relief = Mathf.Max(0.20f, s.eyeRelief + 0.055f);
                    weapon.transform.rotation = worldRot * Quaternion.Euler(weapon.neutralEuler + weapon.aimEuler);
                    Vector3 currentSight = sightPt != null ? sightPt.position : weapon.transform.position;
                    weapon.transform.position += (worldEye + worldRot * new Vector3(0f, 0f, relief)) - currentSight;
                }
                else
                {
                    Vector3 inspectOffset = weaponId == 1 ? new Vector3(0.07f, -0.16f, 0.30f)
                        : weaponId == 2 ? new Vector3(0.11f, -0.19f, 0.33f)
                        : new Vector3(0.11f, -0.19f, 0.36f);
                    Quaternion inspectRot = Quaternion.Euler(8f, -28f, 16f);
                    weapon.transform.rotation = worldRot * inspectRot * Quaternion.Euler(weapon.neutralEuler);
                    weapon.transform.position = worldEye + worldRot * inspectOffset;
                }
            }

            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.85f);
            animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.36f, 1.0f, -0.05f)));
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKPosition(AvatarIKGoal.RightHand, weapon.rightGrip.position);
            animator.SetIKRotation(AvatarIKGoal.RightHand, weapon.rightGrip.rotation * Quaternion.Euler(StandingRightRot));

            if (weapon.leftGrip != null)
            {
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.85f);
                animator.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(new Vector3(-0.24f, 0.92f, 0.06f)));
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, weapon.leftGrip.position);
                animator.SetIKRotation(AvatarIKGoal.LeftHand, weapon.leftGrip.rotation * Quaternion.Euler(StandingLeftRot));
            }
        }
    }
}
