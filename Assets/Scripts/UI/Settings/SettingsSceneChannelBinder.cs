using UnityEngine;

namespace FPS.Settings
{
    /// <summary>大厅与登录场景加载时绑定菜单音乐/视频音量通道并隐藏旧版静态准心。</summary>
    internal static class SettingsSceneChannelBinder
    {
        public static void ProcessSceneRoot(GameObject root, bool isMenuScene)
        {
            DisableLegacyCrosshairs(root);
            if (isMenuScene) AttachMenuAudioChannels(root);
        }

        private static void DisableLegacyCrosshairs(GameObject root)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name != "CrossHair" && rect.name != "CrossHairPoint") continue;
                foreach (var graphic in rect.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    graphic.enabled = false;
            }
        }

        private static void AttachMenuAudioChannels(GameObject root)
        {
            foreach (var audio in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (audio.loop && audio.spatialBlend < 0.1f && audio.GetComponent<SettingsAudioChannel>() == null)
                    audio.gameObject.AddComponent<SettingsAudioChannel>().Configure(audio, true);
            }
            foreach (var video in root.GetComponentsInChildren<UnityEngine.Video.VideoPlayer>(true))
            {
                if (video.GetComponent<SettingsVideoAudioChannel>() == null)
                    video.gameObject.AddComponent<SettingsVideoAudioChannel>();
            }
        }
    }
}
