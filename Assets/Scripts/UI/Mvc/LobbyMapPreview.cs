using FPS.Contracts;
using FPS.Resource;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    [RequireComponent(typeof(RawImage)), DisallowMultipleComponent]
    public sealed class LobbyMapPreview : MonoBehaviour
    {
        private RawImage _image;

        private void Awake() => _image = GetComponent<RawImage>();

        private void OnEnable()
        {
#if UNITY_EDITOR
            _image.texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(GameResources.MAP_PATH);
#else
            ClientContentEvents.RequestPresentation(Bind);
#endif
        }

        private void Bind(IRoomCaption caption, Texture2D texture) => _image.texture = texture;
        private void OnDisable() => _image.texture = null;
    }
}
