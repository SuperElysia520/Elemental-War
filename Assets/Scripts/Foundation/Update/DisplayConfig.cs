using System;
using System.IO;
using FPS.Contracts;
using UnityEngine;

namespace FPS.Update
{
    public static class DisplayConfig
    {
        public static void Validate(string path, string json)
        {
            Apply(path, new DisplayLabels(), json);
        }

        [Serializable]
        private sealed class RoomText
        {
            public string roomCopied = "";
            public string shuffleRoom = "";
            public string dissolveRoom = "";
            public string practiceSuffix = "";
            public string swapOffer = "";
        }

        [Serializable]
        private sealed class SettingsText
        {
            public string capturePrompt = "";
            public string toggleOn = "";
            public string toggleOff = "";
            public string bindingReserved = "";
            public string bindingSaved = "";
            public string muteAll = "";
            public string restoreAll = "";
            public string keepDisplay = "";
            public string applyDisplay = "";
            public string leaveRound = "";
            public string exitDesktop = "";
            public string conflictTitle = "";
            public string swapKeys = "";
            public string swapped = "";
        }

        [Serializable]
        private sealed class MatchResultText
        {
            public string blueWin = "";
            public string redWin = "";
            public string returnFailure = "";
            public string returnCountdown = "";
            public string returning = "";
            public string enemyAgent = "";
            public string defeatedBy = "";
            public string headshotTag = "";
            public string ironSight = "";
            public string quietSight = "";
            public string ms = "";
            public string loss = "";
        }

        [Serializable]
        private sealed class CommonDialogText
        {
            public string question = "";
            public string noticeTitle = "";
            public string confirmAction = "";
            public string cancelAction = "";
            public string imageFailure = "";
            public string connectionFailure = "";
        }

        [Serializable] private class VersionedText { public int schema = 0; }
        [Serializable] private sealed class SocialText : VersionedText { public string online = "", offline = "", outgoing = ""; }
        [Serializable] private sealed class ProfileText : VersionedText { public string uidPrefix = ""; }
        [Serializable] private sealed class WardrobeText : VersionedText { public string trying = "", worn = "", selectedDye = ""; }
        [Serializable] private sealed class ArsenalText : VersionedText { public string equipped = "", fitting = "", replaceable = ""; }
        [Serializable] private sealed class TrainingText : VersionedText { public string noHit = "", hits = "", moving = "", held = ""; }
        [Serializable] private sealed class MatchmakingText : VersionedText { public string matchSuccess = "", entering = "", estimate = ""; }
        [Serializable] private sealed class NetworkText : VersionedText { public string unavailable = "", partyBusy = "", syncing = ""; }
        [Serializable] private sealed class SettingsDisplay : VersionedText { public string configSaved = "", saveTime = "", displayTab = ""; }
        [Serializable] private sealed class UITheme : VersionedText { public string selectedColor = ""; }
        [Serializable] private sealed class UpdatePresentation : VersionedText { public string announcement = ""; }

        private static T Parse<T>(string json, string path) where T : VersionedText
        {
            var text = JsonUtility.FromJson<T>(json);
            if (text == null || text.schema != 1) throw new InvalidDataException("不支持的配置版本 " + path);
            return text;
        }

        internal static void Apply(string path, DisplayLabels labels, string json)
        {
            switch (path)
            {
                case FPS.Resource.PanelCatalog.LobbyText: ApplyLobby(labels, json); break;
                case FPS.Resource.PanelCatalog.CombatText: ApplyCombat(labels, json); break;
                case FPS.Resource.PanelCatalog.RoomText:
                {
                    var text = JsonUtility.FromJson<RoomText>(json);
                    if (text == null) throw new InvalidDataException(path);
                    labels.RoomCopied = Read(text.roomCopied, labels.RoomCopied, 64);
                    labels.ShuffleRoom = Read(text.shuffleRoom, labels.ShuffleRoom, 64);
                    labels.DissolveRoom = Read(text.dissolveRoom, labels.DissolveRoom, 64);
                    labels.PracticeSuffix = Read(text.practiceSuffix, labels.PracticeSuffix, 12);
                    labels.SwapOffer = Read(text.swapOffer, labels.SwapOffer, 64);
                    break;
                }
                case FPS.Resource.PanelCatalog.SettingsText:
                {
                    var text = JsonUtility.FromJson<SettingsText>(json);
                    if (text == null) throw new InvalidDataException(path);
                    labels.CapturePrompt = Read(text.capturePrompt, labels.CapturePrompt, 64);
                    labels.ToggleOn = Read(text.toggleOn, labels.ToggleOn, 12);
                    labels.ToggleOff = Read(text.toggleOff, labels.ToggleOff, 12);
                    labels.BindingReserved = Read(text.bindingReserved, labels.BindingReserved, 64);
                    labels.BindingSaved = Read(text.bindingSaved, labels.BindingSaved, 64);
                    labels.MuteAll = Read(text.muteAll, labels.MuteAll, 64);
                    labels.RestoreAll = Read(text.restoreAll, labels.RestoreAll, 64);
                    labels.KeepDisplay = Read(text.keepDisplay, labels.KeepDisplay, 64);
                    labels.ApplyDisplay = Read(text.applyDisplay, labels.ApplyDisplay, 64);
                    labels.LeaveRound = Read(text.leaveRound, labels.LeaveRound, 64);
                    labels.ExitDesktop = Read(text.exitDesktop, labels.ExitDesktop, 64);
                    labels.ConflictTitle = Read(text.conflictTitle, labels.ConflictTitle, 64);
                    labels.SwapKeys = Read(text.swapKeys, labels.SwapKeys, 64);
                    labels.Swapped = Read(text.swapped, labels.Swapped, 64);
                    break;
                }
                case FPS.Resource.PanelCatalog.MatchResultText:
                {
                    var text = JsonUtility.FromJson<MatchResultText>(json);
                    if (text == null) throw new InvalidDataException(path);
                    labels.BlueWin = Read(text.blueWin, labels.BlueWin, 64);
                    labels.RedWin = Read(text.redWin, labels.RedWin, 64);
                    labels.ReturnFailure = Read(text.returnFailure, labels.ReturnFailure, 64);
                    labels.ReturnCountdown = Read(text.returnCountdown, labels.ReturnCountdown, 64);
                    labels.Returning = Read(text.returning, labels.Returning, 64);
                    labels.EnemyAgent = Read(text.enemyAgent, labels.EnemyAgent, 64);
                    labels.DefeatedBy = Read(text.defeatedBy, labels.DefeatedBy, 64);
                    labels.HeadshotTag = Read(text.headshotTag, labels.HeadshotTag, 12);
                    labels.IronSight = Read(text.ironSight, labels.IronSight, 12);
                    labels.QuietSight = Read(text.quietSight, labels.QuietSight, 12);
                    labels.Ms = Read(text.ms, labels.Ms, 12);
                    labels.Loss = Read(text.loss, labels.Loss, 12);
                    break;
                }
                case FPS.Resource.PanelCatalog.CommonDialogText:
                {
                    var text = JsonUtility.FromJson<CommonDialogText>(json);
                    if (text == null) throw new InvalidDataException(path);
                    labels.Question = Read(text.question, labels.Question, 64);
                    labels.NoticeTitle = Read(text.noticeTitle, labels.NoticeTitle, 64);
                    labels.ConfirmAction = Read(text.confirmAction, labels.ConfirmAction, 12);
                    labels.CancelAction = Read(text.cancelAction, labels.CancelAction, 12);
                    labels.ImageFailure = Read(text.imageFailure, labels.ImageFailure, 64);
                    labels.ConnectionFailure = Read(text.connectionFailure, labels.ConnectionFailure, 64);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "SocialText.json":
                {
                    var text = Parse<SocialText>(json, path);
                    labels.Online = Read(text.online, labels.Online, 48);
                    labels.Offline = Read(text.offline, labels.Offline, 48);
                    labels.Outgoing = Read(text.outgoing, labels.Outgoing, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "ProfileText.json":
                {
                    var text = Parse<ProfileText>(json, path);
                    labels.UidPrefix = Read(text.uidPrefix, labels.UidPrefix, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "WardrobeText.json":
                {
                    var text = Parse<WardrobeText>(json, path);
                    labels.Trying = Read(text.trying, labels.Trying, 48);
                    labels.Worn = Read(text.worn, labels.Worn, 48);
                    labels.SelectedDye = Read(text.selectedDye, labels.SelectedDye, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "ArsenalText.json":
                {
                    var text = Parse<ArsenalText>(json, path);
                    labels.Equipped = Read(text.equipped, labels.Equipped, 48);
                    labels.Fitting = Read(text.fitting, labels.Fitting, 48);
                    labels.Replaceable = Read(text.replaceable, labels.Replaceable, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "TrainingText.json":
                {
                    var text = Parse<TrainingText>(json, path);
                    labels.NoHit = Read(text.noHit, labels.NoHit, 48);
                    labels.Hits = Read(text.hits, labels.Hits, 48);
                    labels.Moving = Read(text.moving, labels.Moving, 48);
                    labels.Held = Read(text.held, labels.Held, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "MatchmakingText.json":
                {
                    var text = Parse<MatchmakingText>(json, path);
                    labels.MatchSuccess = Read(text.matchSuccess, labels.MatchSuccess, 48);
                    labels.Entering = Read(text.entering, labels.Entering, 48);
                    labels.Estimate = Read(text.estimate, labels.Estimate, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "NetworkText.json":
                {
                    var text = Parse<NetworkText>(json, path);
                    labels.Unavailable = Read(text.unavailable, labels.Unavailable, 48);
                    labels.PartyBusy = Read(text.partyBusy, labels.PartyBusy, 48);
                    labels.Syncing = Read(text.syncing, labels.Syncing, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "SettingsDisplay.json":
                {
                    var text = Parse<SettingsDisplay>(json, path);
                    labels.ConfigSaved = Read(text.configSaved, labels.ConfigSaved, 48);
                    labels.SaveTime = Read(text.saveTime, labels.SaveTime, 48);
                    labels.DisplayTab = Read(text.displayTab, labels.DisplayTab, 48);
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "UITheme.json":
                {
                    var text = Parse<UITheme>(json, path);
                    labels.SelectedColor = Read(text.selectedColor, labels.SelectedColor, 48);
                    if (labels.SelectedColor.Length != 7 || labels.SelectedColor[0] != '#' ||
                        !ColorUtility.TryParseHtmlString(labels.SelectedColor, out _))
                        throw new InvalidDataException("界面颜色必须使用 #RRGGBB");
                    break;
                }
                case FPS.Resource.PanelCatalog.UI + "UpdatePresentation.json":
                {
                    var text = Parse<UpdatePresentation>(json, path);
                    labels.Announcement = Read(text.announcement, labels.Announcement, 100);
                    break;
                }
                default: throw new InvalidDataException("未知展示配置 " + path);
            }
        }

        [Serializable]
        private sealed class LobbyText
        {
            public string emptyRooms = "", noResults = "", inviteBusy = "", exitGame = "";
        }

        internal static void ApplyLobby(DisplayLabels labels, string json)
        {
            var text = JsonUtility.FromJson<LobbyText>(json);
            if (text == null) throw new InvalidDataException("展示配置为空");
            labels.EmptyRooms = Read(text.emptyRooms, labels.EmptyRooms, 80);
            labels.NoResults = Read(text.noResults, labels.NoResults, 80);
            labels.InviteBusy = Read(text.inviteBusy, labels.InviteBusy, 80);
            labels.ExitGame = Read(text.exitGame, labels.ExitGame, 80);
        }

        [Serializable]
        private sealed class CombatText
        {
            public string reload = "", semi = "", bolt = "", dead = "";
        }

        internal static void ApplyCombat(DisplayLabels labels, string json)
        {
            var text = JsonUtility.FromJson<CombatText>(json);
            if (text == null) throw new InvalidDataException("展示配置为空");
            labels.Reload = Read(text.reload, labels.Reload, 12);
            labels.Semi = Read(text.semi, labels.Semi, 12);
            labels.Bolt = Read(text.bolt, labels.Bolt, 12);
            labels.Dead = Read(text.dead, labels.Dead, 12);
        }

        private static string Read(string value, string fallback, int limit)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            if (value.Length > limit || value.IndexOfAny(new[] { '<', '>', '\r', '\n', '\0' }) >= 0)
                throw new InvalidDataException("展示文字过长或含有不支持的字符");
            return value;
        }
    }
}
