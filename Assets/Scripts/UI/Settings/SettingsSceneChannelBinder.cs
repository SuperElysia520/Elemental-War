using UnityEngine;

namespace FPS.Settings
{
    /// <summary>大厅与登录场景加载时绑定菜单音乐和视频音量通道。</summary>
    internal static class SettingsSceneChannelBinder
    {
        public static void AttachMenuAudioChannels(GameObject root)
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
