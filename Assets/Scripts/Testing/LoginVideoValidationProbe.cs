#if FPS_TEST_PLAYER && !UNITY_SERVER
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>仅在测试母包显式传入 -fpsValidateLoginVideo 时检查真实登录背景。保持场景原有的自动播放和循环设置。</summary>
public sealed class LoginVideoValidationProbe : MonoBehaviour
{
    private const float START_TIMEOUT = 30f;
    private const float STALL_TIMEOUT = 8f;
    private const int SAMPLE_SIZE = 16;
    private VideoPlayer _player;
    private Texture2D _sample;
    private RenderTexture _scaled;
    private string _error;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fpsValidateLoginVideo") < 0) return;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var player = root.GetComponentInChildren<VideoPlayer>();
            if (player == null || player.clip == null || player.clip.name != "Vedio-bc") continue;
            player.gameObject.AddComponent<LoginVideoValidationProbe>();
            return;
        }
        Debug.LogError("[Login Video] No active login clip");
    }

    private void Awake() => _player = GetComponent<VideoPlayer>();
    private void OnEnable() => _player.errorReceived += OnError;
    private void OnDisable() => _player.errorReceived -= OnError;
    private void OnError(VideoPlayer _, string message) => _error = message;

    private IEnumerator Start()
    {
        float deadline = Time.realtimeSinceStartup + START_TIMEOUT;
        while (_error == null && (!_player.isPlaying || _player.frame < 1) && Time.realtimeSinceStartup < deadline)
            yield return null;

        var clip = _player.clip;
        var target = _player.targetTexture;
        if (_error != null || !_player.isPlaying || !_player.isLooping || !target || !target.IsCreated() ||
            !TryGetComponent(out RawImage image) || !image.isActiveAndEnabled || image.texture != target ||
            clip.width != 1920 || clip.height != 1080 || Math.Abs(clip.frameRate - 60) > 0.1)
        {
            Debug.LogError($"[Login Video] Invalid playback or output. {clip.width}x{clip.height} fps={clip.frameRate} {_error}");
            yield break;
        }

        _sample = new Texture2D(SAMPLE_SIZE, SAMPLE_SIZE, TextureFormat.RGB24, false);
        _scaled = RenderTexture.GetTemporary(SAMPLE_SIZE, SAMPLE_SIZE, 0);
        Debug.Log($"[Login Video] START {clip.width}x{clip.height} fps={clip.frameRate} seconds={clip.length:F3} audioTracks={_player.audioTrackCount} target={target.width}x{target.height}");
        yield return ObservePlayback();
        RenderTexture.ReleaseTemporary(_scaled);
        Destroy(_sample);
    }

    private IEnumerator ObservePlayback()
    {
        var interval = new WaitForSecondsRealtime(1f);
        float deadline = Time.realtimeSinceStartup + (float)_player.clip.length + START_TIMEOUT;
        float lastAdvance = Time.realtimeSinceStartup;
        long previous = _player.frame;
        uint color = ReadImage();
        int changes = 0;
        bool looped = false;
        while (_error == null && Time.realtimeSinceStartup < deadline)
        {
            yield return interval;
            long frame = _player.frame;
            if (frame < 0) continue;
            uint next = ReadImage();
            if (next != color) changes++;
            if (frame != previous) lastAdvance = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - lastAdvance > STALL_TIMEOUT) break;
            if (previous > _player.frameCount * 0.95 && frame < _player.frameCount * 0.05) looped = true;
            if (changes == 3 && next != color)
                Debug.Log($"[Login Video] MOVING frame={frame} time={_player.time:F2} changedSamples={changes}");
            if (looped && changes >= 3 && frame > previous && next != color && _player.isPlaying && _error == null)
            {
                Debug.Log($"[Login Video] PASS naturalLoop=true previous={previous} frame={frame} changedSamples={changes}");
                yield break;
            }
            previous = frame;
            color = next;
        }
        Debug.LogError($"[Login Video] Playback failed frame={previous} changedSamples={changes} {_error}");
    }

    // 只在验收时每秒缩采样实际显示的 RenderTexture，不写出用户画面。
    private uint ReadImage()
    {
        var saved = RenderTexture.active;
        Graphics.Blit(_player.targetTexture, _scaled);
        RenderTexture.active = _scaled;
        _sample.ReadPixels(new Rect(0, 0, SAMPLE_SIZE, SAMPLE_SIZE), 0, 0, false);
        RenderTexture.active = saved;
        var pixels = _sample.GetRawTextureData<byte>();
        uint result = 0;
        for (int i = 0; i < pixels.Length; i++)
            result = unchecked(result * 31 + pixels[i]);
        return result;
    }
}
#endif
