using UnityEngine;
using UnityEngine.Video;

namespace FPS.Settings
{
    /// <summary>Menu video audio may bypass AudioListener; apply master and music gains to direct tracks too.</summary>
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class SettingsVideoAudioChannel : MonoBehaviour
    {
        private VideoPlayer player;
        private float[] authoredVolume;
        private bool[] authoredMute;
        private VideoClip _builtin;
        private Coroutine _timeout;
        private void Awake()
        {
            player = GetComponent<VideoPlayer>();
            _builtin = player.clip;
        }

        private void UseSignedVideo()
        {
            string file = ClientContentEvents.LoginVideo;
            if (_builtin == null || gameObject.scene.name != GameFlowScenes.Login || string.IsNullOrEmpty(file)) return;
            player.Stop();
            player.source = VideoSource.Url;
            player.url = new System.Uri(file).AbsoluteUri;
            _timeout = StartCoroutine(WaitForPlayback());
            player.Play();
        }

        private System.Collections.IEnumerator WaitForPlayback()
        {
            yield return new WaitForSecondsRealtime(12f);
            _timeout = null;
            if (!player.isPlaying || player.frame < 1) RestoreBuiltin(player, "播放超时");
        }

        private void RestoreBuiltin(VideoPlayer source, string reason)
        {
            if (source.source != VideoSource.Url || _builtin == null) return;
            Debug.LogWarning("更新视频加载失败，恢复内置视频 " + reason, this);
            if (_timeout != null) StopCoroutine(_timeout);
            _timeout = null;
            source.Stop();
            source.source = VideoSource.VideoClip;
            source.clip = _builtin;
            source.Play();
        }
        private void OnEnable()
        {
            player.errorReceived += RestoreBuiltin;
            ClientContentEvents.Ready += UseSignedVideo;
            UseSignedVideo();
            player.prepareCompleted+=Prepared;GameSettingsService.Changed+=Apply;
            if(player.isPrepared)Apply(GameSettingsService.Current);
        }
        private void OnDisable()
        {
            player.errorReceived -= RestoreBuiltin;
            ClientContentEvents.Ready -= UseSignedVideo;
            if (_timeout != null) StopCoroutine(_timeout);
            _timeout = null;
            player.prepareCompleted-=Prepared;GameSettingsService.Changed-=Apply;
            if(authoredVolume==null||!player.isPrepared||player.audioOutputMode!=VideoAudioOutputMode.Direct)return;
            for(ushort i=0;i<authoredVolume.Length&&i<player.audioTrackCount;i++)
            {player.SetDirectAudioVolume(i,authoredVolume[i]);player.SetDirectAudioMute(i,authoredMute[i]);}
        }
        private void Prepared(VideoPlayer _) { Apply(GameSettingsService.Current); }
        private void Apply(GameSettingsData data)
        {
            if(!player.isPrepared)return;
            int tracks=Mathf.Min(player.audioTrackCount,player.controlledAudioTrackCount);
            if(player.audioOutputMode==VideoAudioOutputMode.Direct)
            {
                if(authoredVolume==null||authoredVolume.Length!=tracks)
                {
                    authoredVolume=new float[tracks];authoredMute=new bool[tracks];
                    for(ushort i=0;i<tracks;i++){authoredVolume[i]=player.GetDirectAudioVolume(i);authoredMute[i]=player.GetDirectAudioMute(i);}
                }
                for(ushort i=0;i<tracks;i++)
                {
                    player.SetDirectAudioVolume(i,authoredVolume[i]*data.music*data.master/10000f);
                    player.SetDirectAudioMute(i,data.mute||authoredMute[i]);
                }
            }
            else if(player.audioOutputMode==VideoAudioOutputMode.AudioSource)
                for(ushort i=0;i<tracks;i++)
                {
                    var audio=player.GetTargetAudioSource(i);
                    if(audio!=null&&audio.GetComponent<SettingsAudioChannel>()==null)audio.gameObject.AddComponent<SettingsAudioChannel>().Configure(audio,true);
                }
        }
    }
}
