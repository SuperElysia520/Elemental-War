using System;
using System.Collections;
using System.Threading.Tasks;
using FPS.Resource;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>GameLobby composition root. Scene references end here; panel prefabs reference only their own children and assets.</summary>
    public sealed class LobbyUIRoot : MonoBehaviour
    {
        public LobbyPageView[] pages = new LobbyPageView[0];
        public UnifiedLobbyView homeView;
        public GameObject unifiedEnvironment;
        public RoomListView roomsView;
        public CustomRoomView customRoomView;
        public LobbyDialogView messageDialog, confirmDialog;
        public PlayerAvatarCatalog avatars;
        public GameObject[] mainEnvironment = new GameObject[0], lobbyEnvironment = new GameObject[0], mainDecorations = new GameObject[0];
        public GameObject homeCharacter;
        public LobbyIdentityView identity;
        [SerializeField] private LobbyMatchBannerView _matchBanner;
        private LobbyController controller;
        private LobbyMatchBannerCoordinator _matchBannerCoordinator;
        private bool _lastObservedSocialOpen;
        private const int INVITE_SORT_ORDER = 1000;
        private const string SESSION = "SocialSession", INVITE_CANVAS = "InviteOverlay";
        public WardrobeView Wardrobe { get; private set; }
        public WeaponArsenalView Arsenal { get; private set; }
        public LobbyMatchBannerView MatchBanner => _matchBanner;
        private Camera stationCamera;
        private ProfileOverviewLayout profileLayout;
        internal LobbySocialView Social { get; private set; }
        public LobbyController Controller => controller;
        [SerializeField] private ScreenMount[] _screens;
        private GameResources _screenAssets;

#if UNITY_EDITOR
        public void SetScreenMounts(ScreenMount[] value) => _screens = value;
#endif

        private void MountPages()
        {
            _screenAssets = ClientContentEvents.CreateScope();
            pages = new LobbyPageView[7];
            foreach (var mount in _screens)
            {
                var root = mount.Create(_screenAssets);
                switch (mount.Name)
                {
                    case "UnifiedHome": pages[0] = homeView = root.GetComponentInChildren<UnifiedLobbyView>(true); break;
                    case "RoomPanel": pages[1] = roomsView = root.GetComponentInChildren<RoomListView>(true); break;
                    case "LobbyMenu": pages[2] = customRoomView = root.GetComponentInChildren<CustomRoomView>(true); break;
                    case "PersonalHomepage": pages[3] = root.GetComponentInChildren<ProfilePanelView>(true); break;
                    case "SettingsPanel": pages[4] = root.GetComponentInChildren<FPS.Settings.SettingsPanelView>(true); break;
                    case "Wardrobe": pages[5] = root.GetComponentInChildren<WardrobeView>(true); break;
                    case "WeaponArsenal": pages[6] = root.GetComponentInChildren<WeaponArsenalView>(true); break;
                    case "TipMenu": messageDialog = root.GetComponentInChildren<LobbyDialogView>(true); break;
                    case "ExitMenu": confirmDialog = root.GetComponentInChildren<LobbyDialogView>(true); break;
                    case "UID": identity = root.GetComponentInChildren<LobbyIdentityView>(true); break;
                    case "LobbyMatchBanner": _matchBanner = root.GetComponentInChildren<LobbyMatchBannerView>(true); break;
                    case "UnifiedTrainingStation":
                        unifiedEnvironment = root;
                        homeCharacter = root.GetComponentInChildren<UnifiedLobbyWeaponPose>(true).gameObject;
                        break;
                }
            }
            if (Array.Exists(pages, page => page == null) || !messageDialog || !confirmDialog || !identity || !homeCharacter)
                throw new InvalidOperationException("大厅热更新面板绑定不完整");
        }

        private void Awake()
        {
            if (_screens != null && _screens.Length != 0) MountPages();
            if (_matchBanner == null)
            {
                Debug.LogError($"[{nameof(LobbyUIRoot)}] 节点 '{name}' 缺少序列化引用: {nameof(_matchBanner)}", this);
            }
            Wardrobe = Array.Find(pages,page=>page is WardrobeView) as WardrobeView;
            Arsenal = Array.Find(pages,page=>page is WeaponArsenalView) as WeaponArsenalView;
            if (unifiedEnvironment != null) stationCamera = unifiedEnvironment.GetComponentInChildren<Camera>(true);
            foreach (var page in pages)
                if (page is ProfilePanelView) profileLayout = page.GetComponent<ProfileOverviewLayout>();
            foreach (var page in pages) page.Show(false);
            messageDialog.Hide(); confirmDialog.Hide();
        }
        private PanelAssets _portraits;
        private PlayerAvatarCatalog _runtimeAvatars;

        private async Task LoadPortraits()
        {
            var assets = _portraits = new PanelAssets();
            var icons = new Sprite[PanelCatalog.AvatarCount];
            for (int i = 0; i < icons.Length; i++)
                icons[i] = await assets.LoadAsync<Sprite>(PanelCatalog.Avatar(i));
            var male = await assets.LoadAsync<Sprite>(PanelCatalog.Male);
            var female = await assets.LoadAsync<Sprite>(PanelCatalog.Female);
            // 每个大厅共用一份目录，避免写入项目中的 ScriptableObject。
            _runtimeAvatars = ScriptableObject.CreateInstance<PlayerAvatarCatalog>();
            _runtimeAvatars.avatars = icons;
            _runtimeAvatars.Male = male;
            _runtimeAvatars.Female = female;
            avatars = _runtimeAvatars;
        }

        private IEnumerator Start()
        {
            if (DedicatedServerBootstrap.IsDedicatedServerProcess)
            {
                foreach (var sceneRoot in gameObject.scene.GetRootGameObjects())
                    foreach (var canvas in sceneRoot.GetComponentsInChildren<Canvas>(true)) canvas.gameObject.SetActive(false);
                yield break;
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true; Time.timeScale = 1f;
            var loader = LoginSceneBootstrap.FindLoader(gameObject.scene);
            if (loader == null) throw new InvalidOperationException("GameLobby profile loader was not composed.");
            var portraits = LoadPortraits();
            while (!loader.IsReady || !portraits.IsCompleted) yield return null;
            if (portraits.IsFaulted)
                Debug.LogError("大厅头像加载失败，将使用占位图。" + portraits.Exception.GetBaseException().Message, this);
            var account = AccountClient.EnsureInstance();
            var party = PartyLobbyClient.EnsureInstance();
            if (LobbyManager.Instance == null) throw new InvalidOperationException("GameLobby requires its authored network root.");
            if (homeView != null) InitializeSocial(account, party, LobbyManager.Instance);
            controller = new LobbyController(this, account, party, LobbyManager.Instance);
            controller.Initialize();
            if (_matchBanner != null)
            {
                _lastObservedSocialOpen = IsSocialOverlayOpen();
                _matchBannerCoordinator = new LobbyMatchBannerCoordinator(_matchBanner, new LobbyMatchBannerLogic { Rules = ClientContentEvents.GetRules() }, party, controller);
                _matchBannerCoordinator.Initialize(IsSocialOverlayOpen);
            }
        }
        private void InitializeSocial(AccountClient account, PartyLobbyClient party, LobbyManager lobby)
        {
            Social = account.GetComponentInChildren<LobbySocialView>(true);
            if (Social == null) CreateSocialSession(account, party);
            Social.BindLobby(lobby, homeView);
        }

        private void CreateSocialSession(AccountClient account, PartyLobbyClient party)
        {
            // 跟随已登录的账号跨场景保留，训练场和自定义对局也沿用同一次社交同步。
            var session = new GameObject(SESSION);
            session.SetActive(false);
            session.transform.SetParent(account.transform, false);
            var settings = Array.Find(pages, page => page is FPS.Settings.SettingsPanelView) as FPS.Settings.SettingsPanelView;
            var style = new LobbySocialStyle(homeView.playerName.font, settings?.titleText?.font, avatars);
            Social = session.AddComponent<LobbySocialView>();
            Social.RoomInvites = new RoomInvitations();
            Social.Inbox = new FriendInviteInbox();
            Social.Initialize(account, party, style);
            var stage = Social.Stage.gameObject.AddComponent<CanvasGroup>();
            var overlay = LobbySocialStyle.CreateCanvas(session.transform, INVITE_CANVAS, INVITE_SORT_ORDER);
            var card = overlay.gameObject.AddComponent<FriendInviteCard>();
            card.Initialize(Social.Inbox, style, stage, Social.ReplyToInvite);
            session.SetActive(true);
        }

        private bool IsSocialOverlayOpen() => Social != null && Social.IsOpen;
        private void Update()
        {
            bool isSocialOpen = IsSocialOverlayOpen();
            if (isSocialOpen != _lastObservedSocialOpen)
            {
                _lastObservedSocialOpen = isSocialOpen;
                _matchBannerCoordinator?.NotifySocialVisibility(isSocialOpen);
            }
            if (controller != null && !InMatchOverlayRegistry.IsInviteOpen && !InMatchOverlayRegistry.IsEscapeConsumedThisFrame
                && Input.GetKeyDown(KeyCode.Escape)) controller.Back();
        }
        private void OnDestroy()
        {
            _matchBannerCoordinator?.Dispose();
            _matchBannerCoordinator = null;
            controller?.Dispose();
            controller = null;
            if (Social != null) Social.UnbindLobby();
            _portraits?.Dispose();
            _screenAssets?.Dispose();
            if (_runtimeAvatars != null) Destroy(_runtimeAvatars);
        }
        public void Present(LobbyModel model, PlayerProfileData profile, string status, bool blocked)
        {
            bool home = model.Page == LobbyPage.Home;
            bool profilePortrait = model.Page == LobbyPage.Profile && profileLayout != null && stationCamera != null && homeCharacter != null;
            bool stationVisible = home || model.Page == LobbyPage.CustomRoom || profilePortrait || model.Page == LobbyPage.Wardrobe || model.Page == LobbyPage.Arsenal;
            bool profileBackground = model.Page == LobbyPage.Profile && !profilePortrait;
            if (unifiedEnvironment != null) unifiedEnvironment.SetActive(stationVisible);
            foreach (var item in mainEnvironment) if (item != null) item.SetActive(false);
            foreach (var item in lobbyEnvironment) if (item != null) item.SetActive(profileBackground);
            foreach (var item in mainDecorations) if (item != null) item.SetActive(false);
            if (identity != null) identity.Render(profile, profileBackground);
            if (homeCharacter != null) homeCharacter.SetActive(home || profilePortrait);
            foreach (var page in pages)
            {
                page.Show(page.page == model.Page);
                if (page.page == model.Page) page.Render(profile, avatars, status, blocked);
            }
            if (profilePortrait) profileLayout.FrameCharacter(stationCamera, homeCharacter.transform);
            else if (model.Page == LobbyPage.CustomRoom) customRoomView.GetComponent<UnifiedLobbyLayout>().BindCamera(stationCamera);
            else if (home && homeView != null) homeView.GetComponent<UnifiedLobbyLayout>()?.BindCamera(stationCamera);
            _matchBannerCoordinator?.Refresh();
        }
    }
}
