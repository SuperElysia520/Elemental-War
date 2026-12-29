using System;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static FPS.UI.LobbySocialStyle;
using Theme = FPS.UI.RoomPanelStyle;
using IconType = FPS.UI.UnifiedLobbyIcon.Symbol;

namespace FPS.UI
{
    internal sealed class FriendInviteCard : MonoBehaviour
    {
        private const int WIDTH = 760, HEIGHT = 456, HEADER_HEIGHT = 88;
        private const int MARGIN = 36, INNER = WIDTH - MARGIN * 2, BUTTON_HEIGHT = 76;
        private const int MINUTE = 60, WARNING_SECONDS = 15;
        private const string ROOM_TITLE = "自定义房间邀请", PARTY_TITLE = "组队邀请";
        private const string ROOM_MESSAGE = "邀请你加入自定义房间", PARTY_MESSAGE = "邀请你加入队伍";
        private const string ACCEPT = "接受邀请", DECLINE = "拒绝", MODE = "团队对抗";
        private const string CLOCK = "{0}{1}:{2}{3}", MEMBERS = "队伍人数  {0}";
        private static readonly Color Shade = new Color32(1, 22, 55, 164);
        private static readonly Color DeepBlue = new Color32(3, 76, 177, 255);

        private FriendInviteInbox _inbox;
        private Action<SocialLine, bool> _reply;
        private CanvasGroup _stage;
        private PlayerAvatarCatalog _avatars;
        private RectTransform _overlay;
        private Image _portrait;
        private TMP_Text _title, _timer, _sender, _message, _mode, _details, _hint;
        private Button _accept, _decline, _close;
        private double _nextTick;
        private int? _lockedScene;

        internal void Initialize(FriendInviteInbox inbox, LobbySocialStyle style, CanvasGroup stage,
            Action<SocialLine, bool> reply)
        {
            _inbox = inbox;
            _reply = reply;
            _avatars = style.Avatars;
            _stage = stage;
            _overlay = Rect(transform, "FriendInvitation", 0, 0, 0, 0);
            Fill(_overlay);
            Shape(_overlay, Shade, 0).raycastTarget = true;
            var card = Box(_overlay, "Card", 0, 0, WIDTH, HEIGHT, Theme.Paper, 24);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            BuildHeader(card, style);
            BuildContent(card, style);
            BuildActions(card, style);
            _overlay.gameObject.SetActive(false);
        }

        private void BuildHeader(RectTransform card, LobbySocialStyle style)
        {
            var bar = Shape(Rect(card, "Header", 0, 0, WIDTH, HEADER_HEIGHT), Theme.Blue, 24);
            bar.gradient = true;
            bar.endColor = DeepBlue;
            var edge = Shape(Rect(bar.transform, "Base", 0, HEADER_HEIGHT - 24, WIDTH, 24), Theme.Blue, 0);
            edge.gradient = true;
            edge.endColor = DeepBlue;
            var slash = Shape(Rect(bar.transform, "Accent", MARGIN, 25, 24, 38), Theme.Gold, 0);
            slash.shape = SettingsShape.ShapeKind.Slanted;
            slash.bevel = 12;
            _title = style.Label(card, "", 76, 0, 405, HEADER_HEIGHT, 36);
            _title.fontStyle = FontStyles.Bold;
            var clock = Box(card, "Time", 517, 21, 126, 46, Header, 23);
            _timer = style.Label(clock, "", 0, 0, 126, 46, 27, Theme.Gold, TextAlignmentOptions.Center);
            _timer.fontStyle = FontStyles.Bold;
            _close = Click(Box(card, "Close", 678, 15, 58, 58, Color.clear), null);
            var cross = Rect(_close.transform, "Cross", 29, 29, 0, 0);
            cross.localRotation = Quaternion.Euler(0, 0, 45);
            Icon(cross, IconType.Plus, -20, -20, 40);
        }

        private void BuildContent(RectTransform card, LobbySocialStyle style)
        {
            var frame = Box(card, "Portrait", MARGIN, 116, 102, 102, Theme.Pale, 12);
            _portrait = Rect(frame, "Avatar", 4, 4, 94, 94).gameObject.AddComponent<Image>();
            _portrait.preserveAspect = true;
            _portrait.raycastTarget = false;
            _sender = style.Label(card, "", 164, 111, 554, 58, 36, Theme.Ink);
            _sender.fontStyle = FontStyles.Bold;
            _message = style.Label(card, "", 164, 168, 554, 48, 25, Theme.Muted);
            var info = Box(card, "Details", MARGIN, 242, INNER, 64, Theme.Pale, 12);
            Icon(info, IconType.Crosshair, 19, 15, 34, Theme.Blue);
            _mode = style.Label(info, "", 68, 0, 344, 64, 24, Theme.Ink);
            _details = style.Label(info, "", 416, 0, 248, 64, 25, Theme.Blue, TextAlignmentOptions.MidlineRight);
            _details.fontStyle = FontStyles.Bold;
        }

        private void BuildActions(RectTransform card, LobbySocialStyle style)
        {
            const int Y = 330, LEFT = 264, RIGHT = INNER - LEFT - 20;
            var decline = Box(card, "Decline", MARGIN, Y, LEFT, BUTTON_HEIGHT, Theme.Pale, 14);
            _decline = Click(decline, null);
            style.Label(decline, ClientContentEvents.GetRules()?.InviteAction(false) ?? DECLINE, 0, 0, LEFT, BUTTON_HEIGHT, 29, Theme.Ink, TextAlignmentOptions.Center);
            var accept = Box(card, "Accept", WIDTH - MARGIN - RIGHT, Y, RIGHT, BUTTON_HEIGHT, Theme.Gold, 14);
            _accept = Click(accept, null);
            style.Label(accept, ClientContentEvents.GetRules()?.InviteAction(true) ?? ACCEPT, 0, 0, RIGHT, BUTTON_HEIGHT, 31, Theme.Ink, TextAlignmentOptions.Center)
                .fontStyle = FontStyles.Bold;
            _hint = style.Label(card, ClientContentEvents.Labels.InviteHint, MARGIN, 409, INNER, 41, 19, Theme.Muted, TextAlignmentOptions.Center);
        }

        private void OnEnable()
        {
            _inbox.Changed += Refresh;
            _accept.onClick.AddListener(Accept);
            _decline.onClick.AddListener(Decline);
            _close.onClick.AddListener(Dismiss);
            Refresh();
        }

        private void OnDisable()
        {
            _inbox.Changed -= Refresh;
            _accept.onClick.RemoveListener(Accept);
            _decline.onClick.RemoveListener(Decline);
            _close.onClick.RemoveListener(Dismiss);
            if (_overlay.gameObject.activeSelf) SetVisible(false);
        }

        private void SetVisible(bool isVisible)
        {
            InMatchOverlayRegistry.IsInviteOpen = isVisible;
            EventSystem.current?.SetSelectedGameObject(null);
            _stage.interactable = !isVisible;
            _overlay.gameObject.SetActive(isVisible);
            if (isVisible) return;
            if (_lockedScene == SceneManager.GetActiveScene().handle && !InMatchOverlayRegistry.IsOverlayOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            _lockedScene = null;
        }

        private void Refresh()
        {
            var line = _inbox.Current;
            bool isVisible = line != null;
            if (isVisible != _overlay.gameObject.activeSelf) SetVisible(isVisible);
            if (!isVisible) return;
            var invite = line.Invite;
            bool isRoom = invite.RoomCode != 0;
            _portrait.sprite = _avatars?.Get(line.Avatar);
            _portrait.enabled = _portrait.sprite != null;
            var rules = ClientContentEvents.GetRules();
            _title.text = rules?.InviteTitle(isRoom) ?? (isRoom ? ROOM_TITLE : PARTY_TITLE);
            _sender.text = line.Name;
            _message.text = rules?.InviteBody(isRoom) ?? (isRoom ? ROOM_MESSAGE : PARTY_MESSAGE);
            _mode.text = isRoom ? MODE : invite.MapName;
            _details.SetText(isRoom ? Theme.CODE_FORMAT : MEMBERS, isRoom ? invite.RoomCode : invite.Members);
            _hint.text = _inbox.IsResponding ? ClientContentEvents.Labels.InviteBusy : _inbox.Error ?? ClientContentEvents.Labels.InviteHint;
            _hint.color = _inbox.Error == null ? Theme.Muted : Theme.Red;
            _accept.interactable = _decline.interactable = _close.interactable = !_inbox.IsResponding;
            UpdateTimer(Time.realtimeSinceStartupAsDouble);
        }

        private void Update()
        {
            if (_inbox.Current == null) return;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _lockedScene = SceneManager.GetActiveScene().handle;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                InMatchOverlayRegistry.ConsumeEscapeForCurrentFrame();
                Dismiss();
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (now >= _nextTick) UpdateTimer(now);
        }

        private void UpdateTimer(double now)
        {
            double remaining = Math.Max(0, _inbox.GetSecondsLeft(now));
            int seconds = (int)Math.Ceiling(remaining);
            if (seconds == 0 && !_inbox.IsResponding) { _inbox.SelectNext(now); return; }
            // 跟随到期时间的秒边界，避免掉帧后累计倒计时误差。
            _nextTick = now + remaining - seconds + 1;
            int minutes = seconds / MINUTE;
            int rest = seconds % MINUTE;
            _timer.SetText(CLOCK, minutes / 10, minutes % 10, rest / 10, rest % 10);
            _timer.color = seconds <= WARNING_SECONDS ? Theme.Gold : Color.white;
        }

        private void Accept() => _reply(_inbox.Current, true);
        private void Decline() => _reply(_inbox.Current, false);
        private void Dismiss() => _inbox.TryDismiss(Time.realtimeSinceStartupAsDouble);
    }
}
