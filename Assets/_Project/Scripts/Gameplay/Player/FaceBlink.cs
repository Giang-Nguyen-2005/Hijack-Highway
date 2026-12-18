using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    // Blinks a face that is painted on the texture (no eye bones): for a few frames the base map is
    // swapped for a closed-eye copy (Tools/Blender/rogue_blink.py). Unscaled time, so slow motion
    // and paused menus keep a natural rhythm. Sometimes a quick double blink.
    [DisallowMultipleComponent]
    public sealed class FaceBlink : MonoBehaviour
    {
        [SerializeField] Texture closed;
        [SerializeField] Renderer face;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        const float Shut = .11f;
        MaterialPropertyBlock block;
        float wait, shut;

        public void Setup(Renderer target, Texture closedEyes)
        {
            face = target;
            closed = closedEyes;
        }

        void OnEnable()
        {
            wait = Random.Range(.8f, 2.5f);
            shut = 0f;
            Show(false);
        }

        void OnDisable() => Show(false);

        void Update()
        {
            if (!closed || !face) return;
            float dt = Time.unscaledDeltaTime;
            if (shut > 0f)
            {
                shut -= dt;
                if (shut <= 0f) Show(false);
                return;
            }
            wait -= dt;
            if (wait > 0f) return;
            shut = Shut;
            Show(true);
            wait = Random.value < .2f ? .16f : Random.Range(2.2f, 5.5f);
        }

        void Show(bool eyesClosed)
        {
            if (!face) return;
            if (!eyesClosed || !closed)
            {
                face.SetPropertyBlock(null);
                return;
            }
            block ??= new MaterialPropertyBlock();
            block.SetTexture(BaseMap, closed);
            face.SetPropertyBlock(block);
        }
    }
}
